namespace CalenderFramer.Core.Models;

/// <summary>
/// デスクトップ固有のアプリ環境設定および前回終了時の UI 状態（PKG-01 / PKG-05 / PKG-17）。
/// </summary>
public sealed class AppSettings
{
    public StartupRestoreMode RestoreMode { get; set; } = StartupRestoreMode.AutoRestore;
    public bool BackupPhotosToCache { get; set; } = true;
    public ExportFormat LastExportFormat { get; set; } = ExportFormat.Pdf;
    public int LastJpegQuality { get; set; } = 92;
    public string LastExportDirectory { get; set; } = string.Empty;
    public double? WindowWidth { get; set; }
    public double? WindowHeight { get; set; }
    public int? WindowX { get; set; }
    public int? WindowY { get; set; }
    public bool WindowMaximized { get; set; }
    public InspectorTab LastActiveTab { get; set; } = InspectorTab.Canvas;
    public bool LastShowPrintGuides { get; set; }
    public double LastSafeMarginMm { get; set; } = 3.0;

    public AppSettings Clone() => new()
    {
        RestoreMode = RestoreMode,
        BackupPhotosToCache = BackupPhotosToCache,
        LastExportFormat = LastExportFormat,
        LastJpegQuality = Math.Clamp(LastJpegQuality, 70, 100),
        LastExportDirectory = LastExportDirectory ?? string.Empty,
        WindowWidth = WindowWidth,
        WindowHeight = WindowHeight,
        WindowX = WindowX,
        WindowY = WindowY,
        WindowMaximized = WindowMaximized,
        LastActiveTab = LastActiveTab,
        LastShowPrintGuides = LastShowPrintGuides,
        LastSafeMarginMm = double.IsFinite(LastSafeMarginMm) ? Math.Clamp(LastSafeMarginMm, 1.0, 15.0) : 3.0
    };
}
