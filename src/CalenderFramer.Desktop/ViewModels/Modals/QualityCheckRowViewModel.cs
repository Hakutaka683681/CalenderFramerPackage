using Avalonia.Media;
using CalenderFramer.Core.Models;
using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels.Modals;

public sealed class QualityCheckRowViewModel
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

    public string Title { get; }
    public string Detail { get; }
    public string BadgeText { get; }
    public IBrush BadgeBackground { get; }
    public IBrush BadgeBorder { get; }
    public IBrush BadgeForeground { get; }
    public IRelayCommand JumpCommand { get; }

    public QualityCheckRowViewModel(QualityCheckItem item, Action<QualityCheckItem> onJump)
    {
        Title = item.Title;
        Detail = item.Detail;
        BadgeText = item.BadgeText;
        (BadgeBackground, BadgeBorder, BadgeForeground) = item.Level switch
        {
            DpiStatusLevel.Danger => (DangerBg, DangerBorder, DangerFg),
            DpiStatusLevel.Warn => (WarnBg, WarnBorder, WarnFg),
            _ => (OkBg, OkBorder, OkFg)
        };
        JumpCommand = new RelayCommand(() => onJump(item));
    }
}
