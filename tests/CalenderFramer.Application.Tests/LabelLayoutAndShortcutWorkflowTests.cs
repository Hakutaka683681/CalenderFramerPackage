using CalenderFramer.Application.State;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Models;
using FluentAssertions;
using Xunit;

namespace CalenderFramer.Application.Tests;

public sealed class LabelLayoutAndShortcutWorkflowTests
{
    [Fact]
    public void LabelTab_Formats_CustomLabels_FontScales_Align_AndColors()
    {
        using var store = new CalendarStore();

        store.UpdateLabel(static l => l.WeekStart = WeekStart.Monday);
        store.State.Label.WeekStart.Should().Be(WeekStart.Monday);

        store.UpdateLabel(static l => l.ShowYearInHeader = false);
        store.State.Label.ShowYearInHeader.Should().BeFalse();

        store.UpdateLabel(static l => l.ShowHolidays = false);
        store.UpdateLabel(static l => l.ShowHolidayNames = false);
        store.State.Label.ShowHolidays.Should().BeFalse();
        store.State.Label.ShowHolidayNames.Should().BeFalse();

        foreach (var wf in Enum.GetValues<WeekdayFormat>())
        {
            store.UpdateLabel(l => l.WeekdayFormat = wf);
            store.State.Label.WeekdayFormat.Should().Be(wf);
        }

        // カスタム曜日 (最大10文字・トランザクションで1手Undo)
        var histBeforeCw = store.History.PastCount;
        store.BeginTransaction();
        store.UpdateCustomWeekday(0, "SUN_LONGER_THAN_10");
        store.UpdateCustomWeekday(1, "月曜");
        store.CommitTransaction(StateChangeScope.ToolbarOnly).Should().BeTrue();
        store.History.PastCount.Should().Be(histBeforeCw + 1);
        store.State.Label.CustomWeekdays[0].Should().HaveLength(AppConstants.MaxCustomWeekdayLength);
        store.State.Label.CustomWeekdays[1].Should().Be("月曜");
        store.Undo().Should().BeTrue();
        store.State.Label.CustomWeekdays[0].Should().Be("日");

        foreach (var mf in Enum.GetValues<MonthFormat>())
        {
            store.UpdateLabel(l => l.MonthFormat = mf);
            store.State.Label.MonthFormat.Should().Be(mf);
        }

        // カスタム月名 (最大20文字・トランザクションで1手Undo)
        var histBeforeCm = store.History.PastCount;
        store.BeginTransaction();
        store.UpdateCustomMonth(0, new string('M', 28));
        store.UpdateCustomMonth(11, "しわす");
        store.CommitTransaction(StateChangeScope.ToolbarOnly).Should().BeTrue();
        store.History.PastCount.Should().Be(histBeforeCm + 1);
        store.State.Label.CustomMonths[0].Should().HaveLength(AppConstants.MaxCustomMonthLength);
        store.State.Label.CustomMonths[11].Should().Be("しわす");
        store.Undo().Should().BeTrue();
        store.State.Label.CustomMonths[0].Should().Be("1月");

        // 5 フォント切替
        foreach (var fp in FontStylePresets.Ordered)
        {
            store.UpdateLabel(l => l.FontStyle = fp.Id);
            store.State.Label.FontStyle.Should().Be(fp.Id);
        }

        // 3 独立文字倍率のライブトランザクションと一括 100% リセット
        var histBeforeScale = store.History.PastCount;
        store.BeginTransaction();
        store.UpdateLabel(static l => l.HeaderFontScale = 1.25, StateChangeScope.PreviewOnly, skipHistory: true);
        store.UpdateLabel(static l => l.WeekdayFontScale = 0.85, StateChangeScope.PreviewOnly, skipHistory: true);
        store.UpdateLabel(static l => l.DayFontScale = 1.15, StateChangeScope.PreviewOnly, skipHistory: true);
        store.CommitTransaction(StateChangeScope.ToolbarOnly).Should().BeTrue();
        store.History.PastCount.Should().Be(histBeforeScale + 1);

        store.ResetFontScales();
        store.State.Label.HeaderFontScale.Should().Be(1.0);
        store.State.Label.WeekdayFontScale.Should().Be(1.0);
        store.State.Label.DayFontScale.Should().Be(1.0);

        // 揃え・4色正規化 (#RRGGBB 大文字 7文字)
        store.UpdateLabel(static l =>
        {
            l.HeaderAlign = HorizontalTextAlign.Left;
            l.DayAlign = HorizontalTextAlign.Right;
            l.SundayColor = "#f00";
            l.SaturdayColor = "#00f";
            l.HolidayColor = "#abc123";
            l.WeekdayColor = "invalid";
        });
        store.State.Label.HeaderAlign.Should().Be(HorizontalTextAlign.Left);
        store.State.Label.DayAlign.Should().Be(HorizontalTextAlign.Right);
        store.State.Label.SundayColor.Should().Be("#FF0000");
        store.State.Label.SaturdayColor.Should().Be("#0000FF");
        store.State.Label.HolidayColor.Should().Be("#ABC123");
        store.State.Label.WeekdayColor.Should().Be("#1E293B");
    }

