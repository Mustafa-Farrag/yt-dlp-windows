# YtDlpStudio

A native Windows 10/11 (`x64`) desktop application built with **.NET 10** and **WinUI 3 (Windows App SDK)** for downloading YouTube videos and playlists.

## Features
- **Three Download Modes**: Video + Audio (muxed), Audio Only (MP3/M4A/Opus/FLAC/WAV), and Video Only.
- **Quality Selection**: Smart presets (Best, 4K, 1440p, 1080p, 720p, 480p, 360p) plus an **Advanced Format Picker** for exact video/audio stream IDs.
- **Playlist Support**: Auto-detects `watch?v=...&list=...` URLs, provides a playlist checklist with range filtering (`1-5, 8`), and optional playlist subfolder creation.
- **Concurrent Queue & Persistence**: Configurable concurrency (`1–5`), pause/resume (`--continue`), cancel, retry, and SQLite-persisted queue/history in `%LocalAppData%\YtDlpStudio\ytdlpstudio.db`.
- **Subtitles & Templates**: Download/embed subtitles and customize `yt-dlp` output filename templates.
- **Windows Integration**: Mica backdrop, Light/Dark/System theme, Minimize to System Tray, Windows Toast notifications, Clipboard URL monitoring, and optional Start with Windows.
- **Self-Contained Installer (`setup.exe`)**: Inno Setup installer that installs to `Program Files\YtDlpStudio` (or any user-chosen folder) and downloads `yt-dlp.exe`, `ffmpeg.exe`, `ffprobe.exe`, and `deno.exe` into `<InstallDir>\bin\` (with optional `{src}\deps\` offline fallback).

## Prerequisites (Building from Source)
- [.NET 10 SDK](https://dotnet.microsoft.com/) (`10.0.303`+)
- Windows 10 SDK (`10.0.26100.0`)
- [Inno Setup 6](https://jrsoftware.org/isinfo.php) (for building `setup.exe`)

## Build & Package
```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1
```
This runs Core unit tests, publishes the unpackaged self-contained WinUI 3 app, and outputs `artifacts\YtDlpStudio-Setup.exe`.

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
