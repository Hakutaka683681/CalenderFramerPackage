using CalenderFramer.Application.Abstractions;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Infrastructure.Rendering;
using SkiaSharp;

namespace CalenderFramer.Infrastructure.Export;

/// <summary>
/// SKDocument.CreatePdf を用いたベクター文字/罫線＋高 DPI 写真スロット PDF エクスポータ。
/// 印刷ガイドは絶対に出力しない。
/// </summary>
public sealed class VectorPdfExporter
{
    private readonly SkiaSheetRenderer _renderer;

    public VectorPdfExporter(SkiaSheetRenderer renderer)
    {
        _renderer = renderer;
    }

    public async Task<ExportResult> ExportAsync(
        CalendarState snapshot,
        ExportRequest request,
        IProgress<ExportProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return await Task.Run(() => ExportCore(snapshot, request, progress, cancellationToken), cancellationToken)
            .ConfigureAwait(false);
    }

    private ExportResult ExportCore(
        CalendarState state,
        ExportRequest request,
        IProgress<ExportProgress>? progress,
        CancellationToken cancellationToken)
    {
        var cfg = state.Canvas;
        var destPath = request.DestinationFilePath;
        EnsureParentDirectory(destPath);
        var tmpPath = $"{destPath}.{Guid.NewGuid():N}.tmp";

        var isCoverSingle = request.Scope == ExportScope.Single && state.Cover.Enabled && request.IsEditingCover;
        IReadOnlyList<CalendarSheet> targets;
        if (isCoverSingle || state.Sheets.Count == 0)
        {
            targets = [];
        }
        else if (request.Scope == ExportScope.Single)
        {
            var idx = Math.Clamp(request.SelectedSheetIndex, 0, state.Sheets.Count - 1);
            targets = [state.Sheets[idx]];
        }
        else
        {
            targets = state.Sheets;
        }

        var includeCover = isCoverSingle || (request.Scope == ExportScope.All && state.Cover.Enabled);
        var totalCount = targets.Count + (includeCover ? 1 : 0);
        if (totalCount == 0)
        {
            throw new InvalidOperationException("書き出し対象のページがありません。");
        }

        var safe = Units.GetSafeCanvasSize(cfg.WidthMm, cfg.HeightMm, cfg.Dpi);
        var widthPt = (float)Units.MmToPt(cfg.WidthMm);
        var heightPt = (float)Units.MmToPt(cfg.HeightMm);
        var ptPerMm = (float)(Units.PtPerInch / Units.MmPerInch);
        var renderOptions = SheetRenderOptions.CreatePdfExport(cfg.Dpi);

        var metadata = new SKDocumentPdfMetadata
        {
            Title = $"CalenderFramer {state.Year}",
            Author = AppConstants.AppName,
            Creator = $"{AppConstants.AppName} Desktop v{AppConstants.AppVersion}",
            Producer = $"{AppConstants.AppName} Desktop",
            Creation = DateTime.Now,
            Modified = DateTime.Now,
            RasterDpi = Math.Max(72f, cfg.Dpi),
            EncodingQuality = 94
        };

        try
        {
            progress?.Report(new ExportProgress(0, totalCount, "PDF エンジンを準備中..."));
            var done = 0;

            using (var fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var document = SKDocument.CreatePdf(fs, metadata)
                ?? throw new InvalidOperationException("PDF ドキュメントの生成に失敗しました。"))
            {
                var aborted = false;
                try
                {
                    if (includeCover)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        progress?.Report(new ExportProgress(done, totalCount, "PDF 構築中: 表紙..."));

                        var canvas = document.BeginPage(widthPt, heightPt);
                        _renderer.RenderCoverToCanvas(canvas, state, ptPerMm, renderOptions);
                        document.EndPage();
                        done++;
                    }

                    for (var i = 0; i < targets.Count; i++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        progress?.Report(new ExportProgress(done, totalCount, $"PDF 構築中: シート {i + 1} / {targets.Count}..."));

                        var canvas = document.BeginPage(widthPt, heightPt);
                        _renderer.RenderSheetToCanvas(canvas, targets[i], state, ptPerMm, renderOptions);
                        document.EndPage();
                        done++;
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    progress?.Report(new ExportProgress(totalCount, totalCount, "PDF ファイルを保存中..."));
                    document.Close();
                }
                catch
                {
                    aborted = true;
                    document.Abort();
                    throw;
                }

                if (aborted)
                {
                    throw new OperationCanceledException(cancellationToken);
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(tmpPath, destPath, overwrite: true);
            var size = new FileInfo(destPath).Length;
            return new ExportResult(destPath, totalCount, safe.IsClamped, size, IsZipArchive: false);
        }
        catch
        {
            TryDeleteFile(tmpPath);
            throw;
        }
    }

    private static void EnsureParentDirectory(string filePath)
    {
        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceWarning($"Failed to delete temp file '{path}': {ex.Message}");
        }
    }
}
