@echo off
setlocal
echo ====================================================================
echo   Navia Golden Rose Suite - First-Time Requirements Helper
echo ====================================================================
echo.
echo This installs the free tools used by the full suite (skips any already installed):
echo   1. Microsoft .NET 8 Desktop Runtime  (required to run Suite + Cursor)
echo   2. Windhawk                          (for Golden Rose Taskbar / Start / Notifications)
echo   3. Lively Wallpaper                  (optional - smooth borderless live wallpaper)
echo.
pause
winget install --id Microsoft.DotNet.DesktopRuntime.8 -e --source winget --accept-package-agreements --accept-source-agreements
winget install --id RamenSoftware.Windhawk -e --source winget --accept-package-agreements --accept-source-agreements
winget install --id rocksdanister.LivelyWallpaper -e --source winget --accept-package-agreements --accept-source-agreements
echo.
echo ====================================================================
echo NEXT STEP (in Windhawk):
echo   Open Windhawk -> Explore -> Install these 3 free mods:
echo     - Windows 11 Taskbar Styler
echo     - Windows 11 Start Menu Styler
echo     - Windows 11 Notification Center Styler
echo   Then double-click "Navia Golden Rose Suite.bat" and click START ALL!
echo ====================================================================
pause
