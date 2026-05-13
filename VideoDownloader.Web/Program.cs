using Microsoft.AspNetCore.RateLimiting;
using VideoDownloader.Web.Hubs;
using VideoDownloader.Web.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddSignalR();
builder.Services.AddHttpClient();
builder.Services.AddSingleton<FfmpegDownloader>();
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("Download", opt =>
    {
        opt.PermitLimit = 10;
        opt.Window = TimeSpan.FromMinutes(1);
        opt.QueueLimit = 2;
    });
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});
builder.Services.AddSingleton<IDownloadService, YtDlpService>();
builder.Services.AddHostedService<DownloadCleanupService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapHub<DownloadHub>("/downloadHub")
    .RequireRateLimiting("Download");

app.Run();
