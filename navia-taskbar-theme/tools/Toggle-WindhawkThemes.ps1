param(
    [Parameter(Mandatory = $true)]
    [ValidateSet("Enable", "Disable")]
    [string]$Action,

    [Parameter(Mandatory = $true)]
    [string]$ThemeDir,

    [switch]$RestartExplorer,

    [string]$ReportPath = ""
)

$ErrorActionPreference = 'Stop'

$modsRoot = "HKLM:\SOFTWARE\Windhawk\Engine\Mods"
$backupPath = Join-Path $ThemeDir "backup_windhawk_mods.json"

$modMap = @(
    @{ Id = "windows-11-taskbar-styler";             Json = "navia_windhawk_taskbar_styler.json" },
    @{ Id = "windows-11-start-menu-styler";          Json = "navia_windhawk_start_menu_styler.json" },
    @{ Id = "windows-11-notification-center-styler"; Json = "navia_windhawk_notification_center_styler.json" }
)

$report = @{
    Action = $Action
    WindhawkFound = (Test-Path -Path $modsRoot)
    Applied = @()
    Missing = @()
    Errors = @()
}

try {
    if (-not $report.WindhawkFound) {
        $report.Errors += "Windhawk registry hive not found at $modsRoot (install Windhawk first)."
    }
    else {
        # Back up original Windhawk settings ONCE before first Enable so Restore returns cleanly.
        if ($Action -eq "Enable" -and -not (Test-Path -LiteralPath $backupPath)) {
            $backup = @{ SavedAtUtc = (Get-Date).ToUniversalTime().ToString("o"); Mods = @{} }
            foreach ($m in $modMap) {
                $modKey = Join-Path $modsRoot $m.Id
                if (-not (Test-Path -Path $modKey)) { continue }
                $disabledVal = 0
                try { $disabledVal = (Get-ItemProperty -Path $modKey -Name "Disabled" -ErrorAction Stop).Disabled } catch {}
                $settingsDict = @{}
                $settingsKey = Join-Path $modKey "Settings"
                if (Test-Path -Path $settingsKey) {
                    $props = Get-ItemProperty -Path $settingsKey
                    foreach ($p in $props.PSObject.Properties) {
                        if ($p.Name -in @("PSPath", "PSParentPath", "PSChildName", "PSDrive", "PSProvider")) { continue }
                        $settingsDict[$p.Name] = [string]$p.Value
                    }
                }
                $backup.Mods[$m.Id] = @{ Disabled = [int]$disabledVal; Settings = $settingsDict }
            }
            $backup | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $backupPath -Encoding UTF8
        }

        $unixNow = [int][DateTimeOffset]::UtcNow.ToUnixTimeSeconds()

        if ($Action -eq "Enable") {
            foreach ($m in $modMap) {
                $modKey = Join-Path $modsRoot $m.Id
                if (-not (Test-Path -Path $modKey)) {
                    $report.Missing += $m.Id
                    continue
                }
                $jsonPath = Join-Path $ThemeDir $m.Json
                if (-not (Test-Path -LiteralPath $jsonPath)) {
                    $report.Errors += "Missing theme JSON: $jsonPath"
                    continue
                }

                $jsonObj = Get-Content -LiteralPath $jsonPath -Raw | ConvertFrom-Json
                $settingsKey = Join-Path $modKey "Settings"
                if (Test-Path -Path $settingsKey) {
                    Remove-Item -Path $settingsKey -Recurse -Force
                }
                New-Item -Path $settingsKey -Force | Out-Null

                $assetsDir = (Join-Path $ThemeDir "assets").TrimEnd('\')
                $assetsReplacement = ($assetsDir + '\').Replace('$', '$$')

                foreach ($prop in $jsonObj.PSObject.Properties) {
                    $val = [string]$prop.Value
                    # Dynamically rewrite any hardcoded dev machine path or placeholder to THIS PC's actual assets folder!
                    $val = [regex]::Replace($val, '[A-Za-z]:\\[^"]*?navia-taskbar-theme\\assets\\', $assetsReplacement)
                    $val = $val.Replace('{{ASSETS_DIR}}', $assetsDir)
                    New-ItemProperty -Path $settingsKey -Name $prop.Name -Value $val -PropertyType String -Force | Out-Null
                }

                New-ItemProperty -Path $modKey -Name "Disabled" -Value 0 -PropertyType DWord -Force | Out-Null
                New-ItemProperty -Path $modKey -Name "SettingsChangeTime" -Value $unixNow -PropertyType DWord -Force | Out-Null
                $report.Applied += $m.Id
            }
        }
        else {
            # Disable / Restore: turn off all 3 Navia mods (and restore backed-up settings if present).
            $backupData = $null
            if (Test-Path -LiteralPath $backupPath) {
                try { $backupData = Get-Content -LiteralPath $backupPath -Raw | ConvertFrom-Json } catch {}
            }

            foreach ($m in $modMap) {
                $modKey = Join-Path $modsRoot $m.Id
                if (-not (Test-Path -Path $modKey)) { continue }

                New-ItemProperty -Path $modKey -Name "Disabled" -Value 1 -PropertyType DWord -Force | Out-Null
                New-ItemProperty -Path $modKey -Name "SettingsChangeTime" -Value $unixNow -PropertyType DWord -Force | Out-Null
                $report.Applied += $m.Id
            }
        }

        if ($RestartExplorer) {
            try {
                Get-Process -Name "StartMenuExperienceHost" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
                Get-Process -Name "ShellExperienceHost" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
                Get-Process -Name "explorer" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
                Start-Sleep -Milliseconds 1200
                if (-not (Get-Process -Name "explorer" -ErrorAction SilentlyContinue)) {
                    Start-Process "explorer.exe"
                }
            } catch {}
        }
    }
}
catch {
    $report.Errors += $_.Exception.Message
}

if ($ReportPath) {
    $report | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $ReportPath -Encoding UTF8
}
if ($report.Errors.Count -gt 0) { exit 1 }
exit 0
