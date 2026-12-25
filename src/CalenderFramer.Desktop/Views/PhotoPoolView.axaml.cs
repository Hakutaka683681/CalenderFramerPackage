using Avalonia.Controls;
using Avalonia.Input;

namespace CalenderFramer.Desktop.Views;

public partial class PhotoPoolView : UserControl
{
    public event EventHandler<IReadOnlyList<string>>? FilesDropped;

    public PhotoPoolView()
    {
        InitializeComponent();
        PoolDropButton.AddHandler(DragDrop.DragOverEvent, OnDragOver);
        PoolDropButton.AddHandler(DragDrop.DropEvent, OnDrop);
    }

    private static void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.DataTransfer.Contains(DataFormat.File)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        if (!e.DataTransfer.Contains(DataFormat.File))
        {
            return;
        }

        var paths = new List<string>();
        foreach (var item in e.DataTransfer.Items)
        {
            var file = item.TryGetRaw(DataFormat.File) as Avalonia.Platform.Storage.IStorageItem;
            var local = file?.Path?.LocalPath;
            if (!string.IsNullOrWhiteSpace(local))
            {
                paths.Add(local);
            }
        }

        if (paths.Count > 0)
        {
            FilesDropped?.Invoke(this, paths);
        }

        e.Handled = true;
    }
}
