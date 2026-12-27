using CalenderFramer.Application.State;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Core.Quality;
using FluentAssertions;
using Xunit;

namespace CalenderFramer.Application.Tests;

/// <summary>
/// HTML v2.0 内蔵セルフテスト（Section 6, 10, 11, 12, 13, 14 の状態管理・履歴・自動割当・テンプレート・BUG-01〜17）の完全パリティ検証。
/// </summary>
public sealed class HtmlV20ParityApplicationTests
{
    private static PhotoAssetMeta Asset(string id, int w = 1600, int h = 1200, int? exifMonth = null)
    {
        var exif = exifMonth.HasValue
            ? new ExifDateInfo(2027, exifMonth.Value, 15, $"2027.{exifMonth.Value:D2}.15", $"2027:{exifMonth.Value:D2}:15 10:00:00")
            : null;
        return new PhotoAssetMeta(id, $"{id}.jpg", w, h, exif);
    }

    // =====================================================================
    // Section 6: 方式切替 1m->3m->2m->1m、既使用除外自動割当、全シート FitMode
    // =====================================================================
    [Fact]
    public void Section06_ModeSwitchesCarryoverAutoAssignAndFitModeAll()
    {
        var store = new CalendarStore();
        var a1 = Asset("p1");
        var a2 = Asset("p2");
        store.AddPhotoAssets([a1, a2], autoAssignEmpty: false);
        store.AssignPhotoToSheet(0, a1.Id, 0);
        store.AssignPhotoToSheet(1, a2.Id, 0);

        store.SetMode(CalendarMode.Mode3M);
        store.State.Sheets.Should().HaveCount(4);
        store.State.Sheets[0].Slots[0].PhotoId.Should().Be(a1.Id);

        store.SetMode(CalendarMode.Mode2M);
        store.State.Sheets.Should().HaveCount(6);
        store.State.Sheets[0].Slots[0].PhotoId.Should().Be(a1.Id);

        store.SetMode(CalendarMode.Mode1M);
        store.State.Sheets.Should().HaveCount(12);
        store.State.Sheets[0].Slots[0].PhotoId.Should().Be(a1.Id);

        // 既使用 ID (p1, p2) をスキップし未配置の p3 のみ割当
        var a3 = Asset("p3");
        store.AddPhotoAssets([a3], autoAssignEmpty: false);
        var assigned = store.AutoAssignAllFromPool();
        assigned.Should().Be(1);
        store.State.Sheets[2].Slots[0].PhotoId.Should().Be(a3.Id);

        // ApplyFitModeToAllSheets
        store.ApplyFitModeToAllSheets(PhotoFitMode.Contain);
        store.State.Sheets[0].Slots[0].PhotoTransform.FitMode.Should().Be(PhotoFitMode.Contain);
        store.State.Sheets[2].Slots[0].PhotoTransform.FitMode.Should().Be(PhotoFitMode.Contain);
    }

