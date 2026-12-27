using CalenderFramer.Application.Services;
using CalenderFramer.Core.Calendar;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Core.Serialization;

namespace CalenderFramer.Application.State;

public sealed partial class CalendarStore
{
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

}
