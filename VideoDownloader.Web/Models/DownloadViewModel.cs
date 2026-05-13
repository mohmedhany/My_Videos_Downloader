namespace VideoDownloader.Web.Models;

public class DownloadProgressInfo
{
    public string FileName { get; set; } = string.Empty;
    public double Percent { get; set; }
    public string Speed { get; set; } = string.Empty;
    public string Eta { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
}

public class DownloadCompleteInfo
{
    public string FileName { get; set; } = string.Empty;
    public string DownloadUrl { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public bool IsVideo { get; set; }
}
