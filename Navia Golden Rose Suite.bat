@echo off
setlocal
set "ROOT=%~dp0"
if exist "%ROOT%dist_suite_update\NaviaGoldenRoseSuite.exe" (
    taskkill /IM NaviaGoldenRoseSuite.exe >nul 2>&1
    timeout /t 1 /nobreak >nul 2>&1
    taskkill /F /IM NaviaGoldenRoseSuite.exe >nul 2>&1
    xcopy /E /Y /Q "%ROOT%dist_suite_update\*" "%ROOT%dist_suite\" >nul 2>&1
    if not errorlevel 1 (
        rmdir /S /Q "%ROOT%dist_suite_update" >nul 2>&1
    )
)
start "" "%ROOT%dist_suite\NaviaGoldenRoseSuite.exe"
