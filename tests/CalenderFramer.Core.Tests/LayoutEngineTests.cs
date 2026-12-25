using CalenderFramer.Core.Calendar;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using FluentAssertions;
using Xunit;

namespace CalenderFramer.Core.Tests;

public class LayoutEngineTests
{
    [Fact]
    public void ComputeSheetLayout_All72Combinations_StayInBoundsWithoutOverlap()
    {
        LayoutTemplateId[] templates =
        [
            LayoutTemplateId.PhotoTop,
            LayoutTemplateId.PhotoBottom,
            LayoutTemplateId.PhotoLeft,
            LayoutTemplateId.PhotoRight
        ];
        CalendarMode[] modes = [CalendarMode.Mode1M, CalendarMode.Mode2M, CalendarMode.Mode3M];
        string[] presetIds = ["l-size", "a4", "cd-square"];

        foreach (var tpl in templates)
        {
            foreach (var borderless in new[] { false, true })
            {
                foreach (var mode in modes)
                {
                    foreach (var presetId in presetIds)
                    {
                        var preset = CanvasPresets.GetById(presetId);
                        var canvas = new CanvasConfig
                        {
                            PresetId = presetId,
                            WidthMm = preset.WidthMm,
                            HeightMm = preset.HeightMm
                        };
                        var layout = new LayoutConfig
                        {
                            TemplateId = tpl,
                            PhotoBorderless = borderless
                        };
                        var months = CalendarGenerator.GetMonthsForSheet(mode, 0);

                        var geom = LayoutEngine.ComputeSheetLayout(canvas, layout, mode, months);
                        var pf = geom.PhotoFrame;
                        var ca = geom.CalendarArea;

                        pf.W.Should().BeGreaterThan(0);
                        pf.H.Should().BeGreaterThan(0);
                        pf.X.Should().BeGreaterOrEqualTo(-0.001);
                        pf.Y.Should().BeGreaterOrEqualTo(-0.001);
                        pf.Right.Should().BeLessOrEqualTo(preset.WidthMm + 0.01);
                        pf.Bottom.Should().BeLessOrEqualTo(preset.HeightMm + 0.01);

                        var noOverlap = pf.Right <= ca.X + 0.01
                            || ca.Right <= pf.X + 0.01
                            || pf.Bottom <= ca.Y + 0.01
                            || ca.Bottom <= pf.Y + 0.01;
                        noOverlap.Should().BeTrue($"{tpl} borderless={borderless} {mode} {presetId}");

                        if (borderless)
                        {
                            switch (tpl)
                            {
                                case LayoutTemplateId.PhotoTop:
                                    pf.X.Should().BeApproximately(0, 1e-6);
                                    pf.Y.Should().BeApproximately(0, 1e-6);
                                    pf.W.Should().BeApproximately(preset.WidthMm, 1e-6);
                                    break;
                                case LayoutTemplateId.PhotoBottom:
                                    pf.X.Should().BeApproximately(0, 1e-6);
                                    pf.Bottom.Should().BeApproximately(preset.HeightMm, 1e-6);
                                    pf.W.Should().BeApproximately(preset.WidthMm, 1e-6);
                                    break;
                                case LayoutTemplateId.PhotoLeft:
                                    pf.X.Should().BeApproximately(0, 1e-6);
                                    pf.Y.Should().BeApproximately(0, 1e-6);
                                    pf.H.Should().BeApproximately(preset.HeightMm, 1e-6);
                                    break;
                                case LayoutTemplateId.PhotoRight:
                                    pf.Right.Should().BeApproximately(preset.WidthMm, 1e-6);
                                    pf.Y.Should().BeApproximately(0, 1e-6);
                                    pf.H.Should().BeApproximately(preset.HeightMm, 1e-6);
                                    break;
                            }
                        }

                        foreach (var blk in geom.Blocks)
                        {
                            blk.X.Should().BeGreaterOrEqualTo(0);
                            blk.Y.Should().BeGreaterOrEqualTo(0);
                            (blk.X + blk.W).Should().BeLessOrEqualTo(preset.WidthMm + 0.01);
                            (blk.Y + blk.H).Should().BeLessOrEqualTo(preset.HeightMm + 0.01);
                        }
                    }
                }
            }
        }
    }

