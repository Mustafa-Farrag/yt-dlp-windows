using Xunit;
using YtDlpStudio.Core.Models;
using YtDlpStudio.Core.Services;

namespace YtDlpStudio.Core.Tests;

public class YouTubeUrlClassifierTests
{
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", UrlKind.SingleVideo)]
    [InlineData("https://youtu.be/dQw4w9WgXcQ", UrlKind.SingleVideo)]
    [InlineData("https://www.youtube.com/shorts/abc123", UrlKind.SingleVideo)]
    [InlineData("https://www.youtube.com/playlist?list=PL123456", UrlKind.Playlist)]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ&list=PL123456", UrlKind.VideoInPlaylist)]
    [InlineData("https://example.com/watch?v=123", UrlKind.Invalid)]
    [InlineData("not a url", UrlKind.Invalid)]
    public void Classify_ReturnsExpectedKind(string url, UrlKind expected)
    {
        Assert.Equal(expected, YouTubeUrlClassifier.Classify(url));
    }

    [Fact]
    public void StripPlaylistFromVideoUrl_RemovesListAndIndex()
    {
        var stripped = YouTubeUrlClassifier.StripPlaylistFromVideoUrl(
            "https://www.youtube.com/watch?v=abc123&list=PLxyz&index=3");
        Assert.Equal("https://www.youtube.com/watch?v=abc123", stripped);
    }
}
