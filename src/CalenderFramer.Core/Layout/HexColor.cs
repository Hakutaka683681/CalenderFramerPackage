using System.Text.RegularExpressions;

namespace CalenderFramer.Core.Layout;

/// <summary>
/// HEX カラーコードを常に #RRGGBB 大文字 7 文字形式へ正規化して保持する値オブジェクト。
/// </summary>
public readonly partial record struct HexColor
{
    public static readonly HexColor White = new("#FFFFFF");

    public string Value { get; }

    public HexColor(string? value, string fallback = "#FFFFFF")
    {
        Value = Normalize(value, fallback);
    }

    public static implicit operator string(HexColor color) => color.Value;

    public override string ToString() => Value;

    public static bool IsValid(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        return Hex6Regex().IsMatch(trimmed) || Hex3Regex().IsMatch(trimmed);
    }

    /// <summary>
    /// HEX カラー文字列を #RRGGBB 大文字 7 文字へ厳密正規化する（不正値は fallback へ退避）。
    /// </summary>
    public static string Normalize(string? value, string fallback = "#FFFFFF")
    {
        var safeFallback = ResolveFallback(fallback);
        if (value is null)
        {
            return safeFallback;
        }

        var trimmed = value.Trim();
        if (Hex6Regex().IsMatch(trimmed))
        {
            return trimmed.ToUpperInvariant();
        }

        if (Hex3Regex().IsMatch(trimmed))
        {
            var r = trimmed[1];
            var g = trimmed[2];
            var b = trimmed[3];
            return string.Create(7, (r, g, b), static (span, chars) =>
            {
                span[0] = '#';
                span[1] = char.ToUpperInvariant(chars.r);
                span[2] = char.ToUpperInvariant(chars.r);
                span[3] = char.ToUpperInvariant(chars.g);
                span[4] = char.ToUpperInvariant(chars.g);
                span[5] = char.ToUpperInvariant(chars.b);
                span[6] = char.ToUpperInvariant(chars.b);
            });
        }

        return safeFallback;
    }

    public static (byte R, byte G, byte B) ParseRgb(string? value, string fallback = "#FFFFFF")
    {
        var hex = Normalize(value, fallback);
        var r = Convert.ToByte(hex.Substring(1, 2), 16);
        var g = Convert.ToByte(hex.Substring(3, 2), 16);
        var b = Convert.ToByte(hex.Substring(5, 2), 16);
        return (r, g, b);
    }

    private static string ResolveFallback(string? fallback)
    {
        if (fallback is not null)
        {
            var trimmed = fallback.Trim();
            if (Hex6Regex().IsMatch(trimmed))
            {
                return trimmed.ToUpperInvariant();
            }

            if (Hex3Regex().IsMatch(trimmed))
            {
                var r = trimmed[1];
                var g = trimmed[2];
                var b = trimmed[3];
                return $"#{r}{r}{g}{g}{b}{b}".ToUpperInvariant();
            }
        }

        return "#FFFFFF";
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$", RegexOptions.CultureInvariant)]
    private static partial Regex Hex6Regex();

    [GeneratedRegex("^#[0-9a-fA-F]{3}$", RegexOptions.CultureInvariant)]
    private static partial Regex Hex3Regex();
}
