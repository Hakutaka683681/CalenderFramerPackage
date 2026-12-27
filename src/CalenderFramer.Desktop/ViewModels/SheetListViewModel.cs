using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CalenderFramer.Application.State;
using CalenderFramer.Core.Calendar;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Desktop.Services;
using CalenderFramer.Infrastructure.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels;

public sealed partial class SheetListViewModel : ObservableObject
{
    private static readonly IBrush DotNone = new SolidColorBrush(Color.Parse("#475569"));
    private static readonly IBrush DotOk = new SolidColorBrush(Color.Parse("#22C55E"));
    private static readonly IBrush DotWarn = new SolidColorBrush(Color.Parse("#F59E0B"));
    private static readonly IBrush DotDanger = new SolidColorBrush(Color.Parse("#EF4444"));

    private static readonly IBrush CardBgNormal = new SolidColorBrush(Color.Parse("#273449"));
    private static readonly IBrush CardBgActive = new SolidColorBrush(Color.Parse("#1A38BDF8"));
    private static readonly IBrush CardBgCover = new SolidColorBrush(Color.Parse("#240EA5E9"));
    private static readonly IBrush CardBorderNormal = new SolidColorBrush(Color.Parse("#334155"));
    private static readonly IBrush CardBorderCover = new SolidColorBrush(Color.Parse("#7A38BDF8"));
    private static readonly IBrush CardBorderActive = new SolidColorBrush(Color.Parse("#38BDF8"));

    private readonly CalendarStore _store;
    private readonly SkiaImageLoader _imageLoader;
    private readonly ToastNotificationService _toast;
    private readonly Func<IReadOnlyList<string>, PhotoDropTarget, Task> _loadAndAssignFilesAction;
    private readonly Dictionary<string, Bitmap> _thumbnailBitmaps = new(StringComparer.Ordinal);

    [ObservableProperty]
    private string _headerTitle = "シート一覧 (12枚)";

    [ObservableProperty]
    private bool _showQuickEnableCover = true;

    public ObservableCollection<SheetCardItemViewModel> Cards { get; } = [];

