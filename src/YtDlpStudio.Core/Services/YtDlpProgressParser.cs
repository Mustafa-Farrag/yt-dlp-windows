using System.Globalization;

namespace YtDlpStudio.Core.Services;

public sealed record DownloadProgressUpdate(
    double? Percent,
    string? SpeedText,
    string? EtaText,
    long? DownloadedBytes,
    long? TotalBytes,
    bool IsPostProcessing,
    string? FinalFilePath);

/// <summary>
/// Parses the line protocol produced by <see cref="YtDlpArgumentBuilder"/>:
/// <code>
/// YTDS-DL|percent|speed|eta|downloaded|total|total_estimate   (stdout)
/// YTDS-PP|postprocessor|started|finished                      (stderr!)
/// YTDS-PATH|final file path                                   (stdout)
/// </code>
/// Every protocol line starts with a marker, so free-form yt-dlp output can never be mistaken for one.
/// </summary>
public static class YtDlpProgressParser
{
    private const string DownloadPrefix = YtDlpArgumentBuilder.DownloadMarker + "|";
    private const string PostProcessPrefix = YtDlpArgumentBuilder.PostProcessMarker + "|";
    private const string PathPrefix = YtDlpArgumentBuilder.PathMarker + "|";

    /// <summary>True for any line that belongs to the protocol (even ones that carry no update).</summary>
    public static bool IsProtocolLine(string? line)
    {
        if (string.IsNullOrWhiteSpace(line)) return false;
        var text = line.AsSpan().TrimStart();
        return text.StartsWith(DownloadPrefix, StringComparison.Ordinal)
            || text.StartsWith(PostProcessPrefix, StringComparison.Ordinal)
            || text.StartsWith(PathPrefix, StringComparison.Ordinal);
    }

    public static DownloadProgressUpdate? ParseLine(string? line)
    {
        if (string.IsNullOrWhiteSpace(line)) return null;
        var text = line.Trim();

        if (text.StartsWith(DownloadPrefix, StringComparison.Ordinal))
            return ParseDownload(text[DownloadPrefix.Length..]);

        if (text.StartsWith(PostProcessPrefix, StringComparison.Ordinal))
            return ParsePostProcess(text[PostProcessPrefix.Length..]);

        if (text.StartsWith(PathPrefix, StringComparison.Ordinal))
        {
            var path = text[PathPrefix.Length..].Trim();
            return path.Length == 0
                ? null
                : new DownloadProgressUpdate(null, null, null, null, null, false, path);
        }

        return null;
    }

    private static DownloadProgressUpdate? ParseDownload(string payload)
    {
        var parts = payload.Split('|');
        if (parts.Length < 6) return null;

        return new DownloadProgressUpdate(
            Percent: ParsePercent(parts[0]),
            SpeedText: CleanField(parts[1]),
            EtaText: CleanField(parts[2]),
            DownloadedBytes: ParseLong(parts[3]),
            TotalBytes: ParseLong(parts[4]) ?? ParseLong(parts[5]),
            IsPostProcessing: false,
            FinalFilePath: null);
    }

    private static DownloadProgressUpdate? ParsePostProcess(string payload)
    {
        var parts = payload.Split('|');
        if (parts.Length < 2) return null;

        // Only "started" matters: it flips the item into the PostProcessing state.
        return parts[1].Trim().Equals("started", StringComparison.OrdinalIgnoreCase)
            ? new DownloadProgressUpdate(100, null, null, null, null, true, null)
            : null;
    }

    private static double? ParsePercent(string raw)
    {
        var text = raw.Trim().TrimEnd('%').Trim();
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? Math.Clamp(value, 0, 100)
            : null;
    }

    private static long? ParseLong(string raw)
    {
        var text = raw.Trim();
        if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l)) return l;
        // yt-dlp sometimes reports byte counts / estimates as floats ("4605368.5").
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
            && !double.IsNaN(d) && !double.IsInfinity(d))
            return (long)d;
        return null;
    }

    /// <summary>yt-dlp prints "NA" for missing values and "Unknown B/s" / "Unknown" for not-yet-known speed/ETA.</summary>
    private static string? CleanField(string raw)
    {
        var text = raw.Trim();
        if (text.Length == 0
            || text.Equals("NA", StringComparison.OrdinalIgnoreCase)
            || text.Equals("N/A", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("Unknown", StringComparison.OrdinalIgnoreCase))
            return null;
        return text;
    }
}
