using System.Diagnostics;
using System.Text;
using System.Text.Json;
using CalenderFramer.Application.Abstractions;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Infrastructure.Persistence;

/// <summary>
/// app-settings.json の直列化・原子的永続化リポジトリ（PKG-01 / PKG-05 / PKG-17）。
/// 未作成時の読込では空フォルダを作成しない。
/// </summary>
public sealed class LocalFileAppSettingsRepository : IAppSettingsRepository, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly AppDataPaths _paths;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _disposed;

    public LocalFileAppSettingsRepository(AppDataPaths paths)
    {
        _paths = paths;
    }

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(LoadCore, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var copy = settings.Clone();

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await Task.Run(() => SaveCore(copy), cancellationToken).ConfigureAwait(false);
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

    private AppSettings LoadCore()
    {
        if (!File.Exists(_paths.AppSettingsJsonPath))
        {
            return new AppSettings();
        }

        try
        {
            var json = File.ReadAllText(_paths.AppSettingsJsonPath, Encoding.UTF8);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return new AppSettings();
            }

            return new AppSettings
            {
                RestoreMode = root.TryGetProperty("restoreMode", out var rm)
                    ? EnumWireExtensions.ParseStartupRestoreMode(rm.GetString())
                    : StartupRestoreMode.AutoRestore,
                BackupPhotosToCache = !root.TryGetProperty("backupPhotosToCache", out var bp)
                    || bp.ValueKind != JsonValueKind.False,
                LastExportFormat = root.TryGetProperty("lastExportFormat", out var ef)
                    ? EnumWireExtensions.ParseExportFormat(ef.GetString())
                    : ExportFormat.Pdf,
                LastJpegQuality = root.TryGetProperty("lastJpegQuality", out var jq) && jq.TryGetInt32(out var q)
                    ? Math.Clamp(q, 70, 100)
                    : 92,
                LastExportDirectory = root.TryGetProperty("lastExportDirectory", out var ed) && ed.ValueKind == JsonValueKind.String
                    ? (ed.GetString() ?? string.Empty)
                    : string.Empty,
                WindowWidth = ReadOptionalDouble(root, "windowWidth"),
                WindowHeight = ReadOptionalDouble(root, "windowHeight"),
                WindowX = ReadOptionalInt(root, "windowX"),
                WindowY = ReadOptionalInt(root, "windowY"),
                WindowMaximized = root.TryGetProperty("windowMaximized", out var wm) && wm.ValueKind == JsonValueKind.True,
                LastActiveTab = root.TryGetProperty("lastActiveTab", out var lt)
                    ? EnumWireExtensions.ParseInspectorTab(lt.GetString())
                    : InspectorTab.Canvas,
                LastShowPrintGuides = root.TryGetProperty("lastShowPrintGuides", out var pg) && pg.ValueKind == JsonValueKind.True,
                LastSafeMarginMm = ReadOptionalDouble(root, "lastSafeMarginMm") is { } sm && double.IsFinite(sm)
                    ? Math.Clamp(sm, 1.0, 15.0)
                    : 3.0
            };
        }
        catch (Exception ex)
        {
            Trace.TraceWarning($"Failed to parse app-settings.json: {ex.Message}");
            return new AppSettings();
        }
    }

    private void SaveCore(AppSettings settings)
    {
        _paths.EnsureStorageRootDirectory();
        var dto = new
        {
            schemaVersion = 1,
            restoreMode = settings.RestoreMode.ToWireString(),
            backupPhotosToCache = settings.BackupPhotosToCache,
            lastExportFormat = settings.LastExportFormat.ToWireString(),
            lastJpegQuality = Math.Clamp(settings.LastJpegQuality, 70, 100),
            lastExportDirectory = settings.LastExportDirectory ?? string.Empty,
            windowWidth = settings.WindowWidth,
            windowHeight = settings.WindowHeight,
            windowX = settings.WindowX,
            windowY = settings.WindowY,
            windowMaximized = settings.WindowMaximized,
            lastActiveTab = settings.LastActiveTab.ToWireString(),
            lastShowPrintGuides = settings.LastShowPrintGuides,
            lastSafeMarginMm = settings.LastSafeMarginMm
        };

        var json = JsonSerializer.Serialize(dto, JsonOptions);
        AtomicFileHelper.WriteTextAtomically(_paths.AppSettingsJsonPath, json);
    }

    private static double? ReadOptionalDouble(JsonElement root, string name) =>
        root.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetDouble(out var v) && double.IsFinite(v)
            ? v
            : null;

    private static int? ReadOptionalInt(JsonElement root, string name) =>
        root.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out var v)
            ? v
            : null;
}
