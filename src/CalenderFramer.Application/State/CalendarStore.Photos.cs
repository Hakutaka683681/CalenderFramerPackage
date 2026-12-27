using CalenderFramer.Application.Services;
using CalenderFramer.Core.Calendar;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Core.Serialization;

namespace CalenderFramer.Application.State;

public sealed partial class CalendarStore
{
    public void AddPhotoAssets(IReadOnlyList<PhotoAssetMeta> assets, bool autoAssignEmpty = true)
    {
        if (assets.Count == 0)
        {
            return;
        }

        RecordUndoPoint();
        foreach (var asset in assets)
        {
            State.PhotoAssets[asset.Id] = asset;
            State.PhotoOrder.Add(asset.Id);
        }

        if (autoAssignEmpty)
        {
            AutoAssignService.AssignNewlyAddedPhotos(State, assets, IsEditingCover, GetActiveSlotIndex());
            SyncCurrentAssignments();
        }

        Notify(StateChangeScope.All);
    }

    public void AddAndAssignPhotoAssets(IReadOnlyList<PhotoAssetMeta> assets, PhotoDropTarget target)
    {
        if (assets.Count == 0)
        {
            return;
        }

        RecordUndoPoint();
        foreach (var asset in assets)
        {
            State.PhotoAssets[asset.Id] = asset;
            State.PhotoOrder.Add(asset.Id);
        }

        var firstId = assets[0].Id;
        if (target.TargetType == EditingTarget.Cover)
        {
            State.Cover.PhotoId = firstId;
            State.Cover.PhotoTransform = PhotoTransform.Default;
            State.EditingTarget = EditingTarget.Cover;
        }
        else if (target.SheetIndex >= 0 && target.SheetIndex < State.Sheets.Count)
        {
            var sheet = State.Sheets[target.SheetIndex];
            var slotIdx = Math.Clamp(target.SlotIndex, 0, AppConstants.MaxCollageSlots - 1);
            sheet.Slots[slotIdx] = new PhotoSlot(firstId, PhotoTransform.Default);
            State.EditingTarget = EditingTarget.Sheet;
            State.SelectedSheetIndex = sheet.SheetIndex;
            State.SelectedSlotIndex = slotIdx;
            SyncCurrentAssignments();
        }

        Notify(StateChangeScope.All);
    }

    public void AssignPhotoToSheet(int sheetIndex, string? photoId, int slotIndex = 0)
    {
        if (sheetIndex < 0 || sheetIndex >= State.Sheets.Count)
        {
            return;
        }

        var sheet = State.Sheets[sheetIndex];
        var idx = Math.Clamp(slotIndex, 0, AppConstants.MaxCollageSlots - 1);
        var curId = sheet.Slots[idx].PhotoId;
        var nextId = string.IsNullOrEmpty(photoId) ? null : photoId;
        if (string.Equals(curId, nextId, StringComparison.Ordinal))
        {
            return;
        }

        RecordUndoPoint();
        sheet.Slots[idx] = new PhotoSlot(nextId, PhotoTransform.Default);
        SyncCurrentAssignments();
        Notify(StateChangeScope.All);
    }

    public int AutoAssignAllFromPool()
    {
        var plan = AutoAssignService.PlanPoolAutoAssign(State);
        if (plan.Count == 0)
        {
            return 0;
        }

        RecordUndoPoint();
        foreach (var item in plan)
        {
            if (item.IsCover)
            {
                State.Cover.PhotoId = item.PhotoId;
                State.Cover.PhotoTransform = PhotoTransform.Default;
            }
            else if (item.SheetIndex >= 0 && item.SheetIndex < State.Sheets.Count)
            {
                State.Sheets[item.SheetIndex].Slots[item.SlotIndex] = new PhotoSlot(item.PhotoId, PhotoTransform.Default);
            }
        }

        SyncCurrentAssignments();
        Notify(StateChangeScope.All);
        return plan.Count;
    }

    public ExifAutoAssignResult AutoAssignByExifMonth()
    {
        var result = AutoAssignService.PlanExifMonthAutoAssign(State);
        if (result.Assigned == 0)
        {
            return result;
        }

        RecordUndoPoint();
        foreach (var item in result.Details)
        {
            if (item.SheetIndex >= 0 && item.SheetIndex < State.Sheets.Count)
            {
                State.Sheets[item.SheetIndex].Slots[item.SlotIndex] = new PhotoSlot(item.PhotoId, PhotoTransform.Default);
            }
        }

        SyncCurrentAssignments();
        Notify(StateChangeScope.All);
        return result;
    }

    public bool SwapSheetPhotos(int fromIndex, int toIndex)
    {
        if (fromIndex == toIndex
            || fromIndex < 0 || fromIndex >= State.Sheets.Count
            || toIndex < 0 || toIndex >= State.Sheets.Count)
        {
            return false;
        }

        var a = State.Sheets[fromIndex];
        var b = State.Sheets[toIndex];
        if (!SlotAccessor.HasAnyPhoto(a) && !SlotAccessor.HasAnyPhoto(b))
        {
            return false;
        }

        RecordUndoPoint();
        var tmpA = SlotAccessor.CloneAssignment(a);
        var tmpB = SlotAccessor.CloneAssignment(b);
        a.Slots = tmpB.Slots;
        a.Caption = tmpB.Caption;
        b.Slots = tmpA.Slots;
        b.Caption = tmpA.Caption;

        SyncCurrentAssignments();
        State.SelectedSheetIndex = toIndex;
        Notify(StateChangeScope.All);
        return true;
    }

