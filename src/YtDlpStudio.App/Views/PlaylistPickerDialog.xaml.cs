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
        string filenameTemplate)
    {
        _baseOutputDir = baseOutputDir;
        _filenameTemplate = filenameTemplate;

        ViewModel = App.Current.Services.GetRequiredService<PlaylistPickerViewModel>();
        ViewModel.Load(playlistMeta, mode, preset, container);
        InitializeComponent();
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var queue = App.Current.Services.GetRequiredService<DownloadQueueManager>();
        var targetDir = ViewModel.CreateSubfolder
            ? Path.Combine(_baseOutputDir, SanitizeFolderName(ViewModel.PlaylistTitle))
            : _baseOutputDir;

        var items = ViewModel.Entries
            .Where(e => e.IsSelected)
            .Select(e => new DownloadItem
            {
                Url = e.Entry.Url,
                Title = e.Entry.Title,
                Channel = e.Entry.Channel,
                ThumbnailUrl = e.Entry.ThumbnailUrl,
                Mode = ViewModel.SelectedMode,
                Preset = ViewModel.SelectedPreset,
                Container = ViewModel.SelectedContainer,
                OutputDirectory = targetDir,
                FilenameTemplate = _filenameTemplate
            });

        queue.EnqueueRange(items);
    }

    private static string SanitizeFolderName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
    }
}
