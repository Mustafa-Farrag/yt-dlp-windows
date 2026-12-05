using System.Diagnostics;
using System.Text;

namespace YtDlpStudio.Core.Services;

/// <summary>
/// Creates <see cref="ProcessStartInfo"/> for yt-dlp with UTF-8 forced end to end.
/// yt-dlp is a Python program: when stdout/stderr are redirected on Windows it encodes with the
/// ANSI/OEM code page unless told otherwise, which turns non-Latin characters (Arabic, CJK, ...)
/// in <c>--print</c> output into unrecoverable '?' bytes. That breaks the final output path.
/// </summary>
public static class YtDlpProcessFactory
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public static ProcessStartInfo CreateStartInfo(string fileName)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Utf8NoBom,
            StandardErrorEncoding = Utf8NoBom
        };

        psi.Environment["PYTHONUTF8"] = "1";
        psi.Environment["PYTHONIOENCODING"] = "utf-8";
        return psi;
    }
}
