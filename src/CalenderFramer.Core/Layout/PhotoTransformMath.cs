using System.Globalization;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Layout;

/// <summary>
/// Cover/Contain 配置、90°回転寸法スワップ、パン/ズーム、実効 DPI 算出および色調フィルタ文字列生成を行う。
/// </summary>
public static class PhotoTransformMath
{
    public static double Clamp(double value, double min, double max) => Math.Clamp(value, min, max);

    public static (int EffW, int EffH, int Rot) GetEffectiveDimensions(int imgW, int imgH, int rotationDeg = 0)
    {
        var rot = PhotoTransform.NormalizeRotationDeg(rotationDeg);
        var safeW = Math.Max(1, imgW);
        var safeH = Math.Max(1, imgH);
        if (rot is 90 or 270)
        {
            return (safeH, safeW, rot);
        }

        return (safeW, safeH, rot);
    }

    public static bool IsIdentityColorFilter(PhotoTransform? transform)
    {
        var t = (transform ?? PhotoTransform.Default).Normalize();
        return Math.Abs(t.Brightness - 1.0) < 0.001
            && Math.Abs(t.Contrast - 1.0) < 0.001
            && Math.Abs(t.Saturation - 1.0) < 0.001;
    }

    public static string BuildCssFilter(PhotoTransform? transform)
    {
        var t = (transform ?? PhotoTransform.Default).Normalize();
        if (IsIdentityColorFilter(t))
        {
            return "none";
        }

        return string.Format(
            CultureInfo.InvariantCulture,
            "brightness({0:F2}) contrast({1:F2}) saturate({2:F2})",
            t.Brightness,
            t.Contrast,
            t.Saturation);
    }

    public static PhotoPlacement ComputePlacement(
        RectMm frame,
        int imgW,
        int imgH,
        PhotoTransform? transform = null)
    {
        var t = (transform ?? PhotoTransform.Default).Normalize();
        var (effW, effH, rot) = GetEffectiveDimensions(imgW, imgH, t.RotationDeg);
        var baseScale = t.FitMode == PhotoFitMode.Contain
            ? Math.Min(frame.W / effW, frame.H / effH)
            : Math.Max(frame.W / effW, frame.H / effH);
        var scale = baseScale * t.Zoom; // mm / srcPx

        var drawnW = effW * scale;
        var drawnH = effH * scale;
        var overflowX = Math.Max(0.0, (drawnW - frame.W) / 2.0);
        var overflowY = Math.Max(0.0, (drawnH - frame.H) / 2.0);

        var drawX = frame.X + ((frame.W - drawnW) / 2.0) + (t.OffsetX * overflowX);
        var drawY = frame.Y + ((frame.H - drawnH) / 2.0) + (t.OffsetY * overflowY);
        var rawW = Math.Max(1, imgW) * scale;
        var rawH = Math.Max(1, imgH) * scale;

        var effectiveDpi = scale > 0.0 ? (int)Math.Floor((Units.MmPerInch / scale) + 0.5) : 0;

        return new PhotoPlacement(
            Scale: scale,
            DrawnW: drawnW,
            DrawnH: drawnH,
            DrawX: drawX,
            DrawY: drawY,
            RawW: rawW,
            RawH: rawH,
            RotationDeg: rot,
            OverflowX: overflowX,
            OverflowY: overflowY,
            EffectiveDpi: effectiveDpi);
    }

    public static (double OffsetX, double OffsetY) DeltaMmToNormalizedOffset(
        double deltaMmX,
        double deltaMmY,
        double overflowX,
        double overflowY,
        double currentOffsetX,
        double currentOffsetY)
    {
        var nextX = overflowX > 1e-6 ? Clamp(currentOffsetX + (deltaMmX / overflowX), -1.0, 1.0) : 0.0;
        var nextY = overflowY > 1e-6 ? Clamp(currentOffsetY + (deltaMmY / overflowY), -1.0, 1.0) : 0.0;
        return (nextX, nextY);
    }

    public static DpiStatus GetDpiStatus(int effectiveDpi, int targetDpi)
    {
        if (effectiveDpi < 150)
        {
            return new DpiStatus(DpiStatusLevel.Danger, $"{effectiveDpi} dpi (解像度不足)");
        }

        if (effectiveDpi < targetDpi * 0.8)
        {
            return new DpiStatus(DpiStatusLevel.Warn, $"{effectiveDpi} dpi (やや低め)");
        }

        return new DpiStatus(DpiStatusLevel.Ok, $"{effectiveDpi} dpi (良好)");
    }
}
