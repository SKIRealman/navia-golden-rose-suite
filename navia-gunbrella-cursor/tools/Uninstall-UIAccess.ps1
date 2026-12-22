$ErrorActionPreference = 'Stop'

function Test-IsAdmin {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($id)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Restore-SystemCursors {
    Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class NaviaCursorReset {
    [DllImport("user32.dll")]
    public static extern bool SystemParametersInfo(uint a, uint b, IntPtr c, uint d);
}
"@ -ErrorAction SilentlyContinue
    [NaviaCursorReset]::SystemParametersInfo(0x0057, 0, [IntPtr]::Zero, 2) | Out-Null
}

try {
    Write-Host "==========================================================" -ForegroundColor Yellow
    Write-Host " Navia Gunbrella Cursor - UIAccess Uninstaller" -ForegroundColor Yellow
    Write-Host "==========================================================" -ForegroundColor Yellow
    Write-Host ""

    if (-not (Test-IsAdmin)) {
        throw "This uninstaller must be run as Administrator (accept the UAC prompt)."
    }

    $installDir = Join-Path $env:ProgramFiles "NaviaGunbrellaCursor"
    $certSubject = "CN=NaviaGunbrellaCursor Local UIAccess"

    Write-Host "[1/4] Stopping Navia Gunbrella Cursor and restoring Windows cursors..." -ForegroundColor Cyan
    $running = Get-Process -Name "NaviaGunbrellaCursor" -ErrorAction SilentlyContinue
    if ($running) {
        foreach ($p in $running) {
            try { $p.CloseMainWindow() | Out-Null } catch {}
        }
        Start-Sleep -Milliseconds 600
        Get-Process -Name "NaviaGunbrellaCursor" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
        Start-Sleep -Milliseconds 300
    }
    Restore-SystemCursors

    Write-Host "[2/4] Removing Program Files folder and Desktop shortcut..." -ForegroundColor Cyan
    if (Test-Path -LiteralPath $installDir) {
        Remove-Item -LiteralPath $installDir -Recurse -Force
    }
    try {
        $desktopDir = [Environment]::GetFolderPath("Desktop")
        $lnkPath = Join-Path $desktopDir "Navia Gunbrella Cursor.lnk"
        if (Test-Path -LiteralPath $lnkPath) {
            Remove-Item -LiteralPath $lnkPath -Force
        }
    } catch {}

    Write-Host "[3/4] Cleaning startup entry (if pointing to Program Files)..." -ForegroundColor Cyan
    try {
        $runKeyPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
        $existingRun = (Get-ItemProperty -Path $runKeyPath -Name "NaviaGunbrellaCursor" -ErrorAction SilentlyContinue).NaviaGunbrellaCursor
        if ($existingRun -and $existingRun -like "*Program Files*NaviaGunbrellaCursor*") {
            Remove-ItemProperty -Path $runKeyPath -Name "NaviaGunbrellaCursor" -ErrorAction SilentlyContinue
        }
    } catch {}

    Write-Host "[4/4] Removing local UIAccess code-signing certificate..." -ForegroundColor Cyan
    foreach ($storePath in @("Cert:\LocalMachine\TrustedPublisher", "Cert:\LocalMachine\Root", "Cert:\LocalMachine\My")) {
        $certs = Get-ChildItem -Path $storePath | Where-Object { $_.Subject -eq $certSubject }
        foreach ($c in $certs) {
            Remove-Item -LiteralPath $c.PSPath -Force -ErrorAction SilentlyContinue
        }
    }

    Write-Host ""
    Write-Host "UNINSTALL COMPLETE! Program Files copy and local certificate have been removed." -ForegroundColor Green
    Write-Host ""
    Read-Host "Press Enter to close this window"
}
catch {
    Write-Host ""
    Write-Host "UNINSTALL FAILED: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host ""
    Read-Host "Press Enter to close this window"
    exit 1
}
