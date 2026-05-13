using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.SignalR;
using VideoDownloader.Web.Hubs;
using VideoDownloader.Web.Models;

namespace VideoDownloader.Web.Services;

public class YtDlpService : IDownloadService
{
    private readonly IHubContext<DownloadHub> _hubContext;
    private readonly ILogger<YtDlpService> _logger;
    private readonly FfmpegDownloader _ffmpegDownloader;
    private static readonly string _ytDlpPath = FindYtDlp();
    private static readonly ConcurrentDictionary<string, CancellationTokenSource> _cancelTokens = new();
    private static readonly ConcurrentQueue<QueueItemInfo> _queue = new();
    private static readonly ConcurrentDictionary<string, QueueItemInfo> _queueItems = new();
    private static readonly SemaphoreSlim _queueGate = new(1, 1);

    private static readonly Regex _progressRegex = new(@"\[download\]\s+([\d.]+)%");
    private static readonly Regex _speedRegex = new(@"at\s+([\d.]+[KMGTP]?i?B/s)");
    private static readonly Regex _etaRegex = new(@"ETA\s+([\d:]+)");

    public YtDlpService(IHubContext<DownloadHub> hubContext, ILogger<YtDlpService> logger, FfmpegDownloader ffmpegDownloader)
    {
        _hubContext = hubContext;
        _logger = logger;
        _ffmpegDownloader = ffmpegDownloader;
    }

    public static void RegisterCancelToken(string connectionId, CancellationTokenSource cts)
    {
        _cancelTokens[connectionId] = cts;
    }

    public static void UnregisterCancelToken(string connectionId)
    {
        _cancelTokens.TryRemove(connectionId, out _);
    }
    public static void CancelDownload(string connectionId)
    {
        if (_cancelTokens.TryRemove(connectionId, out var cts))
        {
            try { cts.Cancel(); } catch { }
            cts.Dispose();
        }
    }

    public async Task<FormatListResult> GetFormatsAsync(string url)
    {
        using var process = new Process { StartInfo = new ProcessStartInfo(_ytDlpPath, $"--dump-json --no-download \"{url}\"") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true } };
        process.Start();
        var output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();

        try
        {
            var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length > 1)
            {
                var first = JsonDocument.Parse(lines[0].Trim()).RootElement;
                return new FormatListResult
                {
                    Title = JsonString(first, "title"),
                    Thumbnail = JsonString(first, "thumbnail"),
                    Formats = [],
                    IsPlaylist = true,
                    PlaylistCount = lines.Length,
                };
            }

            using var doc = JsonDocument.Parse(output);
            var root = doc.RootElement;
            var formats = new List<FormatInfo>();

            if (root.TryGetProperty("formats", out var fmtArray))
            {
                foreach (var f in fmtArray.EnumerateArray())
                {
                    var resolution = "";
                    if (f.TryGetProperty("resolution", out var res) && res.ValueKind == JsonValueKind.String)
                        resolution = res.GetString() ?? "";

                    long? fileSize = null;
                    if (f.TryGetProperty("filesize", out var fs) && fs.ValueKind == JsonValueKind.Number && fs.TryGetInt64(out var fsv)) fileSize = fsv;
                    else if (f.TryGetProperty("filesize_approx", out var fsa) && fsa.ValueKind == JsonValueKind.Number && fsa.TryGetInt64(out var fsav2)) fileSize = fsav2;

                    formats.Add(new FormatInfo
                    {
                        FormatId = JsonString(f, "format_id"),
                        Extension = JsonString(f, "ext"),
                        Resolution = resolution,
                        FileSize = fileSize.HasValue ? FormatFileSize(fileSize.Value) : "",
                        IsAudioOnly = JsonString(f, "vcodec") == "none" || JsonString(f, "vcodec") == "",
                    });
                }
            }

