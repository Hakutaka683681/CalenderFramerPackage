namespace CalenderFramer.Core.Models;

public sealed record PrintGuidesGeometry(
    double BleedMm,
    double SafeMarginMm,
    RectMm TrimRect,
    RectMm SafeRect,
    IReadOnlyList<LineMm> TrimMarks);
