using System.Collections.ObjectModel;
using CalenderFramer.Application.State;
using CalenderFramer.Core.Models;
using CalenderFramer.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels;

public sealed partial class PhotoPoolViewModel : ObservableObject, IDisposable
{
    private readonly CalendarStore _store;
    private readonly ThumbnailCacheService _thumbnailCache;
    private readonly ToastNotificationService _toast;
    private readonly Func<Task> _addPhotosAction;
    private readonly IDisposable _subscription;
    private bool _disposed;

    [ObservableProperty]
    private string _headerTitle = "写真プール (0枚)";

    public ObservableCollection<PhotoPoolItemViewModel> Items { get; } = [];

    public PhotoPoolViewModel(
        CalendarStore store,
        ThumbnailCacheService thumbnailCache,
        ToastNotificationService toast,
        Func<Task> addPhotosAction)
    {
        _store = store;
        _thumbnailCache = thumbnailCache;
        _toast = toast;
        _addPhotosAction = addPhotosAction;

        RefreshFromState(store.State);
        _subscription = store.Subscribe((state, scope) =>
        {
            if (scope == StateChangeScope.All)
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(() => RefreshFromState(state));
            }
        });
    }

    [RelayCommand]
    private async Task AddPhotosAsync()
    {
        await _addPhotosAction();
    }

    [RelayCommand]
    private void ExifAutoAssign()
    {
        var res = _store.AutoAssignByExifMonth();
        if (res.Assigned > 0)
        {
            _toast.Show($"EXIF撮影月から {res.Assigned} 枚を対応する月へ割り当てました（Ctrl+Zで取消可）");
        }
        else if (res.TotalWithExif == 0)
        {
            _toast.Show("EXIF撮影日情報を含むJPEG写真がプールに見つかりません", "warn");
        }
        else
        {
            _toast.Show("EXIF月に一致する空き枠が見つかりませんでした", "warn");
        }
    }

    public void RefreshFromState(CalendarState state)
    {
        HeaderTitle = $"写真プール ({state.PhotoOrder.Count}枚)";
        Items.Clear();

        foreach (var id in state.PhotoOrder)
        {
            if (!state.PhotoAssets.TryGetValue(id, out var asset))
            {
                continue;
            }

            var capturedId = asset.Id;
            var exifText = !string.IsNullOrEmpty(asset.ExifDate?.DateStr)
                ? $"📅 {asset.ExifDate.DateStr}"
                : string.Empty;

            Items.Add(new PhotoPoolItemViewModel(
                id: capturedId,
                name: asset.Name,
                dimensionsText: $"{asset.NaturalWidth} × {asset.NaturalHeight} px",
                exifBadgeText: exifText,
                thumbnail: _thumbnailCache.GetOrLoad(capturedId),
                assignAction: () => AssignToCurrentTarget(capturedId),
                deleteAction: () => _store.RemovePhotoAsset(capturedId)));
        }

        _thumbnailCache.PruneEvicted(state);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _subscription.Dispose();
    }

    private void AssignToCurrentTarget(string photoId)
    {
        if (_store.IsEditingCover)
        {
            _store.AssignPhotoToCover(photoId);
            _toast.Show("表紙に配置しました");
        }
        else
        {
            var slotIdx = _store.GetActiveSlotIndex();
            _store.AssignPhotoToSheet(_store.State.SelectedSheetIndex, photoId, slotIdx);
            _toast.Show($"シート #{_store.State.SelectedSheetIndex + 1}{(slotIdx > 0 ? $" 枠{slotIdx + 1}" : string.Empty)} に配置しました");
        }
    }
}
