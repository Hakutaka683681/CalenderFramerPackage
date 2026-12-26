using CalenderFramer.Core.Models;

namespace CalenderFramer.Application.Abstractions;

public interface IExportService
{
    Task<ExportResult> ExportAsync(
        CalendarState state,
        ExportRequest request,
        IProgress<ExportProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
