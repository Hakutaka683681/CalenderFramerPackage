using CalenderFramer.Application.Services;
using CalenderFramer.Core.Calendar;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Core.Serialization;

namespace CalenderFramer.Application.State;

/// <summary>
/// アプリ状態の単一信頼ソース。全操作メソッド・履歴管理・通知スコープ・ソフト削除 GC を提供する。
/// </summary>
public sealed class CalendarStore : IDisposable
{
    private readonly Dictionary<string, PhotoAssetMeta> _assetArchive = new(StringComparer.Ordinal);
    private bool _disposed;

    public CalendarState State { get; }
    public HistoryManager History { get; }
    public IReadOnlyDictionary<string, PhotoAssetMeta> ArchivedAssets => _assetArchive;
    public Action<PhotoAssetMeta>? OnAssetDisposed { get; set; }

    public event Action<CalendarState, StateChangeScope>? StateChanged;

    public CalendarStore(CalendarState? initialState = null, HistoryManager? historyManager = null)
    {
        State = initialState ?? CalendarState.CreateInitial();
        History = historyManager ?? new HistoryManager();
    }

    public bool IsEditingCover => State.Cover.Enabled && State.EditingTarget == EditingTarget.Cover;

    public IDisposable Subscribe(Action<CalendarState, StateChangeScope> listener)
    {
        StateChanged += listener;
        return new Subscription(() => StateChanged -= listener);
    }

    public void Notify(StateChangeScope scope = StateChangeScope.All)
    {
        StateChanged?.Invoke(State, scope);
    }

    public void RecordUndoPoint()
    {
        History.FlushPending(State);
        History.PushSnapshot(History.CaptureSnapshot(State));
        GcRetiredAssets();
    }

    public void BeginTransaction()
    {
        History.BeginTransaction(State);
    }

    public bool CommitTransaction(StateChangeScope notifyScope = StateChangeScope.ToolbarOnly)
    {
        var committed = History.CommitTransaction(State);
        if (committed)
        {
            GcRetiredAssets();
            Notify(notifyScope);
        }

        return committed;
    }

    public void CancelTransaction()
    {
        History.CancelTransaction();
    }

    public void ScheduleWheelCommit(int debounceMs = 350)
    {
        History.ScheduleWheelCommit(State, () =>
        {
            GcRetiredAssets();
            Notify(StateChangeScope.ToolbarOnly);
        }, debounceMs);
    }

    public bool Undo()
    {
        History.FlushPending(State);
        var prev = History.PopUndo(State);
        if (prev is null)
        {
            return false;
        }

        RestoreSnapshot(prev);
        Notify(StateChangeScope.All);
        return true;
    }

    public bool Redo()
    {
        History.FlushPending(State);
        var next = History.PopRedo(State);
        if (next is null)
        {
            return false;
        }

        RestoreSnapshot(next);
        Notify(StateChangeScope.All);
        return true;
    }

    public void RestoreSnapshot(StateSnapshot snapshot)
    {
        State.Year = snapshot.Year;
        State.StartMonth = Math.Clamp(snapshot.StartMonth, 1, 12);
        State.Mode = snapshot.Mode;
        State.Cover = snapshot.Cover.Clone();
        State.EditingTarget = State.Cover.Enabled && snapshot.EditingTarget == EditingTarget.Cover
            ? EditingTarget.Cover
            : EditingTarget.Sheet;
        State.Canvas = snapshot.Canvas.Clone();
        State.Label = snapshot.Label.Clone();
        State.Layout = snapshot.Layout.Clone();
        State.PhotoOrder = [.. snapshot.PhotoOrder];

        State.AssignmentsByMode = new Dictionary<CalendarMode, SheetAssignment[]?>
        {
            [CalendarMode.Mode1M] = StateSnapshot.CloneAssignments(snapshot.AssignmentsByMode.GetValueOrDefault(CalendarMode.Mode1M)),
            [CalendarMode.Mode2M] = StateSnapshot.CloneAssignments(snapshot.AssignmentsByMode.GetValueOrDefault(CalendarMode.Mode2M)),
            [CalendarMode.Mode3M] = StateSnapshot.CloneAssignments(snapshot.AssignmentsByMode.GetValueOrDefault(CalendarMode.Mode3M))
        };

        var activeAssignments = State.AssignmentsByMode.GetValueOrDefault(snapshot.Mode)
            ?? CreateEmptyAssignments(LabelPresets.ModeSpecs[snapshot.Mode].SheetCount);
        State.Sheets = CalendarGenerator.BuildSheetsForMode(snapshot.Mode, activeAssignments, State.StartMonth).ToList();
        State.SelectedSheetIndex = State.Sheets.Count > 0
            ? Math.Clamp(snapshot.SelectedSheetIndex, 0, State.Sheets.Count - 1)
            : 0;
        var maxSlot = Math.Max(0, CollagePresets.GetById(State.Layout.CollagePreset).SlotCount - 1);
        State.SelectedSlotIndex = Math.Clamp(snapshot.SelectedSlotIndex, 0, maxSlot);

        void TryRestoreAsset(string? id)
        {
            if (!string.IsNullOrEmpty(id)
                && !State.PhotoAssets.ContainsKey(id)
                && _assetArchive.TryGetValue(id, out var archived))
            {
                State.PhotoAssets[id] = archived;
                _assetArchive.Remove(id);
            }
        }

        foreach (var id in State.PhotoOrder)
        {
            TryRestoreAsset(id);
        }

        TryRestoreAsset(State.Cover.PhotoId);
        foreach (var sheet in State.Sheets)
        {
            foreach (var slot in sheet.Slots)
            {
                TryRestoreAsset(slot.PhotoId);
            }
        }
    }

