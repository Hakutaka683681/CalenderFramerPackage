using System.Globalization;
using Avalonia.Media;
using CalenderFramer.Application.State;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels.Inspector;

public sealed partial class CanvasTabViewModel : ObservableObject, IDisposable
{
    private readonly CalendarStore _store;
    private IDisposable? _subscription;
    private readonly ToastNotificationService _toast;
    private bool _syncing;
    private bool _suppressLiveEcho;
    private bool _colorTransactionActive;
    private string _lastDisplayedWidth = "210";
    private string _lastDisplayedHeight = "297";

    public IReadOnlyList<CanvasPreset> Presets => CanvasPresets.Ordered;

    [ObservableProperty]
    private CanvasPreset _selectedPreset;

    [ObservableProperty]
    private bool _isSquare;

    [ObservableProperty]
    private bool _canChangeOrientation = true;

    [ObservableProperty]
    private bool _isPortraitActive = true;

    [ObservableProperty]
    private bool _isLandscapeActive;

    [ObservableProperty]
    private string _portraitButtonText = "縦向き";

    [ObservableProperty]
    private string _landscapeButtonText = "横向き";

    [ObservableProperty]
    private string _unitHeaderText = "サイズ指定 (mm)";

    [ObservableProperty]
    private string _widthLabelText = "幅 (mm)";

    [ObservableProperty]
    private string _heightLabelText = "高さ (mm)";

    [ObservableProperty]
    private bool _isUnitMm = true;

    [ObservableProperty]
    private bool _isUnitPx;

    [ObservableProperty]
    private string _widthInputText = "210";

    [ObservableProperty]
    private string _heightInputText = "297";

    [ObservableProperty]
    private string _bleedValueText = "なし (0 mm)";

    [ObservableProperty]
    private bool _isBleed0 = true;

    [ObservableProperty]
    private bool _isBleed3;

    [ObservableProperty]
    private string _bleedHintText = string.Empty;

    [ObservableProperty]
    private bool _isDpi150;

    [ObservableProperty]
    private bool _isDpi300 = true;

    [ObservableProperty]
    private bool _isDpi350;

    [ObservableProperty]
    private string _outputPixelsHintText = string.Empty;

    [ObservableProperty]
    private bool _isCanvasClamped;

    [ObservableProperty]
    private string _clampWarningText = string.Empty;

    [ObservableProperty]
    private string _backgroundHexText = "#FFFFFF";

    [ObservableProperty]
    private string _hexInputText = "#FFFFFF";

    [ObservableProperty]
    private IBrush _customColorPreviewBrush = new SolidColorBrush(Colors.White);

    [ObservableProperty]
    private IReadOnlyList<ColorSwatchItemViewModel> _bgSwatches = [];

    [ObservableProperty]
    private bool _isCustomColorExpanded;

    [ObservableProperty]
    private double _redChannel = 255;

    [ObservableProperty]
    private double _greenChannel = 255;

    [ObservableProperty]
    private double _blueChannel = 255;

    [ObservableProperty]
    private string _redChannelText = "255";

    [ObservableProperty]
    private string _greenChannelText = "255";

    [ObservableProperty]
    private string _blueChannelText = "255";

