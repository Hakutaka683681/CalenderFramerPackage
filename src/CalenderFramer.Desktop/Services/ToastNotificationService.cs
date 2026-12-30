using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Threading;

namespace CalenderFramer.Desktop.Services;

public sealed class ToastNotificationService
{
    private static readonly IBrush OkBrush = new SolidColorBrush(Color.Parse("#22C55E"));
    private static readonly IBrush WarnBrush = new SolidColorBrush(Color.Parse("#F59E0B"));
    private static readonly IBrush ErrorBrush = new SolidColorBrush(Color.Parse("#EF4444"));

    public ObservableCollection<ToastItem> Items { get; } = [];

    public void Show(
        string message,
        string level = "ok",
        int durationMs = 3600,
        string? actionLabel = null,
        Action? actionCallback = null)
    {
        var brush = level switch
        {
            "warn" => WarnBrush,
            "error" => ErrorBrush,
            _ => OkBrush
        };
        var id = Guid.NewGuid();
        var item = new ToastItem(
            id,
            message,
            brush,
            actionLabel,
            actionCallback is not null
                ? () =>
                {
                    RemoveById(id);
                    actionCallback();
                }
                : null);

        Dispatcher.UIThread.Post(() =>
        {
            Items.Add(item);
            _ = RemoveAfterDelayAsync(item.Id, durationMs);
        });
    }

    private void RemoveById(Guid id)
    {
        Dispatcher.UIThread.Post(() =>
        {
            var existing = Items.FirstOrDefault(x => x.Id == id);
            if (existing is not null)
            {
                Items.Remove(existing);
            }
        });
    }

    private async Task RemoveAfterDelayAsync(Guid id, int durationMs)
    {
        await Task.Delay(Math.Max(800, durationMs));
        RemoveById(id);
    }
}
