using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Core.Quality;
using FluentAssertions;
using Xunit;

namespace CalenderFramer.Core.Tests;

public class PhotoTransformSlotAndQualityTests
{
    [Fact]
    public void PhotoTransformMath_ContainZeroOverflowAndPanGuard()
    {
        var contain = PhotoTransformMath.ComputePlacement(
            new RectMm(0, 0, 100, 100),
            imgW: 2000,
            imgH: 1000,
            new PhotoTransform { FitMode = PhotoFitMode.Contain, Zoom = 1.0 });

        contain.OverflowX.Should().Be(0);
        contain.OverflowY.Should().Be(0);
        contain.EffectiveDpi.Should().Be((int)Math.Floor((25.4 / (100.0 / 2000.0)) + 0.5));

        var (ox, oy) = PhotoTransformMath.DeltaMmToNormalizedOffset(15, 15, contain.OverflowX, contain.OverflowY, 0, 0);
        ox.Should().Be(0);
        oy.Should().Be(0);
        double.IsNaN(ox).Should().BeFalse();
        double.IsNaN(oy).Should().BeFalse();
    }

    [Fact]
    public void PhotoTransformMath_Rotation90And270SwapDimensionsAndUpdateDpi()
    {
        var frame = new RectMm(10, 10, 120, 80);
        var p0 = PhotoTransformMath.ComputePlacement(frame, 1200, 800, new PhotoTransform { FitMode = PhotoFitMode.Contain, RotationDeg = 0 });
        var p90 = PhotoTransformMath.ComputePlacement(frame, 1200, 800, new PhotoTransform { FitMode = PhotoFitMode.Contain, RotationDeg = 90 });
        var p270 = PhotoTransformMath.ComputePlacement(frame, 1200, 800, new PhotoTransform { FitMode = PhotoFitMode.Contain, RotationDeg = 270 });

        p0.EffectiveDpi.Should().Be(254);
        p90.EffectiveDpi.Should().BeGreaterThan(p0.EffectiveDpi);
        p90.EffectiveDpi.Should().Be(p270.EffectiveDpi);
        p90.DrawnH.Should().BeApproximately(80, 0.01);
    }

    [Fact]
    public void PhotoTransformMath_DpiStatusAndCssFilter()
    {
        PhotoTransformMath.GetDpiStatus(149, 300).Level.Should().Be(DpiStatusLevel.Danger);
        PhotoTransformMath.GetDpiStatus(200, 300).Level.Should().Be(DpiStatusLevel.Warn);
        PhotoTransformMath.GetDpiStatus(240, 300).Level.Should().Be(DpiStatusLevel.Ok);

        PhotoTransformMath.BuildCssFilter(PhotoTransform.Default).Should().Be("none");
        PhotoTransformMath.BuildCssFilter(new PhotoTransform { Brightness = 1.2, Contrast = 0.9, Saturation = 0.0 })
            .Should().Be("brightness(1.20) contrast(0.90) saturate(0.00)");
    }

    [Fact]
    public void SlotAccessor_MigratesV1AndDetectsNonEmptySlotOrCaption()
    {
        var migrated = SlotAccessor.MigrateV1ToSlots(
            v1PhotoId: "p0",
            v1Transform: new PhotoTransform { FitMode = PhotoFitMode.Contain, Zoom = 1.5, OffsetX = 0.1, OffsetY = -0.1 },
            v1ExtraSlots: [new PhotoSlot("p1", new PhotoTransform { RotationDeg = 90, Saturation = 0.0 })]);

        migrated.Should().HaveCount(AppConstants.MaxCollageSlots);
        migrated[0].PhotoId.Should().Be("p0");
        migrated[0].PhotoTransform.FitMode.Should().Be(PhotoFitMode.Contain);
        migrated[1].PhotoId.Should().Be("p1");
        migrated[1].PhotoTransform.RotationDeg.Should().Be(90);
        migrated[2].PhotoId.Should().BeNull();

        var onlySlot1 = SheetAssignment.CreateEmpty();
        onlySlot1.Slots[1] = new PhotoSlot("p-only", PhotoTransform.Default);
        SlotAccessor.HasAnyPhoto(onlySlot1).Should().BeTrue();
        SlotAccessor.HasAnyContent(onlySlot1).Should().BeTrue();

        var onlyCaption = SheetAssignment.CreateEmpty();
        onlyCaption.Caption = "メモ";
        SlotAccessor.HasAnyPhoto(onlyCaption).Should().BeFalse();
        SlotAccessor.HasAnyContent(onlyCaption).Should().BeTrue();
    }

    [Fact]
    public void QualityChecker_DetectsOkWarnDangerEmptyAndCoverAndSlotIndex()
    {
        var state = CalendarState.CreateInitial();
        state.PhotoAssets["hi"] = new PhotoAssetMeta("hi", "hi.jpg", 4000, 3000);
        state.PhotoAssets["mid"] = new PhotoAssetMeta("mid", "mid.jpg", 1600, 1200);
        state.PhotoAssets["low"] = new PhotoAssetMeta("low", "low.jpg", 600, 400);

        state.Sheets = state.Sheets.Take(4).ToList();
        state.Sheets[0].Slots[0] = new PhotoSlot("hi", PhotoTransform.Default);
        state.Sheets[1].Slots[0] = new PhotoSlot("mid", PhotoTransform.Default);
        state.Sheets[2].Slots[0] = new PhotoSlot("low", PhotoTransform.Default);

        var report = QualityChecker.AnalyzeSheets(state, ExportScope.All);
        report.TotalSheets.Should().Be(4);
        report.OkCount.Should().Be(1);
        report.DangerCount.Should().Be(1);
        report.EmptyCount.Should().Be(1);
        report.Items[0].Code.Should().Be(QualityIssueCode.Ok);
        report.Items[1].Code.Should().Be(QualityIssueCode.LowDpiWarn);
        report.Items[2].Code.Should().Be(QualityIssueCode.LowDpiDanger);
        report.Items[3].Code.Should().Be(QualityIssueCode.NoPhoto);

        // With cover enabled & collage grid-2h
        state.Cover.Enabled = true;
        state.Cover.PhotoId = "hi";
        state.EditingTarget = EditingTarget.Cover;
        var coverSingle = QualityChecker.AnalyzeSheets(state, ExportScope.Single);
        coverSingle.TotalSheets.Should().Be(1);
        coverSingle.Items[0].IsCover.Should().BeTrue();
        coverSingle.Items[0].Title.Should().Be("表紙");

        state.Layout.CollagePreset = CollagePresetId.Grid2H;
        state.EditingTarget = EditingTarget.Sheet;
        state.SelectedSheetIndex = 0;
        var multiSingle = QualityChecker.AnalyzeSheets(state, ExportScope.Single);
        multiSingle.Items.Should().HaveCount(2);
        multiSingle.Items[0].SlotIndex.Should().Be(0);
        multiSingle.Items[1].SlotIndex.Should().Be(1);

        var allWithCover = QualityChecker.AnalyzeSheets(state, ExportScope.All);
        allWithCover.TotalSheets.Should().Be(5);
        allWithCover.Items[0].IsCover.Should().BeTrue();
    }
}
