using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Application.State;

/// <summary>
/// パッケージ版独自機能 PKG-02: 3 階層・粒度別リセット操作。
/// すべての編集系リセットは RecordUndoPoint() 経由で 1 手 Ctrl+Z (Undo) 復帰可能。
/// </summary>
public sealed partial class CalendarStore
{
    public void ResetCanvasSettings()
    {
        RecordUndoPoint();
        State.Canvas = CalendarState.CreateInitial().Canvas.Clone();
        Notify(StateChangeScope.All);
    }

    public void ResetLabelSettings()
    {
        RecordUndoPoint();
        State.Label = CalendarState.CreateInitial().Label.Clone();
        Notify(StateChangeScope.All);
    }

    public void ResetLayoutSettings()
    {
        RecordUndoPoint();
        State.Layout = CalendarState.CreateInitial().Layout.Clone();
        State.SelectedSlotIndex = 0;
        Notify(StateChangeScope.All);
    }

    public void ResetCoverSettings(bool alsoClearCoverPhoto = false)
    {
        RecordUndoPoint();
        var defaults = CalendarState.CreateInitial().Cover.Clone();
        if (!alsoClearCoverPhoto)
        {
            defaults.PhotoId = State.Cover.PhotoId;
            defaults.PhotoTransform = State.Cover.PhotoTransform.Normalize();
        }

        State.Cover = defaults;
        if (!State.Cover.Enabled && State.EditingTarget == EditingTarget.Cover)
        {
            State.EditingTarget = EditingTarget.Sheet;
        }

        Notify(StateChangeScope.All);
    }

    public void ResetCurrentSheetPhotoAdjustments(bool includeZoomAndPan)
    {
        RecordUndoPoint();
        if (IsEditingCover)
        {
            State.Cover.PhotoTransform = ResetTransformPreservingFit(State.Cover.PhotoTransform, includeZoomAndPan);
            Notify(StateChangeScope.All);
            return;
        }

        if (State.Sheets.Count == 0)
        {
            return;
        }

        var sheet = State.Sheets[Math.Clamp(State.SelectedSheetIndex, 0, State.Sheets.Count - 1)];
        for (var si = 0; si < sheet.Slots.Length; si++)
        {
            var slot = sheet.Slots[si];
            if (string.IsNullOrEmpty(slot.PhotoId))
            {
                continue;
            }

            sheet.Slots[si] = slot with
            {
                PhotoTransform = ResetTransformPreservingFit(slot.PhotoTransform, includeZoomAndPan)
            };
        }

        SyncCurrentAssignments();
        Notify(StateChangeScope.All);
    }

    public void ResetAllSheetsPhotoAdjustments(bool includeZoomAndPan)
    {
        RecordUndoPoint();
        if (!string.IsNullOrEmpty(State.Cover.PhotoId))
        {
            State.Cover.PhotoTransform = ResetTransformPreservingFit(State.Cover.PhotoTransform, includeZoomAndPan);
        }

        foreach (var sheet in State.Sheets)
        {
            for (var si = 0; si < sheet.Slots.Length; si++)
            {
                var slot = sheet.Slots[si];
                if (string.IsNullOrEmpty(slot.PhotoId))
                {
                    continue;
                }

                sheet.Slots[si] = slot with
                {
                    PhotoTransform = ResetTransformPreservingFit(slot.PhotoTransform, includeZoomAndPan)
                };
            }
        }

        foreach (var mode in Enum.GetValues<CalendarMode>())
        {
            var arr = State.AssignmentsByMode.GetValueOrDefault(mode);
            if (arr is null)
            {
                continue;
            }

            foreach (var assignment in arr)
            {
                for (var si = 0; si < assignment.Slots.Length; si++)
                {
                    var slot = assignment.Slots[si];
                    if (string.IsNullOrEmpty(slot.PhotoId))
                    {
                        continue;
                    }

                    assignment.Slots[si] = slot with
                    {
                        PhotoTransform = ResetTransformPreservingFit(slot.PhotoTransform, includeZoomAndPan)
                    };
                }
            }
        }

        SyncCurrentAssignments();
        Notify(StateChangeScope.All);
    }

