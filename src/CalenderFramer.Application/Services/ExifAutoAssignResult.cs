namespace CalenderFramer.Application.Services;

public sealed record ExifAutoAssignResult(
    int Assigned,
    int TotalWithExif,
    IReadOnlyList<ExifAssignPlanItem> Details);
