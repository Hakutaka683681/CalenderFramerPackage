using Avalonia.Media;
using CalenderFramer.Application.Abstractions;
using CalenderFramer.Application.Services;
using CalenderFramer.Application.State;
using CalenderFramer.Core.Calendar;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels;

public sealed partial class StageViewModel : ObservableObject, IDisposable
{
    private IDisposable? _subscription;
    private static readonly IBrush NeutralBg = new SolidColorBrush(Color.Parse("#273449"));
    private static readonly IBrush NeutralBorder = new SolidColorBrush(Color.Parse("#334155"));
    private static readonly IBrush NeutralFg = new SolidColorBrush(Color.Parse("#CBD5E1"));

    private static readonly IBrush OkBg = new SolidColorBrush(Color.Parse("#2922C55E"));
    private static readonly IBrush OkBorder = new SolidColorBrush(Color.Parse("#5922C55E"));
    private static readonly IBrush OkFg = new SolidColorBrush(Color.Parse("#86EFAC"));

    private static readonly IBrush WarnBg = new SolidColorBrush(Color.Parse("#29F59E0B"));
    private static readonly IBrush WarnBorder = new SolidColorBrush(Color.Parse("#73F59E0B"));
    private static readonly IBrush WarnFg = new SolidColorBrush(Color.Parse("#FCD34D"));

    private static readonly IBrush DangerBg = new SolidColorBrush(Color.Parse("#29EF4444"));
    private static readonly IBrush DangerBorder = new SolidColorBrush(Color.Parse("#66EF4444"));
    private static readonly IBrush DangerFg = new SolidColorBrush(Color.Parse("#FCA5A5"));

    private static readonly IBrush StatusNeutralFg = new SolidColorBrush(Color.Parse("#94A3B8"));
    private static readonly IBrush StatusSavingFg = new SolidColorBrush(Color.Parse("#7DD3FC"));
    private static readonly IBrush StatusSavedFg = new SolidColorBrush(Color.Parse("#86EFAC"));

    private readonly CalendarStore _store;
    private readonly AutoSaveCoordinator _autoSave;
    private readonly IDialogService? _dialogService;
    private readonly ToastNotificationService _toast;

    [ObservableProperty]
    private string _sheetTitle = "シート 1 / 12";

    [ObservableProperty]
    private string _monthsBadgeText = "1月";

    [ObservableProperty]
    private string _dpiBadgeText = "写真未設定";

    [ObservableProperty]
    private IBrush _dpiBadgeBackground = NeutralBg;

    [ObservableProperty]
    private IBrush _dpiBadgeBorder = NeutralBorder;

    [ObservableProperty]
    private IBrush _dpiBadgeForeground = NeutralFg;

    [ObservableProperty]
    private bool _canGoPrev;

    [ObservableProperty]
    private bool _canGoNext = true;

    [ObservableProperty]
    private bool _canResetPhoto;

    [ObservableProperty]
    private bool _isPrintGuidesOn;

    [ObservableProperty]
    private string _footerLeftText = "物理サイズ: 210.0 × 297.0 mm (縦)";

    [ObservableProperty]
    private string _autosaveStatusText = "自動保存待機中";

    [ObservableProperty]
    private IBrush _autosaveStatusForeground = StatusNeutralFg;

    [ObservableProperty]
    private bool _showRestoreBanner;

    [ObservableProperty]
    private string _restoreBannerText = string.Empty;

    [ObservableProperty]
    private bool _showMissingPhotosBanner;

    [ObservableProperty]
    private string _missingPhotosHeaderText = string.Empty;

    [ObservableProperty]
    private IReadOnlyList<MissingPhotoItemViewModel> _missingPhotoItems = [];

    [ObservableProperty]
    private string _footerRightText = "出力予想サイズ (300 dpi): 2480 × 3508 px";

