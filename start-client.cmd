@echo off
cd /d "%~dp0client"
if not exist node_modules (
  call npm ci
  if errorlevel 1 goto fail
)
call npm run dev
:fail
pause
