using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels;

public sealed class MissingPhotoItemViewModel
{
    public string PhotoId { get; }
    public string DisplayName { get; }
    public string MissingHint { get; }
    public IRelayCommand RelinkCommand { get; }
    public IRelayCommand SkipCommand { get; }

    public MissingPhotoItemViewModel(
        string photoId,
        string displayName,
        string missingHint,
        Action relinkAction,
        Action skipAction)
    {
        PhotoId = photoId;
        DisplayName = displayName;
        MissingHint = missingHint;
        RelinkCommand = new RelayCommand(relinkAction);
        SkipCommand = new RelayCommand(skipAction);
    }
}
