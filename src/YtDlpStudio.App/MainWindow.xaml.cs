using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System.Runtime.InteropServices;
using WinRT.Interop;
using YtDlpStudio.App.Services;
using YtDlpStudio.App.Views;
using YtDlpStudio.Core.Models;
using YtDlpStudio.Core.Persistence;
using YtDlpStudio.Core.Services;

namespace YtDlpStudio.App;

public sealed partial class MainWindow : Window
{
    private readonly ISettingsRepository _settingsRepo;
    private readonly IBinaryLocator _binaryLocator;
    private readonly DownloadQueueManager _queueManager;
    private readonly ClipboardMonitorService _clipboardMonitor;
    private readonly INotificationService _notificationService;
    private string? _pendingClipboardUrl;
    private bool _isExiting;

    public IRelayCommand ShowWindowCommand { get; }
    public IRelayCommand ExitCommand { get; }

    public MainWindow(
        ISettingsRepository settingsRepo,
        IBinaryLocator binaryLocator,
        DownloadQueueManager queueManager,
        ClipboardMonitorService clipboardMonitor,
        INotificationService notificationService)
    {
        _settingsRepo = settingsRepo;
        _binaryLocator = binaryLocator;
        _queueManager = queueManager;
        _clipboardMonitor = clipboardMonitor;
        _notificationService = notificationService;

        ShowWindowCommand = new RelayCommand(RestoreFromTray);
        ExitCommand = new RelayCommand(ExitApplication);

        InitializeComponent();
        SystemBackdrop = new MicaBackdrop();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        var settings = _settingsRepo.Load();
        ApplyTheme(settings.Theme);

        var hwnd = WindowNative.GetWindowHandle(this);
        _clipboardMonitor.IsEnabled = settings.ClipboardMonitoring;
        _clipboardMonitor.Attach(hwnd);
        _clipboardMonitor.YouTubeUrlDetected += OnClipboardUrlDetected;

        _queueManager.ItemCompleted += (_, item) =>
        {
            if (_settingsRepo.Load().ShowNotifications)
                _notificationService.ShowDownloadCompleted(item.Title, item.OutputFilePath);
        };
        _queueManager.ItemFailed += (_, item) =>
        {
            if (_settingsRepo.Load().ShowNotifications)
                _notificationService.ShowDownloadFailed(item.Title, item.ErrorMessage);
        };

        AppWindow.Closing += OnAppWindowClosing;

        var binaries = _binaryLocator.Locate();
        if (!binaries.AllRequiredPresent)
        {
            TopInfoBar.Message = "yt-dlp.exe or ffmpeg.exe was not found. Go to Settings → Dependencies & Updates to download or inspect.";
            TopInfoBar.IsOpen = true;
        }

        NavView.SelectedItem = NavView.MenuItems[0];
    }

    public void ApplyTheme(AppThemeMode mode)
    {
        RootGrid.RequestedTheme = mode switch
        {
            AppThemeMode.Light => ElementTheme.Light,
            AppThemeMode.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default
        };
    }

    /// <summary>
    /// Used for a --minimized launch and for "close to tray": the window is minimized rather than
    /// truly AppWindow.Hide()'d. A real Hide()/Show() round-trip tears down and recreates the
    /// window's compositor surface — with MicaBackdrop that recreation is what made restoring take
    /// several seconds. A minimized window keeps its swapchain/backdrop alive, so un-minimizing is a
    /// normal, near-instant OS operation. The tool-window style keeps it out of the taskbar and
    /// Alt+Tab while minimized, so it still reads as "gone" to the tray icon.
    /// </summary>
    public void HideToTray()
    {
        SetToolWindowStyle(isToolWindow: true);
        AppWindow.IsShownInSwitchers = false;
        (AppWindow.Presenter as OverlappedPresenter)?.Minimize();
    }

    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (!_isExiting && _settingsRepo.Load().MinimizeToTray)
        {
            args.Cancel = true;
            HideToTray();
        }
    }

    private void RestoreFromTray()
    {
        // Restore the taskbar/Alt+Tab presence before un-minimizing, so the window reappears there
        // correctly instead of flashing in as a "tool window".
        SetToolWindowStyle(isToolWindow: false);
        AppWindow.IsShownInSwitchers = true;
        (AppWindow.Presenter as OverlappedPresenter)?.Restore();
        Activate();
    }

    private void SetToolWindowStyle(bool isToolWindow)
    {
        var hwnd = WindowNative.GetWindowHandle(this);
        var exStyle = GetWindowLongPtrW(hwnd, GWL_EXSTYLE).ToInt64();
        exStyle = isToolWindow
            ? (exStyle & ~WS_EX_APPWINDOW) | WS_EX_TOOLWINDOW
            : (exStyle & ~WS_EX_TOOLWINDOW) | WS_EX_APPWINDOW;
        SetWindowLongPtrW(hwnd, GWL_EXSTYLE, (nint)exStyle);
    }

    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_TOOLWINDOW = 0x00000080;
    private const long WS_EX_APPWINDOW = 0x00040000;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern nint GetWindowLongPtrW(nint hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern nint SetWindowLongPtrW(nint hWnd, int nIndex, nint dwNewLong);

    private void OnClipboardUrlDetected(object? sender, string url)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            _pendingClipboardUrl = url;
            ClipboardInfoBar.Message = url;
            ClipboardInfoBar.IsOpen = true;
        });
    }

    private void InfoBarAction_Click(object sender, RoutedEventArgs e)
    {
        if (_pendingClipboardUrl is null) return;
        ClipboardInfoBar.IsOpen = false;
        NavView.SelectedItem = NavView.MenuItems[0];
        if (ContentFrame.Content is HomePage home)
        {
            home.SetUrlAndInspect(_pendingClipboardUrl);
        }
        RestoreFromTray();
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.IsSettingsSelected)
        {
            ContentFrame.Navigate(typeof(SettingsPage));
            return;
        }

        if (args.SelectedItemContainer?.Tag is string tag)
        {
            switch (tag)
            {
                case "home":
                    ContentFrame.Navigate(typeof(HomePage));
                    break;
                case "queue":
                    ContentFrame.Navigate(typeof(QueuePage));
                    break;
            }
        }
    }

    private void TrayOpen_Click(object sender, RoutedEventArgs e) => RestoreFromTray();

    private void TrayPauseAll_Click(object sender, RoutedEventArgs e) => _queueManager.PauseAll();

    private void ExitApplication()
    {
        _isExiting = true;
        // Graceful partner to the Job-Object kill-on-close backstop: cancel in-flight downloads'
        // tokens now (so they land as Paused on next launch) rather than relying solely on the
        // process-tree kill that follows Environment.Exit.
        _queueManager.CancelAllForShutdown();
        _clipboardMonitor.Dispose();
        TrayIcon.Dispose();
        Close();
        Application.Current.Exit();
        Environment.Exit(0);
    }
}
