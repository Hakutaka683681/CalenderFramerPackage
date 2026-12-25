using CalenderFramer.Core.Models;
using SkiaSharp;

namespace CalenderFramer.Infrastructure.Rendering;

/// <summary>
/// 3 次ベジェ真円弧近似（K = 0.55228475）による 4 角独立角丸矩形パス生成器。
/// </summary>
public static class SkiaPathHelper
{
    private const float BezierCircleK = 0.55228475f;

    public static SKPath CreateRoundedRectPath(float x, float y, float w, float h, CornerRadiiMm radiiPx)
    {
        var rMax = Math.Max(0f, Math.Min(w / 2f, h / 2f));
        var tl = Math.Clamp((float)radiiPx.TopLeft, 0f, rMax);
        var tr = Math.Clamp((float)radiiPx.TopRight, 0f, rMax);
        var br = Math.Clamp((float)radiiPx.BottomRight, 0f, rMax);
        var bl = Math.Clamp((float)radiiPx.BottomLeft, 0f, rMax);

        var path = new SKPath();
        path.MoveTo(x + tl, y);
        path.LineTo(x + w - tr, y);
        if (tr > 0f)
        {
            path.CubicTo(
                x + w - tr + (tr * BezierCircleK), y,
                x + w, y + tr - (tr * BezierCircleK),
                x + w, y + tr);
        }

        path.LineTo(x + w, y + h - br);
        if (br > 0f)
        {
            path.CubicTo(
                x + w, y + h - br + (br * BezierCircleK),
                x + w - br + (br * BezierCircleK), y + h,
                x + w - br, y + h);
        }

        path.LineTo(x + bl, y + h);
        if (bl > 0f)
        {
            path.CubicTo(
                x + bl - (bl * BezierCircleK), y + h,
                x, y + h - bl + (bl * BezierCircleK),
                x, y + h - bl);
        }

        path.LineTo(x, y + tl);
        if (tl > 0f)
        {
            path.CubicTo(
                x, y + tl - (tl * BezierCircleK),
                x + tl - (tl * BezierCircleK), y,
                x + tl, y);
        }

        path.Close();
        return path;
    }
}
