using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using YtDlpStudio.App.Services;
using YtDlpStudio.Core.Models;
using YtDlpStudio.Core.Persistence;
using YtDlpStudio.Core.Services;

namespace YtDlpStudio.App.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly ISettingsRepository _settingsRepo;
    private readonly IBinaryLocator _binaryLocator;
    private readonly IDependencyUpdater _dependencyUpdater;
    private readonly DownloadQueueManager _queueManager;
    private readonly ClipboardMonitorService _clipboardMonitor;

    [ObservableProperty]
    private string _defaultOutputDirectory = string.Empty;

    [ObservableProperty]
    private string _filenameTemplate = "%(title)s.%(ext)s";

    [ObservableProperty]
    private int _maxConcurrentDownloads = 2;

    [ObservableProperty]
    private AppThemeMode _selectedTheme = AppThemeMode.System;

    [ObservableProperty]
    private bool _minimizeToTray = true;

    [ObservableProperty]
    private bool _showNotifications = true;

    [ObservableProperty]
    private bool _clipboardMonitoring;

    [ObservableProperty]
    private bool _startWithWindows;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanUpdateYtDlp))]
    private bool _isUpdatingYtDlp;

    public bool CanUpdateYtDlp => !IsUpdatingYtDlp;

    [ObservableProperty]
    private string _updateStatusMessage = string.Empty;

    public ObservableCollection<BinaryDiagnostics> Binaries { get; } = [];
    public IReadOnlyList<AppThemeMode> Themes { get; } = Enum.GetValues<AppThemeMode>();

    public event EventHandler<AppThemeMode>? ThemeChanged;

    public SettingsViewModel(
        ISettingsRepository settingsRepo,
        IBinaryLocator binaryLocator,
        IDependencyUpdater dependencyUpdater,
        DownloadQueueManager queueManager,
        ClipboardMonitorService clipboardMonitor)
    {
        _settingsRepo = settingsRepo;
        _binaryLocator = binaryLocator;
        _dependencyUpdater = dependencyUpdater;
        _queueManager = queueManager;
        _clipboardMonitor = clipboardMonitor;

        LoadSettings();
    }

    private void LoadSettings()
    {
        var s = _settingsRepo.Load();
        DefaultOutputDirectory = s.DefaultOutputDirectory;
        FilenameTemplate = s.FilenameTemplate;
        MaxConcurrentDownloads = s.MaxConcurrentDownloads;
        SelectedTheme = s.Theme;
        MinimizeToTray = s.MinimizeToTray;
        ShowNotifications = s.ShowNotifications;
        ClipboardMonitoring = s.ClipboardMonitoring;
        StartWithWindows = StartupManager.IsEnabled();
    }

    [RelayCommand]
    private void Save()
    {
        var current = _settingsRepo.Load();
        var updated = current with
        {
            DefaultOutputDirectory = DefaultOutputDirectory,
            FilenameTemplate = FilenameTemplate,
            MaxConcurrentDownloads = Math.Clamp(MaxConcurrentDownloads, 1, 5),
            Theme = SelectedTheme,
            MinimizeToTray = MinimizeToTray,
            ShowNotifications = ShowNotifications,
            ClipboardMonitoring = ClipboardMonitoring,
            StartWithWindows = StartWithWindows
        };

        _settingsRepo.Save(updated);
        _queueManager.MaxConcurrentDownloads = updated.MaxConcurrentDownloads;
        _clipboardMonitor.IsEnabled = updated.ClipboardMonitoring;
        StartupManager.SetEnabled(updated.StartWithWindows);
        ThemeChanged?.Invoke(this, updated.Theme);
        UpdateStatusMessage = "Settings saved.";
    }

    [RelayCommand]
    public async Task RefreshDiagnosticsAsync()
    {
        Binaries.Clear();
        var results = await _binaryLocator.GetDiagnosticsAsync();
        foreach (var b in results)
        {
            Binaries.Add(b);
        }
    }

    [RelayCommand]
    private async Task UpdateYtDlpAsync()
    {
        IsUpdatingYtDlp = true;
        UpdateStatusMessage = "Checking for yt-dlp updates...";
        try
        {
            var current = Binaries.FirstOrDefault(b => b.Name == "yt-dlp")?.Version;
            var check = await _dependencyUpdater.CheckYtDlpUpdateAsync(current);
            if (!check.UpdateAvailable)
            {
                UpdateStatusMessage = $"yt-dlp is already up to date ({current ?? "latest"}).";
                return;
            }

            UpdateStatusMessage = $"Downloading yt-dlp {check.LatestVersion}...";
            await _dependencyUpdater.UpdateYtDlpAsync();
            await RefreshDiagnosticsAsync();
            UpdateStatusMessage = $"Updated yt-dlp to {check.LatestVersion} in %LocalAppData%\\YtDlpStudio\\bin.";
        }
        catch (Exception ex)
        {
            UpdateStatusMessage = $"Update failed: {ex.Message}";
        }
        finally
        {
            IsUpdatingYtDlp = false;
        }
    }
}
