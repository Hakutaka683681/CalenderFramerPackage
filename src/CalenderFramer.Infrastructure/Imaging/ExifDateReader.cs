using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;
using CalenderFramer.Application.Abstractions;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Infrastructure.Imaging;

/// <summary>
/// JPEG 先頭バイト列（最大 256 KB）から APP1 EXIF 撮影日時を安全抽出するリーダー。
/// 優先順位: ExifIFD.DateTimeOriginal(0x9003) → ExifIFD.DateTimeDigitized(0x9004)
/// → IFD0.DateTimeOriginal → IFD0.DateTimeDigitized → IFD0.DateTime(0x0132) → ExifIFD.DateTime
/// </summary>
public sealed partial class ExifDateReader : IExifReader
{
    public ExifDateInfo? TryReadExifDate(ReadOnlySpan<byte> jpegHeaderBytes)
    {
        try
        {
            if (jpegHeaderBytes.Length < 16 || jpegHeaderBytes[0] != 0xFF || jpegHeaderBytes[1] != 0xD8)
            {
                return null;
            }

            var pos = 2;
            while (pos + 4 <= jpegHeaderBytes.Length)
            {
                if (jpegHeaderBytes[pos] != 0xFF)
                {
                    pos++;
                    continue;
                }

                var marker = jpegHeaderBytes[pos + 1];
                if (marker is 0xD9 or 0xDA)
                {
                    break;
                }

                if (marker == 0xFF)
                {
                    pos++;
                    continue;
                }

                if (marker == 0x01 || marker is >= 0xD0 and <= 0xD7)
                {
                    pos += 2;
                    continue;
                }

                if (pos + 4 > jpegHeaderBytes.Length)
                {
                    break;
                }

                var segLen = BinaryPrimitives.ReadUInt16BigEndian(jpegHeaderBytes.Slice(pos + 2, 2));
                if (segLen < 2)
                {
                    break;
                }

                // APP1 (0xFFE1) かつ "Exif\0\0"（境界で切れた部分 APP1 も tiffEnd クランプで安全解析）
                if (marker == 0xE1 && segLen >= 16 && pos + 16 <= jpegHeaderBytes.Length)
                {
                    if (jpegHeaderBytes[pos + 4] == 0x45 && // E
                        jpegHeaderBytes[pos + 5] == 0x78 && // x
                        jpegHeaderBytes[pos + 6] == 0x69 && // i
                        jpegHeaderBytes[pos + 7] == 0x66 && // f
                        jpegHeaderBytes[pos + 8] == 0x00 &&
                        jpegHeaderBytes[pos + 9] == 0x00)
                    {
                        var tiffStart = pos + 10;
                        var tiffEnd = Math.Min(jpegHeaderBytes.Length, pos + 2 + segLen);
                        var parsed = ParseTiffDate(jpegHeaderBytes, tiffStart, tiffEnd);
                        if (parsed is not null)
                        {
                            return parsed;
                        }
                    }
                }

                pos += 2 + segLen;
            }

            return null;
        }
        catch
        {
            return null;
        }
    }

    private static ExifDateInfo? ParseTiffDate(ReadOnlySpan<byte> bytes, int tiffStart, int tiffEnd)
    {
        if (tiffStart + 8 > tiffEnd)
        {
            return null;
        }

        var b0 = bytes[tiffStart];
        var b1 = bytes[tiffStart + 1];
        bool littleEndian;
        if (b0 == 0x49 && b1 == 0x49)
        {
            littleEndian = true; // "II"
        }
        else if (b0 == 0x4D && b1 == 0x4D)
        {
            littleEndian = false; // "MM"
        }
        else
        {
            return null;
        }

        if (ReadUInt16(bytes, tiffStart + 2, littleEndian) != 0x002A)
        {
            return null;
        }

        var ifd0Rel = ReadUInt32(bytes, tiffStart + 4, littleEndian);
        if (ifd0Rel > (uint)(tiffEnd - tiffStart))
        {
            return null;
        }

        var ifd0 = ReadIfd(bytes, tiffStart, tiffEnd, tiffStart + (int)ifd0Rel, littleEndian);
        IfdDateTags exifIfd = default;
        if (ifd0.ExifIfdRel > 0 && ifd0.ExifIfdRel <= (uint)(tiffEnd - tiffStart))
        {
            exifIfd = ReadIfd(bytes, tiffStart, tiffEnd, tiffStart + (int)ifd0.ExifIfdRel, littleEndian);
        }

        return ParseDateString(exifIfd.DateOriginal)
            ?? ParseDateString(exifIfd.DateDigitized)
            ?? ParseDateString(ifd0.DateOriginal)
            ?? ParseDateString(ifd0.DateDigitized)
            ?? ParseDateString(ifd0.DateTime)
            ?? ParseDateString(exifIfd.DateTime);
    }

