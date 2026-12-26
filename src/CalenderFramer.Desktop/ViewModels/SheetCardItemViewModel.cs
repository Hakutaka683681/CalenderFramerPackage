using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels;

public sealed class SheetCardItemViewModel
{
    public bool IsCover { get; }
    public int SheetIndex { get; }
    public string Title { get; }
    public string Subtitle { get; }
    public string EmptyLabel { get; }
    public bool IsActive { get; }
    public bool HasAnyPhoto { get; }
    public string? CardToolTip { get; }
    public Bitmap? Thumbnail { get; }
    public bool HasThumbnail => Thumbnail is not null;
    public IBrush DpiDotBrush { get; }
    public IBrush CardBackground { get; }
    public IBrush CardBorderBrush { get; }
    public IRelayCommand SelectCommand { get; }

    public SheetCardItemViewModel(
        bool isCover,
        int sheetIndex,
        string title,
        string subtitle,
        string emptyLabel,
        bool isActive,
        bool hasAnyPhoto,
        string? cardToolTip,
        Bitmap? thumbnail,
        IBrush dpiDotBrush,
        IBrush cardBackground,
        IBrush cardBorderBrush,
        Action selectAction)
    {
        IsCover = isCover;
        SheetIndex = sheetIndex;
        Title = title;
        Subtitle = subtitle;
        EmptyLabel = emptyLabel;
        IsActive = isActive;
        HasAnyPhoto = hasAnyPhoto;
        CardToolTip = cardToolTip;
        Thumbnail = thumbnail;
        DpiDotBrush = dpiDotBrush;
        CardBackground = cardBackground;
        CardBorderBrush = cardBorderBrush;
        SelectCommand = new RelayCommand(selectAction);
    }
}
