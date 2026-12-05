using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using YtDlpStudio.Core.Models;
using YtDlpStudio.Core.Persistence;
using YtDlpStudio.Core.Services;

namespace YtDlpStudio.App.ViewModels;

public partial class HomeViewModel : ObservableObject
{
    private readonly IYtDlpService _ytDlpService;
    private readonly DownloadQueueManager _queueManager;
    private readonly ISettingsRepository _settingsRepo;

    // The URL actually behind CurrentMedia (set by InspectSingleVideoAsync). AddToQueue compares
    // this against the live UrlInput so it can never enqueue CurrentMedia's title/channel/thumbnail
    // under a URL the user has since changed.
    private string? _inspectedUrl;

    [ObservableProperty]
    private string _urlInput = string.Empty;

    [ObservableProperty]
    private bool _isInspecting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _statusError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMedia))]
    private MediaMetadata? _currentMedia;

    public bool HasError => !string.IsNullOrEmpty(StatusError);
    public bool HasMedia => CurrentMedia is not null;

    [ObservableProperty]
    private DownloadMode _selectedMode = DownloadMode.VideoAndAudio;

    [ObservableProperty]
    private QualityPreset _selectedPreset = QualityPreset.Best;

    [ObservableProperty]
    private ContainerFormat _selectedContainer = ContainerFormat.Auto;

    [ObservableProperty]
    private bool _useCustomStreams;

    [ObservableProperty]
    private FormatStream? _selectedVideoStream;

    [ObservableProperty]
    private FormatStream? _selectedAudioStream;

    [ObservableProperty]
    private bool _subtitlesEnabled;

    [ObservableProperty]
    private bool _embedSubtitles = true;

    [ObservableProperty]
    private string _subtitleLanguages = "en";

    [ObservableProperty]
    private string _outputDirectory = string.Empty;

    [ObservableProperty]
    private string _filenameTemplate = "%(title)s.%(ext)s";

    public ObservableCollection<FormatStream> VideoStreams { get; } = [];
    public ObservableCollection<FormatStream> AudioStreams { get; } = [];

    private static readonly IReadOnlyList<QualityPreset> VideoPresets =
        [QualityPreset.Best, QualityPreset.P2160, QualityPreset.P1440, QualityPreset.P1080, QualityPreset.P720, QualityPreset.P480, QualityPreset.P360];

    private static readonly IReadOnlyList<QualityPreset> AudioPresets =
        [QualityPreset.AudioBest, QualityPreset.Audio320K, QualityPreset.Audio192K, QualityPreset.Audio128K];

    private static readonly IReadOnlyList<ContainerFormat> VideoContainers =
        [ContainerFormat.Auto, ContainerFormat.Mp4, ContainerFormat.Mkv, ContainerFormat.WebM];

    private static readonly IReadOnlyList<ContainerFormat> AudioContainers =
        [ContainerFormat.Auto, ContainerFormat.Mp3, ContainerFormat.M4a, ContainerFormat.Opus, ContainerFormat.Flac, ContainerFormat.Wav];

    [ObservableProperty]
    private IReadOnlyList<QualityPreset> _filteredPresets = VideoPresets;

    [ObservableProperty]
    private IReadOnlyList<ContainerFormat> _filteredContainers = VideoContainers;

    public IReadOnlyList<DownloadMode> Modes { get; } = Enum.GetValues<DownloadMode>();

    [ObservableProperty]
    private string _estimatedSizeText = string.Empty;

    public event EventHandler<string>? PlaylistRequested;
    public event EventHandler<string>? VideoOrPlaylistPromptRequested;

    /// <summary>Raised after the preset/container lists were swapped so the view can re-assert the selection.</summary>
    public event EventHandler? OptionsRefreshed;

    public HomeViewModel(
        IYtDlpService ytDlpService,
        DownloadQueueManager queueManager,
        ISettingsRepository settingsRepo)
    {
        _ytDlpService = ytDlpService;
        _queueManager = queueManager;
        _settingsRepo = settingsRepo;

        var settings = _settingsRepo.Load();
        _outputDirectory = settings.DefaultOutputDirectory;
        _filenameTemplate = settings.FilenameTemplate;
        _selectedMode = settings.DefaultMode;
        RefreshModeOptions();
        _selectedPreset = FilteredPresets.Contains(settings.DefaultPreset) ? settings.DefaultPreset : FilteredPresets.First();
        _selectedContainer = FilteredContainers.Contains(settings.DefaultContainer) ? settings.DefaultContainer : ContainerFormat.Auto;
    }

    partial void OnSelectedModeChanged(DownloadMode value)
    {
        RefreshModeOptions();
        UpdateEstimatedSize();
    }

    partial void OnSelectedPresetChanged(QualityPreset value) => UpdateEstimatedSize();
    partial void OnUseCustomStreamsChanged(bool value) => UpdateEstimatedSize();
    partial void OnSelectedVideoStreamChanged(FormatStream? value) => UpdateEstimatedSize();
    partial void OnSelectedAudioStreamChanged(FormatStream? value) => UpdateEstimatedSize();

    private void RefreshModeOptions()
    {
        var presets = SelectedMode == DownloadMode.AudioOnly ? AudioPresets : VideoPresets;
        var containers = SelectedMode == DownloadMode.AudioOnly ? AudioContainers : VideoContainers;

        // Decide the target selection BEFORE swapping the lists, so nothing the ComboBox
        // does while its ItemsSource changes can influence the outcome.
        var preset = presets.Contains(SelectedPreset) ? SelectedPreset : presets[0];
        var container = containers.Contains(SelectedContainer) ? SelectedContainer : ContainerFormat.Auto;

        FilteredPresets = presets;
        FilteredContainers = containers;
        SelectedPreset = preset;
        SelectedContainer = container;

        // Swapping ItemsSource clears the ComboBox selection. If the VM value did not change
        // (e.g. Container Auto -> Auto) no PropertyChanged fires, so force a re-push.
        OnPropertyChanged(nameof(SelectedPreset));
        OnPropertyChanged(nameof(SelectedContainer));
        OptionsRefreshed?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateEstimatedSize()
    {
        if (CurrentMedia is null)
        {
            EstimatedSizeText = string.Empty;
            return;
        }

        long? totalBytes = null;
        if (UseCustomStreams)
        {
            totalBytes = SelectedMode switch
            {
                DownloadMode.AudioOnly => SelectedAudioStream?.FileSizeBytes,
                DownloadMode.VideoOnly => SelectedVideoStream?.FileSizeBytes,
                _ => (SelectedVideoStream?.FileSizeBytes ?? 0) + (SelectedAudioStream?.FileSizeBytes ?? 0)
            };
        }
        else
        {
            int? maxH = SelectedPreset switch
            {
                QualityPreset.P2160 => 2160,
                QualityPreset.P1440 => 1440,
                QualityPreset.P1080 => 1080,
                QualityPreset.P720 => 720,
                QualityPreset.P480 => 480,
                QualityPreset.P360 => 360,
                _ => null
            };
            var bestVideo = CurrentMedia.VideoStreams
                .Where(v => !maxH.HasValue || (v.Height ?? 0) <= maxH.Value)
                .FirstOrDefault();
            var bestAudio = CurrentMedia.AudioStreams.FirstOrDefault();

            totalBytes = SelectedMode switch
            {
                DownloadMode.AudioOnly => bestAudio?.FileSizeBytes,
                DownloadMode.VideoOnly => bestVideo?.FileSizeBytes,
                _ => (bestVideo?.FileSizeBytes ?? 0) + (bestAudio?.FileSizeBytes ?? 0)
            };
        }

        if (totalBytes is > 0)
        {
            string[] units = ["B", "KB", "MB", "GB"];
            double size = totalBytes.Value;
            int u = 0;
            while (size >= 1024 && u < units.Length - 1) { size /= 1024; u++; }
            EstimatedSizeText = $"Estimated size: ~{size:0.##} {units[u]}";
        }
        else
        {
            EstimatedSizeText = "Estimated size: unknown";
        }
    }

    [RelayCommand]
    private async Task InspectAsync()
    {
        StatusError = null;
        var url = UrlInput.Trim();
        var kind = YouTubeUrlClassifier.Classify(url);

        if (kind == UrlKind.Invalid)
        {
            StatusError = "Please enter a valid YouTube video or playlist URL.";
            return;
        }

        if (kind == UrlKind.VideoInPlaylist)
        {
            VideoOrPlaylistPromptRequested?.Invoke(this, url);
            return;
        }

        if (kind == UrlKind.Playlist)
        {
            PlaylistRequested?.Invoke(this, url);
            return;
        }

        await InspectSingleVideoAsync(url);
    }

    public async Task InspectSingleVideoAsync(string url)
    {
        IsInspecting = true;
        StatusError = null;
        try
        {
            var meta = await _ytDlpService.InspectUrlAsync(url, flatPlaylist: false);
            CurrentMedia = meta;
            _inspectedUrl = url.Trim();

            VideoStreams.Clear();
            foreach (var v in meta.VideoStreams) VideoStreams.Add(v);

            AudioStreams.Clear();
            foreach (var a in meta.AudioStreams) AudioStreams.Add(a);

            SelectedVideoStream = VideoStreams.FirstOrDefault();
            SelectedAudioStream = AudioStreams.FirstOrDefault();
            UpdateEstimatedSize();
        }
        catch (Exception ex)
        {
            StatusError = ex.Message;
        }
        finally
        {
            IsInspecting = false;
        }
    }

    [RelayCommand]
    private void AddToQueue()
    {
        var typedUrl = UrlInput.Trim();
        var kind = YouTubeUrlClassifier.Classify(typedUrl);

        if (kind == UrlKind.Playlist)
        {
            // A bare playlist URL has no single video to enqueue; silently downloading the whole
            // playlist as one "item" (yt-dlp's default behavior for a playlist URL) ignores per-video
            // titles/progress entirely. Route it through the dedicated playlist picker instead.
            StatusError = "This is a playlist URL. Click Inspect to choose which videos to queue.";
            return;
        }

        // Only trust CurrentMedia's title/channel/thumbnail if the box still holds the URL that
        // produced it (ignoring a list/index query difference from the video-in-playlist flow).
        // Otherwise the user edited the URL after inspecting and the old metadata is stale.
        bool matchesInspected = CurrentMedia is not null && _inspectedUrl is not null &&
            string.Equals(
                YouTubeUrlClassifier.StripPlaylistFromVideoUrl(typedUrl),
                YouTubeUrlClassifier.StripPlaylistFromVideoUrl(_inspectedUrl),
                StringComparison.OrdinalIgnoreCase);

        string url;
        string title;
        string? channel;
        string? thumbnailUrl;

        if (matchesInspected)
        {
            url = CurrentMedia!.WebpageUrl;
            title = CurrentMedia.Title;
            channel = CurrentMedia.Channel;
            thumbnailUrl = CurrentMedia.ThumbnailUrl;
        }
        else
        {
            if (kind == UrlKind.Invalid)
            {
                StatusError = "Please enter a valid YouTube URL first.";
                return;
            }

            url = kind == UrlKind.VideoInPlaylist ? YouTubeUrlClassifier.StripPlaylistFromVideoUrl(typedUrl) : typedUrl;
            title = url;
            channel = null;
            thumbnailUrl = null;
        }

        var item = new DownloadItem
        {
            Url = url,
            Title = title,
            Channel = channel,
            ThumbnailUrl = thumbnailUrl,
            Mode = SelectedMode,
            Preset = SelectedPreset,
            Container = SelectedContainer,
            CustomVideoFormatId = UseCustomStreams ? SelectedVideoStream?.FormatId : null,
            CustomAudioFormatId = UseCustomStreams ? SelectedAudioStream?.FormatId : null,
            Subtitles = new SubtitleOptions
            {
                Enabled = SubtitlesEnabled,
                EmbedInVideo = EmbedSubtitles,
                Languages = SubtitleLanguages
            },
            OutputDirectory = OutputDirectory,
            FilenameTemplate = FilenameTemplate
        };

        _queueManager.Enqueue(item);
        StatusError = null;
    }

    [RelayCommand]
    private void InsertTemplateToken(string token)
    {
        FilenameTemplate = string.IsNullOrWhiteSpace(FilenameTemplate)
            ? $"{token}.%(ext)s"
            : FilenameTemplate.Replace(".%(ext)s", $" - {token}.%(ext)s");
    }
}
