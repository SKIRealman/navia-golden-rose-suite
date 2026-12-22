# Navia Golden Rose — All-in-One Windows 11 Desktop Suite

A unified Windows 11 **Navia (Genshin Impact — Spina di Rosula / Golden Rose)** desktop transformation suite controlled from **one launcher with side-by-side Start & Stop/Restore buttons**.

![Navia Golden Rose Theme Preview](navia-taskbar-theme/assets/navia_golden_rose_preview.png)

## Features

1. **Navia Gunbrella Animated Chibi Cursor (`navia-gunbrella-cursor/`)**
   - Physics-driven swinging Navia chibi hanging onto her Gunbrella with click shot-sparkle effects.
   - Optional 1-click **UI Access** installation (`Install UIAccess`) so the animated cursor renders cleanly **above** the Windows Taskbar, Taskbar Tab Previews, and Start Menu — and automatically restores the native Windows arrow cursor whenever a UAC Admin prompt pops up.
2. **Seamless 60fps Live Wallpaper (`wallpaper/navia_live.mp4` + `suite/LiveWallpaperEngine.cs`)**
   - Custom-cut, zero-stutter 1080p60 seamless loop (*Roses and Muskets*, 21.50s exact-overlap dual-video handoff with adaptive phase lock and self-healing watchdog).
   - Runs natively borderless behind desktop icons via **Lively Wallpaper** (with `--pause-event true` clean pause/resume on fullscreen apps) and includes a built-in borderless dual-deck WPF fallback if Lively isn't installed.
3. **Golden Rose Windows 11 Accents (`navia-taskbar-theme/`)**
   - Warm champagne-gold & velvet-bronze Windows accent colors with automatic first-run backup and 1-click full restore.
4. **Windhawk Golden Rose Shell Themes (`navia-taskbar-theme/`)**
   - Automatically configures, enables, and toggles all 3 Windhawk mods together:
     - **Windows 11 Taskbar Styler** — Golden Rose velvet taskbar, Blooming Golden Rose Start logo, hidden tray icons (`^`) overflow box, and non-click-blocking right-click menus.
     - **Windows 11 Start Menu Styler** — Golden Rose Start Menu + `Win+X` context menu.
     - **Windows 11 Notification Center Styler** — Quick Settings, Calendar, Notifications, and Taskbar App Right-Click Jump Lists.

---

## Quick Start (Ready-to-Run Download)

No compiler required — download **`Navia-Golden-Rose-Suite-Shareable.zip`** from the **[Latest Release](https://github.com/SKIRealman/navia-golden-rose-suite/releases/latest)**:

1. Extract the `.zip` folder anywhere permanent (e.g. `Documents\Navia Golden Rose Suite`).
2. *(First time only)* Double-click **`Install Requirements (First Time).bat`** to install `.NET 8 Desktop Runtime`, **Windhawk**, and **Lively Wallpaper** via `winget`.
3. Open **Windhawk -> Explore** and install these 3 free mods:
   - `Windows 11 Taskbar Styler`
   - `Windows 11 Start Menu Styler`
   - `Windows 11 Notification Center Styler`
4. Double-click **`Navia Golden Rose Suite.bat`** (or run **`Create Desktop App Shortcut.bat`** for a Desktop & Start Menu icon).
5. Click **`✦ START ALL ✦`** to activate everything together, and **`■ STOP & RESTORE ALL`** anytime to restore your original Windows cursor, wallpaper, colors, and shell theme.

---

## Build From Source

Requires **Windows 11** and the **[.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)**:

```powershell
# 1. Build Navia Gunbrella Cursor (normal + UIAccess manifest builds)
dotnet build navia-gunbrella-cursor/src/NaviaGunbrellaCursor.csproj -c Release -o navia-gunbrella-cursor/dist
dotnet build navia-gunbrella-cursor/src/NaviaGunbrellaCursor.csproj -c Release -p:EnableUIAccess=true -o navia-gunbrella-cursor/dist_uiaccess

# 2. Build the Unified Navia Golden Rose Suite Launcher
dotnet build suite/NaviaGoldenRoseSuite.csproj -c Release -o dist_suite

# 3. Launch
.\Navia Golden Rose Suite.bat
```

*(Optional)* To regenerate the Golden Rose taskbar/Start PNG assets procedurally:
```powershell
dotnet run --project tools/NaviaThemeAssetBuilder/NaviaThemeAssetBuilder.csproj -c Release
```

---

## Emergency Shortcuts

- **`Ctrl + Alt + Shift + X`** — exit Navia Gunbrella Cursor and immediately restore the default Windows cursor.
- **`navia-gunbrella-cursor/Stop Navia Cursor.bat`** / **`Restore Default Windows Cursor.bat`** — emergency cursor restore helpers.

---

*Fan-made Windows 11 desktop customization inspired by Navia (Genshin Impact / HoYoverse). Not affiliated with HoYoverse.*
