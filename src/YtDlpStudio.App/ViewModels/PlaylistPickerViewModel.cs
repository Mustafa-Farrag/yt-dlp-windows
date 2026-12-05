using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using YtDlpStudio.Core.Models;

namespace YtDlpStudio.App.ViewModels;

public partial class SelectablePlaylistEntry(PlaylistEntry entry) : ObservableObject
{
    public PlaylistEntry Entry { get; } = entry;

    [ObservableProperty]
    private bool _isSelected = true;
}

public partial class PlaylistPickerViewModel : ObservableObject
{
    [ObservableProperty]
    private string _playlistTitle = string.Empty;

    [ObservableProperty]
    private string _rangeFilter = string.Empty;

    [ObservableProperty]
    private bool _createSubfolder = true;

    [ObservableProperty]
    private DownloadMode _selectedMode = DownloadMode.VideoAndAudio;

    [ObservableProperty]
    private QualityPreset _selectedPreset = QualityPreset.Best;

    [ObservableProperty]
    private ContainerFormat _selectedContainer = ContainerFormat.Auto;

    [ObservableProperty]
    private bool _subtitlesEnabled;

    [ObservableProperty]
    private bool _embedSubtitles = true;

    [ObservableProperty]
    private string _subtitleLanguages = "en";

    public ObservableCollection<SelectablePlaylistEntry> Entries { get; } = [];
    public IReadOnlyList<DownloadMode> Modes { get; } = Enum.GetValues<DownloadMode>();
    public IReadOnlyList<QualityPreset> Presets { get; } = Enum.GetValues<QualityPreset>();
    public IReadOnlyList<ContainerFormat> Containers { get; } = Enum.GetValues<ContainerFormat>();

    public void Load(
        MediaMetadata playlistMeta,
        DownloadMode defaultMode,
        QualityPreset defaultPreset,
        ContainerFormat defaultContainer,
        bool subtitlesEnabled,
        bool embedSubtitles,
        string subtitleLanguages)
    {
        PlaylistTitle = playlistMeta.Title;
        SelectedMode = defaultMode;
        SelectedPreset = defaultPreset;
        SelectedContainer = defaultContainer;
        SubtitlesEnabled = subtitlesEnabled;
        EmbedSubtitles = embedSubtitles;
        SubtitleLanguages = subtitleLanguages;

        Entries.Clear();
        foreach (var e in playlistMeta.PlaylistEntries)
        {
            Entries.Add(new SelectablePlaylistEntry(e));
        }
    }

    [RelayCommand]
    private void SelectAll()
    {
        foreach (var item in Entries) item.IsSelected = true;
    }

    [RelayCommand]
    private void SelectNone()
    {
        foreach (var item in Entries) item.IsSelected = false;
    }

    [RelayCommand]
    private void ApplyRangeFilter()
    {
        if (string.IsNullOrWhiteSpace(RangeFilter)) return;
        var selectedIndices = new HashSet<int>();

        foreach (var part in RangeFilter.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var dash = part.IndexOf('-');
            if (dash > 0 &&
                int.TryParse(part[..dash], out int start) &&
                int.TryParse(part[(dash + 1)..], out int end))
            {
                for (int i = Math.Min(start, end); i <= Math.Max(start, end); i++)
                    selectedIndices.Add(i);
            }
            else if (int.TryParse(part, out int single))
            {
                selectedIndices.Add(single);
            }
        }

        foreach (var item in Entries)
        {
            item.IsSelected = selectedIndices.Contains(item.Entry.Index);
        }
    }
}
