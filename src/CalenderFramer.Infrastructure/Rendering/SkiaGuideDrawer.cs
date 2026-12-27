using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using SkiaSharp;

namespace CalenderFramer.Infrastructure.Rendering;

/// <summary>
/// プレビュー専用の断裁枠・安全マージン破線・4 隅 L 字トンボ（8 本）を描画する。書き出しには一切使用しない。
/// </summary>
public sealed class SkiaGuideDrawer
{
    private readonly SkiaTextDrawer _textDrawer;

    public SkiaGuideDrawer(SkiaTextDrawer textDrawer)
    {
        _textDrawer = textDrawer;
    }

    public void DrawPrintGuides(SKCanvas canvas, CanvasConfig canvasConfig, ViewConfig viewConfig, float pxPerMm)
    {
        var g = PrintGuidesCalculator.Compute(canvasConfig, viewConfig);
        var strokeBase = Math.Max(0.85f, 0.25f * pxPerMm);

        if (g.TrimRect.W > 0 && g.TrimRect.H > 0)
        {
            using var trimDash = g.BleedMm > 0 ? SKPathEffect.CreateDash([strokeBase * 5f, strokeBase * 2.5f], 0f) : null;
            using var trimPaint = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                Color = new SKColor(0xEC, 0x48, 0x99, 184),
                StrokeWidth = strokeBase * 1.1f,
                IsAntialias = true,
                PathEffect = trimDash
            };
            canvas.DrawRect(
                (float)(g.TrimRect.X * pxPerMm),
                (float)(g.TrimRect.Y * pxPerMm),
                (float)(g.TrimRect.W * pxPerMm),
                (float)(g.TrimRect.H * pxPerMm),
                trimPaint);

            using var markPaint = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                Color = new SKColor(0xEC, 0x48, 0x99, 235),
                StrokeWidth = strokeBase * 1.8f,
                IsAntialias = true
            };
            foreach (var tm in g.TrimMarks)
            {
                canvas.DrawLine(
                    (float)(tm.X1 * pxPerMm),
                    (float)(tm.Y1 * pxPerMm),
                    (float)(tm.X2 * pxPerMm),
                    (float)(tm.Y2 * pxPerMm),
                    markPaint);
            }
        }

        if (g.SafeRect.W > 0 && g.SafeRect.H > 0)
        {
            using var safeDash = SKPathEffect.CreateDash([strokeBase * 4f, strokeBase * 3f], 0f);
            using var safePaint = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                Color = new SKColor(0x0E, 0xA5, 0xE9, 224),
                StrokeWidth = strokeBase * 1.1f,
                IsAntialias = true,
                PathEffect = safeDash
            };
            canvas.DrawRect(
                (float)(g.SafeRect.X * pxPerMm),
                (float)(g.SafeRect.Y * pxPerMm),
                (float)(g.SafeRect.W * pxPerMm),
                (float)(g.SafeRect.H * pxPerMm),
                safePaint);

            var lblMm = Math.Clamp(Math.Min(canvasConfig.WidthMm, canvasConfig.HeightMm) * 0.022, 2.0, 3.4);
            var labelText = g.BleedMm > 0
                ? $"断裁 +{g.BleedMm}mm / 安全 {g.SafeMarginMm}mm"
                : $"安全マージン {g.SafeMarginMm}mm";
            _textDrawer.DrawAlignedMiddleText(
                canvas,
                labelText,
                (float)((g.SafeRect.X + 1.2) * pxPerMm),
                (float)((g.SafeRect.Y + (lblMm * 0.85)) * pxPerMm),
                Math.Max(9f, (float)(lblMm * pxPerMm)),
                HorizontalTextAlign.Left,
                FontStyleId.Gothic,
                700,
                new SKColor(0x02, 0x84, 0xC7, 242));
        }
    }
}
