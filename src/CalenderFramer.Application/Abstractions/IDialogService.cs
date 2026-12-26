using CalenderFramer.Core.Models;

namespace CalenderFramer.Application.Abstractions;

public interface IDialogService
{
    Task<IReadOnlyList<string>> PickPhotoFilesAsync();

    Task<string?> PickSaveExportFileAsync(string suggestedFileName, ExportFormat format, bool isZipArchive);
}
