using System.Collections.ObjectModel;
using CalenderFramer.Application.Abstractions;
using CalenderFramer.Application.Services;
using CalenderFramer.Application.State;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Models;
using CalenderFramer.Desktop.Services;
using CalenderFramer.Desktop.ViewModels.Inspector;
using CalenderFramer.Desktop.ViewModels.Modals;
using CalenderFramer.Infrastructure.Rendering;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly CalendarStore _store;
    private readonly AutoSaveCoordinator _autoSave;
    private readonly IImageLoader _imageLoader;
    private readonly IDialogService _dialogService;
    private readonly IDisposable _subscription;
    private bool _disposed;

    public CalendarStore Store => _store;
    public SkiaSheetRenderer Renderer { get; }
    public ToolbarViewModel Toolbar { get; }
    public SheetListViewModel SheetList { get; }
    public PhotoPoolViewModel PhotoPool { get; }
    public StageViewModel Stage { get; }
    public CanvasTabViewModel CanvasTab { get; }
    public PhotoTabViewModel PhotoTab { get; }
    public LabelTabViewModel LabelTab { get; }
    public LayoutTabViewModel LayoutTab { get; }
    public ExportModalViewModel ExportModal { get; }
    public ProjectModalViewModel ProjectModal { get; }
    public ConfirmDialogViewModel ConfirmDialog { get; }
    public ObservableCollection<ToastItem> Toasts { get; }
    public ToastNotificationService Toast { get; }

    public bool IsAnyModalOpen => ConfirmDialog.IsOpen || ExportModal.IsOpen || ProjectModal.IsOpen;

    [ObservableProperty]
    private string _windowTitle = $"CalenderFramer Desktop v{AppConstants.AppVersion}";

    [ObservableProperty]
    private bool _isCanvasTab = true;

    [ObservableProperty]
    private bool _isPhotoTab;

    [ObservableProperty]
    private bool _isLabelTab;

    [ObservableProperty]
    private bool _isLayoutTab;

    public MainWindowViewModel(
        CalendarStore store,
        IImageLoader imageLoader,
        ThumbnailCacheService thumbnailCache,
        SkiaSheetRenderer renderer,
        IExportService exportService,
        IProjectRepository projectRepository,
        AutoSaveCoordinator autoSave,
        IDialogService dialogService,
        ToastNotificationService toast)
    {
        _store = store;
        _autoSave = autoSave;
        _imageLoader = imageLoader;
        Renderer = renderer;
        _dialogService = dialogService;
        Toast = toast;
        Toasts = toast.Items;

        ExportModal = new ExportModalViewModel(store, exportService, dialogService, toast, autoSave);
        ProjectModal = new ProjectModalViewModel(store, projectRepository, autoSave, dialogService, toast);
        ConfirmDialog = (dialogService as AvaloniaDialogService)?.ConfirmDialog ?? new ConfirmDialogViewModel();
        Toolbar = new ToolbarViewModel(
            store,
            toast,
            PickAndAddPhotosAsync,
            () => _ = OpenProjectModalSafeAsync(),
            () => ExportModal.Open(),
            dialogService,
            autoSave);
        SheetList = new SheetListViewModel(store, thumbnailCache, toast, (paths, target) => LoadAndAddFilesAsync(paths, target));
        PhotoPool = new PhotoPoolViewModel(store, thumbnailCache, toast, PickAndAddPhotosAsync);
        Stage = new StageViewModel(store, autoSave, toast, dialogService);
        CanvasTab = new CanvasTabViewModel(store, toast);
        PhotoTab = new PhotoTabViewModel(store, toast, PickAndAddPhotosAsync);
        LabelTab = new LabelTabViewModel(store, toast);
        LayoutTab = new LayoutTabViewModel(store, toast);

        autoSave.AutoRestoredOnStartup += OnAutoRestoredOnStartup;

        RefreshActiveTabFlags(store.State);
        _subscription = store.Subscribe((state, scope) =>
        {
            if (scope is StateChangeScope.All or StateChangeScope.Inspector)
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(() => RefreshActiveTabFlags(state));
            }
        });
    }

    public bool HasPendingAutoSave => _autoSave.HasPendingSave && !_autoSave.AutoSaveSuspended;

    public Task FlushPendingAutoSaveAsync() => _autoSave.FlushPendingSaveAsync();

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _autoSave.AutoRestoredOnStartup -= OnAutoRestoredOnStartup;
        _subscription.Dispose();
        Toolbar.Dispose();
        SheetList.Dispose();
        PhotoPool.Dispose();
        Stage.Dispose();
        CanvasTab.Dispose();
        PhotoTab.Dispose();
        LabelTab.Dispose();
        LayoutTab.Dispose();
        ProjectModal.Dispose();
    }

    private void OnAutoRestoredOnStartup(DraftRestoreResult res)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            var msg = res.SkippedCount > 0
                ? $"前回の作業を自動復元しました（写真 {res.RestoredCount} 枚 / 欠落 {res.SkippedCount} 枚）"
                : $"前回の作業を自動復元しました（写真 {res.RestoredCount} 枚）";
            Toast.Show(
                msg,
                level: res.SkippedCount > 0 ? "warn" : "ok",
                durationMs: 6500,
                actionLabel: "新規リセット",
                actionCallback: () => _ = ResetEntireProjectFromToastAsync());
        });
    }

    private async Task ResetEntireProjectFromToastAsync()
    {
        try
        {
            var ok = await _dialogService.ConfirmAsync(
                "新規プロジェクト（全初期化）",
                "自動復元した作業内容を初期状態へ戻しますか？\n（Ctrl+Z で直前に戻せます）",
                confirmLabel: "全初期化する",
                isDanger: true);
            if (ok)
            {
                _store.ResetEntireProject();
                Toast.Show("初期状態へ戻しました");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceWarning($"ResetEntireProjectFromToastAsync failed: {ex.Message}");
        }
    }

    private async Task OpenProjectModalSafeAsync()
    {
        try
        {
            await ProjectModal.OpenAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceWarning($"OpenProjectModalSafeAsync failed: {ex.Message}");
            Toast.Show("保存・テンプレート画面の読込に失敗しました", "error");
        }
    }

    [RelayCommand]
    private void SelectTab(string tabKey)
    {
        _store.SetActiveTab(EnumWireExtensions.ParseInspectorTab(tabKey));
    }

    public AppSettings CurrentAppSettings => _autoSave.CurrentSettings;

    public async Task InitializePersistenceAsync()
    {
        await _autoSave.InitializeAsync();
        var s = _autoSave.CurrentSettings;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            _store.SetActiveTab(s.LastActiveTab);
            _store.SetShowPrintGuides(s.LastShowPrintGuides);
            _store.SetSafeMarginMm(s.LastSafeMarginMm);
        });
    }

    public Task SaveUiSettingsAsync(double? width, double? height, int? x, int? y, bool maximized) =>
        _autoSave.UpdateSettingsAsync(s =>
        {
            if (width.HasValue && width.Value >= 1024)
            {
                s.WindowWidth = width.Value;
            }

            if (height.HasValue && height.Value >= 640)
            {
                s.WindowHeight = height.Value;
            }

            s.WindowX = x;
            s.WindowY = y;
            s.WindowMaximized = maximized;
            s.LastActiveTab = _store.State.ActiveTab;
            s.LastShowPrintGuides = _store.State.View.ShowPrintGuides;
            s.LastSafeMarginMm = _store.State.View.SafeMarginMm;
        });

    public bool TryCloseTopModalOnEscape()
    {
        if (ConfirmDialog.IsOpen)
        {
            ConfirmDialog.Cancel();
            return true;
        }

        if (ExportModal.IsOpen)
        {
            // 書き出し実行中は閉じずに Esc キーを消費する
            return ExportModal.IsExporting || ExportModal.RequestClose();
        }

        if (ProjectModal.IsOpen)
        {
            return ProjectModal.Close();
        }

        return false;
    }

    public void TryUndoWithToast()
    {
        if (_store.Undo())
        {
            Toast.Show("操作を元に戻しました");
        }
    }

    public void TryRedoWithToast()
    {
        if (_store.Redo())
        {
            Toast.Show("操作をやり直しました");
        }
    }

    public void NavigatePreviousPage()
    {
        if (_store.IsEditingCover)
        {
            return;
        }

        if (_store.State.SelectedSheetIndex == 0 && _store.State.Cover.Enabled)
        {
            _store.SelectCover();
        }
        else
        {
            _store.SelectSheet(_store.State.SelectedSheetIndex - 1);
        }
    }

    public void NavigateNextPage()
    {
        if (_store.IsEditingCover)
        {
            _store.SelectSheet(0);
        }
        else
        {
            _store.SelectSheet(_store.State.SelectedSheetIndex + 1);
        }
    }

    public async Task PickAndAddPhotosAsync()
    {
        var paths = await _dialogService.PickPhotoFilesAsync();
        if (paths.Count == 0)
        {
            return;
        }

        await LoadAndAddFilesAsync(paths);
    }

    public async Task LoadAndAddFilesAsync(IReadOnlyList<string> filePaths, PhotoDropTarget? explicitTarget = null)
    {
        var loaded = new List<PhotoAssetMeta>();
        foreach (var path in filePaths)
        {
            try
            {
                var asset = await _imageLoader.LoadPhotoAssetAsync(path);
                loaded.Add(asset);
            }
            catch (Exception ex)
            {
                Toast.Show(ex.Message, "error");
            }
        }

        if (loaded.Count == 0)
        {
            return;
        }

        if (explicitTarget.HasValue)
        {
            _store.AddAndAssignPhotoAssets(loaded, explicitTarget.Value);
        }
        else
        {
            _store.AddPhotoAssets(loaded, autoAssignEmpty: true);
        }

        _autoSave.ResumeAfterUserReplacement();
        Toast.Show($"{loaded.Count}枚の写真を読み込みました");
    }

    private void RefreshActiveTabFlags(CalendarState state)
    {
        IsCanvasTab = state.ActiveTab == InspectorTab.Canvas;
        IsPhotoTab = state.ActiveTab == InspectorTab.Photo;
        IsLabelTab = state.ActiveTab == InspectorTab.Label;
        IsLayoutTab = state.ActiveTab == InspectorTab.Layout;
    }
}
