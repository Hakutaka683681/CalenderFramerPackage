using CalenderFramer.Core.Models;

namespace CalenderFramer.Application.Abstractions;

/// <summary>
/// ローカル画像の検証・EXIF 補正付き読込・サムネイル取得・キャッシュ解放の契約。
/// </summary>
public interface IImageLoader
{
    bool IsSupportedFilePath(string filePath);

    Task<PhotoAssetMeta> LoadPhotoAssetAsync(
        string filePath,
        string? forcedId = null,
        CancellationToken cancellationToken = default);

    byte[]? GetThumbnailPngBytes(string photoId);

    /// <summary>
    /// スレッドセーフにプレビュー画像を PNG バイト列へエンコードして返す（キャッシュ未保持時は null）。
    /// </summary>
    byte[]? TryEncodePreviewPngBytes(string photoId);

    void EvictCache(string photoId);
}
