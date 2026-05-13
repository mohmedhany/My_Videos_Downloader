# Modern Just Downloader

A web app to download videos and audio from YouTube, Facebook, Instagram, TikTok, and more. Built with **ASP.NET Core** and **yt-dlp**.

## Features

- **Auto Preview** — Paste a link, see the video title, thumbnail, and available formats
- **Format Picker** — Choose video or audio quality, shows file size
- **Playlist Support** — Auto-detects playlists, downloads all videos with one click
- **Live Progress** — See download percentage, speed, and ETA in real time
- **Download Queue** — Multiple downloads wait in line, run one at a time
- **Cancel Download** — Stop a download mid-way if needed
- **Media Preview** — Play video or audio in the browser after download
- **Dark & Light Themes** — Toggle between two color schemes
- **Drag & Drop** — Drag a URL from your browser into the input field
- **Mobile Friendly** — Works on phones and tablets

## How It Works

1. Paste a video URL → preview loads automatically with title, thumbnail, and format options
2. Pick a format (video or audio quality) and click Download
3. The app runs **yt-dlp** in the background and sends live progress to the browser via **SignalR**
4. When finished, you can play the file directly in the page or save it to your computer
5. Old files are cleaned up automatically after 5 minutes

## Tech Stack

| Category | Technology |
|----------|-----------|
| Backend | ASP.NET Core MVC 8.0 |
| Real-time | SignalR |
| Download Engine | yt-dlp |
| Media Processing | ffmpeg (auto-downloaded) |
| Frontend | Vanilla JS, Bootstrap 5 |
| Testing | xUnit (40 tests) |

## Project Structure

```
My_Downloader/
├── VideoDownloader.Web/
│   ├── Controllers/          # Handles preview, download, and file serving
│   ├── Hubs/                 # SignalR hub for real-time communication
│   ├── Services/             # yt-dlp wrapper, ffmpeg downloader, cleanup service
│   ├── Models/               # Data models for formats, queue, progress
│   ├── Views/                # UI pages (Index, Layout)
│   └── wwwroot/              # CSS and JavaScript files
├── VideoDownloader.Tests/    # Unit tests (xUnit)
├── yt-dlp.exe                # Download engine
└── run.bat                   # Quick start script
```

## Quick Start

### Prerequisites

- [.NET SDK 8.0+](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
- [yt-dlp.exe](https://github.com/yt-dlp/yt-dlp/releases) placed in the project root folder

### Run

```bash
git clone https://github.com/mohmedhany/My_Downloader.git
cd My_Downloader
dotnet run --project VideoDownloader.Web --urls http://localhost:5000
```

Open **http://localhost:5000** in your browser. ffmpeg is downloaded automatically the first time you start a download.

### Windows

Double-click `run.bat` — it starts the server and opens the browser for you.

## Testing

40 unit tests covering the main logic:

```bash
dotnet test VideoDownloader.Tests
```

## Notes

- No API keys or accounts needed
- ffmpeg is downloaded automatically on first use
- Downloaded files are deleted after 5 minutes
- Rate limit: 10 requests per minute on the download endpoint
