using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels.Modals;

public sealed class TemplateCardItemViewModel
{
    public string Id { get; }
    public string Name { get; }
    public string Description { get; }
    public bool IsBuiltin { get; }
    public IRelayCommand ApplyCommand { get; }
    public IRelayCommand? DeleteCommand { get; }

    public TemplateCardItemViewModel(
        string id,
        string name,
        string description,
        bool isBuiltin,
        Action applyAction,
        Action? deleteAction = null)
    {
        Id = id;
        Name = name;
        Description = description;
        IsBuiltin = isBuiltin;
        ApplyCommand = new RelayCommand(applyAction);
        DeleteCommand = deleteAction is not null ? new RelayCommand(deleteAction) : null;
    }
}
