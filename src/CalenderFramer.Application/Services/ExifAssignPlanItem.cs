namespace CalenderFramer.Application.Services;

public sealed record ExifAssignPlanItem(
    int SheetIndex,
    int SlotIndex,
    string PhotoId,
    int Month,
    string DateStr);
