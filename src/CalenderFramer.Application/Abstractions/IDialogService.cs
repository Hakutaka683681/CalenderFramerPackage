using CalenderFramer.Core.Models;

namespace CalenderFramer.Application.Abstractions;

public interface IDialogService
{
    Task<IReadOnlyList<string>> PickPhotoFilesAsync();

    Task<string?> PickSinglePhotoFileAsync(string? title = null);

    Task<string?> PickSaveExportFileAsync(
        string suggestedFileName,
        ExportFormat format,
        bool isZipArchive,
        string? initialDirectory = null);

    Task<string?> PickSaveSettingsJsonFileAsync(string suggestedFileName);

    Task<string?> PickOpenSettingsJsonFileAsync();

    Task<bool> ConfirmAsync(string title, string message, string confirmLabel = "実行", bool isDanger = false);

    void RevealFileInExplorer(string filePath);
}
