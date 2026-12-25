namespace CalenderFramer.Core.Models;

public sealed class CalendarSheet
{
    public string Id { get; set; }
    public int SheetIndex { get; set; }
    public IReadOnlyList<int> Months { get; set; }
    public PhotoSlot[] Slots { get; set; }
    public string Caption { get; set; }

    public CalendarSheet(
        string id,
        int sheetIndex,
        IReadOnlyList<int> months,
        PhotoSlot[]? slots = null,
        string caption = "")
    {
        Id = id;
        SheetIndex = sheetIndex;
        Months = months.ToArray();
        Slots = slots is not null ? new SheetAssignment(slots, caption).Slots : SheetAssignment.CreateEmptySlots();
        Caption = caption ?? string.Empty;
    }

    public SheetAssignment ToAssignment() => new(Slots, Caption);
}
