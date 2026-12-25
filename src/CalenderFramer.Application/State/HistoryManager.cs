using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Application.State;

/// <summary>
/// 最大 30 手の Undo / Redo 履歴・トランザクション結合・ホイールデバウンス・FlushPending を管理する。
/// </summary>
public sealed class HistoryManager : IDisposable
{
    private readonly object _sync = new();
    private readonly List<StateSnapshot> _past = [];
    private readonly List<StateSnapshot> _future = [];
    private StateSnapshot? _pendingBefore;
    private Timer? _wheelTimer;
    private bool _disposed;

    public int MaxSize { get; }

    public HistoryManager(int maxSize = AppConstants.MaxHistory)
    {
        MaxSize = Math.Max(1, maxSize);
    }

    public int PastCount
    {
        get
        {
            lock (_sync)
            {
                return _past.Count;
            }
        }
    }

    public int FutureCount
    {
        get
        {
            lock (_sync)
            {
                return _future.Count;
            }
        }
    }

    public bool CanUndo => PastCount > 0;

    public bool CanRedo => FutureCount > 0;

    public bool HasPendingTransaction
    {
        get
        {
            lock (_sync)
            {
                return _pendingBefore is not null;
            }
        }
    }

    public StateSnapshot CaptureSnapshot(CalendarState state) => StateSnapshot.Capture(state);

    public bool PushSnapshot(StateSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            return false;
        }

        lock (_sync)
        {
            if (_past.Count > 0 && StateSnapshot.StructuralEquals(_past[^1], snapshot))
            {
                return false;
            }

            _past.Add(snapshot);
            if (_past.Count > MaxSize)
            {
                _past.RemoveAt(0);
            }

            _future.Clear();
            return true;
        }
    }

    public void BeginTransaction(CalendarState state)
    {
        lock (_sync)
        {
            _pendingBefore ??= StateSnapshot.Capture(state);
        }
    }

    public bool CommitTransaction(CalendarState state)
    {
        StateSnapshot? before;
        lock (_sync)
        {
            if (_pendingBefore is null)
            {
                return false;
            }

            before = _pendingBefore;
            _pendingBefore = null;
        }

        var after = StateSnapshot.Capture(state);
        if (StateSnapshot.StructuralEquals(before, after))
        {
            return false;
        }

        return PushSnapshot(before);
    }

    public void CancelTransaction()
    {
        lock (_sync)
        {
            StopTimerLocked();
            _pendingBefore = null;
        }
    }

    /// <summary>
    /// 保留中のホイールデバウンスタイマーやトランザクションを即時確定させ、履歴順序の逆転を防止する。
    /// </summary>
    public bool FlushPending(CalendarState state)
    {
        lock (_sync)
        {
            StopTimerLocked();
            if (_pendingBefore is null)
            {
                return false;
            }
        }

        return CommitTransaction(state);
    }

    public void ScheduleWheelCommit(CalendarState state, Action? onCommitted = null, int debounceMs = 350)
    {
        var delay = Math.Max(10, debounceMs);
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _pendingBefore ??= StateSnapshot.Capture(state);
            StopTimerLocked();
            _wheelTimer = new Timer(_ =>
            {
                bool committed;
                lock (_sync)
                {
                    if (_disposed)
                    {
                        return;
                    }

                    StopTimerLocked();
                }

                committed = CommitTransaction(state);
                if (committed)
                {
                    onCommitted?.Invoke();
                }
            }, null, delay, Timeout.Infinite);
        }
    }

    public StateSnapshot? PopUndo(CalendarState currentState)
    {
        lock (_sync)
        {
            if (_past.Count == 0)
            {
                return null;
            }

            var current = StateSnapshot.Capture(currentState);
            var previous = _past[^1];
            _past.RemoveAt(_past.Count - 1);
            _future.Add(current);
            return previous;
        }
    }

    public StateSnapshot? PopRedo(CalendarState currentState)
    {
        lock (_sync)
        {
            if (_future.Count == 0)
            {
                return null;
            }

            var current = StateSnapshot.Capture(currentState);
            var next = _future[^1];
            _future.RemoveAt(_future.Count - 1);
            _past.Add(current);
            return next;
        }
    }

    public HashSet<string> CollectReferencedPhotoIds(CalendarState currentState)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);

        void AddFromSnapshot(StateSnapshot? snap)
        {
            if (snap is null)
            {
                return;
            }

            foreach (var id in snap.PhotoOrder)
            {
                if (!string.IsNullOrEmpty(id))
                {
                    ids.Add(id);
                }
            }

            if (!string.IsNullOrEmpty(snap.Cover.PhotoId))
            {
                ids.Add(snap.Cover.PhotoId);
            }

            foreach (var arr in snap.AssignmentsByMode.Values)
            {
                if (arr is null)
                {
                    continue;
                }

                foreach (var item in arr)
                {
                    for (var si = 0; si < AppConstants.MaxCollageSlots; si++)
                    {
                        var sid = SlotAccessor.GetSlot(item, si).PhotoId;
                        if (!string.IsNullOrEmpty(sid))
                        {
                            ids.Add(sid);
                        }
                    }
                }
            }
        }

        foreach (var id in currentState.PhotoOrder)
        {
            if (!string.IsNullOrEmpty(id))
            {
                ids.Add(id);
            }
        }

        if (!string.IsNullOrEmpty(currentState.Cover.PhotoId))
        {
            ids.Add(currentState.Cover.PhotoId);
        }

        foreach (var arr in currentState.AssignmentsByMode.Values)
        {
            if (arr is null)
            {
                continue;
            }

            foreach (var item in arr)
            {
                for (var si = 0; si < AppConstants.MaxCollageSlots; si++)
                {
                    var sid = SlotAccessor.GetSlot(item, si).PhotoId;
                    if (!string.IsNullOrEmpty(sid))
                    {
                        ids.Add(sid);
                    }
                }
            }
        }

        foreach (var sheet in currentState.Sheets)
        {
            for (var si = 0; si < AppConstants.MaxCollageSlots; si++)
            {
                var sid = SlotAccessor.GetSlot(sheet, si).PhotoId;
                if (!string.IsNullOrEmpty(sid))
                {
                    ids.Add(sid);
                }
            }
        }

        lock (_sync)
        {
            foreach (var s in _past)
            {
                AddFromSnapshot(s);
            }

            foreach (var s in _future)
            {
                AddFromSnapshot(s);
            }

            AddFromSnapshot(_pendingBefore);
        }

        return ids;
    }

    public void Reset()
    {
        lock (_sync)
        {
            StopTimerLocked();
            _past.Clear();
            _future.Clear();
            _pendingBefore = null;
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            StopTimerLocked();
        }
    }

    private void StopTimerLocked()
    {
        if (_wheelTimer is not null)
        {
            _wheelTimer.Dispose();
            _wheelTimer = null;
        }
    }
}
