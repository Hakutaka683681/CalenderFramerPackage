using CalenderFramer.Application.Abstractions;
using CalenderFramer.Application.Services;
using CalenderFramer.Application.State;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels;

public sealed partial class ToolbarViewModel : ObservableObject, IDisposable
{
    private readonly CalendarStore _store;
    private IDisposable? _subscription;
    private readonly ToastNotificationService _toast;
    private readonly Func<Task> _addPhotosAction;
    private readonly Action _openProjectModalAction;
    private readonly Action _openExportModalAction;
    private readonly IDialogService? _dialogService;
    private readonly AutoSaveCoordinator? _autoSave;
    private bool _syncing;

    public IReadOnlyList<SelectionOption> YearOptions { get; }
    public IReadOnlyList<SelectionOption> StartMonthOptions { get; }

    public string AppVersionLabel => $"v{AppConstants.AppVersion}";

    [ObservableProperty]
    private SelectionOption _selectedYear;

    [ObservableProperty]
    private SelectionOption _selectedStartMonth;

    [ObservableProperty]
    private bool _isMode1M = true;

    [ObservableProperty]
    private bool _isMode2M;

    [ObservableProperty]
    private bool _isMode3M;

    [ObservableProperty]
    private bool _canUndo;

    [ObservableProperty]
    private bool _canRedo;

    [ObservableProperty]
    private string _undoTooltip = "元に戻す (Ctrl+Z)";

    [ObservableProperty]
    private string _redoTooltip = "やり直す (Ctrl+Y)";

    [ObservableProperty]
    private string _canvasSummaryText = string.Empty;

    [ObservableProperty]
    private string _canvasSummaryTooltip = string.Empty;

