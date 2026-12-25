using CalenderFramer.Application.Abstractions;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Infrastructure.Fonts;
using CalenderFramer.Infrastructure.Imaging;
using SkiaSharp;

namespace CalenderFramer.Infrastructure.Rendering;

/// <summary>
/// ライブプレビューおよび JPG / PNG 書き出しで完全共有する SkiaSharp 統合レンダラ。
/// </summary>
public sealed class SkiaSheetRenderer : ISheetRenderer
{
    private readonly SkiaPhotoDrawer _photoDrawer;
    private readonly SkiaCalendarDrawer _calendarDrawer;
    private readonly SkiaCoverDrawer _coverDrawer;
    private readonly SkiaGuideDrawer _guideDrawer;

    public SkiaSheetRenderer(BundledFontProvider fontProvider, SkiaImageLoader imageLoader)
    {
        var textDrawer = new SkiaTextDrawer(fontProvider);
        _photoDrawer = new SkiaPhotoDrawer(imageLoader, textDrawer);
        _calendarDrawer = new SkiaCalendarDrawer(textDrawer);
        _coverDrawer = new SkiaCoverDrawer(textDrawer);
        _guideDrawer = new SkiaGuideDrawer(textDrawer);
    }

    public void RenderActivePageToCanvas(
        SKCanvas canvas,
        CalendarState state,
        float pxPerMm,
        SheetRenderOptions options)
    {
        if (state.Cover.Enabled && state.EditingTarget == EditingTarget.Cover)
        {
            RenderCoverToCanvas(canvas, state, pxPerMm, options);
            return;
        }

        if (state.Sheets.Count == 0)
        {
            return;
        }

        var sheet = state.Sheets[Math.Clamp(state.SelectedSheetIndex, 0, state.Sheets.Count - 1)];
        RenderSheetToCanvas(canvas, sheet, state, pxPerMm, options);
    }

    public void RenderSheetToCanvas(
        SKCanvas canvas,
        CalendarSheet sheet,
        CalendarState state,
        float pxPerMm,
        SheetRenderOptions options)
    {
        var cfg = state.Canvas;
        var paperW = (float)(cfg.WidthMm * pxPerMm);
        var paperH = (float)(cfg.HeightMm * pxPerMm);

        using (var bgPaint = new SKPaint { Color = SkiaColorParser.Parse(cfg.BackgroundColor, SKColors.White) })
        {
            canvas.DrawRect(0f, 0f, paperW, paperH, bgPaint);
        }

        var geom = LayoutEngine.ComputeSheetLayout(cfg, state.Layout, state.Mode, sheet.Months, state.Label);
        var isMultiSlot = geom.PhotoSlots.Count > 1;
        var maxSlot = Math.Max(0, CollagePresets.GetById(state.Layout.CollagePreset).SlotCount - 1);
        var activeSlotIdx = Math.Clamp(state.SelectedSlotIndex, 0, maxSlot);

        foreach (var slot in geom.PhotoSlots)
        {
            var slotData = SlotAccessor.GetSlot(sheet, slot.Index);
            _photoDrawer.DrawPhotoSlot(
                canvas,
                slot.Frame,
                slot.Style,
                slotData,
                state,
                pxPerMm,
                options,
                isCover: false,
                isFullBleedCover: false,
                slotIndex: slot.Index,
                isMultiSlot: isMultiSlot,
                isSlotActive: slot.Index == activeSlotIdx);
        }

        var captionText = LayoutEngine.ResolveSheetCaption(sheet, state);
        if (geom.CaptionRect is not null && !string.IsNullOrEmpty(captionText))
        {
            _calendarDrawer.DrawCaption(canvas, geom.CaptionRect, captionText, state, pxPerMm);
        }

        _calendarDrawer.DrawCalendarBlocks(canvas, geom, state, pxPerMm, options.DrawSeparators);

        // 絶対不変条件: 印刷ガイドはプレビュー時のみ描画し、書き出し時は一切描画しない
        if (options.IsPreview && state.View.ShowPrintGuides)
        {
            _guideDrawer.DrawPrintGuides(canvas, cfg, state.View, pxPerMm);
        }
    }

    public void RenderCoverToCanvas(
        SKCanvas canvas,
        CalendarState state,
        float pxPerMm,
        SheetRenderOptions options)
    {
        var cfg = state.Canvas;
        var paperW = (float)(cfg.WidthMm * pxPerMm);
        var paperH = (float)(cfg.HeightMm * pxPerMm);

        using (var bgPaint = new SKPaint { Color = SkiaColorParser.Parse(cfg.BackgroundColor, SKColors.White) })
        {
            canvas.DrawRect(0f, 0f, paperW, paperH, bgPaint);
        }

        var coverGeom = CoverLayoutCalculator.Compute(cfg, state.Layout, state.Cover, state.Label, state.Year, state.StartMonth);
        var coverSlot = new PhotoSlot(state.Cover.PhotoId, state.Cover.PhotoTransform);
        _photoDrawer.DrawPhotoSlot(
            canvas,
            coverGeom.PhotoFrame,
            coverGeom.PhotoStyle,
            coverSlot,
            state,
            pxPerMm,
            options,
            isCover: true,
            isFullBleedCover: coverGeom.Style == CoverLayoutStyle.FullBleedOverlay,
            slotIndex: 0,
            isMultiSlot: false,
            isSlotActive: true);

        _coverDrawer.DrawCoverOverlayAndText(canvas, coverGeom, pxPerMm);

        if (options.IsPreview && state.View.ShowPrintGuides)
        {
            _guideDrawer.DrawPrintGuides(canvas, cfg, state.View, pxPerMm);
        }
    }

    public RenderedImageResult RenderSheetToImageBytes(
        CalendarSheet sheet,
        CalendarState state,
        ExportFormat format = ExportFormat.Jpg,
        int jpegQuality = 92)
    {
        return RenderToEncodedImage(
            state,
            format,
            jpegQuality,
            (canvas, pxPerMm) => RenderSheetToCanvas(canvas, sheet, state, pxPerMm, SheetRenderOptions.Export));
    }

    public RenderedImageResult RenderCoverToImageBytes(
        CalendarState state,
        ExportFormat format = ExportFormat.Jpg,
        int jpegQuality = 92)
    {
        return RenderToEncodedImage(
            state,
            format,
            jpegQuality,
            (canvas, pxPerMm) => RenderCoverToCanvas(canvas, state, pxPerMm, SheetRenderOptions.Export));
    }

    private static RenderedImageResult RenderToEncodedImage(
        CalendarState state,
        ExportFormat format,
        int jpegQuality,
        Action<SKCanvas, float> drawAction)
    {
        var cfg = state.Canvas;
        var safe = Units.GetSafeCanvasSize(cfg.WidthMm, cfg.HeightMm, cfg.Dpi);
        var pxPerMm = (float)(safe.WidthPx / cfg.WidthMm);

        var info = new SKImageInfo(safe.WidthPx, safe.HeightPx, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap(info);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            drawAction(canvas, pxPerMm);
            canvas.Flush();
        }

        var skFormat = format == ExportFormat.Png ? SKEncodedImageFormat.Png : SKEncodedImageFormat.Jpeg;
        var quality = format == ExportFormat.Png ? 100 : Math.Clamp(jpegQuality, 1, 100);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(skFormat, quality)
            ?? throw new InvalidOperationException($"{format} エンコードに失敗しました。");

        return new RenderedImageResult(data.ToArray(), safe.WidthPx, safe.HeightPx, safe.IsClamped);
    }
}
