namespace CalenderFramer.Application.Abstractions;

public sealed record DraftRestoreResult(
    int RestoredCount,
    int SkippedCount,
    IReadOnlyList<DraftPhotoMetaRecord>? MissingPhotos = null);
