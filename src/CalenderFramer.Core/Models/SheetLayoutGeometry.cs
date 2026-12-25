namespace CalenderFramer.Core.Models;

public sealed record SheetLayoutGeometry(
    RectMm PhotoFrame,
    PhotoFrameStyle PhotoStyle,
    IReadOnlyList<PhotoSlotLayout> PhotoSlots,
    CaptionLayout? CaptionRect,
    RectMm CalendarArea,
    IReadOnlyList<CalendarBlockGeometry> Blocks);
