using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using CalenderFramer.Application.Abstractions;
using CalenderFramer.Core.Models;
using CalenderFramer.Desktop.ViewModels.Modals;

namespace CalenderFramer.Desktop.Services;

public sealed class AvaloniaDialogService : IDialogService
{
    public Window? OwnerWindow { get; set; }
    public ConfirmDialogViewModel ConfirmDialog { get; } = new();

    public async Task<IReadOnlyList<string>> PickPhotoFilesAsync()
    {
        if (OwnerWindow is null)
        {
            return [];
        }

        var files = await OwnerWindow.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "カレンダーに追加する写真を選択",
            AllowMultiple = true,
            FileTypeFilter =
            [
                new FilePickerFileType("画像ファイル (JPEG / PNG / WebP)")
                {
                    Patterns = ["*.jpg", "*.jpeg", "*.png", "*.webp"]
                },
                FilePickerFileTypes.All
            ]
        });

        var paths = new List<string>(files.Count);
        foreach (var file in files)
        {
            var local = file.TryGetLocalPath();
            if (!string.IsNullOrWhiteSpace(local))
            {
                paths.Add(local);
            }
        }

        return paths;
    }

    public async Task<string?> PickSinglePhotoFileAsync(string? title = null)
    {
        if (OwnerWindow is null)
        {
            return null;
        }

        var files = await OwnerWindow.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = string.IsNullOrWhiteSpace(title) ? "写真ファイルを選択" : title,
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("画像ファイル (JPEG / PNG / WebP)")
                {
                    Patterns = ["*.jpg", "*.jpeg", "*.png", "*.webp"]
                },
                FilePickerFileTypes.All
            ]
        });

        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public async Task<string?> PickSaveExportFileAsync(
        string suggestedFileName,
        ExportFormat format,
        bool isZipArchive,
        string? initialDirectory = null)
    {
        if (OwnerWindow is null)
        {
            return null;
        }

        var (title, ext, filterLabel, patterns) = isZipArchive
            ? ("一括書き出し ZIP ファイルの保存先を選択", "zip", "ZIP アーカイブ (*.zip)", new[] { "*.zip" })
            : format switch
            {
                ExportFormat.Png => ("PNG 画像の保存先を選択", "png", "PNG 画像 (*.png)", new[] { "*.png" }),
                ExportFormat.Jpg => ("JPG 画像の保存先を選択", "jpg", "JPEG 画像 (*.jpg)", new[] { "*.jpg", "*.jpeg" }),
                _ => ("PDF ファイルの保存先を選択", "pdf", "PDF ドキュメント (*.pdf)", new[] { "*.pdf" })
            };

        IStorageFolder? startFolder = null;
        if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
        {
            try
            {
                startFolder = await OwnerWindow.StorageProvider.TryGetFolderFromPathAsync(initialDirectory);
            }
            catch (Exception ex)
            {
                Trace.TraceWarning($"TryGetFolderFromPathAsync failed for '{initialDirectory}': {ex.Message}");
            }
        }

        var file = await OwnerWindow.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedFileName,
            DefaultExtension = ext,
            ShowOverwritePrompt = true,
            SuggestedStartLocation = startFolder,
            FileTypeChoices =
            [
                new FilePickerFileType(filterLabel) { Patterns = patterns }
            ]
        });

        return file?.TryGetLocalPath();
    }

    public async Task<string?> PickSaveSettingsJsonFileAsync(string suggestedFileName)
    {
        if (OwnerWindow is null)
        {
            return null;
        }

        var file = await OwnerWindow.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "設定 JSON ファイルの保存先を選択",
            SuggestedFileName = suggestedFileName,
            DefaultExtension = "json",
            ShowOverwritePrompt = true,
            FileTypeChoices =
            [
                new FilePickerFileType("JSON 設定ファイル (*.json)") { Patterns = ["*.json"] }
            ]
        });

        return file?.TryGetLocalPath();
    }

    public async Task<string?> PickOpenSettingsJsonFileAsync()
    {
        if (OwnerWindow is null)
        {
            return null;
        }

        var files = await OwnerWindow.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "読み込む設定 JSON ファイルを選択",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("JSON 設定ファイル (*.json)") { Patterns = ["*.json"] },
                FilePickerFileTypes.All
            ]
        });

        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public Task<bool> ConfirmAsync(string title, string message, string confirmLabel = "実行", bool isDanger = false) =>
        ConfirmDialog.ShowAsync(title, message, confirmLabel, isDanger);

    public void RevealFileInExplorer(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }

        try
        {
            if (OperatingSystem.IsWindows())
            {
                if (File.Exists(filePath))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{filePath}\"") { UseShellExecute = true });
                }
                else
                {
                    var dir = Path.GetDirectoryName(filePath);
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    {
                        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Trace.TraceWarning($"RevealFileInExplorer failed for '{filePath}': {ex.Message}");
        }
    }
}
