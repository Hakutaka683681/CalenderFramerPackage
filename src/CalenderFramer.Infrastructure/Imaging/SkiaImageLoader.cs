using System.Collections.Concurrent;
using CalenderFramer.Application.Abstractions;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Models;
using SkiaSharp;

namespace CalenderFramer.Infrastructure.Imaging;

/// <summary>
/// JPEG / PNG / WebP の読込、EXIF 向き補正、1600px プレビュー縮小キャッシュおよびサムネイル生成を担当する。
/// </summary>
public sealed class SkiaImageLoader : IImageLoader, IDisposable
{
    private const int ThumbnailMaxEdgePx = 160;
    private const int ExifHeaderReadBytes = 262_144;

    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg",
        ".jpeg",
        ".png",
        ".webp"
    };

    private readonly IExifReader? _exifReader;
    private readonly object _previewLock = new();
    private readonly ConcurrentDictionary<string, SKBitmap> _previewBitmaps = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte[]> _thumbnailPngBytes = new(StringComparer.Ordinal);
    private bool _disposed;

    public SkiaImageLoader(IExifReader? exifReader = null)
    {
        _exifReader = exifReader;
    }

    public bool IsSupportedFilePath(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return false;
        }

        return SupportedExtensions.Contains(Path.GetExtension(filePath));
    }

    public async Task<PhotoAssetMeta> LoadPhotoAssetAsync(
        string filePath,
        string? forcedId = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var fileName = Path.GetFileName(filePath);
        if (!IsSupportedFilePath(filePath))
        {
            throw new NotSupportedException(
                $"非対応形式です: {fileName}（JPEG / PNG / WebP のみ対応。HEIC等は事前にJPEG変換してください）");
        }

        return await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            ExifDateInfo? exifDate = null;
            var ext = Path.GetExtension(filePath);
            if (_exifReader is not null && (ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) || ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase)))
            {
                exifDate = ReadExifDateFromFile(filePath, _exifReader);
            }

            using var fullBitmap = DecodeOrientedBitmapFromFile(filePath);
            if (fullBitmap is null)
            {
                throw new InvalidOperationException($"画像の読み込みに失敗しました: {fileName}");
            }

            var id = string.IsNullOrWhiteSpace(forcedId)
                ? $"photo_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}_{Guid.NewGuid().ToString("N")[..6]}"
                : forcedId;

            var preview = CreateScaledBitmap(fullBitmap, AppConstants.PreviewMaxEdgePx);
            byte[] thumbPng;
            try
            {
                var thumb = CreateScaledBitmap(fullBitmap, ThumbnailMaxEdgePx);
                try
                {
                    using var thumbImage = SKImage.FromBitmap(thumb);
                    using var encoded = thumbImage.Encode(SKEncodedImageFormat.Png, 100);
                    thumbPng = encoded?.ToArray() ?? [];
                }
                finally
                {
                    thumb.Dispose();
                }
            }
            catch
            {
                preview.Dispose();
                throw;
            }

            lock (_previewLock)
            {
                if (_disposed)
                {
                    preview.Dispose();
                    throw new ObjectDisposedException(nameof(SkiaImageLoader));
                }

                if (_previewBitmaps.TryRemove(id, out var oldPreview))
                {
                    oldPreview.Dispose();
                }

                _previewBitmaps[id] = preview;
                _thumbnailPngBytes[id] = thumbPng;
            }

            return new PhotoAssetMeta(
                Id: id,
                Name: fileName,
                NaturalWidth: fullBitmap.Width,
                NaturalHeight: fullBitmap.Height,
                ExifDate: exifDate,
                OriginalFilePath: filePath);
        }, cancellationToken).ConfigureAwait(false);
    }

    public PhotoAssetMeta RegisterInMemoryBitmap(
        string id,
        string name,
        SKBitmap bitmap,
        ExifDateInfo? exifDate = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var preview = CreateScaledBitmap(bitmap, AppConstants.PreviewMaxEdgePx);
        byte[] thumbPng;
        try
        {
            var thumb = CreateScaledBitmap(bitmap, ThumbnailMaxEdgePx);
            try
            {
                using var thumbImage = SKImage.FromBitmap(thumb);
                using var encoded = thumbImage.Encode(SKEncodedImageFormat.Png, 100);
                thumbPng = encoded?.ToArray() ?? [];
            }
            finally
            {
                thumb.Dispose();
            }
        }
        catch
        {
            preview.Dispose();
            throw;
        }

        lock (_previewLock)
        {
            if (_disposed)
            {
                preview.Dispose();
                throw new ObjectDisposedException(nameof(SkiaImageLoader));
            }

            if (_previewBitmaps.TryRemove(id, out var oldPreview))
            {
                oldPreview.Dispose();
            }

            _previewBitmaps[id] = preview;
            _thumbnailPngBytes[id] = thumbPng;
        }

        return new PhotoAssetMeta(
            Id: id,
            Name: name,
            NaturalWidth: bitmap.Width,
            NaturalHeight: bitmap.Height,
            ExifDate: exifDate,
            OriginalFilePath: null);
    }

    public SKBitmap? TryGetPreviewBitmap(string photoId)
    {
        if (string.IsNullOrEmpty(photoId))
        {
            return null;
        }

        return _previewBitmaps.TryGetValue(photoId, out var bitmap) ? bitmap : null;
    }

    public SKBitmap? DecodeFullResolutionBitmap(PhotoAssetMeta asset)
    {
        if (!string.IsNullOrEmpty(asset.OriginalFilePath) && File.Exists(asset.OriginalFilePath))
        {
            return DecodeOrientedBitmapFromFile(asset.OriginalFilePath);
        }

        if (_previewBitmaps.TryGetValue(asset.Id, out var cached))
        {
            return cached.Copy();
        }

        return null;
    }

    public byte[]? GetThumbnailPngBytes(string photoId)
    {
        if (string.IsNullOrEmpty(photoId))
        {
            return null;
        }

        return _thumbnailPngBytes.TryGetValue(photoId, out var bytes) ? bytes : null;
    }

    public byte[]? TryEncodePreviewPngBytes(string photoId)
    {
        if (string.IsNullOrEmpty(photoId))
        {
            return null;
        }

        lock (_previewLock)
        {
            if (_disposed || !_previewBitmaps.TryGetValue(photoId, out var preview))
            {
                return null;
            }

            using var img = SKImage.FromBitmap(preview);
            using var encoded = img.Encode(SKEncodedImageFormat.Png, 100);
            return encoded?.ToArray();
        }
    }

    public void EvictCache(string photoId)
    {
        if (string.IsNullOrEmpty(photoId))
        {
            return;
        }

        lock (_previewLock)
        {
            if (_previewBitmaps.TryRemove(photoId, out var bitmap))
            {
                bitmap.Dispose();
            }

            _thumbnailPngBytes.TryRemove(photoId, out _);
        }
    }

    public void Dispose()
    {
        lock (_previewLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            foreach (var bitmap in _previewBitmaps.Values)
            {
                bitmap.Dispose();
            }

            _previewBitmaps.Clear();
            _thumbnailPngBytes.Clear();
        }
    }

    private static ExifDateInfo? ReadExifDateFromFile(string filePath, IExifReader exifReader)
    {
        try
        {
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var len = (int)Math.Min(ExifHeaderReadBytes, stream.Length);
            if (len <= 0)
            {
                return null;
            }

            var buf = new byte[len];
            var read = stream.Read(buf, 0, len);
            return exifReader.TryReadExifDate(buf.AsSpan(0, read));
        }
        catch
        {
            return null;
        }
    }

    private static SKBitmap? DecodeOrientedBitmapFromFile(string filePath)
    {
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var codec = SKCodec.Create(stream);
        if (codec is null)
        {
            return null;
        }

        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        var raw = new SKBitmap(info);
        var result = codec.GetPixels(info, raw.GetPixels());
        if (result is not SKCodecResult.Success and not SKCodecResult.IncompleteInput)
        {
            raw.Dispose();
            return null;
        }

        var origin = codec.EncodedOrigin;
        if (origin is SKEncodedOrigin.TopLeft or SKEncodedOrigin.Default)
        {
            return raw;
        }

        try
        {
            return ApplyEncodedOrigin(raw, origin);
        }
        finally
        {
            raw.Dispose();
        }
    }

    private static SKBitmap ApplyEncodedOrigin(SKBitmap source, SKEncodedOrigin origin)
    {
        var swap = origin is SKEncodedOrigin.LeftTop
            or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom
            or SKEncodedOrigin.LeftBottom;
        var outW = swap ? source.Height : source.Width;
        var outH = swap ? source.Width : source.Height;
        var outInfo = new SKImageInfo(outW, outH, SKColorType.Bgra8888, SKAlphaType.Premul);
        var rotated = new SKBitmap(outInfo);

        using var canvas = new SKCanvas(rotated);
        canvas.Clear(SKColors.Transparent);

        switch (origin)
        {
            case SKEncodedOrigin.TopRight:
                canvas.Translate(outW, 0);
                canvas.Scale(-1, 1);
                break;
            case SKEncodedOrigin.BottomRight:
                canvas.Translate(outW, outH);
                canvas.RotateDegrees(180);
                break;
            case SKEncodedOrigin.BottomLeft:
                canvas.Translate(0, outH);
                canvas.Scale(1, -1);
                break;
            case SKEncodedOrigin.LeftTop:
                canvas.Translate(outW, 0);
                canvas.RotateDegrees(90);
                canvas.Scale(1, -1);
                canvas.Translate(0, -source.Height);
                break;
            case SKEncodedOrigin.RightTop:
                canvas.Translate(outW, 0);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.RightBottom:
                canvas.Translate(0, outH);
                canvas.RotateDegrees(270);
                canvas.Scale(1, -1);
                canvas.Translate(0, -source.Height);
                break;
            case SKEncodedOrigin.LeftBottom:
                canvas.Translate(0, outH);
                canvas.RotateDegrees(270);
                break;
        }

        canvas.DrawBitmap(source, 0, 0);
        return rotated;
    }

    private static SKBitmap CreateScaledBitmap(SKBitmap source, int maxEdgePx)
    {
        var maxDim = Math.Max(source.Width, source.Height);
        var scale = maxDim > maxEdgePx ? (double)maxEdgePx / maxDim : 1.0;
        var targetW = Math.Max(1, (int)Math.Round(source.Width * scale));
        var targetH = Math.Max(1, (int)Math.Round(source.Height * scale));

        var info = new SKImageInfo(targetW, targetH, SKColorType.Bgra8888, SKAlphaType.Premul);
        var target = new SKBitmap(info);
        if (targetW == source.Width && targetH == source.Height)
        {
            using var canvas = new SKCanvas(target);
            canvas.Clear(SKColors.Transparent);
            canvas.DrawBitmap(source, 0, 0);
            return target;
        }

        using (var canvas = new SKCanvas(target))
        {
            canvas.Clear(SKColors.Transparent);
            using var paint = new SKPaint
            {
                IsAntialias = true,
                FilterQuality = SKFilterQuality.High
            };
            canvas.DrawBitmap(source, new SKRect(0, 0, targetW, targetH), paint);
        }

        return target;
    }
}
