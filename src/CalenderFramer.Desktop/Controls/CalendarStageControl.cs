using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using CalenderFramer.Application.Abstractions;
using CalenderFramer.Application.State;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Infrastructure.Rendering;
using SkiaSharp;

namespace CalenderFramer.Desktop.Controls;

/// <summary>
/// SkiaSheetRenderer を直接呼び出してライブプレビューを描画し、
/// パン・ホイールズーム・複数枠クリック選択・ファイル/プール写真 D&amp;D を提供するコントロール。
/// </summary>
public sealed class CalendarStageControl : Control
{
    private static readonly Cursor HandCursor = new(StandardCursorType.Hand);
    private static readonly Cursor SizeAllCursor = new(StandardCursorType.SizeAll);

    private CalendarStore? _store;
    private SkiaSheetRenderer? _renderer;
    private IDisposable? _storeSubscription;

    private Rect _paperRect;
    private float _scalePxPerMm = 1f;
    private bool _isDragOver;

    private bool _isPanning;
    private Point _panStartPoint;
    private double _panStartOffsetX;
    private double _panStartOffsetY;
    private RectMm _panFrame;
    private int _panAssetWidth;
    private int _panAssetHeight;

    public event EventHandler? AddPhotosRequested;
    public event EventHandler<(IReadOnlyList<string> FilePaths, PhotoDropTarget? Target)>? FilesDropped;
    public event EventHandler<(string PhotoId, int? HitSlotIndex)>? PoolPhotoDropped;

