using CalenderFramer.Core.Calendar;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using FluentAssertions;
using Xunit;

namespace CalenderFramer.Core.Tests;

public class LabelFormatterTests
{
    [Fact]
    public void GetMonthLabel_TraditionalAndYearHeaderDoubleSpace()
    {
        var cfg = new LabelConfig
        {
            MonthFormat = MonthFormat.JaTraditional,
            ShowYearInHeader = false
        };
        LabelFormatter.GetMonthLabel(1, cfg, 2027).Should().Be("睦月");
        LabelFormatter.GetMonthLabel(12, cfg, 2027).Should().Be("師走");

        cfg.ShowYearInHeader = true;
        LabelFormatter.GetMonthLabel(1, cfg, 2027).Should().Be("2027  睦月");
    }

    [Fact]
    public void GetWeekdayLabels_CustomMondayRotationAndBlankFallback()
    {
        var cfg = new LabelConfig
        {
            WeekStart = WeekStart.Monday,
            WeekdayFormat = WeekdayFormat.Custom,
            CustomWeekdays = ["SunC", "MonC", "   ", "WedC", "ThuC", "FriC", "SatC"]
        };

        var labels = LabelFormatter.GetWeekdayLabels(cfg);
        labels.Should().Equal("MonC", "火", "WedC", "ThuC", "FriC", "SatC", "SunC");
    }

    [Fact]
    public void GetSheetShortTitle_HandlesRolledYearAndWaveDash()
    {
        var cfg = new LabelConfig { MonthFormat = MonthFormat.JaNum };

        var aprTitle = LabelFormatter.GetSheetShortTitle([1, 2, 3], cfg, baseYear: 2027, startMonth: 4);
        aprTitle.Should().Be("2028  1月 \u301C 2028  3月");

        var janTitle = LabelFormatter.GetSheetShortTitle([1], cfg, baseYear: 2027, startMonth: 1);
        janTitle.Should().Be("1月");
        janTitle.Should().NotContain("2027");
    }

    [Fact]
    public void GetFontStack_ReturnsNonEmptyForAllPresets()
    {
        foreach (var style in Enum.GetValues<FontStyleId>())
        {
            LabelFormatter.GetFontStack(new LabelConfig { FontStyle = style }).Should().NotBeNullOrWhiteSpace();
        }

        LabelFormatter.GetFontStack(null).Should().Be(FontStylePresets.GetById(FontStyleId.Gothic).CssStack);
    }

    [Fact]
    public void FitFontSizeToWidth_AndFallbackTextMeasurer_HandleEmojiAndZwj()
    {
        var fitted = LabelFormatter.FitFontSizeToWidth("🎂新年1月", maxWidthMm: 40, baseFontSizeMm: 10);
        double.IsFinite(fitted).Should().BeTrue();
        fitted.Should().BeGreaterThan(0);

        var emWide = FallbackTextMeasurer.Instance.MeasureEmRatio("WEDNESDAY", FontStyleId.Gothic, 700);
        var emZwj = FallbackTextMeasurer.Instance.MeasureEmRatio("👨‍👩‍👧‍👦", FontStyleId.Gothic, 600);
        emWide.Should().BeGreaterThan(2.0);
        emZwj.Should().BeGreaterThan(0.3).And.BeLessThan(3.0);
    }
}
