using CalenderFramer.Application.Abstractions;
using CalenderFramer.Application.Services;
using CalenderFramer.Application.State;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Models;
using FluentAssertions;
using Xunit;

namespace CalenderFramer.Application.Tests;

public sealed class AutoSaveCoordinatorTests
{
    private sealed class FakeProjectRepository : IProjectRepository
    {
        public bool IsPortableMode => true;
        public string StorageRootPath => "fake://data";
        public DraftLoadResult? StoredDraft { get; set; }
        public int SaveCount { get; private set; }
        public int ClearCount { get; private set; }

        public Task<DraftSaveResult> SaveDraftAsync(CalendarState state, CancellationToken cancellationToken = default)
        {
            SaveCount++;
            var now = DateTimeOffset.UtcNow;
            StoredDraft = new DraftLoadResult(now, StateSnapshot.Capture(state), [], new Dictionary<string, string>());
            return Task.FromResult(new DraftSaveResult(state.PhotoOrder.Count, now));
        }

        public Task<DraftLoadResult?> LoadDraftAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(StoredDraft);

        public Task ClearDraftAsync(CancellationToken cancellationToken = default)
        {
            ClearCount++;
            StoredDraft = null;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<UserTemplateRecord>> ListTemplatesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<UserTemplateRecord>>([]);

        public Task<UserTemplateRecord> SaveTemplateAsync(string name, CalendarState state, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task DeleteTemplateAsync(string id, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeImageLoader : IImageLoader
    {
        public bool IsSupportedFilePath(string filePath) => true;

        public Task<PhotoAssetMeta> LoadPhotoAssetAsync(
            string filePath,
            string? forcedId = null,
            CancellationToken cancellationToken = default)
        {
            if (filePath.Contains("missing", StringComparison.Ordinal))
            {
                throw new FileNotFoundException("missing", filePath);
            }

            return Task.FromResult(new PhotoAssetMeta(
                Id: forcedId ?? "generated",
                Name: Path.GetFileName(filePath),
                NaturalWidth: 1000,
                NaturalHeight: 800,
                OriginalFilePath: filePath));
        }

        public byte[]? GetThumbnailPngBytes(string photoId) => null;

        public byte[]? TryEncodePreviewPngBytes(string photoId) => null;

        public void EvictCache(string photoId)
        {
        }
    }

    [Fact]
    public async Task Initialize_WhenDraftExists_SuspendsAutoSaveAndExposesBanner()
    {
        var existingTempFile = Path.GetTempFileName();
        try
        {
            using var store = new CalendarStore();
            var repo = new FakeProjectRepository();
            var loader = new FakeImageLoader();

            var draftState = CalendarState.CreateInitial();
            draftState.Year = 2028;
            draftState.PhotoOrder.AddRange(["p1", "p2"]);
            draftState.Sheets[0].Slots[0] = new PhotoSlot("p1", PhotoTransform.Default);
            draftState.Sheets[1].Slots[0] = new PhotoSlot("p2", PhotoTransform.Default);
            repo.StoredDraft = new DraftLoadResult(
                DateTimeOffset.UtcNow,
                StateSnapshot.Capture(draftState),
                [
                    new DraftPhotoMetaRecord("p1", "ok.jpg", 1000, 800, null, existingTempFile, null),
                    new DraftPhotoMetaRecord("p2", "missing.jpg", 1000, 800, null, Path.Combine(Path.GetTempPath(), "definitely_missing_cf_file.jpg"), null)
                ],
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["p1"] = existingTempFile
                });

            using var coord = new AutoSaveCoordinator(store, repo, loader, debounceMs: 40);
            await coord.InitializeAsync();

            coord.HasPendingDraft.Should().BeTrue();
            coord.AutoSaveSuspended.Should().BeTrue();
            coord.RestoreBannerText.Should().Contain("写真 2 枚");

            // 復元待ち中は編集しても自動保存されない
            store.SetYear(2029);
            await Task.Delay(100);
            repo.SaveCount.Should().Be(0);

            // 復元すると p1 が戻り、欠落 p2 はスキップ＋割当から安全除去
            var res = await coord.RestorePendingDraftAsync();
            res.RestoredCount.Should().Be(1);
            res.SkippedCount.Should().Be(1);
            coord.HasPendingDraft.Should().BeFalse();
            coord.AutoSaveSuspended.Should().BeFalse();
            store.State.Year.Should().Be(2028);
            store.State.PhotoAssets.Should().ContainKey("p1").And.NotContainKey("p2");
            store.State.Sheets[0].Slots[0].PhotoId.Should().Be("p1");
            store.State.Sheets[1].Slots[0].PhotoId.Should().BeNull();
        }
        finally
        {
            if (File.Exists(existingTempFile))
            {
                File.Delete(existingTempFile);
            }
        }
    }

    [Fact]
    public async Task FlushPendingSaveAsync_ImmediatelyPersistsDebouncedChanges_AndUsesUiDispatcher()
    {
        using var store = new CalendarStore();
        var repo = new FakeProjectRepository();
        var loader = new FakeImageLoader();
        var uiDispatchCount = 0;

        using var coord = new AutoSaveCoordinator(
            store,
            repo,
            loader,
            debounceMs: 5000,
            dispatchToUi: action =>
            {
                uiDispatchCount++;
                action();
                return Task.CompletedTask;
            });

        await coord.InitializeAsync();
        store.SetYear(2030);
        coord.HasPendingSave.Should().BeTrue();
        repo.SaveCount.Should().Be(0);

        await coord.FlushPendingSaveAsync();
        coord.HasPendingSave.Should().BeFalse();
        repo.SaveCount.Should().Be(1);
        uiDispatchCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task ResumeAfterUserReplacement_AndScopeFiltering_WorkCorrectly()
    {
        using var store = new CalendarStore();
        var repo = new FakeProjectRepository();
        var loader = new FakeImageLoader();

        repo.StoredDraft = new DraftLoadResult(
            DateTimeOffset.UtcNow,
            StateSnapshot.Capture(CalendarState.CreateInitial()),
            [],
            new Dictionary<string, string>());

        using var coord = new AutoSaveCoordinator(store, repo, loader, debounceMs: 40);
        await coord.InitializeAsync();
        coord.HasPendingDraft.Should().BeTrue();

        // 明示的なテンプレート適用等で復元待ちを解除して自動保存再開
        store.ApplyTemplate(BuiltinTemplates.All[0].Data);
        coord.ResumeAfterUserReplacement();
        coord.HasPendingDraft.Should().BeFalse();
        coord.AutoSaveSuspended.Should().BeFalse();

        await Task.Delay(150);
        repo.SaveCount.Should().BeGreaterThanOrEqualTo(1);
        var countAfterResume = repo.SaveCount;

        // Inspector タブ切替だけでは不要な自動保存が走らない
        store.SetActiveTab(InspectorTab.Layout);
        await Task.Delay(120);
        repo.SaveCount.Should().Be(countAfterResume);

        // 今すぐ保存・削除
        await coord.SaveDraftNowAsync();
        repo.SaveCount.Should().Be(countAfterResume + 1);
        await coord.ClearDraftNowAsync();
        repo.ClearCount.Should().Be(1);
    }

    private sealed class FakeAppSettingsRepository : IAppSettingsRepository
    {
        public AppSettings Stored { get; set; } = new();

        public Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Stored.Clone());

        public Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
        {
            Stored = settings.Clone();
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task AutoRestoreMode_RestoresSeamlessly_AndRelinksMissingPhotoWithOriginalAssignment()
    {
        var relinkFile = Path.GetTempFileName();
        try
        {
            using var store = new CalendarStore();
            var repo = new FakeProjectRepository();
            var loader = new FakeImageLoader();
            var settingsRepo = new FakeAppSettingsRepository
            {
                Stored = new AppSettings { RestoreMode = StartupRestoreMode.AutoRestore }
            };

            var draftState = CalendarState.CreateInitial();
            draftState.Year = 2031;
            draftState.PhotoOrder.Add("miss1");
            draftState.Sheets[2].Slots[0] = new PhotoSlot("miss1", PhotoTransform.Default with { Zoom = 1.4, RotationDeg = 90 });

            repo.StoredDraft = new DraftLoadResult(
                DateTimeOffset.UtcNow,
                StateSnapshot.Capture(draftState),
                [new DraftPhotoMetaRecord("miss1", "moved.jpg", 1200, 900, null, @"C:\moved\old.jpg", null)],
                new Dictionary<string, string>());

            DraftRestoreResult? eventPayload = null;
            using var coord = new AutoSaveCoordinator(store, repo, loader, debounceMs: 40, settingsRepository: settingsRepo);
            coord.AutoRestoredOnStartup += res => eventPayload = res;

            await coord.InitializeAsync();
            coord.WasAutoRestoredOnStartup.Should().BeTrue();
            coord.ShowRestoreBanner.Should().BeFalse();
            store.State.Year.Should().Be(2031);
            eventPayload.Should().NotBeNull();
            eventPayload!.SkippedCount.Should().Be(1);
            coord.MissingPhotos.Should().HaveCount(1);

            // 再リンクすると元の ID・スロット割当・調整値（Zoom=1.4, Rotation=90）まで完全復元
            await coord.RelinkMissingPhotoAsync("miss1", relinkFile);
            coord.HasMissingPhotos.Should().BeFalse();
            store.State.PhotoAssets.Should().ContainKey("miss1");
            store.State.Sheets[2].Slots[0].PhotoId.Should().Be("miss1");
            store.State.Sheets[2].Slots[0].PhotoTransform.Zoom.Should().BeApproximately(1.4, 1e-6);
            store.State.Sheets[2].Slots[0].PhotoTransform.RotationDeg.Should().Be(90);
        }
        finally
        {
            if (File.Exists(relinkFile))
            {
                File.Delete(relinkFile);
            }
        }
    }

    [Fact]
    public async Task AlwaysNewMode_StartsClean_ButKeepsDraftForManualRestore()
    {
        using var store = new CalendarStore();
        var repo = new FakeProjectRepository();
        var loader = new FakeImageLoader();
        var settingsRepo = new FakeAppSettingsRepository
        {
            Stored = new AppSettings { RestoreMode = StartupRestoreMode.AlwaysNew }
        };

        var draftState = CalendarState.CreateInitial();
        draftState.Year = 2033;
        repo.StoredDraft = new DraftLoadResult(
            DateTimeOffset.UtcNow,
            StateSnapshot.Capture(draftState),
            [],
            new Dictionary<string, string>());

        using var coord = new AutoSaveCoordinator(store, repo, loader, debounceMs: 40, settingsRepository: settingsRepo);
        await coord.InitializeAsync();

        store.State.Year.Should().Be(CalendarState.CreateInitial().Year);
        coord.ShowRestoreBanner.Should().BeFalse();
        coord.AutoSaveSuspended.Should().BeFalse();
        coord.HasPendingDraft.Should().BeTrue("manual restore should still be available");

        await coord.RestorePendingDraftAsync();
        store.State.Year.Should().Be(2033);
    }
}
