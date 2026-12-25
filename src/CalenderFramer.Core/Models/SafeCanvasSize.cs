namespace CalenderFramer.Core.Models;

public readonly record struct SafeCanvasSize(
    int RawW,
    int RawH,
    int WidthPx,
    int HeightPx,
    double EffectiveScale,
    bool IsClamped);
