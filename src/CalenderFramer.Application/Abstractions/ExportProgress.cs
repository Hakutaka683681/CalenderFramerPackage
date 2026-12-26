namespace CalenderFramer.Application.Abstractions;

public sealed record ExportProgress(
    int CompletedSteps,
    int TotalSteps,
    string Message);