    // =====================================================================
    // Section 10: 自己スワップ無操作・スワップ Undo/Redo・アーカイブ復元・30手上限・ResetFontScales
    // =====================================================================
    [Fact]
    public void Section10_SwapArchiveHistoryCapAndResetFontScales()
    {
        var store = new CalendarStore();
        var a1 = Asset("p1");
        var a2 = Asset("p2");
        store.AddPhotoAssets([a1, a2], autoAssignEmpty: false);
        store.AssignPhotoToSheet(0, a1.Id, 0);
        store.AssignPhotoToSheet(1, a2.Id, 0);
        store.UpdateSheetCaption(0, "cap0", StateChangeScope.All);
        store.UpdateSheetCaption(1, "cap1", StateChangeScope.All);

        // 自己スワップは無操作
        var beforeUndo = store.History.PastCount;
        store.SwapSheetPhotos(0, 0).Should().BeFalse();
        store.History.PastCount.Should().Be(beforeUndo);

        // シート間スワップ（写真 + Transform + キャプション）& Undo/Redo
        store.SelectSheet(0);
        store.UpdateSelectedPhotoTransform(t => t with { Zoom = 1.5 });
        store.SwapSheetPhotos(0, 1).Should().BeTrue();
        store.State.Sheets[0].Slots[0].PhotoId.Should().Be(a2.Id);
        store.State.Sheets[1].Slots[0].PhotoId.Should().Be(a1.Id);
        store.State.Sheets[1].Slots[0].PhotoTransform.Zoom.Should().BeApproximately(1.5, 1e-6);
        store.State.Sheets[0].Caption.Should().Be("cap1");
        store.State.Sheets[1].Caption.Should().Be("cap0");

        store.Undo().Should().BeTrue();
        store.State.Sheets[0].Slots[0].PhotoId.Should().Be(a1.Id);
        store.State.Sheets[0].Caption.Should().Be("cap0");
        store.Redo().Should().BeTrue();
        store.State.Sheets[0].Slots[0].PhotoId.Should().Be(a2.Id);

        // RemovePhotoAsset -> アーカイブ -> Undo 復元
        store.RemovePhotoAsset(a1.Id);
        store.State.PhotoAssets.Should().NotContainKey(a1.Id);
        store.ArchivedAssets.Should().ContainKey(a1.Id);
        store.Undo().Should().BeTrue();
        store.State.PhotoAssets.Should().ContainKey(a1.Id);
        store.State.Sheets[1].Slots[0].PhotoId.Should().Be(a1.Id);

        // トランザクション結合
        var undoBeforeTx = store.History.PastCount;
        store.BeginTransaction();
        store.UpdateLabel(l => l.HeaderFontScale = 1.1, StateChangeScope.PreviewOnly, skipHistory: true);
        store.UpdateLabel(l => l.HeaderFontScale = 1.2, StateChangeScope.PreviewOnly, skipHistory: true);
        store.CommitTransaction().Should().BeTrue();
        store.History.PastCount.Should().Be(undoBeforeTx + 1);

        // ResetFontScales & Undo/Redo
        store.ResetFontScales();
        store.State.Label.HeaderFontScale.Should().Be(1.0);
        store.Undo().Should().BeTrue();
        store.State.Label.HeaderFontScale.Should().BeApproximately(1.2, 1e-6);
        store.Redo().Should().BeTrue();
        store.State.Label.HeaderFontScale.Should().Be(1.0);

        // 最大 30 手上限
        for (var i = 0; i < 40; i++)
        {
            store.SetYear(2025 + (i % 10));
        }

        store.History.PastCount.Should().BeLessOrEqualTo(AppConstants.MaxHistory);
    }

    // =====================================================================
    // Section 11: 表紙隔離・表紙先頭 13 件品質検査・表紙写真削除 Undo 復元
    // =====================================================================
    [Fact]
    public void Section11_CoverIsolationQualityReportAndPhotoDeleteUndo()
    {
        var store = new CalendarStore();
        var coverPhoto = Asset("cover", 3000, 2000);
        store.AddPhotoAssets([coverPhoto], autoAssignEmpty: false);
        store.UpdateCover(c =>
        {
            c.Enabled = true;
            c.Title = "表紙タイトル";
        });
        store.AssignPhotoToCover(coverPhoto.Id);

        store.SetMode(CalendarMode.Mode3M);
        store.State.Cover.PhotoId.Should().Be(coverPhoto.Id);
        store.State.Cover.Title.Should().Be("表紙タイトル");
        store.SetMode(CalendarMode.Mode1M);
        store.State.Cover.PhotoId.Should().Be(coverPhoto.Id);

        var report = QualityChecker.AnalyzeSheets(store.State, ExportScope.All);
        report.TotalSheets.Should().Be(13);
        report.Items[0].IsCover.Should().BeTrue();
        report.Items[0].Code.Should().Be(QualityIssueCode.Ok);

        store.RemovePhotoAsset(coverPhoto.Id);
        store.State.Cover.PhotoId.Should().BeNull();
        store.Undo().Should().BeTrue();
        store.State.Cover.PhotoId.Should().Be(coverPhoto.Id);
    }

