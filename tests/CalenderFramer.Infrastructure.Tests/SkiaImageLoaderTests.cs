using CalenderFramer.Infrastructure.Imaging;
using FluentAssertions;
using SkiaSharp;
using Xunit;

namespace CalenderFramer.Infrastructure.Tests;

public class SkiaImageLoaderTests
{
    [Fact]
    public async Task LoadPhotoAssetAsync_LoadsJpgPngWithAlphaAndWebp_AndEvictsCache()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"cf-img-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var jpgPath = Path.Combine(tempDir, "sample.jpg");
            var pngPath = Path.Combine(tempDir, "alpha.png");
            var webpPath = Path.Combine(tempDir, "sample.webp");

            SaveSampleBitmap(jpgPath, 2000, 1000, SKEncodedImageFormat.Jpeg, SKColors.SteelBlue);
            SaveSampleBitmap(pngPath, 400, 300, SKEncodedImageFormat.Png, SKColors.Transparent, drawOpaqueCenter: true);
            SaveSampleBitmap(webpPath, 500, 400, SKEncodedImageFormat.Webp, SKColors.SeaGreen);

            using var loader = new SkiaImageLoader();

            var jpgMeta = await loader.LoadPhotoAssetAsync(jpgPath);
            jpgMeta.NaturalWidth.Should().Be(2000);
            jpgMeta.NaturalHeight.Should().Be(1000);
            loader.TryGetPreviewBitmap(jpgMeta.Id)!.Width.Should().Be(1600);
            loader.TryGetPreviewBitmap(jpgMeta.Id)!.Height.Should().Be(800);
            loader.GetThumbnailPngBytes(jpgMeta.Id).Should().NotBeNullOrEmpty();

            var pngMeta = await loader.LoadPhotoAssetAsync(pngPath);
            var pngPreview = loader.TryGetPreviewBitmap(pngMeta.Id)!;
            pngPreview.GetPixel(5, 5).Alpha.Should().Be(0, "PNG corner transparency should be preserved");
            pngPreview.GetPixel(200, 150).Alpha.Should().Be(255);

            var webpMeta = await loader.LoadPhotoAssetAsync(webpPath);
            webpMeta.NaturalWidth.Should().Be(500);
            webpMeta.NaturalHeight.Should().Be(400);

            loader.TryEncodePreviewPngBytes(jpgMeta.Id).Should().NotBeNullOrEmpty();

            loader.EvictCache(jpgMeta.Id);
            loader.TryGetPreviewBitmap(jpgMeta.Id).Should().BeNull();
            loader.GetThumbnailPngBytes(jpgMeta.Id).Should().BeNull();
            loader.TryEncodePreviewPngBytes(jpgMeta.Id).Should().BeNull();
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
    public async Task LoadPhotoAssetAsync_RejectsUnsupportedHeicWithJapaneseMessage()
    {
        using var loader = new SkiaImageLoader();
        Func<Task> act = () => loader.LoadPhotoAssetAsync(@"C:\fake\photo.heic");

        await act.Should().ThrowAsync<NotSupportedException>()
            .WithMessage("*非対応形式です*photo.heic*HEIC*");
    }

    private static void SaveSampleBitmap(
        string path,
        int width,
        int height,
        SKEncodedImageFormat format,
        SKColor bg,
        bool drawOpaqueCenter = false)
    {
        using var bmp = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bmp))
        {
            canvas.Clear(bg);
            if (drawOpaqueCenter)
            {
                using var paint = new SKPaint { Color = SKColors.Coral };
                canvas.DrawRect(width * 0.25f, height * 0.25f, width * 0.5f, height * 0.5f, paint);
            }
        }

        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(format, 90);
        File.WriteAllBytes(path, data.ToArray());
    }
}
