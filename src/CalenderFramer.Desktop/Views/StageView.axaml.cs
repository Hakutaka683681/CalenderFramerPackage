using Avalonia.Controls;
using CalenderFramer.Application.State;
using CalenderFramer.Desktop.ViewModels;
using CalenderFramer.Infrastructure.Rendering;

namespace CalenderFramer.Desktop.Views;

public partial class StageView : UserControl
{
    public event EventHandler? AddPhotosRequested;
    public event EventHandler<(IReadOnlyList<string> FilePaths, PhotoDropTarget? Target)>? FilesDropped;

    public StageView()
    {
        InitializeComponent();
        StageCanvas.AddPhotosRequested += (_, _) => AddPhotosRequested?.Invoke(this, EventArgs.Empty);
        StageCanvas.FilesDropped += (_, args) => FilesDropped?.Invoke(this, args);
        StageCanvas.PoolPhotoDropped += (_, args) =>
        {
            (DataContext as StageViewModel)?.HandlePoolPhotoDrop(args.PhotoId, args.HitSlotIndex);
        };
    }

    public void AttachRenderer(CalendarStore store, SkiaSheetRenderer renderer)
    {
        StageCanvas.Attach(store, renderer);
    }
}
