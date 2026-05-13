# PROJECT_MAP — VideoDownloader

## [TECH_STACK]
| Layer | Technology | Version |
|-------|-----------|---------|
| Runtime | .NET SDK | 8.0.420 LTS |
| Web Framework | ASP.NET Core MVC | 8.0.x |
| Real-time | SignalR (built-in) | 8.0.x |
| Client JS | @microsoft/signalr | 8.0.0 (CDN) |
| Icons | Bootstrap Icons | 1.11.3 (CDN) |
| jQuery | Removed | — |
| Download Engine | yt-dlp.exe | 2026.03.17 |
| Media Processing | ffmpeg.exe | 8.1 (auto-downloaded from gyan.dev via IHttpClientFactory) |
| Logging | ILogger\<T\> (built-in) | — |
| Testing | xUnit | latest |
| DI Registration | YtDlpService = Singleton | — |

## [SYSTEM_FLOW]
1. User pastes URL → 800ms debounce → `GET /Home/GetPreview?url=...` → `yt-dlp --dump-json` → parsed format list + title + thumbnail + playlist detection
2. Preview card appears: title, thumbnail, playlist badge (if detected), format select `<select>` with Video/Audio optgroups
3. User picks a format from the select, clicks Download
4. JS opens SignalR connection to `/downloadHub`
5. JS invokes `StartDownload(url, formatId)` on the Hub
6. Hub calls `YtDlpService.StartDownloadAsync` → enqueues item to sequential queue
7. Queue processor dequeues and spawns `yt-dlp.exe` for one item at a time:
   - Ensures ffmpeg.exe is present (auto-downloads via FfmpegDownloader with IHttpClientFactory)
   - Reads stdout line-by-line for progress
8. Each progress line (`[download] XX.X%`) parsed → pushed via **SignalR** `DownloadProgress`
9. On error → SignalR `DownloadError` with message shown in toast + error section
10. On complete → SignalR `DownloadComplete` with filename, download URL, file size, isVideo flag
11. JS shows inline preview player (video/audio HTML5), file size, auto-triggers browser download
12. Background service (`DownloadCleanupService`) deletes files older than 5 minutes
13. Queue processes next item; all items broadcast via `QueueUpdate` SignalR event

## [ARCHITECTURE]
```
VideoDownloader.Web (MVC)
├── Program.cs                  ← DI (YtDlpService Singleton), Rate Limiting (10 req/min on /downloadHub),
│                                  IHttpClientFactory for FfmpegDownloader, SignalR
├── Controllers/
│   └── HomeController.cs       ← GET Index, GET GetPreview (title+thumbnail+formats+playlist),
│                                  GET DownloadFile (path traversal fix + auto-cleanup), GET Error
├── Hubs/
│   └── DownloadHub.cs          ← StartDownload, GetQueue, CancelDownload
├── Services/
│   ├── IDownloadService.cs     ← Interface
│   ├── YtDlpService.cs         ← Process.Start(yt-dlp), stdout parse, SignalR push, format fetch
│                                  (JsonString helper), playlist detection (>1 JSON lines),
│                                  queue processor (CompleteItem/FailItem/ResolveOutputFile), cancel via CTS,
│                                  static Regex fields, if/else format routing
│   ├── FfmpegDownloader.cs     ← Auto-download ffmpeg.exe from gyan.dev (uses IHttpClientFactory)
│   └── DownloadCleanupService.cs ← Background service: deletes Downloads/ files older than 5 min
├── Models/
│   ├── DownloadViewModel.cs    ← DownloadProgressInfo, DownloadCompleteInfo (FileSize, IsVideo)
│   ├── FormatInfo.cs           ← FormatInfo, FormatListResult (IsPlaylist + PlaylistCount)
│   ├── QueueItem.cs            ← QueueItemInfo
│   └── ErrorViewModel.cs       ← Standard error model
├── Views/Home/Index.cshtml     ← Glassmorphism card, URL input, preview card (with playlist badge),
│                                  format select (optgroups), progress, queue, media preview, toast container
├── Views/Shared/_Layout.cshtml ← No jQuery, theme toggle (Midnight/Light)
└── wwwroot/
    ├── css/site.css            ← Full glassmorphism redesign: animated progress, hover effects,
    │                              custom scrollbar, 2 themes (midnight/light), mobile responsive
    └── js/download.js          ← SignalR HubConnection, auto-preview (800ms debounce), format picker
                                   (byId helper, appendGroup), playlist detection UI, drag & drop,
                                   toasts, theme toggle, progress

VideoDownloader.Tests (xUnit)
└── YtDlpServiceTests.cs       ← 10 tests: TryParseProgress edge cases
```