    [Fact]
    public void LayoutTab_Templates_CollageClamp_Caption_Cover_AndPrintGuides()
    {
        using var store = new CalendarStore();

        foreach (var tpl in Enum.GetValues<LayoutTemplateId>())
        {
            store.UpdateLayout(l => l.TemplateId = tpl);
            store.State.Layout.TemplateId.Should().Be(tpl);
        }

        store.UpdateLayout(static l =>
        {
            l.PhotoBorderless = true;
            l.PhotoRatio = 0.65;
            l.MarginMm = 14;
            l.PhotoRadiusMm = 6;
            l.PhotoBorderWidthMm = 1.5;
            l.PhotoBorderColor = "#123";
            l.ShowPhotoCaption = true;
            l.AutoCaptionFromExif = false;
            l.CaptionAlign = HorizontalTextAlign.Right;
            l.ShowSeparators = false;
        });

        store.State.Layout.PhotoBorderless.Should().BeTrue();
        store.State.Layout.PhotoBorderColor.Should().Be("#112233");
        store.State.Layout.ShowPhotoCaption.Should().BeTrue();
        store.State.Layout.ShowSeparators.Should().BeFalse();

        // コラージュ切替と枠数縮小時の SelectedSlotIndex クランプ
        store.UpdateLayout(static l => l.CollagePreset = CollagePresetId.Grid4);
        store.SelectSlot(3);
        store.State.SelectedSlotIndex.Should().Be(3);

        store.UpdateLayout(static l => l.CollagePreset = CollagePresetId.Grid2H);
        store.State.SelectedSlotIndex.Should().Be(0);

        // キャプション入力 (最大 80 文字・1 手 Undo)
        var histBeforeCap = store.History.PastCount;
        store.BeginTransaction();
        store.UpdateSheetCaption(0, new string('C', 95), StateChangeScope.PreviewOnly, skipHistory: true);
        store.CommitTransaction(StateChangeScope.ToolbarOnly).Should().BeTrue();
        store.History.PastCount.Should().Be(histBeforeCap + 1);
        store.State.Sheets[0].Caption.Should().HaveLength(AppConstants.MaxCaptionLength);
        store.Undo().Should().BeTrue();
        store.State.Sheets[0].Caption.Should().BeEmpty();

        // 表紙設定: 有効化 -> Cover 選択 -> 3 スタイル / テキスト / 色 -> 無効化で Sheet へ安全復帰
        store.UpdateCover(static c => c.Enabled = true);
        store.SelectCover();
        store.IsEditingCover.Should().BeTrue();

        foreach (var style in Enum.GetValues<CoverLayoutStyle>())
        {
            store.UpdateCover(c => c.LayoutStyle = style);
            store.State.Cover.LayoutStyle.Should().Be(style);
        }

        store.UpdateCover(static c =>
        {
            c.ShowYear = false;
            c.YearText = "2027-2028";
            c.Title = "TRAVEL JOURNAL";
            c.Subtitle = "四季の記録";
            c.TextColor = "#0f172a";
            c.AccentColor = "#38b";
        });
        store.State.Cover.TextColor.Should().Be("#0F172A");
        store.State.Cover.AccentColor.Should().Be("#3388BB");

        store.UpdateCover(static c => c.Enabled = false);
        store.IsEditingCover.Should().BeFalse();
        store.State.EditingTarget.Should().Be(EditingTarget.Sheet);

        // 印刷・断裁ガイドは Undo 履歴を汚染しない
        var histBeforeGuide = store.History.PastCount;
        store.SetShowPrintGuides(true);
        store.SetSafeMarginMm(5);
        store.State.View.ShowPrintGuides.Should().BeTrue();
        store.State.View.SafeMarginMm.Should().Be(5);
        store.History.PastCount.Should().Be(histBeforeGuide);
    }

    [Fact]
    public void PageNavigation_WithCoverAndPendingTransaction_FlushesAndMovesCleanly()
    {
        using var store = new CalendarStore();

        static void GoPrev(CalendarStore s)
        {
            if (s.IsEditingCover)
            {
                return;
            }

            if (s.State.SelectedSheetIndex == 0 && s.State.Cover.Enabled)
            {
                s.SelectCover();
            }
            else
            {
                s.SelectSheet(s.State.SelectedSheetIndex - 1);
            }
        }

        static void GoNext(CalendarStore s)
        {
            if (s.IsEditingCover)
            {
                s.SelectSheet(0);
            }
            else
            {
                s.SelectSheet(s.State.SelectedSheetIndex + 1);
            }
        }

        // 表紙 OFF 時: 先頭で左移動しても維持、右移動で #2 へ
        GoPrev(store);
        store.State.SelectedSheetIndex.Should().Be(0);
        GoNext(store);
        store.State.SelectedSheetIndex.Should().Be(1);

        // 表紙 ON 時: #2 -> #1 -> Cover -> #1
        store.UpdateCover(static c => c.Enabled = true);
        GoPrev(store);
        store.State.SelectedSheetIndex.Should().Be(0);
        store.IsEditingCover.Should().BeFalse();

        // 保留トランザクションがある状態でページ移動すると FlushPending が走る
        var histBefore = store.History.PastCount;
        store.BeginTransaction();
        store.UpdateLabel(static l => l.HeaderFontScale = 1.2, StateChangeScope.PreviewOnly, skipHistory: true);
        GoPrev(store);
        store.IsEditingCover.Should().BeTrue();
        store.History.HasPendingTransaction.Should().BeFalse();
        store.History.PastCount.Should().Be(histBefore + 1);

        GoNext(store);
        store.IsEditingCover.Should().BeFalse();
        store.State.SelectedSheetIndex.Should().Be(0);
    }
}
