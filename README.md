# YtDlpStudio

A native Windows 10/11 (`x64`) desktop application built with **.NET 10** and **WinUI 3 (Windows App SDK)** for downloading YouTube videos and playlists.

## Features
- **Three Download Modes**: Video + Audio (muxed), Audio Only (MP3/M4A/Opus/FLAC/WAV), and Video Only.
- **Quality Selection**: Smart presets (Best, 4K, 1440p, 1080p, 720p, 480p, 360p) plus an **Advanced Format Picker** for exact video/audio stream IDs.
- **Playlist Support**: Auto-detects `watch?v=...&list=...` URLs, provides a playlist checklist with range filtering (`1-5, 8`), per-playlist subtitle options, and optional playlist subfolder creation.
- **Concurrent Queue & Persistence**: Configurable concurrency (`1–5`, adjustable live without restarting), pause/resume (`--continue`), cancel, retry, and SQLite-persisted queue/history in `%LocalAppData%\YtDlpStudio\ytdlpstudio.db`. Items left queued when the app was last closed resume automatically on next launch, and in-flight downloads are cancelled gracefully on exit (with a Job Object as a backstop against orphaned `yt-dlp`/`ffmpeg` processes on a crash).
- **Subtitles & Templates**: Download/embed subtitles and customize `yt-dlp` output filename templates, including `%(playlist_index)s` for playlist items.
- **Windows Integration**: Mica backdrop, Light/Dark/System theme, Minimize to System Tray, Windows Toast notifications, Clipboard URL monitoring (time-windowed so the same URL can be re-detected later), optional Start with Windows, and single-instance enforcement.
- **Responsive Layout**: Home, Queue and Settings pages adapt to window width instead of clipping or overlapping at narrower sizes.
- **Two Installers**: Inno Setup installers that install to `Program Files\YtDlpStudio` (or any user-chosen folder) — see [Build & Package](#build--package) for the online vs. offline variants.

## Prerequisites (Building from Source)
- [.NET 10 SDK](https://dotnet.microsoft.com/) (`10.0.303`+)
- Windows 10 SDK (`10.0.26100.0`)
- [Inno Setup 6](https://jrsoftware.org/isinfo.php) (for building the installers)

## Build & Package
```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1
```
This runs Core unit tests, publishes the unpackaged self-contained WinUI 3 app, and builds two installers from the same `installer\YtDlpStudio.iss`:

- **`artifacts\YtDlpStudio-Setup-Online.exe`** — always built. Downloads `yt-dlp.exe`, `ffmpeg.zip`, and `deno.zip` during install (cached in `%LocalAppData%\YtDlpStudio\cache` and extracted into `<InstallDir>\bin\`). Requires internet access at install time.
- **`artifacts\YtDlpStudio-Setup-Offline.exe`** — built only if a `dependencies\` folder exists at the repo root containing `yt-dlp.exe`, `ffmpeg.zip`, and `deno.zip` (download these yourself from the [yt-dlp](https://github.com/yt-dlp/yt-dlp/releases/latest), [FFmpeg](https://www.gyan.dev/ffmpeg/builds/), and [Deno](https://github.com/denoland/deno/releases/latest) release pages). The build script extracts them and bakes the resulting binaries directly into the installer, so the result is a single self-contained `.exe` that needs no internet access and no separate folder at install time. If `dependencies\` is missing or incomplete, this installer is skipped with a warning and the online one is still built.

## Run Unit Tests
```powershell
dotnet test tests\YtDlpStudio.Core.Tests\YtDlpStudio.Core.Tests.csproj -c Release
```

## Powered By
- [yt-dlp](https://github.com/yt-dlp/yt-dlp) — Core media extraction and downloading engine.
- [FFmpeg](https://ffmpeg.org/) — Audio/video muxing, remuxing, and audio extraction.
- [Deno](https://deno.com/) — JavaScript runtime used by `yt-dlp` for YouTube player challenge extraction.

## License
This project is licensed under the [MIT License](LICENSE).
