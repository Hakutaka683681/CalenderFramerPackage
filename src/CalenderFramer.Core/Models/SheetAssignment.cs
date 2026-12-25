using CalenderFramer.Core.Constants;

namespace CalenderFramer.Core.Models;

/// <summary>
/// 均質 4 枠（Slots[4]）とキャプションを保持するシート割当モデル。
/// </summary>
public sealed class SheetAssignment
{
    public PhotoSlot[] Slots { get; set; }
    public string Caption { get; set; }

    public SheetAssignment(PhotoSlot[]? slots = null, string caption = "")
    {
        Slots = CreateNormalizedSlots(slots);
        Caption = caption ?? string.Empty;
    }

    public static SheetAssignment CreateEmpty() => new();

    public SheetAssignment Clone() => new(Slots, Caption);

    public static PhotoSlot[] CreateEmptySlots(int count = AppConstants.MaxCollageSlots)
    {
        var arr = new PhotoSlot[count];
        for (var i = 0; i < count; i++)
        {
            arr[i] = PhotoSlot.CreateEmpty();
        }

        return arr;
    }

    private static PhotoSlot[] CreateNormalizedSlots(PhotoSlot[]? source)
    {
        var result = CreateEmptySlots(AppConstants.MaxCollageSlots);
        if (source is null)
        {
            return result;
        }

        var limit = Math.Min(source.Length, result.Length);
        for (var i = 0; i < limit; i++)
        {
            result[i] = (source[i] ?? PhotoSlot.CreateEmpty()).Normalize();
        }

        return result;
    }
}
