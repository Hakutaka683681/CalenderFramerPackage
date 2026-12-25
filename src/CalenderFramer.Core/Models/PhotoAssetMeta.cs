namespace CalenderFramer.Core.Models;

public sealed record PhotoAssetMeta(
    string Id,
    string Name,
    int NaturalWidth,
    int NaturalHeight,
    ExifDateInfo? ExifDate = null,
    string? OriginalFilePath = null);
