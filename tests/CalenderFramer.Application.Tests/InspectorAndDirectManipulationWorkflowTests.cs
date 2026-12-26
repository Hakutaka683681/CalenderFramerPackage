using CalenderFramer.Application.State;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using FluentAssertions;
using Xunit;

namespace CalenderFramer.Application.Tests;

public sealed class InspectorAndDirectManipulationWorkflowTests
{
    private static PhotoAssetMeta MakeAsset(string id, int width = 3000, int height = 2000) =>
        new(
            Id: id,
            Name: $"{id}.jpg",
            NaturalWidth: width,
            NaturalHeight: height);

    [Fact]
    public void CanvasPresets_Orientation_BleedPairs_AndUnitSwitchPreserveExactMm()
    {
        using var store = new CalendarStore();

        // 12プリセットすべて適用可能
        CanvasPresets.Ordered.Should().HaveCount(12);
        foreach (var preset in CanvasPresets.Ordered)
        {
            store.ApplyCanvasPreset(preset.Id);
            store.State.Canvas.PresetId.Should().Be(preset.Id);
        }

        // 正方形プリセットは向き切替をロック
        store.ApplyCanvasPreset("cd-square");
        store.State.Canvas.WidthMm.Should().Be(120);
        store.State.Canvas.HeightMm.Should().Be(120);
        var orientBefore = store.State.Canvas.Orientation;
        store.SetOrientation(orientBefore == PaperOrientation.Portrait ? PaperOrientation.Landscape : PaperOrientation.Portrait);
        store.State.Canvas.Orientation.Should().Be(orientBefore);
        store.State.Canvas.WidthMm.Should().Be(120);
        store.State.Canvas.HeightMm.Should().Be(120);

        // 0mm <-> +3mm ペア自動遷移 (A4 <-> print-a4-bleed)
        store.ApplyCanvasPreset("a4");
        store.SetCanvasBleedMm(3);
        store.State.Canvas.PresetId.Should().Be("print-a4-bleed");
        store.State.Canvas.WidthMm.Should().Be(216);
        store.State.Canvas.HeightMm.Should().Be(303);
        store.State.Canvas.BleedMm.Should().Be(3);

        store.SetCanvasBleedMm(0);
        store.State.Canvas.PresetId.Should().Be("a4");
        store.State.Canvas.WidthMm.Should().Be(210);
        store.State.Canvas.HeightMm.Should().Be(297);

        // カスタムサイズでの +3mm 加減算
        store.SetCustomSizeMm(150.5, 200.25);
        store.SetCanvasBleedMm(3);
        store.State.Canvas.PresetId.Should().Be("custom");
        store.State.Canvas.WidthMm.Should().BeApproximately(156.5, 1e-6);
        store.State.Canvas.HeightMm.Should().BeApproximately(206.25, 1e-6);

        // mm <-> px 単位切替で内部の厳密な mm 寸法を劣化させない
        var rawW = store.State.Canvas.WidthMm;
        var rawH = store.State.Canvas.HeightMm;
        store.SetDisplayUnit(DisplayUnit.Px);
        store.State.Canvas.WidthMm.Should().Be(rawW);
        store.State.Canvas.HeightMm.Should().Be(rawH);
        store.SetDisplayUnit(DisplayUnit.Mm);
        store.State.Canvas.WidthMm.Should().Be(rawW);
        store.State.Canvas.HeightMm.Should().Be(rawH);
    }

    [Fact]
    public void BackgroundColorLiveTransaction_NormalizesAndUndoesInSingleStep()
    {
        using var store = new CalendarStore();
        var scopes = new List<StateChangeScope>();
        using var sub = store.Subscribe((_, s) => scopes.Add(s));

        store.BeginTransaction();
        store.SetBackgroundColor("#123", StateChangeScope.PreviewOnly, skipHistory: true);
        store.SetBackgroundColor("#abcdef", StateChangeScope.PreviewOnly, skipHistory: true);
        store.State.Canvas.BackgroundColor.Should().Be("#ABCDEF");
        store.History.PastCount.Should().Be(0);

        store.CommitTransaction(StateChangeScope.ToolbarOnly).Should().BeTrue();
        store.History.PastCount.Should().Be(1);
        scopes.Should().Contain(StateChangeScope.PreviewOnly);
        scopes.Last().Should().Be(StateChangeScope.ToolbarOnly);

        store.Undo().Should().BeTrue();
        store.State.Canvas.BackgroundColor.Should().Be("#FFFFFF");
    }

