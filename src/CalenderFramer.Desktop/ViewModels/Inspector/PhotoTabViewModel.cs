using Avalonia.Media;
using CalenderFramer.Application.State;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels.Inspector;

public sealed partial class PhotoTabViewModel : ObservableObject, IDisposable
{
    private IDisposable? _subscription;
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
    private readonly ToastNotificationService _toast;
    private readonly Func<Task> _addPhotosAction;
    private bool _syncing;
    private bool _suppressLiveEcho;
    private bool _transformTransactionActive;
    private RectMm _currentFrame;
    private int _currentNaturalW;
    private int _currentNaturalH;

    [ObservableProperty]
    private bool _showSlotSelector;

    [ObservableProperty]
    private string _slotCountHintText = string.Empty;

    [ObservableProperty]
    private IReadOnlyList<SlotSelectorItemViewModel> _slotItems = [];

    [ObservableProperty]
    private bool _hasPhoto;

    [ObservableProperty]
    private string _emptyAlertText = string.Empty;

    [ObservableProperty]
    private string _dpiBadgeText = string.Empty;

    [ObservableProperty]
    private IBrush _dpiBadgeBackground = OkBg;

    [ObservableProperty]
    private IBrush _dpiBadgeBorder = OkBorder;

    [ObservableProperty]
    private IBrush _dpiBadgeForeground = OkFg;

    [ObservableProperty]
    private string _photoMetaText = string.Empty;

    [ObservableProperty]
    private bool _isDpiDanger;

    [ObservableProperty]
    private bool _isDpiWarn;

    [ObservableProperty]
    private bool _isFitCover = true;

    [ObservableProperty]
    private bool _isFitContain;

    [ObservableProperty]
    private string _applyFitAllButtonText = "現在の方式 (Cover) を全シートへ適用";

    [ObservableProperty]
    private string _rotationText = "0°";

    [ObservableProperty]
    private double _brightnessValue = 1.0;

    [ObservableProperty]
    private string _brightnessText = "100%";

    [ObservableProperty]
    private double _contrastValue = 1.0;

    [ObservableProperty]
    private string _contrastText = "100%";

    [ObservableProperty]
    private double _saturationValue = 1.0;

    [ObservableProperty]
    private string _saturationText = "100%";

    [ObservableProperty]
    private double _zoomValue = 1.0;

    [ObservableProperty]
    private string _zoomText = "100%";

    [ObservableProperty]
    private double _offsetXValue;

    [ObservableProperty]
    private string _offsetXText = "0%";

    [ObservableProperty]
    private bool _canAdjustOffsetX;

    [ObservableProperty]
    private double _offsetYValue;

    [ObservableProperty]
    private string _offsetYText = "0%";

    [ObservableProperty]
    private bool _canAdjustOffsetY;

