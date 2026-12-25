using System.Text;
using CalenderFramer.Core.Models;
using CalenderFramer.Infrastructure.Fonts;
using SkiaSharp;

namespace CalenderFramer.Infrastructure.Rendering;

/// <summary>
/// 同梱フォントと Rune フォールバックを用いた実測幅フィット＆文字描画ヘルパー。
/// </summary>
public sealed class SkiaTextDrawer
{
    private readonly BundledFontProvider _fontProvider;

    public SkiaTextDrawer(BundledFontProvider fontProvider)
    {
        _fontProvider = fontProvider;
    }

    public float FitFontSizePx(
        string? text,
        float maxWidthPx,
        float baseFontPx,
        FontStyleId style,
        int weight,
        float minPx = 3f)
    {
        var safeBase = Math.Max(minPx, baseFontPx);
        if (string.IsNullOrEmpty(text) || maxWidthPx <= 0f)
        {
            return safeBase;
        }

        var limit = maxWidthPx * 0.92f;
        var w1 = MeasureTextWidth(text, safeBase, style, weight);
        if (w1 <= limit || w1 <= 0f)
        {
            return safeBase;
        }

        var scaled = Math.Max(minPx, safeBase * (limit / w1));
        var w2 = MeasureTextWidth(text, scaled, style, weight);
        if (w2 > limit && w2 > 0f)
        {
            scaled = Math.Max(minPx, scaled * (limit / w2));
        }

        return scaled;
    }

    public float MeasureTextWidth(string text, float fontSizePx, FontStyleId style, int weight)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0f;
        }

        using var paint = CreateTextPaint(fontSizePx, SKColors.Black, weight);
        var total = 0f;
        foreach (var (runText, typeface) in EnumerateRuns(text, style, weight))
        {
            paint.Typeface = typeface;
            total += paint.MeasureText(runText);
        }

        return total;
    }

    public void DrawAlignedMiddleText(
        SKCanvas canvas,
        string? text,
        float anchorX,
        float centerY,
        float fontSizePx,
        HorizontalTextAlign align,
        FontStyleId style,
        int weight,
        SKColor color)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        using var paint = CreateTextPaint(fontSizePx, color, weight);
        var runs = EnumerateRuns(text, style, weight).ToArray();
        if (runs.Length == 0)
        {
            return;
        }

        var totalWidth = 0f;
        var runWidths = new float[runs.Length];
        for (var i = 0; i < runs.Length; i++)
        {
            paint.Typeface = runs[i].Typeface;
            var w = paint.MeasureText(runs[i].Text);
            runWidths[i] = w;
            totalWidth += w;
        }

        var startX = align switch
        {
            HorizontalTextAlign.Center => anchorX - (totalWidth / 2f),
            HorizontalTextAlign.Right => anchorX - totalWidth,
            _ => anchorX
        };

        var primaryTypeface = _fontProvider.GetPrimaryTypeface(style, weight);
        paint.Typeface = primaryTypeface;
        paint.GetFontMetrics(out var metrics);
        var baselineY = centerY - ((metrics.Ascent + metrics.Descent) / 2f);

        var cursorX = startX;
        for (var i = 0; i < runs.Length; i++)
        {
            paint.Typeface = runs[i].Typeface;
            canvas.DrawText(runs[i].Text, cursorX, baselineY, paint);
            cursorX += runWidths[i];
        }
    }

    private static SKPaint CreateTextPaint(float fontSizePx, SKColor color, int weight)
    {
        return new SKPaint
        {
            Color = color,
            TextSize = Math.Max(0.5f, fontSizePx),
            IsAntialias = true,
            SubpixelText = true,
            LcdRenderText = false,
            FakeBoldText = weight >= 800
        };
    }

    private IEnumerable<(string Text, SKTypeface Typeface)> EnumerateRuns(
        string text,
        FontStyleId style,
        int weight)
    {
        SKTypeface? current = null;
        var sb = new StringBuilder();

        foreach (var rune in text.EnumerateRunes())
        {
            var tf = _fontProvider.ResolveTypefaceForRune(rune, style, weight);
            if (current is not null && !ReferenceEquals(current, tf))
            {
                yield return (sb.ToString(), current);
                sb.Clear();
            }

            current = tf;
            sb.Append(rune.ToString());
        }

        if (current is not null && sb.Length > 0)
        {
            yield return (sb.ToString(), current);
        }
    }
}
