using CalenderFramer.Application.Services;
using CalenderFramer.Core.Calendar;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Core.Serialization;

namespace CalenderFramer.Application.State;

/// <summary>
/// アプリ状態の単一信頼ソース。全操作メソッド・履歴管理・通知スコープ・ソフト削除 GC を提供する。
/// </summary>
public sealed partial class CalendarStore : IDisposable
{
    private readonly Dictionary<string, PhotoAssetMeta> _assetArchive = new(StringComparer.Ordinal);
    private bool _disposed;

    public CalendarState State { get; }
    public HistoryManager History { get; }
    public IReadOnlyDictionary<string, PhotoAssetMeta> ArchivedAssets => _assetArchive;
    public Action<PhotoAssetMeta>? OnAssetDisposed { get; set; }

    public event Action<CalendarState, StateChangeScope>? StateChanged;

    public CalendarStore(CalendarState? initialState = null, HistoryManager? historyManager = null)
    {
        State = initialState ?? CalendarState.CreateInitial();
        History = historyManager ?? new HistoryManager();
    }

    public bool IsEditingCover => State.Cover.Enabled && State.EditingTarget == EditingTarget.Cover;

    public IDisposable Subscribe(Action<CalendarState, StateChangeScope> listener)
    {
        StateChanged += listener;
        return new Subscription(() => StateChanged -= listener);
    }

    public void Notify(StateChangeScope scope = StateChangeScope.All)
    {
        StateChanged?.Invoke(State, scope);
    }

    public void RecordUndoPoint()
    {
        History.FlushPending(State);
        History.PushSnapshot(History.CaptureSnapshot(State));
        GcRetiredAssets();
    }

    public void BeginTransaction()
    {
        History.BeginTransaction(State);
    }

    public bool CommitTransaction(StateChangeScope notifyScope = StateChangeScope.ToolbarOnly)
    {
        var committed = History.CommitTransaction(State);
        if (committed)
        {
            GcRetiredAssets();
            Notify(notifyScope);
        }

        return committed;
    }

    public void CancelTransaction()
    {
        History.CancelTransaction();
    }

    public void ScheduleWheelCommit(int debounceMs = 350)
    {
        History.ScheduleWheelCommit(State, () =>
        {
            GcRetiredAssets();
            Notify(StateChangeScope.ToolbarOnly);
        }, debounceMs);
    }

    public bool Undo()
    {
        History.FlushPending(State);
        var prev = History.PopUndo(State);
        if (prev is null)
        {
            return false;
        }

        RestoreSnapshot(prev);
        Notify(StateChangeScope.All);
        return true;
    }

    public bool Redo()
    {
        History.FlushPending(State);
        var next = History.PopRedo(State);
        if (next is null)
        {
            return false;
        }

        RestoreSnapshot(next);
        Notify(StateChangeScope.All);
        return true;
    }

    public void RestoreSnapshot(StateSnapshot snapshot)
    {
        State.Year = snapshot.Year;
        State.StartMonth = Math.Clamp(snapshot.StartMonth, 1, 12);
        State.Mode = snapshot.Mode;
        State.Cover = snapshot.Cover.Clone();
        State.EditingTarget = State.Cover.Enabled && snapshot.EditingTarget == EditingTarget.Cover
            ? EditingTarget.Cover
            : EditingTarget.Sheet;
        State.Canvas = snapshot.Canvas.Clone();
        State.Label = snapshot.Label.Clone();
        State.Layout = snapshot.Layout.Clone();
        State.PhotoOrder = [.. snapshot.PhotoOrder];

        State.AssignmentsByMode = new Dictionary<CalendarMode, SheetAssignment[]?>
        {
            [CalendarMode.Mode1M] = StateSnapshot.CloneAssignments(snapshot.AssignmentsByMode.GetValueOrDefault(CalendarMode.Mode1M)),
            [CalendarMode.Mode2M] = StateSnapshot.CloneAssignments(snapshot.AssignmentsByMode.GetValueOrDefault(CalendarMode.Mode2M)),
            [CalendarMode.Mode3M] = StateSnapshot.CloneAssignments(snapshot.AssignmentsByMode.GetValueOrDefault(CalendarMode.Mode3M))
        };

        var activeAssignments = State.AssignmentsByMode.GetValueOrDefault(snapshot.Mode)
            ?? CreateEmptyAssignments(LabelPresets.ModeSpecs[snapshot.Mode].SheetCount);
        State.Sheets = CalendarGenerator.BuildSheetsForMode(snapshot.Mode, activeAssignments, State.StartMonth).ToList();
        State.SelectedSheetIndex = State.Sheets.Count > 0
            ? Math.Clamp(snapshot.SelectedSheetIndex, 0, State.Sheets.Count - 1)
            : 0;
        var maxSlot = Math.Max(0, CollagePresets.GetById(State.Layout.CollagePreset).SlotCount - 1);
        State.SelectedSlotIndex = Math.Clamp(snapshot.SelectedSlotIndex, 0, maxSlot);

        void TryRestoreAsset(string? id)
        {
            if (!string.IsNullOrEmpty(id)
                && !State.PhotoAssets.ContainsKey(id)
                && _assetArchive.TryGetValue(id, out var archived))
            {
                State.PhotoAssets[id] = archived;
                _assetArchive.Remove(id);
            }
        }

        foreach (var id in State.PhotoOrder)
        {
            TryRestoreAsset(id);
        }

        TryRestoreAsset(State.Cover.PhotoId);
        foreach (var sheet in State.Sheets)
        {
            foreach (var slot in sheet.Slots)
            {
                TryRestoreAsset(slot.PhotoId);
            }
        }
    }