    [Fact]
    public void LandscapePhotoTop_RemainsVerticalTopBottom()
    {
        var canvas = new CanvasConfig { WidthMm = 297, HeightMm = 210, Orientation = PaperOrientation.Landscape };
        var layout = new LayoutConfig { TemplateId = LayoutTemplateId.PhotoTop, PhotoBorderless = true };

        var geom = LayoutEngine.ComputeSheetLayout(canvas, layout, CalendarMode.Mode1M, [1]);

        geom.PhotoFrame.Y.Should().BeLessThan(geom.CalendarArea.Y);
        geom.PhotoFrame.W.Should().BeApproximately(297, 1e-6);
    }

    [Fact]
    public void IndependentFontScales_AreMonotonicClampedAndNonInterfering()
    {
        var canvas = new CanvasConfig();
        var layout = new LayoutConfig();

        var small = LayoutEngine.ComputeSheetLayout(canvas, layout, CalendarMode.Mode1M, [1], new LabelConfig { HeaderFontScale = 0.7, WeekdayFontScale = 0.7, DayFontScale = 0.7 }).Blocks[0];
        var mid = LayoutEngine.ComputeSheetLayout(canvas, layout, CalendarMode.Mode1M, [1], new LabelConfig { HeaderFontScale = 1.0, WeekdayFontScale = 1.0, DayFontScale = 1.0 }).Blocks[0];
        var big = LayoutEngine.ComputeSheetLayout(canvas, layout, CalendarMode.Mode1M, [1], new LabelConfig { HeaderFontScale = 1.4, WeekdayFontScale = 1.4, DayFontScale = 1.4 }).Blocks[0];

        small.HeaderFontSizeMm.Should().BeLessThan(mid.HeaderFontSizeMm).And.BeLessThan(big.HeaderFontSizeMm);
        small.WeekdayFontSizeMm.Should().BeLessThan(mid.WeekdayFontSizeMm).And.BeLessThan(big.WeekdayFontSizeMm);
        small.DayFontSizeMm.Should().BeLessThan(mid.DayFontSizeMm).And.BeLessThan(big.DayFontSizeMm);
        big.DayFontSizeMm.Should().BeLessOrEqualTo((big.RowH * 0.80) + 0.001);

        var hdrOnly = LayoutEngine.ComputeSheetLayout(canvas, layout, CalendarMode.Mode1M, [1], new LabelConfig { HeaderFontScale = 1.3, WeekdayFontScale = 1.0, DayFontScale = 1.0 }).Blocks[0];
        hdrOnly.HeaderFontSizeMm.Should().BeGreaterThan(mid.HeaderFontSizeMm);
        hdrOnly.WeekdayFontSizeMm.Should().Be(mid.WeekdayFontSizeMm);
        hdrOnly.DayFontSizeMm.Should().Be(mid.DayFontSizeMm);

        var wdOnly = LayoutEngine.ComputeSheetLayout(canvas, layout, CalendarMode.Mode1M, [1], new LabelConfig { HeaderFontScale = 1.0, WeekdayFontScale = 0.8, DayFontScale = 1.0 }).Blocks[0];
        wdOnly.WeekdayFontSizeMm.Should().BeLessThan(mid.WeekdayFontSizeMm);
        wdOnly.HeaderFontSizeMm.Should().Be(mid.HeaderFontSizeMm);
        wdOnly.DayFontSizeMm.Should().Be(mid.DayFontSizeMm);

        var dayOnly = LayoutEngine.ComputeSheetLayout(canvas, layout, CalendarMode.Mode1M, [1], new LabelConfig { HeaderFontScale = 1.0, WeekdayFontScale = 1.0, DayFontScale = 1.25 }).Blocks[0];
        dayOnly.DayFontSizeMm.Should().BeGreaterThan(mid.DayFontSizeMm);
        dayOnly.HolidayFontSizeMm.Should().BeGreaterThan(mid.HolidayFontSizeMm);
        dayOnly.HeaderFontSizeMm.Should().Be(mid.HeaderFontSizeMm);
        dayOnly.WeekdayFontSizeMm.Should().Be(mid.WeekdayFontSizeMm);

        var legacy = LayoutEngine.ComputeSheetLayout(canvas, layout, CalendarMode.Mode1M, [1], labelConfig: null, legacySingleFontScale: 1.2).Blocks[0];
        legacy.HeaderFontSizeMm.Should().BeGreaterThan(mid.HeaderFontSizeMm);
        legacy.WeekdayFontSizeMm.Should().BeGreaterThan(mid.WeekdayFontSizeMm);
        legacy.DayFontSizeMm.Should().BeGreaterThan(mid.DayFontSizeMm);
    }

