using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using CalenderFramer.Application.Abstractions;
using CalenderFramer.Application.State;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Infrastructure.Export;
using CalenderFramer.Infrastructure.Fonts;
using CalenderFramer.Infrastructure.Imaging;
using CalenderFramer.Infrastructure.Rendering;
using FluentAssertions;
using SkiaSharp;
using Xunit;

namespace CalenderFramer.Infrastructure.Tests;

/// <summary>
/// HTML v2.0 内蔵セルフテスト（Section 7, 8, 9, 11, 13, 14 の実ピクセル・PDF・EXIF・ZWJ 計測）
/// および 5 書体 PDF 目視ゲート PNG 生成・大量写真＆連続書出しメモリリーク検査。
/// </summary>
public sealed class HtmlV20ParityRenderingAndMemoryTests
{
    private const string VerifyDir = @"C:\Users\hakut\.gemini\antigravity\brain\c21b2a4b-25c2-4c63-bee5-94a7269c6554\scratch\pdf_verify_v09";

    private static (BundledFontProvider Fonts, SkiaImageLoader Loader, SkiaSheetRenderer Renderer, ExportCoordinator Exporter) CreatePipeline()
    {
        var fonts = new BundledFontProvider();
        var loader = new SkiaImageLoader(new ExifDateReader());
        var renderer = new SkiaSheetRenderer(fonts, loader);
        var raster = new RasterExporter(renderer);
        var pdf = new VectorPdfExporter(renderer);
        var exporter = new ExportCoordinator(pdf, raster);
        return (fonts, loader, renderer, exporter);
    }

