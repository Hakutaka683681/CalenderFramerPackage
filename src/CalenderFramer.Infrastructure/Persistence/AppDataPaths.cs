using CalenderFramer.Core.Constants;

namespace CalenderFramer.Infrastructure.Persistence;

/// <summary>
/// 通常モード (%LocalAppData%\CalenderFramer\) とポータブルモード (<AppBaseDir>\data\) の
/// データ保存先パスを解決する。未保存時の起動読込では空フォルダを作成しない。
/// </summary>
public sealed class AppDataPaths
{
    public bool IsPortableMode { get; }
    public string StorageRootPath { get; }
    public string DraftDir { get; }
    public string DraftJsonPath { get; }
    public string DraftBackupJsonPath { get; }
    public string DraftPhotosDir { get; }
    public string TemplatesDir { get; }
    public string TemplatesIndexPath { get; }
    public string AppSettingsJsonPath { get; }

    public AppDataPaths(string? overrideRootDir = null, string? appBaseDir = null)
    {
        if (!string.IsNullOrWhiteSpace(overrideRootDir))
        {
            IsPortableMode = false;
            StorageRootPath = Path.GetFullPath(overrideRootDir);
        }
        else
        {
            var baseDir = string.IsNullOrWhiteSpace(appBaseDir)
                ? AppContext.BaseDirectory
                : Path.GetFullPath(appBaseDir);
            var portableFlag = Path.Combine(baseDir, "portable.flag");
            var portableDataDir = Path.Combine(baseDir, "data");

            if (File.Exists(portableFlag) || Directory.Exists(portableDataDir))
            {
                IsPortableMode = true;
                StorageRootPath = portableDataDir;
            }
            else
            {
                IsPortableMode = false;
                var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                StorageRootPath = string.IsNullOrWhiteSpace(localAppData)
                    ? Path.Combine(baseDir, "data")
                    : Path.Combine(localAppData, AppConstants.AppName);
            }
        }

        DraftDir = Path.Combine(StorageRootPath, "draft");
        DraftJsonPath = Path.Combine(DraftDir, "draft.json");
        DraftBackupJsonPath = Path.Combine(DraftDir, "draft.json.bak");
        DraftPhotosDir = Path.Combine(DraftDir, "photos");
        TemplatesDir = Path.Combine(StorageRootPath, "templates");
        TemplatesIndexPath = Path.Combine(TemplatesDir, "templates.json");
        AppSettingsJsonPath = Path.Combine(StorageRootPath, "app-settings.json");
    }

    public void EnsureStorageRootDirectory()
    {
        Directory.CreateDirectory(StorageRootPath);
    }

    public void EnsureDraftDirectories()
    {
        Directory.CreateDirectory(DraftDir);
        Directory.CreateDirectory(DraftPhotosDir);
    }

    public void EnsureTemplatesDirectory()
    {
        Directory.CreateDirectory(TemplatesDir);
    }
}
