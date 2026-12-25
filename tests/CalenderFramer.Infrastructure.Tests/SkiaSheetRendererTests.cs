using CalenderFramer.Application.Abstractions;
using CalenderFramer.Core.Calendar;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Infrastructure.Fonts;
using CalenderFramer.Infrastructure.Imaging;
using CalenderFramer.Infrastructure.Rendering;
using FluentAssertions;
using SkiaSharp;
using Xunit;

namespace CalenderFramer.Infrastructure.Tests;

public class SkiaSheetRendererTests
{
    [Theory]
    [InlineData(MonthFormat.JaNum, WeekdayFormat.JaShort, FontStyleId.Gothic, false)]
    [InlineData(MonthFormat.JaTraditional, WeekdayFormat.JaShort, FontStyleId.Mincho, true)]
    [InlineData(MonthFormat.EnShort, WeekdayFormat.EnShort, FontStyleId.Serif, true)]
    [InlineData(MonthFormat.Custom, WeekdayFormat.Custom, FontStyleId.Rounded, false)]
    public void RenderCalendarSheet_DrawsNonBlankHeaderWeekdaysAndAllDays(
        MonthFormat monthFormat,
        WeekdayFormat weekdayFormat,
        FontStyleId fontStyle,
        bool showYear)
    {
        using var fontProvider = new BundledFontProvider();
        using var imageLoader = new SkiaImageLoader();
        var renderer = new SkiaSheetRenderer(fontProvider, imageLoader);

        var state = CalendarState.CreateInitial();
        state.Year = 2027;
        state.Canvas.Dpi = 150;
        state.Label.MonthFormat = monthFormat;
        state.Label.WeekdayFormat = weekdayFormat;
        state.Label.FontStyle = fontStyle;
        state.Label.ShowYearInHeader = showYear;
        state.Label.CustomMonths = ["🌸1月", "2月", "3月", "4月", "5月", "6月", "7月", "8月", "9月", "10月", "11月", "12月"];
        state.Label.CustomWeekdays = ["★", "月", "火", "水", "木", "金", "土"];

        const float pxPerMm = 4f;
        var wPx = (int)Math.Ceiling(state.Canvas.WidthMm * pxPerMm);
        var hPx = (int)Math.Ceiling(state.Canvas.HeightMm * pxPerMm);

        using var bitmap = new SKBitmap(new SKImageInfo(wPx, hPx, SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            renderer.RenderSheetToCanvas(canvas, state.Sheets[0], state, pxPerMm, SheetRenderOptions.Export);
        }

        var geom = LayoutEngine.ComputeSheetLayout(state.Canvas, state.Layout, state.Mode, state.Sheets[0].Months, state.Label);
        var blk = geom.Blocks[0];

        HasNonWhitePixel(bitmap, blk.X * pxPerMm, blk.Y * pxPerMm, blk.W * pxPerMm, (blk.SeparatorY - blk.Y) * pxPerMm)
            .Should().BeTrue($"header should render pixels for {monthFormat}/{fontStyle}");

        for (var col = 0; col < 7; col++)
        {
            HasNonWhitePixel(
                bitmap,
                (blk.GridX + (col * blk.ColW)) * pxPerMm,
                (blk.WeekdayCenterY - blk.WeekdayFontSizeMm) * pxPerMm,
                blk.ColW * pxPerMm,
                blk.WeekdayFontSizeMm * 2.0 * pxPerMm)
                .Should().BeTrue($"weekday col={col} should render pixels");
        }

        var cells = CalendarGenerator.GenerateMonthGrid(2027, 1, WeekStart.Sunday);
        for (var i = 0; i < cells.Length; i++)
        {
            if (!cells[i].Date.HasValue)
            {
                continue;
            }

            var col = i % 7;
            var row = i / 7;
            HasNonWhitePixel(
                bitmap,
                (blk.GridX + (col * blk.ColW)) * pxPerMm,
                (blk.GridY + (row * blk.RowH)) * pxPerMm,
                blk.ColW * pxPerMm,
                blk.RowH * pxPerMm)
                .Should().BeTrue($"day {cells[i].Date} should render pixels");
        }
    }

    [Fact]
    public void RenderMarch2027_DrawsHolidayNumbersAndHolidayNames()
    {
        using var fontProvider = new BundledFontProvider();
        using var imageLoader = new SkiaImageLoader();
        var renderer = new SkiaSheetRenderer(fontProvider, imageLoader);

        var state = CalendarState.CreateInitial();
        state.Year = 2027;
        state.Label.ShowHolidays = true;
        state.Label.ShowHolidayNames = true;

        const float pxPerMm = 4f;
        using var bitmap = new SKBitmap(new SKImageInfo((int)Math.Ceiling(210 * pxPerMm), (int)Math.Ceiling(297 * pxPerMm), SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            renderer.RenderSheetToCanvas(canvas, state.Sheets[2], state, pxPerMm, SheetRenderOptions.Export);
        }

        var geom = LayoutEngine.ComputeSheetLayout(state.Canvas, state.Layout, state.Mode, [3], state.Label);
        var blk = geom.Blocks[0];
        var marGrid = CalendarGenerator.GenerateMonthGrid(2027, 3, WeekStart.Sunday, includeHolidays: true);

        foreach (var targetDay in new[] { 21, 22 })
        {
            var idx = Array.FindIndex(marGrid, c => c.Date == targetDay);
            var col = idx % 7;
            var row = idx / 7;
            var left = (blk.GridX + (col * blk.ColW)) * pxPerMm;
            var top = (blk.GridY + (row * blk.RowH)) * pxPerMm;
            var cw = blk.ColW * pxPerMm;
            var ch = blk.RowH * pxPerMm;

            HasNonWhitePixel(bitmap, left, top + (ch * 0.12), cw, ch * 0.46)
                .Should().BeTrue($"holiday day {targetDay} number band should be visible");
            HasNonWhitePixel(bitmap, left, top + (ch * 0.62), cw, ch * 0.34)
                .Should().BeTrue($"holiday day {targetDay} name band should be visible");
        }
    }

    [Fact]
    public void RenderCover_DrawsVisibleTextForPhotoTopAndFullBleedOverlay()
    {
        using var fontProvider = new BundledFontProvider();
        using var imageLoader = new SkiaImageLoader();
        var renderer = new SkiaSheetRenderer(fontProvider, imageLoader);

        foreach (var style in new[] { CoverLayoutStyle.PhotoTop, CoverLayoutStyle.FullBleedOverlay })
        {
            var state = CalendarState.CreateInitial();
            state.Cover.Enabled = true;
            state.Cover.LayoutStyle = style;
            state.Cover.Title = "日本の四季カレンダー";
            state.Cover.Subtitle = "Photo 2027-2028";
            state.StartMonth = 4;

            const float pxPerMm = 3f;
            using var bitmap = new SKBitmap(new SKImageInfo((int)(210 * pxPerMm), (int)(297 * pxPerMm), SKColorType.Bgra8888, SKAlphaType.Premul));
            using (var canvas = new SKCanvas(bitmap))
            {
                renderer.RenderCoverToCanvas(canvas, state, pxPerMm, SheetRenderOptions.Export);
            }

            var cg = CoverLayoutCalculator.Compute(state.Canvas, state.Layout, state.Cover, state.Label, state.Year, state.StartMonth);
            HasNonWhitePixel(bitmap, cg.TextArea.X * pxPerMm, cg.TextArea.Y * pxPerMm, cg.TextArea.W * pxPerMm, cg.TextArea.H * pxPerMm)
                .Should().BeTrue($"cover text area should render pixels for {style}");
        }
    }

    [Fact]
    public void PrintGuides_AppearInPreviewOnly_NeverInExportedImage()
    {
        using var fontProvider = new BundledFontProvider();
        using var imageLoader = new SkiaImageLoader();
        var renderer = new SkiaSheetRenderer(fontProvider, imageLoader);

        var state = CalendarState.CreateInitial();
        state.Canvas.Dpi = 150;
        state.Layout.ShowSeparators = false;
        state.View.ShowPrintGuides = true;
        state.View.SafeMarginMm = 3;

        // Export bytes MUST keep safe margin edge completely pure white
        var exported = renderer.RenderSheetToImageBytes(state.Sheets[0], state, ExportFormat.Png);
        using var exportBmp = SKBitmap.Decode(exported.Bytes);
        var pxPerMm = exportBmp.Width / state.Canvas.WidthMm;
        var edgeX = (int)Math.Round(3.0 * pxPerMm);
        var edgeY = (int)Math.Round(3.0 * pxPerMm);
        var exportPx = exportBmp.GetPixel(edgeX, edgeY);
        exportPx.Red.Should().Be(255);
        exportPx.Green.Should().Be(255);
        exportPx.Blue.Should().Be(255);

        // Preview canvas MUST render visible print guide pixels along the safe margin edge
        const float prevPxPerMm = 3f;
        using var prevBmp = new SKBitmap(new SKImageInfo((int)(210 * prevPxPerMm), (int)(297 * prevPxPerMm), SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(prevBmp))
        {
            renderer.RenderSheetToCanvas(canvas, state.Sheets[0], state, prevPxPerMm, SheetRenderOptions.Preview);
        }

        HasNonWhitePixel(prevBmp, 2.0 * prevPxPerMm, 2.0 * prevPxPerMm, 2.0 * prevPxPerMm, 20.0 * prevPxPerMm)
            .Should().BeTrue("preview mode should draw print guide lines");
    }

    private static bool HasNonWhitePixel(SKBitmap bitmap, double x, double y, double w, double h)
    {
        var x0 = Math.Max(0, (int)Math.Floor(x));
        var y0 = Math.Max(0, (int)Math.Floor(y));
        var x1 = Math.Min(bitmap.Width, Math.Max(x0 + 1, (int)Math.Ceiling(x + w)));
        var y1 = Math.Min(bitmap.Height, Math.Max(y0 + 1, (int)Math.Ceiling(y + h)));

        for (var py = y0; py < y1; py++)
        {
            for (var px = x0; px < x1; px++)
            {
                var c = bitmap.GetPixel(px, py);
                if (c.Red < 248 || c.Green < 248 || c.Blue < 248)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
