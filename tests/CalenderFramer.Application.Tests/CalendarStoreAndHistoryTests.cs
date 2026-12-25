using CalenderFramer.Application.State;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Models;
using FluentAssertions;
using Xunit;

namespace CalenderFramer.Application.Tests;

public class CalendarStoreAndHistoryTests
{
    [Fact]
    public void ModeSwitch_FollowsAnchorMonthAndPreservesCoverAndPhotos()
    {
        using var store = new CalendarStore();
        store.SelectSheet(10); // 11月
        store.SetMode(CalendarMode.Mode3M);
        store.State.Sheets.Should().HaveCount(4);
        store.State.SelectedSheetIndex.Should().Be(3);

        store.SetMode(CalendarMode.Mode2M);
        store.State.Sheets.Should().HaveCount(6);
        store.State.SelectedSheetIndex.Should().Be(4);

        store.SetMode(CalendarMode.Mode1M);
        store.State.Sheets.Should().HaveCount(12);

        store.AddPhotoAssets(
        [
            new PhotoAssetMeta("p1", "1.jpg", 2000, 1500),
            new PhotoAssetMeta("p2", "2.jpg", 2000, 1500)
        ], autoAssignEmpty: false);
        store.AssignPhotoToSheet(0, "p1");
        store.AutoAssignAllFromPool().Should().Be(1);
        store.State.Sheets[1].Slots[0].PhotoId.Should().Be("p2");
        store.State.Sheets[2].Slots[0].PhotoId.Should().BeNull();

        store.SetMode(CalendarMode.Mode2M);
        store.State.Sheets[0].Slots[0].PhotoId.Should().Be("p1");
        store.State.Sheets[1].Slots[0].PhotoId.Should().Be("p2");

        // Cover isolation during mode switch
        store.UpdateCover(static c => c.Enabled = true);
        store.AssignPhotoToCover("p1");
        store.SelectCover();
        store.SetMode(CalendarMode.Mode3M);
        store.IsEditingCover.Should().BeTrue();
        store.State.Cover.PhotoId.Should().Be("p1");
    }

    [Fact]
    public void SetCanvasBleedMm_SwitchesPairsAndPreservesTrimOnUnpairedPreset()
    {
        using var store = new CalendarStore();
        store.ApplyCanvasPreset("a4");
        store.SetCanvasBleedMm(3);
        store.State.Canvas.PresetId.Should().Be("print-a4-bleed");
        store.State.Canvas.WidthMm.Should().Be(216);
        store.State.Canvas.HeightMm.Should().Be(303);

        store.SetCanvasBleedMm(0);
        store.State.Canvas.PresetId.Should().Be("a4");
        store.State.Canvas.WidthMm.Should().Be(210);
        store.State.Canvas.HeightMm.Should().Be(297);

        store.ApplyCanvasPreset("b5");
        store.SetCanvasBleedMm(3);
        store.State.Canvas.PresetId.Should().Be("custom");
        store.State.Canvas.WidthMm.Should().Be(188);
        store.State.Canvas.HeightMm.Should().Be(263);
        store.State.Canvas.BleedMm.Should().Be(3);
    }

    [Fact]
    public void SetBackgroundColor_NormalizesAtEntryAndSkipsRedundantUndo()
    {
        using var store = new CalendarStore();
        var pastBefore = store.History.PastCount;

        store.SetBackgroundColor("#fff");
        store.State.Canvas.BackgroundColor.Should().Be("#FFFFFF");
        store.History.PastCount.Should().Be(pastBefore);

        store.SetBackgroundColor("#abc");
        store.State.Canvas.BackgroundColor.Should().Be("#AABBCC");
        store.History.PastCount.Should().Be(pastBefore + 1);
    }

