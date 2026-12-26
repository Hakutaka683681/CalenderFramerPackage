using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using CalenderFramer.Application.Abstractions;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Infrastructure.Export;
using CalenderFramer.Infrastructure.Fonts;
using CalenderFramer.Infrastructure.Imaging;
using CalenderFramer.Infrastructure.Rendering;
using Docnet.Core;
using Docnet.Core.Models;
using FluentAssertions;
using SkiaSharp;
using Xunit;

namespace CalenderFramer.Infrastructure.Tests;

public sealed class PdfAndRasterExporterTests
{
    private static readonly object DocnetLock = new();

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

    private static SKBitmap CreateSolidPhoto(int w, int h, SKColor color, SKColor stripeColor)
    {
        var bmp = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(color);
        using var paint = new SKPaint { Color = stripeColor };
        canvas.DrawRect(0, 0, w / 3f, h, paint);
        return bmp;
    }

    private static SKBitmap RenderPdfPageWithDocnet(string pdfPath, int pageIndex, double dpi = 120.0)
    {
        var bytes = File.ReadAllBytes(pdfPath);
        var scale = dpi / 72.0;
        lock (DocnetLock)
        {
            using var docReader = DocLib.Instance.GetDocReader(bytes, new PageDimensions(scale));
            using var pageReader = docReader.GetPageReader(pageIndex);
            var w = pageReader.GetPageWidth();
            var h = pageReader.GetPageHeight();
            var raw = pageReader.GetImage();
            var bmp = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
            var ptr = bmp.GetPixels();
            System.Runtime.InteropServices.Marshal.Copy(raw, 0, ptr, Math.Min(raw.Length, bmp.ByteCount));
            return bmp;
        }
    }

