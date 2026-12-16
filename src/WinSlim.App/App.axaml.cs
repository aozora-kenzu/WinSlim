using System.Net;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using WinSlim.App.ViewModels;
using WinSlim.App.Views;
using WinSlim.Core;
using WinSlim.Core.Services;

namespace WinSlim.App;

// Inisialisasi layanan portable WinSlim dan jendela utama desktop
[SupportedOSPlatform("windows")]
public sealed class App : Application
{
    private HttpClient? _httpClient;
    private MainWindowViewModel? _mainViewModel;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var paths = new PortablePaths();
            paths.EnsureDirectories();

            var storage = new PortableStorageService(paths);
            var settings = storage.LoadSettings();

            var log = new LogService(paths);
            log.PruneOldLogs(settings.MaxLogRetentionDays);

            var registry = new WindowsRegistryAccessor();
            var services = new WindowsServiceAccessor();
            var processRunner = new ProcessRunner();
            var tasks = new WindowsScheduledTaskAccessor(processRunner);
            var powerOverlay = new WindowsPowerOverlayAccessor();

            var engine = new TweakEngine(registry, services, tasks, processRunner, storage, log, powerOverlay);
            var backupService = new BackupRestoreService(storage, engine, log);
            var restorePointService = new WindowsRestorePointService(processRunner, log);
            var appxService = new AppxManagerService(processRunner, log, registry);
            var defenderService = new WindowsDefenderService(processRunner, registry, services, engine, log);
            var personalizeService = new PersonalizeService(registry, log, storage, powerOverlay);
            var systemInfoService = new SystemInfoService();

            var handler = new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                ConnectTimeout = TimeSpan.FromSeconds(15)
            };
            _httpClient = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(30)
            };
            _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(
                $"{AppMetadata.AppName}/{AppMetadata.Version} (+{AppMetadata.Website})");

            var updateService = new GitHubUpdateService(_httpClient, log);

            _mainViewModel = new MainWindowViewModel(
                storage,
                log,
                engine,
                backupService,
                restorePointService,
                appxService,
                defenderService,
                personalizeService,
                systemInfoService,
                updateService,
                services,
                tasks);

            var window = new MainWindow(_mainViewModel, storage);
            desktop.MainWindow = window;

            desktop.ShutdownRequested += (_, _) =>
            {
                _mainViewModel?.Dispose();
                _httpClient?.Dispose();
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
