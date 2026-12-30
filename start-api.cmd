@echo off
cd /d "%~dp0"
echo ArenaX API: http://localhost:5092/api/health
dotnet run --project server\ArenaX.Api.csproj
pause
