using Xunit;
using YtDlpStudio.Core.Models;
using YtDlpStudio.Core.Services;

namespace YtDlpStudio.Core.Tests;

public class YtDlpArgumentBuilderTests
{
    private static readonly ResolvedBinaries TestBinaries = new(
        @"C:\App\bin\yt-dlp.exe",
        @"C:\App\bin\ffmpeg.exe",
        @"C:\App\bin\ffprobe.exe",
        @"C:\App\bin\deno.exe");

    [Fact]
    public void BuildDownloadArguments_VideoAndAudioPreset_IncludesMergeAndDeno()
    {
        var item = new DownloadItem
        {
            Url = "https://www.youtube.com/watch?v=abc",
            OutputDirectory = @"D:\Videos",
            Mode = DownloadMode.VideoAndAudio,
            Preset = QualityPreset.P1080,
            Container = ContainerFormat.Mp4
        };

        var args = YtDlpArgumentBuilder.BuildDownloadArguments(item, TestBinaries);

        Assert.Contains("--ffmpeg-location", args);
        Assert.Contains(@"C:\App\bin", args);
        Assert.Contains("--js-runtimes", args);
        Assert.Contains(@"deno:C:\App\bin\deno.exe", args);
        Assert.Contains("bv*[height<=1080]+ba/b[height<=1080]/b", args);
        Assert.Contains("--merge-output-format", args);
        Assert.Contains("mp4", args);
        Assert.Contains("--continue", args);
    }

    [Fact]
    public void BuildDownloadArguments_AudioOnlyMp3_IncludesExtractAudio()
    {
        var item = new DownloadItem
        {
            Url = "https://www.youtube.com/watch?v=abc",
            OutputDirectory = @"D:\Music",
            Mode = DownloadMode.AudioOnly,
            Preset = QualityPreset.Audio320K,
            Container = ContainerFormat.Mp3
        };

        var args = YtDlpArgumentBuilder.BuildDownloadArguments(item, TestBinaries);

        Assert.Contains("-x", args);
        Assert.Contains("--audio-format", args);
        Assert.Contains("mp3", args);
        Assert.Contains("--audio-quality", args);
        Assert.Contains("320K", args);
    }

    [Fact]
    public void BuildDownloadArguments_VideoOnlyCustomFormat_UsesCustomIdAndRemux()
    {
        var item = new DownloadItem
        {
            Url = "https://www.youtube.com/watch?v=abc",
            OutputDirectory = @"D:\Videos",
            Mode = DownloadMode.VideoOnly,
            CustomVideoFormatId = "313",
            Container = ContainerFormat.Mkv,
            Subtitles = new SubtitleOptions { Enabled = true, EmbedInVideo = true, Languages = "en,es" }
        };

        var args = YtDlpArgumentBuilder.BuildDownloadArguments(item, TestBinaries);

        Assert.Contains("313", args);
        Assert.Contains("--remux-video", args);
        Assert.Contains("mkv", args);
        Assert.Contains("--embed-subs", args);
        Assert.Contains("en,es", args);
    }

    [Fact]
    public void BuildDownloadArguments_AlwaysEnablesProgressAndUsesMarkerProtocol()
    {
        var item = new DownloadItem
        {
            Url = "https://www.youtube.com/watch?v=abc",
            OutputDirectory = @"D:\Videos",
            Mode = DownloadMode.VideoAndAudio,
            Preset = QualityPreset.Best,
            Container = ContainerFormat.Auto
        };

        var args = YtDlpArgumentBuilder.BuildDownloadArguments(item, TestBinaries);

        // --print implies --quiet, which disables progress output unless --progress is given.
        Assert.Contains("--progress", args);
        Assert.Equal(2, args.Count(a => a == "--progress-template"));
        Assert.Contains(YtDlpArgumentBuilder.DownloadProgressTemplate, args);
        Assert.Contains(YtDlpArgumentBuilder.PostProcessProgressTemplate, args);
        Assert.Contains("after_move:YTDS-PATH|%(filepath)s", args);
        Assert.DoesNotContain("after_move:filepath", args);
    }

    [Fact]
    public void ProtocolTemplates_StartWithTypeSelectorFollowedByMarker()
    {
        // "download:" / "postprocess:" are yt-dlp type selectors and are NOT echoed in the output;
        // the marker right after them is what the parser keys on.
        Assert.StartsWith("download:YTDS-DL|", YtDlpArgumentBuilder.DownloadProgressTemplate);
        Assert.StartsWith("postprocess:YTDS-PP|", YtDlpArgumentBuilder.PostProcessProgressTemplate);
        Assert.StartsWith("after_move:YTDS-PATH|", YtDlpArgumentBuilder.FinalPathPrintTemplate);
    }
}
