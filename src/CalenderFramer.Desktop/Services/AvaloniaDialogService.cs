using Avalonia.Controls;
using Avalonia.Platform.Storage;
using CalenderFramer.Application.Abstractions;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Desktop.Services;

public sealed class AvaloniaDialogService : IDialogService
{
    public Window? OwnerWindow { get; set; }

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

    public async Task<string?> PickSaveExportFileAsync(
        string suggestedFileName,
        ExportFormat format,
        bool isZipArchive)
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

        var file = await OwnerWindow.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedFileName,
            DefaultExtension = ext,
            ShowOverwritePrompt = true,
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
}
