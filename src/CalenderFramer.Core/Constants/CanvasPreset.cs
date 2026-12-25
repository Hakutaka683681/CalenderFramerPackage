namespace CalenderFramer.Core.Constants;

public sealed record CanvasPreset(
    string Id,
    string ShortLabel,
    string Label,
    double WidthMm,
    double HeightMm,
    double BleedMm = 0.0);
