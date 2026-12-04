using Xunit;
using YtDlpStudio.Core.Services;

namespace YtDlpStudio.Core.Tests;

public class YtDlpProgressParserTests
{
    [Fact]
    public void ParseLine_DownloadTemplate_ExtractsMetrics()
    {
        var update = YtDlpProgressParser.ParseLine("download: 45.2%| 4.21MiB/s| 00:12|1048576|2097152|NA");

        Assert.NotNull(update);
        Assert.Equal(45.2, update.Percent);
        Assert.Equal("4.21MiB/s", update.SpeedText);
        Assert.Equal("00:12", update.EtaText);
        Assert.Equal(1048576, update.DownloadedBytes);
        Assert.Equal(2097152, update.TotalBytes);
        Assert.False(update.IsPostProcessing);
    }

    [Fact]
    public void ParseLine_MergerLine_SetsPostProcessing()
    {
        var update = YtDlpProgressParser.ParseLine("[Merger] Merging formats into \"video.mp4\"");
        Assert.NotNull(update);
        Assert.True(update.IsPostProcessing);
    }

    [Fact]
    public void ParseLine_FinalPath_ExtractsFilePath()
    {
        var update = YtDlpProgressParser.ParseLine(@"D:\Videos\Test Video.mp4");
        Assert.NotNull(update);
        Assert.Equal(@"D:\Videos\Test Video.mp4", update.FinalFilePath);
    }
}
