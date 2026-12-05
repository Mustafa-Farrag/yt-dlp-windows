using System.Runtime.InteropServices;
using Windows.ApplicationModel.DataTransfer;
using YtDlpStudio.Core.Models;
using YtDlpStudio.Core.Services;

namespace YtDlpStudio.App.Services;

public sealed partial class ClipboardMonitorService : IDisposable
{
    private const int WM_CLIPBOARDUPDATE = 0x031D;
    private const nuint SubclassId = 1001;

    private nint _hwnd;
    private bool _enabled;
    private string? _lastSeenUrl;
    private DateTime _lastSeenAtUtc;
    private static readonly TimeSpan DedupeWindow = TimeSpan.FromSeconds(1.5);
    private SubclassProc? _subclassProc;

    public event EventHandler<string>? YouTubeUrlDetected;

    public bool IsEnabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value) return;
            _enabled = value;
            if (_hwnd != 0)
            {
                if (_enabled)
                    AddClipboardFormatListener(_hwnd);
                else
                    RemoveClipboardFormatListener(_hwnd);
            }
        }
    }

    public void Attach(nint hwnd)
    {
        _hwnd = hwnd;
        _subclassProc = OnWindowMessage;
        SetWindowSubclass(_hwnd, _subclassProc, SubclassId, 0);
        if (_enabled)
            AddClipboardFormatListener(_hwnd);
    }

    private nint OnWindowMessage(nint hWnd, uint msg, nint wParam, nint lParam, nuint uIdSubclass, nuint dwRefData)
    {
        if (msg == WM_CLIPBOARDUPDATE && _enabled)
        {
            _ = CheckClipboardAsync();
        }
        return DefSubclassProc(hWnd, msg, wParam, lParam);
    }

    private async Task CheckClipboardAsync()
    {
        try
        {
            var data = Clipboard.GetContent();
            if (!data.Contains(StandardDataFormats.Text))
                return;

            var text = (await data.GetTextAsync())?.Trim();
            if (string.IsNullOrEmpty(text))
                return;

            // Dedupe only within a short window: one physical copy fires several clipboard-update
            // events for the same text, but a copy of the same URL minutes later should re-prompt.
            var now = DateTime.UtcNow;
            bool isRecentDuplicate = string.Equals(text, _lastSeenUrl, StringComparison.Ordinal)
                                      && (now - _lastSeenAtUtc) < DedupeWindow;
            if (isRecentDuplicate)
                return;

            if (YouTubeUrlClassifier.Classify(text) != UrlKind.Invalid)
            {
                _lastSeenUrl = text;
                _lastSeenAtUtc = now;
                YouTubeUrlDetected?.Invoke(this, text);
            }
        }
        catch
        {
            // Clipboard may be locked by another process
        }
    }

    public void Dispose()
    {
        if (_hwnd != 0)
        {
            if (_enabled)
                RemoveClipboardFormatListener(_hwnd);
            if (_subclassProc is not null)
                RemoveWindowSubclass(_hwnd, _subclassProc, SubclassId);
            _hwnd = 0;
        }
    }

    private delegate nint SubclassProc(nint hWnd, uint msg, nint wParam, nint lParam, nuint uIdSubclass, nuint dwRefData);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AddClipboardFormatListener(nint hwnd);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RemoveClipboardFormatListener(nint hwnd);

    [LibraryImport("comctl32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowSubclass(nint hWnd, SubclassProc pfnSubclass, nuint uIdSubclass, nuint dwRefData);

    [LibraryImport("comctl32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RemoveWindowSubclass(nint hWnd, SubclassProc pfnSubclass, nuint uIdSubclass);

    [LibraryImport("comctl32.dll")]
    private static partial nint DefSubclassProc(nint hWnd, uint msg, nint wParam, nint lParam);
}
