using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using SkiaSharp;

namespace CalenderFramer.Infrastructure.Rendering;

/// <summary>
/// カレンダーブロック（月見出し・区切り線・曜日・6 週日付・祝日名）およびキャプションを描画する。
/// </summary>
public sealed class SkiaCalendarDrawer
{
    private readonly SkiaTextDrawer _textDrawer;

    public SkiaCalendarDrawer(SkiaTextDrawer textDrawer)
    {
        _textDrawer = textDrawer;
    }

    public void DrawCalendarBlocks(
        SKCanvas canvas,
        SheetLayoutGeometry geom,
        CalendarState state,
        float pxPerMm,
        bool drawSeparators = true)
    {
        foreach (var blk in geom.Blocks)
        {
            var m = LayoutEngine.ComputeBlockRenderModel(blk, state);

            var headerPx = _textDrawer.FitFontSizePx(
                m.Header.Text,
                (float)(m.Header.MaxWidthMm * pxPerMm),
                (float)(m.Header.BaseFontSizeMm * pxPerMm),
                m.FontStyle,
                700,
                Math.Max(0.35f, 0.35f * pxPerMm));
            _textDrawer.DrawAlignedMiddleText(
                canvas,
                m.Header.Text,
                (float)(m.Header.XMm * pxPerMm),
                (float)(m.Header.YMm * pxPerMm),
                headerPx,
                m.HeaderAlign,
                m.FontStyle,
                700,
                SkiaColorParser.Parse(m.Header.Color, new SKColor(0x1E, 0x29, 0x3B)));

            if (drawSeparators && m.Separator is not null)
            {
                using var sepPaint = new SKPaint
                {
                    Style = SKPaintStyle.Stroke,
                    Color = new SKColor(0x64, 0x74, 0x8B, 89),
                    StrokeWidth = Math.Max(0.25f, 0.22f * pxPerMm),
                    IsAntialias = true
                };
                var sy = (float)(m.Separator.YMm * pxPerMm);
                canvas.DrawLine(
                    (float)(m.Separator.X1Mm * pxPerMm),
                    sy,
                    (float)(m.Separator.X2Mm * pxPerMm),
                    sy,
                    sepPaint);
            }

            foreach (var wd in m.Weekdays)
            {
                var wPx = _textDrawer.FitFontSizePx(
                    wd.Text,
                    (float)(wd.MaxWidthMm * pxPerMm),
                    (float)(wd.BaseFontSizeMm * pxPerMm),
                    m.FontStyle,
                    700,
                    Math.Max(0.3f, 0.3f * pxPerMm));
                _textDrawer.DrawAlignedMiddleText(
                    canvas,
                    wd.Text,
                    (float)(wd.XMm * pxPerMm),
                    (float)(wd.YMm * pxPerMm),
                    wPx,
                    m.DayAlign,
                    m.FontStyle,
                    700,
                    SkiaColorParser.Parse(wd.Color, new SKColor(0x1E, 0x29, 0x3B)));
            }

            foreach (var day in m.Days)
            {
                var cx = (float)(day.XMm * pxPerMm);
                var cy = (float)(day.YMm * pxPerMm);
                var dayColor = SkiaColorParser.Parse(day.Color, new SKColor(0x1E, 0x29, 0x3B));
                var dayPx = Math.Max(0.3f, (float)(day.FontSizeMm * pxPerMm));

                _textDrawer.DrawAlignedMiddleText(
                    canvas,
                    day.Text,
                    cx,
                    cy,
                    dayPx,
                    m.DayAlign,
                    m.FontStyle,
                    500,
                    dayColor);

                if (day.ShowHolidayName)
                {
                    var hPx = _textDrawer.FitFontSizePx(
                        day.HolidayName,
                        (float)(day.HolidayMaxWidthMm * pxPerMm),
                        Math.Max(0.25f, (float)(day.HolidayBaseFontSizeMm * pxPerMm)),
                        m.FontStyle,
                        600,
                        Math.Max(0.25f, 0.28f * pxPerMm));
                    _textDrawer.DrawAlignedMiddleText(
                        canvas,
                        day.HolidayName,
                        cx,
                        (float)(day.HolidayYMm * pxPerMm),
                        hPx,
                        m.DayAlign,
                        m.FontStyle,
                        600,
                        dayColor);
                }
            }
        }
    }

    public void DrawCaption(
        SKCanvas canvas,
        CaptionLayout? captionRect,
        string? text,
        CalendarState state,
        float pxPerMm)
    {
        if (captionRect is null || string.IsNullOrEmpty(text))
        {
            return;
        }

        const double padMm = 0.6;
        var align = state.Layout.CaptionAlign;
        var xMm = align switch
        {
            HorizontalTextAlign.Center => captionRect.X + (captionRect.W / 2.0),
            HorizontalTextAlign.Right => captionRect.X + captionRect.W - padMm,
            _ => captionRect.X + padMm
        };
        var yMm = captionRect.Y + (captionRect.H / 2.0);
        var maxWPx = Math.Max(2f * pxPerMm, (float)((captionRect.W - (padMm * 2.0)) * pxPerMm));
        var basePx = Math.Max(0.35f, (float)(captionRect.FontSizeMm * pxPerMm));
        var drawnPx = _textDrawer.FitFontSizePx(text, maxWPx, basePx, state.Label.FontStyle, 500, Math.Max(0.3f, 0.3f * pxPerMm));
        var color = SkiaColorParser.WithAlpha(SkiaColorParser.Parse(state.Label.WeekdayColor, new SKColor(0x33, 0x41, 0x55)), 0.82);

        _textDrawer.DrawAlignedMiddleText(
            canvas,
            text,
            (float)(xMm * pxPerMm),
            (float)(yMm * pxPerMm),
            drawnPx,
            align,
            state.Label.FontStyle,
            500,
            color);
    }
}
