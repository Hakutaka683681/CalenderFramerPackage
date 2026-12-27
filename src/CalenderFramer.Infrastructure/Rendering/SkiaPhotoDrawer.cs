using CalenderFramer.Application.Abstractions;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Infrastructure.Imaging;
using SkiaSharp;

namespace CalenderFramer.Infrastructure.Rendering;

/// <summary>
/// 写真スロットのクリッピング・色調フィルタ・90°中心回転・空枠プレースホルダ・枠線・複数枠選択バッジを描画する。
/// </summary>
public sealed class SkiaPhotoDrawer
{
    private readonly SkiaImageLoader _imageLoader;
    private readonly SkiaTextDrawer _textDrawer;

    public SkiaPhotoDrawer(SkiaImageLoader imageLoader, SkiaTextDrawer textDrawer)
    {
        _imageLoader = imageLoader;
        _textDrawer = textDrawer;
    }

    public void DrawPhotoSlot(
        SKCanvas canvas,
        RectMm frame,
        PhotoFrameStyle style,
        PhotoSlot slotData,
        CalendarState state,
        float pxPerMm,
        SheetRenderOptions options,
        bool isCover,
        bool isFullBleedCover,
        int slotIndex,
        bool isMultiSlot,
        bool isSlotActive)
    {
        PhotoAssetMeta? asset = null;
        if (!string.IsNullOrEmpty(slotData.PhotoId))
        {
            state.PhotoAssets.TryGetValue(slotData.PhotoId, out asset);
        }

        var drawn = false;
        if (asset is not null)
        {
            if (options.PdfPhotoDpi > 0)
            {
                using var fullBitmap = _imageLoader.DecodeFullResolutionBitmap(asset);
                if (fullBitmap is not null)
                {
                    using var slotBitmap = RenderOptimizedSlotBitmap(
                        fullBitmap,
                        frame,
                        asset,
                        slotData.PhotoTransform,
                        options.PdfPhotoDpi,
                        state.Canvas.BackgroundColor);
                    DrawClippedSlotBitmap(canvas, slotBitmap, frame, style, pxPerMm);
                    drawn = true;
                }
            }
            else if (options.UseFullResolutionPhotos)
            {
                using var fullBitmap = _imageLoader.DecodeFullResolutionBitmap(asset);
                if (fullBitmap is not null)
                {
                    DrawTransformedPhoto(canvas, fullBitmap, frame, asset, slotData.PhotoTransform, pxPerMm, style);
                    drawn = true;
                }
            }
            else
            {
                var previewBitmap = _imageLoader.TryGetPreviewBitmap(asset.Id);
                if (previewBitmap is not null)
                {
                    DrawTransformedPhoto(canvas, previewBitmap, frame, asset, slotData.PhotoTransform, pxPerMm, style);
                    drawn = true;
                }
            }
        }

        if (!drawn)
        {
            DrawEmptySlot(canvas, frame, style, pxPerMm, options, isCover, isFullBleedCover, isMultiSlot, slotIndex);
        }

        DrawPhotoFrameBorder(canvas, frame, style, pxPerMm);

        if (options.IsPreview && isMultiSlot)
        {
            DrawSlotSelectionChrome(canvas, frame, slotIndex, isSlotActive, pxPerMm);
        }
    }

    public static void DrawTransformedPhoto(
        SKCanvas canvas,
        SKBitmap bitmap,
        RectMm frame,
        PhotoAssetMeta asset,
        PhotoTransform transform,
        float pxPerMm,
        PhotoFrameStyle? style)
    {
        var norm = transform.Normalize();
        var place = PhotoTransformMath.ComputePlacement(frame, asset.NaturalWidth, asset.NaturalHeight, norm);
        var fx = (float)(frame.X * pxPerMm);
        var fy = (float)(frame.Y * pxPerMm);
        var fw = (float)(frame.W * pxPerMm);
        var fh = (float)(frame.H * pxPerMm);

        canvas.Save();
        try
        {
            if (style is not null && style.MaxRadiusMm > 0)
            {
                var radiiPx = new CornerRadiiMm(
                    style.Radii.TopLeft * pxPerMm,
                    style.Radii.TopRight * pxPerMm,
                    style.Radii.BottomRight * pxPerMm,
                    style.Radii.BottomLeft * pxPerMm);
                using var clipPath = SkiaPathHelper.CreateRoundedRectPath(fx, fy, fw, fh, radiiPx);
                canvas.ClipPath(clipPath, SKClipOperation.Intersect, antialias: true);
            }
            else
            {
                canvas.ClipRect(new SKRect(fx, fy, fx + fw, fy + fh));
            }

            var cx = (float)((place.DrawX + (place.DrawnW / 2.0)) * pxPerMm);
            var cy = (float)((place.DrawY + (place.DrawnH / 2.0)) * pxPerMm);
            var rawW = (float)(place.RawW * pxPerMm);
            var rawH = (float)(place.RawH * pxPerMm);

            using var colorFilter = SkiaColorFilterBuilder.Create(norm);
            using var paint = new SKPaint
            {
                IsAntialias = true,
                FilterQuality = SKFilterQuality.High,
                ColorFilter = colorFilter
            };

            if (place.RotationDeg != 0)
            {
                canvas.Translate(cx, cy);
                canvas.RotateDegrees(place.RotationDeg);
                canvas.DrawBitmap(bitmap, new SKRect(-rawW / 2f, -rawH / 2f, rawW / 2f, rawH / 2f), paint);
            }
            else
            {
                canvas.DrawBitmap(bitmap, new SKRect(cx - (rawW / 2f), cy - (rawH / 2f), cx + (rawW / 2f), cy + (rawH / 2f)), paint);
            }
        }
        finally
        {
            canvas.Restore();
        }
    }

