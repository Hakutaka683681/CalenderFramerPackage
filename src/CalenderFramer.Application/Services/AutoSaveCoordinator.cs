using System.Diagnostics;
using CalenderFramer.Application.Abstractions;
using CalenderFramer.Application.State;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Application.Services;

/// <summary>
/// 1.2 秒デバウンス自動保存・終了時フラッシュ・スレッド安全なスナップショット/復元・
/// 3 復元モード（シームレス自動復元 / 確認バナー / 常に新規）・欠落写真再リンク (PKG-01) を管理する。
/// </summary>
public sealed class AutoSaveCoordinator : IDisposable
{
    private readonly CalendarStore _store;
    private readonly IProjectRepository _repository;
    private readonly IImageLoader _imageLoader;
    private readonly IAppSettingsRepository? _settingsRepository;
    private readonly int _debounceMs;
    private readonly Func<Action, Task> _dispatchToUi;
    private readonly object _timerLock = new();
    private IDisposable? _subscription;
    private Timer? _debounceTimer;
    private StateSnapshot? _lastRestoredSnapshot;
    private List<DraftPhotoMetaRecord> _missingPhotos = [];
    private volatile bool _hasPendingSave;
    private bool _disposed;

    public AppSettings CurrentSettings { get; private set; }
    public bool AutoSaveSuspended { get; private set; } = true;
    public bool HasPendingSave => _hasPendingSave;
    public DraftLoadResult? PendingDraft { get; private set; }
    public bool HasPendingDraft => PendingDraft is not null;
    public bool ShowRestoreBanner { get; private set; }
    public bool WasAutoRestoredOnStartup { get; private set; }
    public int LastAutoRestoredCount { get; private set; }
    public IReadOnlyList<DraftPhotoMetaRecord> MissingPhotos => _missingPhotos;
    public bool HasMissingPhotos => _missingPhotos.Count > 0;
    public DateTimeOffset? LastDraftSavedAtUtc { get; private set; }
    public string StatusText { get; private set; } = "自動保存待機中";
    public AutoSaveStatusKind StatusKind { get; private set; } = AutoSaveStatusKind.Neutral;
    public string RestoreBannerText { get; private set; } = string.Empty;

    public event Action? StatusChanged;
    public event Action<DraftRestoreResult>? AutoRestoredOnStartup;

    public AutoSaveCoordinator(
        CalendarStore store,
        IProjectRepository repository,
        IImageLoader imageLoader,
        int debounceMs = 1200,
        Func<Action, Task>? dispatchToUi = null,
        IAppSettingsRepository? settingsRepository = null)
    {
        _store = store;
        _repository = repository;
        _imageLoader = imageLoader;
        _settingsRepository = settingsRepository;
        _debounceMs = Math.Max(20, debounceMs);
        _dispatchToUi = dispatchToUi ?? (action =>
        {
            action();
            return Task.CompletedTask;
        });

        // settingsRepository 未注入（既存単体テスト互換）は ConfirmBanner を既定とし、
        // 本番 DI では LoadAsync() の既定 AutoRestore（Q3 案A）を使用する。
        CurrentSettings = new AppSettings
        {
            RestoreMode = settingsRepository is null
                ? StartupRestoreMode.ConfirmBanner
                : StartupRestoreMode.AutoRestore
        };

        _subscription = _store.Subscribe((_, scope) =>
        {
            if (scope != StateChangeScope.Inspector)
            {
                ScheduleAutoSave();
            }
        });
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_settingsRepository is not null)
        {
            try
            {
                CurrentSettings = (await _settingsRepository.LoadAsync(cancellationToken).ConfigureAwait(false)).Clone();
            }
            catch (Exception ex)
            {
                Trace.TraceWarning($"AppSettings load failed: {ex.Message}");
                CurrentSettings = new AppSettings();
            }
        }

