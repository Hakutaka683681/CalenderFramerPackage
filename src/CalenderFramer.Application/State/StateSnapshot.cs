using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Application.State;

/// <summary>
/// Undo / Redo 対象となるシリアライズ可能状態のディープコピースナップショット。
/// </summary>
public sealed class StateSnapshot
{
    public int Year { get; init; }
    public int StartMonth { get; init; }
    public CalendarMode Mode { get; init; }
    public EditingTarget EditingTarget { get; init; }
    public int SelectedSheetIndex { get; init; }
    public int SelectedSlotIndex { get; init; }
    public CoverConfig Cover { get; init; } = new();
    public CanvasConfig Canvas { get; init; } = new();
    public LabelConfig Label { get; init; } = new();
    public LayoutConfig Layout { get; init; } = new();
    public string[] PhotoOrder { get; init; } = [];
    public Dictionary<CalendarMode, SheetAssignment[]?> AssignmentsByMode { get; init; } = new();

    public static StateSnapshot Capture(CalendarState state)
    {
        var syncedCurrent = state.Sheets
            .Select(static s => SlotAccessor.CloneAssignment(s))
            .ToArray();

        var byMode = new Dictionary<CalendarMode, SheetAssignment[]?>
        {
            [CalendarMode.Mode1M] = CloneAssignments(state.AssignmentsByMode.GetValueOrDefault(CalendarMode.Mode1M)),
            [CalendarMode.Mode2M] = CloneAssignments(state.AssignmentsByMode.GetValueOrDefault(CalendarMode.Mode2M)),
            [CalendarMode.Mode3M] = CloneAssignments(state.AssignmentsByMode.GetValueOrDefault(CalendarMode.Mode3M))
        };
        byMode[state.Mode] = syncedCurrent;

        return new StateSnapshot
        {
            Year = state.Year,
            StartMonth = Math.Clamp(state.StartMonth, 1, 12),
            Mode = state.Mode,
            EditingTarget = state.EditingTarget,
            SelectedSheetIndex = state.SelectedSheetIndex,
            SelectedSlotIndex = state.SelectedSlotIndex,
            Cover = state.Cover.Clone(),
            Canvas = state.Canvas.Clone(),
            Label = state.Label.Clone(),
            Layout = state.Layout.Clone(),
            PhotoOrder = [.. state.PhotoOrder],
            AssignmentsByMode = byMode
        };
    }

    public static SheetAssignment[]? CloneAssignments(IReadOnlyList<SheetAssignment>? source)
    {
        if (source is null)
        {
            return null;
        }

        var copy = new SheetAssignment[source.Count];
        for (var i = 0; i < source.Count; i++)
        {
            copy[i] = SlotAccessor.CloneAssignment(source[i]);
        }

        return copy;
    }

    public static bool StructuralEquals(StateSnapshot? a, StateSnapshot? b)
    {
        if (ReferenceEquals(a, b))
        {
            return true;
        }

        if (a is null || b is null)
        {
            return false;
        }

        if (a.Year != b.Year
            || a.StartMonth != b.StartMonth
            || a.Mode != b.Mode
            || a.EditingTarget != b.EditingTarget
            || a.SelectedSheetIndex != b.SelectedSheetIndex
            || a.SelectedSlotIndex != b.SelectedSlotIndex)
        {
            return false;
        }

        if (!CoverEquals(a.Cover, b.Cover)
            || !CanvasEquals(a.Canvas, b.Canvas)
            || !LabelEquals(a.Label, b.Label)
            || !LayoutEquals(a.Layout, b.Layout))
        {
            return false;
        }

        if (!a.PhotoOrder.SequenceEqual(b.PhotoOrder, StringComparer.Ordinal))
        {
            return false;
        }

        foreach (var mode in Enum.GetValues<CalendarMode>())
        {
            var arrA = a.AssignmentsByMode.GetValueOrDefault(mode);
            var arrB = b.AssignmentsByMode.GetValueOrDefault(mode);
            if (!AssignmentsEqual(arrA, arrB))
            {
                return false;
            }
        }

        return true;
    }