    private static IfdDateTags ReadIfd(
        ReadOnlySpan<byte> bytes,
        int tiffStart,
        int tiffEnd,
        int absOffset,
        bool littleEndian)
    {
        IfdDateTags map = default;
        if (absOffset < tiffStart || absOffset + 2 > tiffEnd)
        {
            return map;
        }

        var entryCount = ReadUInt16(bytes, absOffset, littleEndian);
        var ePos = absOffset + 2;
        for (var i = 0; i < entryCount; i++, ePos += 12)
        {
            if (ePos + 12 > tiffEnd)
            {
                break;
            }

            var tag = ReadUInt16(bytes, ePos, littleEndian);
            var type = ReadUInt16(bytes, ePos + 2, littleEndian);
            var count = ReadUInt32(bytes, ePos + 4, littleEndian);

            if (tag == 0x8769)
            {
                map.ExifIfdRel = ReadUInt32(bytes, ePos + 8, littleEndian);
                continue;
            }

            if (type != 2 || count < 10)
            {
                continue;
            }

            long valOffset;
            if (count <= 4)
            {
                valOffset = ePos + 8;
            }
            else
            {
                var rel = ReadUInt32(bytes, ePos + 8, littleEndian);
                valOffset = tiffStart + (long)rel;
            }

            if (valOffset < 0 || valOffset > tiffEnd || count > (uint)(tiffEnd - valOffset))
            {
                continue;
            }

            var str = ReadAscii(bytes, (int)valOffset, (int)count, tiffEnd);
            switch (tag)
            {
                case 0x9003:
                    map.DateOriginal = str;
                    break;
                case 0x9004:
                    map.DateDigitized = str;
                    break;
                case 0x0132:
                    map.DateTime = str;
                    break;
            }
        }

        return map;
    }

    private static string ReadAscii(ReadOnlySpan<byte> bytes, int start, int count, int maxEnd)
    {
        if (start < 0 || count <= 0 || start + count > maxEnd)
        {
            return string.Empty;
        }

        var slice = bytes.Slice(start, count);
        var nullIdx = slice.IndexOf((byte)0);
        if (nullIdx >= 0)
        {
            slice = slice[..nullIdx];
        }

        return Encoding.ASCII.GetString(slice).Trim();
    }

    private static ExifDateInfo? ParseDateString(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return null;
        }

        var match = ExifDateRegex().Match(raw);
        if (!match.Success)
        {
            return null;
        }

        if (!int.TryParse(match.Groups[1].Value, out var year) ||
            !int.TryParse(match.Groups[2].Value, out var month) ||
            !int.TryParse(match.Groups[3].Value, out var day))
        {
            return null;
        }

        if (year < AppConstants.ExifYearMin || year > AppConstants.ExifYearMax ||
            month < 1 || month > 12 ||
            day < 1 || day > 31)
        {
            return null;
        }

        if (day > DateTime.DaysInMonth(year, month))
        {
            return null;
        }

        var date = new DateOnly(year, month, day);
        return new ExifDateInfo(
            Year: date.Year,
            Month: date.Month,
            Day: date.Day,
            DateStr: $"{date.Year:D4}.{date.Month:D2}.{date.Day:D2}",
            Raw: raw);
    }

    private static ushort ReadUInt16(ReadOnlySpan<byte> bytes, int offset, bool littleEndian) =>
        littleEndian
            ? BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(offset, 2))
            : BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(offset, 2));

    private static uint ReadUInt32(ReadOnlySpan<byte> bytes, int offset, bool littleEndian) =>
        littleEndian
            ? BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(offset, 4))
            : BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(offset, 4));

    private struct IfdDateTags
    {
        public string? DateOriginal;
        public string? DateDigitized;
        public string? DateTime;
        public uint ExifIfdRel;
    }

    [GeneratedRegex(@"^(\d{4})[:\-/.](\d{2})[:\-/.](\d{2})", RegexOptions.CultureInvariant)]
    private static partial Regex ExifDateRegex();
}
