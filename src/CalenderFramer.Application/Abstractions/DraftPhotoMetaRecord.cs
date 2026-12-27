using CalenderFramer.Core.Models;

namespace CalenderFramer.Application.Abstractions;

public sealed record DraftPhotoMetaRecord(
    string Id,
    string Name,
    int NaturalWidth,
    int NaturalHeight,
    ExifDateInfo? ExifDate,
    string? OriginalFilePath,
    string? CachedFileName);
