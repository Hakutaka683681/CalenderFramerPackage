using CalenderFramer.Application.State;
using CalenderFramer.Core.Calendar;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Models;
using CalenderFramer.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels.Inspector;

public sealed partial class LayoutTabViewModel : ObservableObject, IDisposable
{
    private readonly CalendarStore _store;
    private IDisposable? _subscription;
    private readonly ToastNotificationService _toast;
    private bool _syncing;
    private bool _suppressLiveEcho;
    private bool _layoutSliderTransactionActive;
    private bool _captionTransactionActive;
    private int _captionTargetSheetIndex;
    private bool _coverTextTransactionActive;

    public InlineHexColorEditorViewModel BorderColorEditor { get; }
    public InlineHexColorEditorViewModel CoverTextColorEditor { get; }
    public InlineHexColorEditorViewModel CoverAccentColorEditor { get; }

    [ObservableProperty]
    private bool _isTplPhotoTop = true;

    [ObservableProperty]
    private bool _isTplPhotoBottom;

    [ObservableProperty]
    private bool _isTplPhotoRight;

    [ObservableProperty]
    private bool _isTplPhotoLeft;

    [ObservableProperty]
    private bool _isBordered = true;

    [ObservableProperty]
    private bool _isPhotoBorderless;

    [ObservableProperty]
    private string _borderlessHintText = string.Empty;

    [ObservableProperty]
    private double _photoRatioValue = 0.56;

    [ObservableProperty]
    private string _photoRatioText = "56%";

    [ObservableProperty]
    private double _marginMmValue = 10.0;

    [ObservableProperty]
    private string _marginMmText = "10 mm";

    [ObservableProperty]
    private double _photoRadiusValue;

    [ObservableProperty]
    private string _photoRadiusText = "0 mm";

    [ObservableProperty]
    private bool _canEditPhotoRadius = true;

    [ObservableProperty]
    private double _photoBorderWidthValue;

    [ObservableProperty]
    private string _photoBorderWidthText = "なし";

    [ObservableProperty]
    private IReadOnlyList<CollageOptionItemViewModel> _collageOptions = [];

    [ObservableProperty]
    private bool _isShowPhotoCaption;

    [ObservableProperty]
    private bool _isAutoCaptionFromExif = true;

    [ObservableProperty]
    private bool _isCaptionAlignLeft = true;

    [ObservableProperty]
    private bool _isCaptionAlignCenter;

    [ObservableProperty]
    private bool _isCaptionAlignRight;

    [ObservableProperty]
    private bool _canEditSheetCaption = true;

    [ObservableProperty]
    private string _sheetCaptionLabelText = "シート #1 のキャプション";

    [ObservableProperty]
    private string _sheetCaptionText = string.Empty;

    [ObservableProperty]
    private bool _isCoverEnabled;

    [ObservableProperty]
    private bool _isCoverStylePhotoTop = true;

    [ObservableProperty]
    private bool _isCoverStylePhotoBottom;

    [ObservableProperty]
    private bool _isCoverStyleFullBleed;

    [ObservableProperty]
    private bool _isCoverShowYear = true;

    [ObservableProperty]
    private string _coverYearHintText = string.Empty;

    [ObservableProperty]
    private string _coverYearPlaceholder = string.Empty;

    [ObservableProperty]
    private string _coverYearText = string.Empty;

    [ObservableProperty]
    private string _coverTitleText = string.Empty;

    [ObservableProperty]
    private string _coverSubtitleText = string.Empty;

    [ObservableProperty]
    private bool _isPrintGuidesOn;

    [ObservableProperty]
    private bool _isSafeMargin3 = true;

    [ObservableProperty]
    private bool _isSafeMargin5;

    [ObservableProperty]
    private bool _isShowSeparators = true;

    [ObservableProperty]
    private string _modeAlertText = string.Empty;