    private static SKBitmap RenderSheetToBitmap(SkiaSheetRenderer renderer, CalendarSheet sheet, CalendarState state, float pxPerMm = 4f)
    {
        var w = Math.Max(1, (int)Math.Round(state.Canvas.WidthMm * pxPerMm));
        var h = Math.Max(1, (int)Math.Round(state.Canvas.HeightMm * pxPerMm));
        var bmp = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bmp);
        renderer.RenderSheetToCanvas(canvas, sheet, state, pxPerMm, SheetRenderOptions.Export);
        canvas.Flush();
        return bmp;
    }

    private static SKBitmap RenderCoverToBitmap(SkiaSheetRenderer renderer, CalendarState state, float pxPerMm = 4f)
    {
        var w = Math.Max(1, (int)Math.Round(state.Canvas.WidthMm * pxPerMm));
        var h = Math.Max(1, (int)Math.Round(state.Canvas.HeightMm * pxPerMm));
        var bmp = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bmp);
        renderer.RenderCoverToCanvas(canvas, state, pxPerMm, SheetRenderOptions.Export);
        canvas.Flush();
        return bmp;
    }

    private static int CountNonBackgroundPixels(SKBitmap bmp, SKRect region, SKColor bg, int threshold = 18)
    {
        var x0 = Math.Max(0, (int)Math.Floor(region.Left));
        var y0 = Math.Max(0, (int)Math.Floor(region.Top));
        var x1 = Math.Min(bmp.Width - 1, (int)Math.Ceiling(region.Right));
        var y1 = Math.Min(bmp.Height - 1, (int)Math.Ceiling(region.Bottom));
        var count = 0;
        for (var y = y0; y <= y1; y++)
        {
            for (var x = x0; x <= x1; x++)
            {
                var c = bmp.GetPixel(x, y);
                if (Math.Abs(c.Red - bg.Red) + Math.Abs(c.Green - bg.Green) + Math.Abs(c.Blue - bg.Blue) > threshold)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static SKBitmap CreateTestPhoto(int w, int h, SKColor primary, SKColor accent)
    {
        var bmp = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(primary);
        using var p = new SKPaint { Color = accent };
        canvas.DrawRect(0, 0, w / 3f, h, p);
        using var p2 = new SKPaint { Color = primary.WithAlpha(200), Style = SKPaintStyle.Stroke, StrokeWidth = Math.Max(4, w / 80f) };
        canvas.DrawCircle(w * 0.65f, h * 0.5f, Math.Min(w, h) * 0.25f, p2);
        return bmp;
    }

    private static byte[] BuildMinimalExifJpegHeader(bool littleEndian, string dateTimeOriginal, bool truncateTail = false)
    {
        var tiff = new List<byte>();
        var dataArea = new List<byte>();

        void WriteU16(List<byte> target, ushort val)
        {
            Span<byte> buf = stackalloc byte[2];
            if (littleEndian)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(buf, val);
            }
            else
            {
                BinaryPrimitives.WriteUInt16BigEndian(buf, val);
            }

            target.AddRange(buf.ToArray());
        }

        void WriteU32(List<byte> target, uint val)
        {
            Span<byte> buf = stackalloc byte[4];
            if (littleEndian)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(buf, val);
            }
            else
            {
                BinaryPrimitives.WriteUInt32BigEndian(buf, val);
            }

            target.AddRange(buf.ToArray());
        }

        tiff.AddRange(littleEndian ? [0x49, 0x49] : [0x4D, 0x4D]);
        WriteU16(tiff, 0x002A);
        WriteU32(tiff, 8);

        var ifd0Size = 2 + 12 + 4;
        var exifIfdOffset = 8 + ifd0Size;
        var exifIfdSize = 2 + 12 + 4;
        var dataStart = 8 + ifd0Size + exifIfdSize;

        WriteU16(tiff, 1);
        WriteU16(tiff, 0x8769);
        WriteU16(tiff, 4);
        WriteU32(tiff, 1);
        WriteU32(tiff, (uint)exifIfdOffset);
        WriteU32(tiff, 0);

        var ascii = Encoding.ASCII.GetBytes(dateTimeOriginal + "\0");
        WriteU16(tiff, 1);
        WriteU16(tiff, 0x9003);
        WriteU16(tiff, 2);
        WriteU32(tiff, (uint)ascii.Length);
        WriteU32(tiff, (uint)(dataStart + dataArea.Count));
        WriteU32(tiff, 0);
        dataArea.AddRange(ascii);
        tiff.AddRange(dataArea);

        var payload = new List<byte> { 0x45, 0x78, 0x69, 0x66, 0x00, 0x00 };
        payload.AddRange(tiff);
        var segLen = (ushort)(payload.Count + 2);
        var jpeg = new List<byte> { 0xFF, 0xD8, 0xFF, 0xE1, (byte)(segLen >> 8), (byte)(segLen & 0xFF) };
        jpeg.AddRange(payload);
        if (truncateTail)
        {
            return jpeg.Take(jpeg.Count - 4).ToArray();
        }

        jpeg.AddRange([0xFF, 0xD9]);
        return jpeg.ToArray();
    }

    // =====================================================================
    // Section 7: ZIP/PDF 構造・絵文字幅フィット・3 書式×全 31 日実ピクセル非空白
    // =====================================================================
    [Fact]
    public async Task Section07_HeadersEmojiFitAndAll31DaysNonBlank_Across3LabelFormats()
    {
        var (fonts, loader, renderer, exporter) = CreatePipeline();
        using var _1 = fonts;
        using var _2 = loader;

        // サロゲートペア絵文字の幅フィット
        var textDrawer = new SkiaTextDrawer(fonts);
        var fitted = textDrawer.FitFontSizePx("🎂新年1月", 40f, 24f, FontStyleId.Gothic, 700, 3f);
        fitted.Should().BeGreaterOrEqualTo(3f).And.BeLessOrEqualTo(24f);
        float.IsFinite(fitted).Should().BeTrue();

        // 3 書式で 2027 年 1 月（31 日）の見出し・全 7 曜日・全 31 日セルを実ピクセル検証
        var configs = new[]
        {
            (Name: "ja-num", MonthFormat: MonthFormat.JaNum, CustomMonths: (string[]?)null, CustomWeekdays: (string[]?)null),
            (Name: "ja-traditional", MonthFormat: MonthFormat.JaTraditional, CustomMonths: (string[]?)null, CustomWeekdays: (string[]?)null),
            (Name: "custom-emoji", MonthFormat: MonthFormat.Custom, CustomMonths: new[] { "🌸1月", "2月", "3月", "4月", "5月", "6月", "7月", "8月", "9月", "10月", "11月", "12月" }, CustomWeekdays: new[] { "🎂", "月", "火", "水", "木", "金", "土" })
        };

        const float pxPerMm = 4f;
        foreach (var cfg in configs)
        {
            var state = CalendarState.CreateInitial();
            state.Year = 2027;
            state.StartMonth = 1;
            state.Label.MonthFormat = cfg.MonthFormat;
            if (cfg.CustomMonths is not null)
            {
                state.Label.CustomMonths = cfg.CustomMonths;
            }

            if (cfg.CustomWeekdays is not null)
            {
                state.Label.WeekdayFormat = WeekdayFormat.Custom;
                state.Label.CustomWeekdays = cfg.CustomWeekdays;
            }

            var sheet = state.Sheets[0];
            using var bmp = RenderSheetToBitmap(renderer, sheet, state, pxPerMm);
            var geom = LayoutEngine.ComputeSheetLayout(state.Canvas, state.Layout, state.Mode, sheet.Months, state.Label);
            var blk = geom.Blocks[0];
            var model = LayoutEngine.ComputeBlockRenderModel(blk, state);

            var headerRect = new SKRect(
                (float)(blk.X * pxPerMm),
                (float)((blk.HeaderCenterY - blk.HeaderFontSizeMm * 0.9) * pxPerMm),
                (float)((blk.X + blk.W) * pxPerMm),
                (float)((blk.HeaderCenterY + blk.HeaderFontSizeMm * 0.9) * pxPerMm));
            CountNonBackgroundPixels(bmp, headerRect, SKColors.White).Should().BeGreaterThan(20, $"header {cfg.Name}");

            foreach (var wd in model.Weekdays)
            {
                var r = new SKRect(
                    (float)((blk.GridX + (wd.Col * blk.ColW)) * pxPerMm),
                    (float)((blk.WeekdayCenterY - blk.WeekdayFontSizeMm * 0.9) * pxPerMm),
                    (float)((blk.GridX + ((wd.Col + 1) * blk.ColW)) * pxPerMm),
                    (float)((blk.WeekdayCenterY + blk.WeekdayFontSizeMm * 0.9) * pxPerMm));
                CountNonBackgroundPixels(bmp, r, SKColors.White).Should().BeGreaterThan(5, $"weekday {wd.Col} {cfg.Name}");
            }

            model.Days.Should().HaveCount(31);
            foreach (var day in model.Days)
            {
                var r = new SKRect(
                    (float)((blk.GridX + (day.Col * blk.ColW)) * pxPerMm),
                    (float)((blk.GridY + (day.Row * blk.RowH)) * pxPerMm),
                    (float)((blk.GridX + ((day.Col + 1) * blk.ColW)) * pxPerMm),
                    (float)((blk.GridY + ((day.Row + 1) * blk.RowH)) * pxPerMm));
                CountNonBackgroundPixels(bmp, r, SKColors.White).Should().BeGreaterThan(5, $"day {day.Date} {cfg.Name}");
            }
        }

        // PDF / ZIP 構造ヘッダ検証
        var tempDir = Path.Combine(Path.GetTempPath(), $"cf_v09_s07_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var s = CalendarState.CreateInitial();
            s.Mode = CalendarMode.Mode3M;
            s.Sheets = s.Sheets.Take(4).ToList();
            s.Canvas.Dpi = 72;

            var pdfPath = Path.Combine(tempDir, "out.pdf");
            var zipPath = Path.Combine(tempDir, "out.zip");
            await exporter.ExportAsync(s, new ExportRequest(ExportFormat.Pdf, ExportScope.Single, 0, false, pdfPath));
            await exporter.ExportAsync(s, new ExportRequest(ExportFormat.Png, ExportScope.All, 0, false, zipPath));

            var pdfText = Encoding.Latin1.GetString(File.ReadAllBytes(pdfPath));
            pdfText.Should().StartWith("%PDF-1.4");
            pdfText.Should().Contain("/MediaBox");
            pdfText.Should().Contain("xref");
            pdfText.TrimEnd().Should().EndWith("%%EOF");

            var zipBytes = File.ReadAllBytes(zipPath);
            zipBytes[0].Should().Be((byte)'P');
            zipBytes[1].Should().Be((byte)'K');
            using var z = ZipFile.OpenRead(zipPath);
            z.Entries.Should().HaveCount(4);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    // =====================================================================
    // Section 8: 祝日日付数字帯 + 祝日名帯の実ピクセル非空白検証 (2027-03-21, 03-22)
    // =====================================================================
    [Fact]
    public void Section08_HolidayDateAndNameBands_AreNonBlank()
    {
        var (fonts, loader, renderer, _) = CreatePipeline();
        using var _1 = fonts;
        using var _2 = loader;

        const float pxPerMm = 5f;
        var state = CalendarState.CreateInitial();
        state.Year = 2027;
        state.Label.ShowHolidays = true;
        state.Label.ShowHolidayNames = true;

        var march = state.Sheets[2];
        using var bmp = RenderSheetToBitmap(renderer, march, state, pxPerMm);
        var geom = LayoutEngine.ComputeSheetLayout(state.Canvas, state.Layout, state.Mode, march.Months, state.Label);
        var blk = geom.Blocks[0];
        var model = LayoutEngine.ComputeBlockRenderModel(blk, state);

        foreach (var targetDay in new[] { 21, 22 })
        {
            var day = model.Days.Single(d => d.Date == targetDay);
            day.ShowHolidayName.Should().BeTrue();
            var x0 = (float)((blk.GridX + (day.Col * blk.ColW)) * pxPerMm);
            var x1 = (float)((blk.GridX + ((day.Col + 1) * blk.ColW)) * pxPerMm);
            var y0 = (float)((blk.GridY + (day.Row * blk.RowH)) * pxPerMm);
            var yMid = (float)((blk.GridY + ((day.Row + 0.58) * blk.RowH)) * pxPerMm);
            var y1 = (float)((blk.GridY + ((day.Row + 1.0) * blk.RowH)) * pxPerMm);

            CountNonBackgroundPixels(bmp, new SKRect(x0, y0, x1, yMid), SKColors.White).Should().BeGreaterThan(15, $"holiday number {targetDay}");
            CountNonBackgroundPixels(bmp, new SKRect(x0, yMid, x1, y1), SKColors.White).Should().BeGreaterThan(10, $"holiday name {day.HolidayName}");
        }
    }

    // =====================================================================
    // Section 9 & 11: 明朝 125% 左寄せ見出し・角丸枠線 PDF・表紙 3 スタイル実ピクセル
    // =====================================================================
    [Fact]
    public async Task Section09And11_MinchoLeftHeader_RoundedBorderPdf_And3CoverStyles()
    {
        var (fonts, loader, renderer, exporter) = CreatePipeline();
        using var _1 = fonts;
        using var _2 = loader;

        const float pxPerMm = 4f;
        var state = CalendarState.CreateInitial();
        state.Label.FontStyle = FontStyleId.Mincho;
        state.Label.HeaderFontScale = 1.25;
        state.Label.HeaderAlign = HorizontalTextAlign.Left;
        state.Layout.PhotoRadiusMm = 6;
        state.Layout.PhotoBorderWidthMm = 1.5;
        state.Layout.PhotoBorderColor = "#334155";

        var jan = state.Sheets[0];
        using (var bmp = RenderSheetToBitmap(renderer, jan, state, pxPerMm))
        {
            var geom = LayoutEngine.ComputeSheetLayout(state.Canvas, state.Layout, state.Mode, jan.Months, state.Label);
            var blk = geom.Blocks[0];
            var y0 = (float)((blk.HeaderCenterY - blk.HeaderFontSizeMm) * pxPerMm);
            var y1 = (float)((blk.HeaderCenterY + blk.HeaderFontSizeMm) * pxPerMm);
            var midX = (float)((blk.X + (blk.W / 2.0)) * pxPerMm);
            var leftInk = CountNonBackgroundPixels(bmp, new SKRect((float)(blk.X * pxPerMm), y0, midX, y1), SKColors.White);
            var rightInk = CountNonBackgroundPixels(bmp, new SKRect(midX, y0, (float)((blk.X + blk.W) * pxPerMm), y1), SKColors.White);
            leftInk.Should().BeGreaterThan(rightInk, "left-aligned Mincho 125% header ink must concentrate on the left half");
        }

        // 表紙 3 スタイル実ピクセル検証
        using var coverImg = CreateTestPhoto(1000, 750, new SKColor(0xE2, 0xE8, 0xF0), new SKColor(0x0E, 0xA5, 0xE9));
        var coverAsset = loader.RegisterInMemoryBitmap("c1", "c1.png", coverImg);
        state.PhotoAssets[coverAsset.Id] = coverAsset;
        state.Cover.Enabled = true;
        state.Cover.PhotoId = coverAsset.Id;
        state.Cover.Title = "四季のカレンダー";
        state.Cover.Subtitle = "2027 Edition";

        foreach (var style in new[] { CoverLayoutStyle.PhotoTop, CoverLayoutStyle.PhotoBottom, CoverLayoutStyle.FullBleedOverlay })
        {
            state.Cover.LayoutStyle = style;
            using var cbmp = RenderCoverToBitmap(renderer, state, pxPerMm);
            var cgeom = CoverLayoutCalculator.Compute(state.Canvas, state.Layout, state.Cover, state.Label, state.Year, state.StartMonth);
            var ty = (float)(cgeom.Title!.YMm * pxPerMm);
            var titleRect = new SKRect(
                (float)((cgeom.Title.XMm - (cgeom.MaxTextWMm / 2.0)) * pxPerMm),
                Math.Max(0, ty - 25f),
                (float)((cgeom.Title.XMm + (cgeom.MaxTextWMm / 2.0)) * pxPerMm),
                Math.Min(cbmp.Height, ty + 25f));
            var refBg = style == CoverLayoutStyle.FullBleedOverlay ? new SKColor(0x47, 0x55, 0x69) : SKColors.White;
            CountNonBackgroundPixels(cbmp, titleRect, refBg, 30).Should().BeGreaterThan(40, $"cover style {style}");
        }

        // 角丸枠線ありシート PDF 出力確認
        var tempDir = Path.Combine(Path.GetTempPath(), $"cf_v09_s09_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var pdfPath = Path.Combine(tempDir, "rounded.pdf");
            await exporter.ExportAsync(state, new ExportRequest(ExportFormat.Pdf, ExportScope.Single, 0, false, pdfPath));
            using var rbmp = DocnetTestHelper.RenderPdfPage(pdfPath, 0, 96.0);
            CountNonBackgroundPixels(rbmp, new SKRect(0, 0, rbmp.Width, rbmp.Height), SKColors.White).Should().BeGreaterThan(500);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    // =====================================================================
    // Section 13 & 14: BUG-09 EXIF 境界 & BUG-13 ZWJ 絵文字幅計測
    // =====================================================================
    [Fact]
    public void Section13And14_ExifBoundaries_AndZwjTextMeasurer()
    {
        var exif = new ExifDateReader();
        exif.TryReadExifDate(BuildMinimalExifJpegHeader(true, "2027:05:20 12:34:56"))!.DateStr.Should().Be("2027.05.20");
        exif.TryReadExifDate(BuildMinimalExifJpegHeader(false, "2027:08:09 09:00:00"))!.DateStr.Should().Be("2027.08.09");
        exif.TryReadExifDate([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]).Should().BeNull();
        exif.TryReadExifDate(BuildMinimalExifJpegHeader(true, "2027:05:20 12:34:56", truncateTail: true)).Should().BeNull();
        exif.TryReadExifDate(BuildMinimalExifJpegHeader(true, "2026:02:31 00:00:00")).Should().BeNull();

        using var fonts = new BundledFontProvider();
        var measurer = new SkiaTextMeasurer(fonts);
        var wedRatio = measurer.MeasureEmRatio("WEDNESDAY", FontStyleId.Gothic, 600);
        var zwjRatio = measurer.MeasureEmRatio("👨‍👩‍👧‍👦", FontStyleId.Gothic, 600);
        double.IsFinite(wedRatio).Should().BeTrue();
        wedRatio.Should().BeGreaterThan(0.5);
        double.IsFinite(zwjRatio).Should().BeTrue();
        zwjRatio.Should().BeGreaterThan(0.0);
    }

    // =====================================================================
    // E-2 必須 PDF 目視＋ラスタ検証ゲート (全 5 書体・和風月名・祝日名・塗りたし・全面重ね表紙・4枠コラージュ)
    // =====================================================================
    [Fact]
    public async Task PdfVisualGate_V09_All5Fonts_TraditionalHolidays_BleedCover_AndCollage4()
    {
        var (fonts, loader, _, exporter) = CreatePipeline();
        using var _1 = fonts;
        using var _2 = loader;

        var tempDir = Path.Combine(Path.GetTempPath(), $"cf_v09_gate_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        Directory.CreateDirectory(VerifyDir);

        try
        {
            using var coverBmp = CreateTestPhoto(1200, 900, new SKColor(0xE2, 0xE8, 0xF0), new SKColor(0x38, 0xBD, 0xF8));
            using var p1 = CreateTestPhoto(900, 650, new SKColor(0xEF, 0x44, 0x44), new SKColor(0xFE, 0xCA, 0xCA));
            using var p2 = CreateTestPhoto(900, 650, new SKColor(0x22, 0xC5, 0x5E), new SKColor(0xBB, 0xF7, 0xD0));
            using var p3 = CreateTestPhoto(900, 650, new SKColor(0x3B, 0x82, 0xF6), new SKColor(0xBF, 0xDB, 0xFE));
            using var p4 = CreateTestPhoto(900, 650, new SKColor(0xF5, 0x9E, 0x0B), new SKColor(0xFE, 0xF0, 0x8A));

            var ac = loader.RegisterInMemoryBitmap("c", "c.png", coverBmp);
            var a1 = loader.RegisterInMemoryBitmap("p1", "p1.png", p1);
            var a2 = loader.RegisterInMemoryBitmap("p2", "p2.png", p2);
            var a3 = loader.RegisterInMemoryBitmap("p3", "p3.png", p3);
            var a4 = loader.RegisterInMemoryBitmap("p4", "p4.png", p4);

            var state = CalendarState.CreateInitial();
            state.Year = 2027;
            state.Canvas.PresetId = "print-a4-bleed";
            state.Canvas.WidthMm = 216;
            state.Canvas.HeightMm = 303;
            state.Canvas.BleedMm = 3;
            state.Canvas.Dpi = 150;
            state.View.ShowPrintGuides = true; // 非出力不変条件

            foreach (var a in new[] { ac, a1, a2, a3, a4 })
            {
                state.PhotoAssets[a.Id] = a;
                state.PhotoOrder.Add(a.Id);
            }

            // 1. 全面重ね表紙 + 3mm 塗りたし
            state.Cover.Enabled = true;
            state.Cover.LayoutStyle = CoverLayoutStyle.FullBleedOverlay;
            state.Cover.PhotoId = ac.Id;
            state.Cover.YearText = "2027";
            state.Cover.Title = "四季のカレンダー 2027";
            state.Cover.Subtitle = "v0.9 パリティ検証ゲート";
            var coverPdf = Path.Combine(tempDir, "01_cover_fullbleed_bleed3mm.pdf");
            await exporter.ExportAsync(state, new ExportRequest(ExportFormat.Pdf, ExportScope.Single, 0, true, coverPdf));
            var coverAscii = Encoding.Latin1.GetString(File.ReadAllBytes(coverPdf));
            var mb = Regex.Match(coverAscii, @"/MediaBox\s*\[\s*0\s+0\s+([\d.]+)\s+([\d.]+)\s*\]");
            mb.Success.Should().BeTrue();
            double.Parse(mb.Groups[1].Value).Should().BeApproximately(Units.MmToPt(216), 0.5);
            double.Parse(mb.Groups[2].Value).Should().BeApproximately(Units.MmToPt(303), 0.5);
            using (var rCover = DocnetTestHelper.RenderPdfPage(coverPdf, 0, 120.0))
            {
                DocnetTestHelper.SavePng(rCover, Path.Combine(VerifyDir, "01_cover_fullbleed_bleed3mm.png"));
            }

            // 2. 2027年3月 弥生・春分の日/振替休日・明朝体・左寄せ125%見出し・キャプション
            state.Cover.Enabled = false;
            state.Label.MonthFormat = MonthFormat.JaTraditional;
            state.Label.FontStyle = FontStyleId.Mincho;
            state.Label.HeaderFontScale = 1.25;
            state.Label.HeaderAlign = HorizontalTextAlign.Left;
            state.Label.ShowHolidays = true;
            state.Label.ShowHolidayNames = true;
            state.Layout.ShowPhotoCaption = true;
            state.Sheets[2].Slots[0] = new PhotoSlot(a1.Id, PhotoTransform.Default);
            state.Sheets[2].Caption = "2027.03.21 弥生・春分の日・明朝体検証";
            var marPdf = Path.Combine(tempDir, "02_march2027_traditional_mincho_holidays.pdf");
            await exporter.ExportAsync(state, new ExportRequest(ExportFormat.Pdf, ExportScope.Single, 2, false, marPdf));
            using (var rMar = DocnetTestHelper.RenderPdfPage(marPdf, 0, 120.0))
            {
                DocnetTestHelper.SavePng(rMar, Path.Combine(VerifyDir, "02_march2027_traditional_mincho_holidays.png"));
                CountNonBackgroundPixels(rMar, new SKRect(rMar.Width * 0.08f, rMar.Height * 0.58f, rMar.Width * 0.92f, rMar.Height * 0.95f), SKColors.White)
                    .Should().BeGreaterThan(2_000);
            }

            // 3. 全 5 同梱書体の実 PDF 出力・ラスタ検証
            var fontsToVerify = new[]
            {
                (FontStyleId.Gothic, "03_all5fonts_page1_gothic.png"),
                (FontStyleId.Mincho, "04_all5fonts_page2_mincho.png"),
                (FontStyleId.Rounded, "05_all5fonts_page3_rounded.png"),
                (FontStyleId.Serif, "06_all5fonts_page4_serif.png"),
                (FontStyleId.Mono, "07_all5fonts_page5_mono.png")
            };
            state.Label.HeaderFontScale = 1.0;
            state.Label.HeaderAlign = HorizontalTextAlign.Center;
            foreach (var (fontId, outName) in fontsToVerify)
            {
                state.Label.FontStyle = fontId;
                state.Sheets[0].Slots[0] = new PhotoSlot(a2.Id, PhotoTransform.Default);
                state.Sheets[0].Caption = $"書体検証: {fontId} / 睦月・元日・2027年";
                var fPdf = Path.Combine(tempDir, $"{fontId}.pdf");
                await exporter.ExportAsync(state, new ExportRequest(ExportFormat.Pdf, ExportScope.Single, 0, false, fPdf));
                using var rFont = DocnetTestHelper.RenderPdfPage(fPdf, 0, 110.0);
                CountNonBackgroundPixels(rFont, new SKRect(rFont.Width * 0.08f, rFont.Height * 0.58f, rFont.Width * 0.92f, rFont.Height * 0.95f), SKColors.White)
                    .Should().BeGreaterThan(1_500, $"font {fontId} must render clearly in PDF");
                DocnetTestHelper.SavePng(rFont, Path.Combine(VerifyDir, outName));
            }

            // 4. 4 枠コラージュ・回転・色調フィルタ・角丸枠線・キャプション
            state.Label.FontStyle = FontStyleId.Gothic;
            state.Layout.CollagePreset = CollagePresetId.Grid4;
            state.Layout.PhotoRadiusMm = 3.5;
            state.Layout.PhotoBorderWidthMm = 1.0;
            state.Sheets[0].Slots[0] = new PhotoSlot(a1.Id, PhotoTransform.Default with { Brightness = 1.15, Saturation = 1.2 });
            state.Sheets[0].Slots[1] = new PhotoSlot(a2.Id, PhotoTransform.Default with { RotationDeg = 90, Saturation = 0.25 });
            state.Sheets[0].Slots[2] = new PhotoSlot(a3.Id, PhotoTransform.Default with { RotationDeg = 180, FitMode = PhotoFitMode.Contain });
            state.Sheets[0].Slots[3] = new PhotoSlot(a4.Id, PhotoTransform.Default with { RotationDeg = 270, Contrast = 1.2 });
            state.Sheets[0].Caption = "4枠コラージュ・回転・色調・角丸枠線・キャプション検証";
            var g4Pdf = Path.Combine(tempDir, "08_grid4_collage_rotated_filtered.pdf");
            await exporter.ExportAsync(state, new ExportRequest(ExportFormat.Pdf, ExportScope.Single, 0, false, g4Pdf));
            using (var rG4 = DocnetTestHelper.RenderPdfPage(g4Pdf, 0, 120.0))
            {
                DocnetTestHelper.SavePng(rG4, Path.Combine(VerifyDir, "08_grid4_collage_rotated_filtered.png"));
                CountNonBackgroundPixels(rG4, new SKRect(rG4.Width * 0.08f, rG4.Height * 0.58f, rG4.Width * 0.92f, rG4.Height * 0.95f), SKColors.White)
                    .Should().BeGreaterThan(1_500);
            }
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    // =====================================================================
    // E-2 大量写真 & 連続書出し メモリリーク・キャッシュ解放検査
    // =====================================================================
    [Fact]
    public async Task LargePhotoAndRepeatedExport_DoesNotLeakCachedBitmapsOrMemory()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"cf_v09_mem_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            // 2000x1500 の実 JPEG 12 枚を作成
            var jpegPaths = new List<string>(12);
            for (var i = 0; i < 12; i++)
            {
                var p = Path.Combine(tempDir, $"large_{i:D2}.jpg");
                using var bmp = CreateTestPhoto(
                    2000,
                    1500,
                    new SKColor((byte)(30 + (i * 15)), (byte)(120 + (i * 8)), (byte)(200 - (i * 10))),
                    new SKColor(0xF8, 0xFA, 0xFC));
                using var img = SKImage.FromBitmap(bmp);
                using var encoded = img.Encode(SKEncodedImageFormat.Jpeg, 85);
                File.WriteAllBytes(p, encoded.ToArray());
                jpegPaths.Add(p);
            }

            long memAfterCycle1 = 0;
            long memAfterCycle3 = 0;

            var (fonts, loader, _, exporter) = CreatePipeline();
            using var _1 = fonts;
            using var _2 = loader;
            using var store = new CalendarStore();
            store.OnAssetDisposed = asset => loader.EvictCache(asset.Id);

            for (var cycle = 1; cycle <= 3; cycle++)
            {
                var loadedIds = new List<string>(12);
                var metas = new List<PhotoAssetMeta>(12);
                for (var i = 0; i < 12; i++)
                {
                    var forcedId = $"c{cycle}_p{i:D2}";
                    var meta = await loader.LoadPhotoAssetAsync(jpegPaths[i], forcedId);
                    metas.Add(meta);
                    loadedIds.Add(meta.Id);
                }

                store.AddPhotoAssets(metas, autoAssignEmpty: true);
                store.State.Canvas.Dpi = 72;

                var snapshot = store.State.CloneForExport();
                var pdfPath = Path.Combine(tempDir, $"cycle_{cycle}.pdf");
                var pngPath = Path.Combine(tempDir, $"cycle_{cycle}.png");
                await exporter.ExportAsync(snapshot, new ExportRequest(ExportFormat.Pdf, ExportScope.All, 0, false, pdfPath));
                await exporter.ExportAsync(snapshot, new ExportRequest(ExportFormat.Png, ExportScope.Single, 0, false, pngPath));

                // 全写真削除 → 履歴 35 手押し出しでアーカイブから完全パージ
                foreach (var id in loadedIds)
                {
                    store.RemovePhotoAsset(id);
                }

                for (var step = 0; step < 35; step++)
                {
                    store.SetYear(2025 + (step % 10));
                }

                foreach (var id in loadedIds)
                {
                    loader.TryGetPreviewBitmap(id).Should().BeNull($"evicted preview {id}");
                    loader.GetThumbnailPngBytes(id).Should().BeNull($"evicted thumbnail {id}");
                }

                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();

                var used = GC.GetTotalMemory(forceFullCollection: true);
                if (cycle == 1)
                {
                    memAfterCycle1 = used;
                }
                else if (cycle == 3)
                {
                    memAfterCycle3 = used;
                }
            }

            (memAfterCycle3 - memAfterCycle1).Should().BeLessThan(32L * 1024L * 1024L,
                $"managed heap should remain bounded across cycles (c1={memAfterCycle1}, c3={memAfterCycle3})");
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
}