    public CalendarStageControl()
    {
        ClipToBounds = true;
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DragLeaveEvent, OnDragLeave);
        AddHandler(DragDrop.DropEvent, OnDrop);
    }

    public void Attach(CalendarStore store, SkiaSheetRenderer renderer)
    {
        _storeSubscription?.Dispose();
        _store = store;
        _renderer = renderer;
        _storeSubscription = store.Subscribe((_, scope) =>
        {
            if (scope is StateChangeScope.All or StateChangeScope.PreviewOnly or StateChangeScope.PhotoTransformLive)
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(InvalidateVisual);
            }
        });
        InvalidateVisual();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _storeSubscription?.Dispose();
        _storeSubscription = null;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var bounds = new Rect(Bounds.Size);
        if (bounds.Width <= 0 || bounds.Height <= 0 || _store is null || _renderer is null)
        {
            return;
        }

        var (paperRect, pxPerMm) = ComputePaperRect(bounds, _store.State.Canvas);
        _paperRect = paperRect;
        _scalePxPerMm = pxPerMm;

        context.Custom(new StageDrawOperation(bounds, paperRect, pxPerMm, _store.State, _renderer, _isDragOver));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_store is null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        var pos = e.GetPosition(this);
        var hit = HitTestPhotoSlot(pos);
        if (hit is null)
        {
            return;
        }

        var (slotIndex, frame, holder) = hit.Value;
        var isCover = _store.IsEditingCover;
        var activeSlot = isCover ? 0 : _store.GetActiveSlotIndex();

        if (!isCover && slotIndex != activeSlot)
        {
            _store.SelectSlot(slotIndex);
            e.Handled = true;
            return;
        }

        if (string.IsNullOrEmpty(holder.PhotoId)
            || !_store.State.PhotoAssets.TryGetValue(holder.PhotoId, out var asset))
        {
            AddPhotosRequested?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
            return;
        }

        _store.BeginTransaction();
        _isPanning = true;
        _panStartPoint = pos;
        _panStartOffsetX = holder.PhotoTransform.OffsetX;
        _panStartOffsetY = holder.PhotoTransform.OffsetY;
        _panFrame = frame;
        _panAssetWidth = asset.NaturalWidth;
        _panAssetHeight = asset.NaturalHeight;
        e.Pointer.Capture(this);
        Cursor = SizeAllCursor;
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_store is null)
        {
            return;
        }

        var pos = e.GetPosition(this);
        if (_isPanning)
        {
            if (_scalePxPerMm <= 0f)
            {
                return;
            }

            var holder = _store.GetActivePhotoSlot();
            var place = PhotoTransformMath.ComputePlacement(_panFrame, _panAssetWidth, _panAssetHeight, holder.PhotoTransform);
            var dxMm = (pos.X - _panStartPoint.X) / _scalePxPerMm;
            var dyMm = (pos.Y - _panStartPoint.Y) / _scalePxPerMm;
            var (nextOx, nextOy) = PhotoTransformMath.DeltaMmToNormalizedOffset(
                dxMm,
                dyMm,
                place.OverflowX,
                place.OverflowY,
                _panStartOffsetX,
                _panStartOffsetY);

            _store.UpdateSelectedPhotoTransform(
                t => t with { OffsetX = nextOx, OffsetY = nextOy },
                StateChangeScope.PhotoTransformLive,
                skipHistory: true);
            e.Handled = true;
            return;
        }

        var hit = HitTestPhotoSlot(pos);
        Cursor = hit is not null ? HandCursor : Cursor.Default;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_isPanning)
        {
            EndPan(e.Pointer);
            e.Handled = true;
        }
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_isPanning)
        {
            EndPan(null);
        }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (_store is null)
        {
            return;
        }

        var pos = e.GetPosition(this);
        var hit = HitTestPhotoSlot(pos);
        if (hit is null)
        {
            return;
        }

        var isCover = _store.IsEditingCover;
        var activeSlot = isCover ? 0 : _store.GetActiveSlotIndex();
        if (!isCover && hit.Value.SlotIndex != activeSlot)
        {
            return;
        }

        var holder = hit.Value.Holder;
        if (string.IsNullOrEmpty(holder.PhotoId) || !_store.State.PhotoAssets.ContainsKey(holder.PhotoId))
        {
            return;
        }

        _store.ScheduleWheelCommit(350);
        var step = e.Delta.Y > 0 ? 0.08 : -0.08;
        var nextZoom = Math.Clamp(Math.Round(holder.PhotoTransform.Zoom + step, 2), 1.0, 3.0);
        _store.UpdateSelectedPhotoTransform(
            t => t with { Zoom = nextZoom },
            StateChangeScope.PhotoTransformLive,
            skipHistory: true);
        e.Handled = true;
    }

    private void EndPan(IPointer? pointer)
    {
        if (!_isPanning)
        {
            return;
        }

        _isPanning = false;
        if (pointer is not null && Equals(pointer.Captured, this))
        {
            pointer.Capture(null);
        }

        Cursor = HandCursor;
        if (_store is not null)
        {
            _store.CommitTransaction(StateChangeScope.ToolbarOnly);
            _store.Notify(StateChangeScope.Inspector);
            _store.Notify(StateChangeScope.SheetListOnly);
        }
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        var canAccept = e.DataTransfer.Contains(CalenderDragFormats.PhotoId)
            || e.DataTransfer.Contains(DataFormat.File);
        e.DragEffects = canAccept ? DragDropEffects.Copy : DragDropEffects.None;

        if (_isDragOver != canAccept)
        {
            _isDragOver = canAccept;
            InvalidateVisual();
        }

        e.Handled = true;
    }

    private void OnDragLeave(object? sender, DragEventArgs e)
    {
        if (_isDragOver)
        {
            _isDragOver = false;
            InvalidateVisual();
        }
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        if (_isDragOver)
        {
            _isDragOver = false;
            InvalidateVisual();
        }

        if (_store is null)
        {
            return;
        }

        var pos = e.GetPosition(this);
        var hit = HitTestPhotoSlot(pos);

        if (e.DataTransfer.Contains(CalenderDragFormats.PhotoId))
        {
            var photoId = e.DataTransfer.TryGetValue(CalenderDragFormats.PhotoId);
            if (!string.IsNullOrEmpty(photoId))
            {
                PoolPhotoDropped?.Invoke(this, (photoId, hit?.SlotIndex));
                e.Handled = true;
                return;
            }
        }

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

        if (paths.Count == 0)
        {
            return;
        }

        PhotoDropTarget? target = null;
        if (_store.IsEditingCover)
        {
            target = PhotoDropTarget.ForCover();
        }
        else if (hit is not null)
        {
            target = PhotoDropTarget.ForSheet(_store.State.SelectedSheetIndex, hit.Value.SlotIndex);
        }

        FilesDropped?.Invoke(this, (paths, target));
        e.Handled = true;
    }

    private (int SlotIndex, RectMm Frame, PhotoSlot Holder)? HitTestPhotoSlot(Point viewPoint)
    {
        if (_store is null || _scalePxPerMm <= 0f || !_paperRect.Contains(viewPoint))
        {
            return null;
        }

        var mmX = (viewPoint.X - _paperRect.X) / _scalePxPerMm;
        var mmY = (viewPoint.Y - _paperRect.Y) / _scalePxPerMm;
        var state = _store.State;

        if (_store.IsEditingCover)
        {
            var cg = CoverLayoutCalculator.Compute(state.Canvas, state.Layout, state.Cover, state.Label, state.Year, state.StartMonth);
            if (mmX >= cg.PhotoFrame.X && mmX <= cg.PhotoFrame.Right && mmY >= cg.PhotoFrame.Y && mmY <= cg.PhotoFrame.Bottom)
            {
                return (0, cg.PhotoFrame, new PhotoSlot(state.Cover.PhotoId, state.Cover.PhotoTransform));
            }

            return null;
        }

        if (state.Sheets.Count == 0)
        {
            return null;
        }

        var sheet = state.Sheets[Math.Clamp(state.SelectedSheetIndex, 0, state.Sheets.Count - 1)];
        var geom = LayoutEngine.ComputeSheetLayout(state.Canvas, state.Layout, state.Mode, sheet.Months, state.Label);
        foreach (var slot in geom.PhotoSlots)
        {
            var f = slot.Frame;
            if (mmX >= f.X && mmX <= f.Right && mmY >= f.Y && mmY <= f.Bottom)
            {
                return (slot.Index, f, SlotAccessor.GetSlot(sheet, slot.Index));
            }
        }

        return null;
    }

    private static (Rect PaperRect, float ScalePxPerMm) ComputePaperRect(Rect bounds, CanvasConfig cfg)
    {
        const double pad = 20.0;
        var availW = Math.Max(80.0, bounds.Width - (pad * 2.0));
        var availH = Math.Max(80.0, bounds.Height - (pad * 2.0));
        var scale = Math.Min(availW / Math.Max(1.0, cfg.WidthMm), availH / Math.Max(1.0, cfg.HeightMm));
        var pw = cfg.WidthMm * scale;
        var ph = cfg.HeightMm * scale;
        var px = (bounds.Width - pw) / 2.0;
        var py = (bounds.Height - ph) / 2.0;
        return (new Rect(px, py, pw, ph), (float)scale);
    }

    private sealed class StageDrawOperation : ICustomDrawOperation
    {
        private readonly Rect _bounds;
        private readonly Rect _paperRect;
        private readonly float _pxPerMm;
        private readonly CalendarState _state;
        private readonly SkiaSheetRenderer _renderer;
        private readonly bool _isDragOver;

        public StageDrawOperation(
            Rect bounds,
            Rect paperRect,
            float pxPerMm,
            CalendarState state,
            SkiaSheetRenderer renderer,
            bool isDragOver)
        {
            _bounds = bounds;
            _paperRect = paperRect;
            _pxPerMm = pxPerMm;
            _state = state;
            _renderer = renderer;
            _isDragOver = isDragOver;
        }

        public Rect Bounds => _bounds;

        public bool HitTest(Point p) => _bounds.Contains(p);

        public bool Equals(ICustomDrawOperation? other) => false;

        public void Dispose()
        {
        }

        public void Render(ImmediateDrawingContext context)
        {
            var leaseFeature = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
            if (leaseFeature is null)
            {
                return;
            }

            using var lease = leaseFeature.Lease();
            var canvas = lease.SkCanvas;

            // 中央ステージ背景 (#141C2B) + 18x18px ドットグリッド
            using (var bgPaint = new SKPaint { Color = new SKColor(0x14, 0x1C, 0x2B) })
            {
                canvas.DrawRect(0f, 0f, (float)_bounds.Width, (float)_bounds.Height, bgPaint);
            }

            using (var dotPaint = new SKPaint { Color = new SKColor(0x94, 0xA3, 0xB8, 20), IsAntialias = true })
            {
                const float step = 18f;
                for (var y = 9f; y < _bounds.Height; y += step)
                {
                    for (var x = 9f; x < _bounds.Width; x += step)
                    {
                        canvas.DrawCircle(x, y, 1f, dotPaint);
                    }
                }
            }

            var paperSkRect = new SKRect(
                (float)_paperRect.X,
                (float)_paperRect.Y,
                (float)_paperRect.Right,
                (float)_paperRect.Bottom);

            // 台紙ドロップシャドウ
            using (var shadowPaint = new SKPaint
            {
                Color = new SKColor(0, 0, 0, 148),
                IsAntialias = true,
                ImageFilter = SKImageFilter.CreateDropShadowOnly(0f, 18f, 22f, 22f, new SKColor(0, 0, 0, 148))
            })
            {
                canvas.DrawRect(paperSkRect, shadowPaint);
            }

            canvas.Save();
            try
            {
                canvas.Translate(paperSkRect.Left, paperSkRect.Top);
                canvas.ClipRect(new SKRect(0f, 0f, paperSkRect.Width, paperSkRect.Height));
                _renderer.RenderActivePageToCanvas(canvas, _state, _pxPerMm, SheetRenderOptions.Preview);
            }
            finally
            {
                canvas.Restore();
            }

            using var borderPaint = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                Color = _isDragOver ? new SKColor(0x38, 0xBD, 0xF8) : new SKColor(255, 255, 255, 22),
                StrokeWidth = _isDragOver ? 3f : 1f,
                IsAntialias = true
            };
            canvas.DrawRect(paperSkRect, borderPaint);
        }
    }
}
