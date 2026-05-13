@echo off
cd /d "%~dp0"
echo Starting Video Downloader...
start http://localhost:5000
dotnet run --project VideoDownloader.Web --urls http://localhost:5000
pause
