using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using YtDlpStudio.App.Services;
using YtDlpStudio.App.ViewModels;
using YtDlpStudio.Core.Persistence;
using YtDlpStudio.Core.Services;

namespace YtDlpStudio.App;

public partial class App : Application
{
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
        services.AddSingleton<IYtDlpService, YtDlpService>();
        services.AddSingleton<IDependencyUpdater, DependencyUpdater>();

        services.AddSingleton(sp =>
        {
            var settings = sp.GetRequiredService<ISettingsRepository>().Load();
            return new DownloadQueueManager(
                sp.GetRequiredService<IYtDlpService>(),
                sp.GetRequiredService<IDownloadRepository>(),
                settings.MaxConcurrentDownloads);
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
        Services.GetRequiredService<INotificationService>().Initialize();

        _window = Services.GetRequiredService<MainWindow>();
        bool startMinimized = Environment.GetCommandLineArgs().Contains("--minimized", StringComparer.OrdinalIgnoreCase);
        if (!startMinimized)
        {
            _window.Activate();
        }
    }
}
