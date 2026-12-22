param(
    [string]$ThemeDir = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = 'Stop'

function Notify-ThemeChanged {
    Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class NaviaThemeNotify {
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr SendMessageTimeout(
        IntPtr hWnd, uint Msg, UIntPtr wParam, string lParam,
        uint fuFlags, uint uTimeout, out UIntPtr lpdwResult);
}
"@ -ErrorAction SilentlyContinue

    $HWND_BROADCAST = [IntPtr]0xFFFF
    $WM_SETTINGCHANGE = 0x001A
    $SMTO_ABORTIFHUNG = 0x0002
    $res = [UIntPtr]::Zero
    [NaviaThemeNotify]::SendMessageTimeout($HWND_BROADCAST, $WM_SETTINGCHANGE, [UIntPtr]::Zero, "ImmersiveColorSet", $SMTO_ABORTIFHUNG, 2000, [ref]$res) | Out-Null
    [NaviaThemeNotify]::SendMessageTimeout($HWND_BROADCAST, $WM_SETTINGCHANGE, [UIntPtr]::Zero, "WindowsThemeElement", $SMTO_ABORTIFHUNG, 2000, [ref]$res) | Out-Null
}

function Restore-RegValue($path, $name, $entry) {
    if (-not $entry) { return }
    if (-not $entry.Exists) {
        Remove-ItemProperty -Path $path -Name $name -ErrorAction SilentlyContinue
        return
    }
    if (-not (Test-Path -Path $path)) { New-Item -Path $path -Force | Out-Null }
    if ($entry.Kind -eq "Binary") {
        $bytes = [Convert]::FromBase64String([string]$entry.Value)
        New-ItemProperty -Path $path -Name $name -Value $bytes -PropertyType Binary -Force | Out-Null
    } else {
        $v = [int64]$entry.Value
        $dw = [BitConverter]::ToInt32([BitConverter]::GetBytes([uint32]($v -band 0xFFFFFFFFL)), 0)
        New-ItemProperty -Path $path -Name $name -Value $dw -PropertyType DWord -Force | Out-Null
    }
}

try {
    Write-Host "==============================================================" -ForegroundColor Yellow
    Write-Host " Navia Theme - Restore Original Windows Accent Colors" -ForegroundColor Yellow
    Write-Host "==============================================================" -ForegroundColor Yellow
    Write-Host ""

    $backupPath = Join-Path $ThemeDir "backup_windows_colors.json"
    if (-not (Test-Path -LiteralPath $backupPath)) {
        throw "No backup_windows_colors.json found in $ThemeDir (nothing to restore)."
    }

    $backup = Get-Content -LiteralPath $backupPath -Raw | ConvertFrom-Json
    $persPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"
    $dwmPath  = "HKCU:\Software\Microsoft\Windows\DWM"
    $accPath  = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent"

    Write-Host "[1/2] Restoring your original Windows colors..." -ForegroundColor Cyan
    foreach ($prop in $backup.Personalize.PSObject.Properties) {
        Restore-RegValue $persPath $prop.Name $prop.Value
    }
    foreach ($prop in $backup.DWM.PSObject.Properties) {
        Restore-RegValue $dwmPath $prop.Name $prop.Value
    }
    foreach ($prop in $backup.ExplorerAccent.PSObject.Properties) {
        Restore-RegValue $accPath $prop.Name $prop.Value
    }

    Write-Host "[2/2] Refreshing Windows Shell & Explorer to restore original colors immediately..." -ForegroundColor Cyan
    Notify-ThemeChanged
    try {
        Get-Process -Name "StartMenuExperienceHost" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
        Get-Process -Name "explorer" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
        Start-Sleep -Milliseconds 1200
        if (-not (Get-Process -Name "explorer" -ErrorAction SilentlyContinue)) {
            Start-Process "explorer.exe"
        }
    } catch {}
    Notify-ThemeChanged

    Write-Host ""
    Write-Host "RESTORED! Your original Windows colors are back." -ForegroundColor Green
    Write-Host "(To also remove the Windhawk taskbar style, toggle off 'Windows 11 Taskbar Styler' in Windhawk.)" -ForegroundColor Gray
    Write-Host ""
    Read-Host "Press Enter to close this window"
}
catch {
    Write-Host ""
    Write-Host "RESTORE FAILED: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host ""
    Read-Host "Press Enter to close this window"
    exit 1
}