    [Fact]
    public void PhotoInspector_MultiSlotDetach_FitAll_Rotate_AndResetScopes()
    {
        using var store = new CalendarStore();
        store.UpdateLayout(static l => l.CollagePreset = CollagePresetId.Grid2H);
        var a1 = MakeAsset("p1");
        var a2 = MakeAsset("p2");
        store.AddPhotoAssets([a1, a2], autoAssignEmpty: true);

        // 2枠目を選択して p2 のみ取り外し、1枠目は維持
        store.SelectSlot(1);
        store.State.SelectedSlotIndex.Should().Be(1);
        store.State.Sheets[0].Slots[0].PhotoId.Should().Be("p1");
        store.State.Sheets[0].Slots[1].PhotoId.Should().Be("p2");

        store.AssignPhotoToSheet(0, null, slotIndex: 1);
        store.State.Sheets[0].Slots[0].PhotoId.Should().Be("p1");
        store.State.Sheets[0].Slots[1].PhotoId.Should().BeNull();

        // 1枠目を選択してフィット方式・回転・色調・ズームを設定
        store.SelectSlot(0);
        store.UpdateSelectedPhotoTransform(static t => t with { FitMode = PhotoFitMode.Contain, Zoom = 1.8, OffsetX = 0.4, OffsetY = -0.3 });
        store.RotateSelectedPhoto(90);
        store.State.Sheets[0].Slots[0].PhotoTransform.RotationDeg.Should().Be(90);
        store.State.Sheets[0].Slots[0].PhotoTransform.OffsetX.Should().Be(0.0);
        store.State.Sheets[0].Slots[0].PhotoTransform.OffsetY.Should().Be(0.0);

        store.UpdateSelectedPhotoTransform(static t => t with { Brightness = 1.2, Contrast = 1.1, Saturation = 0.7, OffsetX = 0.2 });

        // 回転・色調リセットは Zoom / FitMode / Offset を維持
        store.ResetSelectedPhotoAdjustments();
        var afterAdjReset = store.State.Sheets[0].Slots[0].PhotoTransform;
        afterAdjReset.RotationDeg.Should().Be(0);
        afterAdjReset.Brightness.Should().Be(1.0);
        afterAdjReset.Contrast.Should().Be(1.0);
        afterAdjReset.Saturation.Should().Be(1.0);
        afterAdjReset.Zoom.Should().BeApproximately(1.8, 1e-6);
        afterAdjReset.FitMode.Should().Be(PhotoFitMode.Contain);

        // 全調整リセットは FitMode を維持したまま Zoom/Offset を初期化
        store.ResetSelectedPhotoTransform();
        var afterAllReset = store.State.Sheets[0].Slots[0].PhotoTransform;
        afterAllReset.FitMode.Should().Be(PhotoFitMode.Contain);
        afterAllReset.Zoom.Should().Be(1.0);
        afterAllReset.OffsetX.Should().Be(0.0);
        afterAllReset.OffsetY.Should().Be(0.0);

        // 全シートへフィット方式統一
        store.ApplyFitModeToAllSheets(PhotoFitMode.Cover);
        store.State.Cover.PhotoTransform.FitMode.Should().Be(PhotoFitMode.Cover);
        store.State.Sheets.Should().AllSatisfy(sh =>
            sh.Slots.Should().AllSatisfy(sl => sl.PhotoTransform.FitMode.Should().Be(PhotoFitMode.Cover)));
    }

