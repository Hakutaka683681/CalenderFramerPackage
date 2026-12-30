using Avalonia.Media;
using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.Services;

public sealed class ToastItem
{
    public Guid Id { get; }
    public string Message { get; }
    public IBrush AccentBrush { get; }
    public string ActionLabel { get; }
    public bool HasAction => !string.IsNullOrEmpty(ActionLabel) && ActionCommand is not null;
    public IRelayCommand? ActionCommand { get; }

    public ToastItem(
        Guid id,
        string message,
        IBrush accentBrush,
        string? actionLabel = null,
        Action? actionCallback = null)
    {
        Id = id;
        Message = message;
        AccentBrush = accentBrush;
        ActionLabel = actionLabel ?? string.Empty;
        ActionCommand = actionCallback is not null ? new RelayCommand(actionCallback) : null;
    }
}