        try
        {
            var loaded = await _repository.LoadDraftAsync(cancellationToken).ConfigureAwait(false);
            if (loaded is null)
            {
                PendingDraft = null;
                ShowRestoreBanner = false;
                AutoSaveSuspended = false;
                RestoreBannerText = string.Empty;
                SetStatus("自動保存待機中", AutoSaveStatusKind.Neutral);
                return;
            }

            PendingDraft = loaded;
            LastDraftSavedAtUtc = loaded.SavedAtUtc;

            switch (CurrentSettings.RestoreMode)
            {
                case StartupRestoreMode.AutoRestore:
                {
                    var res = await RestorePendingDraftAsync(cancellationToken).ConfigureAwait(false);
                    WasAutoRestoredOnStartup = true;
                    LastAutoRestoredCount = res.RestoredCount;
                    AutoRestoredOnStartup?.Invoke(res);
                    break;
                }

                case StartupRestoreMode.AlwaysNew:
                {
                    ShowRestoreBanner = false;
                    AutoSaveSuspended = false;
                    RestoreBannerText = string.Empty;
                    SetStatus("新規起動（前回下書き保持中）", AutoSaveStatusKind.Neutral);
                    break;
                }

                default:
                {
                    ShowRestoreBanner = true;
                    AutoSaveSuspended = true;
                    var when = FormatDateTimeShort(loaded.SavedAtUtc);
                    RestoreBannerText = $"前回の編集内容（{when} 保存・写真 {loaded.PhotoMeta.Count} 枚）が残っています。";
                    SetStatus("復元確認待ち", AutoSaveStatusKind.Neutral);
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            Trace.TraceWarning($"AutoSave InitializeAsync failed: {ex.Message}");
            AutoSaveSuspended = true;
            SetStatus("自動保存利用不可", AutoSaveStatusKind.Neutral);
        }
    }

    public async Task UpdateSettingsAsync(Action<AppSettings> mutator, CancellationToken cancellationToken = default)
    {
        var next = CurrentSettings.Clone();
        mutator(next);
        next.LastJpegQuality = Math.Clamp(next.LastJpegQuality, 70, 100);
        next.LastSafeMarginMm = double.IsFinite(next.LastSafeMarginMm) ? Math.Clamp(next.LastSafeMarginMm, 1.0, 15.0) : 3.0;
        CurrentSettings = next;

        if (_settingsRepository is not null)
        {
            try
            {
                await _settingsRepository.SaveAsync(next.Clone(), cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Trace.TraceWarning($"AppSettings save failed: {ex.Message}");
            }
        }

        StatusChanged?.Invoke();
    }

    public void ScheduleAutoSave()
    {
        if (_disposed || AutoSaveSuspended)
        {
            return;
        }

        lock (_timerLock)
        {
            if (_disposed)
            {
                return;
            }

            _hasPendingSave = true;
            _debounceTimer?.Dispose();
            _debounceTimer = new Timer(_ => _ = ExecuteScheduledSaveAsync(), null, _debounceMs, Timeout.Infinite);
        }

        SetStatus("自動保存待ち...", AutoSaveStatusKind.Saving);
    }

    /// <summary>
    /// デバウンス待機中の未保存変更があれば直ちに保存を確定する（アプリ終了時向け）。
    /// </summary>
    public async Task FlushPendingSaveAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed || AutoSaveSuspended || !_hasPendingSave)
        {
            return;
        }

        StopTimer();
        _hasPendingSave = false;

        try
        {
            var snapshotState = await CaptureStateCloneOnUiThreadAsync().ConfigureAwait(false);
            var res = await _repository.SaveDraftAsync(
                snapshotState,
                CurrentSettings.BackupPhotosToCache,
                cancellationToken).ConfigureAwait(false);
            LastDraftSavedAtUtc = res.SavedAtUtc;
            SetStatus($"自動保存済 {FormatTimeShort(res.SavedAtUtc)}", AutoSaveStatusKind.Saved);
        }
        catch (Exception ex)
        {
            Trace.TraceWarning($"AutoSave FlushPendingSaveAsync failed: {ex.Message}");
        }
    }

    /// <summary>
    /// 写真追加・テンプレート適用・設定 JSON 読込等の明示的操作後に復元待ちを解除して自動保存を再開する (BUG-11)。
    /// </summary>
    public void ResumeAfterUserReplacement()
    {
        var changed = false;
        if (PendingDraft is not null || ShowRestoreBanner)
        {
            PendingDraft = null;
            ShowRestoreBanner = false;
            RestoreBannerText = string.Empty;
            changed = true;
        }

        if (AutoSaveSuspended)
        {
            AutoSaveSuspended = false;
            changed = true;
        }

        if (changed)
        {
            ScheduleAutoSave();
        }
    }

