using YtDlpStudio.Core.Models;

namespace YtDlpStudio.Core.Services;

public static class YouTubeUrlClassifier
{
    private static readonly HashSet<string> AllowedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "youtube.com",
        "www.youtube.com",
        "m.youtube.com",
        "music.youtube.com",
        "youtu.be",
        "www.youtu.be"
    };

    public static UrlKind Classify(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return UrlKind.Invalid;

        if (!Uri.TryCreate(input.Trim(), UriKind.Absolute, out var uri))
            return UrlKind.Invalid;

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            return UrlKind.Invalid;

        if (!AllowedHosts.Contains(uri.Host))
            return UrlKind.Invalid;

        var query = ParseQuery(uri.Query);
        bool hasList = query.TryGetValue("list", out var listVal) && !string.IsNullOrWhiteSpace(listVal);
        bool hasVideo = (query.TryGetValue("v", out var vVal) && !string.IsNullOrWhiteSpace(vVal))
                        || uri.Host.Contains("youtu.be", StringComparison.OrdinalIgnoreCase)
                        || uri.AbsolutePath.StartsWith("/shorts/", StringComparison.OrdinalIgnoreCase)
                        || uri.AbsolutePath.StartsWith("/live/", StringComparison.OrdinalIgnoreCase);

        if (uri.AbsolutePath.Equals("/playlist", StringComparison.OrdinalIgnoreCase) && hasList)
            return UrlKind.Playlist;

        if (hasVideo && hasList)
            return UrlKind.VideoInPlaylist;

        if (hasVideo)
            return UrlKind.SingleVideo;

        if (hasList)
            return UrlKind.Playlist;

        return UrlKind.Invalid;
    }

    public static string StripPlaylistFromVideoUrl(string url)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
            return url;

        var query = ParseQuery(uri.Query);
        if (!query.ContainsKey("list"))
            return url;

        query.Remove("list");
        query.Remove("index");

        var builder = new UriBuilder(uri)
        {
            Query = string.Join("&", query.Select(kvp =>
                $"{Uri.EscapeDataString(kvp.Key)}={Uri.EscapeDataString(kvp.Value)}"))
        };
        return builder.Uri.AbsoluteUri;
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(query))
            return result;

        var trimmed = query.TrimStart('?');
        foreach (var pair in trimmed.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var idx = pair.IndexOf('=');
            if (idx < 0)
            {
                result[Uri.UnescapeDataString(pair)] = string.Empty;
            }
            else
            {
                var key = Uri.UnescapeDataString(pair[..idx]);
                var val = Uri.UnescapeDataString(pair[(idx + 1)..]);
                result[key] = val;
            }
        }
        return result;
    }
}