    public void RestoreFromDraft(StateSnapshot snapshot, IReadOnlyList<PhotoAssetMeta> restoredAssets)
    {
        foreach (var asset in State.PhotoAssets.Values)
        {
            OnAssetDisposed?.Invoke(asset);
        }

        foreach (var asset in _assetArchive.Values)
        {
            OnAssetDisposed?.Invoke(asset);
        }

        State.PhotoAssets.Clear();
        _assetArchive.Clear();
        History.Reset();

        var validIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var asset in restoredAssets)
        {
            State.PhotoAssets[asset.Id] = asset;
            validIds.Add(asset.Id);
        }

        var filteredOrder = snapshot.PhotoOrder
            .Where(id => !string.IsNullOrEmpty(id) && validIds.Contains(id))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var filteredCover = snapshot.Cover.Clone();
        if (string.IsNullOrEmpty(filteredCover.PhotoId) || !validIds.Contains(filteredCover.PhotoId))
        {
            filteredCover.PhotoId = null;
            filteredCover.PhotoTransform = PhotoTransform.Default;
        }

        var filteredByMode = new Dictionary<CalendarMode, SheetAssignment[]?>();
        foreach (var mode in Enum.GetValues<CalendarMode>())
        {
            var src = snapshot.AssignmentsByMode.GetValueOrDefault(mode);
            if (src is null)
            {
                filteredByMode[mode] = null;
                continue;
            }

            filteredByMode[mode] = src
                .Select(a => new SheetAssignment(
                    SlotAccessor.NormalizeSlots(a.Slots, AppConstants.MaxCollageSlots, validIds),
                    a.Caption))
                .ToArray();
        }

        var sanitized = new StateSnapshot
        {
            Year = snapshot.Year,
            StartMonth = snapshot.StartMonth,
            Mode = snapshot.Mode,
            EditingTarget = snapshot.EditingTarget,
            SelectedSheetIndex = snapshot.SelectedSheetIndex,
            SelectedSlotIndex = snapshot.SelectedSlotIndex,
            Cover = filteredCover,
            Canvas = snapshot.Canvas.Clone(),
            Label = snapshot.Label.Clone(),
            Layout = snapshot.Layout.Clone(),
            PhotoOrder = filteredOrder,
            AssignmentsByMode = filteredByMode
        };

