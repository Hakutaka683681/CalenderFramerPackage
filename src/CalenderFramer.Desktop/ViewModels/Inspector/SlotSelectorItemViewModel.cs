using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels.Inspector;

public sealed class SlotSelectorItemViewModel
{
    public int SlotIndex { get; }
    public string Label { get; }
    public bool IsActive { get; }
    public IRelayCommand SelectCommand { get; }

    public SlotSelectorItemViewModel(int slotIndex, bool hasPhoto, bool isActive, Action<int> onSelect)
    {
        SlotIndex = slotIndex;
        Label = $"枠{slotIndex + 1}{(hasPhoto ? " ●" : string.Empty)}";
        IsActive = isActive;
        SelectCommand = new RelayCommand(() => onSelect(slotIndex));
    }
}
