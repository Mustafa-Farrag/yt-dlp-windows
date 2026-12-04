namespace YtDlpStudio.Core.Models;

public sealed record AppSettings
{
    public string DefaultOutputDirectory { get; init; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
        "YtDlpStudio");

    public string FilenameTemplate { get; init; } = "%(title)s.%(ext)s";
    public int MaxConcurrentDownloads { get; init; } = 2;
    public AppThemeMode Theme { get; init; } = AppThemeMode.System;
    public bool MinimizeToTray { get; init; } = true;
    public bool ShowNotifications { get; init; } = true;
    public bool ClipboardMonitoring { get; init; }
    public bool StartWithWindows { get; init; }
    public DownloadMode DefaultMode { get; init; } = DownloadMode.VideoAndAudio;
    public QualityPreset DefaultPreset { get; init; } = QualityPreset.Best;
    public ContainerFormat DefaultContainer { get; init; } = ContainerFormat.Auto;
}
