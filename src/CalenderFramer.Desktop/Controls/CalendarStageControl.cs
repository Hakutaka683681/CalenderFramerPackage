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
/// SkiaSheetRenderer を直接呼び出してライブプレビューを描画する Avalonia カスタムコントロール。
/// </summary>
public sealed class CalendarStageControl : Control
{
    private CalendarStore? _store;
    private SkiaSheetRenderer? _renderer;
    private IDisposable? _storeSubscription;

    private Rect _paperRect;
    private float _scalePxPerMm = 1f;

    public event EventHandler? AddPhotosRequested;
    public event EventHandler<(IReadOnlyList<string> FilePaths, PhotoDropTarget? Target)>? FilesDropped;

    public CalendarStageControl()
    {
        ClipToBounds = true;
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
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

        context.Custom(new StageDrawOperation(bounds, paperRect, pxPerMm, _store.State, _renderer));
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

        var (slotIndex, isEmpty) = hit.Value;
        var isCover = _store.IsEditingCover;
        var activeSlot = isCover ? 0 : _store.GetActiveSlotIndex();

        if (!isCover && slotIndex != activeSlot)
        {
            _store.SelectSlot(slotIndex);
            return;
        }

        if (isEmpty)
        {
            AddPhotosRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.DataTransfer.Contains(DataFormat.File)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        if (_store is null || !e.DataTransfer.Contains(DataFormat.File))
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

        var pos = e.GetPosition(this);
        var hit = HitTestPhotoSlot(pos);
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

    private (int SlotIndex, bool IsEmpty)? HitTestPhotoSlot(Point viewPoint)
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
                return (0, string.IsNullOrEmpty(state.Cover.PhotoId));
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
                var data = SlotAccessor.GetSlot(sheet, slot.Index);
                return (slot.Index, string.IsNullOrEmpty(data.PhotoId));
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

        public StageDrawOperation(
            Rect bounds,
            Rect paperRect,
            float pxPerMm,
            CalendarState state,
            SkiaSheetRenderer renderer)
        {
            _bounds = bounds;
            _paperRect = paperRect;
            _pxPerMm = pxPerMm;
            _state = state;
            _renderer = renderer;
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

            // 台紙ドロップシャドウ (0 22px 55px rgba(0,0,0,0.58))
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

            using (var borderPaint = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                Color = new SKColor(255, 255, 255, 22),
                StrokeWidth = 1f
            })
            {
                canvas.DrawRect(paperSkRect, borderPaint);
            }
        }
    }
}
