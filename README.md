<p align="center"><img src="assets/icon.svg" width="128" alt="HideVolumeOverlay icon"></p>

# HideVolumeOverlay

**Fixes the black screen / flicker in fullscreen or HDR games when you change the volume on Windows 11 and 10.**

Hides the Windows volume overlay (the volume OSD / volume flyout / volume popup that appears when you
press the volume keys) in a way that doesn't knock fullscreen apps out of HDR.

## The problem

If you play fullscreen games or watch HDR video on Windows, pressing a volume key can cause:

- the screen going **black for a second**, sometimes **blinking several times in a row**
- **HDR turning off** and back on, or a **colour/brightness shift** after changing volume or brightness
- **stutter or lag** while the volume bar is on screen, and sometimes the game crashing
- **Dolby Atmos / spatial audio re-initialising** along with the display mode switch

It happens because the volume overlay is an always-on-top window. When it appears over a fullscreen game, Windows has to
stop sending the game's frames straight to the display and blend them with the desktop first. In HDR, each switch
between those two modes is a visible black frame or a colour change.

The usual advice doesn't fully fix it:

- **Borderless windowed mode** helps in some games, but you lose true fullscreen, and borderless games that Windows
  presents directly (the default for "fullscreen optimizations") can still blink.
- **Turning off game notifications** doesn't affect the volume overlay.
- **Existing "hide volume OSD" tools** minimize the overlay, but Windows keeps showing, animating and hiding the
  minimized window over your game on every key press. The overlay disappears but the **black blinks stay**.

## What HideVolumeOverlay does

- Keeps the volume overlay minimized **and** gives it an empty window area, so there's nothing left over your game
  for Windows to blend in. Fullscreen HDR apps stay in HDR.
- Never takes focus from the foreground app.
- Re-applies itself automatically when Explorer restarts.
- No tray icon, no window, **no keyboard hook** (no input lag), no polling. It sleeps until Windows notifies it.
  About 3 MB of memory and 0% CPU.
- Single native `.exe`, no .NET runtime or installer needed.

Volume keys keep working normally. Only the overlay is hidden. On laptops the brightness overlay is hidden too,
and on Windows 11 the media controls inside the volume overlay as well.

## Usage

Download `HideVolumeOverlay.exe`, put it somewhere permanent, and **double-click it**. That's it.

It starts now and on every sign-in (per-user, no admin rights). It appears in
**Task Manager → Startup apps**. Double-click it again to uninstall.

You'll hear Windows' **Device Connect** sound on install and **Device Disconnect** on uninstall, from your current
sound scheme (silent if your scheme has none).

To move the exe: double-click it to uninstall, move it, then double-click it in the new location.

| Command | Effect |
|---|---|
| Action | Effect |
|---|---|
| Double-click `HideVolumeOverlay.exe` | **Not running:** install, which hides the overlay and starts with Windows. **Running:** uninstall, which stops, removes from startup and brings the overlay back. Pin it to Start/taskbar for a one-click switch |
| Double-click `Uninstall.cmd` | Uninstall, whether it's running or not |
| `-install` | Install and start; never uninstalls (for scripts) |
| `-uninstall` | Same as `Uninstall.cmd` |

The only thing it writes is its startup entry under `HKCU\...\CurrentVersion\Run`. Uninstalling leaves nothing behind
except the exe, which you can then delete.

## Compatibility

- Tested: Windows 11 23H2 (with StartAllBack), fullscreen HDR games.
- Windows 10: supported (classic overlay window), not yet re-tested.
- Windows 11 24H2 and later: should work but is not yet confirmed. If the overlay still shows, please open an issue
  with your Windows build.

## How it works (technical)

- **Finding the overlay (Win11):** a `XamlExplorerHostIslandWindow` owned by Explorer with an empty title and extended
  style `NOACTIVATE | TOPMOST | TOOLWINDOW`, not `LAYERED`/`TRANSPARENT`. It has no child windows while hidden and
  lives in a system z-order band, so `EnumWindows` doesn't list it; `FindWindowEx` does. Explorer also creates
  short-lived look-alike island windows; the style check excludes them.
- **Finding the overlay (Win10):** `NativeHWNDHost` with a `DirectUIHWND` child.
- **Hiding:** `SetWindowRgn` with an empty region, then `ShowWindow(SW_SHOWMINNOACTIVE)` (no focus change).
  Minimizing alone isn't enough, because Explorer keeps the minimized window at its on-screen position and
  shows, animates and hides it on each key press. That's what causes the repeated black blinks in HDR.
- **First-time creation:** Explorer creates the overlay on the first volume change after it starts. If it doesn't
  exist yet, the app sends Mute twice (mute state and volume level end up unchanged). It skips this while a
  fullscreen app is running.
- **Safety net:** an out-of-process WinEvent hook scoped to Explorer re-hides the overlay if it's ever shown
  un-minimized. No DLL injection.
- **Explorer restarts** are detected through the `TaskbarCreated` broadcast.
- **Install/uninstall switch:** a single-instance mutex tells a launch whether a copy is already running. If one is,
  the new launch removes the startup entry, posts an exit message to the running copy's hidden window and quits.
  The running copy restores the overlay as it exits.

## Build

Requires the .NET 10 SDK:

```
dotnet publish src/HideVolumeOverlay.csproj -c Release
```

Output: `src/bin/Release/net10.0-windows/win-x64/publish/HideVolumeOverlay.exe`, a NativeAOT single native exe.

## Credits

The basic technique of finding Explorer's volume overlay window and minimizing it comes from
[HideVolumeOSD](https://github.com/UnlimitedStack/HideVolumeOSD) by Marcus Venturi. Thanks also to its contributors
and forks: gpkgpk (Windows 11 support), Azurac (the Mute-key trick) and TheCakeIsNaOH.
HideVolumeOverlay is a separate implementation written from scratch with a different approach to the HDR problem.

## License

[MIT](LICENSE)