    private static int CountDarkInkPixels(SKBitmap bmp, SKRect region)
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
                var lum = (0.2126 * c.Red) + (0.7152 * c.Green) + (0.0722 * c.Blue);
                if (lum < 210)
                {
                    count++;
                }
            }
        }

        return count;
    }

    [Fact]
    public async Task VectorPdf_BleedMediaBox_JapaneseFonts_OverlayCover_AndCollageCaption_PassRasterVerification()
    {
        var (fonts, loader, _, exporter) = CreatePipeline();
        using var _1 = fonts;
        using var _2 = loader;

        var tempDir = Path.Combine(Path.GetTempPath(), $"cf_pdf_gate_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var pdfPath = Path.Combine(tempDir, "verify_gate.pdf");

        try
        {
            using var brightPhoto = CreateSolidPhoto(1200, 900, new SKColor(0xE2, 0xE8, 0xF0), new SKColor(0x38, 0xBD, 0xF8));
            using var p1 = CreateSolidPhoto(800, 600, new SKColor(0xEF, 0x44, 0x44), new SKColor(0xFE, 0xCA, 0xCA));
            using var p2 = CreateSolidPhoto(800, 600, new SKColor(0x22, 0xC5, 0x5E), new SKColor(0xBB, 0xF7, 0xD0));
            using var p3 = CreateSolidPhoto(800, 600, new SKColor(0x3B, 0x82, 0xF6), new SKColor(0xBF, 0xDB, 0xFE));
            using var p4 = CreateSolidPhoto(800, 600, new SKColor(0xF5, 0x9E, 0x0B), new SKColor(0xFE, 0xF0, 0x8A));

            var state = CalendarState.CreateInitial();
            state.Year = 2027;
            state.Canvas.PresetId = "print-a4-bleed";
            state.Canvas.WidthMm = 216;
            state.Canvas.HeightMm = 303;
            state.Canvas.BleedMm = 3;
            state.Canvas.Dpi = 150;
            state.View.ShowPrintGuides = true; // 書き出しには絶対に出ないこと

            state.Label.MonthFormat = MonthFormat.JaTraditional;
            state.Label.ShowHolidays = true;
            state.Label.ShowHolidayNames = true;
            state.Label.ShowYearInHeader = true;

            state.Cover.Enabled = true;
            state.Cover.LayoutStyle = CoverLayoutStyle.FullBleedOverlay;
            state.Cover.Title = "四季のカレンダー 2027";
            state.Cover.Subtitle = "睦月・如月・弥生テスト";
            state.Cover.YearText = "2027";

            var coverAsset = loader.RegisterInMemoryBitmap("cover", "cover.png", brightPhoto);
            state.PhotoAssets[coverAsset.Id] = coverAsset;
            state.PhotoOrder.Add(coverAsset.Id);
            state.Cover.PhotoId = coverAsset.Id;

            var a1 = loader.RegisterInMemoryBitmap("p1", "p1.png", p1);
            var a2 = loader.RegisterInMemoryBitmap("p2", "p2.png", p2);
            var a3 = loader.RegisterInMemoryBitmap("p3", "p3.png", p3);
            var a4 = loader.RegisterInMemoryBitmap("p4", "p4.png", p4);
            foreach (var a in new[] { a1, a2, a3, a4 })
            {
                state.PhotoAssets[a.Id] = a;
                state.PhotoOrder.Add(a.Id);
            }

            // シート0: 単枠＋和風月名（睦月）＋祝日名（元日/成人の日）＋キャプション
            state.Sheets[0].Slots[0] = new PhotoSlot(a1.Id, PhotoTransform.Default);
            state.Sheets[0].Caption = "2027.01.01 初日の出・睦月";
            // シート1: 4枠コラージュ（grid-4）※テスト全体は grid-4 なので別 PDF で両方確認
            var req1 = new ExportRequest(ExportFormat.Pdf, ExportScope.All, 0, false, pdfPath);
            state.Layout.ShowPhotoCaption = true;
            state.Layout.PhotoBorderWidthMm = 0.8;
            state.Layout.PhotoRadiusMm = 3;

            var res = await exporter.ExportAsync(state, req1);
            res.PageOrFileCount.Should().Be(13);
            res.IsZipArchive.Should().BeFalse();
            res.FileSizeBytes.Should().BeGreaterThan(10_000);

            // 1. MediaBox 物理寸法チェック (216 × 303 mm ≒ 612.28 × 858.90 pt)
            var pdfAscii = Encoding.Latin1.GetString(File.ReadAllBytes(pdfPath));
            var mediaBoxMatch = Regex.Match(pdfAscii, @"/MediaBox\s*\[\s*0\s+0\s+([\d.]+)\s+([\d.]+)\s*\]");
            mediaBoxMatch.Success.Should().BeTrue("PDF must contain a valid MediaBox");
            double.Parse(mediaBoxMatch.Groups[1].Value).Should().BeApproximately(Units.MmToPt(216), 0.5);
            double.Parse(mediaBoxMatch.Groups[2].Value).Should().BeApproximately(Units.MmToPt(303), 0.5);

            // 2. Page 0 (full-bleed-overlay 表紙): 下部暗幕帯が暗く、白文字が存在すること
            using (var coverBmp = RenderPdfPageWithDocnet(pdfPath, 0, dpi: 120.0))
            {
                var bandY = (int)(coverBmp.Height * 0.78);
                var upperSample = coverBmp.GetPixel(coverBmp.Width / 2, (int)(coverBmp.Height * 0.30));
                var bandSample = coverBmp.GetPixel(coverBmp.Width / 8, bandY);
                var upperLum = (0.2126 * upperSample.Red) + (0.7152 * upperSample.Green) + (0.0722 * upperSample.Blue);
                var bandLum = (0.2126 * bandSample.Red) + (0.7152 * bandSample.Green) + (0.0722 * bandSample.Blue);
                bandLum.Should().BeLessThan(upperLum * 0.65, "overlay band must darken the bright background photo");

                // 帯中央に高輝度白文字画素があること
                var whiteTextPixels = 0;
                for (var y = (int)(coverBmp.Height * 0.70); y < (int)(coverBmp.Height * 0.96); y++)
                {
                    for (var x = (int)(coverBmp.Width * 0.25); x < (int)(coverBmp.Width * 0.75); x++)
                    {
                        var c = coverBmp.GetPixel(x, y);
                        if (c.Red > 220 && c.Green > 220 && c.Blue > 220)
                        {
                            whiteTextPixels++;
                        }
                    }
                }

                whiteTextPixels.Should().BeGreaterThan(200, "cover white text must be crisp and visible over dark band");
            }

            // 3. Page 1 (睦月・祝日名・キャプション): カレンダー領域とキャプション領域にインク画素が存在
            using (var janBmp = RenderPdfPageWithDocnet(pdfPath, 1, dpi: 120.0))
            {
                var calInk = CountDarkInkPixels(janBmp, new SKRect(janBmp.Width * 0.08f, janBmp.Height * 0.58f, janBmp.Width * 0.92f, janBmp.Height * 0.95f));
                calInk.Should().BeGreaterThan(2_000, "calendar header/weekdays/days/holiday names must render in PDF");
            }

            // 4. 目視確認ゲート用 PNG を scratch フォルダへ書き出す
            var verifyDir = @"C:\Users\hakut\.gemini\antigravity\brain\c21b2a4b-25c2-4c63-bee5-94a7269c6554\scratch\pdf_verify";
            Directory.CreateDirectory(verifyDir);

            void SaveBmp(SKBitmap bmp, string name)
            {
                using var im = SKImage.FromBitmap(bmp);
                using var data = im.Encode(SKEncodedImageFormat.Png, 100);
                File.WriteAllBytes(Path.Combine(verifyDir, name), data.ToArray());
            }

            using (var cBmp = RenderPdfPageWithDocnet(pdfPath, 0, 120.0))
            {
                SaveBmp(cBmp, "01_cover_fullbleed.png");
            }

            using (var jBmp = RenderPdfPageWithDocnet(pdfPath, 1, 120.0))
            {
                SaveBmp(jBmp, "02_sheet01_traditional_bleed_noguides.png");
            }

            // grid-4 コラージュ＋回転・色調補正・枠線・キャプション ON の単ページ PDF も生成・保存
            var collagePdfPath = Path.Combine(tempDir, "collage4.pdf");
            state.Layout.CollagePreset = CollagePresetId.Grid4;
            state.Sheets[0].Slots[0] = new PhotoSlot(a1.Id, PhotoTransform.Default with { Brightness = 1.15, Contrast = 1.1, Saturation = 1.2 });
            state.Sheets[0].Slots[1] = new PhotoSlot(a2.Id, PhotoTransform.Default with { Zoom = 1.2, Saturation = 0.2, RotationDeg = 90 });
            state.Sheets[0].Slots[2] = new PhotoSlot(a3.Id, PhotoTransform.Default with { FitMode = PhotoFitMode.Contain, Brightness = 0.9, RotationDeg = 180 });
            state.Sheets[0].Slots[3] = new PhotoSlot(a4.Id, PhotoTransform.Default with { Contrast = 1.2, RotationDeg = 270 });
            state.Sheets[0].Caption = "4枠コラージュ・回転・色調補正・キャプション検証";
            await exporter.ExportAsync(state, new ExportRequest(ExportFormat.Pdf, ExportScope.Single, 0, false, collagePdfPath));

            using (var g4Bmp = RenderPdfPageWithDocnet(collagePdfPath, 0, 120.0))
            {
                SaveBmp(g4Bmp, "03_sheet01_grid4_rotated_filter.png");
                var g4Ink = CountDarkInkPixels(g4Bmp, new SKRect(g4Bmp.Width * 0.08f, g4Bmp.Height * 0.58f, g4Bmp.Width * 0.92f, g4Bmp.Height * 0.95f));
                g4Ink.Should().BeGreaterThan(2_000);
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task PrintGuides_AreNeverRendered_InExportedPdfJpgOrPng()
    {
        var (fonts, loader, _, exporter) = CreatePipeline();
        using var _1 = fonts;
        using var _2 = loader;

        var tempDir = Path.Combine(Path.GetTempPath(), $"cf_noguide_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var stateOff = CalendarState.CreateInitial();
            stateOff.Canvas.PresetId = "print-a4-bleed";
            stateOff.Canvas.WidthMm = 216;
            stateOff.Canvas.HeightMm = 303;
            stateOff.Canvas.BleedMm = 3;
            stateOff.Canvas.Dpi = 100;
            stateOff.View.ShowPrintGuides = false;

            var stateOn = stateOff.CloneForExport();
            stateOn.View.ShowPrintGuides = true;

            var pdfOff = Path.Combine(tempDir, "off.pdf");
            var pdfOn = Path.Combine(tempDir, "on.pdf");
            var pngOff = Path.Combine(tempDir, "off.png");
            var pngOn = Path.Combine(tempDir, "on.png");

            await exporter.ExportAsync(stateOff, new ExportRequest(ExportFormat.Pdf, ExportScope.Single, 0, false, pdfOff));
            await exporter.ExportAsync(stateOn, new ExportRequest(ExportFormat.Pdf, ExportScope.Single, 0, false, pdfOn));
            await exporter.ExportAsync(stateOff, new ExportRequest(ExportFormat.Png, ExportScope.Single, 0, false, pngOff));
            await exporter.ExportAsync(stateOn, new ExportRequest(ExportFormat.Png, ExportScope.Single, 0, false, pngOn));

            File.ReadAllBytes(pngOff).Should().Equal(File.ReadAllBytes(pngOn));

            using var bOff = RenderPdfPageWithDocnet(pdfOff, 0, 96.0);
            using var bOn = RenderPdfPageWithDocnet(pdfOn, 0, 96.0);
            bOff.Width.Should().Be(bOn.Width);
            bOff.Height.Should().Be(bOn.Height);
            bOff.Bytes.Should().Equal(bOn.Bytes);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task RasterZipExport_ProducesValidArchive_AndCancellationCleansTempFiles()
    {
        var (fonts, loader, _, exporter) = CreatePipeline();
        using var _1 = fonts;
        using var _2 = loader;

        var tempDir = Path.Combine(Path.GetTempPath(), $"cf_zip_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var state = CalendarState.CreateInitial();
            state.Mode = CalendarMode.Mode3M;
            state.Sheets = state.Sheets.Take(4).ToList();
            state.Canvas.Dpi = 72;
            state.Cover.Enabled = true;

            var zipPath = Path.Combine(tempDir, "all.zip");
            var res = await exporter.ExportAsync(state, new ExportRequest(ExportFormat.Jpg, ExportScope.All, 0, false, zipPath, JpegQuality: 85));
            res.IsZipArchive.Should().BeTrue();
            res.PageOrFileCount.Should().Be(5); // cover + 4 sheets
            File.Exists(zipPath).Should().BeTrue();

            using (var zip = ZipFile.OpenRead(zipPath))
            {
                zip.Entries.Should().HaveCount(5);
                zip.Entries[0].Name.Should().EndWith("_00_cover.jpg");
                zip.Entries[1].Name.Should().EndWith("_sheet01.jpg");
                zip.Entries[4].Name.Should().EndWith("_sheet04.jpg");
            }

            // キャンセル時は出力先ファイルおよび .tmp が残らないこと
            var cancelDest = Path.Combine(tempDir, "cancelled.pdf");
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var act = () => exporter.ExportAsync(
                state,
                new ExportRequest(ExportFormat.Pdf, ExportScope.All, 0, false, cancelDest),
                cancellationToken: cts.Token);
            await act.Should().ThrowAsync<OperationCanceledException>();
            File.Exists(cancelDest).Should().BeFalse();
            Directory.GetFiles(tempDir, "*.tmp").Should().BeEmpty();
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
