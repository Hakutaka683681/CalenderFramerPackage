namespace CalenderFramer.Core.Models;

/// <summary>
/// 写真の配置・回転・色調補正を保持する 8 パラメータ値オブジェクト。
/// </summary>
public sealed record PhotoTransform
{
    public PhotoFitMode FitMode { get; init; } = PhotoFitMode.Cover;
    public double Zoom { get; init; } = 1.0;
    public double OffsetX { get; init; } = 0.0;
    public double OffsetY { get; init; } = 0.0;
    public double Brightness { get; init; } = 1.0;
    public double Contrast { get; init; } = 1.0;
    public double Saturation { get; init; } = 1.0;
    public int RotationDeg { get; init; } = 0;

    public static PhotoTransform Default { get; } = new();

    public static int NormalizeRotationDeg(double deg)
    {
        if (!double.IsFinite(deg))
        {
            return 0;
        }

        // JS Math.round(n / 90) * 90 に合わせる
        var snapped = (int)Math.Floor((deg / 90.0) + 0.5) * 90;
        return ((snapped % 360) + 360) % 360;
    }

    public PhotoTransform Normalize() => new()
    {
        FitMode = FitMode == PhotoFitMode.Contain ? PhotoFitMode.Contain : PhotoFitMode.Cover,
        Zoom = ClampFinite(Zoom, 1.0, 3.0, 1.0),
        OffsetX = ClampFinite(OffsetX, -1.0, 1.0, 0.0),
        OffsetY = ClampFinite(OffsetY, -1.0, 1.0, 0.0),
        Brightness = ClampFinite(Brightness, 0.5, 1.5, 1.0),
        Contrast = ClampFinite(Contrast, 0.5, 1.5, 1.0),
        Saturation = ClampFinite(Saturation, 0.0, 2.0, 1.0),
        RotationDeg = NormalizeRotationDeg(RotationDeg)
    };

    private static double ClampFinite(double value, double min, double max, double fallback)
    {
        return double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
    }
}
