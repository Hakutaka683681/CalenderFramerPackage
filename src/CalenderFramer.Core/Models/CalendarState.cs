using CalenderFramer.Core.Calendar;

namespace CalenderFramer.Core.Models;

public sealed class CalendarState
{
    public int Year { get; set; } = 2027;
    public int StartMonth { get; set; } = 1;
    public CalendarMode Mode { get; set; } = CalendarMode.Mode1M;
    public EditingTarget EditingTarget { get; set; } = EditingTarget.Sheet;
    public int SelectedSheetIndex { get; set; } = 0;
    public int SelectedSlotIndex { get; set; } = 0;
    public InspectorTab ActiveTab { get; set; } = InspectorTab.Canvas;
    public CoverConfig Cover { get; set; } = new();
    public ViewConfig View { get; set; } = new();
    public CanvasConfig Canvas { get; set; } = new();
    public LabelConfig Label { get; set; } = new();
    public LayoutConfig Layout { get; set; } = new();
    public Dictionary<string, PhotoAssetMeta> PhotoAssets { get; set; } = new(StringComparer.Ordinal);
    public List<string> PhotoOrder { get; set; } = [];
    public Dictionary<CalendarMode, SheetAssignment[]?> AssignmentsByMode { get; set; } = new();
    public List<CalendarSheet> Sheets { get; set; } = [];

    public CalendarState CloneForExport()
    {
        var copy = new CalendarState
        {
            Year = Year,
            StartMonth = StartMonth,
            Mode = Mode,
            EditingTarget = EditingTarget,
            SelectedSheetIndex = SelectedSheetIndex,
            SelectedSlotIndex = SelectedSlotIndex,
            ActiveTab = ActiveTab,
            Cover = Cover.Clone(),
            View = View.Clone(),
            Canvas = Canvas.Clone(),
            Label = Label.Clone(),
            Layout = Layout.Clone(),
            PhotoAssets = new Dictionary<string, PhotoAssetMeta>(PhotoAssets, StringComparer.Ordinal),
            PhotoOrder = [.. PhotoOrder],
            Sheets = Sheets.Select(static s => new CalendarSheet(
                id: s.Id,
                sheetIndex: s.SheetIndex,
                months: s.Months.ToArray(),
                slots: s.Slots.Select(static sl => new PhotoSlot(sl.PhotoId, sl.PhotoTransform.Normalize())).ToArray(),
                caption: s.Caption)).ToList()
        };

        foreach (var (mode, arr) in AssignmentsByMode)
        {
            copy.AssignmentsByMode[mode] = arr?
                .Select(static a => new SheetAssignment
                {
                    Slots = a.Slots.Select(static sl => new PhotoSlot(sl.PhotoId, sl.PhotoTransform.Normalize())).ToArray(),
                    Caption = a.Caption
                })
                .ToArray();
        }

        return copy;
    }

    public static CalendarState CreateInitial()
    {
        var initial1M = Enumerable.Range(0, 12).Select(_ => SheetAssignment.CreateEmpty()).ToArray();
        return new CalendarState
        {
            AssignmentsByMode = new Dictionary<CalendarMode, SheetAssignment[]?>
            {
                [CalendarMode.Mode1M] = initial1M,
                [CalendarMode.Mode2M] = null,
                [CalendarMode.Mode3M] = null
            },
            Sheets = CalendarGenerator.BuildSheetsForMode(CalendarMode.Mode1M, initial1M, 1).ToList()
        };
    }
}
