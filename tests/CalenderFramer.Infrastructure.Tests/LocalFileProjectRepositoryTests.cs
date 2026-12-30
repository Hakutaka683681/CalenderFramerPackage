using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Models;
using CalenderFramer.Infrastructure.Imaging;
using CalenderFramer.Infrastructure.Persistence;
using FluentAssertions;
using SkiaSharp;
using Xunit;

namespace CalenderFramer.Infrastructure.Tests;

public sealed class LocalFileProjectRepositoryTests
{
    private static string CreateTempDir(string prefix)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"{prefix}_{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    [Fact]
    public void AppDataPaths_ResolvesStandardAndPortableModes()
    {
        var baseDir = CreateTempDir("cf_appbase");
        try
        {
            // 通常モード
            var std = new AppDataPaths(appBaseDir: baseDir);
            std.IsPortableMode.Should().BeFalse();
            std.StorageRootPath.Should().EndWith(AppConstants.AppName);

            // portable.flag 存在時 → ポータブルモード
            File.WriteAllText(Path.Combine(baseDir, "portable.flag"), string.Empty);
            var portFlag = new AppDataPaths(appBaseDir: baseDir);
            portFlag.IsPortableMode.Should().BeTrue();
            portFlag.StorageRootPath.Should().Be(Path.Combine(baseDir, "data"));

            // data/ ディレクトリのみ存在時 → ポータブルモード
            File.Delete(Path.Combine(baseDir, "portable.flag"));
            Directory.CreateDirectory(Path.Combine(baseDir, "data"));
            var portDir = new AppDataPaths(appBaseDir: baseDir);
            portDir.IsPortableMode.Should().BeTrue();
            portDir.StorageRootPath.Should().Be(Path.Combine(baseDir, "data"));
        }
        finally
        {
            Directory.Delete(baseDir, recursive: true);
        }
    }