    public ToolbarViewModel(
        CalendarStore store,
        ToastNotificationService toast,
        Func<Task> addPhotosAction,
        Action openProjectModalAction,
        Action openExportModalAction,
        IDialogService? dialogService = null,
        AutoSaveCoordinator? autoSave = null)
    {
        _store = store;
        _toast = toast;
        _addPhotosAction = addPhotosAction;
        _openProjectModalAction = openProjectModalAction;
        _openExportModalAction = openExportModalAction;
        _dialogService = dialogService;
        _autoSave = autoSave;

        YearOptions = Enumerable.Range(AppConstants.YearSelectMin, AppConstants.YearSelectMax - AppConstants.YearSelectMin + 1)
            .Select(static y => new SelectionOption(y, $"{y}年"))
            .ToArray();
        StartMonthOptions = Enumerable.Range(1, 12)
            .Select(static m => new SelectionOption(m, $"{m}月〜"))
            .ToArray();

        _selectedYear = YearOptions.FirstOrDefault(o => o.Value == store.State.Year) ?? YearOptions[0];
        _selectedStartMonth = StartMonthOptions.FirstOrDefault(o => o.Value == store.State.StartMonth) ?? StartMonthOptions[0];

        RefreshFromState(store.State);
        _subscription = store.Subscribe((state, scope) =>
        {
            if (scope is StateChangeScope.All or StateChangeScope.ToolbarOnly)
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

    partial void OnSelectedYearChanged(SelectionOption value)
    {
        if (_syncing || value is null)
        {
            return;
        }

        _store.SetYear(value.Value);
    }

    partial void OnSelectedStartMonthChanged(SelectionOption value)
    {
        if (_syncing || value is null)
        {
            return;
        }

        _store.SetStartMonth(value.Value);
        var msg = _store.State.StartMonth == 1
            ? $"{_store.State.Year}年（1月始まり）"
            : $"{_store.State.Year}年{_store.State.StartMonth}月始まり（{_store.State.Year + 1}年まで）";
        _toast.Show($"開始月を変更しました: {msg}");
    }

    [RelayCommand]
    private void Undo()
    {
        if (_store.Undo())
        {
            _toast.Show("操作を元に戻しました");
        }
    }

    [RelayCommand]
    private void Redo()
    {
        if (_store.Redo())
        {
            _toast.Show("操作をやり直しました");
        }
    }

    [RelayCommand]
    private void SetMode(string modeKey)
    {
        _store.SetMode(EnumWireExtensions.ParseCalendarMode(modeKey));
    }

    [RelayCommand]
    private void OpenProjectModal()
    {
        _openProjectModalAction();
    }

    [RelayCommand]
    private async Task AddPhotosAsync()
    {
        await _addPhotosAction();
    }

    [RelayCommand]
    private void OpenExportModal()
    {
        _openExportModalAction();
    }

    // === PKG-02: 3 階層・粒度別リセットコマンド ===
    [RelayCommand]
    private void ResetCanvasSettings()
    {
        _store.ResetCanvasSettings();
        _toast.Show("キャンバス設定を初期値へ戻しました（Ctrl+Zで取消可）");
    }

    [RelayCommand]
    private async Task ResetLabelSettingsAsync()
    {
        if (_dialogService is not null)
        {
            var ok = await _dialogService.ConfirmAsync(
                "表記設定をリセット",
                "週の始まり・祝日・カスタム曜日/月・書体・倍率・色を初期値へ戻します。\n（写真・配置・レイアウトは保持されます。Ctrl+Zで取消可）",
                confirmLabel: "リセット");
            if (!ok)
            {
                return;
            }
        }

        _store.ResetLabelSettings();
        _toast.Show("表記設定を初期値へ戻しました（Ctrl+Zで取消可）");
    }

    [RelayCommand]
    private void ResetFontScales()
    {
        _store.ResetFontScales();
        _toast.Show("文字サイズ倍率を 100% に戻しました（Ctrl+Zで取消可）");
    }

    [RelayCommand]
    private void ResetLayoutSettings()
    {
        _store.ResetLayoutSettings();
        _toast.Show("レイアウト設定を初期値へ戻しました（Ctrl+Zで取消可）");
    }

    [RelayCommand]
    private void ResetCoverSettings()
    {
        _store.ResetCoverSettings(alsoClearCoverPhoto: false);
        _toast.Show("表紙設定を初期値へ戻しました（表紙写真は保持・Ctrl+Zで取消可）");
    }

    [RelayCommand]
    private void ResetCurrentSheetPhotoAdjustments()
    {
        _store.ResetCurrentSheetPhotoAdjustments(includeZoomAndPan: true);
        _toast.Show("選択シートの全枠の写真調整をリセットしました（Ctrl+Zで取消可）");
    }

    [RelayCommand]
    private async Task ResetAllSheetsPhotoAdjustmentsAsync()
    {
        if (_dialogService is not null)
        {
            var ok = await _dialogService.ConfirmAsync(
                "全シートの写真調整をリセット",
                "全シートと表紙のズーム・位置・回転・色調補正を初期値へ戻します。\n（FitMode・写真割当・全設計設定は保持されます。Ctrl+Zで取消可）",
                confirmLabel: "一括リセット");
            if (!ok)
            {
                return;
            }
        }

        _store.ResetAllSheetsPhotoAdjustments(includeZoomAndPan: true);
        _toast.Show("全シートと表紙の写真調整をリセットしました（Ctrl+Zで取消可）");
    }

    [RelayCommand]
    private void ClearCurrentSheetAssignments()
    {
        _store.ClearCurrentSheetAssignments();
        _toast.Show("選択シートの割当とキャプションを解除しました（Ctrl+Zで取消可）");
    }

    [RelayCommand]
    private async Task ClearAllSheetAssignmentsAsync()
    {
        if (_dialogService is not null)
        {
            var ok = await _dialogService.ConfirmAsync(
                "全シートの割当をクリア",
                "全シートと表紙の写真割当・キャプションをクリアします。\n（写真プールと全設計設定は保持されます。Ctrl+Zで取消可）",
                confirmLabel: "クリアする",
                isDanger: true);
            if (!ok)
            {
                return;
            }
        }

        _store.ClearAllSheetAssignments();
        _toast.Show("全シートと表紙の割当をクリアしました（写真プールは保持）", "warn");
    }

    [RelayCommand]
    private async Task ClearPhotoPoolAsync()
    {
        if (_dialogService is not null)
        {
            var ok = await _dialogService.ConfirmAsync(
                "写真プールを空にする",
                "読み込み済みの全写真と全シート/表紙の割当をクリアします。\n（キャンバス・表記・レイアウト等の設計設定は保持されます。Ctrl+Zで取消可）",
                confirmLabel: "すべてクリア",
                isDanger: true);
            if (!ok)
            {
                return;
            }
        }

        _store.ClearPhotoPool();
        _toast.Show("写真プールと割当をクリアしました（設計設定は保持）", "warn");
    }

    [RelayCommand]
    private async Task ResetEntireProjectAsync()
    {
        if (_dialogService is not null)
        {
            var ok = await _dialogService.ConfirmAsync(
                "新規プロジェクト（全初期化）",
                "対象年・開始月・方式・全設定・全割当・写真プールを初期状態へ戻します。\n（マイテンプレートと環境設定は保持されます。Ctrl+Zで取消可）",
                confirmLabel: "全初期化する",
                isDanger: true);
            if (!ok)
            {
                return;
            }
        }

        _store.ResetEntireProject();
        _toast.Show("プロジェクトを初期状態へ戻しました", "warn");
    }

    [RelayCommand]
    private async Task ClearSavedDraftAsync()
    {
        if (_autoSave is null)
        {
            return;
        }

        if (_dialogService is not null)
        {
            var ok = await _dialogService.ConfirmAsync(
                "保存済み復元セッションの削除",
                "保存済みの復元セッション（draft.json / draft.json.bak）を削除します。\n（現在画面上の編集内容とマイテンプレートは保持されます）",
                confirmLabel: "削除する",
                isDanger: true);
            if (!ok)
            {
                return;
            }
        }

        await _autoSave.ClearDraftNowAsync();
        _toast.Show("保存済み復元セッションを削除しました");
    }

    public void RefreshFromState(CalendarState state)
    {
        _syncing = true;
        try
        {
            var yearOpt = YearOptions.FirstOrDefault(o => o.Value == state.Year);
            if (yearOpt is not null && !ReferenceEquals(SelectedYear, yearOpt))
            {
                SelectedYear = yearOpt;
            }

            var monthOpt = StartMonthOptions.FirstOrDefault(o => o.Value == state.StartMonth);
            if (monthOpt is not null && !ReferenceEquals(SelectedStartMonth, monthOpt))
            {
                SelectedStartMonth = monthOpt;
            }

            IsMode1M = state.Mode == CalendarMode.Mode1M;
            IsMode2M = state.Mode == CalendarMode.Mode2M;
            IsMode3M = state.Mode == CalendarMode.Mode3M;

            CanUndo = _store.History.CanUndo;
            CanRedo = _store.History.CanRedo;
            UndoTooltip = $"元に戻す (Ctrl+Z) [履歴: {_store.History.PastCount}/{_store.History.MaxSize}]";
            RedoTooltip = $"やり直す (Ctrl+Y) [やり直し可: {_store.History.FutureCount}]";

            var c = state.Canvas;
            var presetName = CanvasPresets.GetById(c.PresetId).ShortLabel;
            var isSquare = Math.Abs(c.WidthMm - c.HeightMm) < 0.01;
            var orientLabel = isSquare ? "正方形" : (c.Orientation == PaperOrientation.Portrait ? "縦" : "横");
            var pxW = Units.MmToPx(c.WidthMm, c.Dpi);
            var pxH = Units.MmToPx(c.HeightMm, c.Dpi);
            var bleedTag = c.BleedMm > 0 ? $" (+{c.BleedMm}mm)" : string.Empty;
            CanvasSummaryText = $"{presetName} {orientLabel} · {Math.Round(c.WidthMm)}×{Math.Round(c.HeightMm)}mm{bleedTag} · {c.Dpi}dpi";
            CanvasSummaryTooltip = $"{presetName} {orientLabel} · {c.WidthMm:F1}×{c.HeightMm:F1}mm{bleedTag} · {c.Dpi}dpi ({pxW}×{pxH}px)";
        }
        finally
        {
            _syncing = false;
        }
    }
}
