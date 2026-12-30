using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CalenderFramer.Application.Abstractions;
using CalenderFramer.Application.State;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Core.Serialization;

namespace CalenderFramer.Infrastructure.Persistence;

/// <summary>
/// ローカルファイルベースの下書き・マイテンプレート永続化リポジトリ。
/// 全操作を SemaphoreSlim(1, 1) で直列化し、.tmp ファイルからの原子的置換で破損を防止する。
/// </summary>
public sealed class LocalFileProjectRepository : IProjectRepository, IDisposable
{
    private readonly AppDataPaths _paths;
    private readonly IImageLoader? _imageLoader;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _disposed;

    public bool IsPortableMode => _paths.IsPortableMode;
    public string StorageRootPath => _paths.StorageRootPath;

    public LocalFileProjectRepository(AppDataPaths paths, IImageLoader? imageLoader = null)
    {
        _paths = paths;
        _imageLoader = imageLoader;
    }

    public Task<DraftSaveResult> SaveDraftAsync(CalendarState state, CancellationToken cancellationToken = default) =>
        SaveDraftAsync(state, backupPhotosToCache: true, cancellationToken);

    public async Task<DraftSaveResult> SaveDraftAsync(
        CalendarState state,
        bool backupPhotosToCache,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var snapshot = StateSnapshot.Capture(state);
        var assetsCopy = new Dictionary<string, PhotoAssetMeta>(state.PhotoAssets, StringComparer.Ordinal);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() => SaveDraftCore(snapshot, assetsCopy, backupPhotosToCache, cancellationToken), cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<DraftLoadResult?> LoadDraftAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() => LoadDraftCore(cancellationToken), cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ClearDraftAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                TryDeleteFile(_paths.DraftJsonPath);
                TryDeleteFile(_paths.DraftBackupJsonPath);
                if (Directory.Exists(_paths.DraftPhotosDir))
                {
                    foreach (var file in Directory.GetFiles(_paths.DraftPhotosDir))
                    {
                        TryDeleteFile(file);
                    }
                }
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<UserTemplateRecord>> ListTemplatesAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(LoadTemplatesCore, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<UserTemplateRecord> SaveTemplateAsync(
        string name,
        CalendarState state,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            throw new ArgumentException("テンプレート名を入力してください。", nameof(name));
        }

        if (trimmed.Length > AppConstants.MaxTemplateNameLength)
        {
            trimmed = trimmed[..AppConstants.MaxTemplateNameLength];
        }

        var payload = ProjectSerializer.ExtractTemplatePayload(state);
        var now = DateTimeOffset.UtcNow;
        var record = new UserTemplateRecord(
            Id: $"tpl_{now.ToUnixTimeMilliseconds()}_{Guid.NewGuid().ToString("N")[..5]}",
            SchemaVersion: AppConstants.ProjectSchemaVersion,
            Name: trimmed,
            CreatedAtUtc: now,
            Data: payload);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var list = LoadTemplatesCore().ToList();
                list.Add(record);
                list = list.OrderByDescending(static r => r.CreatedAtUtc).ToList();
                SaveTemplatesCore(list);
                return record;
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DeleteTemplateAsync(string id, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!File.Exists(_paths.TemplatesIndexPath))
                {
                    return;
                }

                var list = LoadTemplatesCore()
                    .Where(r => !string.Equals(r.Id, id, StringComparison.Ordinal))
                    .ToList();
                SaveTemplatesCore(list);
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _gate.Dispose();
    }

    private DraftSaveResult SaveDraftCore(
        StateSnapshot snapshot,
        Dictionary<string, PhotoAssetMeta> assets,
        bool backupPhotosToCache,
        CancellationToken cancellationToken)
    {
        _paths.EnsureDraftDirectories();
        var activeIds = CollectActivePhotoIds(snapshot);
        var photoMetas = new List<DraftPhotoMetaRecord>();
        var keepCacheFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var id in activeIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!assets.TryGetValue(id, out var asset))
            {
                continue;
            }

            string? cachedFileName = null;
            if (backupPhotosToCache || string.IsNullOrWhiteSpace(asset.OriginalFilePath) || !File.Exists(asset.OriginalFilePath))
            {
                cachedFileName = CachePhotoIfPossible(asset);
                if (!string.IsNullOrEmpty(cachedFileName))
                {
                    keepCacheFiles.Add(cachedFileName);
                }
            }

            photoMetas.Add(new DraftPhotoMetaRecord(
                Id: asset.Id,
                Name: asset.Name,
                NaturalWidth: asset.NaturalWidth,
                NaturalHeight: asset.NaturalHeight,
                ExifDate: asset.ExifDate,
                OriginalFilePath: asset.OriginalFilePath,
                CachedFileName: cachedFileName));
        }

