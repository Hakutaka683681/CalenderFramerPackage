using System.IO.Compression;
using System.Text;
using CalenderFramer.Application.Abstractions;
using CalenderFramer.Core.Export;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Infrastructure.Export;

/// <summary>
/// JPG / PNG 単体および ZIP64 一括書き出しを担当するエクスポータ。
/// 一時ファイル (.tmp) へ逐次書込し、完了時に原子的リネームする。
/// </summary>
public sealed class RasterExporter
{
    private readonly ISheetRenderer _renderer;

    public RasterExporter(ISheetRenderer renderer)
    {
        _renderer = renderer;
    }

    public async Task<ExportResult> ExportAsync(
        CalendarState snapshot,
        ExportRequest request,
        IProgress<ExportProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (request.Format == ExportFormat.Pdf)
        {
            throw new ArgumentException("PDF export must use VectorPdfExporter.", nameof(request));
        }

        return await Task.Run(() => ExportCore(snapshot, request, progress, cancellationToken), cancellationToken)
            .ConfigureAwait(false);
    }

    private ExportResult ExportCore(
        CalendarState state,
        ExportRequest request,
        IProgress<ExportProgress>? progress,
        CancellationToken cancellationToken)
    {
        var isPng = request.Format == ExportFormat.Png;
        var fmtLabel = isPng ? "PNG" : "JPG";
        var quality = Math.Clamp(request.JpegQuality, 70, 100);
        var periodTag = ExportFileNaming.GetPeriodFileTag(state.Year, state.StartMonth);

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
            throw new InvalidOperationException("書き出し対象のシートがありません。");
        }

        var isZip = totalCount > 1;
        var anyClamped = false;

        try
        {
            if (!isZip)
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report(new ExportProgress(0, 1, isCoverSingle ? $"表紙{fmtLabel}を生成中..." : $"{fmtLabel}を生成中..."));

                var img = isCoverSingle
                    ? _renderer.RenderCoverToImageBytes(state, request.Format, quality)
                    : _renderer.RenderSheetToImageBytes(targets[0], state, request.Format, quality);
                anyClamped = img.IsClamped;

                cancellationToken.ThrowIfCancellationRequested();
                File.WriteAllBytes(tmpPath, img.Bytes);
                progress?.Report(new ExportProgress(1, 1, "完了"));
            }
            else
            {
                var done = 0;
                using (var fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var archive = new ZipArchive(fs, ZipArchiveMode.Create, leaveOpen: false, entryNameEncoding: Encoding.UTF8))
                {
                    if (includeCover)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        progress?.Report(new ExportProgress(done, totalCount, $"表紙を{fmtLabel}描画中..."));

                        var coverImg = _renderer.RenderCoverToImageBytes(state, request.Format, quality);
                        anyClamped |= coverImg.IsClamped;

                        var entryName = ExportFileNaming.GetZipCoverEntryName(periodTag, state.Mode, request.Format);
                        WriteZipEntry(archive, entryName, coverImg.Bytes);
                        done++;
                    }

                    for (var i = 0; i < targets.Count; i++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        progress?.Report(new ExportProgress(done, totalCount, $"シート {i + 1} / {targets.Count} を{fmtLabel}描画中..."));

                        var sheet = targets[i];
                        var sheetImg = _renderer.RenderSheetToImageBytes(sheet, state, request.Format, quality);
                        anyClamped |= sheetImg.IsClamped;

                        var entryName = ExportFileNaming.GetZipSheetEntryName(periodTag, state.Mode, sheet.SheetIndex, request.Format);
                        WriteZipEntry(archive, entryName, sheetImg.Bytes);
                        done++;
                    }

                    progress?.Report(new ExportProgress(totalCount, totalCount, "ZIPアーカイブを確定中..."));
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(tmpPath, destPath, overwrite: true);
            var size = new FileInfo(destPath).Length;
            return new ExportResult(destPath, totalCount, anyClamped, size, isZip);
        }
        catch
        {
            TryDeleteFile(tmpPath);
            throw;
        }
    }

    private static void WriteZipEntry(ZipArchive archive, string entryName, byte[] data)
    {
        var entry = archive.CreateEntry(entryName, CompressionLevel.NoCompression);
        using var entryStream = entry.Open();
        entryStream.Write(data, 0, data.Length);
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