    public void ApplyFitModeToAllSheets(PhotoFitMode fitMode)
    {
        RecordUndoPoint();
        State.Cover.PhotoTransform = (State.Cover.PhotoTransform with
        {
            FitMode = fitMode,
            OffsetX = 0.0,
            OffsetY = 0.0
        }).Normalize();

        foreach (var sheet in State.Sheets)
        {
            for (var si = 0; si < sheet.Slots.Length; si++)
            {
                var slot = sheet.Slots[si];
                sheet.Slots[si] = slot with
                {
                    PhotoTransform = (slot.PhotoTransform with
                    {
                        FitMode = fitMode,
                        OffsetX = 0.0,
                        OffsetY = 0.0
                    }).Normalize()
                };
            }
        }

        SyncCurrentAssignments();
        Notify(StateChangeScope.All);
    }

    public void RemovePhotoAsset(string photoId)
    {
        var exists = State.PhotoAssets.ContainsKey(photoId) || State.PhotoOrder.Contains(photoId, StringComparer.Ordinal);
        if (!exists)
        {
            return;
        }

        RecordUndoPoint();
        if (State.PhotoAssets.Remove(photoId, out var asset))
        {
            _assetArchive[photoId] = asset;
        }

        State.PhotoOrder.RemoveAll(id => string.Equals(id, photoId, StringComparison.Ordinal));

        if (string.Equals(State.Cover.PhotoId, photoId, StringComparison.Ordinal))
        {
            State.Cover.PhotoId = null;
            State.Cover.PhotoTransform = PhotoTransform.Default;
        }

        static void ClearSlots(PhotoSlot[] slots, string targetId)
        {
            for (var si = 0; si < slots.Length; si++)
            {
                if (string.Equals(slots[si].PhotoId, targetId, StringComparison.Ordinal))
                {
                    slots[si] = PhotoSlot.CreateEmpty();
                }
            }
        }

        foreach (var sheet in State.Sheets)
        {
            ClearSlots(sheet.Slots, photoId);
        }

        foreach (var arr in State.AssignmentsByMode.Values)
        {
            if (arr is null)
            {
                continue;
            }

            foreach (var item in arr)
            {
                ClearSlots(item.Slots, photoId);
            }
        }

        GcRetiredAssets();
        Notify(StateChangeScope.All);
    }

    public void UpdateSelectedPhotoTransform(
        Func<PhotoTransform, PhotoTransform> updater,
        StateChangeScope notifyScope = StateChangeScope.All,
        bool skipHistory = false)
    {
        if (!skipHistory && notifyScope == StateChangeScope.All)
        {
            RecordUndoPoint();
        }

        if (IsEditingCover)
        {
            State.Cover.PhotoTransform = updater(State.Cover.PhotoTransform).Normalize();
        }
        else if (State.Sheets.Count > 0)
        {
            var sheet = State.Sheets[Math.Clamp(State.SelectedSheetIndex, 0, State.Sheets.Count - 1)];
            var slotIdx = GetActiveSlotIndex();
            var slot = sheet.Slots[slotIdx];
            sheet.Slots[slotIdx] = slot with { PhotoTransform = updater(slot.PhotoTransform).Normalize() };
            SyncCurrentAssignments();
        }

        Notify(notifyScope);
    }

    public void ResetSelectedPhotoTransform()
    {
        RecordUndoPoint();
        if (IsEditingCover)
        {
            var prevFit = State.Cover.PhotoTransform.FitMode;
            State.Cover.PhotoTransform = PhotoTransform.Default with { FitMode = prevFit };
        }
        else if (State.Sheets.Count > 0)
        {
            var sheet = State.Sheets[Math.Clamp(State.SelectedSheetIndex, 0, State.Sheets.Count - 1)];
            var slotIdx = GetActiveSlotIndex();
            var slot = sheet.Slots[slotIdx];
            var prevFit = slot.PhotoTransform.FitMode;
            sheet.Slots[slotIdx] = slot with { PhotoTransform = PhotoTransform.Default with { FitMode = prevFit } };
            SyncCurrentAssignments();
        }

        Notify(StateChangeScope.All);
    }

    public void ResetSelectedPhotoAdjustments()
    {
        RecordUndoPoint();
        UpdateSelectedPhotoTransform(
            static cur => cur with
            {
                Brightness = 1.0,
                Contrast = 1.0,
                Saturation = 1.0,
                RotationDeg = 0
            },
            notifyScope: StateChangeScope.All,
            skipHistory: true);
    }

    public void RotateSelectedPhoto(int deltaDeg)
    {
        RecordUndoPoint();
        UpdateSelectedPhotoTransform(
            cur => cur with
            {
                RotationDeg = PhotoTransform.NormalizeRotationDeg(cur.RotationDeg + deltaDeg),
                OffsetX = 0.0,
                OffsetY = 0.0
            },
            notifyScope: StateChangeScope.All,
            skipHistory: true);
    }

}
