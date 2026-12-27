using Avalonia.Input;
using Avalonia.Platform.Storage;

namespace CalenderFramer.Desktop.Controls;

/// <summary>
/// ドラッグ＆ドロップで受け取った IDataTransfer からローカルファイルパスを安全抽出する共通ヘルパー。
/// </summary>
internal static class DragDropPathHelper
{
    public static List<string> ExtractLocalFilePaths(IDataTransfer dataTransfer)
    {
        var paths = new List<string>();
        if (!dataTransfer.Contains(DataFormat.File))
        {
            return paths;
        }

        foreach (var item in dataTransfer.Items)
        {
            var storageItem = item.TryGetRaw(DataFormat.File) as IStorageItem;
            var local = storageItem?.TryGetLocalPath();
            if (!string.IsNullOrWhiteSpace(local))
            {
                paths.Add(local);
            }
        }

        return paths;
    }
}
