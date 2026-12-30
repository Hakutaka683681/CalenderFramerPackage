using Avalonia.Media;
using CalenderFramer.Application.Abstractions;
using CalenderFramer.Application.Services;
using CalenderFramer.Application.State;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Export;
using CalenderFramer.Core.Models;
using CalenderFramer.Core.Quality;
using CalenderFramer.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels.Modals;

public sealed partial class ExportModalViewModel : ObservableObject
{
    private static readonly IBrush OkBg = new SolidColorBrush(Color.Parse("#2922C55E"));
    private static readonly IBrush OkBorder = new SolidColorBrush(Color.Parse("#5922C55E"));
    private static readonly IBrush OkFg = new SolidColorBrush(Color.Parse("#86EFAC"));

    private static readonly IBrush WarnBg = new SolidColorBrush(Color.Parse("#29F59E0B"));
    private static readonly IBrush WarnBorder = new SolidColorBrush(Color.Parse("#73F59E0B"));
    private static readonly IBrush WarnFg = new SolidColorBrush(Color.Parse("#FCD34D"));

    private static readonly IBrush DangerBg = new SolidColorBrush(Color.Parse("#29EF4444"));
    private static readonly IBrush DangerBorder = new SolidColorBrush(Color.Parse("#66EF4444"));
    private static readonly IBrush DangerFg = new SolidColorBrush(Color.Parse("#FCA5A5"));

    private readonly CalendarStore _store;
    private readonly IExportService _exportService;
    private readonly IDialogService _dialogService;
    private readonly AutoSaveCoordinator? _autoSave;
    private readonly ToastNotificationService _toast;
    private CancellationTokenSource? _cts;

