using System.Globalization;
using System.Text.RegularExpressions;
using CalenderFramer.Core.Layout;
using SkiaSharp;

namespace CalenderFramer.Infrastructure.Rendering;

public static partial class SkiaColorParser
{
    public static SKColor Parse(string? colorText, SKColor? fallback = null)
    {
        var defaultColor = fallback ?? SKColors.White;
        if (string.IsNullOrWhiteSpace(colorText))
        {
            return defaultColor;
        }

        var trimmed = colorText.Trim();
        var rgbaMatch = RgbaRegex().Match(trimmed);
        if (rgbaMatch.Success)
        {
            var r = ParseByteChannel(rgbaMatch.Groups[1].Value);
            var g = ParseByteChannel(rgbaMatch.Groups[2].Value);
            var b = ParseByteChannel(rgbaMatch.Groups[3].Value);
            var a = rgbaMatch.Groups[4].Success
                ? (byte)Math.Clamp((int)Math.Round(double.Parse(rgbaMatch.Groups[4].Value, CultureInfo.InvariantCulture) * 255.0), 0, 255)
                : (byte)255;
            return new SKColor(r, g, b, a);
        }

        if (HexColor.IsValid(trimmed))
        {
            var (r, g, b) = HexColor.ParseRgb(trimmed);
            return new SKColor(r, g, b, 255);
        }

        return defaultColor;
    }

    public static SKColor WithAlpha(SKColor color, double alpha01)
    {
        var a = (byte)Math.Clamp((int)Math.Round(alpha01 * 255.0), 0, 255);
        return color.WithAlpha(a);
    }

    private static byte ParseByteChannel(string value)
    {
        var parsed = double.Parse(value, CultureInfo.InvariantCulture);
        return (byte)Math.Clamp((int)Math.Round(parsed), 0, 255);
    }

    [GeneratedRegex(@"^rgba?\(\s*([\d.]+)\s*,\s*([\d.]+)\s*,\s*([\d.]+)(?:\s*,\s*([\d.]+))?\s*\)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RgbaRegex();
}
