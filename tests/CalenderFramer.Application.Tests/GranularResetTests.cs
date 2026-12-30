using CalenderFramer.Application.State;
using CalenderFramer.Core.Models;
using FluentAssertions;
using Xunit;

namespace CalenderFramer.Application.Tests;

/// <summary>
/// パッケージ版独自機能 PKG-02: 3 階層・粒度別リセットの全項目および 1 手 Undo / Redo 検証。
/// </summary>
public sealed class GranularResetTests
{
    private static CalendarStore CreatePopulatedStore()
    {
        var store = new CalendarStore();
        var p1 = new PhotoAssetMeta("p1", "p1.jpg", 2000, 1500, null);
        var p2 = new PhotoAssetMeta("p2", "p2.jpg", 2000, 1500, null);
        var pc = new PhotoAssetMeta("pc", "cover.jpg", 2000, 1500, null);
        store.AddPhotoAssets([p1, p2, pc], autoAssignEmpty: false);

        store.SetYear(2029);
        store.SetStartMonth(4);
        store.ApplyCanvasPreset("print-a3-bleed");
        store.UpdateLabel(l =>
        {
            l.FontStyle = FontStyleId.Mincho;
            l.WeekdayFormat = WeekdayFormat.Custom;
            l.CustomWeekdays[0] = "SUN*";
            l.HeaderFontScale = 1.25;
        });
        store.UpdateLayout(l =>
        {
            l.TemplateId = LayoutTemplateId.PhotoLeft;
            l.CollagePreset = CollagePresetId.Grid4;
            l.PhotoBorderless = true;
            l.PhotoRadiusMm = 5;
            l.ShowPhotoCaption = true;
        });
        store.UpdateCover(c =>
        {
            c.Enabled = true;
            c.Title = "CUSTOM COVER";
            c.LayoutStyle = CoverLayoutStyle.FullBleedOverlay;
        });

        store.AssignPhotoToCover("pc");
        store.AssignPhotoToSheet(0, "p1", slotIndex: 0);
        store.AssignPhotoToSheet(0, "p2", slotIndex: 1);
        store.AssignPhotoToSheet(1, "p2", slotIndex: 0);
        store.UpdateSheetCaption(0, "思い出の1枚", StateChangeScope.All);

        store.SelectSheet(0);
        store.SelectSlot(0);
        store.UpdateSelectedPhotoTransform(t => t with
        {
            FitMode = PhotoFitMode.Contain,
            Zoom = 1.8,
            OffsetX = 0.4,
            Brightness = 1.25,
            Contrast = 1.15,
            Saturation = 0.7,
            RotationDeg = 90
        });
        store.SelectSlot(1);
        store.UpdateSelectedPhotoTransform(t => t with { Brightness = 1.2, RotationDeg = 180 });
        store.SelectSlot(0);
        return store;
    }

    [Fact]
    public void SectionResets_CanvasLabelLayoutCover_SupportSingleUndo()
    {
        using var store = CreatePopulatedStore();

        // Canvas
        store.ResetCanvasSettings();
        store.State.Canvas.PresetId.Should().Be("a4");
        store.State.Canvas.BleedMm.Should().Be(0);
        store.State.Label.FontStyle.Should().Be(FontStyleId.Mincho); // 他領域保持
        store.Undo().Should().BeTrue();
        store.State.Canvas.PresetId.Should().Be("print-a3-bleed");

        // Label
        store.ResetLabelSettings();
        store.State.Label.FontStyle.Should().Be(FontStyleId.Gothic);
        store.State.Label.WeekdayFormat.Should().Be(WeekdayFormat.JaShort);
        store.State.Label.HeaderFontScale.Should().Be(1.0);
        store.Undo().Should().BeTrue();
        store.State.Label.CustomWeekdays[0].Should().Be("SUN*");

        // Layout
        store.ResetLayoutSettings();
        store.State.Layout.TemplateId.Should().Be(LayoutTemplateId.PhotoTop);
        store.State.Layout.CollagePreset.Should().Be(CollagePresetId.Single);
        store.State.SelectedSlotIndex.Should().Be(0);
        store.Undo().Should().BeTrue();
        store.State.Layout.CollagePreset.Should().Be(CollagePresetId.Grid4);

        // Cover (写真保持)
        store.ResetCoverSettings(alsoClearCoverPhoto: false);
        store.State.Cover.Enabled.Should().BeFalse();
        store.State.Cover.Title.Should().Be("MY PHOTO CALENDAR");
        store.State.Cover.PhotoId.Should().Be("pc");
        store.Undo().Should().BeTrue();
        store.State.Cover.Enabled.Should().BeTrue();
        store.State.Cover.Title.Should().Be("CUSTOM COVER");

        // Cover (写真解除)
        store.ResetCoverSettings(alsoClearCoverPhoto: true);
        store.State.Cover.PhotoId.Should().BeNull();
        store.Undo().Should().BeTrue();
        store.State.Cover.PhotoId.Should().Be("pc");
    }

