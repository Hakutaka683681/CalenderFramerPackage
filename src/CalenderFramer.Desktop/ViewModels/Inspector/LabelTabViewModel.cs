using CalenderFramer.Application.State;
using CalenderFramer.Core.Calendar;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Models;
using CalenderFramer.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels.Inspector;

public sealed partial class LabelTabViewModel : ObservableObject, IDisposable
{
    private IDisposable? _subscription;
    private static readonly string[] WeekdayHeaders = ["日", "月", "火", "水", "木", "金", "土"];

    private readonly CalendarStore _store;
    private readonly ToastNotificationService _toast;
    private bool _syncing;
    private bool _suppressLiveEcho;
    private bool _scaleTransactionActive;

    public IReadOnlyList<StringOption> WeekdayFormatOptions { get; } =
    [
        new("ja-short", "日本語短縮 (日 月 火 ...)"),
        new("en-short", "英語略称 (Sun Mon Tue ...)"),
        new("en-upper", "英語大文字 (SUN MON TUE ...)"),
        new("en-initial", "英語頭文字 (S M T ...)"),
        new("ja-full", "日本語フル (日曜日〜土曜日)"),
        new("en-full", "英語フル (Sunday〜Saturday)"),
        new("custom", "カスタム（7曜日を任意入力）")
    ];

    public IReadOnlyList<StringOption> MonthFormatOptions { get; } =
    [
        new("ja-num", "数字＋月 (1月 〜 12月)"),
        new("num", "数字のみ (1 〜 12)"),
        new("num-padded", "ゼロ埋め数字 (01 〜 12)"),
        new("en-short", "英語略称 (Jan 〜 Dec)"),
        new("en-upper", "英語大文字 (JAN 〜 DEC)"),
        new("en-full", "英語フル (January 〜 December)"),
        new("ja-traditional", "和風月名 (睦月 〜 師走)"),
        new("custom", "カスタム（12ヶ月を任意入力）")
    ];

    public IReadOnlyList<FontStylePreset> FontStyles => FontStylePresets.Ordered;
    public IReadOnlyList<CustomTextCellViewModel> CustomWeekdayCells { get; }
    public IReadOnlyList<CustomTextCellViewModel> CustomMonthCells { get; }

    public InlineHexColorEditorViewModel SundayColorEditor { get; }
    public InlineHexColorEditorViewModel SaturdayColorEditor { get; }
    public InlineHexColorEditorViewModel HolidayColorEditor { get; }
    public InlineHexColorEditorViewModel WeekdayColorEditor { get; }

    [ObservableProperty]
    private bool _isSundayStart = true;

    [ObservableProperty]
    private bool _isMondayStart;

    [ObservableProperty]
    private bool _isShowYearInHeader = true;

    [ObservableProperty]
    private string _showYearLabelText = string.Empty;

    [ObservableProperty]
    private bool _isShowHolidays = true;

    [ObservableProperty]
    private bool _isShowHolidayNames = true;

    [ObservableProperty]
    private bool _canToggleHolidayNames = true;

    [ObservableProperty]
    private string _holidayHintText = string.Empty;

    [ObservableProperty]
    private StringOption _selectedWeekdayFormat;

    [ObservableProperty]
    private bool _isCustomWeekday;

    [ObservableProperty]
    private StringOption _selectedMonthFormat;

    [ObservableProperty]
    private bool _isCustomMonth;

    [ObservableProperty]
    private FontStylePreset _selectedFontStyle;

    [ObservableProperty]
    private double _headerFontScaleValue = 1.0;

    [ObservableProperty]
    private string _headerFontScaleText = "100%";

    [ObservableProperty]
    private double _weekdayFontScaleValue = 1.0;

    [ObservableProperty]
    private string _weekdayFontScaleText = "100%";

    [ObservableProperty]
    private double _dayFontScaleValue = 1.0;

    [ObservableProperty]
    private string _dayFontScaleText = "100%";

    [ObservableProperty]
    private bool _isHeaderAlignLeft;

    [ObservableProperty]
    private bool _isHeaderAlignCenter = true;

    [ObservableProperty]
    private bool _isHeaderAlignRight;

    [ObservableProperty]
    private bool _isDayAlignLeft;

    [ObservableProperty]
    private bool _isDayAlignCenter = true;

    [ObservableProperty]
    private bool _isDayAlignRight;

