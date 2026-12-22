@echo off
setlocal
set "ROOT=%~dp0"
if "%ROOT:~-1%"=="\" set "ROOT=%ROOT:~0,-1%"
set "SCRIPT=%ROOT%\tools\Install-UIAccess.ps1"
set "SRC=%ROOT%\dist_uiaccess"
powershell -NoProfile -Command "$q = [char]34; $arg = '-NoProfile -ExecutionPolicy Bypass -File ' + $q + $env:SCRIPT + $q + ' -SourceDir ' + $q + $env:SRC + $q; Start-Process -FilePath 'powershell.exe' -ArgumentList $arg -Verb RunAs"
