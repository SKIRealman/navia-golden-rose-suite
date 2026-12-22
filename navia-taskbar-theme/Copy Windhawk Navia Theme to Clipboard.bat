@echo off
setlocal
set "DIR=%~dp0"
if "%DIR:~-1%"=="\" set "DIR=%DIR:~0,-1%"
powershell -NoProfile -Command "$assets = (Join-Path $env:DIR 'assets').Replace('\', '\\'); (Get-Content -LiteralPath (Join-Path $env:DIR 'navia_windhawk_taskbar_styler.json') -Raw).Replace('{{ASSETS_DIR}}', $assets) | Set-Clipboard; Write-Host 'Copied Navia Spina di Rosula Golden Rose Taskbar theme JSON to your clipboard!' -ForegroundColor Yellow; Write-Host ''; Write-Host 'How to apply in Windhawk:' -ForegroundColor Cyan; Write-Host '  1. Open Windhawk (https://windhawk.net/) and install the mod: Windows 11 Taskbar Styler'; Write-Host '  2. Open Windows 11 Taskbar Styler -> Advanced tab -> Mod settings'; Write-Host '  3. Select all, Press Ctrl+V to paste, and click Save!'; Write-Host ''; Read-Host 'Press Enter to close'"