    [Fact]
    public void PhotoFrameStyle_SuppressesOuterCornersAndEdgesWhenBorderless()
    {
        var a4 = new CanvasConfig { WidthMm = 210, HeightMm = 297 };

        var bordered = LayoutEngine.ComputeSheetLayout(
            a4,
            new LayoutConfig { TemplateId = LayoutTemplateId.PhotoTop, PhotoBorderless = false, PhotoRadiusMm = 8, PhotoBorderWidthMm = 2 },
            CalendarMode.Mode1M,
            [1]);
        bordered.PhotoStyle.Radii.TopLeft.Should().Be(8);
        bordered.PhotoStyle.Radii.BottomRight.Should().Be(8);
        bordered.PhotoStyle.IsFullBorder.Should().BeTrue();

        var cases = new (LayoutTemplateId Template, Func<EdgeFlags, bool> OnlyExpectedEdge)[]
        {
            (LayoutTemplateId.PhotoTop, e => e.Bottom && !e.Top && !e.Left && !e.Right),
            (LayoutTemplateId.PhotoBottom, e => e.Top && !e.Bottom && !e.Left && !e.Right),
            (LayoutTemplateId.PhotoLeft, e => e.Right && !e.Left && !e.Top && !e.Bottom),
            (LayoutTemplateId.PhotoRight, e => e.Left && !e.Right && !e.Top && !e.Bottom)
        };

        foreach (var (tpl, check) in cases)
        {
            var geom = LayoutEngine.ComputeSheetLayout(
                a4,
                new LayoutConfig { TemplateId = tpl, PhotoBorderless = true, PhotoRadiusMm = 10, PhotoBorderWidthMm = 2 },
                CalendarMode.Mode1M,
                [1]);
            geom.PhotoStyle.MaxRadiusMm.Should().Be(0);
            geom.PhotoStyle.IsFullBorder.Should().BeFalse();
            check(geom.PhotoStyle.Edges).Should().BeTrue($"borderless {tpl} should keep only inner edge");
        }
    }

    [Fact]
    public void Collage5Presets_BorderedAndBorderless_MaintainSlotCountAndNonOverlappingCaption()
    {
        var canvas = new CanvasConfig { WidthMm = 210, HeightMm = 297, BleedMm = 0 };
        foreach (var preset in CollagePresets.Ordered)
        {
            foreach (var borderless in new[] { false, true })
            {
                var layout = new LayoutConfig
                {
                    TemplateId = LayoutTemplateId.PhotoTop,
                    PhotoBorderless = borderless,
                    PhotoRatio = 0.56,
                    MarginMm = 10,
                    PhotoRadiusMm = 2,
                    PhotoBorderWidthMm = 0.5,
                    CollagePreset = preset.Id,
                    ShowPhotoCaption = true
                };

                var geom = LayoutEngine.ComputeSheetLayout(canvas, layout, CalendarMode.Mode1M, [3], new LabelConfig());
                geom.PhotoSlots.Should().HaveCount(preset.SlotCount);
                geom.CaptionRect.Should().NotBeNull();
                geom.CaptionRect!.Y.Should().BeGreaterOrEqualTo(geom.PhotoFrame.Bottom - 0.01);
                geom.CalendarArea.Y.Should().BeGreaterOrEqualTo(geom.CaptionRect.ToRectMm().Bottom - 0.01);
            }
        }
    }

    [Fact]
    public void ExtremePaperSizes_KeepBlocksInBoundsAndCaptionNonOverlapping()
    {
        (double W, double H)[] dims = [(20, 20), (1000, 20), (20, 1000), (35, 45)];
        CalendarMode[] modes = [CalendarMode.Mode1M, CalendarMode.Mode3M];
        LayoutTemplateId[] templates =
        [
            LayoutTemplateId.PhotoTop,
            LayoutTemplateId.PhotoBottom,
            LayoutTemplateId.PhotoLeft,
            LayoutTemplateId.PhotoRight
        ];

        foreach (var (w, h) in dims)
        {
            foreach (var mode in modes)
            {
                foreach (var tpl in templates)
                {
                    var canvas = new CanvasConfig { WidthMm = w, HeightMm = h, BleedMm = 0 };
                    var layout = new LayoutConfig
                    {
                        TemplateId = tpl,
                        ShowPhotoCaption = true,
                        PhotoRatio = 0.72
                    };
                    var geom = LayoutEngine.ComputeSheetLayout(canvas, layout, mode, CalendarGenerator.GetMonthsForSheet(mode, 0), new LabelConfig());

                    foreach (var blk in geom.Blocks)
                    {
                        blk.X.Should().BeGreaterOrEqualTo(-0.01);
                        blk.Y.Should().BeGreaterOrEqualTo(-0.01);
                        (blk.X + blk.W).Should().BeLessOrEqualTo(w + 0.05);
                        (blk.Y + blk.H).Should().BeLessOrEqualTo(h + 0.05);
                        (blk.GridY + blk.GridH).Should().BeLessOrEqualTo(blk.Y + blk.H + 0.05);
                    }

                    if (geom.CaptionRect is not null)
                    {
                        var cr = geom.CaptionRect.ToRectMm();
                        var pf = geom.PhotoFrame;
                        var ca = geom.CalendarArea;

                        var noCapCal = cr.Right <= ca.X + 0.05 || ca.Right <= cr.X + 0.05 || cr.Bottom <= ca.Y + 0.05 || ca.Bottom <= cr.Y + 0.05;
                        var noCapPhoto = cr.Right <= pf.X + 0.05 || pf.Right <= cr.X + 0.05 || cr.Bottom <= pf.Y + 0.05 || pf.Bottom <= cr.Y + 0.05;
                        noCapCal.Should().BeTrue();
                        noCapPhoto.Should().BeTrue();
                    }
                }
            }
        }
    }

