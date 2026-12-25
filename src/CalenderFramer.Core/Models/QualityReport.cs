namespace CalenderFramer.Core.Models;

public sealed record QualityReport(
    int TotalSheets,
    int OkCount,
    int WarnCount,
    int DangerCount,
    int EmptyCount,
    IReadOnlyList<QualityCheckItem> Items);
