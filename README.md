<div align="center">

# ▶️ YtDlpStudio

**A native Windows desktop app for downloading YouTube videos and playlists.**

Built with **.NET 10** and **WinUI 3**, powered by `yt-dlp`, `FFmpeg`, and `Deno`.

![Platform](https://img.shields.io/badge/platform-Windows%2010%20%2F%2011-0078D6?logo=windows&logoColor=white)
![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![WinUI 3](https://img.shields.io/badge/WinUI-3-512BD4)
![Architecture](https://img.shields.io/badge/arch-x64-blue)
![License](https://img.shields.io/badge/license-MIT-brightgreen)

</div>

---

## ✨ Features

| | |
|---|---|
| 🎞️ **Download modes** | Video + Audio (muxed), Audio Only (`MP3` / `M4A` / `Opus` / `FLAC` / `WAV`), or Video Only |
| 🎚️ **Quality control** | Smart presets (Best → 4K → 1440p → 1080p → 720p → 480p → 360p), plus an **Advanced Format Picker** for exact video/audio stream IDs |
| 📋 **Playlists** | Auto-detects playlist URLs, a selectable checklist with range filtering (`1-5, 8`), per-playlist subtitle options, and optional subfolder creation |
| ⏯️ **Queue & persistence** | Configurable concurrency (`1–5`, adjustable live), pause/resume, cancel, retry — all persisted to SQLite. Queued items pick back up automatically after a restart |
| 📝 **Subtitles & templates** | Download/embed subtitles; customize the `yt-dlp` filename template, including `%(playlist_index)s` for playlists |
| 🖥️ **Windows-native feel** | Mica backdrop · Light / Dark / System theme · minimize to tray · toast notifications · clipboard URL monitoring · launch at startup |
| 📐 **Responsive UI** | Home, Queue, and Settings pages adapt cleanly to window width |
| 🔒 **Robust by default** | Single-instance enforcement, graceful shutdown of in-flight downloads, and a Job Object backstop so `yt-dlp`/`ffmpeg` can never be orphaned by a crash |

---

## 📦 Installation

Two installer variants are built from the same source — pick the one that fits:

| | Online | Offline |
|---|---|---|
| **File** | `YtDlpStudio-Setup-Online.exe` | `YtDlpStudio-Setup-Offline.exe` |
| **Internet required at install?** | ✅ Yes | ❌ No |
| **Dependencies** | Downloaded fresh during setup | Bundled into the installer |
| **Best for** | Most users | Offline machines, locked-down networks |

Both install to `Program Files\YtDlpStudio` (or any folder you choose) and create Start Menu / optional desktop shortcuts.

---

## 🛠️ Building from Source

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/) `10.0.303+`
- Windows 10 SDK `10.0.26100.0`
- [Inno Setup 6.3+](https://jrsoftware.org/isinfo.php) *(6.3+ required — uses built-in SHA-256 checksum verification)*

### Build & package
```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1
```

This single script:
1. Runs the Core unit test suite
2. Publishes the self-contained WinUI 3 app
3. Compiles **`artifacts\YtDlpStudio-Setup-Online.exe`** — downloads `yt-dlp`, `ffmpeg`, and `deno` at install time (always fetches a current `yt-dlp` build, verified against its published `SHA2-256SUMS`, rather than reusing a stale cached one)
4. If a `dependencies\` folder exists at the repo root containing `yt-dlp.exe`, `ffmpeg.zip`, and `deno.zip` — grab these from the [yt-dlp](https://github.com/yt-dlp/yt-dlp/releases/latest), [FFmpeg](https://www.gyan.dev/ffmpeg/builds/) *(essentials build)*, and [Deno](https://github.com/denoland/deno/releases/latest) release pages — compiles **`artifacts\YtDlpStudio-Setup-Offline.exe`** with those binaries baked directly in. Missing or incomplete `dependencies\`? This step is skipped with a warning, and the online installer is still built.

### Run unit tests only
```powershell
dotnet test tests\YtDlpStudio.Core.Tests\YtDlpStudio.Core.Tests.csproj -c Release
```

---

## ⚙️ Under the Hood

| Component | Role |
|---|---|
| [**yt-dlp**](https://github.com/yt-dlp/yt-dlp) | Core media extraction & downloading engine |
| [**FFmpeg**](https://ffmpeg.org/) | Audio/video muxing, remuxing, and audio extraction |
| [**Deno**](https://deno.com/) | JS runtime used by `yt-dlp` for YouTube player-challenge extraction |
| **SQLite** | Download queue & history persistence, with versioned schema migrations |

---

## 📄 License

Licensed under the [MIT License](LICENSE).

> YtDlpStudio is a GUI wrapper around `yt-dlp`, `FFmpeg`, and `Deno`. It is not affiliated with, endorsed by, or sponsored by YouTube or Google. Use it in accordance with YouTube's Terms of Service and applicable copyright law.