## [FLOW DETAIL]
```
yt-dlp stdout line:
  [download]  45.2% of ~1.34GiB at 12.34MiB/s ETA 00:45
                ↑↑↑                  ↑↑↑              ↑↑↑
           ProgressRegex          SpeedRegex       EtaRegex

Format fetch: yt-dlp --dump-json --no-download URL
  → Single JSON line = single video → parsed FormatInfo[] (Video/Audio groups)
  → Multiple JSON lines = playlist → FormatListResult.IsPlaylist=true + PlaylistCount
  → Playlist uses format "best" automatically (no custom picker)

Preview: 800ms debounce after URL paste → GET /Home/GetPreview → JSON with title, thumbnail,
         isPlaylist, playlistCount, formats[] → shows preview card with select

Queue: ConcurrentQueue<QueueItemInfo> + SemaphoreSlim(1,1) sequential processor
  → Each item ties to a SignalR connectionId for progress push
  → QueueUpdate event broadcasts full list on change

Cancel: Client calls CancelDownload(id) → YtDlpService.CancelDownload(id)
        → cts.Cancel() → process.Kill() + ConcurrentDictionary cleanup + SignalR error

Auto-disconnect: OnDisconnectedAsync → auto-cancels any active download

Rate Limiting: FixedWindowPolicy on /downloadHub → 10 requests per 1 minute window

Path Traversal: DownloadFile checks resolved path starts with Downloads base directory
```

## [UI FEATURES]
- Auto-preview on paste: 800ms debounce → fetch title + thumbnail + format list
- Playlist auto-detection: badge + video count + auto "best" format download
- Custom Format Picker: `<select>` with optgroups (Video / Audio), shows extension + resolution + size
- No more "Browse Formats" button or radio buttons — preview is automatic
- Drag & drop URL onto input field
- Dark/Light/Auto theme toggle (persisted in localStorage, Auto follows prefers-color-scheme)
- Animated progress bar with gradient + speed + ETA
- Toast notifications for errors (Bootstrap toasts, no jQuery)
- Download queue with live status per item
- Auto-download to user's PC on complete
- Inline media preview (video/audio HTML5 player)
- File size display (auto-formatted B/KB/MB/GB)
- Responsive mobile CSS
- Server auto-cleans files after serving
- Glassmorphism design: gradient backgrounds, frosted glass cards, custom scrollbar, hover effects
- Error handling via SignalR `DownloadError` event (shown in toast + error section)

## [SECURITY & PERFORMANCE]
- Path Traversal: downloadFile validates resolved path is under Downloads/
- Rate Limiting: 10 req/min on /downloadHub only
- IHttpClientFactory: injected into FfmpegDownloader (reuses connection pool, no socket exhaustion)
- Async zip: ZipFile.ExtractToDirectoryAsync via Task.Run
- Reduced GetFiles: merged fallback file search to single call
- jQuery removed: -90KB page weight, manual DOM + fetch API
- Dead code removed: ReadStderrAsync, DownloadRequest model, .bg-info CSS class,
  Hub.GetFormats(), Hub.EnqueueDownload(), FormatInfo.Note
- showUrlError extracted: unified 3 duplicate blocks into helper function
- YtDlpService: extracted JsonString, ResolveOutputFile, CompleteItem, FailItem, IsVideoFile helpers
- download.js: byId DOM helper (eliminated ~70 getElementById calls), appendGroup for renderFormats
- File cleanup: DownloadCleanupService (background, 5min TTL) instead of OnCompleted (fixes IDM 404)

## [TESTS]
- 40 unit tests across 5 method areas:
  - TryParseProgress (10): percent/speed/ETA parsing, non-progress rejection
  - BuildArguments (6): format routing, ffmpeg path, URL quoting
  - IsVideoFile (8): extension detection, case insensitivity
  - FormatFileSize (8): B/KB/MB/GB boundaries
  - JsonString (4): string extraction, null, missing, non-string safety

## [RECENT CLEANUPS]
- `_denoPath`/`FindDeno()` removed (unused)
- `[GeneratedRegex]` → `static Regex` fields; `partial` class removed
- Reflection accessor removed (`TryParseProgress` is `public`, tests call it directly)
- JS: `includes()` → `indexOf()`, `?.` → explicit, `insertAdjacentHTML` → `innerHTML`
- C#: switch expr → if/else, recursive patterns → explicit vars
- Extra blank lines cleaned
