using CommunityToolkit.Mvvm.ComponentModel;

namespace YtDlpStudio.Core.Models;

public partial class DownloadItem : ObservableObject
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Url { get; init; }

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string? _channel;

    [ObservableProperty]
    private string? _thumbnailUrl;

    public DownloadMode Mode { get; init; } = DownloadMode.VideoAndAudio;
    public QualityPreset Preset { get; init; } = QualityPreset.Best;
    public ContainerFormat Container { get; init; } = ContainerFormat.Auto;
    public string? CustomVideoFormatId { get; init; }
    public string? CustomAudioFormatId { get; init; }
    public SubtitleOptions Subtitles { get; init; } = new();
    public required string OutputDirectory { get; init; }
    public string FilenameTemplate { get; init; } = "%(title)s.%(ext)s";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsActive))]
    [NotifyPropertyChangedFor(nameof(CanPause))]
    [NotifyPropertyChangedFor(nameof(CanResume))]
    [NotifyPropertyChangedFor(nameof(CanCancel))]
    [NotifyPropertyChangedFor(nameof(CanRetry))]
    private DownloadStatus _status = DownloadStatus.Queued;

    [ObservableProperty]
    private double _progressPercent;

    [ObservableProperty]
    private string _speedText = string.Empty;

    [ObservableProperty]
    private string _etaText = string.Empty;

    [ObservableProperty]
    private long _downloadedBytes;

    [ObservableProperty]
    private long? _totalBytes;

    [ObservableProperty]
    private string? _outputFilePath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    [ObservableProperty]
    private DateTimeOffset? _completedAt;

    public bool IsActive => Status is DownloadStatus.Queued or DownloadStatus.FetchingMetadata or DownloadStatus.Downloading or DownloadStatus.PostProcessing;
    public bool CanPause => Status is DownloadStatus.Downloading or DownloadStatus.Queued;
    public bool CanResume => Status == DownloadStatus.Paused;
    public bool CanCancel => Status is DownloadStatus.Queued or DownloadStatus.FetchingMetadata or DownloadStatus.Downloading or DownloadStatus.PostProcessing or DownloadStatus.Paused;
    public bool CanRetry => Status is DownloadStatus.Failed or DownloadStatus.Canceled;
}
