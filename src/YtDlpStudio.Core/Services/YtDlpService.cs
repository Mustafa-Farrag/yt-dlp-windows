using System.Diagnostics;
using System.Text.Json;
using YtDlpStudio.Core.Models;

namespace YtDlpStudio.Core.Services;

public interface IYtDlpService
{
    Task<MediaMetadata> InspectUrlAsync(string url, bool flatPlaylist, CancellationToken ct = default);
    Task<string?> DownloadAsync(DownloadItem item, IProgress<DownloadProgressUpdate> progress, CancellationToken ct = default);
}

public sealed class YtDlpService(IBinaryLocator binaryLocator) : IYtDlpService
{
    public async Task<MediaMetadata> InspectUrlAsync(string url, bool flatPlaylist, CancellationToken ct = default)
    {
        var binaries = binaryLocator.Locate();
        if (binaries.YtDlpPath is null)
            throw new FileNotFoundException("yt-dlp.exe was not found in %LocalAppData%\\YtDlpStudio\\bin or the application bin folder.");

        var psi = new ProcessStartInfo
        {
            FileName = binaries.YtDlpPath,
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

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
            throw new InvalidOperationException($"yt-dlp metadata inspection failed (exit {process.ExitCode}): {stderr.Trim()}");

        return ParseMetadataJson(stdout, url);
    }

    public async Task<string?> DownloadAsync(DownloadItem item, IProgress<DownloadProgressUpdate> progress, CancellationToken ct = default)
    {
        var binaries = binaryLocator.Locate();
        if (binaries.YtDlpPath is null)
            throw new FileNotFoundException("yt-dlp.exe was not found.");

        Directory.CreateDirectory(item.OutputDirectory);

        var psi = new ProcessStartInfo
        {
            FileName = binaries.YtDlpPath,
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        foreach (var arg in YtDlpArgumentBuilder.BuildDownloadArguments(item, binaries))
        {
            psi.ArgumentList.Add(arg);
        }

        using var process = new Process { StartInfo = psi };
        process.Start();

        string? finalFilePath = null;
        var stderrLines = new List<string>();

        var readOut = Task.Run(async () =>
        {
            while (await process.StandardOutput.ReadLineAsync(ct) is { } line)
            {
                var update = YtDlpProgressParser.ParseLine(line);
                if (update is not null)
                {
                    if (update.FinalFilePath is not null)
                        finalFilePath = update.FinalFilePath;
                    progress.Report(update);
                }
            }
        }, ct);

        var readErr = Task.Run(async () =>
        {
            while (await process.StandardError.ReadLineAsync(ct) is { } line)
            {
                if (!string.IsNullOrWhiteSpace(line))
                    stderrLines.Add(line);
            }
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
        {
            var err = stderrLines.LastOrDefault() ?? $"yt-dlp exited with code {process.ExitCode}.";
            throw new InvalidOperationException(err);
        }

        return finalFilePath;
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

        string id = root.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? "" : "";
        string title = root.TryGetProperty("title", out var tEl) ? tEl.GetString() ?? "Untitled" : "Untitled";
        string webpageUrl = root.TryGetProperty("webpage_url", out var wEl) ? wEl.GetString() ?? fallbackUrl : fallbackUrl;
        string? channel = root.TryGetProperty("channel", out var cEl) ? cEl.GetString()
            : root.TryGetProperty("uploader", out var uEl) ? uEl.GetString() : null;
        string? thumb = root.TryGetProperty("thumbnail", out var thEl) ? thEl.GetString() : null;
        double? durationSec = root.TryGetProperty("duration", out var dEl) && dEl.ValueKind == JsonValueKind.Number
            ? dEl.GetDouble() : null;

        bool isPlaylist = root.TryGetProperty("_type", out var typeEl) &&
                          string.Equals(typeEl.GetString(), "playlist", StringComparison.OrdinalIgnoreCase);

        var videoStreams = new List<FormatStream>();
        var audioStreams = new List<FormatStream>();

        if (root.TryGetProperty("formats", out var formatsEl) && formatsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var f in formatsEl.EnumerateArray())
            {
                var stream = new FormatStream
                {
                    FormatId = f.TryGetProperty("format_id", out var fid) ? fid.GetString() ?? "" : "",
                    Ext = f.TryGetProperty("ext", out var ext) ? ext.GetString() ?? "" : "",
                    VideoCodec = f.TryGetProperty("vcodec", out var vc) ? vc.GetString() : null,
                    AudioCodec = f.TryGetProperty("acodec", out var ac) ? ac.GetString() : null,
                    Width = f.TryGetProperty("width", out var w) && w.ValueKind == JsonValueKind.Number ? w.GetInt32() : null,
                    Height = f.TryGetProperty("height", out var h) && h.ValueKind == JsonValueKind.Number ? h.GetInt32() : null,
                    Fps = f.TryGetProperty("fps", out var fps) && fps.ValueKind == JsonValueKind.Number ? fps.GetDouble() : null,
                    TotalBitrateKbps = f.TryGetProperty("tbr", out var tbr) && tbr.ValueKind == JsonValueKind.Number ? tbr.GetDouble() : null,
                    FileSizeBytes = f.TryGetProperty("filesize", out var fs) && fs.ValueKind == JsonValueKind.Number
                        ? fs.GetInt64()
                        : f.TryGetProperty("filesize_approx", out var fsa) && fsa.ValueKind == JsonValueKind.Number
                            ? fsa.GetInt64()
                            : null,
                    FormatNote = f.TryGetProperty("format_note", out var fn) ? fn.GetString() : null,
                    Language = f.TryGetProperty("language", out var lang) ? lang.GetString() : null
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
                var entryId = e.TryGetProperty("id", out var eid) ? eid.GetString() ?? "" : "";
                var entryUrl = e.TryGetProperty("url", out var eurl) ? eurl.GetString()
                    : !string.IsNullOrEmpty(entryId) ? $"https://www.youtube.com/watch?v={entryId}" : "";
                if (string.IsNullOrEmpty(entryUrl)) continue;

                entries.Add(new PlaylistEntry
                {
                    Index = idx++,
                    Id = entryId,
                    Title = e.TryGetProperty("title", out var et) ? et.GetString() ?? $"Video {idx}" : $"Video {idx}",
                    Url = entryUrl,
                    Duration = e.TryGetProperty("duration", out var ed) && ed.ValueKind == JsonValueKind.Number
                        ? TimeSpan.FromSeconds(ed.GetDouble()) : null,
                    ThumbnailUrl = e.TryGetProperty("thumbnail", out var eth) ? eth.GetString() : null,
                    Channel = e.TryGetProperty("channel", out var ec) ? ec.GetString()
                        : e.TryGetProperty("uploader", out var eu) ? eu.GetString() : null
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
}
