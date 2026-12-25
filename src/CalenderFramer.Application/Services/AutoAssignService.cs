using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Application.Services;

/// <summary>
/// 空き枠への順次自動割当・写真追加時の優先配置・EXIF 撮影月自動割当を担当するサービス。
/// </summary>
public static class AutoAssignService
{
    public static HashSet<string> CollectAssignedPhotoIds(CalendarState state)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        if (state.Cover.Enabled && !string.IsNullOrEmpty(state.Cover.PhotoId))
        {
            used.Add(state.Cover.PhotoId);
        }

        var slotCount = CollagePresets.GetById(state.Layout.CollagePreset).SlotCount;
        foreach (var sheet in state.Sheets)
        {
            for (var si = 0; si < slotCount; si++)
            {
                var sid = SlotAccessor.GetSlot(sheet, si).PhotoId;
                if (!string.IsNullOrEmpty(sid))
                {
                    used.Add(sid);
                }
            }
        }

        return used;
    }

    public static void AssignNewlyAddedPhotos(
        CalendarState state,
        IReadOnlyList<PhotoAssetMeta> addedAssets,
        bool isEditingCover,
        int activeSlotIndex)
    {
        if (addedAssets.Count == 0)
        {
            return;
        }

        var slotCount = CollagePresets.GetById(state.Layout.CollagePreset).SlotCount;
        var cursor = 0;

        void TryAssignSlot(CalendarSheet sheet, int slotIndex)
        {
            if (cursor >= addedAssets.Count)
            {
                return;
            }

            if (string.IsNullOrEmpty(SlotAccessor.GetSlot(sheet, slotIndex).PhotoId))
            {
                sheet.Slots[slotIndex] = new PhotoSlot(addedAssets[cursor++].Id, PhotoTransform.Default);
            }
        }

        // 1. 表紙編集中かつ空なら表紙を最優先
        if (isEditingCover && string.IsNullOrEmpty(state.Cover.PhotoId))
        {
            state.Cover.PhotoId = addedAssets[cursor++].Id;
            state.Cover.PhotoTransform = PhotoTransform.Default;
        }
        else if (state.Sheets.Count > 0)
        {
            // 2. 選択シートの選択枠 → 3. 同シートの他空き枠
            var selectedIdx = Math.Clamp(state.SelectedSheetIndex, 0, state.Sheets.Count - 1);
            var selectedSheet = state.Sheets[selectedIdx];
            var safeSlot = Math.Clamp(activeSlotIndex, 0, slotCount - 1);
            TryAssignSlot(selectedSheet, safeSlot);
            for (var si = 0; si < slotCount; si++)
            {
                TryAssignSlot(selectedSheet, si);
            }
        }

        // 4. 表紙が有効で空なら表紙
        if (state.Cover.Enabled && string.IsNullOrEmpty(state.Cover.PhotoId) && cursor < addedAssets.Count)
        {
            state.Cover.PhotoId = addedAssets[cursor++].Id;
            state.Cover.PhotoTransform = PhotoTransform.Default;
        }

        // 5. 先頭シートから全有効枠を順次探索
        foreach (var sheet in state.Sheets)
        {
            if (cursor >= addedAssets.Count)
            {
                break;
            }

            for (var si = 0; si < slotCount; si++)
            {
                TryAssignSlot(sheet, si);
            }
        }
    }

    public static IReadOnlyList<PoolAssignItem> PlanPoolAutoAssign(CalendarState state)
    {
        if (state.PhotoOrder.Count == 0)
        {
            return [];
        }

        var usedIds = CollectAssignedPhotoIds(state);
        var slotCount = CollagePresets.GetById(state.Layout.CollagePreset).SlotCount;
        var plan = new List<PoolAssignItem>();

        if (state.Cover.Enabled && string.IsNullOrEmpty(state.Cover.PhotoId))
        {
            var unusedCover = state.PhotoOrder.FirstOrDefault(id => !usedIds.Contains(id));
            if (unusedCover is not null)
            {
                usedIds.Add(unusedCover);
                plan.Add(new PoolAssignItem(IsCover: true, SheetIndex: -1, SlotIndex: 0, PhotoId: unusedCover));
            }
        }

        foreach (var sheet in state.Sheets)
        {
            for (var si = 0; si < slotCount; si++)
            {
                if (!string.IsNullOrEmpty(SlotAccessor.GetSlot(sheet, si).PhotoId))
                {
                    continue;
                }

                var unused = state.PhotoOrder.FirstOrDefault(id => !usedIds.Contains(id));
                if (unused is null)
                {
                    break;
                }

                usedIds.Add(unused);
                plan.Add(new PoolAssignItem(IsCover: false, SheetIndex: sheet.SheetIndex, SlotIndex: si, PhotoId: unused));
            }
        }

        return plan;
    }

    public static ExifAutoAssignResult PlanExifMonthAutoAssign(CalendarState state)
    {
        var usedIds = CollectAssignedPhotoIds(state);
        var withExif = new List<(string Id, int Month, string DateStr)>();

        foreach (var id in state.PhotoOrder)
        {
            if (usedIds.Contains(id))
            {
                continue;
            }

            if (state.PhotoAssets.TryGetValue(id, out var asset)
                && asset.ExifDate is not null
                && asset.ExifDate.Month is >= 1 and <= 12)
            {
                withExif.Add((id, asset.ExifDate.Month, asset.ExifDate.DateStr));
            }
        }

        if (withExif.Count == 0)
        {
            return new ExifAutoAssignResult(0, 0, []);
        }

        var slotCount = CollagePresets.GetById(state.Layout.CollagePreset).SlotCount;
        var plan = new List<ExifAssignPlanItem>();

        foreach (var item in withExif)
        {
            if (usedIds.Contains(item.Id))
            {
                continue;
            }

            var sheet = state.Sheets.FirstOrDefault(sh => sh.Months.Contains(item.Month));
            if (sheet is null)
            {
                continue;
            }

            var targetSlot = -1;
            for (var si = 0; si < slotCount; si++)
            {
                var occupied = !string.IsNullOrEmpty(SlotAccessor.GetSlot(sheet, si).PhotoId)
                    || plan.Any(p => p.SheetIndex == sheet.SheetIndex && p.SlotIndex == si);
                if (!occupied)
                {
                    targetSlot = si;
                    break;
                }
            }

            if (targetSlot < 0)
            {
                continue;
            }

            usedIds.Add(item.Id);
            plan.Add(new ExifAssignPlanItem(sheet.SheetIndex, targetSlot, item.Id, item.Month, item.DateStr));
        }

        return new ExifAutoAssignResult(plan.Count, withExif.Count, plan);
    }
}
