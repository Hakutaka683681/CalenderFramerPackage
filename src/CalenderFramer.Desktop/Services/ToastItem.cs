using Avalonia.Media;

namespace CalenderFramer.Desktop.Services;

public sealed record ToastItem(Guid Id, string Message, IBrush AccentBrush);
