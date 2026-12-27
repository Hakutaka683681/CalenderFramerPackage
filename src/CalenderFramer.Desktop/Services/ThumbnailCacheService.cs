using Avalonia.Media.Imaging;
using CalenderFramer.Application.Abstractions;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Desktop.Services;

/// <summary>
/// PhotoPoolViewModel / SheetListViewModel 間で共有するサムネイル Bitmap キャッシュ（IDisposable）。
/// パージ済み写真の Bitmap を確実に Dispose する。
/// </summary>
public sealed class ThumbnailCacheService : IDisposable
{
    private readonly IImageLoader _imageLoader;
    private readonly Dictionary<string, Bitmap> _bitmaps = new(StringComparer.Ordinal);
    private bool _disposed;

    public ThumbnailCacheService(IImageLoader imageLoader)
    {
        _imageLoader = imageLoader;
    }

    public Bitmap? GetOrLoad(string photoId)
    {
        if (_disposed || string.IsNullOrEmpty(photoId))
        {
            return null;
        }

        if (_bitmaps.TryGetValue(photoId, out var existing))
        {
            return existing;
        }

        var bytes = _imageLoader.GetThumbnailPngBytes(photoId);
        if (bytes is null || bytes.Length == 0)
        {
            return null;
        }

        using var ms = new MemoryStream(bytes);
        var bmp = new Bitmap(ms);
        _bitmaps[photoId] = bmp;
        return bmp;
    }

    public void PruneEvicted(CalendarState state)
    {
        if (_disposed)
        {
            return;
        }

        List<string>? toRemove = null;
        foreach (var (id, bmp) in _bitmaps)
        {
            if (!state.PhotoAssets.ContainsKey(id) && _imageLoader.GetThumbnailPngBytes(id) is null)
            {
                bmp.Dispose();
                toRemove ??= [];
                toRemove.Add(id);
            }
        }

        if (toRemove is not null)
        {
            foreach (var id in toRemove)
            {
                _bitmaps.Remove(id);
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (var bmp in _bitmaps.Values)
        {
            bmp.Dispose();
        }

        _bitmaps.Clear();
    }
}