    public void RestoreFromDraft(StateSnapshot snapshot, IReadOnlyList<PhotoAssetMeta> restoredAssets)
    {
        foreach (var asset in State.PhotoAssets.Values)
        {
            OnAssetDisposed?.Invoke(asset);
        }

        foreach (var asset in _assetArchive.Values)
        {
            OnAssetDisposed?.Invoke(asset);
        }

        State.PhotoAssets.Clear();
        _assetArchive.Clear();
        History.Reset();

        var validIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var asset in restoredAssets)
        {
            State.PhotoAssets[asset.Id] = asset;
            validIds.Add(asset.Id);
        }

        var filteredOrder = snapshot.PhotoOrder
            .Where(id => !string.IsNullOrEmpty(id) && validIds.Contains(id))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var filteredCover = snapshot.Cover.Clone();
        if (string.IsNullOrEmpty(filteredCover.PhotoId) || !validIds.Contains(filteredCover.PhotoId))
        {
            filteredCover.PhotoId = null;
            filteredCover.PhotoTransform = PhotoTransform.Default;
        }

        var filteredByMode = new Dictionary<CalendarMode, SheetAssignment[]?>();
        foreach (var mode in Enum.GetValues<CalendarMode>())
        {
            var src = snapshot.AssignmentsByMode.GetValueOrDefault(mode);
            if (src is null)
            {
                filteredByMode[mode] = null;
                continue;
            }

            filteredByMode[mode] = src
                .Select(a => new SheetAssignment(
                    SlotAccessor.NormalizeSlots(a.Slots, AppConstants.MaxCollageSlots, validIds),
                    a.Caption))
                .ToArray();
        }

        var sanitized = new StateSnapshot
        {
            Year = snapshot.Year,
            StartMonth = snapshot.StartMonth,
            Mode = snapshot.Mode,
            EditingTarget = snapshot.EditingTarget,
            SelectedSheetIndex = snapshot.SelectedSheetIndex,
            SelectedSlotIndex = snapshot.SelectedSlotIndex,
            Cover = filteredCover,
            Canvas = snapshot.Canvas.Clone(),
            Label = snapshot.Label.Clone(),
            Layout = snapshot.Layout.Clone(),
            PhotoOrder = filteredOrder,
            AssignmentsByMode = filteredByMode
        };