    public SheetListViewModel(
        CalendarStore store,
        SkiaImageLoader imageLoader,
        ToastNotificationService toast,
        Func<IReadOnlyList<string>, PhotoDropTarget, Task> loadAndAssignFilesAction)
    {
        _store = store;
        _imageLoader = imageLoader;
        _toast = toast;
        _loadAndAssignFilesAction = loadAndAssignFilesAction;

        RefreshFromState(store.State);
        store.Subscribe((state, scope) =>
        {
            if (scope is StateChangeScope.All or StateChangeScope.SheetListOnly)
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(() => RefreshFromState(state));
            }
        });
    }

    [RelayCommand]
    private void AutoAssign()
    {
        var count = _store.AutoAssignAllFromPool();
        if (count > 0)
        {
            _toast.Show($"{count}枚の空きシートに写真を割り当てました");
        }
        else
        {
            _toast.Show("割り当て可能な空きシートまたは写真がありません", "warn");
        }
    }

    [RelayCommand]
    private void QuickEnableCover()
    {
        _store.UpdateCover(static c => c.Enabled = true);
        _store.SelectCover();
        _store.SetActiveTab(InspectorTab.Layout);
        _toast.Show("表紙シートを有効化しました");
    }

    public void HandleSheetSwap(int fromIndex, int toIndex)
    {
        if (fromIndex == toIndex)
        {
            return;
        }

        if (_store.SwapSheetPhotos(fromIndex, toIndex))
        {
            _toast.Show($"シート #{fromIndex + 1} と #{toIndex + 1} の写真を入れ替えました");
        }
    }

    public void HandlePoolPhotoDrop(SheetCardItemViewModel card, string photoId)
    {
        if (string.IsNullOrEmpty(photoId) || !_store.State.PhotoAssets.ContainsKey(photoId))
        {
            return;
        }

        if (card.IsCover)
        {
            _store.AssignPhotoToCover(photoId);
            _store.SelectCover();
            _toast.Show("表紙に写真を配置しました");
            return;
        }

        var targetSlot = card.SheetIndex == _store.State.SelectedSheetIndex
            ? _store.GetActiveSlotIndex()
            : 0;
        _store.AssignPhotoToSheet(card.SheetIndex, photoId, targetSlot);
        _store.SelectSheet(card.SheetIndex);
        _toast.Show($"シート #{card.SheetIndex + 1}{(targetSlot > 0 ? $" 枠{targetSlot + 1}" : string.Empty)} に写真を配置しました");
    }

    public async Task HandleFilesDropAsync(SheetCardItemViewModel card, IReadOnlyList<string> filePaths)
    {
        if (filePaths.Count == 0)
        {
            return;
        }

        PhotoDropTarget target;
        if (card.IsCover)
        {
            target = PhotoDropTarget.ForCover();
        }
        else
        {
            var targetSlot = card.SheetIndex == _store.State.SelectedSheetIndex
                ? _store.GetActiveSlotIndex()
                : 0;
            target = PhotoDropTarget.ForSheet(card.SheetIndex, targetSlot);
        }

        await _loadAndAssignFilesAction(filePaths, target);
    }

    public void RefreshFromState(CalendarState state)
    {
        var isCoverOn = state.Cover.Enabled;
        var isCoverActive = _store.IsEditingCover;
        var totalPages = state.Sheets.Count + (isCoverOn ? 1 : 0);

        HeaderTitle = isCoverOn
            ? $"シート一覧 (表紙+{state.Sheets.Count}枚 / 計{totalPages})"
            : $"シート一覧 ({state.Sheets.Count}枚)";
        ShowQuickEnableCover = !isCoverOn;

        Cards.Clear();

        if (isCoverOn)
        {
            PhotoAssetMeta? coverAsset = null;
            if (!string.IsNullOrEmpty(state.Cover.PhotoId))
            {
                state.PhotoAssets.TryGetValue(state.Cover.PhotoId, out coverAsset);
            }

            var coverDot = DotNone;
            var coverSub = "表紙写真未設定";
            if (coverAsset is not null)
            {
                var cg = CoverLayoutCalculator.Compute(state.Canvas, state.Layout, state.Cover, state.Label, state.Year, state.StartMonth);
                var cp = PhotoTransformMath.ComputePlacement(cg.PhotoFrame, coverAsset.NaturalWidth, coverAsset.NaturalHeight, state.Cover.PhotoTransform);
                coverDot = ToBrush(PhotoTransformMath.GetDpiStatus(cp.EffectiveDpi, state.Canvas.Dpi).Level);
                coverSub = coverAsset.Name;
            }

            Cards.Add(new SheetCardItemViewModel(
                isCover: true,
                sheetIndex: -1,
                title: CalendarGenerator.GetPeriodLabel(state.Year, state.StartMonth),
                subtitle: coverSub,
                emptyLabel: "表紙",
                isActive: isCoverActive,
                hasAnyPhoto: coverAsset is not null,
                cardToolTip: "写真やファイルをドロップして表紙に配置",
                thumbnail: coverAsset is not null ? GetOrLoadThumbnail(coverAsset.Id) : null,
                dpiDotBrush: coverDot,
                cardBackground: isCoverActive ? CardBgActive : CardBgCover,
                cardBorderBrush: isCoverActive ? CardBorderActive : CardBorderCover,
                selectAction: () => _store.SelectCover()));
        }

        var slotCount = CollagePresets.GetById(state.Layout.CollagePreset).SlotCount;
        foreach (var sheet in state.Sheets)
        {
            var geom = LayoutEngine.ComputeSheetLayout(state.Canvas, state.Layout, state.Mode, sheet.Months, state.Label);
            PhotoAssetMeta? thumbAsset = null;
            var filledCount = 0;
            var worstRank = 0; // 0=none, 1=ok, 2=warn, 3=danger

            for (var si = 0; si < slotCount; si++)
            {
                var sd = SlotAccessor.GetSlot(sheet, si);
                if (string.IsNullOrEmpty(sd.PhotoId) || !state.PhotoAssets.TryGetValue(sd.PhotoId, out var slotAsset))
                {
                    continue;
                }

                filledCount++;
                thumbAsset ??= slotAsset;
                var frame = (si < geom.PhotoSlots.Count ? geom.PhotoSlots[si] : geom.PhotoSlots[0]).Frame;
                var place = PhotoTransformMath.ComputePlacement(frame, slotAsset.NaturalWidth, slotAsset.NaturalHeight, sd.PhotoTransform);
                var level = PhotoTransformMath.GetDpiStatus(place.EffectiveDpi, state.Canvas.Dpi).Level;
                var rank = level switch
                {
                    DpiStatusLevel.Danger => 3,
                    DpiStatusLevel.Warn => 2,
                    _ => 1
                };
                if (rank > worstRank)
                {
                    worstRank = rank;
                }
            }

            var isActive = !isCoverActive && sheet.SheetIndex == state.SelectedSheetIndex;
            var dotBrush = worstRank switch
            {
                3 => DotDanger,
                2 => DotWarn,
                1 => DotOk,
                _ => DotNone
            };
            var subText = filledCount == 0
                ? "写真未設定"
                : (slotCount > 1 ? $"{filledCount}/{slotCount}枠 · {thumbAsset!.Name}" : thumbAsset!.Name);
            var idx = sheet.SheetIndex;

            Cards.Add(new SheetCardItemViewModel(
                isCover: false,
                sheetIndex: idx,
                title: $"#{idx + 1} {LabelFormatter.GetSheetShortTitle(sheet.Months, state.Label, state.Year, state.StartMonth)}",
                subtitle: subText,
                emptyLabel: "空",
                isActive: isActive,
                hasAnyPhoto: filledCount > 0,
                cardToolTip: filledCount > 0 ? "ドラッグして他のシートと写真を入れ替えます" : "写真やファイルをドロップして配置",
                thumbnail: thumbAsset is not null ? GetOrLoadThumbnail(thumbAsset.Id) : null,
                dpiDotBrush: dotBrush,
                cardBackground: isActive ? CardBgActive : CardBgNormal,
                cardBorderBrush: isActive ? CardBorderActive : CardBorderNormal,
                selectAction: () => _store.SelectSheet(idx)));
        }

        PruneEvictedThumbnails(state);
    }

    private void PruneEvictedThumbnails(CalendarState state)
    {
        List<string>? toRemove = null;
        foreach (var (id, bmp) in _thumbnailBitmaps)
        {
            if (!state.PhotoAssets.ContainsKey(id) && _imageLoader.GetThumbnailPngBytes(id) is null)
            {
                bmp.Dispose();
                toRemove ??= [];
                toRemove.Add(id);
            }
        }

        if (toRemove is not null)
        {
            foreach (var id in toRemove)
            {
                _thumbnailBitmaps.Remove(id);
            }
        }
    }

    private Bitmap? GetOrLoadThumbnail(string photoId)
    {
        if (_thumbnailBitmaps.TryGetValue(photoId, out var existing))
        {
            return existing;
        }

        var bytes = _imageLoader.GetThumbnailPngBytes(photoId);
        if (bytes is null || bytes.Length == 0)
        {
            return null;
        }

        using var ms = new MemoryStream(bytes);
        var bmp = new Bitmap(ms);
        _thumbnailBitmaps[photoId] = bmp;
        return bmp;
    }

    private static IBrush ToBrush(DpiStatusLevel level) => level switch
    {
        DpiStatusLevel.Danger => DotDanger,
        DpiStatusLevel.Warn => DotWarn,
        _ => DotOk
    };
}
