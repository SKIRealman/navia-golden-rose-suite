@echo off
setlocal
set "DIR=%~dp0"
if "%DIR:~-1%"=="\" set "DIR=%DIR:~0,-1%"
powershell -NoProfile -Command "Get-Content -LiteralPath (Join-Path $env:DIR 'navia_windhawk_notification_center_styler.json') -Raw | Set-Clipboard; Write-Host 'Copied Navia Golden Rose Notification Center & Quick Settings JSON to your clipboard!' -ForegroundColor Yellow; Write-Host ''; Write-Host 'How to apply in Windhawk:' -ForegroundColor Cyan; Write-Host '  1. Open Windhawk -> Explore -> Install: Windows 11 Notification Center Styler'; Write-Host '  2. Open Windows 11 Notification Center Styler -> Advanced tab -> Mod settings'; Write-Host '  3. Select all, Press Ctrl+V to paste, and click Save!'; Write-Host ''; Read-Host 'Press Enter to close'"
