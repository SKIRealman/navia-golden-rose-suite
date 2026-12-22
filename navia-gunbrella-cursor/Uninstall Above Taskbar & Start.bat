@echo off
setlocal
set "ROOT=%~dp0"
if "%ROOT:~-1%"=="\" set "ROOT=%ROOT:~0,-1%"
set "SCRIPT=%ROOT%\tools\Uninstall-UIAccess.ps1"
powershell -NoProfile -Command "$q = [char]34; $arg = '-NoProfile -ExecutionPolicy Bypass -File ' + $q + $env:SCRIPT + $q; Start-Process -FilePath 'powershell.exe' -ArgumentList $arg -Verb RunAs"
