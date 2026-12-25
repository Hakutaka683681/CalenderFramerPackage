using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels;

public sealed class PhotoPoolItemViewModel
{
    public string Id { get; }
    public string Name { get; }
    public string DimensionsText { get; }
    public string ExifBadgeText { get; }
    public bool HasExifDate => !string.IsNullOrEmpty(ExifBadgeText);
    public Bitmap? Thumbnail { get; }
    public IRelayCommand AssignCommand { get; }
    public IRelayCommand DeleteCommand { get; }

    public PhotoPoolItemViewModel(
        string id,
        string name,
        string dimensionsText,
        string exifBadgeText,
        Bitmap? thumbnail,
        Action assignAction,
        Action deleteAction)
    {
        Id = id;
        Name = name;
        DimensionsText = dimensionsText;
        ExifBadgeText = exifBadgeText;
        Thumbnail = thumbnail;
        AssignCommand = new RelayCommand(assignAction);
        DeleteCommand = new RelayCommand(deleteAction);
    }
}
