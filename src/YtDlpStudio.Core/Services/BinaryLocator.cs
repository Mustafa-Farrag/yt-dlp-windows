using System.Diagnostics;

namespace YtDlpStudio.Core.Services;

public sealed record ResolvedBinaries(
    string? YtDlpPath,
    string? FfmpegPath,
    string? FfprobePath,
    string? DenoPath)
{
    public string? FfmpegDirectory => FfmpegPath is not null ? Path.GetDirectoryName(FfmpegPath) : null;
    public bool AllRequiredPresent => YtDlpPath is not null && FfmpegPath is not null;
}

public sealed record BinaryDiagnostics(
    string Name,
    string? Path,
    string? Version,
    bool IsOverrideInLocalAppData);

public interface IBinaryLocator
{
    string LocalBinDirectory { get; }
    string InstallBinDirectory { get; }
    ResolvedBinaries Locate();
    Task<IReadOnlyList<BinaryDiagnostics>> GetDiagnosticsAsync(CancellationToken ct = default);
}

public sealed class BinaryLocator : IBinaryLocator
{
    private readonly string _appBaseDir;
    private readonly string _localAppDataDir;

    public BinaryLocator(string? appBaseDir = null, string? localAppDataDir = null)
    {
        _appBaseDir = appBaseDir ?? AppContext.BaseDirectory;
        _localAppDataDir = localAppDataDir ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "YtDlpStudio");
    }

    public string LocalBinDirectory => Path.Combine(_localAppDataDir, "bin");
    public string InstallBinDirectory => Path.Combine(_appBaseDir, "bin");

    public ResolvedBinaries Locate()
    {
        return new ResolvedBinaries(
            YtDlpPath: ResolveBinary("yt-dlp.exe"),
            FfmpegPath: ResolveBinary("ffmpeg.exe"),
            FfprobePath: ResolveBinary("ffprobe.exe"),
            DenoPath: ResolveBinary("deno.exe"));
    }

    private string? ResolveBinary(string fileName)
    {
        string[] candidates =
        [
            Path.Combine(LocalBinDirectory, fileName),
            Path.Combine(InstallBinDirectory, fileName),
            Path.Combine(_appBaseDir, fileName)
        ];

        return candidates.FirstOrDefault(File.Exists);
    }

    public async Task<IReadOnlyList<BinaryDiagnostics>> GetDiagnosticsAsync(CancellationToken ct = default)
    {
        var resolved = Locate();
        var tasks = new[]
        {
            InspectBinaryAsync("yt-dlp", resolved.YtDlpPath, "--version", ct),
            InspectBinaryAsync("ffmpeg", resolved.FfmpegPath, "-version", ct),
            InspectBinaryAsync("ffprobe", resolved.FfprobePath, "-version", ct),
            InspectBinaryAsync("deno", resolved.DenoPath, "--version", ct)
        };
        return await Task.WhenAll(tasks);
    }

    private async Task<BinaryDiagnostics> InspectBinaryAsync(string name, string? path, string versionArg, CancellationToken ct)
    {
        if (path is null)
            return new BinaryDiagnostics(name, null, null, false);

        bool isLocalOverride = path.StartsWith(LocalBinDirectory, StringComparison.OrdinalIgnoreCase);
        string? version = null;
        try
        {
            using var proc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = path,
                    Arguments = versionArg,
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };
            proc.Start();
            var line = await proc.StandardOutput.ReadLineAsync(ct);
            await proc.WaitForExitAsync(ct);
            version = line?.Trim();
        }
        catch
        {
            version = "Unknown";
        }

        return new BinaryDiagnostics(name, path, version, isLocalOverride);
    }
}
