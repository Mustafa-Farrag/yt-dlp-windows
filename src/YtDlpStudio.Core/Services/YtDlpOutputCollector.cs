namespace YtDlpStudio.Core.Services;

/// <summary>
/// Routes yt-dlp's stdout and stderr lines. Protocol lines (see <see cref="YtDlpProgressParser"/>)
/// become progress updates regardless of which stream they arrive on (post-processing progress is
/// written to stderr); every other stderr line is kept as potential error text.
/// </summary>
internal sealed class YtDlpOutputCollector(IProgress<DownloadProgressUpdate> progress)
{
    private readonly object _gate = new();
    private readonly List<string> _stderrLines = [];
    private string? _finalFilePath;

    public string? FinalFilePath
    {
        get { lock (_gate) return _finalFilePath; }
    }

    public IReadOnlyList<string> StderrLines
    {
        get { lock (_gate) return _stderrLines.ToList(); }
    }

    public void HandleStdout(string? line) => Handle(line, isStderr: false);

    public void HandleStderr(string? line) => Handle(line, isStderr: true);

    private void Handle(string? line, bool isStderr)
    {
        if (string.IsNullOrWhiteSpace(line)) return;

        if (YtDlpProgressParser.IsProtocolLine(line))
        {
            var update = YtDlpProgressParser.ParseLine(line);
            if (update is null) return;

            if (update.FinalFilePath is not null)
            {
                lock (_gate) _finalFilePath = update.FinalFilePath;
            }

            progress.Report(update);
            return;
        }

        if (isStderr)
        {
            lock (_gate) _stderrLines.Add(line.Trim());
        }
    }
}
