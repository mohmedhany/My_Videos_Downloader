namespace VideoDownloader.Web.Services;

public class DownloadCleanupService : BackgroundService
{
    private readonly ILogger<DownloadCleanupService> _logger;
    private readonly IWebHostEnvironment _env;

    public DownloadCleanupService(ILogger<DownloadCleanupService> logger, IWebHostEnvironment env)
    {
        _logger = logger;
        _env = env;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);

            try
            {
                var dir = Path.Combine(_env.ContentRootPath, "Downloads");
                if (!Directory.Exists(dir)) continue;

                foreach (var file in Directory.GetFiles(dir))
                {
                    var age = DateTime.UtcNow - File.GetLastWriteTimeUtc(file);
                    if (age.TotalMinutes > 5)
                    {
                        File.Delete(file);
                        _logger.LogInformation("Cleaned up old file: {File}", Path.GetFileName(file));
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Download cleanup error");
            }
        }
    }
}
