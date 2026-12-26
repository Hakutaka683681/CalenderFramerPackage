using System.Buffers.Binary;
using System.Text;
using CalenderFramer.Application.State;
using CalenderFramer.Core.Layout;
using CalenderFramer.Infrastructure.Imaging;
using FluentAssertions;
using SkiaSharp;
using Xunit;

namespace CalenderFramer.Infrastructure.Tests;

public sealed class ExifDateReaderTests
{
    private readonly ExifDateReader _reader = new();

    private static byte[] BuildJpegWithExif(
        bool littleEndian,
        string? ifd0DateTime = null,
        string? exifOriginal = null,
        string? exifDigitized = null,
        bool truncateApp1Tail = false)
    {
        var tiff = new List<byte>();
        var dataArea = new List<byte>();

        void WriteU16(List<byte> target, ushort val)
        {
            Span<byte> buf = stackalloc byte[2];
            if (littleEndian)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(buf, val);
            }
            else
            {
                BinaryPrimitives.WriteUInt16BigEndian(buf, val);
            }

            target.AddRange(buf.ToArray());
        }

        void WriteU32(List<byte> target, uint val)
        {
            Span<byte> buf = stackalloc byte[4];
            if (littleEndian)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(buf, val);
            }
            else
            {
                BinaryPrimitives.WriteUInt32BigEndian(buf, val);
            }

