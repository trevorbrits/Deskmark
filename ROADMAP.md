# Deskmark feature proposals

These ideas are proposals for a future release. The [current shortcuts](README.md#current-shortcuts) remain unchanged.

## First priority — switch the front window without moving it

A user watching a video and checking chat should be able to switch which one is visible without moving either window or taking focus away from work on another monitor.

| Suggested default | Action |
| --- | --- |
| Ctrl+Alt+Space | Alternate between YouTube and Discord on the quick-launch monitor. If one is closed, open it in its assigned position. |
| Ctrl+Alt+Y | Show YouTube or open it when missing. |
| Ctrl+Alt+D | Show Discord or open it when missing. |
| Ctrl+Alt+Backspace | Undo the most recent layout restore or placement, leaving newly opened apps running. |
| Ctrl+Alt+M | Show a small menu with named layouts, previews and an undo command. |

Keep the existing Ctrl+Alt+number shortcuts. Let people record or clear each shortcut and warn when another app already owns it. Offer a choice between raising a window visually and giving it keyboard focus.

## Next features

1. **Adjustable overlap.** Drag the meeting edge on the preview to choose how much video and chat stay visible. Save the split per monitor, including the front window.
2. **Restore one monitor.** Assign an optional shortcut to an individual display within a layout. Put a side monitor back in order without disturbing a full-screen app on the main one.
3. **Remember the previous setup.** Keep a short local history of successful restores so an accidental layout switch is reversible even after a second switch.
4. **Custom launch pairs.** Let people choose their own apps and web addresses, select the target monitor and decide whether to reopen missing apps automatically. Include an option to keep window titles out of the saved file.
5. **Stream Deck support.** Provide named actions for switching layouts, cycling the front window and undoing a move. Reuse the same commands as the tray and keyboard shortcuts.