    public StageViewModel(
        CalendarStore store,
        AutoSaveCoordinator autoSave,
        ToastNotificationService toast,
        IDialogService? dialogService = null)
    {
        _store = store;
        _autoSave = autoSave;
        _toast = toast;
        _dialogService = dialogService;

        SyncAutoSaveStatus();
        autoSave.StatusChanged += OnAutoSaveStatusChanged;

        RefreshFromState(store.State);
        _subscription = store.Subscribe((state, scope) =>
        {
            if (scope is StateChangeScope.All or StateChangeScope.PreviewOnly or StateChangeScope.PhotoTransformLive)
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(() => RefreshFromState(state));
            }
        });
    }

    private void OnAutoSaveStatusChanged() =>
        Avalonia.Threading.Dispatcher.UIThread.Post(SyncAutoSaveStatus);

    public void Dispose()
    {
        _subscription?.Dispose();
        _subscription = null;
        _autoSave.StatusChanged -= OnAutoSaveStatusChanged;
    }

    [RelayCommand]
    private void PrevSheet()
    {
        if (_store.IsEditingCover)
        {
            return;
        }

        if (_store.State.SelectedSheetIndex == 0 && _store.State.Cover.Enabled)
        {
            _store.SelectCover();
        }
        else
        {
            _store.SelectSheet(_store.State.SelectedSheetIndex - 1);
        }
    }

    [RelayCommand]
    private void NextSheet()
    {
        if (_store.IsEditingCover)
        {
            _store.SelectSheet(0);
        }
        else
        {
            _store.SelectSheet(_store.State.SelectedSheetIndex + 1);
        }
    }

    [RelayCommand]
    private void TogglePrintGuides()
    {
        var next = !_store.State.View.ShowPrintGuides;
        _store.SetShowPrintGuides(next);
        _toast.Show(next ? "印刷ガイドを表示中（書き出しには含まれません）" : "印刷ガイドを非表示にしました");
    }

    [RelayCommand]
    private void ResetPhoto()
    {
        _store.ResetSelectedPhotoTransform();
    }

    [RelayCommand]
    private async Task RestoreDraftAsync()
    {
        try
        {
            var res = await _autoSave.RestorePendingDraftAsync();
            if (res.SkippedCount > 0)
            {
                _toast.Show($"前回の作業を復元しました（写真 {res.RestoredCount} 枚 / {res.SkippedCount} 枚欠落のためスキップ）", "warn");
            }
            else
            {
                _toast.Show($"前回の作業を復元しました（写真 {res.RestoredCount} 枚）");
            }
        }
        catch (Exception ex)
        {
            _toast.Show(string.IsNullOrWhiteSpace(ex.Message) ? "下書きの復元に失敗しました" : ex.Message, "error");
        }
    }

    [RelayCommand]
    private async Task DiscardDraftAsync()
    {
        try
        {
            await _autoSave.DiscardPendingDraftAsync();
            _toast.Show("前回の保存データを破棄しました");
        }
        catch (Exception ex)
        {
            _toast.Show(string.IsNullOrWhiteSpace(ex.Message) ? "下書きの破棄に失敗しました" : ex.Message, "error");
        }
    }

    [RelayCommand]
    private void DismissAllMissingPhotos()
    {
        _autoSave.DismissAllMissingPhotos();
        _toast.Show("欠落写真の通知を閉じました");
    }

    private async Task RelinkMissingPhotoAsync(DraftPhotoMetaRecord meta)
    {
        if (_dialogService is null)
        {
            return;
        }

        var path = await _dialogService.PickSinglePhotoFileAsync($"「{meta.Name}」の再リンク先を選択");
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            await _autoSave.RelinkMissingPhotoAsync(meta.Id, path);
            _toast.Show($"「{meta.Name}」を再リンクして元の枠へ復元しました");
        }
        catch (Exception ex)
        {
            _toast.Show(string.IsNullOrWhiteSpace(ex.Message) ? "写真の再リンクに失敗しました" : ex.Message, "error");
        }
    }

    private void SyncAutoSaveStatus()
    {
        ShowRestoreBanner = _autoSave.ShowRestoreBanner;
        RestoreBannerText = _autoSave.RestoreBannerText;

        var missing = _autoSave.MissingPhotos;
        ShowMissingPhotosBanner = missing.Count > 0;
        MissingPhotosHeaderText = $"前回の写真 {missing.Count} 枚が見つかりませんでした。再リンクするかスキップして続行できます。";
        MissingPhotoItems = missing
            .Select(meta =>
            {
                var hint = string.IsNullOrWhiteSpace(meta.OriginalFilePath)
                    ? "元パス不明"
                    : meta.OriginalFilePath;
                return new MissingPhotoItemViewModel(
                    meta.Id,
                    meta.Name,
                    hint,
                    relinkAction: () => _ = RelinkMissingPhotoSafeAsync(meta),
                    skipAction: () => _autoSave.DismissMissingPhoto(meta.Id));
            })
            .ToArray();

        AutosaveStatusText = _autoSave.StatusText;
        AutosaveStatusForeground = _autoSave.StatusKind switch
        {
            AutoSaveStatusKind.Saved => StatusSavedFg,
            AutoSaveStatusKind.Saving => StatusSavingFg,
            _ => StatusNeutralFg
        };
    }

    private async Task RelinkMissingPhotoSafeAsync(DraftPhotoMetaRecord meta)
    {
        try
        {
            await RelinkMissingPhotoAsync(meta);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceWarning($"RelinkMissingPhotoSafeAsync failed: {ex.Message}");
        }
    }

    public void HandlePoolPhotoDrop(string photoId, int? hitSlotIndex)
    {
        if (string.IsNullOrEmpty(photoId) || !_store.State.PhotoAssets.ContainsKey(photoId))
        {
            return;
        }

        if (_store.IsEditingCover)
        {
            _store.AssignPhotoToCover(photoId);
            _toast.Show("表紙に写真を配置しました");
            return;
        }

        var sheetIndex = _store.State.SelectedSheetIndex;
        var slotIdx = hitSlotIndex ?? _store.GetActiveSlotIndex();
        if (hitSlotIndex.HasValue && slotIdx != _store.GetActiveSlotIndex())
        {
            _store.SelectSlot(slotIdx);
        }

        _store.AssignPhotoToSheet(sheetIndex, photoId, slotIdx);
        _toast.Show(hitSlotIndex.HasValue
            ? $"シート #{sheetIndex + 1} の枠{slotIdx + 1}に配置しました"
            : $"選択中シート{(slotIdx > 0 ? $" (枠{slotIdx + 1})" : string.Empty)}に写真を配置しました");
    }

    public void RefreshFromState(CalendarState state)
    {
        var isCover = _store.IsEditingCover;
        var hasCover = state.Cover.Enabled;
        var totalPages = state.Sheets.Count + (hasCover ? 1 : 0);

        RectMm photoFrame;
        PhotoSlot holder;

        if (isCover)
        {
            SheetTitle = $"表紙 (1 / {totalPages})";
            MonthsBadgeText = CalendarGenerator.GetPeriodLabel(state.Year, state.StartMonth);
            CanGoPrev = false;
            CanGoNext = state.Sheets.Count > 0;
            var cg = CoverLayoutCalculator.Compute(state.Canvas, state.Layout, state.Cover, state.Label, state.Year, state.StartMonth);
            photoFrame = cg.PhotoFrame;
            holder = new PhotoSlot(state.Cover.PhotoId, state.Cover.PhotoTransform);
        }
        else
        {
            var sheet = state.Sheets[Math.Clamp(state.SelectedSheetIndex, 0, Math.Max(0, state.Sheets.Count - 1))];
            var pageNum = sheet.SheetIndex + 1 + (hasCover ? 1 : 0);
            SheetTitle = hasCover
                ? $"シート {sheet.SheetIndex + 1} ({pageNum} / {totalPages})"
                : $"シート {sheet.SheetIndex + 1} / {state.Sheets.Count}";
            MonthsBadgeText = LabelFormatter.GetSheetShortTitle(sheet.Months, state.Label, state.Year, state.StartMonth);
            CanGoPrev = hasCover || sheet.SheetIndex > 0;
            CanGoNext = sheet.SheetIndex < state.Sheets.Count - 1;

            var geom = LayoutEngine.ComputeSheetLayout(state.Canvas, state.Layout, state.Mode, sheet.Months, state.Label);
            var activeSlot = _store.GetActiveSlotIndex();
            photoFrame = (activeSlot < geom.PhotoSlots.Count ? geom.PhotoSlots[activeSlot] : geom.PhotoSlots[0]).Frame;
            holder = SlotAccessor.GetSlot(sheet, activeSlot);
        }

        IsPrintGuidesOn = state.View.ShowPrintGuides;

        if (!string.IsNullOrEmpty(holder.PhotoId) && state.PhotoAssets.TryGetValue(holder.PhotoId, out var asset))
        {
            var place = PhotoTransformMath.ComputePlacement(photoFrame, asset.NaturalWidth, asset.NaturalHeight, holder.PhotoTransform);
            var st = PhotoTransformMath.GetDpiStatus(place.EffectiveDpi, state.Canvas.Dpi);
            DpiBadgeText = $"実効解像度 {st.Label}";
            (DpiBadgeBackground, DpiBadgeBorder, DpiBadgeForeground) = st.Level switch
            {
                DpiStatusLevel.Danger => (DangerBg, DangerBorder, DangerFg),
                DpiStatusLevel.Warn => (WarnBg, WarnBorder, WarnFg),
                _ => (OkBg, OkBorder, OkFg)
            };
            CanResetPhoto = true;
        }
        else
        {
            DpiBadgeText = "写真未設定";
            DpiBadgeBackground = NeutralBg;
            DpiBadgeBorder = NeutralBorder;
            DpiBadgeForeground = NeutralFg;
            CanResetPhoto = false;
        }

        var cfg = state.Canvas;
        var orient = cfg.Orientation == PaperOrientation.Portrait ? "縦" : "横";
        var pxW = Units.MmToPx(cfg.WidthMm, cfg.Dpi);
        var pxH = Units.MmToPx(cfg.HeightMm, cfg.Dpi);
        FooterLeftText = $"物理サイズ: {cfg.WidthMm:F1} × {cfg.HeightMm:F1} mm ({orient})";
        FooterRightText = $"出力予想サイズ ({cfg.Dpi} dpi): {pxW} × {pxH} px";
    }
}