            target.AddRange(buf.ToArray());
        }

        byte[] ToNullTerminatedAscii(string s) => [.. Encoding.ASCII.GetBytes(s), 0];

        // TIFF Header (8 bytes)
        tiff.AddRange(littleEndian ? [0x49, 0x49] : [0x4D, 0x4D]);
        WriteU16(tiff, 0x002A);
        WriteU32(tiff, 8);

        var hasExifIfd = exifOriginal is not null || exifDigitized is not null;
        var ifd0Count = (ifd0DateTime is not null ? 1 : 0) + (hasExifIfd ? 1 : 0);
        var ifd0Size = 2 + (ifd0Count * 12) + 4;
        var exifIfdCount = (exifOriginal is not null ? 1 : 0) + (exifDigitized is not null ? 1 : 0);
        var exifIfdOffset = 8 + ifd0Size;
        var exifIfdSize = hasExifIfd ? 2 + (exifIfdCount * 12) + 4 : 0;
        var dataStart = 8 + ifd0Size + exifIfdSize;

        // IFD0
        WriteU16(tiff, (ushort)ifd0Count);
        if (ifd0DateTime is not null)
        {
            var bytes = ToNullTerminatedAscii(ifd0DateTime);
            WriteU16(tiff, 0x0132);
            WriteU16(tiff, 2); // ASCII
            WriteU32(tiff, (uint)bytes.Length);
            WriteU32(tiff, (uint)(dataStart + dataArea.Count));
            dataArea.AddRange(bytes);
        }

        if (hasExifIfd)
        {
            WriteU16(tiff, 0x8769);
            WriteU16(tiff, 4); // LONG
            WriteU32(tiff, 1);
            WriteU32(tiff, (uint)exifIfdOffset);
        }

        WriteU32(tiff, 0); // next IFD

        // ExifIFD
        if (hasExifIfd)
        {
            WriteU16(tiff, (ushort)exifIfdCount);
            if (exifOriginal is not null)
            {
                var bytes = ToNullTerminatedAscii(exifOriginal);
                WriteU16(tiff, 0x9003);
                WriteU16(tiff, 2);
                WriteU32(tiff, (uint)bytes.Length);
                WriteU32(tiff, (uint)(dataStart + dataArea.Count));
                dataArea.AddRange(bytes);
            }

            if (exifDigitized is not null)
            {
                var bytes = ToNullTerminatedAscii(exifDigitized);
                WriteU16(tiff, 0x9004);
                WriteU16(tiff, 2);
                WriteU32(tiff, (uint)bytes.Length);
                WriteU32(tiff, (uint)(dataStart + dataArea.Count));
                dataArea.AddRange(bytes);
            }

            WriteU32(tiff, 0);
        }

        tiff.AddRange(dataArea);

        var segLen = 2 + 6 + tiff.Count + (truncateApp1Tail ? 500 : 0);
        var jpeg = new List<byte>
        {
            0xFF, 0xD8,
            0xFF, 0xE1,
            (byte)((segLen >> 8) & 0xFF),
            (byte)(segLen & 0xFF),
            0x45, 0x78, 0x69, 0x66, 0x00, 0x00 // "Exif\0\0"
        };
        jpeg.AddRange(tiff);
        if (!truncateApp1Tail)
        {
            jpeg.AddRange([0xFF, 0xD9]);
        }

        return jpeg.ToArray();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TryReadExifDate_ReadsBothEndians_AndRespectsTagPriority(bool littleEndian)
    {
        var jpeg = BuildJpegWithExif(
            littleEndian,
            ifd0DateTime: "2026:01:05 09:00:00",
            exifOriginal: "2027:03:15 12:34:56",
            exifDigitized: "2026:11:20 08:00:00");

        var info = _reader.TryReadExifDate(jpeg);
        info.Should().NotBeNull();
        info!.Year.Should().Be(2027);
        info.Month.Should().Be(3);
        info.Day.Should().Be(15);
        info.DateStr.Should().Be("2027.03.15");

        // Original 無し → Digitized 優先
        var jpegNoOrig = BuildJpegWithExif(
            littleEndian,
            ifd0DateTime: "2026:01:05 09:00:00",
            exifDigitized: "2026:11:20 08:00:00");
        var infoDig = _reader.TryReadExifDate(jpegNoOrig);
        infoDig.Should().NotBeNull();
        infoDig!.DateStr.Should().Be("2026.11.20");

        // ExifIFD 無し → IFD0 DateTime フォールバック
        var jpegOnlyDt = BuildJpegWithExif(littleEndian, ifd0DateTime: "2025:08:09 10:11:12");
        var infoDt = _reader.TryReadExifDate(jpegOnlyDt);
        infoDt.Should().NotBeNull();
        infoDt!.DateStr.Should().Be("2025.08.09");
    }

    [Fact]
    public void TryReadExifDate_PartialApp1AtBoundary_StillParsesSafely()
    {
        var truncated = BuildJpegWithExif(
            littleEndian: true,
            exifOriginal: "2027:05:22 14:00:00",
            truncateApp1Tail: true);

        var info = _reader.TryReadExifDate(truncated);
        info.Should().NotBeNull();
        info!.DateStr.Should().Be("2027.05.22");
    }

    [Theory]
    [InlineData("2026:02:31 12:00:00")]
    [InlineData("2025:02:29 12:00:00")]
    [InlineData("2026:04:31 12:00:00")]
    [InlineData("1969:12:31 12:00:00")]
    [InlineData("2100:01:01 12:00:00")]
    [InlineData("not-a-date")]
    public void TryReadExifDate_RejectsInvalidCalendarDatesAndOutOfRangeYears(string badDate)
    {
        var jpeg = BuildJpegWithExif(littleEndian: true, exifOriginal: badDate);
        _reader.TryReadExifDate(jpeg).Should().BeNull();
    }

    [Fact]
    public void TryReadExifDate_AllowsLeapDay_AndReturnsNullForCorruptOrNonJpeg()
    {
        var leap = BuildJpegWithExif(littleEndian: true, exifOriginal: "2024:02:29 18:00:00");
        _reader.TryReadExifDate(leap)!.DateStr.Should().Be("2024.02.29");

        _reader.TryReadExifDate([]).Should().BeNull();
        _reader.TryReadExifDate([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0, 0, 0, 0, 0]).Should().BeNull();
        _reader.TryReadExifDate([0xFF, 0xD8, 0xFF, 0xE1, 0x00, 0x10, 0x45, 0x78, 0x69, 0x66, 0, 0, 0, 0, 0, 0]).Should().BeNull();
    }

    [Fact]
    public async Task SkiaImageLoader_WithExifDateReader_IntegratesWithAutoAssignAndCaption()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"cf_exif_test_{Guid.NewGuid():N}.jpg");
        try
        {
            using var bmp = new SKBitmap(320, 240);
            using (var canvas = new SKCanvas(bmp))
            {
                canvas.Clear(SKColors.CornflowerBlue);
            }

            using var img = SKImage.FromBitmap(bmp);
            using var encoded = img.Encode(SKEncodedImageFormat.Jpeg, 90);
            var rawJpeg = encoded.ToArray();

            // APP1 Exif セグメントを SOI 直後へ挿入
            var exifJpeg = BuildJpegWithExif(littleEndian: true, exifOriginal: "2027:06:18 11:22:33");
            var app1Slice = exifJpeg.AsSpan(2, exifJpeg.Length - 4).ToArray();
            var combined = new byte[2 + app1Slice.Length + (rawJpeg.Length - 2)];
            combined[0] = 0xFF;
            combined[1] = 0xD8;
            Buffer.BlockCopy(app1Slice, 0, combined, 2, app1Slice.Length);
            Buffer.BlockCopy(rawJpeg, 2, combined, 2 + app1Slice.Length, rawJpeg.Length - 2);
            await File.WriteAllBytesAsync(tempPath, combined);

            using var loader = new SkiaImageLoader(_reader);
            var asset = await loader.LoadPhotoAssetAsync(tempPath);
            asset.ExifDate.Should().NotBeNull();
            asset.ExifDate!.Month.Should().Be(6);
            asset.ExifDate.DateStr.Should().Be("2027.06.18");

            using var store = new CalendarStore();
            store.AddPhotoAssets([asset], autoAssignEmpty: false);
            var res = store.AutoAssignByExifMonth();
            res.Assigned.Should().Be(1);
            store.State.Sheets[5].Slots[0].PhotoId.Should().Be(asset.Id);

            store.UpdateLayout(static l =>
            {
                l.ShowPhotoCaption = true;
                l.AutoCaptionFromExif = true;
            });
            LayoutEngine.ResolveSheetCaption(store.State.Sheets[5], store.State).Should().Be("2027.06.18");
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }
}
