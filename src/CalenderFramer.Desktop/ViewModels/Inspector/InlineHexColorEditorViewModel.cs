using System.Globalization;
using Avalonia.Media;
using CalenderFramer.Core.Layout;
using CalenderFramer.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels.Inspector;

/// <summary>
/// ポップアップ非依存のインライン HEX + RGB スライダー（任意スウォッチ付き）カラーエディタ ViewModel。
/// </summary>
public sealed partial class InlineHexColorEditorViewModel : ObservableObject
{
    private readonly ToastNotificationService _toast;
    private readonly Action _onBeginTransaction;
    private readonly Action<string> _onLiveChanged;
    private readonly Action<string> _onCommitDiscrete;
    private readonly Action _onCommitTransaction;
    private readonly IReadOnlyList<string>? _swatchHexes;
    private bool _syncing;
    private bool _transactionActive;
    private string _currentHex;

    public bool IsSuppressingEcho { get; private set; }
    public bool HasSwatches => _swatchHexes is { Count: > 0 };

    [ObservableProperty]
    private string _label;

    public bool HasLabel => !string.IsNullOrEmpty(Label);

    [ObservableProperty]
    private bool _isEditorEnabled = true;

    [ObservableProperty]
    private string _hexInputText;

    [ObservableProperty]
    private IBrush _previewBrush;

    [ObservableProperty]
    private IReadOnlyList<ColorSwatchItemViewModel> _swatches = [];

    [ObservableProperty]
    private bool _isRgbExpanded;

    [ObservableProperty]
    private double _redChannel;

    [ObservableProperty]
    private double _greenChannel;

    [ObservableProperty]
    private double _blueChannel;

    [ObservableProperty]
    private string _redChannelText = "0";

    [ObservableProperty]
    private string _greenChannelText = "0";

    [ObservableProperty]
    private string _blueChannelText = "0";

    public InlineHexColorEditorViewModel(
        string label,
        string initialHex,
        ToastNotificationService toast,
        Action onBeginTransaction,
        Action<string> onLiveChanged,
        Action<string> onCommitDiscrete,
        Action onCommitTransaction,
        IReadOnlyList<string>? swatchHexes = null)
    {
        _label = label;
        _toast = toast;
        _onBeginTransaction = onBeginTransaction;
        _onLiveChanged = onLiveChanged;
        _onCommitDiscrete = onCommitDiscrete;
        _onCommitTransaction = onCommitTransaction;
        _swatchHexes = swatchHexes;

        _currentHex = HexColor.Normalize(initialHex);
        _hexInputText = _currentHex;
        var (r, g, b) = HexColor.ParseRgb(_currentHex);
        _redChannel = r;
        _greenChannel = g;
        _blueChannel = b;
        _redChannelText = r.ToString(CultureInfo.InvariantCulture);
        _greenChannelText = g.ToString(CultureInfo.InvariantCulture);
        _blueChannelText = b.ToString(CultureInfo.InvariantCulture);
        _previewBrush = new SolidColorBrush(Color.FromRgb(r, g, b));
        RebuildSwatches(_currentHex);
    }

    partial void OnLabelChanged(string value) => OnPropertyChanged(nameof(HasLabel));

    partial void OnIsEditorEnabledChanged(bool value)
    {
        if (!value)
        {
            IsRgbExpanded = false;
        }
    }

    partial void OnRedChannelChanged(double value)
    {
        RedChannelText = Math.Clamp((int)Math.Round(value), 0, 255).ToString(CultureInfo.InvariantCulture);
        ApplyLiveRgb();
    }

    partial void OnGreenChannelChanged(double value)
    {
        GreenChannelText = Math.Clamp((int)Math.Round(value), 0, 255).ToString(CultureInfo.InvariantCulture);
        ApplyLiveRgb();
    }

    partial void OnBlueChannelChanged(double value)
    {
        BlueChannelText = Math.Clamp((int)Math.Round(value), 0, 255).ToString(CultureInfo.InvariantCulture);
        ApplyLiveRgb();
    }

    [RelayCommand]
    private void ToggleRgbExpanded()
    {
        if (!IsEditorEnabled)
        {
            return;
        }

        IsRgbExpanded = !IsRgbExpanded;
    }

    public void SyncFromState(string hex, string? labelOverride = null, bool enabled = true)
    {
        _syncing = true;
        try
        {
            if (labelOverride is not null)
            {
                Label = labelOverride;
            }

            IsEditorEnabled = enabled;
            var normalized = HexColor.Normalize(hex, _currentHex);
            _currentHex = normalized;
            HexInputText = normalized;

            var (r, g, b) = HexColor.ParseRgb(normalized);
            RedChannel = r;
            GreenChannel = g;
            BlueChannel = b;
            RedChannelText = r.ToString(CultureInfo.InvariantCulture);
            GreenChannelText = g.ToString(CultureInfo.InvariantCulture);
            BlueChannelText = b.ToString(CultureInfo.InvariantCulture);
            PreviewBrush = new SolidColorBrush(Color.FromRgb(r, g, b));
            RebuildSwatches(normalized);
        }
        finally
        {
            _syncing = false;
        }
    }

    public void ApplyHexInput()
    {
        if (_syncing || !IsEditorEnabled)
        {
            return;
        }

        var raw = (HexInputText ?? string.Empty).Trim();
        if (string.Equals(raw, _currentHex, StringComparison.OrdinalIgnoreCase))
        {
            _syncing = true;
            try
            {
                HexInputText = _currentHex;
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
                HexInputText = _currentHex;
            }
            finally
            {
                _syncing = false;
            }

            _toast.Show("カラーは #RRGGBB 形式で入力してください", "warn");
            return;
        }

        var normalized = HexColor.Normalize(raw, _currentHex);
        SyncFromState(normalized);
        _onCommitDiscrete(normalized);
    }

    public void BeginLiveRgb()
    {
        if (!IsEditorEnabled || _transactionActive)
        {
            return;
        }

        _transactionActive = true;
        _onBeginTransaction();
    }

    public void CommitLiveRgb()
    {
        if (!_transactionActive)
        {
            return;
        }

        _transactionActive = false;
        _onCommitTransaction();
    }

    private void ApplyLiveRgb()
    {
        if (_syncing || !IsEditorEnabled)
        {
            return;
        }

        BeginLiveRgb();
        var r = Math.Clamp((int)Math.Round(RedChannel), 0, 255);
        var g = Math.Clamp((int)Math.Round(GreenChannel), 0, 255);
        var b = Math.Clamp((int)Math.Round(BlueChannel), 0, 255);
        var hex = $"#{r:X2}{g:X2}{b:X2}";

        IsSuppressingEcho = true;
        try
        {
            _currentHex = hex;
            HexInputText = hex;
            PreviewBrush = new SolidColorBrush(Color.FromRgb((byte)r, (byte)g, (byte)b));
            RebuildSwatches(hex);
            _onLiveChanged(hex);
        }
        finally
        {
            IsSuppressingEcho = false;
        }
    }

    private void RebuildSwatches(string activeHex)
    {
        if (_swatchHexes is null || _swatchHexes.Count == 0)
        {
            Swatches = [];
            return;
        }

        Swatches = _swatchHexes
            .Select(hex => new ColorSwatchItemViewModel(
                hex,
                string.Equals(hex, activeHex, StringComparison.OrdinalIgnoreCase),
                selected =>
                {
                    if (!IsEditorEnabled)
                    {
                        return;
                    }

                    SyncFromState(selected);
                    _onCommitDiscrete(selected);
                }))
            .ToArray();
    }
}
