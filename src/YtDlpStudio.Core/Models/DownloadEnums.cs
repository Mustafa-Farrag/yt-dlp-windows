namespace YtDlpStudio.Core.Models;

public enum DownloadMode
{
    VideoAndAudio,
    AudioOnly,
    VideoOnly
}

public enum QualityPreset
{
    Best,
    P2160,
    P1440,
    P1080,
    P720,
    P480,
    P360,
    AudioBest,
    Audio320K,
    Audio192K,
    Audio128K
}

public enum ContainerFormat
{
    Auto,
    Mp4,
    Mkv,
    WebM,
    Mp3,
    M4a,
    Opus,
    Flac,
    Wav
}

public enum DownloadStatus
{
    Queued,
    FetchingMetadata,
    Downloading,
    PostProcessing,
    Paused,
    Completed,
    Failed,
    Canceled
}

public enum AppThemeMode
{
    System,
    Light,
    Dark
}

public enum UrlKind
{
    Invalid,
    SingleVideo,
    Playlist,
    VideoInPlaylist
}
