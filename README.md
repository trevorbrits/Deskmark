# Deskmark

Save the arrangement of your open windows and switch back to it with one shortcut. Deskmark runs locally on 64-bit Windows 10 or 11 with .NET Framework 4.8. The executable is standalone.

**[Download Deskmark 1.6 for Windows x64 (.exe)](https://github.com/trevorbrits/Deskmark/raw/refs/heads/main/downloads/Deskmark.exe)** · [Optional Stream Deck plugin](https://github.com/trevorbrits/Deskmark/raw/refs/heads/main/downloads/io.github.trevorbrits.deskmark.streamDeckPlugin) · [SHA-256 checksums](downloads/SHA256SUMS.txt)

Save **Deskmark.exe** where you want to keep it and open it. No installer is required. The executable is unsigned, so Windows may show an unknown publisher warning. To update, choose **Exit Deskmark** from the tray, replace the executable and reopen it. Your saved layouts and settings stay in your Windows profile.

Version 1.6 lets you choose installed Steam games in **Gaming mode → Add game → Steam library**. You can also [build Deskmark from source](#build-and-verify).

## Current shortcuts

| Shortcut | Action | Where it works |
| --- | --- | --- |
| Ctrl+Alt+1 through 9 by default, or a custom shortcut | Restore the assigned layout | Anywhere while Deskmark is running |
| Ctrl+S | Save a new layout | Deskmark |
| Ctrl+Z | Undo the last restore or window move | Deskmark |
| F5 | Refresh the open windows | Deskmark |

### Change a layout shortcut

1. Click the keys under a layout name, or select the layout and click **Shortcut** beside **Restore layout**.
2. Press the new combination. If another app intercepts it, choose Ctrl, Alt and Shift with the checkboxes and pick a key from the list. Include Ctrl or Alt for letters, numbers and navigation keys. Function keys can also work on their own. Windows reserves F12.
3. Click **Save shortcut**. To remove a shortcut, choose **Clear** and save. **Cancel** leaves the current assignment unchanged.

**In use** means Windows reports that the combination is already registered. Deskmark identifies conflicts with its other layouts by name. Windows does not tell Deskmark which external app registered a shortcut. Choose another combination or free it in the other app, then click **Retry** and save. If replacing a shortcut fails, the prior assignment stays in place.

New layouts take the first unused numbered slot. You can assign a custom shortcut to any layout, even after all nine default slots are filled. Turning off **Settings → Enable global layout shortcuts** releases all keys without forgetting your choices.

See the [feature and shortcut proposals](ROADMAP.md) for ideas under consideration.

## Color themes and dark mode

Click the **moon** beside Settings for dark mode or the **sun** to switch back to light mode. This saves your preference immediately and keeps your chosen color.

Open **Settings** to preview **Lilac**, **Sky**, **Mint**, **Rose** or **Honey** in either mode. Click **Done** to keep both choices across restarts. **Cancel**, Esc and closing the window discard the preview. Existing installations keep their color and start in light mode. Monitor badges keep their individual colors across themes.

![Deskmark in Sky dark mode with sample windows](docs/dark.png)

## Quick launch

### Add your own desktop apps

1. Click **+** beside **Quick launch**. Pick a running app, browse to its program file or paste a full path to a local **.exe**.
2. Choose a display name, monitor and position. For an overlapping pair, give one app **Upper overlap** and the other **Lower overlap** on the same screen. Click **Add app**.
3. Click the app in the sidebar or right-click Deskmark in the tray and select its name. Use **…** beside the app to edit its settings or remove its button. Removing a button leaves the program installed.

Deskmark defaults to centering the window on the leftmost monitor. It reuses the frontmost window with the matching executable path. Clear **Reuse an open window when possible** to request a new one. The application decides whether it can open another window. If a specific monitor is disconnected, reconnect it or edit the entry.

Choose **Open without moving** in the monitor list to leave placement to the application. This works well for programs that launch a different executable or have no main window. To place a window created by a separate launcher, try adding the running app instead. Only the executable path is used. Shortcut arguments, scripts and web addresses are unsupported.

Custom apps launch only when you click them. Saving a layout or waking the computer won't start them.

### YouTube and Discord

Click **YouTube** or **Discord** in the sidebar or the tray menu. By default, both open on the leftmost monitor. YouTube uses the upper part and Discord uses the lower part. The windows overlap, and the last button you click brings its window to the front. Neither window is pinned above other apps.

Click the **gear beside Quick launch** to change the monitor and preview five arrangements. Choose **Overlap**, **Stacked**, **Side by side**, **Maximized** or **Centered**. The next click on each app applies the new arrangement.

Quick launch uses a separate YouTube window in Chrome or Edge and the installed Discord desktop app. When a dedicated window is already open, Deskmark reuses it. A regular browser window containing an active YouTube tab can still be part of a saved layout. Restoring a missing video window opens the YouTube home page. It does not know the video's URL or playback position.

## Gaming mode

1. Open the apps you want arranged during a game. Save a layout for them. For example, save just the left monitor with Discord in front of YouTube.
2. Click **Gaming mode → Add game → Steam library**. Search by title or Steam app ID and select the game. Choose **App or file** for a running application or a specific executable. Pick the layout and leave **Restore previous windows when the game exits** checked to return automatically.
3. Click **Add game**. Keep Deskmark running, including in the tray. Click a game in the list to change its rule or remove it. **Detect games automatically** pauses or resumes detection for all rules.

![Choosing an installed game and a layout in Deskmark using sample titles](docs/steam.png)

The Steam list reads installed titles from local Steam libraries across drives. Click the refresh icon after installing a game or reconnecting a drive. The drive letter beside each title shows its location. Hover to see its installation folder and app ID. The list can include other installed Steam software. Uninstalled purchases and disconnected libraries are unavailable for new rules.

Steam rules use the app ID and Steam's local running status. Start the game through Steam for detection. No Steam sign-in or API key is required in Deskmark. If a game runs independently of Steam, use **App or file** to select the game executable. Deskmark checks every two seconds and waits for two consecutive checks before switching or ending a session. One game session runs at a time.

To use a layout on demand, choose it under **Start manually** and click **Start**. Use **End gaming mode** in Deskmark or the tray menu to return. Ending an automatic session early pauses that game until it closes. The return option on its rule still applies.

Gaming mode arranges matching **open** windows, skips the detected game itself and leaves closed apps alone. The return snapshot includes only windows it placed and stays in memory. End the session before exiting Deskmark. Windows closed during play are skipped. Gaming mode suspends wake recovery during play and keeps the regular Undo history and wake preference separate.

## Elgato Stream Deck

The Windows plugin requires Stream Deck 6.6 or newer. Install the packaged **io.github.trevorbrits.deskmark.streamDeckPlugin** once and keep Deskmark running in the tray. In Deskmark, click **Stream Deck** to check the connection.

In Stream Deck, search for **Deskmark**. Drag an action to an empty key, then choose the target from the dropdown below the key grid. **Refresh** loads the latest names. Buttons use stable IDs and work independently of the global shortcuts.

| Action | Behavior |
| --- | --- |
| Restore Layout | Restore the selected saved layout with its normal reopen settings. |
| Gaming Mode | Start a manual session with the selected layout. Press again to end the active session. |
| Quick Launch | Open YouTube, Discord or a custom app with its configured placement. |
| Undo | Reverse the last regular restore or window move. |

**Set up** means the key needs a valid selection. **Offline** means the plugin cannot reach Deskmark. A check mark means Deskmark accepted the command. Check Deskmark's status line for the placement result. Close any open Deskmark dialog before pressing a key.

The plugin communicates locally with Deskmark through a per-user Windows named pipe. The picker receives display names and IDs for saved layouts and Quick Launch entries. Window titles and executable paths stay in Deskmark. The integration leaves existing Stream Deck profiles and keys alone.

## Change how windows overlap

Windows are listed front to back for each monitor. In **Current desktop**, click **↑** to bring a window to the front or **↓** to send it behind other windows. Click **…** in its row to change monitor, position and order. The positions include upper and lower overlap, halves, centered and maximized. Clicking a window on the map brings it to the front. Right-click it for placement options. Use the list when a window is completely covered.

In a saved layout, these controls edit the saved arrangement. Click **Restore layout** to put the windows in those positions. Undo reverses desktop placement, not edits to a saved layout, and leaves newly opened apps running.

## First layout

1. Open **Deskmark.exe**. Arrange the other apps as you want them, then return to **Current desktop**. Press **F5** to refresh the preview.
2. Leave **All monitors** selected or click a monitor in the map. Uncheck windows you want Deskmark to leave alone.
3. Click **Save layout** and give it a name like *Work*. Repeat for another setup, such as *Editing*.
4. Switch with the shortcut shown under a layout, or right-click the Deskmark tray icon and choose a layout. In the main window, selecting a saved name previews it. Press **Restore layout** to apply it.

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
- If a shortcut is unavailable, use the tray menu or change the shortcut. Removing a layout releases its keys.

## Local data

Gaming rules include the layout ID and return preference. Steam selections store the chosen game's app ID, title and installation folder. Manual selections store the executable path. Deskmark keeps the temporary window snapshot and the full list of discovered games in memory.

Layout names, monitor identities, positions, process information, **window titles**, color theme and custom application paths are saved in plain text in `%LocalAppData%\Deskmark\layouts.json`. The previous save is kept as `layouts.json.bak`. No screenshots of your desktop are saved. To remove Deskmark, turn off sign-in startup if enabled, exit from the tray and delete the executable. Delete the local data folder only if you also want to discard your saved layouts and backup.

## Build and verify

The build also produces the native plugin in `build\io.github.trevorbrits.deskmark.sdPlugin`. To package it, use the [Elgato CLI](https://docs.elgato.com/streamdeck/cli/intro/) with `streamdeck pack -o build build\io.github.trevorbrits.deskmark.sdPlugin`. The integration uses Elgato's [native plugin interface](https://docs.elgato.com/streamdeck/sdk/references/websocket/plugin/) and [property inspector](https://docs.elgato.com/streamdeck/sdk/references/websocket/ui/).

Desktop tests exercise launch, game exit and restore with temporary programs. They send commands over a separate test pipe. With Deskmark running and at least one saved layout, the optional Stream Deck simulator can also check registration, menu choices, labels and invalid key handling. Run `npm install --prefix build/deck-test ws@8` and `node tests/deck-socket.cjs`.

Exit the running copy from the tray before rebuilding. From PowerShell in the source folder, run one of the following commands.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -DesktopTest
```

The script uses the .NET Framework compiler included with Windows. It builds `Deskmark.exe` in this folder without downloading packages. **-Test** exercises matching, persistence, monitor projection, recovery timing and the WPF interface. **-DesktopTest** also moves a temporary test window across the connected displays, sends simulated wake and display-change notifications, and checks restore and undo in the tray. It does not put the computer to sleep or unplug displays.