    public static void DrawPhotoFrameBorder(SKCanvas canvas, RectMm frame, PhotoFrameStyle style, float pxPerMm)
    {
        if (style.BorderWidthMm <= 0)
        {
            return;
        }

        var bwMm = style.BorderWidthMm;
        var half = bwMm / 2.0;
        var strokeColor = SkiaColorParser.Parse(style.BorderColor, new SKColor(0xCB, 0xD5, 0xE1));
        using var paint = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            Color = strokeColor,
            StrokeWidth = Math.Max(0.25f, (float)(bwMm * pxPerMm)),
            IsAntialias = true
        };

        if (style.IsFullBorder)
        {
            var rIn = new CornerRadiiMm(
                Math.Max(0, (style.Radii.TopLeft - half) * pxPerMm),
                Math.Max(0, (style.Radii.TopRight - half) * pxPerMm),
                Math.Max(0, (style.Radii.BottomRight - half) * pxPerMm),
                Math.Max(0, (style.Radii.BottomLeft - half) * pxPerMm));
            using var path = SkiaPathHelper.CreateRoundedRectPath(
                (float)((frame.X + half) * pxPerMm),
                (float)((frame.Y + half) * pxPerMm),
                (float)((frame.W - bwMm) * pxPerMm),
                (float)((frame.H - bwMm) * pxPerMm),
                rIn);
            canvas.DrawPath(path, paint);
            return;
        }

        if (style.Edges.Bottom)
        {
            var yPx = (float)((frame.Bottom - half) * pxPerMm);
            canvas.DrawLine((float)(frame.X * pxPerMm), yPx, (float)(frame.Right * pxPerMm), yPx, paint);
        }

        if (style.Edges.Top)
        {
            var yPx = (float)((frame.Y + half) * pxPerMm);
            canvas.DrawLine((float)(frame.X * pxPerMm), yPx, (float)(frame.Right * pxPerMm), yPx, paint);
        }

        if (style.Edges.Right)
        {
            var xPx = (float)((frame.Right - half) * pxPerMm);
            canvas.DrawLine(xPx, (float)(frame.Y * pxPerMm), xPx, (float)(frame.Bottom * pxPerMm), paint);
        }