        RestoreSnapshot(sanitized);
        Notify(StateChangeScope.All);
    }

    public void GcRetiredAssets()
    {
        if (_assetArchive.Count == 0)
        {
            return;
        }

        var referenced = History.CollectReferencedPhotoIds(State);
        var toRemove = _assetArchive.Keys.Where(id => !referenced.Contains(id)).ToArray();
        foreach (var id in toRemove)
        {
            var asset = _assetArchive[id];
            _assetArchive.Remove(id);
            OnAssetDisposed?.Invoke(asset);
        }
    }

    public int GetActiveSlotIndex()
    {
        if (IsEditingCover)
        {
            return 0;
        }

        var maxSlot = Math.Max(0, CollagePresets.GetById(State.Layout.CollagePreset).SlotCount - 1);
        return Math.Clamp(State.SelectedSlotIndex, 0, maxSlot);
    }

    public PhotoSlot GetSheetSlot(CalendarSheet sheet, int slotIndex = 0) =>
        SlotAccessor.GetSlot(sheet, slotIndex);

    public PhotoSlot GetActivePhotoSlot()
    {
        if (IsEditingCover)
        {
            return new PhotoSlot(State.Cover.PhotoId, State.Cover.PhotoTransform.Normalize());
        }

        var sheet = State.Sheets[Math.Clamp(State.SelectedSheetIndex, 0, State.Sheets.Count - 1)];
        return SlotAccessor.GetSlot(sheet, GetActiveSlotIndex());
    }

    public void SelectSlot(int slotIndex)
    {
        var maxSlot = Math.Max(0, CollagePresets.GetById(State.Layout.CollagePreset).SlotCount - 1);
        var next = Math.Clamp(slotIndex, 0, maxSlot);
        if (State.SelectedSlotIndex == next)
        {
            return;
        }

        History.FlushPending(State);
        State.SelectedSlotIndex = next;
        Notify(StateChangeScope.All);
    }

    public void SelectCover()
    {
        if (!State.Cover.Enabled)
        {
            return;
        }

        History.FlushPending(State);
        State.EditingTarget = EditingTarget.Cover;
        Notify(StateChangeScope.All);
    }

    public void SelectSheet(int index)
    {
        if (index < 0 || index >= State.Sheets.Count)
        {
            return;
        }

        History.FlushPending(State);
        State.EditingTarget = EditingTarget.Sheet;
        State.SelectedSheetIndex = index;
        var maxSlot = Math.Max(0, CollagePresets.GetById(State.Layout.CollagePreset).SlotCount - 1);
        State.SelectedSlotIndex = Math.Clamp(State.SelectedSlotIndex, 0, maxSlot);
        Notify(StateChangeScope.All);
    }

    public void SetActiveTab(InspectorTab tab)
    {
        State.ActiveTab = tab;
        Notify(StateChangeScope.Inspector);
    }

    public void SetShowPrintGuides(bool show)
    {
        State.View.ShowPrintGuides = show;
        Notify(StateChangeScope.All);
    }

    public void SetSafeMarginMm(double mm)
    {
        State.View.SafeMarginMm = double.IsFinite(mm) ? Math.Clamp(mm, 1.0, 15.0) : 3.0;
        Notify(StateChangeScope.All);
    }

    public void SetYear(int year)
    {
        if (State.Year == year)
        {
            return;
        }

        RecordUndoPoint();
        State.Year = year;
        Notify(StateChangeScope.All);
    }

    public void SetStartMonth(int month1Based)
    {
        var next = Math.Clamp(month1Based, 1, 12);
        if (State.StartMonth == next)
        {
            return;
        }

        RecordUndoPoint();
        SyncCurrentAssignments();
        State.StartMonth = next;
        var activeAssignments = State.AssignmentsByMode.GetValueOrDefault(State.Mode)
            ?? CreateEmptyAssignments(LabelPresets.ModeSpecs[State.Mode].SheetCount);
        State.Sheets = CalendarGenerator.BuildSheetsForMode(State.Mode, activeAssignments, next).ToList();
        Notify(StateChangeScope.All);
    }

    public void SetMode(CalendarMode nextMode)
    {
        if (State.Mode == nextMode)
        {
            return;
        }

        RecordUndoPoint();
        SyncCurrentAssignments();

        var wasCover = IsEditingCover;
        var currentSheet = State.Sheets.Count > 0
            ? State.Sheets[Math.Clamp(State.SelectedSheetIndex, 0, State.Sheets.Count - 1)]
            : null;
        var anchorMonth = currentSheet is not null && currentSheet.Months.Count > 0
            ? currentSheet.Months[0]
            : State.StartMonth;

        var nextAssignments = CarryOverModeAssignments(State.Mode, nextMode);
        State.Mode = nextMode;
        State.Sheets = CalendarGenerator.BuildSheetsForMode(nextMode, nextAssignments, State.StartMonth).ToList();

        var foundIdx = State.Sheets.FindIndex(s => s.Months.Contains(anchorMonth));
        State.SelectedSheetIndex = foundIdx >= 0 ? foundIdx : 0;
        State.EditingTarget = wasCover ? EditingTarget.Cover : EditingTarget.Sheet;
        Notify(StateChangeScope.All);
    }

    public void ApplyCanvasPreset(string presetId)
    {
        if (!CanvasPresets.All.TryGetValue(presetId, out var preset))
        {
            return;
        }

        RecordUndoPoint();
        State.Canvas.PresetId = presetId;
        if (!string.Equals(presetId, "custom", StringComparison.Ordinal))
        {
            var w = preset.WidthMm;
            var h = preset.HeightMm;
            if (Math.Abs(w - h) > 0.001)
            {
                if (State.Canvas.Orientation == PaperOrientation.Landscape)
                {
                    (w, h) = (Math.Max(w, h), Math.Min(w, h));
                }
                else
                {
                    (w, h) = (Math.Min(w, h), Math.Max(w, h));
                }
            }

            State.Canvas.WidthMm = w;
            State.Canvas.HeightMm = h;
            State.Canvas.BleedMm = Math.Max(0.0, preset.BleedMm);
        }

        Notify(StateChangeScope.All);
    }

    public void SetCanvasBleedMm(double bleedMm)
    {
        var next = double.IsFinite(bleedMm) ? Math.Clamp(bleedMm, 0.0, 10.0) : 0.0;
        var c = State.Canvas;
        var prev = Math.Max(0.0, c.BleedMm);
        if (Math.Abs(prev - next) < 1e-6)
        {
            return;
        }

        if (Math.Abs(next - 3.0) < 1e-6 && CanvasPresets.BleedPresetPairs.TryGetValue(c.PresetId, out var bleedPair))
        {
            ApplyCanvasPreset(bleedPair);
            return;
        }

        if (Math.Abs(next) < 1e-6 && CanvasPresets.UnbleedPresetPairs.TryGetValue(c.PresetId, out var stdPair))
        {
            ApplyCanvasPreset(stdPair);
            return;
        }

        RecordUndoPoint();
        var delta = (next - prev) * 2.0;
        c.WidthMm = Units.ClampMm(c.WidthMm + delta);
        c.HeightMm = Units.ClampMm(c.HeightMm + delta);
        c.BleedMm = next;
        c.PresetId = "custom";
        c.Orientation = c.WidthMm > c.HeightMm ? PaperOrientation.Landscape : PaperOrientation.Portrait;
        Notify(StateChangeScope.All);
    }

    public void SetOrientation(PaperOrientation orientation)
    {
        var c = State.Canvas;
        if (Math.Abs(c.WidthMm - c.HeightMm) < 0.01)
        {
            return;
        }

        if (c.Orientation == orientation)
        {
            return;
        }

        RecordUndoPoint();
        c.Orientation = orientation;
        (c.WidthMm, c.HeightMm) = (c.HeightMm, c.WidthMm);
        Notify(StateChangeScope.All);
    }

    public void SetCustomSizeMm(double widthMm, double heightMm)
    {
        RecordUndoPoint();
        var c = State.Canvas;
        c.PresetId = "custom";
        c.WidthMm = Units.ClampMm(widthMm);
        c.HeightMm = Units.ClampMm(heightMm);
        c.Orientation = c.WidthMm > c.HeightMm ? PaperOrientation.Landscape : PaperOrientation.Portrait;
        Notify(StateChangeScope.All);
    }

    public void SetDisplayUnit(DisplayUnit unit)
    {
        State.Canvas.DisplayUnit = unit;
        Notify(StateChangeScope.Inspector);
    }

    public void SetDpi(int dpi)
    {
        if (State.Canvas.Dpi == dpi)
        {
            return;
        }

        RecordUndoPoint();
        State.Canvas.Dpi = dpi;
        Notify(StateChangeScope.All);
    }

    public void SetBackgroundColor(
        string color,
        StateChangeScope notifyScope = StateChangeScope.All,
        bool skipHistory = false)
    {
        var normalized = HexColor.Normalize(color, "#FFFFFF");
        if (!skipHistory && notifyScope == StateChangeScope.All && !string.Equals(State.Canvas.BackgroundColor, normalized, StringComparison.Ordinal))
        {
            RecordUndoPoint();
        }

        State.Canvas.BackgroundColor = normalized;
        Notify(notifyScope);
    }

    public void UpdateLabel(
        Action<LabelConfig> mutator,
        StateChangeScope notifyScope = StateChangeScope.All,
        bool skipHistory = false)
    {
        if (!skipHistory && notifyScope == StateChangeScope.All)
        {
            RecordUndoPoint();
        }

        mutator(State.Label);
        Notify(notifyScope);
    }

    public void UpdateCustomWeekday(int index, string value)
    {
        if (index < 0 || index >= State.Label.CustomWeekdays.Length)
        {
            return;
        }

        State.Label.CustomWeekdays[index] = value.Length > AppConstants.MaxCustomWeekdayLength
            ? value[..AppConstants.MaxCustomWeekdayLength]
            : value;
        Notify(StateChangeScope.PreviewOnly);
    }

    public void UpdateCustomMonth(int index, string value)
    {
        if (index < 0 || index >= State.Label.CustomMonths.Length)
        {
            return;
        }

        State.Label.CustomMonths[index] = value.Length > AppConstants.MaxCustomMonthLength
            ? value[..AppConstants.MaxCustomMonthLength]
            : value;
        Notify(StateChangeScope.PreviewOnly);
    }

    public void ResetFontScales()
    {
        UpdateLabel(static l =>
        {
            l.HeaderFontScale = 1.0;
            l.WeekdayFontScale = 1.0;
            l.DayFontScale = 1.0;
        });
    }

    public void UpdateLayout(
        Action<LayoutConfig> mutator,
        StateChangeScope notifyScope = StateChangeScope.All,
        bool skipHistory = false)
    {
        if (!skipHistory && notifyScope == StateChangeScope.All)
        {
            RecordUndoPoint();
        }

        var prevCollage = State.Layout.CollagePreset;
        mutator(State.Layout);

        if (State.Layout.CollagePreset != prevCollage)
        {
            var maxSlot = Math.Max(0, CollagePresets.GetById(State.Layout.CollagePreset).SlotCount - 1);
            if (State.SelectedSlotIndex > maxSlot)
            {
                State.SelectedSlotIndex = 0;
            }
        }

        Notify(notifyScope);
    }

    public void UpdateSheetCaption(
        int sheetIndex,
        string? caption,
        StateChangeScope notifyScope = StateChangeScope.PreviewOnly,
        bool skipHistory = false)
    {
        if (sheetIndex < 0 || sheetIndex >= State.Sheets.Count)
        {
            return;
        }

        var raw = caption ?? string.Empty;
        var text = raw.Length > AppConstants.MaxCaptionLength ? raw[..AppConstants.MaxCaptionLength] : raw;
        if (!skipHistory && notifyScope == StateChangeScope.All)
        {
            RecordUndoPoint();
        }

        State.Sheets[sheetIndex].Caption = text;
        SyncCurrentAssignments();
        Notify(notifyScope);
    }

    public void UpdateCover(
        Action<CoverConfig> mutator,
        StateChangeScope notifyScope = StateChangeScope.All,
        bool skipHistory = false)
    {
        if (!skipHistory && notifyScope == StateChangeScope.All)
        {
            RecordUndoPoint();
        }

        mutator(State.Cover);
        if (!State.Cover.Enabled && State.EditingTarget == EditingTarget.Cover)
        {
            State.EditingTarget = EditingTarget.Sheet;
        }

        Notify(notifyScope);
    }

    public void AssignPhotoToCover(string? photoId)
    {
        var nextId = string.IsNullOrEmpty(photoId) ? null : photoId;
        if (string.Equals(State.Cover.PhotoId, nextId, StringComparison.Ordinal))
        {
            return;
        }

        RecordUndoPoint();
        State.Cover.PhotoId = nextId;
        State.Cover.PhotoTransform = PhotoTransform.Default;
        Notify(StateChangeScope.All);
    }

    public void ApplyTemplate(CalendarTemplateData templateData)
    {
        var normalized = ProjectSerializer.NormalizeSettingsData(templateData, State.Year, State.StartMonth);
        ApplyTemplate(normalized, applyYearAndStartMonth: false);
    }

    public void ApplyTemplate(NormalizedSettingsData settings, bool applyYearAndStartMonth = false)
    {
        RecordUndoPoint();
        SyncCurrentAssignments();

        if (applyYearAndStartMonth)
        {
            State.Year = settings.Year;
            State.StartMonth = settings.StartMonth;
        }

        State.Canvas = settings.Canvas.Clone();
        State.Label = settings.Label.Clone();
        State.Layout = settings.Layout.Clone();

        var prevCoverPhotoId = State.Cover.PhotoId;
        var prevCoverTransform = State.Cover.PhotoTransform.Normalize();
        State.Cover = settings.Cover.Clone();
        State.Cover.PhotoId = prevCoverPhotoId;
        State.Cover.PhotoTransform = prevCoverTransform;

        if (!State.Cover.Enabled && State.EditingTarget == EditingTarget.Cover)
        {
            State.EditingTarget = EditingTarget.Sheet;
        }

        if (State.Mode != settings.Mode)
        {
            CarryOverModeAssignments(State.Mode, settings.Mode);
            State.Mode = settings.Mode;
        }

        var activeAssignments = State.AssignmentsByMode.GetValueOrDefault(State.Mode)
            ?? CreateEmptyAssignments(LabelPresets.ModeSpecs[State.Mode].SheetCount);
        State.Sheets = CalendarGenerator.BuildSheetsForMode(State.Mode, activeAssignments, State.StartMonth).ToList();
        State.SelectedSheetIndex = State.Sheets.Count > 0
            ? Math.Clamp(State.SelectedSheetIndex, 0, State.Sheets.Count - 1)
            : 0;
        var maxSlot = Math.Max(0, CollagePresets.GetById(State.Layout.CollagePreset).SlotCount - 1);
        State.SelectedSlotIndex = Math.Clamp(State.SelectedSlotIndex, 0, maxSlot);

        Notify(StateChangeScope.All);
    }

    public NormalizedSettingsData ApplySettingsJson(string jsonText)
    {
        var parsed = ProjectSerializer.ParseSettingsJson(jsonText);
        ApplyTemplate(parsed, applyYearAndStartMonth: true);
        return parsed;
    }

    public void AddPhotoAssets(IReadOnlyList<PhotoAssetMeta> assets, bool autoAssignEmpty = true)
    {
        if (assets.Count == 0)
        {
            return;
        }

        RecordUndoPoint();
        foreach (var asset in assets)
        {
            State.PhotoAssets[asset.Id] = asset;
            State.PhotoOrder.Add(asset.Id);
        }

        if (autoAssignEmpty)
        {
            AutoAssignService.AssignNewlyAddedPhotos(State, assets, IsEditingCover, GetActiveSlotIndex());
            SyncCurrentAssignments();
        }

        Notify(StateChangeScope.All);
    }

    public void AddAndAssignPhotoAssets(IReadOnlyList<PhotoAssetMeta> assets, PhotoDropTarget target)
    {
        if (assets.Count == 0)
        {
            return;
        }

        RecordUndoPoint();
        foreach (var asset in assets)
        {
            State.PhotoAssets[asset.Id] = asset;
            State.PhotoOrder.Add(asset.Id);
        }

        var firstId = assets[0].Id;
        if (target.TargetType == EditingTarget.Cover)
        {
            State.Cover.PhotoId = firstId;
            State.Cover.PhotoTransform = PhotoTransform.Default;
            State.EditingTarget = EditingTarget.Cover;
        }
        else if (target.SheetIndex >= 0 && target.SheetIndex < State.Sheets.Count)
        {
            var sheet = State.Sheets[target.SheetIndex];
            var slotIdx = Math.Clamp(target.SlotIndex, 0, AppConstants.MaxCollageSlots - 1);
            sheet.Slots[slotIdx] = new PhotoSlot(firstId, PhotoTransform.Default);
            State.EditingTarget = EditingTarget.Sheet;
            State.SelectedSheetIndex = sheet.SheetIndex;
            State.SelectedSlotIndex = slotIdx;
            SyncCurrentAssignments();
        }

        Notify(StateChangeScope.All);
    }

    public void AssignPhotoToSheet(int sheetIndex, string? photoId, int slotIndex = 0)
    {
        if (sheetIndex < 0 || sheetIndex >= State.Sheets.Count)
        {
            return;
        }

        var sheet = State.Sheets[sheetIndex];
        var idx = Math.Clamp(slotIndex, 0, AppConstants.MaxCollageSlots - 1);
        var curId = sheet.Slots[idx].PhotoId;
        var nextId = string.IsNullOrEmpty(photoId) ? null : photoId;
        if (string.Equals(curId, nextId, StringComparison.Ordinal))
        {
            return;
        }

        RecordUndoPoint();
        sheet.Slots[idx] = new PhotoSlot(nextId, PhotoTransform.Default);
        SyncCurrentAssignments();
        Notify(StateChangeScope.All);
    }

    public int AutoAssignAllFromPool()
    {
        var plan = AutoAssignService.PlanPoolAutoAssign(State);
        if (plan.Count == 0)
        {
            return 0;
        }

        RecordUndoPoint();
        foreach (var item in plan)
        {
            if (item.IsCover)
            {
                State.Cover.PhotoId = item.PhotoId;
                State.Cover.PhotoTransform = PhotoTransform.Default;
            }
            else if (item.SheetIndex >= 0 && item.SheetIndex < State.Sheets.Count)
            {
                State.Sheets[item.SheetIndex].Slots[item.SlotIndex] = new PhotoSlot(item.PhotoId, PhotoTransform.Default);
            }
        }

        SyncCurrentAssignments();
        Notify(StateChangeScope.All);
        return plan.Count;
    }

    public ExifAutoAssignResult AutoAssignByExifMonth()
    {
        var result = AutoAssignService.PlanExifMonthAutoAssign(State);
        if (result.Assigned == 0)
        {
            return result;
        }

        RecordUndoPoint();
        foreach (var item in result.Details)
        {
            if (item.SheetIndex >= 0 && item.SheetIndex < State.Sheets.Count)
            {
                State.Sheets[item.SheetIndex].Slots[item.SlotIndex] = new PhotoSlot(item.PhotoId, PhotoTransform.Default);
            }
        }

        SyncCurrentAssignments();
        Notify(StateChangeScope.All);
        return result;
    }

    public bool SwapSheetPhotos(int fromIndex, int toIndex)
    {
        if (fromIndex == toIndex
            || fromIndex < 0 || fromIndex >= State.Sheets.Count
            || toIndex < 0 || toIndex >= State.Sheets.Count)
        {
            return false;
        }

        var a = State.Sheets[fromIndex];
        var b = State.Sheets[toIndex];
        if (!SlotAccessor.HasAnyPhoto(a) && !SlotAccessor.HasAnyPhoto(b))
        {
            return false;
        }

        RecordUndoPoint();
        var tmpA = SlotAccessor.CloneAssignment(a);
        var tmpB = SlotAccessor.CloneAssignment(b);
        a.Slots = tmpB.Slots;
        a.Caption = tmpB.Caption;
        b.Slots = tmpA.Slots;
        b.Caption = tmpA.Caption;

        SyncCurrentAssignments();
        State.SelectedSheetIndex = toIndex;
        Notify(StateChangeScope.All);
        return true;
    }

    public void ApplyFitModeToAllSheets(PhotoFitMode fitMode)
    {
        RecordUndoPoint();
        State.Cover.PhotoTransform = (State.Cover.PhotoTransform with
        {
            FitMode = fitMode,
            OffsetX = 0.0,
            OffsetY = 0.0
        }).Normalize();

        foreach (var sheet in State.Sheets)
        {
            for (var si = 0; si < sheet.Slots.Length; si++)
            {
                var slot = sheet.Slots[si];
                sheet.Slots[si] = slot with
                {
                    PhotoTransform = (slot.PhotoTransform with
                    {
                        FitMode = fitMode,
                        OffsetX = 0.0,
                        OffsetY = 0.0
                    }).Normalize()
                };
            }
        }

        SyncCurrentAssignments();
        Notify(StateChangeScope.All);
    }

    public void RemovePhotoAsset(string photoId)
    {
        var exists = State.PhotoAssets.ContainsKey(photoId) || State.PhotoOrder.Contains(photoId, StringComparer.Ordinal);
        if (!exists)
        {
            return;
        }

        RecordUndoPoint();
        if (State.PhotoAssets.Remove(photoId, out var asset))
        {
            _assetArchive[photoId] = asset;
        }

        State.PhotoOrder.RemoveAll(id => string.Equals(id, photoId, StringComparison.Ordinal));

        if (string.Equals(State.Cover.PhotoId, photoId, StringComparison.Ordinal))
        {
            State.Cover.PhotoId = null;
            State.Cover.PhotoTransform = PhotoTransform.Default;
        }

        static void ClearSlots(PhotoSlot[] slots, string targetId)
        {
            for (var si = 0; si < slots.Length; si++)
            {
                if (string.Equals(slots[si].PhotoId, targetId, StringComparison.Ordinal))
                {
                    slots[si] = PhotoSlot.CreateEmpty();
                }
            }
        }

        foreach (var sheet in State.Sheets)
        {
            ClearSlots(sheet.Slots, photoId);
        }

        foreach (var arr in State.AssignmentsByMode.Values)
        {
            if (arr is null)
            {
                continue;
            }

            foreach (var item in arr)
            {
                ClearSlots(item.Slots, photoId);
            }
        }

        GcRetiredAssets();
        Notify(StateChangeScope.All);
    }

    public void UpdateSelectedPhotoTransform(
        Func<PhotoTransform, PhotoTransform> updater,
        StateChangeScope notifyScope = StateChangeScope.All,
        bool skipHistory = false)
    {
        if (!skipHistory && notifyScope == StateChangeScope.All)
        {
            RecordUndoPoint();
        }

        if (IsEditingCover)
        {
            State.Cover.PhotoTransform = updater(State.Cover.PhotoTransform).Normalize();
        }
        else if (State.Sheets.Count > 0)
        {
            var sheet = State.Sheets[Math.Clamp(State.SelectedSheetIndex, 0, State.Sheets.Count - 1)];
            var slotIdx = GetActiveSlotIndex();
            var slot = sheet.Slots[slotIdx];
            sheet.Slots[slotIdx] = slot with { PhotoTransform = updater(slot.PhotoTransform).Normalize() };
            SyncCurrentAssignments();
        }

        Notify(notifyScope);
    }

    public void ResetSelectedPhotoTransform()
    {
        RecordUndoPoint();
        if (IsEditingCover)
        {
            var prevFit = State.Cover.PhotoTransform.FitMode;
            State.Cover.PhotoTransform = PhotoTransform.Default with { FitMode = prevFit };
        }
        else if (State.Sheets.Count > 0)
        {
            var sheet = State.Sheets[Math.Clamp(State.SelectedSheetIndex, 0, State.Sheets.Count - 1)];
            var slotIdx = GetActiveSlotIndex();
            var slot = sheet.Slots[slotIdx];
            var prevFit = slot.PhotoTransform.FitMode;
            sheet.Slots[slotIdx] = slot with { PhotoTransform = PhotoTransform.Default with { FitMode = prevFit } };
            SyncCurrentAssignments();
        }

        Notify(StateChangeScope.All);
    }

    public void ResetSelectedPhotoAdjustments()
    {
        RecordUndoPoint();
        UpdateSelectedPhotoTransform(
            static cur => cur with
            {
                Brightness = 1.0,
                Contrast = 1.0,
                Saturation = 1.0,
                RotationDeg = 0
            },
            notifyScope: StateChangeScope.All,
            skipHistory: true);
    }

    public void RotateSelectedPhoto(int deltaDeg)
    {
        RecordUndoPoint();
        UpdateSelectedPhotoTransform(
            cur => cur with
            {
                RotationDeg = PhotoTransform.NormalizeRotationDeg(cur.RotationDeg + deltaDeg),
                OffsetX = 0.0,
                OffsetY = 0.0
            },
            notifyScope: StateChangeScope.All,
            skipHistory: true);
    }

    public void SyncCurrentAssignments()
    {
        State.AssignmentsByMode[State.Mode] = State.Sheets
            .Select(static s => SlotAccessor.CloneAssignment(s))
            .ToArray();
    }

    public HashSet<string> CollectAssignedPhotoIds() => AutoAssignService.CollectAssignedPhotoIds(State);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        History.Dispose();
    }

    private SheetAssignment[] CarryOverModeAssignments(CalendarMode prevMode, CalendarMode nextMode)
    {
        var prevAssignments = State.AssignmentsByMode.GetValueOrDefault(prevMode);
        var nextAssignments = State.AssignmentsByMode.GetValueOrDefault(nextMode);
        var nextHasContent = nextAssignments is not null && nextAssignments.Any(static a => SlotAccessor.HasAnyContent(a));
        var prevHasContent = prevAssignments is not null && prevAssignments.Any(static a => SlotAccessor.HasAnyContent(a));

        if (nextAssignments is null || (!nextHasContent && prevHasContent))
        {
            var nextCount = LabelPresets.ModeSpecs[nextMode].SheetCount;
            nextAssignments = CreateEmptyAssignments(nextCount);
            var carry = Math.Min(prevAssignments?.Length ?? 0, nextCount);
            for (var i = 0; i < carry; i++)
            {
                nextAssignments[i] = SlotAccessor.CloneAssignment(prevAssignments![i]);
            }

            State.AssignmentsByMode[nextMode] = nextAssignments;
        }

        return nextAssignments;
    }

    private static SheetAssignment[] CreateEmptyAssignments(int count) =>
        Enumerable.Range(0, count).Select(static _ => SheetAssignment.CreateEmpty()).ToArray();

    private sealed class Subscription(Action onDispose) : IDisposable
    {
        private Action? _onDispose = onDispose;

        public void Dispose()
        {
            Interlocked.Exchange(ref _onDispose, null)?.Invoke();
        }
    }
}
