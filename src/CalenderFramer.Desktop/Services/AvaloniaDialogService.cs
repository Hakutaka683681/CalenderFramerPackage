using Avalonia.Controls;
using Avalonia.Platform.Storage;
using CalenderFramer.Application.Abstractions;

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
}
