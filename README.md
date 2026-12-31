# Universal Video Downloader

Lightweight native Windows desktop application (C# / WPF on .NET Framework 4.8) for downloading videos and audio from YouTube, TikTok, Instagram, Facebook, X/Twitter, Reddit, Vimeo, and 1,000+ websites using `yt-dlp`, `FFmpeg`, and an integrated Edge WebView2 stream detector.

## Features

- **Universal Video Support**: Works with YouTube (including Shorts), TikTok, Instagram Reels, Facebook, X/Twitter, Reddit, Vimeo, Twitch, and generic streaming pages.
- **Built-in Web Video Detector (`Web Detect`)**: Automatically opens an embedded Edge WebView2 browser if a page loads HLS (`.m3u8`), DASH (`.mpd`), or `.mp4` streams dynamically via JavaScript.
- **Resolution & Size Table**: Displays accurate quality tiers (`4K UHD`, `2K QHD`, `1080p FULL HD`, `720p HD`, `480p SD`, `Audio MP3`, `Audio M4A`) and estimated file sizes.
- **Live macOS-Style Progress Bar**: Real-time percentage-by-percentage download ratio, speed (`MB/s`), ETA, and 4-step status tracking.
- **Auto-Clipboard Detection**: Automatically detects copied video URLs when you focus or click the window.
- **Bilingual & Dual-Theme UI**: Instant switching between **English / සිංහල** and **Dark / Light** modes, plus desktop completion notifications.
- **Lightweight Installer**: Builds to a compact ~23 MB NSIS installer (`YouTubeShortsDownloader_Setup.exe`), with on-demand FFmpeg setup when needed.

## Building from Source

### Prerequisites
- Windows 10 / 11 (x64)
- [.NET 8 SDK](https://dotnet.microsoft.com/download) (or MSBuild with .NET Framework 4.8 targeting pack)
- [NSIS 3.x](https://nsis.sourceforge.io/) (optional, to compile the setup installer)

### Commands
```powershell
# Restore & Build Release binary (x64)
dotnet build src\UniversalVideoDownloader\YouTubeShortsDownloader.csproj -c Release

# Run unit tests
dotnet run --project tests\UniversalVideoDownloader.Tests\YouTubeShortsDownloader.Tests.csproj -c Release
```

To build the NSIS installer locally, place the official `yt-dlp.exe` release inside `src\UniversalVideoDownloader\tools\yt-dlp.exe`, create the `dist` directory, and run:
```powershell
mkdir dist -Force
makensis src\UniversalVideoDownloader\installer_lite.nsi
```

## Responsible Use Notice

This software is provided under the MIT License for personal, educational, Creative Commons, and user-authorized media archiving. Users are responsible for complying with the terms of service and copyright laws applicable to the websites they access.

## Team & Code Signing Policy

- **Author & Maintainer**: [Mr-Robot-10101](https://github.com/Mr-Robot-10101) (Build, Commit, Review & Release)
- **Code Signing**: Free code signing provided by [SignPath.io](https://signpath.io), certificate by [SignPath Foundation](https://signpath.org).

## License

[MIT](LICENSE)
