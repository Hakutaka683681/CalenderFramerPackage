using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Layout;

/// <summary>
/// プレビュー専用の印刷・断裁枠・安全マージン枠・4 隅 L 字トンボ（計 8 本）の座標を算出する。
/// </summary>
public static class PrintGuidesCalculator
{
    public static PrintGuidesGeometry Compute(CanvasConfig canvasConfig, ViewConfig? viewConfig = null)
    {
        var w = canvasConfig.WidthMm;
        var h = canvasConfig.HeightMm;
        var bleed = Math.Max(0.0, canvasConfig.BleedMm);
        var rawSafe = viewConfig?.SafeMarginMm ?? 3.0;
        var safe = Math.Clamp(double.IsFinite(rawSafe) && rawSafe > 0.0 ? rawSafe : 3.0, 1.0, 15.0);

        var trimRect = new RectMm(
            X: bleed,
            Y: bleed,
            W: Math.Max(0.0, w - (bleed * 2.0)),
            H: Math.Max(0.0, h - (bleed * 2.0)));

        var safeInset = bleed + safe;
        var safeRect = new RectMm(
            X: safeInset,
            Y: safeInset,
            W: Math.Max(0.0, w - (safeInset * 2.0)),
            H: Math.Max(0.0, h - (safeInset * 2.0)));

        var markLen = Math.Clamp(Math.Min(w, h) * 0.04, 2.5, 5.0);
        LineMm[] trimMarks =
        [
            // 左上
            new(trimRect.X, trimRect.Y, trimRect.X + markLen, trimRect.Y),
            new(trimRect.X, trimRect.Y, trimRect.X, trimRect.Y + markLen),
            // 右上
            new(trimRect.Right - markLen, trimRect.Y, trimRect.Right, trimRect.Y),
            new(trimRect.Right, trimRect.Y, trimRect.Right, trimRect.Y + markLen),
            // 左下
            new(trimRect.X, trimRect.Bottom - markLen, trimRect.X, trimRect.Bottom),
            new(trimRect.X, trimRect.Bottom, trimRect.X + markLen, trimRect.Bottom),
            // 右下
            new(trimRect.Right - markLen, trimRect.Bottom, trimRect.Right, trimRect.Bottom),
            new(trimRect.Right, trimRect.Bottom - markLen, trimRect.Right, trimRect.Bottom)
        ];

        return new PrintGuidesGeometry(bleed, safe, trimRect, safeRect, trimMarks);
    }
}
