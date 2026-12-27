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
        Action openExportModalAction)
    {
        _store = store;
        _toast = toast;
        _addPhotosAction = addPhotosAction;
        _openProjectModalAction = openProjectModalAction;
        _openExportModalAction = openExportModalAction;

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
