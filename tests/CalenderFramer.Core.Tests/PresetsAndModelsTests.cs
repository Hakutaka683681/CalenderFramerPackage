using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Models;
using FluentAssertions;
using Xunit;

namespace CalenderFramer.Core.Tests;

public class PresetsAndModelsTests
{
    [Fact]
    public void AppConstants_MatchHtmlV2Specification()
    {
        AppConstants.AppName.Should().Be("CalenderFramer");
        AppConstants.CompatibleHtmlAppVersion.Should().Be("2.0");
        AppConstants.ProjectSchemaVersion.Should().Be(2);
        AppConstants.MaxCollageSlots.Should().Be(4);
        AppConstants.MaxHistory.Should().Be(30);
        AppConstants.DpiOptions.Should().Equal(150, 300, 350);
    }

    [Fact]
    public void CanvasPresets_Has12PresetsAnd4BleedPairs()
    {
        CanvasPresets.Ordered.Should().HaveCount(12);
        CanvasPresets.Ordered.Should().OnlyContain(p => !string.IsNullOrWhiteSpace(p.ShortLabel));
        CanvasPresets.BleedPresetPairs.Should().HaveCount(4);
        CanvasPresets.UnbleedPresetPairs.Should().HaveCount(4);

        foreach (var (stdId, bleedId) in CanvasPresets.BleedPresetPairs)
        {
            var std = CanvasPresets.GetById(stdId);
            var bleed = CanvasPresets.GetById(bleedId);
            bleed.BleedMm.Should().Be(3);
            bleed.WidthMm.Should().Be(std.WidthMm + 6);
            bleed.HeightMm.Should().Be(std.HeightMm + 6);
            CanvasPresets.UnbleedPresetPairs[bleedId].Should().Be(stdId);
        }
    }

    [Fact]
    public void CollageAndFontAndLabelPresets_MatchCounts()
    {
        CollagePresets.Ordered.Should().HaveCount(5);
        CollagePresets.GetById(CollagePresetId.Single).SlotCount.Should().Be(1);
        CollagePresets.GetById(CollagePresetId.Grid2H).SlotCount.Should().Be(2);
        CollagePresets.GetById(CollagePresetId.Grid2V).SlotCount.Should().Be(2);
        CollagePresets.GetById(CollagePresetId.Grid3).SlotCount.Should().Be(3);
        CollagePresets.GetById(CollagePresetId.Grid4).SlotCount.Should().Be(4);

        FontStylePresets.Ordered.Should().HaveCount(5);
        LabelPresets.WeekdayPresets.Should().HaveCount(6);
        LabelPresets.MonthPresets.Should().HaveCount(7);
        LabelPresets.ModeSpecs.Should().HaveCount(3);
        LabelPresets.LayoutTemplates.Should().HaveCount(4);
    }

    [Fact]
    public void BuiltinTemplates_Contains4ExpectedTemplates()
    {
        BuiltinTemplates.All.Should().HaveCount(4);
        BuiltinTemplates.All.Select(t => t.Id).Should().Equal(
            "builtin-wall-modern",
            "builtin-desk-cd",
            "builtin-postcard-wa",
            "builtin-gallery-dark");

        var dark = BuiltinTemplates.All.Single(t => t.Id == "builtin-gallery-dark");
        dark.Data.Canvas.WidthMm.Should().Be(420);
        dark.Data.Canvas.HeightMm.Should().Be(297);
        dark.Data.Canvas.BackgroundColor.Should().Be("#0F172A");
        dark.Data.Cover.Enabled.Should().BeTrue();
        dark.Data.Cover.LayoutStyle.Should().Be(CoverLayoutStyle.FullBleedOverlay);
    }

