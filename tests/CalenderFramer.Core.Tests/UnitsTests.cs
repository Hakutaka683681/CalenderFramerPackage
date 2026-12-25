using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using FluentAssertions;
using Xunit;

namespace CalenderFramer.Core.Tests;

public class UnitsTests
{
    [Fact]
    public void MmToPx_A4At300Dpi_MatchesExpected()
    {
        Units.MmToPx(210, 300).Should().Be(2480);
        Units.MmToPx(297, 300).Should().Be(3508);
    }

    [Fact]
    public void MmToPx_VerySmallValue_ClampsToAtLeastOne()
    {
        Units.MmToPx(0, 300).Should().Be(1);
        Units.MmToPx(0.01, 72).Should().Be(1);
    }

    [Fact]
    public void PxToMm_RoundTripsWithinRoundingTolerance()
    {
        var mm = Units.PxToMm(2480, 300);
        mm.Should().BeApproximately(210.0, 0.05);
    }

    [Fact]
    public void MmToPt_A4Width_MatchesExpected()
    {
        Units.MmToPt(210).Should().BeApproximately(595.27559, 0.01);
        Units.MmToPt(297).Should().BeApproximately(841.88976, 0.01);
    }

    [Fact]
    public void ToPdfRectY_InvertsTopLeftOriginToBottomLeft()
    {
        var y = Units.ToPdfRectY(topYMm: 10, heightMm: 50, pageHeightMm: 297);
        y.Should().BeApproximately(Units.MmToPt(237), 0.001);
    }

    [Theory]
    [InlineData(double.NaN, AppConstants.MinMm)]
    [InlineData(double.PositiveInfinity, AppConstants.MinMm)]
    [InlineData(double.NegativeInfinity, AppConstants.MinMm)]
    [InlineData(5.0, AppConstants.MinMm)]
    [InlineData(20.0, 20.0)]
    [InlineData(210.0, 210.0)]
    [InlineData(1000.0, 1000.0)]
    [InlineData(5000.0, AppConstants.MaxMm)]
    public void ClampMm_HandlesSpecialAndBoundaryValues(double input, double expected)
    {
        Units.ClampMm(input).Should().Be(expected);
    }

    [Fact]
    public void GetSafeCanvasSize_A3BleedAt350Dpi_NotClampedWithCSharpLimit()
    {
        var size = Units.GetSafeCanvasSize(303, 426, 350);
        size.IsClamped.Should().BeFalse();
        size.WidthPx.Should().Be(4175);
        size.HeightPx.Should().Be(5870);
        size.EffectiveScale.Should().Be(1.0);
    }

    [Fact]
    public void GetSafeCanvasSize_ExceedsHtmlLimit_ClampsProportionally()
    {
        var size = Units.GetSafeCanvasSize(
            1000,
            1000,
            300,
            maxCanvasDim: AppConstants.HtmlMaxCanvasDim,
            maxCanvasPixels: AppConstants.HtmlMaxCanvasPixels);

        size.IsClamped.Should().BeTrue();
        size.WidthPx.Should().BeLessOrEqualTo(AppConstants.HtmlMaxCanvasDim);
        size.HeightPx.Should().BeLessOrEqualTo(AppConstants.HtmlMaxCanvasDim);
        ((long)size.WidthPx * size.HeightPx).Should().BeLessOrEqualTo(AppConstants.HtmlMaxCanvasPixels);
    }

    [Fact]
    public void GetSafeCanvasSize_ExceedsCSharpLimit_ClampsProportionally()
    {
        var size = Units.GetSafeCanvasSize(1000, 1000, 350);
        size.IsClamped.Should().BeTrue();
        size.WidthPx.Should().BeLessOrEqualTo(AppConstants.MaxCanvasDim);
        size.HeightPx.Should().BeLessOrEqualTo(AppConstants.MaxCanvasDim);
        ((long)size.WidthPx * size.HeightPx).Should().BeLessOrEqualTo(AppConstants.MaxCanvasPixels);
    }
}
