@echo off
setlocal
set "ROOT=%~dp0"
if "%ROOT:~-1%"=="\" set "ROOT=%ROOT:~0,-1%"
powershell -NoProfile -Command "$exe = Join-Path $env:ROOT 'dist_suite\NaviaGoldenRoseSuite.exe'; $ico = Join-Path $env:ROOT 'dist_suite\navia_suite.ico'; $wd = Join-Path $env:ROOT 'dist_suite'; $ws = New-Object -ComObject WScript.Shell; foreach ($lnk in @((Join-Path ([Environment]::GetFolderPath('Desktop')) 'Navia Golden Rose Suite.lnk'), (Join-Path ([Environment]::GetFolderPath('Programs')) 'Navia Golden Rose Suite.lnk'))) { $sc = $ws.CreateShortcut($lnk); $sc.TargetPath = $exe; $sc.WorkingDirectory = $wd; $sc.Description = 'Navia Golden Rose All-in-One Desktop Suite'; $sc.IconLocation = $ico + ',0'; $sc.Save(); Write-Host ('Created: ' + $lnk) -ForegroundColor Green }; Write-Host ''; Write-Host 'Done! You can now open Navia Golden Rose Suite from your Desktop or Start Menu!' -ForegroundColor Yellow"
pause
