# Navia Gunbrella Cursor

A lightweight, click-through Windows desktop overlay inspired by **Your Screen Chibi** (#4 Hold & Drag / Dangle) and Navia's **Ceremonial Crystalshot**.

- **Canonical Gunbrella Pointer:** Matches Navia's real in-game gunbrella (flared brass muzzle + white scalloped lace cuff, tapered navy canopy, oval sapphire brooch, puffy two-tier golden ruffled collar, and straight ornate gold handle with pointed pommel finial), topped with a glowing **yellow shine star** marking the exact mouse click point (no duplicate OS cursor underneath).
- **Canonical Chibi Navia (6-Frame Multi-Leg Scramble):** Normal chibi proportions, asymmetric gloves (full black glove + bare fingers with fingerless lace gauntlet), straight-wrist two-hand grip right along the golden handle, `> <` panic face, and 6 articulated bent-knee multi-leg kicking frames with golden coat-tails flowing behind her legs.
- **Ceremonial Crystalshot Click Blast & High Swing Momentum:** Clicking fires a crisp golden shotgun cone burst (starburst muzzle flash, directional Geo rays, shockwave ring, crystal shards, golden canopy glow, and barrel recoil); brisk mouse movement sends Navia swinging with juicy carry-through pendulum momentum.

## Quick Start (Above Taskbar, Taskbar Tabs & Start Menu)

Windows 11 blocks unsigned desktop overlays from drawing in front of the Taskbar tab previews and Start Menu unless they use Microsoft's official **`uiAccess="true"`** accessibility layer (digitally signed and installed in `C:\Program Files\`).

1. **One-time setup:** Double-click **`Install Above Taskbar & Start.bat`** and approve the Administrator prompt.
   - Creates a local machine-trusted code-signing certificate (`CN=NaviaGunbrellaCursor Local UIAccess`), copies the UIAccess build to `C:\Program Files\NaviaGunbrellaCursor\`, signs it with SHA-256, creates a Desktop shortcut, and launches Navia immediately.
   - Afterwards, double-clicking **`Start Navia Cursor.bat`** or the Desktop shortcut launches her directly with **no UAC prompt** and renders her **in front of the Taskbar, Taskbar Tab Previews, and Start Menu**!
   - To completely remove the Program Files install and local certificate later, double-click **`Uninstall Above Taskbar & Start.bat`**.
2. **Portable mode (without installing):** Double-click `Start Navia Cursor.bat` without running the installer (runs from `dist\`; sits above normal windows, though Windows will draw Start Menu / taskbar tab previews in front).

## Controls & Tray Menu

Click the **`^` ("Show hidden icons")** arrow near the bottom-right clock on your Windows taskbar, then **right-click** the round **golden gunbrella icon** for:
- **Layer status indicator** — confirms whether `UI Access Active` (Above Taskbar & Start) is running.
- **Active (`Ctrl + Alt + Shift + N`)** — pause/resume (restores the default Windows cursor).
- **Hide Default Windows Cursor** — hides the OS arrow completely so the gunbrella's yellow shine star acts as your sole cursor (and automatically restores the visible Windows cursor whenever a UAC Admin prompt, Lock Screen, or `Ctrl+Alt+Del` Secure Desktop opens, then switches right back to Navia when you return).
- **Ceremonial Crystalshot Click Blast** — toggle the golden shotgun blast & recoil on click.
- **Size:** Small (75%), Normal (100%), Large (135%), Huge (175%).
- **Swing Physics:** Soft, Normal, Wild!
- **Start with Windows** — auto-start on login.
- **Restore Default Cursor Now** / **Exit (`Ctrl + Alt + Shift + X`)** — exits cleanly and restores standard Windows cursors.

## Quick Stop / Emergency Restore

- Press **`Ctrl + Alt + Shift + X`** anytime to exit cleanly, or **`Ctrl + Alt + Shift + N`** to pause.
- Or double-click `Stop Navia Cursor.bat` (or `Restore Default Windows Cursor.bat`) inside this folder.
