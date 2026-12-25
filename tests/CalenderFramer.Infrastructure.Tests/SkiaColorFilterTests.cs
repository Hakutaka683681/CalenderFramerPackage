using CalenderFramer.Core.Models;
using CalenderFramer.Infrastructure.Imaging;
using FluentAssertions;
using SkiaSharp;
using Xunit;

namespace CalenderFramer.Infrastructure.Tests;

public class SkiaColorFilterTests
{
    [Fact]
    public void Create_ReturnsNullForDefaultTransform()
    {
        SkiaColorFilterBuilder.Create(PhotoTransform.Default).Should().BeNull();
        SkiaColorFilterBuilder.Create(null).Should().BeNull();
    }

    [Theory]
    [InlineData(1.2, 1.0, 1.0, 120, 100, 80)]
    [InlineData(1.0, 1.3, 1.0, 180, 100, 60)]
    [InlineData(1.0, 0.8, 1.0, 180, 100, 60)]
    [InlineData(1.0, 1.0, 0.0, 200, 100, 50)]
    [InlineData(1.15, 0.85, 1.3, 160, 120, 70)]
    [InlineData(0.75, 1.25, 0.4, 210, 150, 90)]
    public void ColorMatrix_MatchesW3cFilterRgbWithinOneLsb(
        double brightness,
        double contrast,
        double saturation,
        byte r,
        byte g,
        byte b)
    {
        var transform = new PhotoTransform
        {
            Brightness = brightness,
            Contrast = contrast,
            Saturation = saturation
        };

        using var src = new SKBitmap(new SKImageInfo(4, 4, SKColorType.Bgra8888, SKAlphaType.Premul));
        src.Erase(new SKColor(r, g, b, 255));

        using var dst = new SKBitmap(new SKImageInfo(4, 4, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var filter = SkiaColorFilterBuilder.Create(transform);
        filter.Should().NotBeNull();

        using (var canvas = new SKCanvas(dst))
        using (var paint = new SKPaint { ColorFilter = filter })
        {
            canvas.DrawBitmap(src, 0, 0, paint);
        }

        var actual = dst.GetPixel(2, 2);
        var (er, eg, eb) = SkiaColorFilterBuilder.EvaluateW3cFilterRgb(r, g, b, transform);

        Math.Abs(actual.Red - er).Should().BeLessOrEqualTo(1, $"expected R={er}, actual R={actual.Red}");
        Math.Abs(actual.Green - eg).Should().BeLessOrEqualTo(1, $"expected G={eg}, actual G={actual.Green}");
        Math.Abs(actual.Blue - eb).Should().BeLessOrEqualTo(1, $"expected B={eb}, actual B={actual.Blue}");
    }
}
