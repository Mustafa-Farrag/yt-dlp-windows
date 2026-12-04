namespace YtDlpStudio.Core.Models;

public sealed record SubtitleOptions
{
    public bool Enabled { get; init; }
    public bool EmbedInVideo { get; init; } = true;
    public string Languages { get; init; } = "en";
    public string Format { get; init; } = "srt";
}