    [Fact]
    public void StageDirectPanAndWheelZoom_CommitAsSingleUndoSteps()
    {
        using var store = new CalendarStore();
        store.AddPhotoAssets([MakeAsset("pan-img", 4000, 2000)], autoAssignEmpty: true);

        var baseHistory = store.History.PastCount;
        var frame = new RectMm(10, 10, 100, 100);
        store.UpdateSelectedPhotoTransform(static t => t with { Zoom = 2.0 });
        store.History.PastCount.Should().Be(baseHistory + 1);

        // パン操作（Begin -> PhotoTransformLive 複数回 -> Commit(ToolbarOnly)）
        var scopes = new List<StateChangeScope>();
        using var sub = store.Subscribe((_, s) => scopes.Add(s));

        store.BeginTransaction();
        var place = PhotoTransformMath.ComputePlacement(frame, 4000, 2000, store.GetActivePhotoSlot().PhotoTransform);
        var (ox1, oy1) = PhotoTransformMath.DeltaMmToNormalizedOffset(10, -5, place.OverflowX, place.OverflowY, 0, 0);
        store.UpdateSelectedPhotoTransform(t => t with { OffsetX = ox1, OffsetY = oy1 }, StateChangeScope.PhotoTransformLive, skipHistory: true);
        var (ox2, oy2) = PhotoTransformMath.DeltaMmToNormalizedOffset(20, -10, place.OverflowX, place.OverflowY, 0, 0);
        store.UpdateSelectedPhotoTransform(t => t with { OffsetX = ox2, OffsetY = oy2 }, StateChangeScope.PhotoTransformLive, skipHistory: true);
        store.History.PastCount.Should().Be(baseHistory + 1);

        store.CommitTransaction(StateChangeScope.ToolbarOnly).Should().BeTrue();
        store.History.PastCount.Should().Be(baseHistory + 2);
        scopes.Should().OnlyContain(s => s == StateChangeScope.PhotoTransformLive || s == StateChangeScope.ToolbarOnly);

        // Undo 1回でパン開始前へ戻る
        store.Undo().Should().BeTrue();
        store.GetActivePhotoSlot().PhotoTransform.OffsetX.Should().Be(0.0);
        store.GetActivePhotoSlot().PhotoTransform.OffsetY.Should().Be(0.0);

        // ホイールズーム連続操作 (デバウンスを FlushPending で即時確定)
        store.ScheduleWheelCommit(debounceMs: 5000);
        store.UpdateSelectedPhotoTransform(static t => t with { Zoom = 2.08 }, StateChangeScope.PhotoTransformLive, skipHistory: true);
        store.UpdateSelectedPhotoTransform(static t => t with { Zoom = 2.16 }, StateChangeScope.PhotoTransformLive, skipHistory: true);
        store.History.FlushPending(store.State);
        store.History.PastCount.Should().Be(baseHistory + 2);

        store.Undo().Should().BeTrue();
        store.GetActivePhotoSlot().PhotoTransform.Zoom.Should().BeApproximately(2.0, 1e-6);
    }

    [Fact]
    public void SwapSheetPhotos_SwapsAllSlotsAndCaptionAndUndoesCleanly()
    {
        using var store = new CalendarStore();
        store.UpdateLayout(static l => l.CollagePreset = CollagePresetId.Grid2H);
        store.AddPhotoAssets([MakeAsset("s0a"), MakeAsset("s0b"), MakeAsset("s1a")], autoAssignEmpty: true);
        store.UpdateSheetCaption(0, "January Trip", StateChangeScope.All);
        store.UpdateSheetCaption(1, "February Snow", StateChangeScope.All);

        store.SwapSheetPhotos(0, 1).Should().BeTrue();
        store.State.SelectedSheetIndex.Should().Be(1);
        store.State.Sheets[0].Slots[0].PhotoId.Should().Be("s1a");
        store.State.Sheets[0].Slots[1].PhotoId.Should().BeNull();
        store.State.Sheets[0].Caption.Should().Be("February Snow");
        store.State.Sheets[1].Slots[0].PhotoId.Should().Be("s0a");
        store.State.Sheets[1].Slots[1].PhotoId.Should().Be("s0b");
        store.State.Sheets[1].Caption.Should().Be("January Trip");

        store.Undo().Should().BeTrue();
        store.State.Sheets[0].Slots[0].PhotoId.Should().Be("s0a");
        store.State.Sheets[0].Slots[1].PhotoId.Should().Be("s0b");
        store.State.Sheets[0].Caption.Should().Be("January Trip");
        store.State.Sheets[1].Slots[0].PhotoId.Should().Be("s1a");
        store.State.Sheets[1].Caption.Should().Be("February Snow");
    }
}
