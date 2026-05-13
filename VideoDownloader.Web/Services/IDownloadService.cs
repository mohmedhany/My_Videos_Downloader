using VideoDownloader.Web.Models;

namespace VideoDownloader.Web.Services;

public interface IDownloadService
{
    Task StartDownloadAsync(string url, string format, string connectionId, string downloadPath);
    Task<FormatListResult> GetFormatsAsync(string url);
    void EnqueueDownload(QueueItemInfo item, string downloadPath);
    List<QueueItemInfo> GetQueueStatus();
}
