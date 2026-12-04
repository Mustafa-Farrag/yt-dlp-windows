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

    public IReadOnlyList<DownloadMode> Modes { get; } = Enum.GetValues<DownloadMode>();
    public IReadOnlyList<QualityPreset> Presets { get; } = Enum.GetValues<QualityPreset>();
    public IReadOnlyList<ContainerFormat> Containers { get; } = Enum.GetValues<ContainerFormat>();

    public event EventHandler<string>? PlaylistRequested;
    public event EventHandler<string>? VideoOrPlaylistPromptRequested;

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
        _selectedPreset = settings.DefaultPreset;
        _selectedContainer = settings.DefaultContainer;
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

            VideoStreams.Clear();
            foreach (var v in meta.VideoStreams) VideoStreams.Add(v);

            AudioStreams.Clear();
            foreach (var a in meta.AudioStreams) AudioStreams.Add(a);

            SelectedVideoStream = VideoStreams.FirstOrDefault();
            SelectedAudioStream = AudioStreams.FirstOrDefault();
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
        var url = CurrentMedia?.WebpageUrl ?? UrlInput.Trim();
        if (YouTubeUrlClassifier.Classify(url) == UrlKind.Invalid)
        {
            StatusError = "Please enter a valid YouTube URL first.";
            return;
        }

        var item = new DownloadItem
        {
            Url = url,
            Title = CurrentMedia?.Title ?? url,
            Channel = CurrentMedia?.Channel,
            ThumbnailUrl = CurrentMedia?.ThumbnailUrl,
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
