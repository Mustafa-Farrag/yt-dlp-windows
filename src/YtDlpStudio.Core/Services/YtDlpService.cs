using System.Diagnostics;
using System.Text.Json;
using YtDlpStudio.Core.Models;

namespace YtDlpStudio.Core.Services;

public interface IYtDlpService
{
    Task<MediaMetadata> InspectUrlAsync(string url, bool flatPlaylist, CancellationToken ct = default);
    Task<string?> DownloadAsync(DownloadItem item, IProgress<DownloadProgressUpdate> progress, CancellationToken ct = default);
}

public sealed class YtDlpService(IBinaryLocator binaryLocator, JobObjectManager? jobObjectManager = null) : IYtDlpService
{
    public async Task<MediaMetadata> InspectUrlAsync(string url, bool flatPlaylist, CancellationToken ct = default)
    {
        var binaries = binaryLocator.Locate();
        if (binaries.YtDlpPath is null)
            throw new FileNotFoundException("yt-dlp.exe was not found in %LocalAppData%\\YtDlpStudio\\bin or the application bin folder.");

        var psi = YtDlpProcessFactory.CreateStartInfo(binaries.YtDlpPath);

        if (!string.IsNullOrEmpty(binaries.DenoPath))
        {
            psi.ArgumentList.Add("--js-runtimes");
            psi.ArgumentList.Add($"deno:{binaries.DenoPath}");
        }

        psi.ArgumentList.Add("--dump-single-json");
        psi.ArgumentList.Add("--no-warnings");
        if (flatPlaylist)
        {
            psi.ArgumentList.Add("--flat-playlist");
        }
        else
        {
            psi.ArgumentList.Add("--no-playlist");
        }
        psi.ArgumentList.Add(url);

        using var process = new Process { StartInfo = psi };
        process.Start();

        var stdoutTask = process.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = process.StandardError.ReadToEndAsync(ct);

        try
        {
            await process.WaitForExitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            TryKillTree(process);
            throw;
        }

        var stdout = await stdoutTask;
        var stderr = await stderrTask;

        if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(stdout))
        {
            var stderrLines = stderr.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            throw new InvalidOperationException(
                $"yt-dlp metadata inspection failed (exit {process.ExitCode}): {ExtractErrorMessage(stderrLines, process.ExitCode)}");
        }

