using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace YtDlpStudio.App.Services;

public interface INotificationService
{
    void Initialize();
    void ShowDownloadCompleted(string title, string? outputPath);
    void ShowDownloadFailed(string title, string? error);
}

public sealed class NotificationService : INotificationService
{
    private bool _initialized;

    public void Initialize()
    {
        if (_initialized) return;
        try
        {
            AppNotificationManager.Default.Register();
            _initialized = true;
        }
        catch
        {
            // Ignore if notification platform is unavailable
        }
    }

    public void ShowDownloadCompleted(string title, string? outputPath)
    {
        if (!_initialized) return;
        try
        {
            var notification = new AppNotificationBuilder()
                .AddText("Download Complete")
                .AddText(title)
                .BuildNotification();
            AppNotificationManager.Default.Show(notification);
        }
        catch
        {
            // Ignore toast errors
        }
    }

    public void ShowDownloadFailed(string title, string? error)
    {
        if (!_initialized) return;
        try
        {
            var notification = new AppNotificationBuilder()
                .AddText("Download Failed")
                .AddText(title)
                .AddText(error ?? "Unknown error")
                .BuildNotification();
            AppNotificationManager.Default.Show(notification);
        }
        catch
        {
            // Ignore toast errors
        }
    }
}
