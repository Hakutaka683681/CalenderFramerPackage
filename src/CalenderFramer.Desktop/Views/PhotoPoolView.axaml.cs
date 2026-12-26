using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using CalenderFramer.Desktop.Controls;
using CalenderFramer.Desktop.ViewModels;

namespace CalenderFramer.Desktop.Views;

public partial class PhotoPoolView : UserControl
{
    private const double DragThresholdPx = 6.0;

    private Border? _dragCandidateBorder;
    private string? _dragCandidatePhotoId;
    private Point _dragStartPoint;
    private bool _dragInProgress;

    public event EventHandler<IReadOnlyList<string>>? FilesDropped;

    public PhotoPoolView()
    {
        InitializeComponent();
        PoolDropButton.AddHandler(DragDrop.DragOverEvent, OnDragOver);
        PoolDropButton.AddHandler(DragDrop.DropEvent, OnDrop);
    }

    private void OnPoolItemPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Border border
            || border.DataContext is not PhotoPoolItemViewModel item
            || !e.GetCurrentPoint(border).Properties.IsLeftButtonPressed)
        {
            return;
        }

        // 「配置」「削除」ボタン上のクリックではドラッグ開始しない
        if (e.Source is Visual src && src.FindAncestorOfType<Button>(includeSelf: true) is not null)
        {
            return;
        }

        _dragCandidateBorder = border;
        _dragCandidatePhotoId = item.Id;
        _dragStartPoint = e.GetPosition(border);
        _dragInProgress = false;
    }

    private async void OnPoolItemPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragInProgress
            || _dragCandidateBorder is null
            || string.IsNullOrEmpty(_dragCandidatePhotoId)
            || !ReferenceEquals(sender, _dragCandidateBorder))
        {
            return;
        }

        if (!e.GetCurrentPoint(_dragCandidateBorder).Properties.IsLeftButtonPressed)
        {
            ClearDragCandidate();
            return;
        }

        var pos = e.GetPosition(_dragCandidateBorder);
        var dx = pos.X - _dragStartPoint.X;
        var dy = pos.Y - _dragStartPoint.Y;
        if ((dx * dx) + (dy * dy) < DragThresholdPx * DragThresholdPx)
        {
            return;
        }

        var photoId = _dragCandidatePhotoId;
        _dragInProgress = true;
        ClearDragCandidate();

        try
        {
            using var transfer = new DataTransfer();
            transfer.Add(DataTransferItem.Create(CalenderDragFormats.PhotoId, photoId));
            await DragDrop.DoDragDropAsync(e, transfer, DragDropEffects.Copy);
        }
        finally
        {
            _dragInProgress = false;
        }
    }

    private void OnPoolItemPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        ClearDragCandidate();
    }

    private void ClearDragCandidate()
    {
        _dragCandidateBorder = null;
        _dragCandidatePhotoId = null;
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
