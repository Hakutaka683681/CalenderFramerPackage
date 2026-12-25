namespace CalenderFramer.Core.Models;

public sealed record PhotoSlot(string? PhotoId, PhotoTransform PhotoTransform)
{
    public static PhotoSlot CreateEmpty() => new(null, PhotoTransform.Default);

    public PhotoSlot Normalize() => new(
        string.IsNullOrEmpty(PhotoId) ? null : PhotoId,
        PhotoTransform.Normalize());
}
