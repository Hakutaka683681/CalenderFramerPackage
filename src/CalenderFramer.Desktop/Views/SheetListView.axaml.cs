using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using CalenderFramer.Desktop.Controls;
using CalenderFramer.Desktop.ViewModels;

namespace CalenderFramer.Desktop.Views;

public partial class SheetListView : UserControl
{
    private const double DragThresholdPx = 6.0;

    private Border? _pressedBorder;
    private SheetCardItemViewModel? _pressedCard;
    private Point _pressPoint;
    private bool _dragStarted;

    public SheetListView()
    {
        InitializeComponent();
    }

    private void OnCardPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Border border
            || border.DataContext is not SheetCardItemViewModel card
            || !e.GetCurrentPoint(border).Properties.IsLeftButtonPressed)
        {
            return;
        }

        _pressedBorder = border;
        _pressedCard = card;
        _pressPoint = e.GetPosition(border);
        _dragStarted = false;
    }

    private async void OnCardPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragStarted
            || _pressedBorder is null
            || _pressedCard is null
            || !ReferenceEquals(sender, _pressedBorder))
        {
            return;
        }

        if (!_pressedCard.HasAnyPhoto || _pressedCard.IsCover)
        {
            return;
        }

        if (!e.GetCurrentPoint(_pressedBorder).Properties.IsLeftButtonPressed)
        {
            ClearPressState();
            return;
        }

        var pos = e.GetPosition(_pressedBorder);
        var dx = pos.X - _pressPoint.X;
        var dy = pos.Y - _pressPoint.Y;
        if ((dx * dx) + (dy * dy) < DragThresholdPx * DragThresholdPx)
        {
            return;
        }

        var cardBorder = _pressedBorder;
        var card = _pressedCard;
        _dragStarted = true;
        ClearPressState();

        cardBorder.Classes.Add("dragging");
        try
        {
            using var transfer = new DataTransfer();
            transfer.Add(DataTransferItem.Create(
                CalenderDragFormats.SheetIndex,
                card.SheetIndex.ToString(CultureInfo.InvariantCulture)));
            await DragDrop.DoDragDropAsync(e, transfer, DragDropEffects.Move);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceWarning($"Sheet card drag failed: {ex.Message}");
        }
        finally
        {
            cardBorder.Classes.Remove("dragging");
        }
    }

    private void OnCardPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_dragStarted && _pressedCard is not null && ReferenceEquals(sender, _pressedBorder))
        {
            _pressedCard.SelectCommand.Execute(null);
        }

        ClearPressState();
    }

    private void OnCardDragOver(object? sender, DragEventArgs e)
    {
        if (sender is not Border border || border.DataContext is not SheetCardItemViewModel card)
        {
            e.DragEffects = DragDropEffects.None;
            return;
        }

        var ring = FindDropRing(border);
        if (e.DataTransfer.Contains(CalenderDragFormats.SheetIndex))
        {
            if (card.IsCover)
            {
                e.DragEffects = DragDropEffects.None;
                ClearRingClasses(ring);
            }
            else
            {
                e.DragEffects = DragDropEffects.Move;
                ring?.Classes.Remove("drag-over");
                if (ring is not null && !ring.Classes.Contains("swap-target"))
                {
                    ring.Classes.Add("swap-target");
                }
            }

            e.Handled = true;
            return;
        }

        if (e.DataTransfer.Contains(CalenderDragFormats.PhotoId)
            || e.DataTransfer.Contains(DataFormat.File))
        {
            e.DragEffects = DragDropEffects.Copy;
            ring?.Classes.Remove("swap-target");
            if (ring is not null && !ring.Classes.Contains("drag-over"))
            {
                ring.Classes.Add("drag-over");
            }

            e.Handled = true;
            return;
        }

        e.DragEffects = DragDropEffects.None;
        ClearRingClasses(ring);
    }

    private void OnCardDragLeave(object? sender, DragEventArgs e)
    {
        if (sender is Border border)
        {
            ClearRingClasses(FindDropRing(border));
        }
    }

    private async void OnCardDrop(object? sender, DragEventArgs e)
    {
        if (sender is not Border border
            || border.DataContext is not SheetCardItemViewModel card
            || DataContext is not SheetListViewModel vm)
        {
            return;
        }

        ClearRingClasses(FindDropRing(border));

        if (e.DataTransfer.Contains(CalenderDragFormats.SheetIndex))
        {
            if (!card.IsCover)
            {
                var raw = e.DataTransfer.TryGetValue(CalenderDragFormats.SheetIndex);
                if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var srcIdx))
                {
                    vm.HandleSheetSwap(srcIdx, card.SheetIndex);
                }
            }

            e.Handled = true;
            return;
        }

        if (e.DataTransfer.Contains(CalenderDragFormats.PhotoId))
        {
            var photoId = e.DataTransfer.TryGetValue(CalenderDragFormats.PhotoId);
            if (!string.IsNullOrEmpty(photoId))
            {
                vm.HandlePoolPhotoDrop(card, photoId);
            }

            e.Handled = true;
            return;
        }

        if (e.DataTransfer.Contains(DataFormat.File))
        {
            var paths = DragDropPathHelper.ExtractLocalFilePaths(e.DataTransfer);
            if (paths.Count > 0)
            {
                try
                {
                    await vm.HandleFilesDropAsync(card, paths);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Trace.TraceWarning($"Sheet card file drop failed: {ex.Message}");
                }
            }

            e.Handled = true;
        }
    }

    private void ClearPressState()
    {
        _pressedBorder = null;
        _pressedCard = null;
    }

    private static Border? FindDropRing(Border cardBorder)
    {
        if (cardBorder.Parent is Panel panel)
        {
            foreach (var child in panel.Children)
            {
                if (child is Border b && b.Classes.Contains("cf-drop-ring"))
                {
                    return b;
                }
            }
        }

        return null;
    }

    private static void ClearRingClasses(Border? ring)
    {
        ring?.Classes.Remove("drag-over");
        ring?.Classes.Remove("swap-target");
    }
}
