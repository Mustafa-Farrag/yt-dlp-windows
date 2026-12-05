using System.Security.Cryptography;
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
    private const string ChecksumsUrl = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/SHA2-256SUMS";
    private const string ExpectedFileName = "yt-dlp.exe";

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

            await VerifyChecksumAsync(tempPath, ct);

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

    /// <summary>
    /// Verifies the downloaded file against yt-dlp's published SHA2-256SUMS, so a corrupted or
    /// tampered-with download is rejected instead of silently replacing the existing yt-dlp.exe.
    /// </summary>
    private async Task VerifyChecksumAsync(string filePath, CancellationToken ct)
    {
        string sumsText;
        try
        {
            sumsText = await _httpClient.GetStringAsync(ChecksumsUrl, ct);
        }
        catch (Exception ex)
        {
            throw new InvalidDataException(
                $"Could not fetch yt-dlp's SHA2-256SUMS to verify the download: {ex.Message}", ex);
        }

        string? expectedHash = null;
        foreach (var rawLine in sumsText.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0) continue;

            // Format: "<hex sha256>  <filename>", sometimes with a leading '*' on the filename to
            // mark binary mode (sha256sum convention).
            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;

            var fileName = parts[^1].TrimStart('*');
            if (string.Equals(fileName, ExpectedFileName, StringComparison.OrdinalIgnoreCase))
            {
                expectedHash = parts[0];
                break;
            }
        }

        if (expectedHash is null)
            throw new InvalidDataException($"SHA2-256SUMS did not list a checksum for {ExpectedFileName}.");

        string actualHash;
        await using (var stream = File.OpenRead(filePath))
        {
            var hashBytes = await SHA256.HashDataAsync(stream, ct);
            actualHash = Convert.ToHexString(hashBytes).ToLowerInvariant();
        }

        if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                $"Checksum mismatch for {ExpectedFileName}: expected {expectedHash}, got {actualHash}. " +
                "The download may be corrupted or tampered with.");
        }
    }
}
