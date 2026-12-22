@echo off
setlocal
set "ROOT=%~dp0"

if exist "%ProgramFiles%\NaviaGunbrellaCursor\NaviaGunbrellaCursor.exe" (
    start "" "%ProgramFiles%\NaviaGunbrellaCursor\NaviaGunbrellaCursor.exe"
    exit /b 0
)

if exist "%ROOT%dist_update\NaviaGunbrellaCursor.exe" (
    xcopy /E /Y /Q "%ROOT%dist_update\*" "%ROOT%dist\" >nul 2>&1
    if not errorlevel 1 (
        rmdir /S /Q "%ROOT%dist_update" >nul 2>&1
    ) else (
        echo Please right-click the Navia tray icon and click Exit first, then double-click Start Navia Cursor.bat again to apply the update.
        pause
        exit /b 1
    )
)
start "" "%ROOT%dist\NaviaGunbrellaCursor.exe"
