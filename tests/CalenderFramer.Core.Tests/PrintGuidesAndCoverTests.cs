using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using FluentAssertions;
using Xunit;

namespace CalenderFramer.Core.Tests;

public class PrintGuidesAndCoverTests
{
    [Fact]
    public void PrintGuidesCalculator_HandlesBleed0AndBleed3WithEightTrimMarks()
    {
        var g0 = PrintGuidesCalculator.Compute(
            new CanvasConfig { WidthMm = 210, HeightMm = 297, BleedMm = 0 },
            new ViewConfig { SafeMarginMm = 3 });
        g0.TrimRect.Should().Be(new RectMm(0, 0, 210, 297));
        g0.SafeRect.Should().Be(new RectMm(3, 3, 204, 291));
        g0.TrimMarks.Should().HaveCount(8);

        var g3 = PrintGuidesCalculator.Compute(
            new CanvasConfig { WidthMm = 216, HeightMm = 303, BleedMm = 3 },
            new ViewConfig { SafeMarginMm = 5 });
        g3.TrimRect.Should().Be(new RectMm(3, 3, 210, 297));
        g3.SafeRect.Should().Be(new RectMm(8, 8, 200, 287));
        g3.TrimMarks.Should().HaveCount(8);
    }

    [Fact]
    public void CoverLayoutCalculator_All3StylesBorderedAndBorderless_StayInBounds()
    {
        var a4 = new CanvasConfig { WidthMm = 210, HeightMm = 297, BleedMm = 0 };
        CoverLayoutStyle[] styles =
        [
            CoverLayoutStyle.PhotoTop,
            CoverLayoutStyle.PhotoBottom,
            CoverLayoutStyle.FullBleedOverlay
        ];

        foreach (var style in styles)
        {
            foreach (var borderless in new[] { false, true })
            {
                var cg = CoverLayoutCalculator.Compute(
                    a4,
                    new LayoutConfig { PhotoBorderless = borderless },
                    new CoverConfig { Enabled = true, LayoutStyle = style, Title = "テスト表紙", Subtitle = "Sub" },
                    new LabelConfig(),
                    baseYear: 2027,
                    startMonth: 4);

                cg.PhotoFrame.W.Should().BeGreaterThan(0);
                cg.PhotoFrame.H.Should().BeGreaterThan(0);
                cg.TextArea.W.Should().BeGreaterThan(0);
                cg.TextArea.H.Should().BeGreaterThan(0);
                cg.Year.Should().NotBeNull();
                cg.Year!.Text.Should().Be("2027 - 2028");

                if (style == CoverLayoutStyle.FullBleedOverlay)
                {
                    cg.OverlayBand.Should().NotBeNull();
                    cg.OverlayBand!.Fill.Should().Be(CoverLayoutCalculator.OverlayBandFill);
                    cg.TextColor.Should().Be("#FFFFFF");
                }
            }
        }
    }

    [Fact]
    public void CoverLayoutCalculator_RespectsBleedInset()
    {
        var cov0 = CoverLayoutCalculator.Compute(
            new CanvasConfig { WidthMm = 210, HeightMm = 297, BleedMm = 0 },
            new LayoutConfig { MarginMm = 10, PhotoBorderless = false },
            new CoverConfig { Enabled = true, LayoutStyle = CoverLayoutStyle.PhotoTop },
            new LabelConfig(),
            2027,
            1);

        var cov3 = CoverLayoutCalculator.Compute(
            new CanvasConfig { WidthMm = 216, HeightMm = 303, BleedMm = 3 },
            new LayoutConfig { MarginMm = 10, PhotoBorderless = false },
            new CoverConfig { Enabled = true, LayoutStyle = CoverLayoutStyle.PhotoTop },
            new LabelConfig(),
            2027,
            1);

        cov0.PhotoFrame.X.Should().Be(10);
        cov3.PhotoFrame.X.Should().Be(13);
        cov3.TextArea.X.Should().Be(13);
    }

    [Fact]
    public void CoverLayoutCalculator_TinyPaper_ScalesDownFontSizesProportionally()
    {
        var tiny = new CanvasConfig { WidthMm = 20, HeightMm = 20, BleedMm = 0 };
        var cg = CoverLayoutCalculator.Compute(
            tiny,
            new LayoutConfig { MarginMm = 2, PhotoBorderless = false },
            new CoverConfig { Enabled = true, LayoutStyle = CoverLayoutStyle.PhotoTop, Title = "MINI", Subtitle = "20mm" },
            new LabelConfig(),
            2027,
            1);

        cg.Year!.BaseFontSizeMm.Should().BeLessThan(3.2).And.BeGreaterThan(0.4);
        cg.Title!.BaseFontSizeMm.Should().BeLessThan(3.8).And.BeGreaterThan(0.5);
        cg.Subtitle!.BaseFontSizeMm.Should().BeLessThan(2.2).And.BeGreaterThan(0.3);
        cg.Title.BaseFontSizeMm.Should().BeLessOrEqualTo(cg.TextArea.H);
    }
}