    public LayoutTabViewModel(CalendarStore store, ToastNotificationService toast)
    {
        _store = store;
        _toast = toast;

        BorderColorEditor = new InlineHexColorEditorViewModel(
            "枠線カラー",
            store.State.Layout.PhotoBorderColor,
            toast,
            onBeginTransaction: () => _store.BeginTransaction(),
            onLiveChanged: hex => _store.UpdateLayout(l => l.PhotoBorderColor = hex, StateChangeScope.PreviewOnly, skipHistory: true),
            onCommitDiscrete: hex => _store.UpdateLayout(l => l.PhotoBorderColor = hex, StateChangeScope.All),
            onCommitTransaction: () =>
            {
                _store.CommitTransaction(StateChangeScope.ToolbarOnly);
                _store.Notify(StateChangeScope.All);
            },
            swatchHexes: AppConstants.BorderColorSwatches);

        CoverTextColorEditor = new InlineHexColorEditorViewModel(
            "文字色",
            store.State.Cover.TextColor,
            toast,
            onBeginTransaction: () => _store.BeginTransaction(),
            onLiveChanged: hex => _store.UpdateCover(c => c.TextColor = hex, StateChangeScope.PreviewOnly, skipHistory: true),
            onCommitDiscrete: hex => _store.UpdateCover(c => c.TextColor = hex, StateChangeScope.All),
            onCommitTransaction: () =>
            {
                _store.CommitTransaction(StateChangeScope.ToolbarOnly);
                _store.Notify(StateChangeScope.All);
            });

        CoverAccentColorEditor = new InlineHexColorEditorViewModel(
            "アクセント線",
            store.State.Cover.AccentColor,
            toast,
            onBeginTransaction: () => _store.BeginTransaction(),
            onLiveChanged: hex => _store.UpdateCover(c => c.AccentColor = hex, StateChangeScope.PreviewOnly, skipHistory: true),
            onCommitDiscrete: hex => _store.UpdateCover(c => c.AccentColor = hex, StateChangeScope.All),
            onCommitTransaction: () =>
            {
                _store.CommitTransaction(StateChangeScope.ToolbarOnly);
                _store.Notify(StateChangeScope.All);
            });

        RefreshFromState(store.State);
        _subscription = store.Subscribe((state, scope) =>
        {
            if (IsAnyLiveEchoSuppressed() && scope == StateChangeScope.PreviewOnly)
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

    partial void OnIsBorderedChanged(bool value)
    {
        if (_syncing || !value)
        {
            return;
        }

        _store.UpdateLayout(static l => l.PhotoBorderless = false);
    }

    partial void OnIsPhotoBorderlessChanged(bool value)
    {
        if (_syncing || !value)
        {
            return;
        }

        _store.UpdateLayout(static l => l.PhotoBorderless = true);
    }

    partial void OnPhotoRatioValueChanged(double value)
    {
        var rounded = Math.Clamp(Math.Round(value, 2), 0.38, 0.75);
        PhotoRatioText = $"{Math.Round(rounded * 100)}%";
        ApplyLiveLayoutSlider(l => l.PhotoRatio = rounded);
    }

    partial void OnMarginMmValueChanged(double value)
    {
        var rounded = Math.Clamp(Math.Round(value), 4.0, 24.0);
        MarginMmText = $"{rounded:0.#} mm";
        ApplyLiveLayoutSlider(l => l.MarginMm = rounded);
    }

    partial void OnPhotoRadiusValueChanged(double value)
    {
        var rounded = Math.Clamp(Math.Round(value * 2.0) / 2.0, 0.0, 12.0);
        PhotoRadiusText = IsPhotoBorderless ? "0 mm (抑止中)" : $"{rounded:0.#} mm";
        ApplyLiveLayoutSlider(l => l.PhotoRadiusMm = rounded);
    }

    partial void OnPhotoBorderWidthValueChanged(double value)
    {
        var rounded = Math.Clamp(Math.Round(value * 4.0) / 4.0, 0.0, 4.0);
        PhotoBorderWidthText = rounded > 0 ? $"{rounded:0.##} mm" : "なし";
        ApplyLiveLayoutSlider(l => l.PhotoBorderWidthMm = rounded);
    }

    partial void OnIsShowPhotoCaptionChanged(bool value)
    {
        if (_syncing)
        {
            return;
        }

        _store.UpdateLayout(l => l.ShowPhotoCaption = value);
    }

    partial void OnIsAutoCaptionFromExifChanged(bool value)
    {
        if (_syncing)
        {
            return;
        }

        _store.UpdateLayout(l => l.AutoCaptionFromExif = value);
    }

    partial void OnSheetCaptionTextChanged(string value)
    {
        if (_syncing || !CanEditSheetCaption)
        {
            return;
        }

        BeginCaptionEdit();
        _suppressLiveEcho = true;
        try
        {
            _store.UpdateSheetCaption(_captionTargetSheetIndex, value, StateChangeScope.PreviewOnly, skipHistory: true);
        }
        finally
        {
            _suppressLiveEcho = false;
        }
    }

    partial void OnIsCoverEnabledChanged(bool value)
    {
        if (_syncing)
        {
            return;
        }

        _store.UpdateCover(c => c.Enabled = value);
        if (value)
        {
            _store.SelectCover();
        }

        _toast.Show(value ? "表紙シートを有効化しました" : "表紙シートを無効化しました");
    }

    partial void OnIsCoverShowYearChanged(bool value)
    {
        if (_syncing)
        {
            return;
        }

        _store.UpdateCover(c => c.ShowYear = value);
    }

    partial void OnCoverYearTextChanged(string value) =>
        ApplyLiveCoverText((c, v) => c.YearText = v.Length > AppConstants.MaxCoverYearTextLength ? v[..AppConstants.MaxCoverYearTextLength] : v, value);

    partial void OnCoverTitleTextChanged(string value) =>
        ApplyLiveCoverText((c, v) => c.Title = v.Length > AppConstants.MaxCoverTitleLength ? v[..AppConstants.MaxCoverTitleLength] : v, value);

    partial void OnCoverSubtitleTextChanged(string value) =>
        ApplyLiveCoverText((c, v) => c.Subtitle = v.Length > AppConstants.MaxCoverSubtitleLength ? v[..AppConstants.MaxCoverSubtitleLength] : v, value);

    partial void OnIsPrintGuidesOnChanged(bool value)
    {
        if (_syncing)
        {
            return;
        }

        _store.SetShowPrintGuides(value);
    }

    partial void OnIsShowSeparatorsChanged(bool value)
    {
        if (_syncing)
        {
            return;
        }

        _store.UpdateLayout(l => l.ShowSeparators = value);
    }

    [RelayCommand]
    private void SetTemplate(string key)
    {
        var next = EnumWireExtensions.ParseLayoutTemplateId(key);
        if (_store.State.Layout.TemplateId == next)
        {
            return;
        }

        _store.UpdateLayout(l => l.TemplateId = next);
    }

    [RelayCommand]
    private void SetCaptionAlign(string key)
    {
        var next = EnumWireExtensions.ParseHorizontalTextAlign(key, HorizontalTextAlign.Left);
        if (_store.State.Layout.CaptionAlign == next)
        {
            return;
        }

        _store.UpdateLayout(l => l.CaptionAlign = next);
    }

    [RelayCommand]
    private void SetCoverStyle(string key)
    {
        var next = EnumWireExtensions.ParseCoverLayoutStyle(key);
        if (_store.State.Cover.LayoutStyle == next)
        {
            return;
        }

        _store.UpdateCover(c => c.LayoutStyle = next);
    }

    [RelayCommand]
    private void FocusCover()
    {
        _store.SelectCover();
    }

    [RelayCommand]
    private void SetSafeMargin(string key)
    {
        var mm = string.Equals(key, "5", StringComparison.Ordinal) ? 5.0 : 3.0;
        _store.SetSafeMarginMm(mm);
    }

    public void BeginLayoutSliderTransaction()
    {
        if (!_layoutSliderTransactionActive)
        {
            _layoutSliderTransactionActive = true;
            _store.BeginTransaction();
        }
    }

    public void CommitLayoutSliderTransaction()
    {
        if (!_layoutSliderTransactionActive)
        {
            return;
        }

        _layoutSliderTransactionActive = false;
        _store.CommitTransaction(StateChangeScope.ToolbarOnly);
        _store.Notify(StateChangeScope.SheetListOnly);
        _store.Notify(StateChangeScope.Inspector);
    }

    public void BeginCaptionEdit()
    {
        if (!_captionTransactionActive)
        {
            _captionTransactionActive = true;
            _captionTargetSheetIndex = Math.Clamp(_store.State.SelectedSheetIndex, 0, Math.Max(0, _store.State.Sheets.Count - 1));
            _store.BeginTransaction();
        }
    }

    public void CommitCaptionEdit()
    {
        if (!_captionTransactionActive)
        {
            return;
        }

        _captionTransactionActive = false;
        _store.CommitTransaction(StateChangeScope.ToolbarOnly);
        _store.Notify(StateChangeScope.Inspector);
    }

    public void BeginCoverTextEdit()
    {
        if (!_coverTextTransactionActive)
        {
            _coverTextTransactionActive = true;
            _store.BeginTransaction();
        }
    }

    public void CommitCoverTextEdit()
    {
        if (!_coverTextTransactionActive)
        {
            return;
        }

        _coverTextTransactionActive = false;
        _store.CommitTransaction(StateChangeScope.ToolbarOnly);
        _store.Notify(StateChangeScope.SheetListOnly);
    }

    public void RefreshFromState(CalendarState state)
    {
        _syncing = true;
        try
        {
            var lay = state.Layout;
            IsTplPhotoTop = lay.TemplateId == LayoutTemplateId.PhotoTop;
            IsTplPhotoBottom = lay.TemplateId == LayoutTemplateId.PhotoBottom;
            IsTplPhotoRight = lay.TemplateId == LayoutTemplateId.PhotoRight;
            IsTplPhotoLeft = lay.TemplateId == LayoutTemplateId.PhotoLeft;

            IsPhotoBorderless = lay.PhotoBorderless;
            IsBordered = !lay.PhotoBorderless;
            BorderlessHintText = lay.PhotoBorderless
                ? "選択中の配置方向に合わせ、写真枠が用紙端まで隙間なく配置されます。"
                : "用紙外周の余白内に写真枠とカレンダーを配置します。";

            PhotoRatioValue = Math.Clamp(lay.PhotoRatio, 0.38, 0.75);
            PhotoRatioText = $"{Math.Round(PhotoRatioValue * 100)}%";

            MarginMmValue = Math.Clamp(lay.MarginMm, 4.0, 24.0);
            MarginMmText = $"{MarginMmValue:0.#} mm";

            CanEditPhotoRadius = !lay.PhotoBorderless;
            PhotoRadiusValue = Math.Clamp(lay.PhotoRadiusMm, 0.0, 12.0);
            PhotoRadiusText = lay.PhotoBorderless ? "0 mm (抑止中)" : $"{PhotoRadiusValue:0.#} mm";

            PhotoBorderWidthValue = Math.Clamp(lay.PhotoBorderWidthMm, 0.0, 4.0);
            PhotoBorderWidthText = PhotoBorderWidthValue > 0 ? $"{PhotoBorderWidthValue:0.##} mm" : "なし";
            BorderColorEditor.SyncFromState(lay.PhotoBorderColor);

            CollageOptions = CollagePresets.Ordered
                .Select(cp => new CollageOptionItemViewModel(
                    cp.Id,
                    cp.Label,
                    cp.FullLabel,
                    lay.CollagePreset == cp.Id,
                    selectedId =>
                    {
                        if (_store.State.Layout.CollagePreset == selectedId)
                        {
                            return;
                        }

                        var preset = CollagePresets.GetById(selectedId);
                        _store.UpdateLayout(l => l.CollagePreset = selectedId);
                        _toast.Show($"コラージュ配置を「{preset.FullLabel}」に変更しました");
                    }))
                .ToArray();

            IsShowPhotoCaption = lay.ShowPhotoCaption;
            IsAutoCaptionFromExif = lay.AutoCaptionFromExif;
            IsCaptionAlignLeft = lay.CaptionAlign == HorizontalTextAlign.Left;
            IsCaptionAlignCenter = lay.CaptionAlign == HorizontalTextAlign.Center;
            IsCaptionAlignRight = lay.CaptionAlign == HorizontalTextAlign.Right;

            var isEditingCover = _store.IsEditingCover;
            CanEditSheetCaption = !isEditingCover;
            var safeIdx = state.Sheets.Count > 0
                ? Math.Clamp(state.SelectedSheetIndex, 0, state.Sheets.Count - 1)
                : 0;
            SheetCaptionLabelText = isEditingCover
                ? "表紙では非表示（シート編集時に反映）"
                : $"シート #{safeIdx + 1} のキャプション";
            SheetCaptionText = state.Sheets.Count > 0 ? state.Sheets[safeIdx].Caption : string.Empty;

            var cov = state.Cover;
            IsCoverEnabled = cov.Enabled;
            IsCoverStylePhotoTop = cov.LayoutStyle == CoverLayoutStyle.PhotoTop;
            IsCoverStylePhotoBottom = cov.LayoutStyle == CoverLayoutStyle.PhotoBottom;
            IsCoverStyleFullBleed = cov.LayoutStyle == CoverLayoutStyle.FullBleedOverlay;
            IsCoverShowYear = cov.ShowYear;

            var periodLabel = CalendarGenerator.GetPeriodLabel(state.Year, state.StartMonth);
            CoverYearHintText = $"年号表記（空欄で自動: {periodLabel}）";
            CoverYearPlaceholder = periodLabel;
            CoverYearText = cov.YearText;
            CoverTitleText = cov.Title;
            CoverSubtitleText = cov.Subtitle;

            var isFullBleed = cov.LayoutStyle == CoverLayoutStyle.FullBleedOverlay;
            CoverTextColorEditor.SyncFromState(
                cov.TextColor,
                labelOverride: isFullBleed ? "文字色 (白固定)" : "文字色",
                enabled: !isFullBleed);
            CoverAccentColorEditor.SyncFromState(cov.AccentColor);

            IsPrintGuidesOn = state.View.ShowPrintGuides;
            IsSafeMargin3 = Math.Abs(state.View.SafeMarginMm - 5.0) > 0.5;
            IsSafeMargin5 = !IsSafeMargin3;

            IsShowSeparators = lay.ShowSeparators;
            ModeAlertText = $"現在の方式（{LabelPresets.ModeSpecs[state.Mode].Label}）に合わせて、各シート内のカレンダーブロック数が自動的に最適配置されます。";
        }
        finally
        {
            _syncing = false;
        }
    }

    private void ApplyLiveLayoutSlider(Action<LayoutConfig> mutator)
    {
        if (_syncing)
        {
            return;
        }

        BeginLayoutSliderTransaction();
        _suppressLiveEcho = true;
        try
        {
            _store.UpdateLayout(mutator, StateChangeScope.PreviewOnly, skipHistory: true);
        }
        finally
        {
            _suppressLiveEcho = false;
        }
    }

    private void ApplyLiveCoverText(Action<CoverConfig, string> setter, string value)
    {
        if (_syncing)
        {
            return;
        }

        BeginCoverTextEdit();
        _suppressLiveEcho = true;
        try
        {
            _store.UpdateCover(c => setter(c, value ?? string.Empty), StateChangeScope.PreviewOnly, skipHistory: true);
        }
        finally
        {
            _suppressLiveEcho = false;
        }
    }

    private bool IsAnyLiveEchoSuppressed() =>
        _suppressLiveEcho
        || BorderColorEditor.IsSuppressingEcho
        || CoverTextColorEditor.IsSuppressingEcho
        || CoverAccentColorEditor.IsSuppressingEcho;

    [RelayCommand]
    private void ResetLayoutSettings()
    {
        _store.ResetLayoutSettings();
        _toast.Show("レイアウト設定を初期値へ戻しました（Ctrl+Zで取消可）");
    }

    [RelayCommand]
    private void ResetCoverSettings()
    {
        _store.ResetCoverSettings(alsoClearCoverPhoto: false);
        _toast.Show("表紙設定を初期値へ戻しました（表紙写真は保持・Ctrl+Zで取消可）");
    }
}
