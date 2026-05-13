namespace VideoDownloader.Web.Models;

public class FormatInfo
{
    public string FormatId { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public string Resolution { get; set; } = string.Empty;
    public string FileSize { get; set; } = string.Empty;
    public bool IsAudioOnly { get; set; }
}

public class FormatListResult
{
    public string Title { get; set; } = string.Empty;
    public string Thumbnail { get; set; } = string.Empty;
    public List<FormatInfo> Formats { get; set; } = [];
    public bool IsPlaylist { get; set; }
    public int PlaylistCount { get; set; }
}
