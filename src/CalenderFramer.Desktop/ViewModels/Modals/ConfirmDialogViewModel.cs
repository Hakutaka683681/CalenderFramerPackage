using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels.Modals;

/// <summary>
/// 破壊的操作（全割当クリア・プール全削除・新規プロジェクト初期化等）用のダークテーマ統一確認ダイアログ VM（PKG-02）。
/// </summary>
public sealed partial class ConfirmDialogViewModel : ObservableObject
{
    private static readonly IBrush PrimaryBg = new SolidColorBrush(Color.Parse("#38BDF8"));
    private static readonly IBrush PrimaryFg = new SolidColorBrush(Color.Parse("#082F49"));
    private static readonly IBrush DangerBg = new SolidColorBrush(Color.Parse("#EF4444"));
    private static readonly IBrush DangerFg = new SolidColorBrush(Color.Parse("#FFFFFF"));

    private TaskCompletionSource<bool>? _pending;

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _message = string.Empty;

    [ObservableProperty]
    private string _confirmLabel = "実行";

    [ObservableProperty]
    private IBrush _confirmBackground = PrimaryBg;

    [ObservableProperty]
    private IBrush _confirmForeground = PrimaryFg;

    public Task<bool> ShowAsync(string title, string message, string confirmLabel = "実行", bool isDanger = false)
    {
        _pending?.TrySetResult(false);
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending = tcs;

        Title = title;
        Message = message;
        ConfirmLabel = confirmLabel;
        ConfirmBackground = isDanger ? DangerBg : PrimaryBg;
        ConfirmForeground = isDanger ? DangerFg : PrimaryFg;
        IsOpen = true;
        return tcs.Task;
    }

    [RelayCommand]
    public void Confirm()
    {
        IsOpen = false;
        var tcs = _pending;
        _pending = null;
        tcs?.TrySetResult(true);
    }

    [RelayCommand]
    public void Cancel()
    {
        IsOpen = false;
        var tcs = _pending;
        _pending = null;
        tcs?.TrySetResult(false);
    }
}
