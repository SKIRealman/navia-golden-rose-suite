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

function Read-RegValue($path, $name) {
    try {
        $item = Get-ItemProperty -Path $path -Name $name -ErrorAction Stop
        $val = $item.$name
        if ($val -is [byte[]]) {
            return @{ Exists = $true; Kind = "Binary"; Value = [Convert]::ToBase64String($val) }
        }
        return @{ Exists = $true; Kind = "DWord"; Value = [int64]$val }
    } catch {
        return @{ Exists = $false; Kind = "None"; Value = $null }
    }
}

try {
    Write-Host "==============================================================" -ForegroundColor Yellow
    Write-Host " Navia - Spina di Rosula Royal Dark (Windows Accent Applier)" -ForegroundColor Yellow
    Write-Host "==============================================================" -ForegroundColor Yellow
    Write-Host ""

    $persPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"
    $dwmPath  = "HKCU:\Software\Microsoft\Windows\DWM"
    $accPath  = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent"
    $backupPath = Join-Path $ThemeDir "backup_windows_colors.json"

    # 1. Back up the user's true original colors once so Restore always returns to their real defaults!
    if (-not (Test-Path -LiteralPath $backupPath)) {
        Write-Host "[1/3] Backing up your current Windows colors to backup_windows_colors.json..." -ForegroundColor Cyan
        $backup = @{
            SavedAtUtc = (Get-Date).ToUniversalTime().ToString("o")
            Personalize = @{
                AppsUseLightTheme   = Read-RegValue $persPath "AppsUseLightTheme"
                SystemUsesLightTheme = Read-RegValue $persPath "SystemUsesLightTheme"
                EnableTransparency  = Read-RegValue $persPath "EnableTransparency"
                ColorPrevalence     = Read-RegValue $persPath "ColorPrevalence"
            }
            DWM = @{
                AccentColor          = Read-RegValue $dwmPath "AccentColor"
                AccentColorInactive  = Read-RegValue $dwmPath "AccentColorInactive"
                ColorizationColor    = Read-RegValue $dwmPath "ColorizationColor"
                ColorizationAfterglow = Read-RegValue $dwmPath "ColorizationAfterglow"
                ColorPrevalence      = Read-RegValue $dwmPath "ColorPrevalence"
            }
            ExplorerAccent = @{
                AccentColorMenu = Read-RegValue $accPath "AccentColorMenu"
                StartColorMenu  = Read-RegValue $accPath "StartColorMenu"
                AccentPalette   = Read-RegValue $accPath "AccentPalette"
            }
        }
        $backup | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $backupPath -Encoding UTF8
    } else {
        Write-Host "[1/3] Existing original backup found (kept intact): backup_windows_colors.json" -ForegroundColor Cyan
    }

    Write-Host "[2/3] Applying Navia Spina di Rosula Royal Dark accent colors..." -ForegroundColor Cyan
    foreach ($p in @($persPath, $dwmPath, $accPath)) {
        if (-not (Test-Path -Path $p)) { New-Item -Path $p -Force | Out-Null }
    }

    # Dark mode + Acrylic Transparency ON; keep taskbar dark navy-ready (Personalize\ColorPrevalence=0)
    New-ItemProperty -Path $persPath -Name "AppsUseLightTheme"    -Value 0 -PropertyType DWord -Force | Out-Null
    New-ItemProperty -Path $persPath -Name "SystemUsesLightTheme" -Value 0 -PropertyType DWord -Force | Out-Null
    New-ItemProperty -Path $persPath -Name "EnableTransparency"   -Value 1 -PropertyType DWord -Force | Out-Null
    New-ItemProperty -Path $persPath -Name "ColorPrevalence"      -Value 0 -PropertyType DWord -Force | Out-Null

    # Navia Champagne Gold (#D8A634) active accent + Midnight Fontaine Navy (#1B2236) inactive titlebar
    # Note: DWM AccentColor / Explorer AccentColorMenu use ABGR (0xAABBGGRR); ColorizationColor uses ARGB (0xAARRGGBB).
    $goldAbgr      = [BitConverter]::ToInt32([byte[]]@(0xD8, 0xA6, 0x34, 0xFF), 0)
    $navyInactAbgr = [BitConverter]::ToInt32([byte[]]@(0x1B, 0x22, 0x36, 0xFF), 0)
    $navyStartAbgr = [BitConverter]::ToInt32([byte[]]@(0x20, 0x27, 0x3D, 0xFF), 0)
    $goldColorArgb = [BitConverter]::ToInt32([byte[]]@(0x34, 0xA6, 0xD8, 0xC4), 0)

    New-ItemProperty -Path $dwmPath -Name "AccentColor"           -Value $goldAbgr      -PropertyType DWord -Force | Out-Null
    New-ItemProperty -Path $dwmPath -Name "AccentColorInactive"   -Value $navyInactAbgr -PropertyType DWord -Force | Out-Null
    New-ItemProperty -Path $dwmPath -Name "ColorizationColor"     -Value $goldColorArgb -PropertyType DWord -Force | Out-Null
    New-ItemProperty -Path $dwmPath -Name "ColorizationAfterglow" -Value $goldColorArgb -PropertyType DWord -Force | Out-Null
    New-ItemProperty -Path $dwmPath -Name "ColorPrevalence"       -Value 1              -PropertyType DWord -Force | Out-Null

    # 8-stop Champagne-Gold -> Royal Bronze AccentPalette (32 bytes = 8 RGBA entries)
    [byte[]]$palette = @(
        0xFF, 0xF3, 0xC8, 0x00,
        0xF8, 0xDE, 0x8B, 0x00,
        0xEB, 0xC5, 0x58, 0x00,
        0xD8, 0xA6, 0x34, 0x00,
        0xB4, 0x84, 0x22, 0x00,
        0x8D, 0x64, 0x18, 0x00,
        0x63, 0x45, 0x10, 0x00,
        0x46, 0x30, 0x0C, 0x00
    )
    New-ItemProperty -Path $accPath -Name "AccentColorMenu" -Value $goldAbgr      -PropertyType DWord  -Force | Out-Null
    New-ItemProperty -Path $accPath -Name "StartColorMenu"  -Value $navyStartAbgr -PropertyType DWord  -Force | Out-Null
    New-ItemProperty -Path $accPath -Name "AccentPalette"   -Value $palette       -PropertyType Binary -Force | Out-Null

    Write-Host "[3/3] Refreshing Windows Shell & Explorer so Navia's gold accent appears immediately..." -ForegroundColor Cyan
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
    Write-Host "SUCCESS! Navia Champagne-Gold & Midnight-Navy Windows accents applied!" -ForegroundColor Green
    Write-Host "Next: Run 'Copy Windhawk Navia Theme to Clipboard.bat' and paste into" -ForegroundColor Yellow
    Write-Host "      Windhawk -> Windows 11 Taskbar Styler -> Advanced -> Mod settings!" -ForegroundColor Yellow
    Write-Host "(You can revert anytime with 'Restore Original Windows Colors.bat'.)" -ForegroundColor Gray
    Write-Host ""
    Read-Host "Press Enter to close this window"
}
catch {
    Write-Host ""
    Write-Host "FAILED: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host ""
    Read-Host "Press Enter to close this window"
    exit 1
}
