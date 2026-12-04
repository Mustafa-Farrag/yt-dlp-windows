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

public static class YtDlpProgressParser
{
    public static DownloadProgressUpdate? ParseLine(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return null;

        var trimmed = line.Trim();

        if (trimmed.StartsWith("download:", StringComparison.Ordinal))
        {
            var payload = trimmed["download:".Length..];
            var parts = payload.Split('|');
            if (parts.Length >= 6)
            {
                double? percent = ParsePercent(parts[0]);
                string? speed = CleanField(parts[1]);
                string? eta = CleanField(parts[2]);
                long? downloaded = ParseLong(parts[3]);
                long? total = ParseLong(parts[4]) ?? ParseLong(parts[5]);

                return new DownloadProgressUpdate(percent, speed, eta, downloaded, total, false, null);
            }
        }

        if (trimmed.StartsWith("[Merger]", StringComparison.Ordinal) ||
            trimmed.StartsWith("[ExtractAudio]", StringComparison.Ordinal) ||
            trimmed.StartsWith("[EmbedSubtitle]", StringComparison.Ordinal) ||
            trimmed.StartsWith("[VideoRemuxer]", StringComparison.Ordinal))
        {
            return new DownloadProgressUpdate(100, null, null, null, null, true, null);
        }

        // --print after_move:filepath prints the final path as a standalone line
        if (!trimmed.StartsWith('[') &&
            (Path.IsPathRooted(trimmed) || trimmed.Contains(":\\", StringComparison.Ordinal)))
        {
            return new DownloadProgressUpdate(100, null, null, null, null, false, trimmed);
        }

        return null;
    }

    private static double? ParsePercent(string raw)
    {
        var cleaned = raw.Trim().TrimEnd('%').Trim();
        if (double.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out var val))
            return Math.Clamp(val, 0, 100);
        return null;
    }

    private static string? CleanField(string raw)
    {
        var t = raw.Trim();
        return string.IsNullOrEmpty(t) || t.Equals("NA", StringComparison.OrdinalIgnoreCase) ? null : t;
    }

    private static long? ParseLong(string raw)
    {
        var t = raw.Trim();
        return long.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out var val) ? val : null;
    }
}
