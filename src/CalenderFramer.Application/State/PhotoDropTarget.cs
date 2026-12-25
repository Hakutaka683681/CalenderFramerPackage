using CalenderFramer.Core.Models;

namespace CalenderFramer.Application.State;

public readonly record struct PhotoDropTarget(EditingTarget TargetType, int SheetIndex, int SlotIndex)
{
    public static PhotoDropTarget ForCover() => new(EditingTarget.Cover, -1, 0);

    public static PhotoDropTarget ForSheet(int sheetIndex, int slotIndex = 0) =>
        new(EditingTarget.Sheet, sheetIndex, slotIndex);
}