    private static bool CoverEquals(CoverConfig a, CoverConfig b) =>
        a.Enabled == b.Enabled
        && a.ShowYear == b.ShowYear
        && string.Equals(a.YearText, b.YearText, StringComparison.Ordinal)
        && string.Equals(a.Title, b.Title, StringComparison.Ordinal)
        && string.Equals(a.Subtitle, b.Subtitle, StringComparison.Ordinal)
        && a.LayoutStyle == b.LayoutStyle
        && string.Equals(a.TextColor, b.TextColor, StringComparison.Ordinal)
        && string.Equals(a.AccentColor, b.AccentColor, StringComparison.Ordinal)
        && string.Equals(a.PhotoId, b.PhotoId, StringComparison.Ordinal)
        && a.PhotoTransform.Normalize().Equals(b.PhotoTransform.Normalize());

    private static bool CanvasEquals(CanvasConfig a, CanvasConfig b) =>
        string.Equals(a.PresetId, b.PresetId, StringComparison.Ordinal)
        && a.WidthMm.Equals(b.WidthMm)
        && a.HeightMm.Equals(b.HeightMm)
        && a.Orientation == b.Orientation
        && a.Dpi == b.Dpi
        && a.DisplayUnit == b.DisplayUnit
        && string.Equals(a.BackgroundColor, b.BackgroundColor, StringComparison.Ordinal)
        && a.BleedMm.Equals(b.BleedMm);

    private static bool LabelEquals(LabelConfig a, LabelConfig b) =>
        a.WeekStart == b.WeekStart
        && a.WeekdayFormat == b.WeekdayFormat
        && a.CustomWeekdays.SequenceEqual(b.CustomWeekdays, StringComparer.Ordinal)
        && a.MonthFormat == b.MonthFormat
        && a.CustomMonths.SequenceEqual(b.CustomMonths, StringComparer.Ordinal)
        && a.ShowYearInHeader == b.ShowYearInHeader
        && a.ShowHolidays == b.ShowHolidays
        && a.ShowHolidayNames == b.ShowHolidayNames
        && a.FontStyle == b.FontStyle
        && a.HeaderFontScale.Equals(b.HeaderFontScale)
        && a.WeekdayFontScale.Equals(b.WeekdayFontScale)
        && a.DayFontScale.Equals(b.DayFontScale)
        && a.HeaderAlign == b.HeaderAlign
        && a.DayAlign == b.DayAlign
        && string.Equals(a.HolidayColor, b.HolidayColor, StringComparison.Ordinal)
        && string.Equals(a.SundayColor, b.SundayColor, StringComparison.Ordinal)
        && string.Equals(a.SaturdayColor, b.SaturdayColor, StringComparison.Ordinal)
        && string.Equals(a.WeekdayColor, b.WeekdayColor, StringComparison.Ordinal);

    private static bool LayoutEquals(LayoutConfig a, LayoutConfig b) =>
        a.TemplateId == b.TemplateId
        && a.PhotoBorderless == b.PhotoBorderless
        && a.PhotoRatio.Equals(b.PhotoRatio)
        && a.MarginMm.Equals(b.MarginMm)
        && a.ShowSeparators == b.ShowSeparators
        && a.PhotoRadiusMm.Equals(b.PhotoRadiusMm)
        && a.PhotoBorderWidthMm.Equals(b.PhotoBorderWidthMm)
        && string.Equals(a.PhotoBorderColor, b.PhotoBorderColor, StringComparison.Ordinal)
        && a.CollagePreset == b.CollagePreset
        && a.ShowPhotoCaption == b.ShowPhotoCaption
        && a.AutoCaptionFromExif == b.AutoCaptionFromExif
        && a.CaptionAlign == b.CaptionAlign;

    private static bool AssignmentsEqual(SheetAssignment[]? a, SheetAssignment[]? b)
    {
        if (ReferenceEquals(a, b))
        {
            return true;
        }

        if (a is null || b is null || a.Length != b.Length)
        {
            return false;
        }

        for (var i = 0; i < a.Length; i++)
        {
            if (!string.Equals(a[i].Caption, b[i].Caption, StringComparison.Ordinal))
            {
                return false;
            }

            for (var si = 0; si < AppConstants.MaxCollageSlots; si++)
            {
                var sa = SlotAccessor.GetSlot(a[i], si);
                var sb = SlotAccessor.GetSlot(b[i], si);
                if (!sa.Equals(sb))
                {
                    return false;
                }
            }
        }

        return true;
    }
}