    public LabelTabViewModel(CalendarStore store, ToastNotificationService toast)
    {
        _store = store;
        _toast = toast;

        _selectedWeekdayFormat = WeekdayFormatOptions[0];
        _selectedMonthFormat = MonthFormatOptions[0];
        _selectedFontStyle = FontStylePresets.GetById(store.State.Label.FontStyle);

        CustomWeekdayCells = Enumerable.Range(0, 7)
            .Select(i => new CustomTextCellViewModel(
                i,
                WeekdayHeaders[i],
                AppConstants.MaxCustomWeekdayLength,
                i < store.State.Label.CustomWeekdays.Length ? store.State.Label.CustomWeekdays[i] : string.Empty,
                onBeginEdit: () => _store.BeginTransaction(),
                onLiveChanged: (idx, val) =>
                {
                    _suppressLiveEcho = true;
                    try
                    {
                        _store.UpdateCustomWeekday(idx, val);
                    }
                    finally
                    {
                        _suppressLiveEcho = false;
                    }
                },
                onCommitEdit: () =>
                {
                    _store.CommitTransaction(StateChangeScope.ToolbarOnly);
                    _store.Notify(StateChangeScope.All);
                }))
            .ToArray();

        CustomMonthCells = Enumerable.Range(0, 12)
            .Select(i => new CustomTextCellViewModel(
                i,
                $"{i + 1}月",
                AppConstants.MaxCustomMonthLength,
                i < store.State.Label.CustomMonths.Length ? store.State.Label.CustomMonths[i] : string.Empty,
                onBeginEdit: () => _store.BeginTransaction(),
                onLiveChanged: (idx, val) =>
                {
                    _suppressLiveEcho = true;
                    try
                    {
                        _store.UpdateCustomMonth(idx, val);
                    }
                    finally
                    {
                        _suppressLiveEcho = false;
                    }
                },
                onCommitEdit: () =>
                {
                    _store.CommitTransaction(StateChangeScope.ToolbarOnly);
                    _store.Notify(StateChangeScope.All);
                }))
            .ToArray();

        SundayColorEditor = CreateLabelColorEditor(
            "日曜",
            store.State.Label.SundayColor,
            (l, hex) => l.SundayColor = hex);
        SaturdayColorEditor = CreateLabelColorEditor(
            "土曜",
            store.State.Label.SaturdayColor,
            (l, hex) => l.SaturdayColor = hex);
        HolidayColorEditor = CreateLabelColorEditor(
            "祝日",
            store.State.Label.HolidayColor,
            (l, hex) => l.HolidayColor = hex);
        WeekdayColorEditor = CreateLabelColorEditor(
            "平日・見出",
            store.State.Label.WeekdayColor,
            (l, hex) => l.WeekdayColor = hex);

        RefreshFromState(store.State);
        _subscription = store.Subscribe((state, scope) =>
        {
            if (IsAnyLiveEchoSuppressed() && scope == StateChangeScope.PreviewOnly)
            {
                return;
            }

            if (scope is StateChangeScope.All or StateChangeScope.Inspector or StateChangeScope.PreviewOnly)
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(() => RefreshFromState(state));
            }
        });
    }

    public void Dispose()
    {
        _subscription?.Dispose();
        _subscription = null;
    }

    partial void OnIsShowYearInHeaderChanged(bool value)
    {
        if (_syncing)
        {
            return;
        }

        _store.UpdateLabel(l => l.ShowYearInHeader = value);
    }

    partial void OnIsShowHolidaysChanged(bool value)
    {
        if (_syncing)
        {
            return;
        }

        _store.UpdateLabel(l => l.ShowHolidays = value);
    }

    partial void OnIsShowHolidayNamesChanged(bool value)
    {
        if (_syncing)
        {
            return;
        }

        _store.UpdateLabel(l => l.ShowHolidayNames = value);
    }

    partial void OnSelectedWeekdayFormatChanged(StringOption value)
    {
        if (_syncing || value is null)
        {
            return;
        }

        var parsed = EnumWireExtensions.ParseWeekdayFormat(value.Key);
        if (_store.State.Label.WeekdayFormat == parsed)
        {
            return;
        }

        _store.UpdateLabel(l => l.WeekdayFormat = parsed);
    }

    partial void OnSelectedMonthFormatChanged(StringOption value)
    {
        if (_syncing || value is null)
        {
            return;
        }

        var parsed = EnumWireExtensions.ParseMonthFormat(value.Key);
        if (_store.State.Label.MonthFormat == parsed)
        {
            return;
        }

        _store.UpdateLabel(l => l.MonthFormat = parsed);
    }

    partial void OnSelectedFontStyleChanged(FontStylePreset value)
    {
        if (_syncing || value is null || _store.State.Label.FontStyle == value.Id)
        {
            return;
        }

        _store.UpdateLabel(l => l.FontStyle = value.Id);
    }

    partial void OnHeaderFontScaleValueChanged(double value)
    {
        var clamped = Math.Clamp(Math.Round(value / 0.05) * 0.05, AppConstants.FontScaleMin, AppConstants.FontScaleMax);
        HeaderFontScaleText = $"{Math.Round(clamped * 100)}%";
        ApplyLiveScale(l => l.HeaderFontScale = clamped);
    }

    partial void OnWeekdayFontScaleValueChanged(double value)
    {
        var clamped = Math.Clamp(Math.Round(value / 0.05) * 0.05, AppConstants.FontScaleMin, AppConstants.FontScaleMax);
        WeekdayFontScaleText = $"{Math.Round(clamped * 100)}%";
        ApplyLiveScale(l => l.WeekdayFontScale = clamped);
    }

    partial void OnDayFontScaleValueChanged(double value)
    {
        var clamped = Math.Clamp(Math.Round(value / 0.05) * 0.05, AppConstants.FontScaleMin, AppConstants.FontScaleMax);
        DayFontScaleText = $"{Math.Round(clamped * 100)}%";
        ApplyLiveScale(l => l.DayFontScale = clamped);
    }

    [RelayCommand]
    private void SetWeekStart(string key)
    {
        var next = EnumWireExtensions.ParseWeekStart(key);
        if (_store.State.Label.WeekStart == next)
        {
            return;
        }

        _store.UpdateLabel(l => l.WeekStart = next);
    }

    [RelayCommand]
    private void ResetFontScales()
    {
        _store.ResetFontScales();
        _toast.Show("文字サイズ倍率をすべて100%に戻しました");
    }

    [RelayCommand]
    private void SetHeaderAlign(string key)
    {
        var next = EnumWireExtensions.ParseHorizontalTextAlign(key);
        if (_store.State.Label.HeaderAlign == next)
        {
            return;
        }

        _store.UpdateLabel(l => l.HeaderAlign = next);
    }

    [RelayCommand]
    private void SetDayAlign(string key)
    {
        var next = EnumWireExtensions.ParseHorizontalTextAlign(key);
        if (_store.State.Label.DayAlign == next)
        {
            return;
        }

        _store.UpdateLabel(l => l.DayAlign = next);
    }

    public void BeginLiveScale()
    {
        if (!_scaleTransactionActive)
        {
            _scaleTransactionActive = true;
            _store.BeginTransaction();
        }
    }

    public void CommitLiveScale()
    {
        if (!_scaleTransactionActive)
        {
            return;
        }

        _scaleTransactionActive = false;
        _store.CommitTransaction(StateChangeScope.ToolbarOnly);
        _store.Notify(StateChangeScope.All);
    }

    public void RefreshFromState(CalendarState state)
    {
        _syncing = true;
        try
        {
            var l = state.Label;
            var sm = state.StartMonth;

            IsSundayStart = l.WeekStart == WeekStart.Sunday;
            IsMondayStart = l.WeekStart == WeekStart.Monday;

            IsShowYearInHeader = l.ShowYearInHeader;
            var yearHint = sm > 1 ? $"{state.Year}年 / {state.Year + 1}年" : $"{state.Year}";
            ShowYearLabelText = $"月見出しに対象年（{yearHint}）を併記する";

            IsShowHolidays = l.ShowHolidays;
            IsShowHolidayNames = l.ShowHolidayNames;
            CanToggleHolidayNames = l.ShowHolidays;
            var holidayCount = HolidayEngine.GetHolidaysForYear(state.Year).Count;
            if (sm > 1)
            {
                var nextHolidayCount = HolidayEngine.GetHolidaysForYear(state.Year + 1).Count;
                HolidayHintText = $"{state.Year}年の祝日: {holidayCount}日 / {state.Year + 1}年の祝日: {nextHolidayCount}日（年またぎ自動判定）";
            }
            else
            {
                HolidayHintText = $"{state.Year}年の日本の祝日: {holidayCount}日（セル幅が極端に狭い場合は日付色のみ適用）";
            }

            var wfKey = l.WeekdayFormat.ToWireString();
            var wf = WeekdayFormatOptions.FirstOrDefault(o => string.Equals(o.Key, wfKey, StringComparison.Ordinal)) ?? WeekdayFormatOptions[0];
            if (!ReferenceEquals(SelectedWeekdayFormat, wf))
            {
                SelectedWeekdayFormat = wf;
            }

            IsCustomWeekday = l.WeekdayFormat == WeekdayFormat.Custom;
            for (var i = 0; i < CustomWeekdayCells.Count; i++)
            {
                var val = i < l.CustomWeekdays.Length ? l.CustomWeekdays[i] : string.Empty;
                CustomWeekdayCells[i].SyncText(val);
            }

            var mfKey = l.MonthFormat.ToWireString();
            var mf = MonthFormatOptions.FirstOrDefault(o => string.Equals(o.Key, mfKey, StringComparison.Ordinal)) ?? MonthFormatOptions[0];
            if (!ReferenceEquals(SelectedMonthFormat, mf))
            {
                SelectedMonthFormat = mf;
            }

            IsCustomMonth = l.MonthFormat == MonthFormat.Custom;
            for (var i = 0; i < CustomMonthCells.Count; i++)
            {
                var val = i < l.CustomMonths.Length ? l.CustomMonths[i] : string.Empty;
                CustomMonthCells[i].SyncText(val);
            }

            var fs = FontStylePresets.GetById(l.FontStyle);
            if (!ReferenceEquals(SelectedFontStyle, fs))
            {
                SelectedFontStyle = fs;
            }

            HeaderFontScaleValue = Math.Clamp(l.HeaderFontScale, AppConstants.FontScaleMin, AppConstants.FontScaleMax);
            HeaderFontScaleText = $"{Math.Round(HeaderFontScaleValue * 100)}%";
            WeekdayFontScaleValue = Math.Clamp(l.WeekdayFontScale, AppConstants.FontScaleMin, AppConstants.FontScaleMax);
            WeekdayFontScaleText = $"{Math.Round(WeekdayFontScaleValue * 100)}%";
            DayFontScaleValue = Math.Clamp(l.DayFontScale, AppConstants.FontScaleMin, AppConstants.FontScaleMax);
            DayFontScaleText = $"{Math.Round(DayFontScaleValue * 100)}%";

            IsHeaderAlignLeft = l.HeaderAlign == HorizontalTextAlign.Left;
            IsHeaderAlignCenter = l.HeaderAlign == HorizontalTextAlign.Center;
            IsHeaderAlignRight = l.HeaderAlign == HorizontalTextAlign.Right;

            IsDayAlignLeft = l.DayAlign == HorizontalTextAlign.Left;
            IsDayAlignCenter = l.DayAlign == HorizontalTextAlign.Center;
            IsDayAlignRight = l.DayAlign == HorizontalTextAlign.Right;

            SundayColorEditor.SyncFromState(l.SundayColor);
            SaturdayColorEditor.SyncFromState(l.SaturdayColor);
            HolidayColorEditor.SyncFromState(l.HolidayColor);
            WeekdayColorEditor.SyncFromState(l.WeekdayColor);
        }
        finally
        {
            _syncing = false;
        }
    }

    private void ApplyLiveScale(Action<LabelConfig> mutator)
    {
        if (_syncing)
        {
            return;
        }

        BeginLiveScale();
        _suppressLiveEcho = true;
        try
        {
            _store.UpdateLabel(mutator, StateChangeScope.PreviewOnly, skipHistory: true);
        }
        finally
        {
            _suppressLiveEcho = false;
        }
    }

    private bool IsAnyLiveEchoSuppressed() =>
        _suppressLiveEcho
        || SundayColorEditor.IsSuppressingEcho
        || SaturdayColorEditor.IsSuppressingEcho
        || HolidayColorEditor.IsSuppressingEcho
        || WeekdayColorEditor.IsSuppressingEcho;

    private InlineHexColorEditorViewModel CreateLabelColorEditor(
        string label,
        string initialHex,
        Action<LabelConfig, string> setter)
    {
        return new InlineHexColorEditorViewModel(
            label,
            initialHex,
            _toast,
            onBeginTransaction: () => _store.BeginTransaction(),
            onLiveChanged: hex => _store.UpdateLabel(l => setter(l, hex), StateChangeScope.PreviewOnly, skipHistory: true),
            onCommitDiscrete: hex => _store.UpdateLabel(l => setter(l, hex), StateChangeScope.All),
            onCommitTransaction: () =>
            {
                _store.CommitTransaction(StateChangeScope.ToolbarOnly);
                _store.Notify(StateChangeScope.All);
            });
    }

    [RelayCommand]
    private void ResetLabelSettings()
    {
        _store.ResetLabelSettings();
        _toast.Show("表記設定を初期値へ戻しました（Ctrl+Zで取消可）");
    }
}
