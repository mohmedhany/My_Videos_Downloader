using System.Text.Json;
using VideoDownloader.Web.Models;
using VideoDownloader.Web.Services;

namespace VideoDownloader.Tests;

public class YtDlpServiceTests
{
    // ── TryParseProgress ──────────────────────────────────────────────

    [Theory]
    [InlineData("[download]   0.0% of    3.91MiB at   54.95KiB/s ETA 01:12", 0.0, "54.95KiB/s", "01:12", "downloading")]
    [InlineData("[download]  45.2% of ~1.34GiB at 12.34MiB/s ETA 00:45", 45.2, "12.34MiB/s", "00:45", "downloading")]
    [InlineData("[download] 100.0% of    3.91MiB at   1.24MiB/s ETA 00:00", 100.0, "1.24MiB/s", "00:00", "finished")]
    [InlineData("[download]  99.9% of  120.45MiB at  2.45MiB/s ETA 00:03", 99.9, "2.45MiB/s", "00:03", "downloading")]
    [InlineData("[download]   0.5% of  500.00KiB at  256B/s ETA 00:30", 0.5, "256B/s", "00:30", "downloading")]
    public void TryParseProgress_ParsesCorrectly(string line, double percent, string speed, string eta, string status)
    {
        var result = YtDlpService.TryParseProgress(line, out var info);

        Assert.True(result);
        Assert.NotNull(info);
        Assert.Equal(percent, info.Percent);
        Assert.Equal(speed, info.Speed);
        Assert.Equal(eta, info.Eta);
        Assert.Equal(status, info.Status);
    }

    [Theory]
    [InlineData("[download] Destination: Me at the zoo.mp3")]
    [InlineData("[download] has already been downloaded")]
    [InlineData("some random line")]
    [InlineData("")]
    public void TryParseProgress_ReturnsFalseForNonProgress(string line)
    {
        var result = YtDlpService.TryParseProgress(line, out var info);
        Assert.False(result);
        Assert.Null(info);
    }

    [Fact]
    public void TryParseProgress_HandlesFullLine()
    {
        var line = "[download]   0.0% of    3.91MiB at   54.95KiB/s ETA 01:12";
        var result = YtDlpService.TryParseProgress(line, out var info);

        Assert.True(result);
        Assert.InRange(info.Percent, 0, 100);
        Assert.NotEmpty(info.Speed);
        Assert.NotEmpty(info.Eta);
    }

    // ── BuildArguments ────────────────────────────────────────────────

    [Theory]
    [InlineData("audio", null, "-f bestaudio --extract-audio --audio-format mp3")]
    [InlineData("best", null, "-f best")]
    [InlineData("v:137", null, "-f 137+bestaudio --merge-output-format mp4")]
    [InlineData("a:140", null, "-f 140")]
    [InlineData("unknown", null, "-f bestvideo+bestaudio --merge-output-format mp4")]
    [InlineData("audio", @"C:\tools\ffmpeg.exe", "--ffmpeg-location")]
    public void BuildArguments_FormatRouting(string format, string? ffmpegPath, string expected)
    {
        var args = YtDlpService.BuildArguments("https://example.com/video", format, "%(title)s.%(ext)s", ffmpegPath ?? "");
        Assert.Contains(expected, args);
    }

    [Fact]
    public void BuildArguments_QuotesUrlAtEnd()
    {
        var args = YtDlpService.BuildArguments("https://example.com/video", "best", "%(title)s.%(ext)s", "");
        Assert.EndsWith("\"https://example.com/video\"", args.Trim());
    }

    [Fact]
    public void BuildArguments_NoFfmpegPath_DoesNotIncludeFlag()
    {
        var args = YtDlpService.BuildArguments("https://example.com/video", "best", "%(title)s.%(ext)s", "");
        Assert.DoesNotContain("--ffmpeg-location", args);
    }

    [Fact]
    public void BuildArguments_IncludesNewlineFlag()
    {
        var args = YtDlpService.BuildArguments("https://example.com/video", "best", "%(title)s.%(ext)s", "");
        Assert.Contains("--newline", args);
    }

    [Fact]
    public void BuildArguments_IncludesOutputTemplate()
    {
        var args = YtDlpService.BuildArguments("https://example.com/video", "best", "custom_%(id)s.%(ext)s", "");
        Assert.Contains("custom_%(id)s.%(ext)s", args);
    }

    // ── IsVideoFile ───────────────────────────────────────────────────

    [Theory]
    [InlineData("video.mp4", true)]
    [InlineData("video.webm", true)]
    [InlineData("video.mkv", true)]
    [InlineData("video.MP4", true)]
    [InlineData("video.mp3", false)]
    [InlineData("video.avi", false)]
    [InlineData("video", false)]
    [InlineData(".mp4", true)]
    public void IsVideoFile_DetectsExtensions(string name, bool expected)
    {
        Assert.Equal(expected, YtDlpService.IsVideoFile(name));
    }

    // ── FormatFileSize ────────────────────────────────────────────────

    [Theory]
    [InlineData(0, "0.0 B")]
    [InlineData(500, "500.0 B")]
    [InlineData(1024, "1.0 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(1048576, "1.0 MB")]
    [InlineData(1572864, "1.5 MB")]
    [InlineData(1073741824, "1.0 GB")]
    [InlineData(1610612736, "1.5 GB")]
    public void FormatFileSize_FormatsCorrectly(long bytes, string expected)
    {
        Assert.Equal(expected, YtDlpService.FormatFileSize(bytes));
    }

    // ── JsonString ────────────────────────────────────────────────────

    [Fact]
    public void JsonString_ExtractsStringProperty()
    {
        var json = JsonDocument.Parse("{\"title\": \"Test Video\"}").RootElement;
        Assert.Equal("Test Video", YtDlpService.JsonString(json, "title"));
    }

    [Fact]
    public void JsonString_ReturnsEmptyForMissingProperty()
    {
        var json = JsonDocument.Parse("{\"title\": \"Test\"}").RootElement;
        Assert.Equal("", YtDlpService.JsonString(json, "nonexistent"));
    }

    [Fact]
    public void JsonString_ReturnsEmptyForNonStringProperty()
    {
        var json = JsonDocument.Parse("{\"count\": 42}").RootElement;
        Assert.Equal("", YtDlpService.JsonString(json, "count"));
    }

    [Fact]
    public void JsonString_ReturnsEmptyForNullProperty()
    {
        var json = JsonDocument.Parse("{\"title\": null}").RootElement;
        Assert.Equal("", YtDlpService.JsonString(json, "title"));
    }
}
