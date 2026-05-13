using System.IO.Compression;
using System.Net.Http;

namespace VideoDownloader.Web.Services;

public class FfmpegDownloader
{
    private readonly ILogger<FfmpegDownloader> _logger;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly string _toolsPath;
    private readonly string _ffmpegPath;

    public FfmpegDownloader(ILogger<FfmpegDownloader> logger, IHttpClientFactory httpClientFactory)
    {
        _logger = logger;
        _httpClientFactory = httpClientFactory;
        _toolsPath = Path.Combine(AppContext.BaseDirectory, "Tools", "ffmpeg");
        _ffmpegPath = Path.Combine(_toolsPath, "ffmpeg.exe");
    }

    public string FfmpegPath => File.Exists(_ffmpegPath) ? _ffmpegPath : string.Empty;

    public async Task EnsureFfmpegAsync()
    {
        if (File.Exists(_ffmpegPath))
        {
            _logger.LogInformation("FFmpeg found at {Path}", _ffmpegPath);
            return;
        }

        _logger.LogInformation("FFmpeg not found. Downloading from gyan.dev...");
        Directory.CreateDirectory(_toolsPath);

        var url = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";
        var zipPath = Path.Combine(_toolsPath, "ffmpeg.zip");
        if (File.Exists(zipPath)) File.Delete(zipPath);

        using var http = _httpClientFactory.CreateClient();
        http.Timeout = TimeSpan.FromMinutes(5);
        var bytes = await http.GetByteArrayAsync(url);

        await File.WriteAllBytesAsync(zipPath, bytes);
        await Task.Run(() => ZipFile.ExtractToDirectory(zipPath, _toolsPath, true));

        var extractedExe = Directory.GetFiles(_toolsPath, "ffmpeg.exe", SearchOption.AllDirectories).FirstOrDefault();
        if (extractedExe != null && extractedExe != _ffmpegPath)
        {
            File.Move(extractedExe, _ffmpegPath, overwrite: true);
        }

        File.Delete(zipPath);
        _logger.LogInformation("FFmpeg ready at {Path}", _ffmpegPath);
    }
}
