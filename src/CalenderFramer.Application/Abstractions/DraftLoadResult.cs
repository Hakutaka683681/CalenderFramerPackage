using CalenderFramer.Application.State;

namespace CalenderFramer.Application.Abstractions;

public sealed record DraftLoadResult(
    DateTimeOffset SavedAtUtc,
    StateSnapshot Snapshot,
    IReadOnlyList<DraftPhotoMetaRecord> PhotoMeta,
    IReadOnlyDictionary<string, string> ResolvedPhotoFilePaths);