        // 不要になった古いキャッシュファイルを掃除
        foreach (var existing in Directory.GetFiles(_paths.DraftPhotosDir))
        {
            var name = Path.GetFileName(existing);
            if (!keepCacheFiles.Contains(name))
            {
                TryDeleteFile(existing);
            }
        }

        var now = DateTimeOffset.UtcNow;
        var dto = BuildDraftFileDto(snapshot, photoMetas, now);
        var json = JsonSerializer.Serialize(dto, ProjectSerializer.JsonOptions);
        AtomicFileHelper.WriteTextAtomicallyWithBackup(_paths.DraftJsonPath, _paths.DraftBackupJsonPath, json);

        return new DraftSaveResult(photoMetas.Count, now);
    }

    private DraftLoadResult? LoadDraftCore(CancellationToken cancellationToken)
    {
        var primary = LoadDraftFromFile(_paths.DraftJsonPath, cancellationToken);
        if (primary is not null)
        {
            return primary;
        }

        if (File.Exists(_paths.DraftBackupJsonPath))
        {
            Trace.TraceWarning("Primary draft.json missing or corrupted; attempting fallback recovery from draft.json.bak.");
            return LoadDraftFromFile(_paths.DraftBackupJsonPath, cancellationToken);
        }

        return null;
    }

    private DraftLoadResult? LoadDraftFromFile(string filePath, CancellationToken cancellationToken)
    {
        if (!File.Exists(filePath))
        {
            return null;
        }

        cancellationToken.ThrowIfCancellationRequested();
        string json;
        try
        {
            json = File.ReadAllText(filePath, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            Trace.TraceWarning($"Failed to read draft file '{filePath}': {ex.Message}");
            return null;
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("snapshot", out var snapElem)
                || snapElem.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var savedAt = DateTimeOffset.UtcNow;
            if (root.TryGetProperty("savedAt", out var savedProp)
                && savedProp.ValueKind == JsonValueKind.String
                && DateTimeOffset.TryParse(savedProp.GetString(), out var parsedTime))
            {
                savedAt = parsedTime.ToUniversalTime();
            }

            var normalized = ProjectSerializer.NormalizeSettingsData(snapElem);
            var cover = normalized.Cover.Clone();
            if (snapElem.TryGetProperty("cover", out var coverElem) && coverElem.ValueKind == JsonValueKind.Object)
            {
                if (coverElem.TryGetProperty("photoId", out var cpId) && cpId.ValueKind == JsonValueKind.String)
                {
                    cover.PhotoId = cpId.GetString();
                }

                if (coverElem.TryGetProperty("photoTransform", out var cpTf) && cpTf.ValueKind == JsonValueKind.Object)
                {
                    cover.PhotoTransform = ParsePhotoTransform(cpTf);
                }
            }

            var editingTarget = snapElem.TryGetProperty("editingTarget", out var etProp)
                ? EnumWireExtensions.ParseEditingTarget(etProp.GetString())
                : EditingTarget.Sheet;
            var selectedSheetIdx = snapElem.TryGetProperty("selectedSheetIndex", out var ssProp) && ssProp.TryGetInt32(out var ss)
                ? Math.Max(0, ss)
                : 0;
            var selectedSlotIdx = snapElem.TryGetProperty("selectedSlotIndex", out var slProp) && slProp.TryGetInt32(out var sl)
                ? Math.Clamp(sl, 0, AppConstants.MaxCollageSlots - 1)
                : 0;

            var photoOrder = new List<string>();
            if (snapElem.TryGetProperty("photoOrder", out var orderElem) && orderElem.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in orderElem.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String)
                    {
                        var id = item.GetString();
                        if (!string.IsNullOrEmpty(id))
                        {
                            photoOrder.Add(id);
                        }
                    }
                }
            }

            var assignmentsByMode = new Dictionary<CalendarMode, SheetAssignment[]?>
            {
                [CalendarMode.Mode1M] = null,
                [CalendarMode.Mode2M] = null,
                [CalendarMode.Mode3M] = null
            };
            if (snapElem.TryGetProperty("assignmentsByMode", out var bmElem) && bmElem.ValueKind == JsonValueKind.Object)
            {
                foreach (var mode in Enum.GetValues<CalendarMode>())
                {
                    var wire = mode.ToWireString();
                    if (bmElem.TryGetProperty(wire, out var modeArr) && modeArr.ValueKind == JsonValueKind.Array)
                    {
                        assignmentsByMode[mode] = ProjectSerializer.MigrateSnapshotAssignments(modeArr);
                    }
                }
            }

            var snapshot = new StateSnapshot
            {
                Year = normalized.Year,
                StartMonth = normalized.StartMonth,
                Mode = normalized.Mode,
                EditingTarget = cover.Enabled && editingTarget == EditingTarget.Cover
                    ? EditingTarget.Cover
                    : EditingTarget.Sheet,
                SelectedSheetIndex = selectedSheetIdx,
                SelectedSlotIndex = selectedSlotIdx,
                Cover = cover,
                Canvas = normalized.Canvas,
                Label = normalized.Label,
                Layout = normalized.Layout,
                PhotoOrder = [.. photoOrder],
                AssignmentsByMode = assignmentsByMode
            };

            var photoMeta = new List<DraftPhotoMetaRecord>();
            var resolvedPaths = new Dictionary<string, string>(StringComparer.Ordinal);
            if (root.TryGetProperty("photoMeta", out var metaElem) && metaElem.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in metaElem.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    var id = item.TryGetProperty("id", out var idP) && idP.ValueKind == JsonValueKind.String ? idP.GetString() : null;
                    if (string.IsNullOrEmpty(id))
                    {
                        continue;
                    }

                    var name = item.TryGetProperty("name", out var nP) && nP.ValueKind == JsonValueKind.String ? (nP.GetString() ?? id) : id;
                    var w = item.TryGetProperty("naturalWidth", out var wP) && wP.TryGetInt32(out var wv) ? wv : 0;
                    var h = item.TryGetProperty("naturalHeight", out var hP) && hP.TryGetInt32(out var hv) ? hv : 0;
                    var origPath = item.TryGetProperty("originalFilePath", out var opP) && opP.ValueKind == JsonValueKind.String ? opP.GetString() : null;
                    var cachedName = item.TryGetProperty("cachedFileName", out var cfP) && cfP.ValueKind == JsonValueKind.String ? cfP.GetString() : null;
                    ExifDateInfo? exifDate = null;
                    if (item.TryGetProperty("exifDate", out var exP) && exP.ValueKind == JsonValueKind.Object)
                    {
                        var ey = exP.TryGetProperty("year", out var eyP) && eyP.TryGetInt32(out var eyv) ? eyv : 0;
                        var em = exP.TryGetProperty("month", out var emP) && emP.TryGetInt32(out var emv) ? emv : 0;
                        var ed = exP.TryGetProperty("day", out var edP) && edP.TryGetInt32(out var edv) ? edv : 0;
                        var ds = exP.TryGetProperty("dateStr", out var dsP) && dsP.ValueKind == JsonValueKind.String ? (dsP.GetString() ?? string.Empty) : string.Empty;
                        var raw = exP.TryGetProperty("raw", out var rP) && rP.ValueKind == JsonValueKind.String ? (rP.GetString() ?? string.Empty) : string.Empty;
                        if (ey > 0 && em is >= 1 and <= 12 && ed is >= 1 and <= 31)
                        {
                            exifDate = new ExifDateInfo(ey, em, ed, ds, raw);
                        }
                    }

                    photoMeta.Add(new DraftPhotoMetaRecord(id, name, w, h, exifDate, origPath, cachedName));

                    // Q3 案A: 元ファイルパスが生きていれば優先、なければバックアップキャッシュを使用
                    if (!string.IsNullOrWhiteSpace(origPath) && File.Exists(origPath))
                    {
                        resolvedPaths[id] = origPath;
                    }
                    else if (!string.IsNullOrWhiteSpace(cachedName))
                    {
                        var cachedFull = Path.Combine(_paths.DraftPhotosDir, Path.GetFileName(cachedName));
                        if (File.Exists(cachedFull))
                        {
                            resolvedPaths[id] = cachedFull;
                        }
                    }
                }
            }

            return new DraftLoadResult(savedAt, snapshot, photoMeta, resolvedPaths);
        }
    }

    private IReadOnlyList<UserTemplateRecord> LoadTemplatesCore()
    {
        if (!File.Exists(_paths.TemplatesIndexPath))
        {
            return [];
        }

        string json;
        try
        {
            json = File.ReadAllText(_paths.TemplatesIndexPath, Encoding.UTF8);
        }
        catch
        {
            return [];
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return [];
        }

        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var list = new List<UserTemplateRecord>();
            foreach (var elem in doc.RootElement.EnumerateArray())
            {
                if (elem.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var id = elem.TryGetProperty("id", out var idP) && idP.ValueKind == JsonValueKind.String ? idP.GetString() : null;
                var name = elem.TryGetProperty("name", out var nameP) && nameP.ValueKind == JsonValueKind.String ? nameP.GetString() : null;
                if (string.IsNullOrEmpty(id) || string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                var schemaVer = elem.TryGetProperty("schemaVersion", out var svP) && svP.TryGetInt32(out var sv)
                    ? sv
                    : AppConstants.ProjectSchemaVersion;
                var createdAt = DateTimeOffset.UtcNow;
                if (elem.TryGetProperty("createdAt", out var caP)
                    && caP.ValueKind == JsonValueKind.String
                    && DateTimeOffset.TryParse(caP.GetString(), out var parsed))
                {
                    createdAt = parsed.ToUniversalTime();
                }

                if (!elem.TryGetProperty("data", out var dataP) || dataP.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var norm = ProjectSerializer.NormalizeSettingsData(dataP);
                var data = new CalendarTemplateData(norm.Mode, norm.Canvas, norm.Label, norm.Layout, norm.Cover);
                list.Add(new UserTemplateRecord(id, schemaVer, name, createdAt, data));
            }

            return list.OrderByDescending(static r => r.CreatedAtUtc).ToArray();
        }
    }

    private void SaveTemplatesCore(IReadOnlyList<UserTemplateRecord> list)
    {
        _paths.EnsureTemplatesDirectory();
        var dtos = list.Select(r => new
        {
            id = r.Id,
            schemaVersion = r.SchemaVersion,
            name = r.Name,
            createdAt = r.CreatedAtUtc.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
            data = new
            {
                mode = r.Data.Mode.ToWireString(),
                canvas = new
                {
                    presetId = r.Data.Canvas.PresetId,
                    widthMm = r.Data.Canvas.WidthMm,
                    heightMm = r.Data.Canvas.HeightMm,
                    orientation = r.Data.Canvas.Orientation.ToWireString(),
                    dpi = r.Data.Canvas.Dpi,
                    displayUnit = r.Data.Canvas.DisplayUnit.ToWireString(),
                    backgroundColor = HexColor.Normalize(r.Data.Canvas.BackgroundColor),
                    bleedMm = r.Data.Canvas.BleedMm
                },
                label = new
                {
                    weekStart = r.Data.Label.WeekStart.ToWireString(),
                    weekdayFormat = r.Data.Label.WeekdayFormat.ToWireString(),
                    customWeekdays = r.Data.Label.CustomWeekdays,
                    monthFormat = r.Data.Label.MonthFormat.ToWireString(),
                    customMonths = r.Data.Label.CustomMonths,
                    showYearInHeader = r.Data.Label.ShowYearInHeader,
                    showHolidays = r.Data.Label.ShowHolidays,
                    showHolidayNames = r.Data.Label.ShowHolidayNames,
                    fontStyle = r.Data.Label.FontStyle.ToWireString(),
                    headerFontScale = r.Data.Label.HeaderFontScale,
                    weekdayFontScale = r.Data.Label.WeekdayFontScale,
                    dayFontScale = r.Data.Label.DayFontScale,
                    headerAlign = r.Data.Label.HeaderAlign.ToWireString(),
                    dayAlign = r.Data.Label.DayAlign.ToWireString(),
                    holidayColor = HexColor.Normalize(r.Data.Label.HolidayColor, "#DC2626"),
                    sundayColor = HexColor.Normalize(r.Data.Label.SundayColor, "#DC2626"),
                    saturdayColor = HexColor.Normalize(r.Data.Label.SaturdayColor, "#2563EB"),
                    weekdayColor = HexColor.Normalize(r.Data.Label.WeekdayColor, "#1E293B")
                },
                layout = new
                {
                    templateId = r.Data.Layout.TemplateId.ToWireString(),
                    photoBorderless = r.Data.Layout.PhotoBorderless,
                    photoRatio = r.Data.Layout.PhotoRatio,
                    marginMm = r.Data.Layout.MarginMm,
                    showSeparators = r.Data.Layout.ShowSeparators,
                    photoRadiusMm = r.Data.Layout.PhotoRadiusMm,
                    photoBorderWidthMm = r.Data.Layout.PhotoBorderWidthMm,
                    photoBorderColor = HexColor.Normalize(r.Data.Layout.PhotoBorderColor, "#CBD5E1"),
                    collagePreset = r.Data.Layout.CollagePreset.ToWireString(),
                    showPhotoCaption = r.Data.Layout.ShowPhotoCaption,
                    autoCaptionFromExif = r.Data.Layout.AutoCaptionFromExif,
                    captionAlign = r.Data.Layout.CaptionAlign.ToWireString()
                },
                cover = new
                {
                    enabled = r.Data.Cover.Enabled,
                    showYear = r.Data.Cover.ShowYear,
                    yearText = r.Data.Cover.YearText,
                    title = r.Data.Cover.Title,
                    subtitle = r.Data.Cover.Subtitle,
                    layoutStyle = r.Data.Cover.LayoutStyle.ToWireString(),
                    textColor = HexColor.Normalize(r.Data.Cover.TextColor, "#1E293B"),
                    accentColor = HexColor.Normalize(r.Data.Cover.AccentColor, "#38BDF8")
                }
            }
        }).ToArray();

        var json = JsonSerializer.Serialize(dtos, ProjectSerializer.JsonOptions);
        WriteTextAtomically(_paths.TemplatesIndexPath, json);
    }

    private string? CachePhotoIfPossible(PhotoAssetMeta asset)
    {
        var ext = Path.GetExtension(asset.OriginalFilePath ?? asset.Name);
        if (string.IsNullOrWhiteSpace(ext) || ext.Length > 8)
        {
            ext = ".png";
        }

        ext = ext.ToLowerInvariant();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(asset.Id)))[..16].ToLowerInvariant();

        if (!string.IsNullOrWhiteSpace(asset.OriginalFilePath) && File.Exists(asset.OriginalFilePath))
        {
            var fileName = $"{hash}{ext}";
            var destPath = Path.Combine(_paths.DraftPhotosDir, fileName);
            if (!File.Exists(destPath))
            {
                CopyFileAtomically(asset.OriginalFilePath, destPath);
            }

            return fileName;
        }

        if (_imageLoader is not null)
        {
            var pngBytes = _imageLoader.TryEncodePreviewPngBytes(asset.Id);
            if (pngBytes is { Length: > 0 })
            {
                var fileName = $"{hash}.png";
                var destPath = Path.Combine(_paths.DraftPhotosDir, fileName);
                try
                {
                    WriteBytesAtomically(destPath, pngBytes);
                    return fileName;
                }
                catch (Exception ex)
                {
                    Trace.TraceWarning($"Failed to cache preview PNG for asset '{asset.Id}': {ex.Message}");
                    return null;
                }
            }
        }

        return null;
    }

    private static object BuildDraftFileDto(
        StateSnapshot snapshot,
        IReadOnlyList<DraftPhotoMetaRecord> photoMetas,
        DateTimeOffset savedAtUtc)
    {
        object SerializeAssignments(SheetAssignment[]? arr) =>
            arr?.Select(a => new
            {
                slots = a.Slots.Select(s => new
                {
                    photoId = s.PhotoId,
                    photoTransform = new
                    {
                        fitMode = s.PhotoTransform.FitMode.ToWireString(),
                        zoom = s.PhotoTransform.Zoom,
                        offsetX = s.PhotoTransform.OffsetX,
                        offsetY = s.PhotoTransform.OffsetY,
                        brightness = s.PhotoTransform.Brightness,
                        contrast = s.PhotoTransform.Contrast,
                        saturation = s.PhotoTransform.Saturation,
                        rotationDeg = s.PhotoTransform.RotationDeg
                    }
                }).ToArray(),
                caption = a.Caption
            }).ToArray() ?? (object)Array.Empty<object>();

        return new
        {
            app = AppConstants.AppName,
            schemaVersion = AppConstants.ProjectSchemaVersion,
            appVersion = AppConstants.AppVersion,
            savedAt = savedAtUtc.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
            snapshot = new
            {
                year = snapshot.Year,
                startMonth = snapshot.StartMonth,
                mode = snapshot.Mode.ToWireString(),
                editingTarget = snapshot.EditingTarget.ToWireString(),
                selectedSheetIndex = snapshot.SelectedSheetIndex,
                selectedSlotIndex = snapshot.SelectedSlotIndex,
                canvas = new
                {
                    presetId = snapshot.Canvas.PresetId,
                    widthMm = snapshot.Canvas.WidthMm,
                    heightMm = snapshot.Canvas.HeightMm,
                    orientation = snapshot.Canvas.Orientation.ToWireString(),
                    dpi = snapshot.Canvas.Dpi,
                    displayUnit = snapshot.Canvas.DisplayUnit.ToWireString(),
                    backgroundColor = HexColor.Normalize(snapshot.Canvas.BackgroundColor),
                    bleedMm = snapshot.Canvas.BleedMm
                },
                label = new
                {
                    weekStart = snapshot.Label.WeekStart.ToWireString(),
                    weekdayFormat = snapshot.Label.WeekdayFormat.ToWireString(),
                    customWeekdays = snapshot.Label.CustomWeekdays,
                    monthFormat = snapshot.Label.MonthFormat.ToWireString(),
                    customMonths = snapshot.Label.CustomMonths,
                    showYearInHeader = snapshot.Label.ShowYearInHeader,
                    showHolidays = snapshot.Label.ShowHolidays,
                    showHolidayNames = snapshot.Label.ShowHolidayNames,
                    fontStyle = snapshot.Label.FontStyle.ToWireString(),
                    headerFontScale = snapshot.Label.HeaderFontScale,
                    weekdayFontScale = snapshot.Label.WeekdayFontScale,
                    dayFontScale = snapshot.Label.DayFontScale,
                    headerAlign = snapshot.Label.HeaderAlign.ToWireString(),
                    dayAlign = snapshot.Label.DayAlign.ToWireString(),
                    holidayColor = HexColor.Normalize(snapshot.Label.HolidayColor, "#DC2626"),
                    sundayColor = HexColor.Normalize(snapshot.Label.SundayColor, "#DC2626"),
                    saturdayColor = HexColor.Normalize(snapshot.Label.SaturdayColor, "#2563EB"),
                    weekdayColor = HexColor.Normalize(snapshot.Label.WeekdayColor, "#1E293B")
                },
                layout = new
                {
                    templateId = snapshot.Layout.TemplateId.ToWireString(),
                    photoBorderless = snapshot.Layout.PhotoBorderless,
                    photoRatio = snapshot.Layout.PhotoRatio,
                    marginMm = snapshot.Layout.MarginMm,
                    showSeparators = snapshot.Layout.ShowSeparators,
                    photoRadiusMm = snapshot.Layout.PhotoRadiusMm,
                    photoBorderWidthMm = snapshot.Layout.PhotoBorderWidthMm,
                    photoBorderColor = HexColor.Normalize(snapshot.Layout.PhotoBorderColor, "#CBD5E1"),
                    collagePreset = snapshot.Layout.CollagePreset.ToWireString(),
                    showPhotoCaption = snapshot.Layout.ShowPhotoCaption,
                    autoCaptionFromExif = snapshot.Layout.AutoCaptionFromExif,
                    captionAlign = snapshot.Layout.CaptionAlign.ToWireString()
                },
                cover = new
                {
                    enabled = snapshot.Cover.Enabled,
                    showYear = snapshot.Cover.ShowYear,
                    yearText = snapshot.Cover.YearText,
                    title = snapshot.Cover.Title,
                    subtitle = snapshot.Cover.Subtitle,
                    layoutStyle = snapshot.Cover.LayoutStyle.ToWireString(),
                    textColor = HexColor.Normalize(snapshot.Cover.TextColor, "#1E293B"),
                    accentColor = HexColor.Normalize(snapshot.Cover.AccentColor, "#38BDF8"),
                    photoId = snapshot.Cover.PhotoId,
                    photoTransform = new
                    {
                        fitMode = snapshot.Cover.PhotoTransform.FitMode.ToWireString(),
                        zoom = snapshot.Cover.PhotoTransform.Zoom,
                        offsetX = snapshot.Cover.PhotoTransform.OffsetX,
                        offsetY = snapshot.Cover.PhotoTransform.OffsetY,
                        brightness = snapshot.Cover.PhotoTransform.Brightness,
                        contrast = snapshot.Cover.PhotoTransform.Contrast,
                        saturation = snapshot.Cover.PhotoTransform.Saturation,
                        rotationDeg = snapshot.Cover.PhotoTransform.RotationDeg
                    }
                },
                photoOrder = snapshot.PhotoOrder,
                assignmentsByMode = new Dictionary<string, object?>
                {
                    ["1m"] = snapshot.AssignmentsByMode.GetValueOrDefault(CalendarMode.Mode1M) is { } a1 ? SerializeAssignments(a1) : null,
                    ["2m"] = snapshot.AssignmentsByMode.GetValueOrDefault(CalendarMode.Mode2M) is { } a2 ? SerializeAssignments(a2) : null,
                    ["3m"] = snapshot.AssignmentsByMode.GetValueOrDefault(CalendarMode.Mode3M) is { } a3 ? SerializeAssignments(a3) : null
                }
            },
            photoMeta = photoMetas.Select(m => new
            {
                id = m.Id,
                name = m.Name,
                naturalWidth = m.NaturalWidth,
                naturalHeight = m.NaturalHeight,
                exifDate = m.ExifDate is null ? null : new
                {
                    year = m.ExifDate.Year,
                    month = m.ExifDate.Month,
                    day = m.ExifDate.Day,
                    dateStr = m.ExifDate.DateStr,
                    raw = m.ExifDate.Raw
                },
                originalFilePath = m.OriginalFilePath,
                cachedFileName = m.CachedFileName
            }).ToArray()
        };
    }

    private static HashSet<string> CollectActivePhotoIds(StateSnapshot snapshot)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in snapshot.PhotoOrder)
        {
            if (!string.IsNullOrEmpty(id))
            {
                ids.Add(id);
            }
        }

        if (!string.IsNullOrEmpty(snapshot.Cover.PhotoId))
        {
            ids.Add(snapshot.Cover.PhotoId);
        }

        foreach (var arr in snapshot.AssignmentsByMode.Values)
        {
            if (arr is null)
            {
                continue;
            }

            foreach (var item in arr)
            {
                for (var si = 0; si < AppConstants.MaxCollageSlots; si++)
                {
                    var sid = SlotAccessor.GetSlot(item, si).PhotoId;
                    if (!string.IsNullOrEmpty(sid))
                    {
                        ids.Add(sid);
                    }
                }
            }
        }

        return ids;
    }

    private static PhotoTransform ParsePhotoTransform(JsonElement elem) =>
        new PhotoTransform
        {
            FitMode = elem.TryGetProperty("fitMode", out var fP) ? EnumWireExtensions.ParsePhotoFitMode(fP.GetString()) : PhotoFitMode.Cover,
            Zoom = elem.TryGetProperty("zoom", out var zP) && zP.TryGetDouble(out var zv) ? zv : 1.0,
            OffsetX = elem.TryGetProperty("offsetX", out var oxP) && oxP.TryGetDouble(out var ox) ? ox : 0.0,
            OffsetY = elem.TryGetProperty("offsetY", out var oyP) && oyP.TryGetDouble(out var oy) ? oy : 0.0,
            Brightness = elem.TryGetProperty("brightness", out var bP) && bP.TryGetDouble(out var bv) ? bv : 1.0,
            Contrast = elem.TryGetProperty("contrast", out var cP) && cP.TryGetDouble(out var cv) ? cv : 1.0,
            Saturation = elem.TryGetProperty("saturation", out var sP) && sP.TryGetDouble(out var sv) ? sv : 1.0,
            RotationDeg = elem.TryGetProperty("rotationDeg", out var rP) && rP.TryGetInt32(out var rv) ? rv : 0
        }.Normalize();

    private static void WriteTextAtomically(string targetPath, string content) =>
        AtomicFileHelper.WriteTextAtomically(targetPath, content);

    private static void WriteBytesAtomically(string targetPath, byte[] bytes) =>
        AtomicFileHelper.WriteBytesAtomically(targetPath, bytes);

    private static void CopyFileAtomically(string sourcePath, string targetPath) =>
        AtomicFileHelper.CopyFileAtomically(sourcePath, targetPath);

    private static void TryDeleteFile(string path) =>
        AtomicFileHelper.TryDeleteFile(path);
}
