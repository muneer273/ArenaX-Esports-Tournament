@echo off
setlocal
cd /d "%~dp0"
where node >nul 2>&1 || (echo Install Node.js 24 first. & pause & exit /b 1)
where dotnet >nul 2>&1 || (echo Install .NET 10 SDK first. & pause & exit /b 1)
echo [1/3] Installing frontend dependencies...
pushd client
call npm ci
if errorlevel 1 (popd & goto fail)
echo [2/3] Building frontend...
call npm run build
if errorlevel 1 (popd & goto fail)
popd
if not exist server\wwwroot mkdir server\wwwroot
xcopy /E /I /Y client\dist\* server\wwwroot\ >nul
if errorlevel 1 goto fail
echo [3/3] Starting ArenaX...
echo Open http://localhost:5092 when Now listening on appears.
echo Keep this window open. Press Ctrl+C to stop the app.
dotnet run --project server\ArenaX.Api.csproj
pause
exit /b
:fail
echo Build failed. Please copy the error above.
pause
exit /b 1