        if (style.Edges.Left)
        {
            var xPx = (float)((frame.X + half) * pxPerMm);
            canvas.DrawLine(xPx, (float)(frame.Y * pxPerMm), xPx, (float)(frame.Bottom * pxPerMm), paint);
        }
    }

    private void DrawEmptySlot(
        SKCanvas canvas,
        RectMm frame,
        PhotoFrameStyle style,
        float pxPerMm,
        SheetRenderOptions options,
        bool isCover,
        bool isFullBleedCover,
        bool isMultiSlot,
        int slotIndex)
    {
        var fx = (float)(frame.X * pxPerMm);
        var fy = (float)(frame.Y * pxPerMm);
        var fw = (float)(frame.W * pxPerMm);
        var fh = (float)(frame.H * pxPerMm);

        if (isCover && isFullBleedCover)
        {
            using var bgPaint = new SKPaint { Color = new SKColor(0x33, 0x41, 0x55), IsAntialias = true };
            canvas.DrawRect(fx, fy, fw, fh, bgPaint);

            if (options.IsPreview)
            {
                var titlePx = (float)Math.Clamp(Math.Min(fw, fh) * 0.04, 11.0, 16.0);
                var subPx = (float)Math.Clamp(titlePx * 0.85f, 10.0, 13.0);
                var centerY = fy + (fh * 0.36f);
                _textDrawer.DrawAlignedMiddleText(canvas, "表紙写真をドロップ", fx + (fw / 2f), centerY - (titlePx * 0.9f), titlePx, HorizontalTextAlign.Center, FontStyleId.Gothic, 700, new SKColor(0xE2, 0xE8, 0xF0));
                _textDrawer.DrawAlignedMiddleText(canvas, "全面オーバーレイ背景として配置されます", fx + (fw / 2f), centerY + (subPx * 0.9f), subPx, HorizontalTextAlign.Center, FontStyleId.Gothic, 400, new SKColor(0xCB, 0xD5, 0xE1));
            }

            return;
        }

        if (!options.IsPreview)
        {
            if (style.BorderWidthMm <= 0)
            {
                using var borderPaint = new SKPaint
                {
                    Style = SKPaintStyle.Stroke,
                    Color = new SKColor(0x94, 0xA3, 0xB8, 89),
                    StrokeWidth = Math.Max(0.25f, 0.25f * pxPerMm),
                    IsAntialias = true
                };

                if (style.MaxRadiusMm > 0)
                {
                    var radiiPx = new CornerRadiiMm(
                        style.Radii.TopLeft * pxPerMm,
                        style.Radii.TopRight * pxPerMm,
                        style.Radii.BottomRight * pxPerMm,
                        style.Radii.BottomLeft * pxPerMm);
                    using var path = SkiaPathHelper.CreateRoundedRectPath(fx, fy, fw, fh, radiiPx);
                    canvas.DrawPath(path, borderPaint);
                }
                else
                {
                    canvas.DrawRect(fx, fy, fw, fh, borderPaint);
                }
            }

            return;
        }

        // プレビュー専用空枠プレースホルダ（HTML v2.0 .photo-empty-placeholder 準拠）
        var radii = new CornerRadiiMm(
            style.Radii.TopLeft * pxPerMm,
            style.Radii.TopRight * pxPerMm,
            style.Radii.BottomRight * pxPerMm,
            style.Radii.BottomLeft * pxPerMm);
        using var framePath = style.MaxRadiusMm > 0
            ? SkiaPathHelper.CreateRoundedRectPath(fx, fy, fw, fh, radii)
            : null;

        using (var fillPaint = new SKPaint { Color = new SKColor(0xF8, 0xFA, 0xFC, 140), IsAntialias = true })
        {
            if (framePath is not null)
            {
                canvas.DrawPath(framePath, fillPaint);
            }
            else
            {
                canvas.DrawRect(fx, fy, fw, fh, fillPaint);
            }
        }

        if (style.BorderWidthMm <= 0)
        {
            using var dashEffect = SKPathEffect.CreateDash([5f, 4f], 0f);
            using var dashPaint = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                Color = new SKColor(0x64, 0x74, 0x8B, 140),
                StrokeWidth = 1.5f,
                IsAntialias = true,
                PathEffect = dashEffect
            };
            if (framePath is not null)
            {
                canvas.DrawPath(framePath, dashPaint);
            }
            else
            {
                canvas.DrawRect(fx + 0.75f, fy + 0.75f, Math.Max(0f, fw - 1.5f), Math.Max(0f, fh - 1.5f), dashPaint);
            }
        }

        if (fw >= 70f && fh >= 48f)
        {
            var title = isCover
                ? "表紙写真をドロップ"
                : (isMultiSlot ? $"枠{slotIndex + 1}" : "ここに写真をドロップ");
            var sub = isCover
                ? "またはクリックして写真を追加 / 左プールから選択"
                : (isMultiSlot
                    ? "クリックして選択 / ドロップで配置"
                    : "またはクリックして写真を追加 / 左プールから選択");

            var maxTextW = Math.Max(20f, fw - 16f);
            var titlePx = _textDrawer.FitFontSizePx(title, maxTextW, 13f, FontStyleId.Gothic, 700, 8f);
            var subPx = _textDrawer.FitFontSizePx(sub, maxTextW, 11f, FontStyleId.Gothic, 400, 7f);
            var cx = fx + (fw / 2f);
            var cy = fy + (fh / 2f);
            var textColor = new SKColor(0x64, 0x74, 0x8B);

            _textDrawer.DrawAlignedMiddleText(canvas, title, cx, cy - (subPx * 0.85f), titlePx, HorizontalTextAlign.Center, FontStyleId.Gothic, 700, textColor);
            _textDrawer.DrawAlignedMiddleText(canvas, sub, cx, cy + (titlePx * 0.85f), subPx, HorizontalTextAlign.Center, FontStyleId.Gothic, 400, textColor);
        }
    }

    private static SKBitmap RenderOptimizedSlotBitmap(
        SKBitmap fullBitmap,
        RectMm frame,
        PhotoAssetMeta asset,
        PhotoTransform transform,
        int targetDpi,
        string backgroundColor)
    {
        var safe = Units.GetSafeCanvasSize(Math.Max(1.0, frame.W), Math.Max(1.0, frame.H), targetDpi);
        var slotPxPerMm = (float)(safe.WidthPx / Math.Max(1.0, frame.W));
        var info = new SKImageInfo(safe.WidthPx, safe.HeightPx, SKColorType.Bgra8888, SKAlphaType.Premul);
        var slotBitmap = new SKBitmap(info);
        using var slotCanvas = new SKCanvas(slotBitmap);
        slotCanvas.Clear(SkiaColorParser.Parse(backgroundColor, SKColors.White));

        var localFrame = new RectMm(0, 0, frame.W, frame.H);
        DrawTransformedPhoto(slotCanvas, fullBitmap, localFrame, asset, transform, slotPxPerMm, style: null);
        slotCanvas.Flush();
        return slotBitmap;
    }

    private static void DrawClippedSlotBitmap(
        SKCanvas canvas,
        SKBitmap slotBitmap,
        RectMm frame,
        PhotoFrameStyle? style,
        float pxPerMm)
    {
        var fx = (float)(frame.X * pxPerMm);
        var fy = (float)(frame.Y * pxPerMm);
        var fw = (float)(frame.W * pxPerMm);
        var fh = (float)(frame.H * pxPerMm);

        canvas.Save();
        try
        {
            if (style is not null && style.MaxRadiusMm > 0)
            {
                var radiiPx = new CornerRadiiMm(
                    style.Radii.TopLeft * pxPerMm,
                    style.Radii.TopRight * pxPerMm,
                    style.Radii.BottomRight * pxPerMm,
                    style.Radii.BottomLeft * pxPerMm);
                using var clipPath = SkiaPathHelper.CreateRoundedRectPath(fx, fy, fw, fh, radiiPx);
                canvas.ClipPath(clipPath, SKClipOperation.Intersect, antialias: true);
            }
            else
            {
                canvas.ClipRect(new SKRect(fx, fy, fx + fw, fy + fh));
            }

            using var paint = new SKPaint
            {
                IsAntialias = true,
                FilterQuality = SKFilterQuality.High
            };
            canvas.DrawBitmap(slotBitmap, new SKRect(fx, fy, fx + fw, fy + fh), paint);
        }
        finally
        {
            canvas.Restore();
        }
    }

    private void DrawSlotSelectionChrome(
        SKCanvas canvas,
        RectMm frame,
        int slotIndex,
        bool isActive,
        float pxPerMm)
    {
        var fx = (float)(frame.X * pxPerMm);
        var fy = (float)(frame.Y * pxPerMm);
        var fw = (float)(frame.W * pxPerMm);
        var fh = (float)(frame.H * pxPerMm);

        if (isActive)
        {
            using var activePaint = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                Color = new SKColor(0x38, 0xBD, 0xF8),
                StrokeWidth = 2f,
                IsAntialias = true
            };
            canvas.DrawRect(fx + 1f, fy + 1f, Math.Max(0f, fw - 2f), Math.Max(0f, fh - 2f), activePaint);
        }

        var badgeText = $"枠{slotIndex + 1}";
        var badgeBg = isActive ? new SKColor(0x38, 0xBD, 0xF8) : new SKColor(0x0F, 0x17, 0x2A, 200);
        var badgeFg = isActive ? new SKColor(0x0F, 0x17, 0x2A) : new SKColor(0xF8, 0xFA, 0xFC);
        var badgeRect = new SKRect(fx + 4f, fy + 4f, fx + 34f, fy + 21f);
        using var bgPaint = new SKPaint { Color = badgeBg, IsAntialias = true };
        canvas.DrawRoundRect(badgeRect, 4f, 4f, bgPaint);
        _textDrawer.DrawAlignedMiddleText(canvas, badgeText, badgeRect.MidX, badgeRect.MidY, 10f, HorizontalTextAlign.Center, FontStyleId.Gothic, 700, badgeFg);
    }
}
