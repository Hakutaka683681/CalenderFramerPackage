using Avalonia.Controls;
using CalenderFramer.Desktop.ViewModels;

namespace CalenderFramer.Desktop.Views;

public partial class MainWindow : Window
{
    private MainWindowViewModel? _viewModel;

    public MainWindow()
    {
        InitializeComponent();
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
    }
}