    [Fact]
    public void MultiSlotWorkflow_AtomicDropSwapExifFitAndTemplatePreserveSlots()
    {
        using var store = new CalendarStore();
        store.UpdateLayout(static l => l.CollagePreset = CollagePresetId.Grid2H);

        var pA = new PhotoAssetMeta("a", "a.jpg", 2000, 1500, new ExifDateInfo(2026, 3, 10, "2026.03.10", "2026:03:10 00:00:00"));
        var pB = new PhotoAssetMeta("b", "b.jpg", 2000, 1500, new ExifDateInfo(2026, 3, 11, "2026.03.11", "2026:03:11 00:00:00"));
        var pC = new PhotoAssetMeta("c", "c.jpg", 2000, 1500);

        // BUG-17: addAndAssignPhotoAssets = 1 Undo step
        var h0 = store.History.PastCount;
        store.AddAndAssignPhotoAssets([pA], PhotoDropTarget.ForSheet(0, 1));
        store.History.PastCount.Should().Be(h0 + 1);
        store.GetSheetSlot(store.State.Sheets[0], 1).PhotoId.Should().Be("a");

        // BUG-02A: swap works when only slot 1 is populated
        store.SwapSheetPhotos(0, 0).Should().BeFalse();
        store.SwapSheetPhotos(0, 2).Should().BeTrue();
        store.GetSheetSlot(store.State.Sheets[2], 1).PhotoId.Should().Be("a");
        store.GetSheetSlot(store.State.Sheets[0], 1).PhotoId.Should().BeNull();

        // BUG-02D: EXIF auto-assign skips already-assigned pA
        store.AddPhotoAssets([pB], autoAssignEmpty: false);
        var exifRes = store.AutoAssignByExifMonth();
        exifRes.Assigned.Should().Be(1);
        store.GetSheetSlot(store.State.Sheets[2], 0).PhotoId.Should().Be("b");
        store.GetSheetSlot(store.State.Sheets[2], 1).PhotoId.Should().Be("a");

        // BUG-02B: applyFitModeToAllSheets updates slot 1
        store.ApplyFitModeToAllSheets(PhotoFitMode.Contain);
        store.GetSheetSlot(store.State.Sheets[2], 0).PhotoTransform.FitMode.Should().Be(PhotoFitMode.Contain);
        store.GetSheetSlot(store.State.Sheets[2], 1).PhotoTransform.FitMode.Should().Be(PhotoFitMode.Contain);

        // BUG-02C: addPhotoAssets prioritizes active slot 1
        store.SelectSheet(0);
        store.SelectSlot(1);
        store.AddPhotoAssets([pC], autoAssignEmpty: true);
        store.GetSheetSlot(store.State.Sheets[0], 1).PhotoId.Should().Be("c");
        store.GetSheetSlot(store.State.Sheets[0], 0).PhotoId.Should().BeNull();
        store.AutoAssignAllFromPool().Should().Be(0);

        // BUG-01: template apply switching mode preserves slots[1] and caption in 1 Undo step
        store.UpdateSheetCaption(0, "大切なキャプション", StateChangeScope.All);
        var waTpl = BuiltinTemplates.All.Single(t => t.Id == "builtin-postcard-wa");
        store.ApplyTemplate(waTpl.Data with { Mode = CalendarMode.Mode2M });
        store.State.Mode.Should().Be(CalendarMode.Mode2M);
        store.State.Canvas.WidthMm.Should().Be(100);
        store.GetSheetSlot(store.State.Sheets[0], 1).PhotoId.Should().Be("c");
        store.State.Sheets[0].Caption.Should().Be("大切なキャプション");

        store.Undo().Should().BeTrue();
        store.State.Mode.Should().Be(CalendarMode.Mode1M);
        store.State.Canvas.WidthMm.Should().Be(210);
    }

    [Fact]
    public void RemovePhotoAsset_ArchivesUndoRestoresAndGcsWhenUnreferenced()
    {
        using var store = new CalendarStore();
        var disposed = new List<string>();
        store.OnAssetDisposed = asset => disposed.Add(asset.Id);

        store.AddPhotoAssets([new PhotoAssetMeta("del1", "del.jpg", 2000, 1500)], autoAssignEmpty: true);
        store.RemovePhotoAsset("del1");

        store.State.PhotoAssets.Should().NotContainKey("del1");
        store.ArchivedAssets.Should().ContainKey("del1");
        store.State.Sheets[0].Slots[0].PhotoId.Should().BeNull();
        disposed.Should().BeEmpty();

        store.Undo().Should().BeTrue();
        store.State.PhotoAssets.Should().ContainKey("del1");
        store.ArchivedAssets.Should().NotContainKey("del1");
        store.State.Sheets[0].Slots[0].PhotoId.Should().Be("del1");

        // Remove again, then fill history > 30 so del1 is evicted from history and GC'd
        store.RemovePhotoAsset("del1");
        for (var i = 0; i < AppConstants.MaxHistory + 5; i++)
        {
            store.SetYear(2025 + (i % 10));
        }

        store.ArchivedAssets.Should().NotContainKey("del1");
        disposed.Should().Contain("del1");
    }

    [Fact]
    public void HistoryManager_CapsAt30AndFlushesPendingBeforeInterruptingOperation()
    {
        using var store = new CalendarStore();
        for (var k = 0; k < 40; k++)
        {
            store.SetYear(2025 + (k % 10));
        }

        store.History.PastCount.Should().Be(AppConstants.MaxHistory);

        // BUG-03: pending transaction flushed before rotation preserves strict C -> B -> A Undo order
        store.History.Reset();
        store.BeginTransaction();
        store.UpdateSelectedPhotoTransform(static t => t with { Zoom = 1.8 }, StateChangeScope.PhotoTransformLive, skipHistory: true);
        store.RotateSelectedPhoto(90);

        store.Undo().Should().BeTrue();
        store.GetActivePhotoSlot().PhotoTransform.RotationDeg.Should().Be(0);
        store.GetActivePhotoSlot().PhotoTransform.Zoom.Should().BeApproximately(1.8, 0.001);

        store.Undo().Should().BeTrue();
        store.GetActivePhotoSlot().PhotoTransform.RotationDeg.Should().Be(0);
        store.GetActivePhotoSlot().PhotoTransform.Zoom.Should().BeApproximately(1.0, 0.001);
    }

    [Fact]
    public async Task ScheduleWheelCommit_NotifiesToolbarOnlyWithoutUiCrossReference()
    {
        using var store = new CalendarStore();
        var scopes = new List<StateChangeScope>();
        using var sub = store.Subscribe((_, scope) => scopes.Add(scope));

        store.ScheduleWheelCommit(debounceMs: 40);
        store.UpdateSelectedPhotoTransform(static t => t with { Zoom = 1.5 }, StateChangeScope.PhotoTransformLive, skipHistory: true);

        await Task.Delay(180);

        scopes.Should().Contain(StateChangeScope.PhotoTransformLive);
        scopes.Should().Contain(StateChangeScope.ToolbarOnly);
        store.History.CanUndo.Should().BeTrue();
    }
}