        return ParseMetadataJson(stdout, url);
    }

    public async Task<string?> DownloadAsync(DownloadItem item, IProgress<DownloadProgressUpdate> progress, CancellationToken ct = default)
    {
        var binaries = binaryLocator.Locate();
        if (binaries.YtDlpPath is null)
            throw new FileNotFoundException("yt-dlp.exe was not found.");

        Directory.CreateDirectory(item.OutputDirectory);

        var psi = YtDlpProcessFactory.CreateStartInfo(binaries.YtDlpPath);

        foreach (var arg in YtDlpArgumentBuilder.BuildDownloadArguments(item, binaries))
        {
            psi.ArgumentList.Add(arg);
        }

        using var process = new Process { StartInfo = psi };
        process.Start();
        jobObjectManager?.AssignProcess(process.Handle);

        var collector = new YtDlpOutputCollector(progress);

        var readOut = Task.Run(async () =>
        {
            while (await process.StandardOutput.ReadLineAsync(ct) is { } line)
                collector.HandleStdout(line);
        }, ct);

        // Post-processing progress (YTDS-PP) is written to stderr by yt-dlp, so stderr is parsed too.
        var readErr = Task.Run(async () =>
        {
            while (await process.StandardError.ReadLineAsync(ct) is { } line)
                collector.HandleStderr(line);
        }, ct);

        try
        {
            await Task.WhenAll(readOut, readErr, process.WaitForExitAsync(ct));
        }
        catch (OperationCanceledException)
        {
            TryKillTree(process);
            throw;
        }

        if (process.ExitCode != 0)
            throw new InvalidOperationException(ExtractErrorMessage(collector.StderrLines, process.ExitCode));

        return collector.FinalFilePath;
    }

    /// <summary>
    /// Picks the most useful message from yt-dlp's stderr: the last "ERROR:" line (stripped of the prefix),
    /// otherwise the last non-warning line, otherwise a generic exit-code message.
    /// </summary>
    public static string ExtractErrorMessage(IReadOnlyList<string> stderrLines, int exitCode)
    {
        var fallback = $"yt-dlp exited with code {exitCode}.";

        var picked = stderrLines.LastOrDefault(l => l.TrimStart().StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase))
                     ?? stderrLines.LastOrDefault(l =>
                         !string.IsNullOrWhiteSpace(l) &&
                         !l.TrimStart().StartsWith("WARNING:", StringComparison.OrdinalIgnoreCase));

        if (picked is null) return fallback;

        picked = picked.Trim();
        if (picked.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase))
            picked = picked["ERROR:".Length..].Trim();

        return picked.Length == 0 ? fallback : picked;
    }

    private static void TryKillTree(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch
        {
            // Process already exited
        }
    }

    internal static MediaMetadata ParseMetadataJson(string json, string fallbackUrl)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        string id = GetString(root, "id") ?? "";
        string title = GetString(root, "title") ?? "Untitled";
        string webpageUrl = GetString(root, "webpage_url") ?? fallbackUrl;
        string? channel = GetString(root, "channel") ?? GetString(root, "uploader");
        string? thumb = GetString(root, "thumbnail");
        double? durationSec = GetDouble(root, "duration");

        bool isPlaylist = string.Equals(GetString(root, "_type"), "playlist", StringComparison.OrdinalIgnoreCase);

        var videoStreams = new List<FormatStream>();
        var audioStreams = new List<FormatStream>();

        if (root.TryGetProperty("formats", out var formatsEl) && formatsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var f in formatsEl.EnumerateArray())
            {
                if (f.ValueKind != JsonValueKind.Object) continue;

                var stream = new FormatStream
                {
                    FormatId = GetString(f, "format_id") ?? "",
                    Ext = GetString(f, "ext") ?? "",
                    VideoCodec = GetString(f, "vcodec"),
                    AudioCodec = GetString(f, "acodec"),
                    Width = GetInt(f, "width"),
                    Height = GetInt(f, "height"),
                    Fps = GetDouble(f, "fps"),
                    TotalBitrateKbps = GetDouble(f, "tbr"),
                    FileSizeBytes = GetLong(f, "filesize") ?? GetLong(f, "filesize_approx"),
                    FormatNote = GetString(f, "format_note"),
                    Language = GetString(f, "language")
                };

                if (string.IsNullOrEmpty(stream.FormatId)) continue;
                if (stream.HasVideo) videoStreams.Add(stream);
                else if (stream.HasAudio) audioStreams.Add(stream);
            }
        }

        var entries = new List<PlaylistEntry>();
        if (root.TryGetProperty("entries", out var entriesEl) && entriesEl.ValueKind == JsonValueKind.Array)
        {
            int idx = 1;
            foreach (var e in entriesEl.EnumerateArray())
            {
                if (e.ValueKind != JsonValueKind.Object) continue;

                var entryId = GetString(e, "id") ?? "";
                var entryUrl = GetString(e, "url")
                               ?? (!string.IsNullOrEmpty(entryId) ? $"https://www.youtube.com/watch?v={entryId}" : "");
                if (string.IsNullOrEmpty(entryUrl)) continue;

                int index = idx++;
                var entryDuration = GetDouble(e, "duration");

                entries.Add(new PlaylistEntry
                {
                    Index = index,
                    Id = entryId,
                    Title = GetString(e, "title") ?? $"Video {index}",
                    Url = entryUrl,
                    Duration = entryDuration.HasValue ? TimeSpan.FromSeconds(entryDuration.Value) : null,
                    ThumbnailUrl = GetString(e, "thumbnail"),
                    Channel = GetString(e, "channel") ?? GetString(e, "uploader")
                });
            }
        }

        return new MediaMetadata
        {
            Id = id,
            Title = title,
            WebpageUrl = webpageUrl,
            Channel = channel,
            Duration = durationSec.HasValue ? TimeSpan.FromSeconds(durationSec.Value) : null,
            ThumbnailUrl = thumb,
            IsPlaylist = isPlaylist,
            VideoStreams = videoStreams.OrderByDescending(v => v.Height ?? 0).ThenByDescending(v => v.Fps ?? 0).ToList(),
            AudioStreams = audioStreams.OrderByDescending(a => a.TotalBitrateKbps ?? 0).ToList(),
            PlaylistEntries = entries
        };
    }

    // --- Tolerant JSON accessors: JSON null / wrong kind => null; floats where ints are expected are truncated. ---

    private static string? GetString(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static double? GetDouble(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var p) || p.ValueKind != JsonValueKind.Number) return null;
        return p.TryGetDouble(out var d) && !double.IsNaN(d) && !double.IsInfinity(d) ? d : null;
    }

    private static long? GetLong(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var p) || p.ValueKind != JsonValueKind.Number) return null;
        if (p.TryGetInt64(out var l)) return l;
        return p.TryGetDouble(out var d) && !double.IsNaN(d) && !double.IsInfinity(d) ? (long)d : null;
    }

    private static int? GetInt(JsonElement el, string name)
    {
        var l = GetLong(el, name);
        return l.HasValue ? (int)Math.Clamp(l.Value, int.MinValue, int.MaxValue) : null;
    }
}
