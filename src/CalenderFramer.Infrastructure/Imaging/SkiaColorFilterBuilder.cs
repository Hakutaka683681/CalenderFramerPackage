using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using SkiaSharp;

namespace CalenderFramer.Infrastructure.Imaging;

/// <summary>
/// W3C CSS Filter Effects 準拠の brightness -> contrast -> saturate 行列合成で SKColorFilter を生成する。
/// </summary>
public static class SkiaColorFilterBuilder
{
    private const float LumaR = 0.2126f;
    private const float LumaG = 0.7152f;
    private const float LumaB = 0.0722f;

    public static SKColorFilter? Create(PhotoTransform? transform)
    {
        var t = (transform ?? PhotoTransform.Default).Normalize();
        if (PhotoTransformMath.IsIdentityColorFilter(t))
        {
            return null;
        }

        var matrix = BuildColorMatrix(t);
        return SKColorFilter.CreateColorMatrix(matrix);
    }

    public static float[] BuildColorMatrix(PhotoTransform transform)
    {
        var t = transform.Normalize();
        var b = (float)t.Brightness;
        var c = (float)t.Contrast;
        var s = (float)t.Saturation;

        var cb = c * b;
        var oneMinusS = 1.0f - s;

        var m00 = (LumaR * oneMinusS) + s;
        var m01 = LumaG * oneMinusS;
        var m02 = LumaB * oneMinusS;

        var m10 = LumaR * oneMinusS;
        var m11 = (LumaG * oneMinusS) + s;
        var m12 = LumaB * oneMinusS;

        var m20 = LumaR * oneMinusS;
        var m21 = LumaG * oneMinusS;
        var m22 = (LumaB * oneMinusS) + s;

        // SkColorFilters::Matrix の平行移動成分は SkiaSharp 2.88.9 では正規化 [0..1] 空間。
        var translate = 0.5f * (1.0f - c);

        return
        [
            m00 * cb, m01 * cb, m02 * cb, 0f, translate,
            m10 * cb, m11 * cb, m12 * cb, 0f, translate,
            m20 * cb, m21 * cb, m22 * cb, 0f, translate,
            0f,       0f,       0f,       1f, 0f
        ];
    }

    /// <summary>
    /// テスト検証用: W3C CSS Filter Effects の b -> c -> s 適用順で RGB 期待値を純粋計算する。
    /// </summary>
    public static (byte R, byte G, byte B) EvaluateW3cFilterRgb(byte r, byte g, byte b, PhotoTransform transform)
    {
        var t = transform.Normalize();
        var rf = r / 255.0;
        var gf = g / 255.0;
        var bf = b / 255.0;

        // 1. brightness
        rf *= t.Brightness;
        gf *= t.Brightness;
        bf *= t.Brightness;

        // 2. contrast
        rf = (rf - 0.5) * t.Contrast + 0.5;
        gf = (gf - 0.5) * t.Contrast + 0.5;
        bf = (bf - 0.5) * t.Contrast + 0.5;

        // 3. saturate (Rec.709)
        var s = t.Saturation;
        var sr = (LumaR + (1.0 - LumaR) * s) * rf + (LumaG * (1.0 - s)) * gf + (LumaB * (1.0 - s)) * bf;
        var sg = (LumaR * (1.0 - s)) * rf + (LumaG + (1.0 - LumaG) * s) * gf + (LumaB * (1.0 - s)) * bf;
        var sb = (LumaR * (1.0 - s)) * rf + (LumaG * (1.0 - s)) * gf + (LumaB + (1.0 - LumaB) * s) * bf;

        static byte ToByte(double v) => (byte)Math.Clamp((int)Math.Round(v * 255.0), 0, 255);
        return (ToByte(sr), ToByte(sg), ToByte(sb));
    }
}