        RestoreSnapshot(sanitized);
        Notify(StateChangeScope.All);
    }

    /// <summary>
    /// 起動復元時に欠落していた写真を再リンクし、元 ID・元スロット割当・調整値を復元する（PKG-01）。
    /// </summary>
    public void RelinkRestoredPhoto(PhotoAssetMeta relinkedAsset, StateSnapshot sourceSnapshot)
    {
        RecordUndoPoint();
        var id = relinkedAsset.Id;
        State.PhotoAssets[id] = relinkedAsset;
        _assetArchive.Remove(id);

        if (!State.PhotoOrder.Contains(id, StringComparer.Ordinal))
        {
            var targetIdx = Array.IndexOf(sourceSnapshot.PhotoOrder, id);
            if (targetIdx >= 0 && targetIdx <= State.PhotoOrder.Count)
            {
                State.PhotoOrder.Insert(targetIdx, id);
            }
            else
            {
                State.PhotoOrder.Add(id);
            }
        }

        if (string.Equals(sourceSnapshot.Cover.PhotoId, id, StringComparison.Ordinal)
            && string.IsNullOrEmpty(State.Cover.PhotoId))
        {
            State.Cover.PhotoId = id;
            State.Cover.PhotoTransform = sourceSnapshot.Cover.PhotoTransform.Normalize();
        }

        foreach (var mode in Enum.GetValues<CalendarMode>())
        {
            var srcArr = sourceSnapshot.AssignmentsByMode.GetValueOrDefault(mode);
            if (srcArr is null)
            {
                continue;
            }

            if (!State.AssignmentsByMode.TryGetValue(mode, out var dstArr) || dstArr is null)
            {
                continue;
            }

            var limit = Math.Min(srcArr.Length, dstArr.Length);
            for (var i = 0; i < limit; i++)
            {
                for (var si = 0; si < AppConstants.MaxCollageSlots; si++)
                {
                    var srcSlot = SlotAccessor.GetSlot(srcArr[i], si);
                    var dstSlot = SlotAccessor.GetSlot(dstArr[i], si);
                    if (string.Equals(srcSlot.PhotoId, id, StringComparison.Ordinal)
                        && string.IsNullOrEmpty(dstSlot.PhotoId))
                    {
                        dstArr[i].Slots[si] = srcSlot;
                        if (mode == State.Mode && i < State.Sheets.Count)
                        {
                            State.Sheets[i].Slots[si] = srcSlot;
                        }
                    }
                }
            }
        }

        SyncCurrentAssignments();
        Notify(StateChangeScope.All);
    }

    public void GcRetiredAssets()
    {
        if (_assetArchive.Count == 0)
        {
            return;
        }

        var referenced = History.CollectReferencedPhotoIds(State);
        var toRemove = _assetArchive.Keys.Where(id => !referenced.Contains(id)).ToArray();
        foreach (var id in toRemove)
        {
            var asset = _assetArchive[id];
            _assetArchive.Remove(id);
            OnAssetDisposed?.Invoke(asset);
        }
    }

    public int GetActiveSlotIndex()
    {
        if (IsEditingCover)
        {
            return 0;
        }

        var maxSlot = Math.Max(0, CollagePresets.GetById(State.Layout.CollagePreset).SlotCount - 1);
        return Math.Clamp(State.SelectedSlotIndex, 0, maxSlot);
    }

    public PhotoSlot GetSheetSlot(CalendarSheet sheet, int slotIndex = 0) =>
        SlotAccessor.GetSlot(sheet, slotIndex);

    public PhotoSlot GetActivePhotoSlot()
    {
        if (IsEditingCover)
        {
            return new PhotoSlot(State.Cover.PhotoId, State.Cover.PhotoTransform.Normalize());
        }

        var sheet = State.Sheets[Math.Clamp(State.SelectedSheetIndex, 0, State.Sheets.Count - 1)];
        return SlotAccessor.GetSlot(sheet, GetActiveSlotIndex());
    }

    public void SelectSlot(int slotIndex)
    {
        var maxSlot = Math.Max(0, CollagePresets.GetById(State.Layout.CollagePreset).SlotCount - 1);
        var next = Math.Clamp(slotIndex, 0, maxSlot);
        if (State.SelectedSlotIndex == next)
        {
            return;
        }

        History.FlushPending(State);
        State.SelectedSlotIndex = next;
        Notify(StateChangeScope.All);
    }

    public void SelectCover()
    {
        if (!State.Cover.Enabled)
        {
            return;
        }

        History.FlushPending(State);
        State.EditingTarget = EditingTarget.Cover;
        Notify(StateChangeScope.All);
    }

    public void SelectSheet(int index)
    {
        if (index < 0 || index >= State.Sheets.Count)
        {
            return;
        }

        History.FlushPending(State);
        State.EditingTarget = EditingTarget.Sheet;
        State.SelectedSheetIndex = index;
        var maxSlot = Math.Max(0, CollagePresets.GetById(State.Layout.CollagePreset).SlotCount - 1);
        State.SelectedSlotIndex = Math.Clamp(State.SelectedSlotIndex, 0, maxSlot);
        Notify(StateChangeScope.All);
    }


    public void SyncCurrentAssignments()
    {
        State.AssignmentsByMode[State.Mode] = State.Sheets
            .Select(static s => SlotAccessor.CloneAssignment(s))
            .ToArray();
    }

    public HashSet<string> CollectAssignedPhotoIds() => AutoAssignService.CollectAssignedPhotoIds(State);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        History.Dispose();
    }

    private SheetAssignment[] CarryOverModeAssignments(CalendarMode prevMode, CalendarMode nextMode)
    {
        var prevAssignments = State.AssignmentsByMode.GetValueOrDefault(prevMode);
        var nextAssignments = State.AssignmentsByMode.GetValueOrDefault(nextMode);
        var nextHasContent = nextAssignments is not null && nextAssignments.Any(static a => SlotAccessor.HasAnyContent(a));
        var prevHasContent = prevAssignments is not null && prevAssignments.Any(static a => SlotAccessor.HasAnyContent(a));

        if (nextAssignments is null || (!nextHasContent && prevHasContent))
        {
            var nextCount = LabelPresets.ModeSpecs[nextMode].SheetCount;
            nextAssignments = CreateEmptyAssignments(nextCount);
            var carry = Math.Min(prevAssignments?.Length ?? 0, nextCount);
            for (var i = 0; i < carry; i++)
            {
                nextAssignments[i] = SlotAccessor.CloneAssignment(prevAssignments![i]);
            }

            State.AssignmentsByMode[nextMode] = nextAssignments;
        }

        return nextAssignments;
    }

    private static SheetAssignment[] CreateEmptyAssignments(int count) =>
        Enumerable.Range(0, count).Select(static _ => SheetAssignment.CreateEmpty()).ToArray();

    private sealed class Subscription(Action onDispose) : IDisposable
    {
        private Action? _onDispose = onDispose;

        public void Dispose()
        {
            Interlocked.Exchange(ref _onDispose, null)?.Invoke();
        }
    }
}
