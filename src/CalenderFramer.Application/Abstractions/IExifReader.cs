using CalenderFramer.Core.Models;

namespace CalenderFramer.Application.Abstractions;

/// <summary>
/// JPEG 先頭バイト列から EXIF 撮影日時を抽出する契約（v0.7 ExifDateReader で実装）。
/// </summary>
public interface IExifReader
{
    ExifDateInfo? TryReadExifDate(ReadOnlySpan<byte> jpegHeaderBytes);
}