    [Fact]
    public void CalendarStateCreateInitial_MatchesHtmlV2Defaults()
    {
        var state = CalendarState.CreateInitial();

        state.Year.Should().Be(2027);
        state.StartMonth.Should().Be(1);
        state.Mode.Should().Be(CalendarMode.Mode1M);
        state.EditingTarget.Should().Be(EditingTarget.Sheet);
        state.SelectedSheetIndex.Should().Be(0);
        state.SelectedSlotIndex.Should().Be(0);
        state.ActiveTab.Should().Be(InspectorTab.Canvas);
        state.Cover.Enabled.Should().BeFalse();
        state.View.ShowPrintGuides.Should().BeFalse();
        state.View.SafeMarginMm.Should().Be(3);
        state.Canvas.PresetId.Should().Be("a4");
        state.Canvas.BleedMm.Should().Be(0);
        state.Canvas.Dpi.Should().Be(300);
        state.Label.ShowHolidays.Should().BeTrue();
        state.Label.ShowHolidayNames.Should().BeTrue();
        state.Label.FontStyle.Should().Be(FontStyleId.Gothic);
        state.Label.HeaderFontScale.Should().Be(1.0);
        state.Label.WeekdayFontScale.Should().Be(1.0);
        state.Label.DayFontScale.Should().Be(1.0);
        state.Layout.TemplateId.Should().Be(LayoutTemplateId.PhotoTop);
        state.Layout.PhotoBorderless.Should().BeFalse();
        state.Layout.ShowSeparators.Should().BeTrue();
        state.Layout.PhotoRadiusMm.Should().Be(0);
        state.Layout.PhotoBorderWidthMm.Should().Be(0);
        state.Sheets.Should().HaveCount(12);
        state.Sheets.Should().OnlyContain(s => s.Slots.Length == 4);
    }

    [Fact]
    public void PhotoTransform_Normalize_ClampsValuesAndSnapsRotation()
    {
        var normalized = new PhotoTransform
        {
            FitMode = PhotoFitMode.Contain,
            Zoom = 9.0,
            OffsetX = -5.0,
            OffsetY = 5.0,
            Brightness = 0.1,
            Contrast = 3.0,
            Saturation = -1.0,
            RotationDeg = -90
        }.Normalize();

        normalized.FitMode.Should().Be(PhotoFitMode.Contain);
        normalized.Zoom.Should().Be(3.0);
        normalized.OffsetX.Should().Be(-1.0);
        normalized.OffsetY.Should().Be(1.0);
        normalized.Brightness.Should().Be(0.5);
        normalized.Contrast.Should().Be(1.5);
        normalized.Saturation.Should().Be(0.0);
        normalized.RotationDeg.Should().Be(270);

        PhotoTransform.NormalizeRotationDeg(44).Should().Be(0);
        PhotoTransform.NormalizeRotationDeg(45).Should().Be(90);
        PhotoTransform.NormalizeRotationDeg(450).Should().Be(90);
    }

    [Fact]
    public void EnumWireExtensions_RoundTripAllWireValues()
    {
        foreach (var v in Enum.GetValues<CalendarMode>())
            EnumWireExtensions.ParseCalendarMode(v.ToWireString()).Should().Be(v);
        foreach (var v in Enum.GetValues<WeekdayFormat>())
            EnumWireExtensions.ParseWeekdayFormat(v.ToWireString()).Should().Be(v);
        foreach (var v in Enum.GetValues<MonthFormat>())
            EnumWireExtensions.ParseMonthFormat(v.ToWireString()).Should().Be(v);
        foreach (var v in Enum.GetValues<FontStyleId>())
            EnumWireExtensions.ParseFontStyleId(v.ToWireString()).Should().Be(v);
        foreach (var v in Enum.GetValues<LayoutTemplateId>())
            EnumWireExtensions.ParseLayoutTemplateId(v.ToWireString()).Should().Be(v);
        foreach (var v in Enum.GetValues<CollagePresetId>())
            EnumWireExtensions.ParseCollagePresetId(v.ToWireString()).Should().Be(v);
        foreach (var v in Enum.GetValues<CoverLayoutStyle>())
            EnumWireExtensions.ParseCoverLayoutStyle(v.ToWireString()).Should().Be(v);
    }
}
