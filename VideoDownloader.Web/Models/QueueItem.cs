namespace VideoDownloader.Web.Models;

public class QueueItemInfo
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Format { get; set; } = string.Empty;
    public string Status { get; set; } = "queued";
    public double Percent { get; set; }
    public string ConnectionId { get; set; } = string.Empty;
}
