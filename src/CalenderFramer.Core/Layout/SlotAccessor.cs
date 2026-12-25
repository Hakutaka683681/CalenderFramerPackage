using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Layout;

/// <summary>
/// 均質 Slots[4] モデルの正規化・取得・内容判定、および v1 形式（photoId + extraSlots）の無損失移行を提供する。
/// </summary>
public static class SlotAccessor
{
    public static PhotoSlot[] CreateEmptySlots(int count = AppConstants.MaxCollageSlots)
    {
        return SheetAssignment.CreateEmptySlots(Math.Max(1, count));
    }

    public static PhotoSlot[] NormalizeSlots(
        IReadOnlyList<PhotoSlot?>? rawSlots,
        int count = AppConstants.MaxCollageSlots,
        IReadOnlySet<string>? validIds = null)
    {
        var size = Math.Max(1, count);
        var slots = CreateEmptySlots(size);
        if (rawSlots is null)
        {
            return slots;
        }

        var limit = Math.Min(size, rawSlots.Count);
        for (var i = 0; i < limit; i++)
        {
            var src = rawSlots[i];
            if (src is null)
            {
                continue;
            }

            slots[i] = new PhotoSlot(
                PickValidId(src.PhotoId, validIds),
                src.PhotoTransform.Normalize());
        }

        return slots;
    }

    public static PhotoSlot[] MigrateV1ToSlots(
        string? v1PhotoId,
        PhotoTransform? v1Transform,
        IReadOnlyList<PhotoSlot?>? v1ExtraSlots = null,
        int count = AppConstants.MaxCollageSlots,
        IReadOnlySet<string>? validIds = null)
    {
        var size = Math.Max(1, count);
        var slots = CreateEmptySlots(size);
        slots[0] = new PhotoSlot(
            PickValidId(v1PhotoId, validIds),
            (v1Transform ?? PhotoTransform.Default).Normalize());

        if (v1ExtraSlots is not null)
        {
            var limit = Math.Min(size - 1, v1ExtraSlots.Count);
            for (var i = 0; i < limit; i++)
            {
                var es = v1ExtraSlots[i];
                if (es is null)
                {
                    continue;
                }

                slots[i + 1] = new PhotoSlot(
                    PickValidId(es.PhotoId, validIds),
                    es.PhotoTransform.Normalize());
            }
        }

        return slots;
    }

    public static PhotoSlot GetSlot(IReadOnlyList<PhotoSlot>? slots, int slotIndex = 0)
    {
        var idx = Math.Max(0, slotIndex);
        if (slots is null || idx >= slots.Count || slots[idx] is null)
        {
            return PhotoSlot.CreateEmpty();
        }

        return slots[idx].Normalize();
    }

    public static PhotoSlot GetSlot(SheetAssignment? assignment, int slotIndex = 0) =>
        GetSlot(assignment?.Slots, slotIndex);

    public static PhotoSlot GetSlot(CalendarSheet? sheet, int slotIndex = 0) =>
        GetSlot(sheet?.Slots, slotIndex);

    public static bool HasAnyPhoto(IReadOnlyList<PhotoSlot>? slots, int slotCount = AppConstants.MaxCollageSlots)
    {
        if (slots is null)
        {
            return false;
        }

        var limit = Math.Min(Math.Max(0, slotCount), slots.Count);
        for (var i = 0; i < limit; i++)
        {
            if (!string.IsNullOrEmpty(slots[i]?.PhotoId))
            {
                return true;
            }
        }

        return false;
    }

    public static bool HasAnyPhoto(SheetAssignment? assignment, int slotCount = AppConstants.MaxCollageSlots) =>
        HasAnyPhoto(assignment?.Slots, slotCount);

    public static bool HasAnyPhoto(CalendarSheet? sheet, int slotCount = AppConstants.MaxCollageSlots) =>
        HasAnyPhoto(sheet?.Slots, slotCount);

    public static bool HasAnyContent(SheetAssignment? assignment)
    {
        if (assignment is null)
        {
            return false;
        }

        return HasAnyPhoto(assignment.Slots, AppConstants.MaxCollageSlots)
            || !string.IsNullOrWhiteSpace(assignment.Caption);
    }

    public static bool HasAnyContent(CalendarSheet? sheet)
    {
        if (sheet is null)
        {
            return false;
        }

        return HasAnyPhoto(sheet.Slots, AppConstants.MaxCollageSlots)
            || !string.IsNullOrWhiteSpace(sheet.Caption);
    }

    public static SheetAssignment CloneAssignment(SheetAssignment? item, IReadOnlySet<string>? validIds = null)
    {
        return new SheetAssignment(
            NormalizeSlots(item?.Slots, AppConstants.MaxCollageSlots, validIds),
            item?.Caption ?? string.Empty);
    }

    public static SheetAssignment CloneAssignment(CalendarSheet? sheet, IReadOnlySet<string>? validIds = null)
    {
        return new SheetAssignment(
            NormalizeSlots(sheet?.Slots, AppConstants.MaxCollageSlots, validIds),
            sheet?.Caption ?? string.Empty);
    }

    private static string? PickValidId(string? id, IReadOnlySet<string>? validIds)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        if (validIds is not null && !validIds.Contains(id))
        {
            return null;
        }

        return id;
    }
}
