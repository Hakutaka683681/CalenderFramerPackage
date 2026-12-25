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

    public void Show(string message, string level = "ok", int durationMs = 3600)
    {
        var brush = level switch
        {
            "warn" => WarnBrush,
            "error" => ErrorBrush,
            _ => OkBrush
        };
        var item = new ToastItem(Guid.NewGuid(), message, brush);

        Dispatcher.UIThread.Post(() =>
        {
            Items.Add(item);
            _ = RemoveAfterDelayAsync(item.Id, durationMs);
        });
    }

    private async Task RemoveAfterDelayAsync(Guid id, int durationMs)
    {
        await Task.Delay(Math.Max(800, durationMs));
        Dispatcher.UIThread.Post(() =>
        {
            var existing = Items.FirstOrDefault(x => x.Id == id);
            if (existing is not null)
            {
                Items.Remove(existing);
            }
        });
    }
}