    [Fact]
    public async Task SaveAndLoadDraft_RoundTripsAllModesSlotsCaptionAndPhotoCache_WithoutTempLeaks()
    {
        var root = CreateTempDir("cf_repo");
        try
        {
            var paths = new AppDataPaths(overrideRootDir: root);
            using var loader = new SkiaImageLoader();
            using var repo = new LocalFileProjectRepository(paths, loader);

            // 未保存時の読込は空ディレクトリを作らず null
            (await repo.LoadDraftAsync()).Should().BeNull();
            Directory.Exists(paths.DraftDir).Should().BeFalse();

            using var bmp = new SKBitmap(200, 150);
            using (var c = new SKCanvas(bmp))
            {
                c.Clear(SKColors.Coral);
            }

            var a1 = loader.RegisterInMemoryBitmap("img1", "one.png", bmp, new ExifDateInfo(2027, 4, 10, "2027.04.10", "2027:04:10 10:00:00"));
            var a2 = loader.RegisterInMemoryBitmap("img2", "two.png", bmp);

            var state = CalendarState.CreateInitial();
            state.Year = 2027;
            state.StartMonth = 4;
            state.Cover.Enabled = true;
            state.Cover.PhotoId = a1.Id;
            state.Cover.Title = "家族カレンダー";
            state.Layout.CollagePreset = CollagePresetId.Grid2H;
            state.PhotoAssets[a1.Id] = a1;
            state.PhotoAssets[a2.Id] = a2;
            state.PhotoOrder.AddRange([a1.Id, a2.Id]);
            state.Sheets[0].Slots[0] = new PhotoSlot(a1.Id, PhotoTransform.Default with { Zoom = 1.5, Brightness = 1.2 });
            state.Sheets[0].Slots[1] = new PhotoSlot(a2.Id, PhotoTransform.Default with { RotationDeg = 90 });
            state.Sheets[0].Caption = "春の思い出";

            var saveRes = await repo.SaveDraftAsync(state);
            saveRes.PhotoCount.Should().Be(2);
            Directory.GetFiles(paths.DraftDir, "*.tmp").Should().BeEmpty();
            Directory.GetFiles(paths.DraftPhotosDir).Should().HaveCount(2);

            var loaded = await repo.LoadDraftAsync();
            loaded.Should().NotBeNull();
            loaded!.Snapshot.Year.Should().Be(2027);
            loaded.Snapshot.StartMonth.Should().Be(4);
            loaded.Snapshot.Cover.Enabled.Should().BeTrue();
            loaded.Snapshot.Cover.PhotoId.Should().Be("img1");
            loaded.Snapshot.Cover.Title.Should().Be("家族カレンダー");
            loaded.Snapshot.PhotoOrder.Should().Equal("img1", "img2");
            loaded.Snapshot.AssignmentsByMode[CalendarMode.Mode1M]![0].Caption.Should().Be("春の思い出");
            loaded.Snapshot.AssignmentsByMode[CalendarMode.Mode1M]![0].Slots[0].PhotoTransform.Zoom.Should().Be(1.5);
            loaded.Snapshot.AssignmentsByMode[CalendarMode.Mode1M]![0].Slots[1].PhotoTransform.RotationDeg.Should().Be(90);
            loaded.ResolvedPhotoFilePaths.Should().ContainKeys("img1", "img2");

            // 不要写真削除後に再保存すると古いキャッシュが掃除される
            state.PhotoOrder.Remove("img2");
            state.Sheets[0].Slots[1] = PhotoSlot.CreateEmpty();
            await repo.SaveDraftAsync(state);
            Directory.GetFiles(paths.DraftPhotosDir).Should().HaveCount(1);

            await repo.ClearDraftAsync();
            (await repo.LoadDraftAsync()).Should().BeNull();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task LoadDraft_MigratesLegacyV1AssignmentsLosslessly()
    {
        var root = CreateTempDir("cf_legacy");
        try
        {
            var paths = new AppDataPaths(overrideRootDir: root);
            paths.EnsureDraftDirectories();
            const string legacyJson = """
            {
              "app": "CalenderFramer",
              "schemaVersion": 1,
              "savedAt": "2026-12-25T10:00:00.000Z",
              "snapshot": {
                "year": 2027,
                "startMonth": 1,
                "mode": "1m",
                "canvas": { "presetId": "a4", "widthMm": 210, "heightMm": 297, "orientation": "portrait", "dpi": 300, "displayUnit": "mm", "backgroundColor": "#fff", "bleedMm": 0 },
                "label": { "fontScale": 1.2 },
                "layout": { "templateId": "photo-top", "collagePreset": "grid-2h" },
                "photoOrder": ["p1", "p2"],
                "assignmentsByMode": {
                  "1m": [
                    {
                      "photoId": "p1",
                      "photoTransform": { "zoom": 1.4 },
                      "extraSlots": [
                        { "photoId": "p2", "photoTransform": { "rotationDeg": 180 } }
                      ],
                      "caption": "legacy cap"
                    }
                  ]
                }
              },
              "photoMeta": []
            }
            """;
            File.WriteAllText(paths.DraftJsonPath, legacyJson);

            using var repo = new LocalFileProjectRepository(paths);
            var loaded = await repo.LoadDraftAsync();
            loaded.Should().NotBeNull();
            loaded!.Snapshot.Canvas.BackgroundColor.Should().Be("#FFFFFF");
            loaded.Snapshot.Label.HeaderFontScale.Should().Be(1.2);
            loaded.Snapshot.Label.DayFontScale.Should().Be(1.2);
            var sheet0 = loaded.Snapshot.AssignmentsByMode[CalendarMode.Mode1M]![0];
            sheet0.Slots[0].PhotoId.Should().Be("p1");
            sheet0.Slots[0].PhotoTransform.Zoom.Should().Be(1.4);
            sheet0.Slots[1].PhotoId.Should().Be("p2");
            sheet0.Slots[1].PhotoTransform.RotationDeg.Should().Be(180);
            sheet0.Caption.Should().Be("legacy cap");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task TemplatesAndConcurrentSaves_SerializeCleanlyAndValidateNames()
    {
        var root = CreateTempDir("cf_tpl");
        try
        {
            var paths = new AppDataPaths(overrideRootDir: root);
            using var repo = new LocalFileProjectRepository(paths);
            var state = CalendarState.CreateInitial();

            // 空名拒否
            var emptyAct = () => repo.SaveTemplateAsync("   ", state);
            await emptyAct.Should().ThrowAsync<ArgumentException>();

            // 40 文字上限切り詰め
            var longName = new string('あ', 55);
            var savedLong = await repo.SaveTemplateAsync(longName, state);
            savedLong.Name.Should().HaveLength(AppConstants.MaxTemplateNameLength);

            // 並行保存でも破損ゼロ
            var tasks = Enumerable.Range(1, 5)
                .Select(i => repo.SaveTemplateAsync($"並列テンプレート {i}", state))
                .ToArray();
            await Task.WhenAll(tasks);

            var all = await repo.ListTemplatesAsync();
            all.Should().HaveCount(6);
            all.Should().BeInDescendingOrder(static r => r.CreatedAtUtc);

            await repo.DeleteTemplateAsync(savedLong.Id);
            (await repo.ListTemplatesAsync()).Should().HaveCount(5);
            Directory.GetFiles(paths.TemplatesDir, "*.tmp").Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task BackupRecovery_AndLightweightReference_AndAppSettingsRepository_WorkProperly()
    {
        var root = Path.Combine(Path.GetTempPath(), $"cf-v11-repo-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var paths = new AppDataPaths(overrideRootDir: root);
            using var repo = new LocalFileProjectRepository(paths);
            using var settingsRepo = new LocalFileAppSettingsRepository(paths);

            // 未作成時は空フォルダ・ファイルなしでも既定値を返す
            var defaultSettings = await settingsRepo.LoadAsync();
            defaultSettings.RestoreMode.Should().Be(StartupRestoreMode.AutoRestore);
            defaultSettings.BackupPhotosToCache.Should().BeTrue();
            File.Exists(paths.AppSettingsJsonPath).Should().BeFalse();

            // 設定保存 → 往復読込
            defaultSettings.RestoreMode = StartupRestoreMode.ConfirmBanner;
            defaultSettings.BackupPhotosToCache = false;
            defaultSettings.LastExportFormat = ExportFormat.Png;
            defaultSettings.LastJpegQuality = 88;
            defaultSettings.LastExportDirectory = root;
            defaultSettings.WindowWidth = 1400;
            defaultSettings.WindowHeight = 900;
            defaultSettings.WindowMaximized = true;
            defaultSettings.LastActiveTab = InspectorTab.Layout;
            defaultSettings.LastShowPrintGuides = true;
            defaultSettings.LastSafeMarginMm = 5.0;
            await settingsRepo.SaveAsync(defaultSettings);

            var reloadedSettings = await settingsRepo.LoadAsync();
            reloadedSettings.Should().BeEquivalentTo(defaultSettings);

            // 1 回目の下書き保存 (Year=2027) -> 2 回目 (Year=2028) で 2027 が .bak へ退避される
            var s1 = CalendarState.CreateInitial();
            s1.Year = 2027;
            var realPhoto = Path.Combine(root, "real.jpg");
            File.WriteAllBytes(realPhoto, [0xFF, 0xD8, 0xFF, 0xD9]);
            var asset = new PhotoAssetMeta("p1", "real.jpg", 1200, 900, null, realPhoto);
            s1.PhotoAssets[asset.Id] = asset;
            s1.PhotoOrder.Add(asset.Id);
            s1.Sheets[0].Slots[0] = new PhotoSlot(asset.Id, PhotoTransform.Default);
            await repo.SaveDraftAsync(s1, backupPhotosToCache: false);
            Directory.GetFiles(paths.DraftPhotosDir).Should().BeEmpty("lightweight reference mode skips copying existing files");

            var s2 = CalendarState.CreateInitial();
            s2.Year = 2028;
            await repo.SaveDraftAsync(s2, backupPhotosToCache: true);
            File.Exists(paths.DraftBackupJsonPath).Should().BeTrue();

            // draft.json を意図的に破損させて .bak からの自動復旧を検証
            File.WriteAllText(paths.DraftJsonPath, "{corrupted json!!!");
            var recovered = await repo.LoadDraftAsync();
            recovered.Should().NotBeNull();
            recovered!.Snapshot.Year.Should().Be(2027);

            // ClearDraftAsync で .bak も含めて削除
            await repo.ClearDraftAsync();
            File.Exists(paths.DraftJsonPath).Should().BeFalse();
            File.Exists(paths.DraftBackupJsonPath).Should().BeFalse();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
