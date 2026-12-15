# Deskmark

Save the arrangement of your open windows and switch back to it with one shortcut. Deskmark runs locally on 64-bit Windows 10 or 11 with .NET Framework 4.8. The executable is standalone.

**Building from source**

Download or clone this repository, open PowerShell in its folder and run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`. Open the resulting **Deskmark.exe**. This repository contains the source and a preview made with sample windows. Personal layouts and compiled binaries are excluded.

## Current shortcuts

| Shortcut | Action | Where it works |
| --- | --- | --- |
| Ctrl+Alt+1 through 9 | Restore the assigned layout | Anywhere while Deskmark is running |
| Ctrl+S | Save a new layout | Deskmark |
| Ctrl+Z | Undo the last restore or window move | Deskmark |
| F5 | Refresh the open windows | Deskmark |

See the [feature and shortcut proposals](ROADMAP.md) for ideas under consideration.

## Quick launch

Click **YouTube** or **Discord** in the sidebar or the tray menu. By default, both open on the leftmost monitor. YouTube uses the upper part and Discord uses the lower part. The windows overlap, and the last button you click brings its window to the front. Neither window is pinned above other apps.

Click the **gear beside Quick launch** to change the monitor and preview five arrangements. Choose **Overlap**, **Stacked**, **Side by side**, **Maximized** or **Centered**. The next click on each app applies the new arrangement.

Quick launch uses a separate YouTube window in Chrome or Edge and the installed Discord desktop app. When a dedicated window is already open, Deskmark reuses it. A regular browser window containing an active YouTube tab can still be part of a saved layout. Restoring a missing video window opens the YouTube home page. It does not know the video's URL or playback position.

## Change how windows overlap

Windows are listed front to back for each monitor. In **Current desktop**, click **↑** to bring a window to the front or **↓** to send it behind other windows. Click **…** in its row to change monitor, position and order. The positions include upper and lower overlap, halves, centered and maximized. Clicking a window on the map brings it to the front. Right-click it for placement options. Use the list when a window is completely covered.

In a saved layout, these controls edit the saved arrangement. Click **Restore layout** to put the windows in those positions. Undo reverses desktop placement, not edits to a saved layout, and leaves newly opened apps running.

## First layout

1. Open **Deskmark.exe**. Arrange the other apps as you want them, then return to **Current desktop**. Press **F5** to refresh the preview.
2. Leave **All monitors** selected or click a monitor in the map. Uncheck windows you want Deskmark to leave alone.
3. Click **Save layout** and give it a name like *Work*. Repeat for another setup, such as *Editing*.
4. Switch with the **Ctrl+Alt+number** shown under a layout, or right-click the Deskmark tray icon and choose a layout. In the main window, selecting a saved name previews it. Press **Restore layout** to apply it.

![Example of the Deskmark layout switcher with sample windows](docs/preview.png)

**Undo restore** in the app or tray reverses the last restore during this session. **Ctrl+Z** does the same while the app has focus. For a partial restore, select a monitor or uncheck windows in the saved view before clicking **Restore selected**.

Use the **…** menu beside Restore to rename, replace, or delete a layout. Updating takes all currently open windows on its saved monitors. To change which windows are included individually, save a new layout from **Current desktop**.

## Wake and reconnect

Auto-restore starts enabled. Each connected monitor combination has a separate preference. Saving a layout or applying a whole layout sets it as the preference for that setup. The sidebar marks it with a green dot. Previewing layouts and restoring part of a layout leave that preference alone.

Deskmark waits about six seconds for the monitors to settle after Windows reports a wake or display change. It looks for the last layout used with that monitor combination. Unknown combinations leave your windows alone. Pause this behavior with **Auto-restore** in the sidebar.

**X** hides Deskmark in the notification area. Click the tray icon to reopen the window, or right-click it and choose **Exit Deskmark** to stop the app, recovery and global shortcuts. **Settings** lets you disable shortcuts or opt into launching in the tray at sign-in. Sign-in startup is off by default. If enabled, it checks the monitor setup after launch.

## What gets restored

- Open windows on the current Windows desktop, including their monitor, size, position and normal, maximized or minimized state. The map omits minimized windows, which remain in the list.
- Deskmark saves the order of overlapping windows. Apps that enforce always-on-top or block changes may keep their own order.
- Deskmark matches by window identity, title and app. It treats YouTube windows separately from other browser windows. Multiple indistinguishable video windows are matched by monitor and then by order. A title change can make individual videos hard to tell apart.
- **Settings → Open missing YouTube and Discord on restore** is on by default, including automatic recovery. Turn it off to move only open windows. The quick launch buttons still open apps. Other closed programs, documents and browser tabs are skipped. Windows display settings, virtual desktops and Snap groups are left alone.
- When a screen moves or changes resolution, Deskmark translates the layout into its available work area. Missing monitors are skipped. A different dock or port can give a monitor a new identity. Save a layout for that combination if necessary.
- Windows running with elevated privileges, exclusive full-screen apps and apps that enforce their own dimensions may resist a move. Check the status line for unmatched or unconfirmed windows. If an app was still loading, restore again when it is ready.
- Up to nine layouts have global shortcuts. If another program owns a shortcut, use the tray menu. Removing a layout frees its number for the next new layout.

## Local data

Layout names, monitor identities, positions, process information and **window titles** are saved in plain text in `%LocalAppData%\Deskmark\layouts.json`. The previous save is kept as `layouts.json.bak`. No screenshots of your desktop are saved. To remove Deskmark, turn off sign-in startup if enabled, exit from the tray and delete the executable. Delete the local data folder only if you also want to discard your saved layouts and backup.

## Build and verify

Exit the running copy from the tray before rebuilding. From PowerShell in the source folder, run one of the following commands.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -DesktopTest
```

The script uses the .NET Framework compiler included with Windows. It builds `Deskmark.exe` in this folder without downloading packages. **-Test** exercises matching, persistence, monitor projection, recovery timing and the WPF interface. **-DesktopTest** also moves a temporary test window across the connected displays, sends simulated wake and display-change notifications, and checks restore and undo in the tray. It does not put the computer to sleep or unplug displays.
