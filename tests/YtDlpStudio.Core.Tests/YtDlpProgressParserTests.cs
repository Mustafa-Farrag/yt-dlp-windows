using Xunit;
using YtDlpStudio.Core.Services;

namespace YtDlpStudio.Core.Tests;

public class YtDlpProgressParserTests
{
    // The YTDS-* lines below were captured from real yt-dlp 2026.11.23 runs, not hand-written.

    [Fact]
    public void ParseLine_DownloadMarker_ExtractsMetrics()
    {
        var update = YtDlpProgressParser.ParseLine("YTDS-DL|  0.1%|   1.28MiB/s|00:03|3072|4605368|NA");

        Assert.NotNull(update);
        Assert.Equal(0.1, update.Percent);
        Assert.Equal("1.28MiB/s", update.SpeedText);
        Assert.Equal("00:03", update.EtaText);
        Assert.Equal(3072, update.DownloadedBytes);
        Assert.Equal(4605368, update.TotalBytes);
        Assert.False(update.IsPostProcessing);
        Assert.Null(update.FinalFilePath);
    }

    [Fact]
    public void ParseLine_UnknownSpeedAndEta_BecomeNull()
    {
        // Very first line of every download: speed and ETA are not known yet.
        var update = YtDlpProgressParser.ParseLine("YTDS-DL|  0.0%| Unknown B/s|Unknown|1024|4605368|NA");

        Assert.NotNull(update);
        Assert.Equal(0.0, update.Percent);
        Assert.Null(update.SpeedText);
        Assert.Null(update.EtaText);
        Assert.Equal(1024, update.DownloadedBytes);
    }

    [Fact]
    public void ParseLine_FinalProgressLine_NaEtaIsNull()
    {
        var update = YtDlpProgressParser.ParseLine("YTDS-DL|100.0%|798.95KiB/s|NA|4605368|4605368|NA");

        Assert.NotNull(update);
        Assert.Equal(100.0, update.Percent);
        Assert.Equal("798.95KiB/s", update.SpeedText);
        Assert.Null(update.EtaText);
        Assert.Equal(4605368, update.TotalBytes);
    }

    [Theory]
    [InlineData("YTDS-DL| 10.0%|1MiB/s|00:05|1000|NA|2000", 2000)]
    [InlineData("YTDS-DL| 10.0%|1MiB/s|00:05|1000|NA|2000.5", 2000)]
    [InlineData("YTDS-DL| 10.0%|1MiB/s|00:05|1000|1500|2000", 1500)]
    public void ParseLine_TotalFallsBackToEstimate(string line, long expectedTotal)
    {
        var update = YtDlpProgressParser.ParseLine(line);

        Assert.NotNull(update);
        Assert.Equal(expectedTotal, update.TotalBytes);
    }

    [Fact]
    public void ParseLine_DownloadMarkerWithTooFewFields_ReturnsNull()
    {
        Assert.Null(YtDlpProgressParser.ParseLine("YTDS-DL|45.0%|1MiB/s"));
    }

    [Fact]
    public void ParseLine_PostProcessStarted_SetsPostProcessing()
    {
        var update = YtDlpProgressParser.ParseLine("YTDS-PP|Merger|started");

        Assert.NotNull(update);
        Assert.True(update.IsPostProcessing);
        Assert.Equal(100, update.Percent);
    }

    [Theory]
    [InlineData("YTDS-PP|Merger|finished")]
    [InlineData("YTDS-PP|MoveFiles|processing")]
    [InlineData("YTDS-PP|Merger")]
    public void ParseLine_PostProcessNotStarted_IsIgnored(string line)
    {
        Assert.Null(YtDlpProgressParser.ParseLine(line));
    }

    [Theory]
    [InlineData("YTDS-PATH|D:\\Videos\\Test Video.mp4", "D:\\Videos\\Test Video.mp4")]
    // Arabic + accented Latin + en dash + CJK: the case that used to turn into '?' under a non-UTF-8 pipe.
    [InlineData("YTDS-PATH|D:\\Videos\\\u0645\u0631\u062d\u0628\u0627 caf\u00e9 \u2013 \u6d4b\u8bd5.mp4",
                "D:\\Videos\\\u0645\u0631\u062d\u0628\u0627 caf\u00e9 \u2013 \u6d4b\u8bd5.mp4")]
    public void ParseLine_PathMarker_ExtractsFilePath(string line, string expectedPath)
    {
        var update = YtDlpProgressParser.ParseLine(line);

        Assert.NotNull(update);
        Assert.Equal(expectedPath, update.FinalFilePath);
        Assert.False(update.IsPostProcessing);
    }

    [Fact]
    public void ParseLine_PathMarkerWithEmptyPath_ReturnsNull()
    {
        Assert.Null(YtDlpProgressParser.ParseLine("YTDS-PATH|   "));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("[download] Destination: video.mp4")]
    [InlineData("[Merger] Merging formats into \"video.mp4\"")]
    [InlineData("WARNING: [youtube] something happened")]
    [InlineData("ERROR: [youtube] abc: Video unavailable")]
    // A bare rooted path is no longer treated as the final path (the old heuristic was ambiguous).
    [InlineData("D:\\Videos\\Test Video.mp4")]
    // yt-dlp consumes the "download:" type selector, so this form never appears in real output.
    [InlineData("download: 45.2%| 4.21MiB/s| 00:12|1048576|2097152|NA")]
    public void ParseLine_NonProtocolLines_ReturnNull(string? line)
    {
        Assert.Null(YtDlpProgressParser.ParseLine(line));
    }

    [Theory]
    [InlineData("YTDS-DL|1%|2|3|4|5|6", true)]
    [InlineData("  YTDS-PP|Merger|finished", true)]
    [InlineData("YTDS-PATH|C:\\x.mp4", true)]
    [InlineData("YTDS-DLX|nope", false)]
    [InlineData("[download] 10%", false)]
    [InlineData("ERROR: boom", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsProtocolLine_RecognisesOnlyMarkerLines(string? line, bool expected)
    {
        Assert.Equal(expected, YtDlpProgressParser.IsProtocolLine(line));
    }
}