    [Fact]
    public void ResolveSheetCaption_PrioritizesManualTruncates80AndFallsBackToSlot1Exif()
    {
        var state = CalendarState.CreateInitial();
        state.Layout.CollagePreset = CollagePresetId.Grid2H;
        state.Layout.ShowPhotoCaption = true;
        state.Layout.AutoCaptionFromExif = true;

        state.PhotoAssets["p1"] = new PhotoAssetMeta("p1", "exif.jpg", 2000, 1500, new ExifDateInfo(2026, 3, 10, "2026.03.10", "2026:03:10 00:00:00"));
        var sheet = state.Sheets[0];
        sheet.Slots[1] = new PhotoSlot("p1", PhotoTransform.Default);

        LayoutEngine.ResolveSheetCaption(sheet, state).Should().Be("2026.03.10");

        sheet.Caption = "  手動タイトル  ";
        LayoutEngine.ResolveSheetCaption(sheet, state).Should().Be("手動タイトル");

        sheet.Caption = new string('あ', 100);
        LayoutEngine.ResolveSheetCaption(sheet, state).Should().HaveLength(AppConstants.MaxCaptionLength);

        state.Layout.ShowPhotoCaption = false;
        LayoutEngine.ResolveSheetCaption(sheet, state).Should().BeEmpty();
    }

    [Fact]
    public void ComputeBlockRenderModel_MatchesAnchorsHolidaysAndAprilStartRollover()
    {
        var state = CalendarState.CreateInitial();
        state.Year = 2027;
        state.StartMonth = 1;
        state.Label.HeaderAlign = HorizontalTextAlign.Left;
        state.Label.DayAlign = HorizontalTextAlign.Right;

        var geom = LayoutEngine.ComputeSheetLayout(state.Canvas, state.Layout, CalendarMode.Mode1M, [3], state.Label);
        var model = LayoutEngine.ComputeBlockRenderModel(geom.Blocks[0], state);

        model.HeaderAnchor.Should().Be("start");
        model.DayAnchor.Should().Be("end");
        model.Weekdays.Should().HaveCount(7);
        model.Days.Should().HaveCount(31);
        model.Days.Single(d => d.Date == 21).HolidayName.Should().Be("春分の日");

        // April start rollover: 2027 -> Feb 2028 (29 days), Mar 2028 (20th equinox)
        state.StartMonth = 4;
        var gFeb = LayoutEngine.ComputeSheetLayout(state.Canvas, state.Layout, CalendarMode.Mode1M, [2], state.Label);
        var febModel = LayoutEngine.ComputeBlockRenderModel(gFeb.Blocks[0], state);
        febModel.EffectiveYear.Should().Be(2028);
        febModel.Header.Text.Should().Contain("2028");
        febModel.Days.Should().HaveCount(29);

        var gMar = LayoutEngine.ComputeSheetLayout(state.Canvas, state.Layout, CalendarMode.Mode1M, [3], state.Label);
        var marModel = LayoutEngine.ComputeBlockRenderModel(gMar.Blocks[0], state);
        marModel.EffectiveYear.Should().Be(2028);
        marModel.Days.Single(d => d.Date == 20).HolidayName.Should().Be("春分の日");
        marModel.Days.Single(d => d.Date == 21).IsHoliday.Should().BeFalse();
    }
}
