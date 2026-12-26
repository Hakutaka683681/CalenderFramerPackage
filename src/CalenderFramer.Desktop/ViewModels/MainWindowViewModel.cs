using System.Collections.ObjectModel;
using CalenderFramer.Application.Abstractions;
using CalenderFramer.Application.State;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Models;
using CalenderFramer.Desktop.Services;
using CalenderFramer.Desktop.ViewModels.Inspector;
using CalenderFramer.Infrastructure.Imaging;
using CalenderFramer.Infrastructure.Rendering;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly CalendarStore _store;
    private readonly IImageLoader _imageLoader;
    private readonly IDialogService _dialogService;

    public CalendarStore Store => _store;
    public SkiaSheetRenderer Renderer { get; }
    public ToolbarViewModel Toolbar { get; }
    public SheetListViewModel SheetList { get; }
    public PhotoPoolViewModel PhotoPool { get; }
    public StageViewModel Stage { get; }
    public CanvasTabViewModel CanvasTab { get; }
    public PhotoTabViewModel PhotoTab { get; }
    public ObservableCollection<ToastItem> Toasts { get; }
    public ToastNotificationService Toast { get; }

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

    [ObservableProperty]
    private bool _isPlaceholderTab;

    [ObservableProperty]
    private string _activeInspectorTitle = "表記設定";

    [ObservableProperty]
    private string _activeInspectorBody = string.Empty;

    public MainWindowViewModel(
        CalendarStore store,
        SkiaImageLoader imageLoader,
        SkiaSheetRenderer renderer,
        IDialogService dialogService,
        ToastNotificationService toast)
    {
        _store = store;
        _imageLoader = imageLoader;
        Renderer = renderer;
        _dialogService = dialogService;
        Toast = toast;
        Toasts = toast.Items;

        Toolbar = new ToolbarViewModel(store, toast, PickAndAddPhotosAsync);
        SheetList = new SheetListViewModel(store, imageLoader, toast, (paths, target) => LoadAndAddFilesAsync(paths, target));
        PhotoPool = new PhotoPoolViewModel(store, imageLoader, toast, PickAndAddPhotosAsync);
        Stage = new StageViewModel(store, toast);
        CanvasTab = new CanvasTabViewModel(store, toast);
        PhotoTab = new PhotoTabViewModel(store, toast, PickAndAddPhotosAsync);

        RefreshInspectorPlaceholder(store.State);
        store.Subscribe((state, scope) =>
        {
            if (scope is StateChangeScope.All or StateChangeScope.Inspector)
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(() => RefreshInspectorPlaceholder(state));
            }
        });
    }

    [RelayCommand]
    private void SelectTab(string tabKey)
    {
        _store.SetActiveTab(EnumWireExtensions.ParseInspectorTab(tabKey));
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

        Toast.Show($"{loaded.Count}枚の写真を読み込みました");
    }

    private void RefreshInspectorPlaceholder(CalendarState state)
    {
        IsCanvasTab = state.ActiveTab == InspectorTab.Canvas;
        IsPhotoTab = state.ActiveTab == InspectorTab.Photo;
        IsLabelTab = state.ActiveTab == InspectorTab.Label;
        IsLayoutTab = state.ActiveTab == InspectorTab.Layout;
        IsPlaceholderTab = IsLabelTab || IsLayoutTab;

        (ActiveInspectorTitle, ActiveInspectorBody) = state.ActiveTab switch
        {
            InspectorTab.Label => (
                "表記設定（v0.6 で詳細コントロール追加）",
                $"現在のフォント: {FontStylePresets.GetById(state.Label.FontStyle).Label}\n週始まり: {(state.Label.WeekStart == WeekStart.Monday ? "月曜" : "日曜")} / 祝日自動反映: {(state.Label.ShowHolidays ? "ON" : "OFF")}\nカスタム曜日・月名・3 独立倍率・4 カラーUIは v0.6 で実装されます。"),
            InspectorTab.Layout => (
                "レイアウト設定（v0.6 で詳細コントロール追加）",
                $"配置: {state.Layout.TemplateId.ToWireString()} / フチなし: {(state.Layout.PhotoBorderless ? "ON" : "OFF")}\nコラージュ: {CollagePresets.GetById(state.Layout.CollagePreset).FullLabel}\n表紙: {(state.Cover.Enabled ? "ON" : "OFF")} / 印刷ガイド: {(state.View.ShowPrintGuides ? "ON" : "OFF")}\n詳細設定UIは v0.6 で実装されます。"),
            _ => (string.Empty, string.Empty)
        };
    }
}