    public async Task<DraftRestoreResult> RestorePendingDraftAsync(CancellationToken cancellationToken = default)
    {
        var draft = PendingDraft ?? throw new InvalidOperationException("復元可能な下書きがありません。");
        var restoredAssets = new List<PhotoAssetMeta>();
        var missing = new List<DraftPhotoMetaRecord>();

        foreach (var meta in draft.PhotoMeta)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!draft.ResolvedPhotoFilePaths.TryGetValue(meta.Id, out var path) || !File.Exists(path))
            {
                missing.Add(meta);
                continue;
            }

            try
            {
                var loaded = await _imageLoader.LoadPhotoAssetAsync(path, forcedId: meta.Id, cancellationToken)
                    .ConfigureAwait(false);
                restoredAssets.Add(loaded with
                {
                    Name = meta.Name,
                    ExifDate = loaded.ExifDate ?? meta.ExifDate,
                    OriginalFilePath = meta.OriginalFilePath ?? loaded.OriginalFilePath
                });
            }
            catch (Exception ex)
            {
                Trace.TraceWarning($"Draft photo restore skipped '{meta.Name}': {ex.Message}");
                missing.Add(meta);
            }
        }

        await _dispatchToUi(() =>
        {
            _store.RestoreFromDraft(draft.Snapshot, restoredAssets);
            _lastRestoredSnapshot = missing.Count > 0 ? draft.Snapshot : null;
            _missingPhotos = missing;
            LastDraftSavedAtUtc = draft.SavedAtUtc;
            PendingDraft = null;
            ShowRestoreBanner = false;
            RestoreBannerText = string.Empty;
            AutoSaveSuspended = false;
            _hasPendingSave = false;
            StopTimer();
        }).ConfigureAwait(false);

        SetStatus($"復元済 ({FormatTimeShort(draft.SavedAtUtc)})", AutoSaveStatusKind.Saved);
        return new DraftRestoreResult(restoredAssets.Count, missing.Count, missing);
    }

    /// <summary>
    /// 欠落写真を新しいファイルパスへ再リンクし、元の ID と割当を復元する（PKG-01）。
    /// </summary>
    public async Task<PhotoAssetMeta> RelinkMissingPhotoAsync(
        string photoId,
        string newFilePath,
        CancellationToken cancellationToken = default)
    {
        var meta = _missingPhotos.FirstOrDefault(m => string.Equals(m.Id, photoId, StringComparison.Ordinal))
            ?? throw new InvalidOperationException("再リンク対象の欠落写真が見つかりません。");

        var loaded = await _imageLoader.LoadPhotoAssetAsync(newFilePath, forcedId: photoId, cancellationToken)
            .ConfigureAwait(false);
        var relinked = loaded with
        {
            ExifDate = loaded.ExifDate ?? meta.ExifDate,
            OriginalFilePath = newFilePath
        };

        var snap = _lastRestoredSnapshot;
        await _dispatchToUi(() =>
        {
            if (snap is not null)
            {
                _store.RelinkRestoredPhoto(relinked, snap);
            }
            else
            {
                _store.AddPhotoAssets([relinked], autoAssignEmpty: false);
            }

            _missingPhotos = _missingPhotos
                .Where(m => !string.Equals(m.Id, photoId, StringComparison.Ordinal))
                .ToList();
            if (_missingPhotos.Count == 0)
            {
                _lastRestoredSnapshot = null;
            }
        }).ConfigureAwait(false);

        ScheduleAutoSave();
        StatusChanged?.Invoke();
        return relinked;
    }

    public void DismissMissingPhoto(string photoId)
    {
        _missingPhotos = _missingPhotos
            .Where(m => !string.Equals(m.Id, photoId, StringComparison.Ordinal))
            .ToList();
        if (_missingPhotos.Count == 0)
        {
            _lastRestoredSnapshot = null;
        }

        StatusChanged?.Invoke();
    }

    public void DismissAllMissingPhotos()
    {
        _missingPhotos = [];
        _lastRestoredSnapshot = null;
        StatusChanged?.Invoke();
    }

    public async Task DiscardPendingDraftAsync(CancellationToken cancellationToken = default)
    {
        StopTimer();
        _hasPendingSave = false;
        PendingDraft = null;
        ShowRestoreBanner = false;
        RestoreBannerText = string.Empty;
        _missingPhotos = [];
        _lastRestoredSnapshot = null;
        AutoSaveSuspended = false;
        await _repository.ClearDraftAsync(cancellationToken).ConfigureAwait(false);
        LastDraftSavedAtUtc = null;
        SetStatus("自動保存待機中", AutoSaveStatusKind.Neutral);
    }

    public async Task<DraftSaveResult> SaveDraftNowAsync(CancellationToken cancellationToken = default)
    {
        StopTimer();
        _hasPendingSave = false;
        SetStatus("保存中...", AutoSaveStatusKind.Saving);
        var snapshotState = await CaptureStateCloneOnUiThreadAsync().ConfigureAwait(false);
        var res = await _repository.SaveDraftAsync(
            snapshotState,
            CurrentSettings.BackupPhotosToCache,
            cancellationToken).ConfigureAwait(false);
        LastDraftSavedAtUtc = res.SavedAtUtc;
        PendingDraft = null;
        ShowRestoreBanner = false;
        RestoreBannerText = string.Empty;
        AutoSaveSuspended = false;
        SetStatus($"自動保存済 {FormatTimeShort(res.SavedAtUtc)}", AutoSaveStatusKind.Saved);
        return res;
    }

    public async Task ClearDraftNowAsync(CancellationToken cancellationToken = default)
    {
        StopTimer();
        _hasPendingSave = false;
        await _repository.ClearDraftAsync(cancellationToken).ConfigureAwait(false);
        LastDraftSavedAtUtc = null;
        PendingDraft = null;
        ShowRestoreBanner = false;
        RestoreBannerText = string.Empty;
        _missingPhotos = [];
        _lastRestoredSnapshot = null;
        SetStatus("下書き削除済", AutoSaveStatusKind.Neutral);
    }

    public static string FormatTimeShort(DateTimeOffset utc)
    {
        var local = utc.ToLocalTime();
        return $"{local.Hour:D2}:{local.Minute:D2}";
    }

    public static string FormatDateTimeShort(DateTimeOffset utc)
    {
        var local = utc.ToLocalTime();
        return $"{local.Month}/{local.Day} {local.Hour:D2}:{local.Minute:D2}";
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _subscription?.Dispose();
        _subscription = null;
        StopTimer();
    }

    private async Task<CalendarState> CaptureStateCloneOnUiThreadAsync()
    {
        CalendarState? clone = null;
        await _dispatchToUi(() => clone = _store.State.CloneForExport()).ConfigureAwait(false);
        return clone ?? _store.State.CloneForExport();
    }

    private async Task ExecuteScheduledSaveAsync()
    {
        if (_disposed || AutoSaveSuspended)
        {
            return;
        }

        _hasPendingSave = false;
        try
        {
            var snapshotState = await CaptureStateCloneOnUiThreadAsync().ConfigureAwait(false);
            var res = await _repository.SaveDraftAsync(
                snapshotState,
                CurrentSettings.BackupPhotosToCache).ConfigureAwait(false);
            LastDraftSavedAtUtc = res.SavedAtUtc;
            SetStatus($"自動保存済 {FormatTimeShort(res.SavedAtUtc)}", AutoSaveStatusKind.Saved);
        }
        catch (Exception ex)
        {
            Trace.TraceWarning($"AutoSave ExecuteScheduledSaveAsync failed: {ex.Message}");
            SetStatus("自動保存失敗", AutoSaveStatusKind.Neutral);
        }
    }

    private void StopTimer()
    {
        lock (_timerLock)
        {
            _debounceTimer?.Dispose();
            _debounceTimer = null;
        }
    }

    private void SetStatus(string text, AutoSaveStatusKind kind)
    {
        StatusText = text;
        StatusKind = kind;
        StatusChanged?.Invoke();
    }
}
