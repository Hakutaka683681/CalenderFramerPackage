using CalenderFramer.Core.Models;
using SkiaSharp;

namespace CalenderFramer.Infrastructure.Rendering;

/// <summary>
/// 表紙のオーバーレイ暗幕帯・年号・アクセント線・タイトル・サブタイトルを描画する。
/// </summary>
public sealed class SkiaCoverDrawer
{
    private readonly SkiaTextDrawer _textDrawer;

    public SkiaCoverDrawer(SkiaTextDrawer textDrawer)
    {
        _textDrawer = textDrawer;
    }

    public void DrawCoverOverlayAndText(SKCanvas canvas, CoverLayoutGeometry coverGeom, float pxPerMm)
    {
        if (coverGeom.OverlayBand is not null)
        {
            var ob = coverGeom.OverlayBand;
            using var bandPaint = new SKPaint
            {
                Color = SkiaColorParser.Parse(ob.Fill, new SKColor(0x0F, 0x17, 0x2A, 143)),
                IsAntialias = true
            };
            canvas.DrawRect(
                (float)(ob.X * pxPerMm),
                (float)(ob.Y * pxPerMm),
                (float)(ob.W * pxPerMm),
                (float)(ob.H * pxPerMm),
                bandPaint);
        }

        var maxTextWPx = (float)(coverGeom.MaxTextWMm * pxPerMm);
        var textColor = SkiaColorParser.Parse(coverGeom.TextColor, SKColors.White);
        var subtitleColor = SkiaColorParser.Parse(coverGeom.SubtitleColor, textColor);

        if (coverGeom.Year is not null)
        {
            var yPx = _textDrawer.FitFontSizePx(
                coverGeom.Year.Text,
                maxTextWPx,
                (float)(coverGeom.Year.BaseFontSizeMm * pxPerMm),
                coverGeom.FontStyle,
                800,
                Math.Max(0.35f, 0.35f * pxPerMm));
            _textDrawer.DrawAlignedMiddleText(
                canvas,
                coverGeom.Year.Text,
                (float)(coverGeom.Year.XMm * pxPerMm),
                (float)(coverGeom.Year.YMm * pxPerMm),
                yPx,
                HorizontalTextAlign.Center,
                coverGeom.FontStyle,
                800,
                textColor);
        }

        if (coverGeom.AccentLine is not null)
        {
            var al = coverGeom.AccentLine;
            using var accentPaint = new SKPaint
            {
                Color = SkiaColorParser.Parse(coverGeom.AccentColor, new SKColor(0x38, 0xBD, 0xF8)),
                IsAntialias = true
            };
            canvas.DrawRect(
                (float)(al.X1Mm * pxPerMm),
                (float)((al.YMm - (al.HeightMm / 2.0)) * pxPerMm),
                (float)((al.X2Mm - al.X1Mm) * pxPerMm),
                Math.Max(0.3f, (float)(al.HeightMm * pxPerMm)),
                accentPaint);
        }

        if (coverGeom.Title is not null)
        {
            var tPx = _textDrawer.FitFontSizePx(
                coverGeom.Title.Text,
                maxTextWPx,
                (float)(coverGeom.Title.BaseFontSizeMm * pxPerMm),
                coverGeom.FontStyle,
                700,
                Math.Max(0.35f, 0.35f * pxPerMm));
            _textDrawer.DrawAlignedMiddleText(
                canvas,
                coverGeom.Title.Text,
                (float)(coverGeom.Title.XMm * pxPerMm),
                (float)(coverGeom.Title.YMm * pxPerMm),
                tPx,
                HorizontalTextAlign.Center,
                coverGeom.FontStyle,
                700,
                textColor);
        }

        if (coverGeom.Subtitle is not null)
        {
            var sPx = _textDrawer.FitFontSizePx(
                coverGeom.Subtitle.Text,
                maxTextWPx,
                (float)(coverGeom.Subtitle.BaseFontSizeMm * pxPerMm),
                coverGeom.FontStyle,
                500,
                Math.Max(0.3f, 0.3f * pxPerMm));
            _textDrawer.DrawAlignedMiddleText(
                canvas,
                coverGeom.Subtitle.Text,
                (float)(coverGeom.Subtitle.XMm * pxPerMm),
                (float)(coverGeom.Subtitle.YMm * pxPerMm),
                sPx,
                HorizontalTextAlign.Center,
                coverGeom.FontStyle,
                500,
                subtitleColor);
        }
    }
}
