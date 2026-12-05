using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using YtDlpStudio.App.ViewModels;
using YtDlpStudio.Core.Models;
using YtDlpStudio.Core.Services;

namespace YtDlpStudio.App.Views;

public sealed partial class PlaylistPickerDialog : ContentDialog
{
    private readonly string _baseOutputDir;
    private readonly string _filenameTemplate;

    public PlaylistPickerViewModel ViewModel { get; }

    public PlaylistPickerDialog(
        MediaMetadata playlistMeta,
        DownloadMode mode,
        QualityPreset preset,
        ContainerFormat container,
        string baseOutputDir,
        string filenameTemplate,
        bool subtitlesEnabled,
        bool embedSubtitles,
        string subtitleLanguages)
    {
        _baseOutputDir = baseOutputDir;
        _filenameTemplate = filenameTemplate;

        ViewModel = App.Current.Services.GetRequiredService<PlaylistPickerViewModel>();
        ViewModel.Load(playlistMeta, mode, preset, container, subtitlesEnabled, embedSubtitles, subtitleLanguages);
        InitializeComponent();
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var queue = App.Current.Services.GetRequiredService<DownloadQueueManager>();
        var targetDir = ViewModel.CreateSubfolder
            ? Path.Combine(_baseOutputDir, SanitizeFolderName(ViewModel.PlaylistTitle))
            : _baseOutputDir;

        var selected = ViewModel.Entries.Where(e => e.IsSelected).ToList();
        // Every entry downloads as its own --no-playlist URL (see YtDlpArgumentBuilder), so yt-dlp
        // never has playlist context and always prints "NA" for %(playlist_index)s. Substitute it
        // here instead, using each entry's actual position in the playlist.
        int indexWidth = ViewModel.Entries.Count.ToString().Length;

        var subtitles = new SubtitleOptions
        {
            Enabled = ViewModel.SubtitlesEnabled,
            EmbedInVideo = ViewModel.EmbedSubtitles,
            Languages = ViewModel.SubtitleLanguages
        };

        var items = selected.Select(e => new DownloadItem
        {
            Url = e.Entry.Url,
            Title = e.Entry.Title,
            Channel = e.Entry.Channel,
            ThumbnailUrl = e.Entry.ThumbnailUrl,
            Mode = ViewModel.SelectedMode,
            Preset = ViewModel.SelectedPreset,
            Container = ViewModel.SelectedContainer,
            Subtitles = subtitles,
            OutputDirectory = targetDir,
            FilenameTemplate = ResolvePlaylistIndexToken(_filenameTemplate, e.Entry.Index, indexWidth)
        });

        queue.EnqueueRange(items);
    }

    private static string ResolvePlaylistIndexToken(string template, int index, int indexWidth)
    {
        const string token = "%(playlist_index)s";
        return !template.Contains(token, StringComparison.Ordinal)
            ? template
            : template.Replace(token, index.ToString().PadLeft(indexWidth, '0'), StringComparison.Ordinal);
    }

    private static string SanitizeFolderName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
    }
}
