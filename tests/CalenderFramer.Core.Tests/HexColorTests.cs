using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using FluentAssertions;
using Xunit;

namespace CalenderFramer.Core.Tests;

public class HexColorTests
{
    [Theory]
    [InlineData("#abc", "#FFFFFF", "#AABBCC")]
    [InlineData("#1a2b3c", "#FFFFFF", "#1A2B3C")]
    [InlineData("  #0f172a  ", "#FFFFFF", "#0F172A")]
    [InlineData("#1234", "#FFFFFF", "#FFFFFF")]
    [InlineData("#12345", "#0F172A", "#0F172A")]
    [InlineData("red", "#123456", "#123456")]
    [InlineData(null, "#123456", "#123456")]
    [InlineData("", "#abc", "#AABBCC")]
    [InlineData("#zzzzzz", "bad-fallback", "#FFFFFF")]
    public void Normalize_EnforcesStrictSevenCharUppercaseHex(string? input, string fallback, string expected)
    {
        HexColor.Normalize(input, fallback).Should().Be(expected);
    }

    [Fact]
    public void IsValid_AcceptsOnly3Or6DigitHex()
    {
        HexColor.IsValid("#fff").Should().BeTrue();
        HexColor.IsValid("#38BDF8").Should().BeTrue();
        HexColor.IsValid("#1234").Should().BeFalse();
        HexColor.IsValid("#12345678").Should().BeFalse();
        HexColor.IsValid("38BDF8").Should().BeFalse();
    }

    [Fact]
    public void ParseRgb_ReturnsExpectedBytes()
    {
        HexColor.ParseRgb("#38bdf8").Should().Be((0x38, 0xBD, 0xF8));
        HexColor.ParseRgb("#f0a").Should().Be((0xFF, 0x00, 0xAA));
    }

    [Fact]
    public void HexColorStruct_ImplicitlyConvertsToNormalizedString()
    {
        string value = new HexColor("#0ea5e9");
        value.Should().Be("#0EA5E9");
    }

    [Fact]
    public void ConfigModels_NormalizeColorsAtSetterEntry()
    {
        var canvas = new CanvasConfig { BackgroundColor = "#faf" };
        canvas.BackgroundColor.Should().Be("#FFAAFF");
        canvas.BackgroundColor = "invalid";
        canvas.BackgroundColor.Should().Be("#FFFFFF");

        var label = new LabelConfig
        {
            HolidayColor = "#f00",
            SundayColor = "#e11d48",
            SaturdayColor = "invalid",
            WeekdayColor = "#12345"
        };
        label.HolidayColor.Should().Be("#FF0000");
        label.SundayColor.Should().Be("#E11D48");
        label.SaturdayColor.Should().Be("#2563EB");
        label.WeekdayColor.Should().Be("#1E293B");

        var layout = new LayoutConfig { PhotoBorderColor = "#cbd5e1" };
        layout.PhotoBorderColor.Should().Be("#CBD5E1");
        layout.PhotoBorderColor = "#1234";
        layout.PhotoBorderColor.Should().Be("#CBD5E1");

        var cover = new CoverConfig
        {
            TextColor = "#0f0",
            AccentColor = "not-a-hex"
        };
        cover.TextColor.Should().Be("#00FF00");
        cover.AccentColor.Should().Be("#38BDF8");
    }
}
