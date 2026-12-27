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

    public MainWindow()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
    }

    public void Initialize(MainWindowViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        StagePane.AttachRenderer(viewModel.Store, viewModel.Renderer);

        StagePane.AddPhotosRequested += async (_, _) =>
        {
            if (_viewModel is not null)
            {
                await _viewModel.PickAndAddPhotosAsync();
            }
        };

        StagePane.FilesDropped += async (_, args) =>
        {
            if (_viewModel is not null)
            {
                await _viewModel.LoadAndAddFilesAsync(args.FilePaths, args.Target);
            }
        };

        PoolView.FilesDropped += async (_, paths) =>
        {
            if (_viewModel is not null)
            {
                await _viewModel.LoadAndAddFilesAsync(paths);
            }
        };

        Opened += async (_, _) =>
        {
            if (_viewModel is not null)
            {
                await _viewModel.InitializePersistenceAsync();
            }
        };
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
