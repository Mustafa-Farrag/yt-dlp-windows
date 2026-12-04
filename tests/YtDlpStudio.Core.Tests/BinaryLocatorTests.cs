using Xunit;
using YtDlpStudio.Core.Services;

namespace YtDlpStudio.Core.Tests;

public class BinaryLocatorTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"YtDlpStudioTest_{Guid.NewGuid():N}");

    [Fact]
    public void Locate_PrefersLocalAppDataOverInstallDir()
    {
        var appBase = Path.Combine(_tempRoot, "App");
        var localAppData = Path.Combine(_tempRoot, "Local");
        Directory.CreateDirectory(Path.Combine(appBase, "bin"));
        Directory.CreateDirectory(Path.Combine(localAppData, "bin"));

        var installYtDlp = Path.Combine(appBase, "bin", "yt-dlp.exe");
        var localYtDlp = Path.Combine(localAppData, "bin", "yt-dlp.exe");
        var installFfmpeg = Path.Combine(appBase, "bin", "ffmpeg.exe");

        File.WriteAllText(installYtDlp, "install");
        File.WriteAllText(localYtDlp, "local");
        File.WriteAllText(installFfmpeg, "ffmpeg");

        var locator = new BinaryLocator(appBase, localAppData);
        var resolved = locator.Locate();

        Assert.Equal(localYtDlp, resolved.YtDlpPath);
        Assert.Equal(installFfmpeg, resolved.FfmpegPath);
        Assert.True(resolved.AllRequiredPresent);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }
}
