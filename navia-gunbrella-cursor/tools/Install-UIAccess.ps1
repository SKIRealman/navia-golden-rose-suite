param(
    [Parameter(Mandatory = $true)]
    [string]$SourceDir
)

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
    Write-Host " Navia Gunbrella Cursor - Above Taskbar & Start Installer" -ForegroundColor Yellow
    Write-Host "==========================================================" -ForegroundColor Yellow
    Write-Host ""

    if (-not (Test-IsAdmin)) {
        throw "This installer must be run as Administrator (accept the UAC prompt)."
    }

    $SourceDir = (Resolve-Path -LiteralPath $SourceDir).Path
    $srcExe = Join-Path $SourceDir "NaviaGunbrellaCursor.exe"
    if (-not (Test-Path -LiteralPath $srcExe)) {
        throw "Missing UIAccess build executable at: $srcExe"
    }

    $installDir = Join-Path $env:ProgramFiles "NaviaGunbrellaCursor"
    $certSubject = "CN=NaviaGunbrellaCursor Local UIAccess"

    Write-Host "[1/6] Stopping any running Navia Gunbrella Cursor instance..." -ForegroundColor Cyan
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

    Write-Host "[2/6] Preparing local code-signing certificate for Windows UIAccess..." -ForegroundColor Cyan
    $now = Get-Date
    $cert = Get-ChildItem -Path "Cert:\LocalMachine\My" -CodeSigningCert |
        Where-Object { $_.Subject -eq $certSubject -and $_.HasPrivateKey -and $_.NotAfter -gt $now.AddDays(30) } |
        Sort-Object NotAfter -Descending |
        Select-Object -First 1

    if (-not $cert) {
        $cert = New-SelfSignedCertificate `
            -Type CodeSigningCert `
            -Subject $certSubject `
            -FriendlyName "Navia Gunbrella Cursor Local UIAccess" `
            -KeyUsage DigitalSignature `
            -HashAlgorithm SHA256 `
            -KeyAlgorithm RSA `
            -KeyLength 2048 `
            -CertStoreLocation "Cert:\LocalMachine\My" `
            -NotAfter $now.AddYears(10)
        Write-Host "      Created local certificate (Thumbprint: $($cert.Thumbprint))"
    } else {
        Write-Host "      Reusing existing local certificate (Thumbprint: $($cert.Thumbprint))"
    }

    Write-Host "[3/6] Trusting local certificate in LocalMachine\Root & TrustedPublisher..." -ForegroundColor Cyan
    $tempCer = Join-Path $env:TEMP ("navia_uiaccess_" + [Guid]::NewGuid().ToString("N") + ".cer")
    try {
        Export-Certificate -Cert $cert -FilePath $tempCer -Force | Out-Null
        foreach ($storePath in @("Cert:\LocalMachine\Root", "Cert:\LocalMachine\TrustedPublisher")) {
            $existing = Get-ChildItem -Path $storePath | Where-Object { $_.Thumbprint -eq $cert.Thumbprint } | Select-Object -First 1
            if (-not $existing) {
                Import-Certificate -FilePath $tempCer -CertStoreLocation $storePath | Out-Null
            }
        }
    } finally {
        if (Test-Path -LiteralPath $tempCer) {
            Remove-Item -LiteralPath $tempCer -Force -ErrorAction SilentlyContinue
        }
    }

    Write-Host "[4/6] Installing files to $installDir ..." -ForegroundColor Cyan
    if (Test-Path -LiteralPath $installDir) {
        Remove-Item -LiteralPath $installDir -Recurse -Force
    }
    New-Item -ItemType Directory -Path $installDir -Force | Out-Null
    Copy-Item -Path (Join-Path $SourceDir "*") -Destination $installDir -Recurse -Force

    Write-Host "[5/6] Digitally signing executable for Windows UIAccess..." -ForegroundColor Cyan
    $installedExe = Join-Path $installDir "NaviaGunbrellaCursor.exe"
    $installedDll = Join-Path $installDir "NaviaGunbrellaCursor.dll"

    $sigExe = Set-AuthenticodeSignature -FilePath $installedExe -Certificate $cert -HashAlgorithm SHA256
    if (Test-Path -LiteralPath $installedDll) {
        Set-AuthenticodeSignature -FilePath $installedDll -Certificate $cert -HashAlgorithm SHA256 | Out-Null
    }

    $verify = Get-AuthenticodeSignature -FilePath $installedExe
    if ($verify.Status -ne "Valid") {
        throw "Signature verification failed for $installedExe (Status=$($verify.Status), Message=$($verify.StatusMessage))"
    }
    Write-Host "      Signature verified: $($verify.Status)" -ForegroundColor Green

    # If Start with Windows was already enabled for the portable copy, point it to Program Files now.
    try {
        $runKeyPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
        $existingRun = (Get-ItemProperty -Path $runKeyPath -Name "NaviaGunbrellaCursor" -ErrorAction SilentlyContinue).NaviaGunbrellaCursor
        if ($existingRun) {
            Set-ItemProperty -Path $runKeyPath -Name "NaviaGunbrellaCursor" -Value "`"$installedExe`""
        }
    } catch {}

    # Create a convenient Desktop shortcut pointing to the signed Program Files executable.
    try {
        $desktopDir = [Environment]::GetFolderPath("Desktop")
        if ($desktopDir -and (Test-Path -LiteralPath $desktopDir)) {
            $lnkPath = Join-Path $desktopDir "Navia Gunbrella Cursor.lnk"
            $wsh = New-Object -ComObject WScript.Shell
            $sc = $wsh.CreateShortcut($lnkPath)
            $sc.TargetPath = $installedExe
            $sc.WorkingDirectory = $installDir
            $sc.Description = "Navia Gunbrella Cursor (Above Taskbar & Start)"
            $sc.Save()
        }
    } catch {
        Write-Warning "Could not create Desktop shortcut: $_"
    }

    Write-Host "[6/6] Launching Navia Gunbrella Cursor via Windows Shell (UI Access)..." -ForegroundColor Cyan
    # Launching via explorer.exe delegates to the normal user shell (ShellExecuteEx) so Windows
    # Appinfo grants TokenUIAccess=1 without elevating the app or showing future UAC prompts.
    Start-Process -FilePath "explorer.exe" -ArgumentList "`"$installedExe`""
    Start-Sleep -Milliseconds 1500

    $launched = Get-Process -Name "NaviaGunbrellaCursor" -ErrorAction SilentlyContinue | Select-Object -First 1
    Write-Host ""
    if ($launched) {
        Write-Host "SUCCESS! Navia Gunbrella Cursor is now running from Program Files with UI Access." -ForegroundColor Green
        Write-Host "She will now stay in front of the Taskbar, Taskbar Tab Previews, and Start Menu!" -ForegroundColor Green
    } else {
        Write-Host "Installed and signed successfully at:" -ForegroundColor Green
        Write-Host "  $installedExe" -ForegroundColor Green
        Write-Host "Double-click 'Start Navia Cursor.bat' or the Desktop shortcut to launch." -ForegroundColor Yellow
    }
    Write-Host ""
    Write-Host "Hotkeys: Ctrl+Alt+Shift+N (Pause) | Ctrl+Alt+Shift+X (Exit)" -ForegroundColor Gray
    Write-Host "To completely remove later, run 'Uninstall Above Taskbar & Start.bat'." -ForegroundColor Gray
    Write-Host ""
    Read-Host "Press Enter to close this window"
}
catch {
    Write-Host ""
    Write-Host "INSTALLATION FAILED: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host ""
    Read-Host "Press Enter to close this window"
    exit 1
}
