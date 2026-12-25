using System.Collections.Concurrent;
using System.Text;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Infrastructure.Fonts;
using SkiaSharp;

namespace CalenderFramer.Infrastructure.Imaging;

/// <summary>
/// 同梱フォントを用いた SkiaSharp 実測文字幅比率計測器（最大 2,000 件キャッシュ）。
/// </summary>
public sealed class SkiaTextMeasurer : ITextMeasurer
{
    private const int MaxCacheEntries = 2000;
    private const float ProbeSizePx = 100f;

    private readonly BundledFontProvider _fontProvider;
    private readonly ConcurrentDictionary<string, double> _cache = new(StringComparer.Ordinal);

    public SkiaTextMeasurer(BundledFontProvider fontProvider)
    {
        _fontProvider = fontProvider;
    }

    public double MeasureEmRatio(string text, FontStyleId fontStyle, int fontWeight = 600)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0.0;
        }

        var key = $"{fontWeight}|{(int)fontStyle}|{text}";
        if (_cache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var width = 0.0;
        using var paint = new SKPaint
        {
            TextSize = ProbeSizePx,
            IsAntialias = true,
            SubpixelText = true,
            LcdRenderText = false
        };

        foreach (var (runText, typeface) in EnumerateRuns(text, fontStyle, fontWeight))
        {
            paint.Typeface = typeface;
            width += paint.MeasureText(runText);
        }

        var ratio = width / ProbeSizePx;
        if (_cache.Count >= MaxCacheEntries)
        {
            _cache.Clear();
        }

        _cache[key] = ratio;
        return ratio;
    }

    public void ClearCache() => _cache.Clear();

    private IEnumerable<(string Text, SKTypeface Typeface)> EnumerateRuns(
        string text,
        FontStyleId fontStyle,
        int fontWeight)
    {
        SKTypeface? currentTypeface = null;
        var sb = new StringBuilder();

        foreach (var rune in text.EnumerateRunes())
        {
            var tf = _fontProvider.ResolveTypefaceForRune(rune, fontStyle, fontWeight);
            if (currentTypeface is not null && !ReferenceEquals(currentTypeface, tf))
            {
                yield return (sb.ToString(), currentTypeface);
                sb.Clear();
            }

            currentTypeface = tf;
            sb.Append(rune.ToString());
        }

        if (currentTypeface is not null && sb.Length > 0)
        {
            yield return (sb.ToString(), currentTypeface);
        }
    }
}
