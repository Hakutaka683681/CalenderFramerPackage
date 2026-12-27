namespace CalenderFramer.Application.Abstractions;

public sealed record DraftSaveResult(
    int PhotoCount,
    DateTimeOffset SavedAtUtc);