    public CanvasTabViewModel(CalendarStore store, ToastNotificationService toast)
    {
        _store = store;
        _toast = toast;
        _selectedPreset = CanvasPresets.GetById(store.State.Canvas.PresetId);

        RefreshFromState(store.State);
        _subscription = store.Subscribe((state, scope) =>
        {
            if (_suppressLiveEcho && scope == StateChangeScope.PreviewOnly)
            {
                return;
            }

            if (scope is StateChangeScope.All or StateChangeScope.Inspector or StateChangeScope.PreviewOnly)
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

    partial void OnSelectedPresetChanged(CanvasPreset value)
    {
        if (_syncing || value is null)
        {
            return;
        }

        _store.ApplyCanvasPreset(value.Id);
    }

    partial void OnRedChannelChanged(double value)
    {
        RedChannelText = Math.Clamp((int)Math.Round(value), 0, 255).ToString(CultureInfo.InvariantCulture);
        ApplyLiveRgbColor();
    }

    partial void OnGreenChannelChanged(double value)
    {
        GreenChannelText = Math.Clamp((int)Math.Round(value), 0, 255).ToString(CultureInfo.InvariantCulture);
        ApplyLiveRgbColor();
    }

    partial void OnBlueChannelChanged(double value)
    {
        BlueChannelText = Math.Clamp((int)Math.Round(value), 0, 255).ToString(CultureInfo.InvariantCulture);
        ApplyLiveRgbColor();
    }

    [RelayCommand]
    private void SetOrientation(string key)
    {
        var orientation = string.Equals(key, "landscape", StringComparison.OrdinalIgnoreCase)
            ? PaperOrientation.Landscape
            : PaperOrientation.Portrait;
        _store.SetOrientation(orientation);
    }

    [RelayCommand]
    private void SetDisplayUnit(string key)
    {
        var unit = string.Equals(key, "px", StringComparison.OrdinalIgnoreCase)
            ? DisplayUnit.Px
            : DisplayUnit.Mm;
        _store.SetDisplayUnit(unit);
    }

    [RelayCommand]
    private void SetBleed(string key)
    {
        var bleedMm = string.Equals(key, "3", StringComparison.Ordinal) ? 3.0 : 0.0;
        _store.SetCanvasBleedMm(bleedMm);
    }

    [RelayCommand]
    private void SetDpi(string key)
    {
        if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var dpi))
        {
            _store.SetDpi(dpi);
        }
    }

    [RelayCommand]
    private void ToggleCustomColorExpanded()
    {
        IsCustomColorExpanded = !IsCustomColorExpanded;
    }

    public void ApplyCustomSizeInput()
    {
        if (_syncing)
        {
            return;
        }

        var wRaw = (WidthInputText ?? string.Empty).Trim();
        var hRaw = (HeightInputText ?? string.Empty).Trim();

        // 未編集の LostFocus ではプリセットを "custom" に切り替えず履歴も残さない
        if (string.Equals(wRaw, _lastDisplayedWidth, StringComparison.Ordinal)
            && string.Equals(hRaw, _lastDisplayedHeight, StringComparison.Ordinal))
        {
            return;
        }

        var wValid = double.TryParse(wRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out var wVal)
            && double.IsFinite(wVal)
            && wVal > 0;
        var hValid = double.TryParse(hRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out var hVal)
            && double.IsFinite(hVal)
            && hVal > 0;

        if (!wValid || !hValid)
        {
            _syncing = true;
            try
            {
                WidthInputText = _lastDisplayedWidth;
                HeightInputText = _lastDisplayedHeight;
            }
            finally
            {
                _syncing = false;
            }

            _toast.Show("幅・高さには正の数値を入力してください", "warn");
            return;
        }

        var c = _store.State.Canvas;
        var wMm = c.DisplayUnit == DisplayUnit.Mm ? wVal : Units.PxToMm(wVal, c.Dpi);
        var hMm = c.DisplayUnit == DisplayUnit.Mm ? hVal : Units.PxToMm(hVal, c.Dpi);
        _store.SetCustomSizeMm(wMm, hMm);
    }

    public void ApplyHexColorInput()
    {
        if (_syncing)
        {
            return;
        }

        var current = HexColor.Normalize(_store.State.Canvas.BackgroundColor);
        var raw = (HexInputText ?? string.Empty).Trim();
        if (string.Equals(raw, current, StringComparison.OrdinalIgnoreCase))
        {
            _syncing = true;
            try
            {
                HexInputText = current;
            }
            finally
            {
                _syncing = false;
            }

            return;
        }

        if (!HexColor.IsValid(raw))
        {
            _syncing = true;
            try
            {
                HexInputText = current;
            }
            finally
            {
                _syncing = false;
            }

            _toast.Show("カラーは #RRGGBB 形式で入力してください", "warn");
            return;
        }

        _store.SetBackgroundColor(HexColor.Normalize(raw));
    }

    public void BeginLiveColor()
    {
        if (!_colorTransactionActive)
        {
            _store.BeginTransaction();
            _colorTransactionActive = true;
        }
    }

    public void CommitLiveColor()
    {
        if (!_colorTransactionActive)
        {
            return;
        }

        _colorTransactionActive = false;
        _store.CommitTransaction(StateChangeScope.ToolbarOnly);
        _store.Notify(StateChangeScope.All);
    }

    private void ApplyLiveRgbColor()
    {
        if (_syncing)
        {
            return;
        }

        BeginLiveColor();
        var r = Math.Clamp((int)Math.Round(RedChannel), 0, 255);
        var g = Math.Clamp((int)Math.Round(GreenChannel), 0, 255);
        var b = Math.Clamp((int)Math.Round(BlueChannel), 0, 255);
        var hex = $"#{r:X2}{g:X2}{b:X2}";

        _suppressLiveEcho = true;
        try
        {
            BackgroundHexText = hex;
            HexInputText = hex;
            CustomColorPreviewBrush = new SolidColorBrush(Color.FromRgb((byte)r, (byte)g, (byte)b));
            RebuildSwatches(hex);
            _store.SetBackgroundColor(hex, StateChangeScope.PreviewOnly, skipHistory: true);
        }
        finally
        {
            _suppressLiveEcho = false;
        }
    }

    public void RefreshFromState(CalendarState state)
    {
        _syncing = true;
        try
        {
            var c = state.Canvas;
            var preset = CanvasPresets.GetById(c.PresetId);
            if (!ReferenceEquals(SelectedPreset, preset))
            {
                SelectedPreset = preset;
            }

            IsSquare = Math.Abs(c.WidthMm - c.HeightMm) < 0.01;
            CanChangeOrientation = !IsSquare;
            IsPortraitActive = !IsSquare && c.Orientation == PaperOrientation.Portrait;
            IsLandscapeActive = !IsSquare && c.Orientation == PaperOrientation.Landscape;
            PortraitButtonText = IsSquare ? "正方形 (固定)" : "縦向き";
            LandscapeButtonText = IsSquare ? "正方形 (固定)" : "横向き";

            var isMm = c.DisplayUnit == DisplayUnit.Mm;
            var unit = isMm ? "mm" : "px";
            IsUnitMm = isMm;
            IsUnitPx = !isMm;
            UnitHeaderText = $"サイズ指定 ({unit})";
            WidthLabelText = $"幅 ({unit})";
            HeightLabelText = $"高さ ({unit})";

            var dispW = isMm
                ? c.WidthMm.ToString("0.#", CultureInfo.InvariantCulture)
                : Units.MmToPx(c.WidthMm, c.Dpi).ToString(CultureInfo.InvariantCulture);
            var dispH = isMm
                ? c.HeightMm.ToString("0.#", CultureInfo.InvariantCulture)
                : Units.MmToPx(c.HeightMm, c.Dpi).ToString(CultureInfo.InvariantCulture);
            _lastDisplayedWidth = dispW;
            _lastDisplayedHeight = dispH;
            WidthInputText = dispW;
            HeightInputText = dispH;

            IsBleed0 = Math.Abs(c.BleedMm) < 1e-6;
            IsBleed3 = Math.Abs(c.BleedMm - 3.0) < 1e-6;
            BleedValueText = c.BleedMm > 0 ? $"+{c.BleedMm:0.#} mm" : "なし (0 mm)";
            BleedHintText = c.BleedMm > 0
                ? $"仕上がり断裁サイズ: {Math.Max(0, c.WidthMm - (c.BleedMm * 2)):F1} × {Math.Max(0, c.HeightMm - (c.BleedMm * 2)):F1} mm（印刷ガイドONで断裁線表示）"
                : "＋3mm切替時は対応プリセット寸法へ自動拡張されます。フチなし写真は用紙端まで描画されます。";

            IsDpi150 = c.Dpi == 150;
            IsDpi300 = c.Dpi == 300;
            IsDpi350 = c.Dpi == 350;

            var safeSize = Units.GetSafeCanvasSize(c.WidthMm, c.HeightMm, c.Dpi);
            OutputPixelsHintText = $"出力ピクセル数: {safeSize.RawW} × {safeSize.RawH} px";
            IsCanvasClamped = safeSize.IsClamped;
            ClampWarningText = $"選択したサイズとDPIは描画上限を超えるため、書き出し時は {safeSize.WidthPx} × {safeSize.HeightPx} px に自動最適化されます。";

            var bgHex = HexColor.Normalize(c.BackgroundColor);
            BackgroundHexText = bgHex;
            HexInputText = bgHex;
            var (r, g, b) = HexColor.ParseRgb(bgHex);
            RedChannel = r;
            GreenChannel = g;
            BlueChannel = b;
            RedChannelText = r.ToString(CultureInfo.InvariantCulture);
            GreenChannelText = g.ToString(CultureInfo.InvariantCulture);
            BlueChannelText = b.ToString(CultureInfo.InvariantCulture);
            CustomColorPreviewBrush = new SolidColorBrush(Color.FromRgb(r, g, b));
            RebuildSwatches(bgHex);
        }
        finally
        {
            _syncing = false;
        }
    }

    private void RebuildSwatches(string activeHex)
    {
        BgSwatches = AppConstants.BgSwatches
            .Select(hex => new ColorSwatchItemViewModel(
                hex,
                string.Equals(hex, activeHex, StringComparison.OrdinalIgnoreCase),
                selected => _store.SetBackgroundColor(selected)))
            .ToArray();
    }

    [RelayCommand]
    private void ResetCanvasSettings()
    {
        _store.ResetCanvasSettings();
        _toast.Show("キャンバス設定を初期値へ戻しました（Ctrl+Zで取消可）");
    }
}