    // =====================================================================
    // Section 12: 標準 4 テンプレート適用時の既存写真保全と 1 手 Undo
    // =====================================================================
    [Fact]
    public void Section12_All4BuiltinTemplates_PreservePhotosWithSingleUndo()
    {
        var store = new CalendarStore();
        var p1 = Asset("p1");
        var pCover = Asset("pc");
        store.AddPhotoAssets([p1, pCover], autoAssignEmpty: false);
        store.UpdateCover(c => c.Enabled = true);
        store.AssignPhotoToCover(pCover.Id);
        store.AssignPhotoToSheet(0, p1.Id, 0);

        BuiltinTemplates.All.Should().HaveCount(4);
        foreach (var tpl in BuiltinTemplates.All)
        {
            var undoBefore = store.History.PastCount;
            store.ApplyTemplate(tpl.Data);
            store.History.PastCount.Should().Be(undoBefore + 1);
            store.State.Cover.PhotoId.Should().Be(pCover.Id, tpl.Id);
            store.State.Sheets[0].Slots[0].PhotoId.Should().Be(p1.Id, tpl.Id);
            store.Undo().Should().BeTrue(tpl.Id);
        }
    }

    // =====================================================================
    // Section 13: EXIF 月割当 + 1 手 Undo、RemovePhotoAsset 追加枠消去 & Undo 復元
    // =====================================================================
    [Fact]
    public void Section13_ExifAutoAssignAndExtraSlotRemovalUndo()
    {
        var store = new CalendarStore();
        var mar = Asset("mar", exifMonth: 3);
        var nov = Asset("nov", exifMonth: 11);
        store.AddPhotoAssets([mar, nov], autoAssignEmpty: false);

        var undoBefore = store.History.PastCount;
        var res = store.AutoAssignByExifMonth();
        res.Assigned.Should().Be(2);
        store.State.Sheets[2].Slots[0].PhotoId.Should().Be(mar.Id);
        store.State.Sheets[10].Slots[0].PhotoId.Should().Be(nov.Id);
        store.History.PastCount.Should().Be(undoBefore + 1);

        store.Undo().Should().BeTrue();
        store.State.Sheets[2].Slots[0].PhotoId.Should().BeNull();
        store.State.Sheets[10].Slots[0].PhotoId.Should().BeNull();

        store.UpdateLayout(l => l.CollagePreset = CollagePresetId.Grid4);
        store.AssignPhotoToSheet(0, mar.Id, slotIndex: 2);
        store.State.Sheets[0].Slots[2].PhotoId.Should().Be(mar.Id);
        store.RemovePhotoAsset(mar.Id);
        store.State.Sheets[0].Slots[2].PhotoId.Should().BeNull();
        store.Undo().Should().BeTrue();
        store.State.Sheets[0].Slots[2].PhotoId.Should().Be(mar.Id);
    }

