@echo off
setlocal
set "DIR=%~dp0"
if "%DIR:~-1%"=="\" set "DIR=%DIR:~0,-1%"
powershell -NoProfile -ExecutionPolicy Bypass -File "%DIR%\tools\Restore-NaviaAccent.ps1" -ThemeDir "%DIR%"
