using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Layout;

/// <summary>
/// mm / px / pt の単位変換・PDF 座標変換・安全キャンバス上限チェックを提供する。
/// </summary>
public static class Units
{
    public const double MmPerInch = 25.4;
    public const double PtPerInch = 72.0;

    /// <summary>
    /// JS の Math.round と同一（正値で .5 を切り上げ）で mm を px へ変換する。
    /// </summary>
    public static int MmToPx(double mm, int dpi)
    {
        return Math.Max(1, (int)Math.Floor((mm / MmPerInch) * dpi + 0.5));
    }

    public static double PxToMm(double px, int dpi)
    {
        return (px / dpi) * MmPerInch;
    }

    public static double MmToPt(double mm)
    {
        return (mm / MmPerInch) * PtPerInch;
    }

    public static double ToPdfRectY(double topYMm, double heightMm, double pageHeightMm)
    {
        return MmToPt(pageHeightMm - topYMm - heightMm);
    }

    public static double ClampMm(double val)
    {
        if (!double.IsFinite(val))
        {
            return AppConstants.MinMm;
        }

        return Math.Clamp(val, AppConstants.MinMm, AppConstants.MaxMm);
    }

    /// <summary>
    /// キャンバス上限に収まる安全なスケール付きピクセル寸法を算出する。
    /// </summary>
    public static SafeCanvasSize GetSafeCanvasSize(
        double widthMm,
        double heightMm,
        int dpi,
        int maxCanvasDim = AppConstants.MaxCanvasDim,
        long maxCanvasPixels = AppConstants.MaxCanvasPixels)
    {
        var rawW = MmToPx(widthMm, dpi);
        var rawH = MmToPx(heightMm, dpi);
        var scale = 1.0;

        if (rawW > maxCanvasDim)
        {
            scale = Math.Min(scale, (double)maxCanvasDim / rawW);
        }

        if (rawH > maxCanvasDim)
        {
            scale = Math.Min(scale, (double)maxCanvasDim / rawH);
        }

        var pixels = (double)rawW * rawH * scale * scale;
        if (pixels > maxCanvasPixels)
        {
            scale = Math.Min(scale, Math.Sqrt((double)maxCanvasPixels / ((double)rawW * rawH)));
        }

        var isClamped = scale < 0.9999;
        return new SafeCanvasSize(
            RawW: rawW,
            RawH: rawH,
            WidthPx: Math.Max(1, (int)Math.Floor(rawW * scale)),
            HeightPx: Math.Max(1, (int)Math.Floor(rawH * scale)),
            EffectiveScale: scale,
            IsClamped: isClamped);
    }
}