    // =====================================================================
    // Section 14: v2.0 回帰 BUG-01, BUG-02A〜F, BUG-03, BUG-05, BUG-17
    // =====================================================================
    [Fact]
    public void Section14_Regressions_Bug01_Bug02_Bug03_Bug05_Bug17()
    {
        // BUG-05: SetCanvasBleedMm ペア遷移＆カスタム用紙拡張 (b5 -> 188x263)
        var store = new CalendarStore();
        store.ApplyCanvasPreset("b5");
        store.State.Canvas.WidthMm.Should().Be(182);
        store.State.Canvas.HeightMm.Should().Be(257);
        store.SetCanvasBleedMm(3);
        store.State.Canvas.WidthMm.Should().Be(188);
        store.State.Canvas.HeightMm.Should().Be(263);

        // BUG-17: AddAndAssignPhotoAssets 1 手 Undo
        var undoBeforeAdd = store.History.PastCount;
        var a1 = Asset("b1", exifMonth: 1);
        store.AddAndAssignPhotoAssets([a1], PhotoDropTarget.ForSheet(0, 1));
        store.History.PastCount.Should().Be(undoBeforeAdd + 1);
        store.State.Sheets[0].Slots[1].PhotoId.Should().Be(a1.Id);
        store.Undo().Should().BeTrue();
        store.State.Sheets[0].Slots[1].PhotoId.Should().BeNull();

        // BUG-02E: slot 1 のみの EXIF キャプション解決
        store.UpdateLayout(l =>
        {
            l.CollagePreset = CollagePresetId.Grid4;
            l.ShowPhotoCaption = true;
            l.AutoCaptionFromExif = true;
        });
        store.AddPhotoAssets([a1], autoAssignEmpty: false);
        store.AssignPhotoToSheet(0, a1.Id, slotIndex: 1);
        LayoutEngine.ResolveSheetCaption(store.State.Sheets[0], store.State).Should().Be("2027.01.15");

        // BUG-02A: slot 1 のみ入っているシート同士のスワップ
        var a2 = Asset("b2", exifMonth: 2);
        store.AddPhotoAssets([a2], autoAssignEmpty: false);
        store.AssignPhotoToSheet(1, a2.Id, slotIndex: 1);
        store.SwapSheetPhotos(0, 1).Should().BeTrue();
        store.State.Sheets[0].Slots[1].PhotoId.Should().Be(a2.Id);
        store.State.Sheets[1].Slots[1].PhotoId.Should().Be(a1.Id);

        // BUG-02D: EXIF 自動割当は slot 1 に配置済みの写真をスキップ
        var exifSkip = store.AutoAssignByExifMonth();
        exifSkip.Assigned.Should().Be(0);

        // BUG-02B: ApplyFitModeToAllSheets が slot 1 にも適用される
        store.ApplyFitModeToAllSheets(PhotoFitMode.Contain);
        store.State.Sheets[0].Slots[1].PhotoTransform.FitMode.Should().Be(PhotoFitMode.Contain);
        store.State.Sheets[1].Slots[1].PhotoTransform.FitMode.Should().Be(PhotoFitMode.Contain);

        // BUG-02C: アクティブ枠優先配置＆重複割当防止
        var a3 = Asset("b3");
        store.SelectSheet(2);
        store.SelectSlot(2);
        store.AddPhotoAssets([a3], autoAssignEmpty: true);
        store.State.Sheets[2].Slots[2].PhotoId.Should().Be(a3.Id);
        store.CollectAssignedPhotoIds().Should().Contain(a3.Id);

        // BUG-02F: QualityChecker が SlotIndex を報告
        var qReport = QualityChecker.AnalyzeSheets(store.State, ExportScope.Single);
        qReport.Items.Should().HaveCount(4);
        qReport.Items.Select(x => x.SlotIndex).Should().Equal(0, 1, 2, 3);

        // BUG-01: ApplyTemplate で方式変更しても Slots[1] と Caption が保全される
        store.UpdateSheetCaption(0, "keep-me", StateChangeScope.All);
        var mode3TplData = new CalendarTemplateData(
            Mode: CalendarMode.Mode3M,
            Canvas: store.State.Canvas.Clone(),
            Label: store.State.Label.Clone(),
            Layout: store.State.Layout.Clone(),
            Cover: store.State.Cover.Clone());
        store.ApplyTemplate(mode3TplData);
        store.State.Mode.Should().Be(CalendarMode.Mode3M);
        store.State.Sheets[0].Slots[1].PhotoId.Should().Be(a2.Id);
        store.State.Sheets[0].Caption.Should().Be("keep-me");

        // BUG-03: FlushPending() 後の厳密な Undo 順序 C -> B -> A
        var seq = new CalendarStore();
        seq.SetYear(2025); // A
        seq.SetYear(2026); // B
        seq.SetYear(2027); // C
        seq.History.FlushPending(seq.State);
        seq.State.Year.Should().Be(2027);
        seq.Undo().Should().BeTrue();
        seq.State.Year.Should().Be(2026);
        seq.Undo().Should().BeTrue();
        seq.State.Year.Should().Be(2025);
    }
}