    public PhotoTabViewModel(
        CalendarStore store,
        ToastNotificationService toast,
        Func<Task> addPhotosAction)
    {
        _store = store;
        _toast = toast;
        _addPhotosAction = addPhotosAction;

        RefreshFromState(store.State);
        _subscription = store.Subscribe((state, scope) =>
        {
            if (_suppressLiveEcho && scope == StateChangeScope.PhotoTransformLive)
            {
                return;
            }

            if (scope is StateChangeScope.All or StateChangeScope.Inspector or StateChangeScope.PhotoTransformLive)
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(() => RefreshFromState(state));
            }
        });
    }

    public void Dispose()
    {
        _subscription?.Dispose();
        _subscription = null;
    }

    partial void OnBrightnessValueChanged(double value)
    {
        BrightnessText = $"{Math.Round(value * 100)}%";
        ApplyLiveTransform(t => t with { Brightness = value });
    }

    partial void OnContrastValueChanged(double value)
    {
        ContrastText = $"{Math.Round(value * 100)}%";
        ApplyLiveTransform(t => t with { Contrast = value });
    }

    partial void OnSaturationValueChanged(double value)
    {
        SaturationText = $"{Math.Round(value * 100)}%";
        ApplyLiveTransform(t => t with { Saturation = value });
    }

    partial void OnZoomValueChanged(double value)
    {
        ZoomText = $"{Math.Round(value * 100)}%";
        ApplyLiveTransform(t => t with { Zoom = value });
    }

    partial void OnOffsetXValueChanged(double value)
    {
        OffsetXText = $"{Math.Round(value * 100)}%";
        ApplyLiveTransform(t => t with { OffsetX = value });
    }

    partial void OnOffsetYValueChanged(double value)
    {
        OffsetYText = $"{Math.Round(value * 100)}%";
        ApplyLiveTransform(t => t with { OffsetY = value });
    }

    [RelayCommand]
    private async Task PickPhotoAsync()
    {
        await _addPhotosAction();
    }

    [RelayCommand]
    private void SetFitMode(string key)
    {
        var fit = string.Equals(key, "contain", StringComparison.OrdinalIgnoreCase)
            ? PhotoFitMode.Contain
            : PhotoFitMode.Cover;
        _store.UpdateSelectedPhotoTransform(
            _ => _store.GetActivePhotoSlot().PhotoTransform with { FitMode = fit, OffsetX = 0.0, OffsetY = 0.0 },
            StateChangeScope.All);
    }

    [RelayCommand]
    private void ApplyFitModeToAll()
    {
        var fit = _store.GetActivePhotoSlot().PhotoTransform.FitMode;
        _store.ApplyFitModeToAllSheets(fit);
        _toast.Show($"全シートのフィット方式を {(fit == PhotoFitMode.Cover ? "Cover" : "Contain")} に統一しました");
    }

    [RelayCommand]
    private void RotateLeft() => _store.RotateSelectedPhoto(-90);

    [RelayCommand]
    private void RotateRight() => _store.RotateSelectedPhoto(90);

    [RelayCommand]
    private void ResetAdjustments() => _store.ResetSelectedPhotoAdjustments();

    [RelayCommand]
    private void ResetTransform() => _store.ResetSelectedPhotoTransform();

    [RelayCommand]
    private void DetachPhoto()
    {
        if (_store.IsEditingCover)
        {
            _store.AssignPhotoToCover(null);
        }
        else
        {
            _store.AssignPhotoToSheet(_store.State.SelectedSheetIndex, null, _store.GetActiveSlotIndex());
        }
    }

    public void BeginLiveTransform()
    {
        if (!_transformTransactionActive)
        {
            _store.BeginTransaction();
            _transformTransactionActive = true;
        }
    }

    public void CommitLiveTransform()
    {
        if (!_transformTransactionActive)
        {
            return;
        }

        _transformTransactionActive = false;
        _store.CommitTransaction(StateChangeScope.ToolbarOnly);
        _store.Notify(StateChangeScope.SheetListOnly);
    }

    private void ApplyLiveTransform(Func<PhotoTransform, PhotoTransform> updater)
    {
        if (_syncing || !HasPhoto)
        {
            return;
        }

        BeginLiveTransform();
        _suppressLiveEcho = true;
        try
        {
            _store.UpdateSelectedPhotoTransform(updater, StateChangeScope.PhotoTransformLive, skipHistory: true);
            UpdateLivePlacementReadouts(_store.GetActivePhotoSlot().PhotoTransform);
        }
        finally
        {
            _suppressLiveEcho = false;
        }
    }

    private void UpdateLivePlacementReadouts(PhotoTransform transform)
    {
        if (_currentNaturalW <= 0 || _currentNaturalH <= 0)
        {
            return;
        }

        var place = PhotoTransformMath.ComputePlacement(_currentFrame, _currentNaturalW, _currentNaturalH, transform);
        var st = PhotoTransformMath.GetDpiStatus(place.EffectiveDpi, _store.State.Canvas.Dpi);
        DpiBadgeText = st.Label;
        (DpiBadgeBackground, DpiBadgeBorder, DpiBadgeForeground) = st.Level switch
        {
            DpiStatusLevel.Danger => (DangerBg, DangerBorder, DangerFg),
            DpiStatusLevel.Warn => (WarnBg, WarnBorder, WarnFg),
            _ => (OkBg, OkBorder, OkFg)
        };
        IsDpiDanger = st.Level == DpiStatusLevel.Danger;
        IsDpiWarn = st.Level == DpiStatusLevel.Warn;
        CanAdjustOffsetX = place.OverflowX > 1e-6;
        CanAdjustOffsetY = place.OverflowY > 1e-6;
    }

    public void RefreshFromState(CalendarState state)
    {
        _syncing = true;
        try
        {
            var isCover = _store.IsEditingCover;
            var sheet = state.Sheets.Count > 0
                ? state.Sheets[Math.Clamp(state.SelectedSheetIndex, 0, state.Sheets.Count - 1)]
                : null;
            var slotCount = isCover ? 1 : CollagePresets.GetById(state.Layout.CollagePreset).SlotCount;
            var activeSlotIdx = isCover ? 0 : _store.GetActiveSlotIndex();

            ShowSlotSelector = !isCover && slotCount > 1;
            SlotCountHintText = $"{slotCount}枠コラージュ";
            if (ShowSlotSelector && sheet is not null)
            {
                SlotItems = Enumerable.Range(0, slotCount)
                    .Select(si => new SlotSelectorItemViewModel(
                        si,
                        !string.IsNullOrEmpty(SlotAccessor.GetSlot(sheet, si).PhotoId),
                        si == activeSlotIdx,
                        index => _store.SelectSlot(index)))
                    .ToArray();
            }
            else
            {
                SlotItems = [];
            }

            var holder = isCover
                ? new PhotoSlot(state.Cover.PhotoId, state.Cover.PhotoTransform)
                : (sheet is not null ? SlotAccessor.GetSlot(sheet, activeSlotIdx) : PhotoSlot.CreateEmpty());

            PhotoAssetMeta? asset = null;
            if (!string.IsNullOrEmpty(holder.PhotoId))
            {
                state.PhotoAssets.TryGetValue(holder.PhotoId, out asset);
            }

            if (asset is null)
            {
                HasPhoto = false;
                _currentNaturalW = 0;
                _currentNaturalH = 0;
                var targetLabel = isCover
                    ? "表紙"
                    : (sheet is not null && slotCount > 1
                        ? $"シート #{sheet.SheetIndex + 1} の枠{activeSlotIdx + 1}"
                        : $"シート（#{(sheet?.SheetIndex ?? 0) + 1}）");
                EmptyAlertText = $"現在選択中の{targetLabel}には写真が設定されていません。\n左下の「写真プール」から「配置」を押すか、プレビューへ画像をドロップしてください。";
                return;
            }

            HasPhoto = true;
            RectMm frame;
            if (isCover)
            {
                frame = CoverLayoutCalculator.Compute(state.Canvas, state.Layout, state.Cover, state.Label, state.Year, state.StartMonth).PhotoFrame;
            }
            else if (sheet is not null)
            {
                var geom = LayoutEngine.ComputeSheetLayout(state.Canvas, state.Layout, state.Mode, sheet.Months, state.Label);
                frame = (activeSlotIdx < geom.PhotoSlots.Count ? geom.PhotoSlots[activeSlotIdx] : geom.PhotoSlots[0]).Frame;
            }
            else
            {
                frame = new RectMm(0, 0, state.Canvas.WidthMm, state.Canvas.HeightMm);
            }

            _currentFrame = frame;
            _currentNaturalW = asset.NaturalWidth;
            _currentNaturalH = asset.NaturalHeight;

            var t = holder.PhotoTransform.Normalize();
            var place = PhotoTransformMath.ComputePlacement(frame, asset.NaturalWidth, asset.NaturalHeight, t);
            var st = PhotoTransformMath.GetDpiStatus(place.EffectiveDpi, state.Canvas.Dpi);

            DpiBadgeText = st.Label;
            (DpiBadgeBackground, DpiBadgeBorder, DpiBadgeForeground) = st.Level switch
            {
                DpiStatusLevel.Danger => (DangerBg, DangerBorder, DangerFg),
                DpiStatusLevel.Warn => (WarnBg, WarnBorder, WarnFg),
                _ => (OkBg, OkBorder, OkFg)
            };
            IsDpiDanger = st.Level == DpiStatusLevel.Danger;
            IsDpiWarn = st.Level == DpiStatusLevel.Warn;

            var exifSuffix = !string.IsNullOrEmpty(asset.ExifDate?.DateStr)
                ? $" / 撮影: {asset.ExifDate.DateStr}"
                : string.Empty;
            PhotoMetaText = $"{asset.Name} ({asset.NaturalWidth} × {asset.NaturalHeight} px){exifSuffix}";

            IsFitCover = t.FitMode == PhotoFitMode.Cover;
            IsFitContain = t.FitMode == PhotoFitMode.Contain;
            ApplyFitAllButtonText = $"現在の方式 ({(IsFitCover ? "Cover" : "Contain")}) を全シートへ適用";

            RotationText = $"{t.RotationDeg}°";
            BrightnessValue = t.Brightness;
            BrightnessText = $"{Math.Round(t.Brightness * 100)}%";
            ContrastValue = t.Contrast;
            ContrastText = $"{Math.Round(t.Contrast * 100)}%";
            SaturationValue = t.Saturation;
            SaturationText = $"{Math.Round(t.Saturation * 100)}%";
            ZoomValue = t.Zoom;
            ZoomText = $"{Math.Round(t.Zoom * 100)}%";
            OffsetXValue = t.OffsetX;
            OffsetXText = $"{Math.Round(t.OffsetX * 100)}%";
            CanAdjustOffsetX = place.OverflowX > 1e-6;
            OffsetYValue = t.OffsetY;
            OffsetYText = $"{Math.Round(t.OffsetY * 100)}%";
            CanAdjustOffsetY = place.OverflowY > 1e-6;
        }
        finally
        {
            _syncing = false;
        }
    }

    [RelayCommand]
    private void ResetCurrentSheetAdjustments()
    {
        _store.ResetCurrentSheetPhotoAdjustments(includeZoomAndPan: true);
        _toast.Show("このシート全枠の写真調整をリセットしました（Ctrl+Zで取消可）");
    }

    [RelayCommand]
    private void ClearCurrentSheetAssignments()
    {
        _store.ClearCurrentSheetAssignments();
        _toast.Show("このシートの割当とキャプションを解除しました（Ctrl+Zで取消可）");
    }
}
