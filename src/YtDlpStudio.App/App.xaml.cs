using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using YtDlpStudio.App.Services;
using YtDlpStudio.App.ViewModels;
using YtDlpStudio.Core.Persistence;
using YtDlpStudio.Core.Services;

namespace YtDlpStudio.App;

public partial class App : Application
{
    private static Mutex? _instanceMutex;
    private Window? _window;

    public IServiceProvider Services { get; }

    public new static App Current => (App)Application.Current;

    public App()
    {
        InitializeComponent();
        Services = ConfigureServices();
    }

    private static IServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();

        services.AddSingleton(_ =>
        {
            var db = new SqliteDatabase();
            db.Initialize();
            return db;
        });
        services.AddSingleton<IDownloadRepository, DownloadRepository>();
        services.AddSingleton<ISettingsRepository, SettingsRepository>();

        services.AddSingleton<IBinaryLocator, BinaryLocator>();
        services.AddSingleton<JobObjectManager>();
        services.AddSingleton<IYtDlpService, YtDlpService>();
        services.AddSingleton<IDependencyUpdater, DependencyUpdater>();

        services.AddSingleton(sp =>
        {
            var settings = sp.GetRequiredService<ISettingsRepository>().Load();
            var queueManager = new DownloadQueueManager(
                sp.GetRequiredService<IYtDlpService>(),
                sp.GetRequiredService<IDownloadRepository>(),
                settings.MaxConcurrentDownloads);

            // Items left Queued by a previous run (closed before they started) never resume on
            // their own; CanResume only covers Paused. Do this once, right after construction.
            queueManager.ResumePending();
            return queueManager;
        });

        services.AddSingleton<INotificationService, NotificationService>();
        services.AddSingleton<ClipboardMonitorService>();

        services.AddTransient<HomeViewModel>();
        services.AddTransient<PlaylistPickerViewModel>();
        services.AddTransient<QueueViewModel>();
        services.AddTransient<SettingsViewModel>();
        services.AddSingleton<MainWindow>();

        return services.BuildServiceProvider();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _instanceMutex = new Mutex(true, "YtDlpStudio_SingleInstance_Mutex", out var createdNew);
        if (!createdNew)
        {
            // Another instance already owns the mutex (and, with it, the SQLite database and the
            // tray icon). Running two instances against the same DB file is what corrupts the
            // queue, so this instance exits immediately instead of opening a second window.
            _instanceMutex.Dispose();
            Environment.Exit(0);
            return;
        }

        Services.GetRequiredService<INotificationService>().Initialize();

        _window = Services.GetRequiredService<MainWindow>();

        // Always Activate(): that's what fully realizes the visual tree and compositor/message-pump
        // context the tray icon needs to actually receive clicks (ForceCreate() alone made the icon
        // visible but inert — clicking it did nothing). For --minimized, activate then immediately
        // hide, instead of skipping activation altogether.
        _window.Activate();

        bool startMinimized = Environment.GetCommandLineArgs().Contains("--minimized", StringComparer.OrdinalIgnoreCase);
        if (startMinimized)
        {
            // Hiding synchronously, in the same call stack as Activate(), can leave AppWindow's
            // visibility state inconsistent before the activation message has actually been
            // processed — Show() afterwards then silently does nothing. Deferring to the next
            // dispatcher tick lets Activate() fully complete first.
            var mainWindow = (MainWindow)_window;
            mainWindow.DispatcherQueue.TryEnqueue(mainWindow.HideToTray);
        }
    }
}
