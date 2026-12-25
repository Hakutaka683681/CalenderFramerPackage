namespace CalenderFramer.Application.Services;

public sealed record PoolAssignItem(
    bool IsCover,
    int SheetIndex,
    int SlotIndex,
    string PhotoId);
