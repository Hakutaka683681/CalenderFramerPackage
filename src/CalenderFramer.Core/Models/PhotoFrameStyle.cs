namespace CalenderFramer.Core.Models;

public sealed record PhotoFrameStyle(
    CornerRadiiMm Radii,
    double MaxRadiusMm,
    double BorderWidthMm,
    string BorderColor,
    EdgeFlags Edges,
    bool IsFullBorder);
