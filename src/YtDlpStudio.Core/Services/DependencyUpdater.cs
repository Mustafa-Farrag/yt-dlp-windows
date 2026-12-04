using System.Text.Json;

namespace YtDlpStudio.Core.Services;

public sealed record UpdateCheckResult(bool UpdateAvailable, string? LatestVersion, string? DownloadUrl);

public interface IDependencyUpdater
{
    Task<UpdateCheckResult> CheckYtDlpUpdateAsync(string? currentVersion, CancellationToken ct = default);
    Task<string> UpdateYtDlpAsync(CancellationToken ct = default);
}

public sealed class DependencyUpdater(IBinaryLocator binaryLocator, HttpClient? httpClient = null) : IDependencyUpdater
{
    private readonly HttpClient _httpClient = httpClient ?? CreateDefaultClient();
    private const string LatestReleaseApi = "https://api.github.com/repos/yt-dlp/yt-dlp/releases/latest";
    private const string DirectDownloadUrl = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe";

    private static HttpClient CreateDefaultClient()
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("YtDlpStudio/1.0");
        return client;
    }

    public async Task<UpdateCheckResult> CheckYtDlpUpdateAsync(string? currentVersion, CancellationToken ct = default)
    {
        using var response = await _httpClient.GetAsync(LatestReleaseApi, ct);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        var tag = doc.RootElement.TryGetProperty("tag_name", out var tagEl) ? tagEl.GetString() : null;

        bool updateAvailable = !string.IsNullOrWhiteSpace(tag) &&
                               !string.Equals(tag.Trim(), currentVersion?.Trim(), StringComparison.OrdinalIgnoreCase);

        return new UpdateCheckResult(updateAvailable, tag, DirectDownloadUrl);
    }

    public async Task<string> UpdateYtDlpAsync(CancellationToken ct = default)
    {
        Directory.CreateDirectory(binaryLocator.LocalBinDirectory);
        var targetPath = Path.Combine(binaryLocator.LocalBinDirectory, "yt-dlp.exe");
        var tempPath = Path.Combine(binaryLocator.LocalBinDirectory, $"yt-dlp.exe.{Guid.NewGuid():N}.tmp");

        try
        {
            using var response = await _httpClient.GetAsync(DirectDownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
            response.EnsureSuccessStatusCode();

            await using (var fs = File.Create(tempPath))
            {
                await response.Content.CopyToAsync(fs, ct);
            }

            if (new FileInfo(tempPath).Length < 1024 * 1024)
                throw new InvalidDataException("Downloaded yt-dlp.exe appears incomplete.");

            File.Move(tempPath, targetPath, overwrite: true);
            return targetPath;
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try { File.Delete(tempPath); } catch { /* ignore */ }
            }
        }
    }
}
