using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using CalenderFramer.Desktop.ViewModels;

namespace CalenderFramer.Desktop.Views;

public partial class MainWindow : Window
{
    private MainWindowViewModel? _viewModel;
    private bool _flushCompleted;
    private bool _isFlushingOnClose;

    public MainWindow()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
        Closing += OnWindowClosing;
    }

    public void Initialize(MainWindowViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        StagePane.AttachRenderer(viewModel.Store, viewModel.Renderer);

        StagePane.AddPhotosRequested += async (_, _) =>
            await RunUiAsync(() => _viewModel?.PickAndAddPhotosAsync() ?? Task.CompletedTask, "写真の追加に失敗しました");

        StagePane.FilesDropped += async (_, args) =>
            await RunUiAsync(() => _viewModel?.LoadAndAddFilesAsync(args.FilePaths, args.Target) ?? Task.CompletedTask, "写真の読み込みに失敗しました");

        PoolView.FilesDropped += async (_, paths) =>
            await RunUiAsync(() => _viewModel?.LoadAndAddFilesAsync(paths) ?? Task.CompletedTask, "写真の読み込みに失敗しました");

        Opened += async (_, _) =>
            await RunUiAsync(async () =>
            {
                if (_viewModel is null)
                {
                    return;
                }

                await _viewModel.InitializePersistenceAsync();
                ApplySavedWindowGeometry(_viewModel.CurrentAppSettings);
            }, "下書き確認に失敗しました");
    }

    private void ApplySavedWindowGeometry(CalenderFramer.Core.Models.AppSettings s)
    {
        if (s.WindowWidth.HasValue && s.WindowHeight.HasValue)
        {
            Width = Math.Max(MinWidth, s.WindowWidth.Value);
            Height = Math.Max(MinHeight, s.WindowHeight.Value);
        }

        if (s.WindowX.HasValue && s.WindowY.HasValue && Screens.All.Count > 0)
        {
            var pt = new PixelPoint(s.WindowX.Value, s.WindowY.Value);
            if (Screens.All.Any(sc => sc.WorkingArea.Contains(pt)))
            {
                Position = pt;
            }
        }

        if (s.WindowMaximized)
        {
            WindowState = WindowState.Maximized;
        }
    }

    private async void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_flushCompleted || _viewModel is null)
        {
            return;
        }

        e.Cancel = true;
        if (_isFlushingOnClose)
        {
            return;
        }

        _isFlushingOnClose = true;
        try
        {
            var isMax = WindowState == WindowState.Maximized;
            double? w = isMax ? null : Width;
            double? h = isMax ? null : Height;
            int? x = isMax ? null : Position.X;
            int? y = isMax ? null : Position.Y;
            await _viewModel.SaveUiSettingsAsync(w, h, x, y, isMax);

            if (_viewModel.HasPendingAutoSave)
            {
                await _viewModel.FlushPendingAutoSaveAsync();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceWarning($"Save/Flush on close failed: {ex.Message}");
        }
        finally
        {
            _flushCompleted = true;
            _isFlushingOnClose = false;
            Close();
        }
    }

    private async Task RunUiAsync(Func<Task> action, string fallbackErrorMessage)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceWarning($"Unhandled UI async error: {ex.Message}");
            _viewModel?.Toast.Show(string.IsNullOrWhiteSpace(ex.Message) ? fallbackErrorMessage : ex.Message, "error");
        }
    }

    private void OnProjectBackdropPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (ReferenceEquals(e.Source, ProjectModalBackdrop) && _viewModel is not null)
        {
            _viewModel.ProjectModal.Close();
            e.Handled = true;
        }
    }

    private void OnExportBackdropPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (ReferenceEquals(e.Source, ExportModalBackdrop) && _viewModel is not null)
        {
            _viewModel.ExportModal.RequestClose();
            e.Handled = true;
        }
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            if (_viewModel.TryCloseTopModalOnEscape())
            {
                e.Handled = true;
            }

            return;
        }

        if (_viewModel.IsAnyModalOpen)
        {
            return;
        }

        var focused = FocusManager?.GetFocusedElement() as Visual;
        var isTextInput = focused is not null
            && (focused.FindAncestorOfType<TextBox>(includeSelf: true) is not null
                || focused.FindAncestorOfType<ComboBox>(includeSelf: true) is not null);

        var mods = e.KeyModifiers;
        var hasPrimaryMod = mods.HasFlag(KeyModifiers.Control) || mods.HasFlag(KeyModifiers.Meta);

        // BUG-12 準拠: スライダー・チェックボックス・ラジオ操作直後も Ctrl+Z / Ctrl+Y を有効にする
        if (hasPrimaryMod && !isTextInput)
        {
            var hasShift = mods.HasFlag(KeyModifiers.Shift);
            if (e.Key == Key.Z && !hasShift)
            {
                _viewModel.TryUndoWithToast();
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Y || (e.Key == Key.Z && hasShift))
            {
                _viewModel.TryRedoWithToast();
                e.Handled = true;
                return;
            }
        }

        // 矢印キーによるページ移動はテキスト入力・ComboBox・スライダー・ラジオ操作時には奪わない
        var isArrowBlocked = isTextInput
            || (focused is not null
                && (focused.FindAncestorOfType<Slider>(includeSelf: true) is not null
                    || focused.FindAncestorOfType<RadioButton>(includeSelf: true) is not null));

        if (!isArrowBlocked && mods == KeyModifiers.None)
        {
            if (e.Key == Key.Left)
            {
                _viewModel.NavigatePreviousPage();
                e.Handled = true;
            }
            else if (e.Key == Key.Right)
            {
                _viewModel.NavigateNextPage();
                e.Handled = true;
            }
        }
    }
}
