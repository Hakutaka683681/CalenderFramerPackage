using System.Runtime.InteropServices;
using Docnet.Core;
using Docnet.Core.Models;
using SkiaSharp;

namespace CalenderFramer.Infrastructure.Tests;

/// <summary>
/// Docnet.Core のプロセス共有シングルトンを排他制御して PDF ページをラスタ化する共有テストヘルパー。
/// DocLib.Instance は絶対に Dispose しない。
/// </summary>
internal static class DocnetTestHelper
{
    private static readonly object SyncLock = new();

    public static SKBitmap RenderPdfPage(string pdfPath, int pageIndex, double dpi = 120.0)
    {
        var bytes = File.ReadAllBytes(pdfPath);
        var scale = dpi / 72.0;
        lock (SyncLock)
        {
            using var docReader = DocLib.Instance.GetDocReader(bytes, new PageDimensions(scale));
            using var pageReader = docReader.GetPageReader(pageIndex);
            var w = pageReader.GetPageWidth();
            var h = pageReader.GetPageHeight();
            var raw = pageReader.GetImage();
            var bmp = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
            var ptr = bmp.GetPixels();
            Marshal.Copy(raw, 0, ptr, Math.Min(raw.Length, bmp.ByteCount));
            return bmp;
        }
    }

    public static void SavePng(SKBitmap bmp, string filePath)
    {
        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        using var im = SKImage.FromBitmap(bmp);
        using var data = im.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(filePath, data.ToArray());
    }
}