    private ExportFormat _format = ExportFormat.Pdf;
    private ExportScope _scope = ExportScope.All;

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract))]
    private bool _isExporting;

    public bool CanInteract => !IsExporting;

    [ObservableProperty]
    private bool _isFormatPdf = true;

    [ObservableProperty]
    private bool _isFormatJpg;

    [ObservableProperty]
    private bool _isFormatPng;

    [ObservableProperty]
    private bool _isScopeAll = true;

    [ObservableProperty]
    private bool _isScopeSingle;

    [ObservableProperty]
    private string _scopeAllButtonText = "全シート一括 (12枚)";

    [ObservableProperty]
    private string _scopeSingleButtonText = "表示中のみ (#1)";

    [ObservableProperty]
    private double _jpgQualityPercent = 92;

    [ObservableProperty]
    private string _jpgQualityText = "92%";

    [ObservableProperty]
    private string _jpgFormatHintText = string.Empty;

    [ObservableProperty]
    private bool _showInfoAlert = true;

    [ObservableProperty]
    private string _formatInfoAlertText = string.Empty;

    [ObservableProperty]
    private string _summaryHintText = string.Empty;

    [ObservableProperty]
    private string _qualitySummaryBadgeText = "全12枚 良好";

    [ObservableProperty]
    private IBrush _qualitySummaryBadgeBg = OkBg;

    [ObservableProperty]
    private IBrush _qualitySummaryBadgeBorder = OkBorder;

    [ObservableProperty]
    private IBrush _qualitySummaryBadgeFg = OkFg;

    [ObservableProperty]
    private IReadOnlyList<QualityCheckRowViewModel> _qualityRows = [];

    [ObservableProperty]
    private bool _isCanvasClamped;

    [ObservableProperty]
    private string _clampWarningText = string.Empty;

    [ObservableProperty]
    private string _progressText = "準備中...";

    [ObservableProperty]
    private double _progressPercent;

    public ExportModalViewModel(
        CalendarStore store,
        IExportService exportService,
        IDialogService dialogService,
        ToastNotificationService toast,
        AutoSaveCoordinator? autoSave = null)
    {
        _store = store;
        _exportService = exportService;
        _dialogService = dialogService;
        _toast = toast;
        _autoSave = autoSave;
    }

    partial void OnJpgQualityPercentChanged(double value)
    {
        var q = Math.Clamp((int)Math.Round(value), 70, 100);
        JpgQualityText = $"{q}%";
    }

    public void Open()
    {
        if (IsExporting)
        {
            return;
        }

        if (_autoSave is not null)
        {
            _format = _autoSave.CurrentSettings.LastExportFormat;
            JpgQualityPercent = Math.Clamp(_autoSave.CurrentSettings.LastJpegQuality, 70, 100);
        }

        ProgressPercent = 0;
        ProgressText = "準備中...";
        RefreshReport();
        IsOpen = true;
    }

    public bool RequestClose()
    {
        if (IsExporting)
        {
            return false;
        }

        IsOpen = false;
        return true;
    }

    [RelayCommand]
    private void CloseModal()
    {
        RequestClose();
    }

    [RelayCommand]
    private void SetFormat(string key)
    {
        if (IsExporting)
        {
            return;
        }

        _format = EnumWireExtensions.ParseExportFormat(key);
        RefreshReport();
    }

    [RelayCommand]
    private void SetScope(string key)
    {
        if (IsExporting)
        {
            return;
        }

        _scope = EnumWireExtensions.ParseExportScope(key);
        RefreshReport();
    }

    [RelayCommand]
    private void CancelExport()
    {
        _cts?.Cancel();
    }

    [RelayCommand]
    private async Task RunExportAsync()
    {
        if (IsExporting)
        {
            return;
        }

        var state = _store.State;
        var isEditingCover = _store.IsEditingCover;
        var isZip = ExportFileNaming.WillProduceZipArchive(state, _format, _scope, isEditingCover);
        var suggestedName = ExportFileNaming.GetDefaultFileName(state, _format, _scope, isEditingCover);

        var initialDir = _autoSave?.CurrentSettings.LastExportDirectory;
        var destPath = await _dialogService.PickSaveExportFileAsync(suggestedName, _format, isZip, initialDir);
        if (string.IsNullOrWhiteSpace(destPath))
        {
            return;
        }

        IsExporting = true;
        ProgressPercent = 0;
        ProgressText = "準備中...";
        _cts = new CancellationTokenSource();

        var progress = new Progress<ExportProgress>(p =>
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                ProgressText = p.Message;
                ProgressPercent = p.TotalSteps > 0 ? Math.Clamp((double)p.CompletedSteps / p.TotalSteps * 100.0, 0.0, 100.0) : 0.0;
            });
        });

        try
        {
            var jpgQuality = Math.Clamp((int)Math.Round(JpgQualityPercent), 70, 100);
            var request = new ExportRequest(
                Format: _format,
                Scope: _scope,
                SelectedSheetIndex: state.SelectedSheetIndex,
                IsEditingCover: isEditingCover,
                DestinationFilePath: destPath,
                JpegQuality: jpgQuality);

            var result = await _exportService.ExportAsync(state, request, progress, _cts.Token);

            if (_autoSave is not null)
            {
                var dir = Path.GetDirectoryName(result.OutputFilePath) ?? string.Empty;
                var savedFormat = _format;
                await _autoSave.UpdateSettingsAsync(s =>
                {
                    s.LastExportFormat = savedFormat;
                    s.LastJpegQuality = jpgQuality;
                    s.LastExportDirectory = dir;
                });
            }

            var doneMsg = _format switch
            {
                ExportFormat.Jpg => $"JPGを書き出しました ({result.PageOrFileCount}枚)",
                ExportFormat.Png => $"PNGを書き出しました ({result.PageOrFileCount}枚)",
                _ => $"高精細ベクターPDFを書き出しました ({result.PageOrFileCount}ページ)"
            };
            IsExporting = false;
            IsOpen = false;
            var outPath = result.OutputFilePath;
            _toast.Show(
                doneMsg,
                level: "ok",
                durationMs: 6500,
                actionLabel: "フォルダを開く",
                actionCallback: () => _dialogService.RevealFileInExplorer(outPath));
        }
        catch (OperationCanceledException)
        {
            IsExporting = false;
            _toast.Show("書き出しをキャンセルしました", "warn");
        }
        catch (Exception ex)
        {
            IsExporting = false;
            _toast.Show(string.IsNullOrWhiteSpace(ex.Message) ? "書き出しに失敗しました" : ex.Message, "error");
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
        }
    }

    public void RefreshReport()
    {
        var st = _store.State;
        IsFormatPdf = _format == ExportFormat.Pdf;
        IsFormatJpg = _format == ExportFormat.Jpg;
        IsFormatPng = _format == ExportFormat.Png;
        IsScopeAll = _scope == ExportScope.All;
        IsScopeSingle = _scope == ExportScope.Single;
        ShowInfoAlert = !IsFormatJpg;

        ScopeAllButtonText = st.Cover.Enabled
            ? $"全ページ一括 (表紙+{st.Sheets.Count}枚)"
            : $"全シート一括 ({st.Sheets.Count}枚)";
        ScopeSingleButtonText = _store.IsEditingCover
            ? "表示中のみ (表紙)"
            : $"表示中のみ (#{st.SelectedSheetIndex + 1})";

        JpgFormatHintText = IsScopeAll
            ? "全シート一括時は1つの .zip ファイルとしてまとめて保存されます。"
            : "選択中シート1枚を .jpg で保存します。";

        FormatInfoAlertText = _format == ExportFormat.Png
            ? $"物理サイズ {st.Canvas.WidthMm:F1} × {st.Canvas.HeightMm:F1} mm を可逆圧縮（劣化なし）の PNG 画像として出力します。\n文字・線画のシャープネスを重視する場合に最適です。{(IsScopeAll ? "全シート一括時は .zip で保存されます。" : string.Empty)}"
            : $"物理サイズ {st.Canvas.WidthMm:F1} × {st.Canvas.HeightMm:F1} mm に準拠した{(IsScopeAll ? "マルチページ" : "単ページ")}PDFを生成します。{(st.Canvas.BleedMm > 0 ? $"\n※塗りたし幅 +{st.Canvas.BleedMm:0.#}mm を含む入稿寸法です。" : string.Empty)}\n（同梱静的 TTF フォントにより、文字・罫線・枠線はベクターで欠落なく鮮明に出力されます）";

        var report = QualityChecker.AnalyzeSheets(st, _scope);
        var modeLabel = LabelPresets.ModeSpecs[st.Mode].Label;
        var guideNote = st.View.ShowPrintGuides ? " ・ ※印刷ガイドは出力されません" : string.Empty;
        SummaryHintText = $"出力設定サマリー: {modeLabel} / {st.Canvas.Dpi} dpi ({report.SafeWidthPx} × {report.SafeHeightPx} px){guideNote}";

        if (report.DangerCount > 0)
        {
            QualitySummaryBadgeText = $"解像度不足 {report.DangerCount}件 / 注意 {report.WarnCount}件";
            (QualitySummaryBadgeBg, QualitySummaryBadgeBorder, QualitySummaryBadgeFg) = (DangerBg, DangerBorder, DangerFg);
        }
        else if (report.WarnCount > 0)
        {
            QualitySummaryBadgeText = $"注意 {report.WarnCount}件 (未設定 {report.EmptyCount}件)";
            (QualitySummaryBadgeBg, QualitySummaryBadgeBorder, QualitySummaryBadgeFg) = (WarnBg, WarnBorder, WarnFg);
        }
        else
        {
            QualitySummaryBadgeText = $"全{report.TotalSheets}枚 良好";
            (QualitySummaryBadgeBg, QualitySummaryBadgeBorder, QualitySummaryBadgeFg) = (OkBg, OkBorder, OkFg);
        }

        QualityRows = report.Items
            .Select(item => new QualityCheckRowViewModel(item, JumpToItem))
            .ToArray();

        IsCanvasClamped = report.IsCanvasClamped;
        ClampWarningText = $"描画上限に収まるよう出力ピクセル数が {report.SafeWidthPx} × {report.SafeHeightPx} px に自動最適化されます。";
    }

    private void JumpToItem(QualityCheckItem item)
    {
        if (IsExporting)
        {
            return;
        }

        IsOpen = false;
        if (item.IsCover)
        {
            _store.SelectCover();
        }
        else
        {
            _store.SelectSheet(item.SheetIndex);
            _store.SelectSlot(item.SlotIndex);
        }

        if (item.Code is QualityIssueCode.LowDpiDanger or QualityIssueCode.LowDpiWarn)
        {
            _store.SetActiveTab(InspectorTab.Photo);
        }

        _toast.Show(item.IsCover
            ? "表紙へ移動しました"
            : $"シート #{item.SheetIndex + 1}{(item.SlotIndex > 0 ? $" 枠{item.SlotIndex + 1}" : string.Empty)} へ移動しました");
    }
}
