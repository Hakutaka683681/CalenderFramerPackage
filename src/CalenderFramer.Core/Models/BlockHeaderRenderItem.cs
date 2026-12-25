namespace CalenderFramer.Core.Models;

public sealed record BlockHeaderRenderItem(
    string Text,
    double XMm,
    double YMm,
    double BaseFontSizeMm,
    double MaxWidthMm,
    string Color);
