using CalenderFramer.Application.Abstractions;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Infrastructure.Export;

/// <summary>
/// 書き出し要求を PDF / Raster エクスポータへ振り分けるコーディネータ。
/// 呼び出し元スレッドで状態スナップショットを複製し、バックグラウンド処理をスレッド安全化する。
/// </summary>
public sealed class ExportCoordinator : IExportService
{
    private readonly VectorPdfExporter _pdfExporter;
    private readonly RasterExporter _rasterExporter;

    public ExportCoordinator(VectorPdfExporter pdfExporter, RasterExporter rasterExporter)
    {
        _pdfExporter = pdfExporter;
        _rasterExporter = rasterExporter;
    }

    public Task<ExportResult> ExportAsync(
        CalendarState state,
        ExportRequest request,
        IProgress<ExportProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var snapshot = state.CloneForExport();
        return request.Format == ExportFormat.Pdf
            ? _pdfExporter.ExportAsync(snapshot, request, progress, cancellationToken)
            : _rasterExporter.ExportAsync(snapshot, request, progress, cancellationToken);
    }
}
