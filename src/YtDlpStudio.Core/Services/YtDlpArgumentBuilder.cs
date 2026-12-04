using YtDlpStudio.Core.Models;

namespace YtDlpStudio.Core.Services;

public static class YtDlpArgumentBuilder
{
    public const string ProgressTemplate =
        "download:%(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s|%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s";

    public static IReadOnlyList<string> BuildDownloadArguments(DownloadItem item, ResolvedBinaries binaries)
    {
        var args = new List<string>();

        if (!string.IsNullOrEmpty(binaries.FfmpegDirectory))
        {
            args.Add("--ffmpeg-location");
            args.Add(binaries.FfmpegDirectory);
        }

        if (!string.IsNullOrEmpty(binaries.DenoPath))
        {
            args.Add("--js-runtimes");
            args.Add($"deno:{binaries.DenoPath}");
        }

        args.Add("--newline");
        args.Add("--continue");
        args.Add("--no-playlist");
        args.Add("--progress-template");
        args.Add(ProgressTemplate);
        args.Add("--print");
        args.Add("after_move:filepath");

        ApplyFormatArguments(item, args);
        ApplySubtitleArguments(item, args);

        args.Add("-P");
        args.Add(item.OutputDirectory);
        args.Add("-o");
        args.Add(string.IsNullOrWhiteSpace(item.FilenameTemplate) ? "%(title)s.%(ext)s" : item.FilenameTemplate);

        args.Add(item.Url);
        return args;
    }

    private static void ApplyFormatArguments(DownloadItem item, List<string> args)
    {
        switch (item.Mode)
        {
            case DownloadMode.VideoAndAudio:
            {
                if (!string.IsNullOrWhiteSpace(item.CustomVideoFormatId) && !string.IsNullOrWhiteSpace(item.CustomAudioFormatId))
                {
                    args.Add("-f");
                    args.Add($"{item.CustomVideoFormatId}+{item.CustomAudioFormatId}");
                }
                else
                {
                    var heightCap = GetHeightCap(item.Preset);
                    args.Add("-f");
                    args.Add(heightCap.HasValue
                        ? $"bv*[height<={heightCap.Value}]+ba/b[height<={heightCap.Value}]/b"
                        : "bv*+ba/b");
                }

                if (item.Container is ContainerFormat.Mp4 or ContainerFormat.Mkv or ContainerFormat.WebM)
                {
                    args.Add("--merge-output-format");
                    args.Add(item.Container.ToString().ToLowerInvariant());
                }
                break;
            }
            case DownloadMode.AudioOnly:
            {
                if (!string.IsNullOrWhiteSpace(item.CustomAudioFormatId))
                {
                    args.Add("-f");
                    args.Add(item.CustomAudioFormatId);
                }
                else
                {
                    args.Add("-f");
                    args.Add("ba/b");
                }

                args.Add("-x");
                var audioFormat = item.Container switch
                {
                    ContainerFormat.Mp3 => "mp3",
                    ContainerFormat.M4a => "m4a",
                    ContainerFormat.Opus => "opus",
                    ContainerFormat.Flac => "flac",
                    ContainerFormat.Wav => "wav",
                    _ => "mp3"
                };
                args.Add("--audio-format");
                args.Add(audioFormat);

                var quality = item.Preset switch
                {
                    QualityPreset.Audio320K => "320K",
                    QualityPreset.Audio192K => "192K",
                    QualityPreset.Audio128K => "128K",
                    _ => "0"
                };
                args.Add("--audio-quality");
                args.Add(quality);
                break;
            }
            case DownloadMode.VideoOnly:
            {
                if (!string.IsNullOrWhiteSpace(item.CustomVideoFormatId))
                {
                    args.Add("-f");
                    args.Add(item.CustomVideoFormatId);
                }
                else
                {
                    var heightCap = GetHeightCap(item.Preset);
                    args.Add("-f");
                    args.Add(heightCap.HasValue
                        ? $"bv*[height<={heightCap.Value}]/bv*"
                        : "bv*");
                }

                if (item.Container is ContainerFormat.Mp4 or ContainerFormat.Mkv or ContainerFormat.WebM)
                {
                    args.Add("--remux-video");
                    args.Add(item.Container.ToString().ToLowerInvariant());
                }
                break;
            }
        }
    }

    private static void ApplySubtitleArguments(DownloadItem item, List<string> args)
    {
        if (!item.Subtitles.Enabled || item.Mode == DownloadMode.AudioOnly)
            return;

        args.Add("--write-subs");
        args.Add("--write-auto-subs");
        args.Add("--sub-langs");
        args.Add(string.IsNullOrWhiteSpace(item.Subtitles.Languages) ? "en" : item.Subtitles.Languages);
        args.Add("--sub-format");
        args.Add(string.IsNullOrWhiteSpace(item.Subtitles.Format) ? "srt" : item.Subtitles.Format);

        if (item.Subtitles.EmbedInVideo)
        {
            args.Add("--embed-subs");
        }
    }

    private static int? GetHeightCap(QualityPreset preset) => preset switch
    {
        QualityPreset.P2160 => 2160,
        QualityPreset.P1440 => 1440,
        QualityPreset.P1080 => 1080,
        QualityPreset.P720 => 720,
        QualityPreset.P480 => 480,
        QualityPreset.P360 => 360,
        _ => null
    };
}