            return new FormatListResult
            {
                Title = JsonString(root, "title"),
                Thumbnail = JsonString(root, "thumbnail"),
                Formats = formats,
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to parse formats for {Url}", url);
            return new FormatListResult();
        }
    }

    public void EnqueueDownload(QueueItemInfo item, string downloadPath)
    {
        item.Id = Guid.NewGuid().ToString("N")[..8];
        _queue.Enqueue(item);
        _queueItems[item.Id] = item;
        _logger.LogInformation("Queued: {Id} -> {Url}", item.Id, item.Url);
        _ = ProcessQueueAsync(downloadPath);
    }

    public List<QueueItemInfo> GetQueueStatus()
    {
        return _queueItems.Values
            .OrderBy(q => q.Status == "downloading" || q.Status == "queued" ? 0 : 1)
            .ThenBy(q => q.Status)
            .ToList();
    }

    private async Task ProcessQueueAsync(string downloadPath)
    {
        if (!await _queueGate.WaitAsync(0)) return;

        try
        {
            while (_queue.TryDequeue(out var item))
            {
                item.Status = "downloading";
                item.Percent = 0;
                await NotifyQueueUpdate(item);
                await _ffmpegDownloader.EnsureFfmpegAsync();
                Directory.CreateDirectory(downloadPath);

                using var cts = CancellationTokenSource.CreateLinkedTokenSource(new CancellationToken());
                RegisterCancelToken(item.ConnectionId, cts);

                var args = BuildArguments(item.Url, item.Format, Path.Combine(downloadPath, "%(title)s.%(ext)s"), _ffmpegDownloader.FfmpegPath);
                _logger.LogInformation("Processing queue {Id}: {Path} {Args}", item.Id, _ytDlpPath, args);

                using var process = new Process { StartInfo = new ProcessStartInfo(_ytDlpPath, args) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true } };
                process.Start();

                string? outputFile = null;
                try
                {
                    while (!cts.Token.IsCancellationRequested)
                    {
                        var line = await process.StandardOutput.ReadLineAsync(cts.Token);
                        if (line == null) break;
                        if (TryParseProgress(line, out var progress))
                        {
                            item.Percent = progress.Percent;
                            await SafeSendAsync(item.ConnectionId, "DownloadProgress", progress, cts.Token);
                        }
                        else if (line.StartsWith("[download]") && line.Contains("Destination:"))
                            outputFile = line["[download] Destination: ".Length..].Trim();
                    }
                    process.WaitForExit(5000);
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Queue item {Id} error", item.Id);
                    await SafeSendAsync(item.ConnectionId, "DownloadError", ex.Message, default);
                }

                UnregisterCancelToken(item.ConnectionId);

                if (cts.Token.IsCancellationRequested)
                {
                    try { process.Kill(); } catch { }
                    item.Status = "cancelled";
                }
                else
                {
                    outputFile = ResolveOutputFile(outputFile, downloadPath);
                    if (outputFile != null && File.Exists(outputFile))
                        await CompleteItem(item, outputFile, cts.Token);
                    else
                        await FailItem(item, process);
                }

                await NotifyQueueUpdate(item);
            }
        }
        finally { _queueGate.Release(); }
    }

    private async Task NotifyQueueUpdate(QueueItemInfo item)
    {
        try { await _hubContext.Clients.Client(item.ConnectionId).SendAsync("QueueUpdate", GetQueueStatus()); }
        catch { }
    }

    public async Task StartDownloadAsync(string url, string format, string connectionId, string downloadPath)
    {
        var item = new QueueItemInfo
        {
            Id = Guid.NewGuid().ToString("N")[..8],
            Url = url,
            Format = format,
            Status = "queued",
            ConnectionId = connectionId,
            Title = url,
        };
        EnqueueDownload(item, downloadPath);
        await NotifyQueueUpdate(item);
    }

    public static string BuildArguments(string url, string format, string outputTemplate, string ffmpegPath)
    {
        var args = $"--newline -o \"{outputTemplate}\" --no-overwrites --ignore-errors";
        if (!string.IsNullOrEmpty(ffmpegPath))
            args += $" --ffmpeg-location \"{Path.GetDirectoryName(ffmpegPath)}\"";

        if (format == "audio")
            args += " -f bestaudio --extract-audio --audio-format mp3";
        else if (format == "best")
            args += " -f best";
        else if (format.StartsWith("v:"))
            args += $" -f {format[2..]}+bestaudio --merge-output-format mp4";
        else if (format.StartsWith("a:"))
            args += $" -f {format[2..]}";
        else
            args += " -f bestvideo+bestaudio --merge-output-format mp4";

        args += $" \"{url}\"";
        return args;
    }

    public static bool TryParseProgress(string line, out DownloadProgressInfo info)
    {
        info = null!;
        if (!line.StartsWith("[download]") || line.Contains("Destination:") || line.Contains("has already been"))
            return false;

        var m = _progressRegex.Match(line);
        if (!m.Success) return false;

        var speedMatch = _speedRegex.Match(line);
        var etaMatch = _etaRegex.Match(line);

        info = new DownloadProgressInfo
        {
            Percent = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
            Speed = speedMatch.Success ? speedMatch.Groups[1].Value : "",
            Eta = etaMatch.Success ? etaMatch.Groups[1].Value : "",
            Status = "downloading"
        };

        if (info.Percent >= 100) info.Status = "finished";
        return true;
    }

    private async Task SafeSendAsync(string connectionId, string method, object arg, CancellationToken ct)
    {
        try
        {
            await _hubContext.Clients.Client(connectionId).SendAsync(method, arg, ct);
        }
        catch (HubException) { }
        catch (OperationCanceledException) { }
    }

    private static string FindYtDlp()
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "yt-dlp.exe"),
            Path.Combine(AppContext.BaseDirectory, "yt-dlp.exe"),
        };
        return candidates.FirstOrDefault(f => File.Exists(f)) ?? "yt-dlp.exe";
    }

    private static string? ResolveOutputFile(string? outputFile, string downloadPath)
    {
        if (outputFile != null && File.Exists(outputFile))
            return outputFile;
        var dir = new DirectoryInfo(downloadPath);
        var latest = dir.GetFiles()
            .Where(f => f.LastWriteTime > DateTime.Now.AddMinutes(-1))
            .OrderByDescending(f => f.LastWriteTime)
            .FirstOrDefault();
        return latest?.FullName;
    }

    private async Task CompleteItem(QueueItemInfo item, string filePath, CancellationToken ct)
    {
        var name = Path.GetFileName(filePath);
        var fi = new FileInfo(filePath);
        item.Status = "completed";
        item.Percent = 100;
        await NotifyQueueUpdate(item);
        _logger.LogInformation("Queue {Id} complete: {File}", item.Id, name);
        await SafeSendAsync(item.ConnectionId, "DownloadComplete",
            new DownloadCompleteInfo
            {
                FileName = name,
                DownloadUrl = $"/Home/DownloadFile?fileName={Uri.EscapeDataString(name)}",
                FileSize = fi.Length,
                IsVideo = IsVideoFile(name),
            }, ct);
    }

    private async Task FailItem(QueueItemInfo item, Process process)
    {
        var err = await process.StandardError.ReadToEndAsync();
        item.Status = "failed";
        await NotifyQueueUpdate(item);
        await SafeSendAsync(item.ConnectionId, "DownloadError", string.IsNullOrWhiteSpace(err) ? "File not found after download" : err.Trim(), default);
    }

    public static bool IsVideoFile(string name) =>
        name.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith(".webm", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith(".mkv", StringComparison.OrdinalIgnoreCase);

    public static string JsonString(JsonElement el, string prop)
    {
        if (el.TryGetProperty(prop, out var p) && p.ValueKind == JsonValueKind.String)
            return p.GetString() ?? "";
        return "";
    }

    public static string FormatFileSize(long bytes)
    {
        var units = new[] { "B", "KB", "MB", "GB" };
        var i = 0;
        double size = bytes;
        while (size >= 1024 && i < units.Length - 1) { size /= 1024; i++; }
        return $"{size:F1} {units[i]}";
    }
}
