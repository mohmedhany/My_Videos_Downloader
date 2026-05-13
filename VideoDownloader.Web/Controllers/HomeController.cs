using Microsoft.AspNetCore.Mvc;
using VideoDownloader.Web.Models;
using VideoDownloader.Web.Services;

namespace VideoDownloader.Web.Controllers;

public class HomeController : Controller
{
    private readonly ILogger<HomeController> _logger;
    private readonly IWebHostEnvironment _env;
    private readonly IDownloadService _downloadService;

    public HomeController(ILogger<HomeController> logger, IWebHostEnvironment env, IDownloadService downloadService)
    {
        _logger = logger;
        _env = env;
        _downloadService = downloadService;
    }

    public IActionResult Index()
    {
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> GetPreview(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return BadRequest("URL required");

        var result = await _downloadService.GetFormatsAsync(url);
        if (result.Formats.Count == 0)
            return NotFound("No formats found");

        return Json(new
        {
            title = result.Title,
            thumbnail = result.Thumbnail,
            isPlaylist = result.IsPlaylist,
            playlistCount = result.PlaylistCount,
            formats = result.Formats.Select(f => new
            {
                f.FormatId,
                f.Extension,
                f.Resolution,
                f.FileSize,
                f.IsAudioOnly
            })
        });
    }

    [HttpGet]
    public IActionResult DownloadFile(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return BadRequest("FileName required");

        var basePath = Path.GetFullPath(Path.Combine(_env.ContentRootPath, "Downloads"));
        var filePath = Path.GetFullPath(Path.Combine(basePath, fileName));
        if (!filePath.StartsWith(basePath, StringComparison.OrdinalIgnoreCase))
            return BadRequest("Invalid path");

        if (!System.IO.File.Exists(filePath))
        {
            _logger.LogWarning("File not found: {Path}", filePath);
            return NotFound("File not found or expired");
        }

        var mimeType = fileName.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)
            ? "audio/mpeg"
            : "video/mp4";

        _logger.LogInformation("Serving file: {File}", fileName);

        return PhysicalFile(filePath, mimeType, fileName);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel
        {
            RequestId = System.Diagnostics.Activity.Current?.Id ?? HttpContext.TraceIdentifier
        });
    }
}
