using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using CalenderFramer.Application.Abstractions;
using CalenderFramer.Application.Services;
using CalenderFramer.Application.State;
using CalenderFramer.Desktop.Services;
using CalenderFramer.Desktop.ViewModels;
using CalenderFramer.Desktop.Views;
using CalenderFramer.Infrastructure.Export;
using CalenderFramer.Infrastructure.Fonts;
using CalenderFramer.Infrastructure.Imaging;
using CalenderFramer.Infrastructure.Persistence;
using CalenderFramer.Infrastructure.Rendering;
using Microsoft.Extensions.DependencyInjection;

namespace CalenderFramer.Desktop;

public partial class App : Avalonia.Application
{
    private ServiceProvider? _serviceProvider;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IExifReader, ExifDateReader>();
        services.AddSingleton<BundledFontProvider>(_ => new BundledFontProvider());
        services.AddSingleton<SkiaImageLoader>(sp => new SkiaImageLoader(sp.GetRequiredService<IExifReader>()));
        services.AddSingleton<IImageLoader>(sp => sp.GetRequiredService<SkiaImageLoader>());
        services.AddSingleton<ThumbnailCacheService>();
        services.AddSingleton<SkiaSheetRenderer>();
        services.AddSingleton<ISheetRenderer>(sp => sp.GetRequiredService<SkiaSheetRenderer>());
        services.AddSingleton<RasterExporter>();
        services.AddSingleton<VectorPdfExporter>();
        services.AddSingleton<IExportService, ExportCoordinator>();
        services.AddSingleton<AppDataPaths>(_ => new AppDataPaths());
        services.AddSingleton<LocalFileAppSettingsRepository>();
        services.AddSingleton<IAppSettingsRepository>(sp => sp.GetRequiredService<LocalFileAppSettingsRepository>());
        services.AddSingleton<LocalFileProjectRepository>(sp =>
            new LocalFileProjectRepository(
                sp.GetRequiredService<AppDataPaths>(),
                sp.GetRequiredService<IImageLoader>()));
        services.AddSingleton<IProjectRepository>(sp => sp.GetRequiredService<LocalFileProjectRepository>());
        services.AddSingleton<CalendarStore>(sp =>
        {
            var imageLoader = sp.GetRequiredService<IImageLoader>();
            var store = new CalendarStore();
            store.OnAssetDisposed = asset => imageLoader.EvictCache(asset.Id);
            return store;
        });
        services.AddSingleton<AutoSaveCoordinator>(sp =>
            new AutoSaveCoordinator(
                sp.GetRequiredService<CalendarStore>(),
                sp.GetRequiredService<IProjectRepository>(),
                sp.GetRequiredService<IImageLoader>(),
                debounceMs: 1200,
                dispatchToUi: action => Dispatcher.UIThread.CheckAccess()
                    ? RunInline(action)
                    : Dispatcher.UIThread.InvokeAsync(action).GetTask(),
                settingsRepository: sp.GetRequiredService<IAppSettingsRepository>()));
        services.AddSingleton<ToastNotificationService>();
        services.AddSingleton<AvaloniaDialogService>();
        services.AddSingleton<IDialogService>(sp => sp.GetRequiredService<AvaloniaDialogService>());
        services.AddSingleton<MainWindowViewModel>();
        _serviceProvider = services.BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var mainWindow = new MainWindow();
            _serviceProvider.GetRequiredService<AvaloniaDialogService>().OwnerWindow = mainWindow;
            mainWindow.Initialize(_serviceProvider.GetRequiredService<MainWindowViewModel>());
            desktop.MainWindow = mainWindow;
            desktop.Exit += (_, _) => _serviceProvider?.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static Task RunInline(Action action)
    {
        action();
        return Task.CompletedTask;
    }
}
