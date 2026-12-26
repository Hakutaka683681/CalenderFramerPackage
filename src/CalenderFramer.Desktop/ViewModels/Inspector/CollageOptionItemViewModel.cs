using CalenderFramer.Core.Models;
using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels.Inspector;

public sealed class CollageOptionItemViewModel
{
    public CollagePresetId Id { get; }
    public string Label { get; }
    public string FullLabel { get; }
    public bool IsActive { get; }
    public IRelayCommand SelectCommand { get; }

    public CollageOptionItemViewModel(
        CollagePresetId id,
        string label,
        string fullLabel,
        bool isActive,
        Action<CollagePresetId> onSelect)
    {
        Id = id;
        Label = label;
        FullLabel = fullLabel;
        IsActive = isActive;
        SelectCommand = new RelayCommand(() => onSelect(id));
    }
}
