using Microsoft.AspNetCore.SignalR;
using VideoDownloader.Web.Models;
using VideoDownloader.Web.Services;

namespace VideoDownloader.Web.Hubs;

public class DownloadHub : Hub
{
    private readonly IDownloadService _downloadService;
    private readonly ILogger<DownloadHub> _logger;
    private readonly IWebHostEnvironment _env;

    public DownloadHub(IDownloadService downloadService, ILogger<DownloadHub> logger, IWebHostEnvironment env)
    {
        _downloadService = downloadService;
        _logger = logger;
        _env = env;
    }

    public async Task StartDownload(string url, string format)
    {
        var connectionId = Context.ConnectionId;
        _logger.LogInformation("Download requested. Connection: {Id}, Url: {Url}", connectionId, url);

        try
        {
            var downloadPath = Path.Combine(_env.ContentRootPath, "Downloads");
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(Context.ConnectionAborted);
            YtDlpService.RegisterCancelToken(connectionId, cts);
            await _downloadService.StartDownloadAsync(url, format, connectionId, downloadPath);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Download cancelled: {Url}", url);
            await Clients.Client(connectionId).SendAsync("DownloadError", "Download was cancelled");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Download failed for {Url}", url);
            await Clients.Client(connectionId).SendAsync("DownloadError", ex.Message);
        }
        finally
        {
            YtDlpService.UnregisterCancelToken(Context.ConnectionId);
        }
    }

    public async Task<List<QueueItemInfo>> GetQueue()
    {
        return _downloadService.GetQueueStatus();
    }

    public Task CancelDownload()
    {
        YtDlpService.CancelDownload(Context.ConnectionId);
        return Task.CompletedTask;
    }
}