    [Fact]
    public void PhotoAdjustmentResets_PreserveFitMode_AndSupportColorOnlyOrAll()
    {
        using var store = CreatePopulatedStore();

        // 色調・回転のみリセット
        store.ResetCurrentSheetPhotoAdjustments(includeZoomAndPan: false);
        var s0 = store.State.Sheets[0].Slots[0].PhotoTransform;
        s0.Brightness.Should().Be(1.0);
        s0.RotationDeg.Should().Be(0);
        s0.Zoom.Should().BeApproximately(1.8, 1e-6);
        s0.FitMode.Should().Be(PhotoFitMode.Contain);
        store.State.Sheets[0].Slots[1].PhotoTransform.RotationDeg.Should().Be(0);
        store.Undo().Should().BeTrue();
        store.State.Sheets[0].Slots[0].PhotoTransform.RotationDeg.Should().Be(90);

        // 全シート一括リセット（ズーム/パン含む・FitMode維持）
        store.ResetAllSheetsPhotoAdjustments(includeZoomAndPan: true);
        store.State.Sheets[0].Slots[0].PhotoTransform.Zoom.Should().Be(1.0);
        store.State.Sheets[0].Slots[0].PhotoTransform.OffsetX.Should().Be(0.0);
        store.State.Sheets[0].Slots[0].PhotoTransform.FitMode.Should().Be(PhotoFitMode.Contain);
        store.State.Sheets[0].Slots[1].PhotoTransform.Brightness.Should().Be(1.0);
        store.Undo().Should().BeTrue();
        store.State.Sheets[0].Slots[0].PhotoTransform.Zoom.Should().BeApproximately(1.8, 1e-6);
    }

    [Fact]
    public void AssignmentPoolAndProjectResets_RespectScopeBoundaries_AndUndo()
    {
        using var store = CreatePopulatedStore();

        // 1. 選択シート割当解除（他シート・プール保持）
        store.ClearCurrentSheetAssignments();
        store.State.Sheets[0].Slots[0].PhotoId.Should().BeNull();
        store.State.Sheets[0].Caption.Should().BeEmpty();
        store.State.Sheets[1].Slots[0].PhotoId.Should().Be("p2");
        store.State.PhotoAssets.Should().ContainKey("p1");
        store.Undo().Should().BeTrue();
        store.State.Sheets[0].Slots[0].PhotoId.Should().Be("p1");

        // 2. 全シート割当クリア（写真プール・設計設定保持）
        store.ClearAllSheetAssignments();
        store.State.Sheets[0].Slots[0].PhotoId.Should().BeNull();
        store.State.Sheets[1].Slots[0].PhotoId.Should().BeNull();
        store.State.Cover.PhotoId.Should().BeNull();
        store.State.PhotoAssets.Should().HaveCount(3);
        store.State.Canvas.PresetId.Should().Be("print-a3-bleed");
        store.Undo().Should().BeTrue();
        store.State.Sheets[1].Slots[0].PhotoId.Should().Be("p2");
        store.State.Cover.PhotoId.Should().Be("pc");

        // 3. 写真プール空化（設計設定保持）
        store.ClearPhotoPool();
        store.State.PhotoAssets.Should().BeEmpty();
        store.State.PhotoOrder.Should().BeEmpty();
        store.State.Canvas.PresetId.Should().Be("print-a3-bleed");
        store.Undo().Should().BeTrue();
        store.State.PhotoAssets.Should().HaveCount(3);
        store.State.Sheets[0].Slots[0].PhotoId.Should().Be("p1");

        // 4. 新規プロジェクト全初期化
        store.ResetEntireProject();
        store.State.Year.Should().Be(CalendarState.CreateInitial().Year);
        store.State.StartMonth.Should().Be(1);
        store.State.Canvas.PresetId.Should().Be("a4");
        store.State.PhotoAssets.Should().BeEmpty();
        store.Undo().Should().BeTrue();
        store.State.Year.Should().Be(2029);
        store.State.StartMonth.Should().Be(4);
        store.State.PhotoAssets.Should().HaveCount(3);
    }
}