    public void ClearCurrentSheetAssignments()
    {
        RecordUndoPoint();
        if (IsEditingCover)
        {
            State.Cover.PhotoId = null;
            State.Cover.PhotoTransform = PhotoTransform.Default;
            Notify(StateChangeScope.All);
            return;
        }

        if (State.Sheets.Count == 0)
        {
            return;
        }

        var sheet = State.Sheets[Math.Clamp(State.SelectedSheetIndex, 0, State.Sheets.Count - 1)];
        sheet.Slots = SheetAssignment.CreateEmptySlots(AppConstants.MaxCollageSlots);
        sheet.Caption = string.Empty;
        SyncCurrentAssignments();
        Notify(StateChangeScope.All);
    }

    public void ClearAllSheetAssignments()
    {
        RecordUndoPoint();
        State.Cover.PhotoId = null;
        State.Cover.PhotoTransform = PhotoTransform.Default;

        foreach (var sheet in State.Sheets)
        {
            sheet.Slots = SheetAssignment.CreateEmptySlots(AppConstants.MaxCollageSlots);
            sheet.Caption = string.Empty;
        }

        foreach (var mode in Enum.GetValues<CalendarMode>())
        {
            var arr = State.AssignmentsByMode.GetValueOrDefault(mode);
            if (arr is null)
            {
                continue;
            }

            for (var i = 0; i < arr.Length; i++)
            {
                arr[i] = SheetAssignment.CreateEmpty();
            }
        }

        SyncCurrentAssignments();
        Notify(StateChangeScope.All);
    }

    public void ClearPhotoPool()
    {
        RecordUndoPoint();
        foreach (var (id, asset) in State.PhotoAssets)
        {
            _assetArchive[id] = asset;
        }

        State.PhotoAssets.Clear();
        State.PhotoOrder.Clear();
        State.Cover.PhotoId = null;
        State.Cover.PhotoTransform = PhotoTransform.Default;

        foreach (var sheet in State.Sheets)
        {
            sheet.Slots = SheetAssignment.CreateEmptySlots(AppConstants.MaxCollageSlots);
            sheet.Caption = string.Empty;
        }

        foreach (var mode in Enum.GetValues<CalendarMode>())
        {
            var arr = State.AssignmentsByMode.GetValueOrDefault(mode);
            if (arr is null)
            {
                continue;
            }

            for (var i = 0; i < arr.Length; i++)
            {
                arr[i] = SheetAssignment.CreateEmpty();
            }
        }

        SyncCurrentAssignments();
        Notify(StateChangeScope.All);
    }

    public void ResetEntireProject()
    {
        RecordUndoPoint();
        foreach (var (id, asset) in State.PhotoAssets)
        {
            _assetArchive[id] = asset;
        }

        var fresh = CalendarState.CreateInitial();
        State.Year = fresh.Year;
        State.StartMonth = fresh.StartMonth;
        State.Mode = fresh.Mode;
        State.EditingTarget = EditingTarget.Sheet;
        State.SelectedSheetIndex = 0;
        State.SelectedSlotIndex = 0;
        State.Cover = fresh.Cover.Clone();
        State.Canvas = fresh.Canvas.Clone();
        State.Label = fresh.Label.Clone();
        State.Layout = fresh.Layout.Clone();
        State.PhotoAssets.Clear();
        State.PhotoOrder.Clear();
        State.AssignmentsByMode.Clear();
        foreach (var (k, v) in fresh.AssignmentsByMode)
        {
            State.AssignmentsByMode[k] = StateSnapshot.CloneAssignments(v);
        }

        State.Sheets = fresh.Sheets;
        Notify(StateChangeScope.All);
    }

    private static PhotoTransform ResetTransformPreservingFit(PhotoTransform current, bool includeZoomAndPan)
    {
        var norm = current.Normalize();
        return includeZoomAndPan
            ? PhotoTransform.Default with { FitMode = norm.FitMode }
            : norm with
            {
                Brightness = 1.0,
                Contrast = 1.0,
                Saturation = 1.0,
                RotationDeg = 0
            };
    }
}
