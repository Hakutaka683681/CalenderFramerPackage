namespace CalenderFramer.Core.Models;

public sealed record BlockWeekdayRenderItem(
    int Col,
    string Text,
    double XMm,
    double YMm,
    double BaseFontSizeMm,
    double MaxWidthMm,
    string Color);
