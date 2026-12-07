# ClipCycle

Current source version: **3.4.4**. This update stabilizes the shortcut-button layout, keeps the compact Quick Picker fully within the active monitor working area, and prevents clipboard entries copied back by ClipCycle itself from being recorded as new items.

ClipCycle is a lightweight Windows clipboard history application. It runs in the background, records supported clipboard items, and lets you search, filter, pin, and cycle through saved entries.

## Features

- Automatically records copied text, links, images, files, and folders.
- Identifies web links (`http` and `https`) separately from ordinary text for filtering.
- Filters history by All, Text, Links, Images, or Files. Filters can be combined with the search field.
- Stores the process name of the app that owned the clipboard when the item was copied.
- Supports an application-exclusion list in Settings. The exclusion list is active by default but starts empty, so **all apps are captured by default**. Add process names such as `chrome`, `msedge`, or `discord` to ignore those apps. Turn the option off to capture from every app regardless of the list.
- Saves copied images as PNG files.
- Remembers copied files and folders by their original paths.
- Keeps up to 250 history entries and saves the history between sessions.
- Pins important entries at the top of the list. Pinned entries are protected from automatic removal and retention cleanup.
- Automatically deletes unpinned entries after the configured retention period. The default is 30 days; choose Never, 1, 7, 30, 90, or 365 days in Settings.
- Cycles forward and backward through history, wrapping around at either end. When search or a type filter is active, navigation is limited to matching entries.
- Restores the selected entry to the Windows clipboard so it can be pasted with the normal `Ctrl+V` shortcut. Clipboard updates written by ClipCycle itself are ignored and are not added to history again.
- Includes a private mode that temporarily stops recording new clipboard changes. Existing history is not deleted. Private mode starts OFF each time ClipCycle launches and is not remembered after exit.
- Optional compact Quick Picker: a small always-on-top window with search. Select an entry and press Enter or double-click to copy it to the Windows clipboard. It is **disabled by default** and can be enabled in Settings.
- Exports and restores a ZIP backup containing clipboard history, pinned state, source app names, saved images, and app settings.
- Runs in the system tray. Closing the main window hides it instead of exiting.
- Supports configurable global keyboard shortcuts.
- Supports English and Russian. English is the default language.
- Includes Light, Dark, and System appearance modes. System follows the Windows app theme and refreshes when the Windows theme changes. System is the default mode.

## Default keyboard shortcuts

| Shortcut | Action |
| --- | --- |
| `Ctrl+Alt+Left` | Select the previous history entry |
| `Ctrl+Alt+Right` | Select the next history entry |
| `Ctrl+Alt+V` | Show the ClipCycle window |
| `Ctrl+Alt+Shift+P` | Toggle private mode (OFF by default) |
| `Ctrl+Alt+Space` | Open Quick Picker (only when enabled in Settings; disabled by default) |
| `Ctrl+V` | Normal Windows paste; this shortcut is not intercepted |

To change shortcuts, interface language, appearance, app exclusions, retention, or Quick Picker, open ClipCycle and click the **gear icon** near the instruction line. The Quick Picker enable switch is shown directly below its shortcut on the Shortcuts tab. Settings tabs can scroll if the available screen space is limited. Click a shortcut field and press the desired combination. At least one of `Ctrl`, `Alt`, or `Shift` is required. The **Reset keys** button restores all five default shortcuts without changing other settings.

## Filtering and search

- Use the tabs above the history list to show All, Text, Links, Images, or Files.
- Enter one or more words in the search field. Search results update as you type.
- Search includes copied text, links, file/folder paths, source app name, item type, and capture date.
- Search and type filters work together. Previous/next navigation cycles only through the filtered results.

## Settings: history and cleanup

- **App exclusions**: by default, ClipCycle records copies from every application. Add a process name to the list if copies from that app should be ignored.
- **Automatic history cleanup**: choose how long unpinned entries are kept. Pinned entries are not removed by this cleanup. The default is 30 days.

## Application exclusions

- ClipCycle saves copies from all apps by default. The exclusion list starts empty.
- Add an app process name (for example `chrome`, `msedge`, or `discord`) to stop recording copies while that app owns the clipboard.
- Add an app's process name without `.exe`, for example `chrome`, `msedge`, `notepad`, or `discord`.
- A copy made while an excluded app owns the clipboard is ignored.
- The source process is identified from the Windows clipboard owner window. Some packaged/UWP apps may report a host process rather than the visible app name; in that case, add the reported host process name if it is known.

## Automatic cleanup

- The default retention period is 30 days.
- Other choices are Never, 1 day, 7 days, 90 days, and 365 days.
- Cleanup runs at startup, periodically while ClipCycle is running, and when new clipboard items are captured.
- Pinned entries are never removed by automatic retention cleanup.

## Private mode

Press `Ctrl+Alt+Shift+P` to toggle private mode. The status bar and NOTES panel show whether it is ON or OFF. While private mode is ON, ClipCycle ignores clipboard updates and does not add new items to history. Existing saved entries remain available and are not deleted. Turning private mode OFF resumes recording on the next clipboard change. The mode always starts OFF after the app is restarted.

Private mode is a recording pause, not a secure vault: it does not clear the Windows clipboard, erase existing history, or prevent other applications from reading clipboard contents.

## Compact Quick Picker

- Quick Picker is disabled by default. Open Settings → Shortcuts, tick **Enable compact Quick Picker** directly under its shortcut, and click Save. The shortcut does nothing while the feature is disabled.
- Its default shortcut is `Ctrl+Alt+Space`; change it in Settings → Shortcuts.
- The picker appears near the mouse pointer, stays above other windows, and clamps its size and position so the complete compact window remains visible inside the active monitor area.
- Type to search, then press Enter or double-click an item to restore it to the Windows clipboard. Paste with the usual `Ctrl+V`.
- Press Esc to close the picker.

## Backup and restore

Open Settings → Backup:

- **Export backup** creates a ZIP file containing history metadata, pinned state, source app names, saved image files, and all application settings.
- **Restore backup** replaces the current history and restores backed-up settings. ClipCycle asks for confirmation before replacing the current history.
- Copied files and folders are stored as their original paths, not duplicated into the backup. A restored file entry may not work if the original file has been moved or deleted.

## Install the prebuilt Windows release (recommended)

The GitHub Releases package contains a **self-contained Windows x64 executable**. End users do not need to install the .NET SDK or .NET Runtime.

1. Open the project's **Releases** page on GitHub and download `ClipCycle-win-x64.zip` from the latest release.
2. Extract the ZIP file.
3. Double-click `Install-ClipCycle.bat` to install ClipCycle into `%LOCALAPPDATA%\Programs\ClipCycle` and create desktop and Start menu shortcuts.
4. Start ClipCycle from the desktop shortcut. It runs in the background and appears in the Windows notification area (system tray).

For portable use, extract the release ZIP and double-click `Launch-ClipCycle.bat`. It starts the executable from the extracted folder without installing it. You can also launch `ClipCycle.exe` directly.

The release ZIP is built automatically by the GitHub Actions workflow in `.github/workflows/windows-release.yml`. Pushing a version tag such as `v3.4.4` builds the self-contained package and attaches it to a GitHub Release. A normal push to `main` or `master`, or a manual workflow run, produces a downloadable Actions artifact.

## Build and install from source

Developers who want to compile the source code need Windows 10/11 (64-bit) and the **.NET 10 SDK**.

1. Download and install the .NET 10 SDK for Windows x64 from <https://dotnet.microsoft.com/download/dotnet/10.0>.
2. Extract the complete source repository to a location where you have write access.
3. Double-click the root-level `Install-ClipCycle.bat`.
4. The script publishes a self-contained executable from the source and creates a `ClipCycle` desktop shortcut.

The SDK is needed only to compile the source. The published executable includes the .NET runtime and does not require the SDK to run.

## Using ClipCycle

- Copy text, links, images, or files as usual. ClipCycle records supported clipboard content while it is running and private mode is OFF.
- Use the configured previous/next shortcuts to cycle through history. The selection wraps around. When a search or type filter is active, navigation cycles only through matching entries.
- Select an item and click **Copy selected** to restore it to the Windows clipboard. Paste with the regular `Ctrl+V` shortcut.
- Use the configured show-window shortcut, double-click the tray icon, or choose **Open ClipCycle** from the tray icon menu to show the main window.
- Press the window's close button to hide it. The program continues running in the system tray.
- To quit completely, right-click the ClipCycle tray icon and choose **Exit**.
- The yellow **NOTES** panel shows the currently assigned shortcuts and private-mode state. When Quick Picker is disabled, it explains where to enable it.

## Folder layout

```text
ClipCycle/
|-- README.md
|-- LICENSE
|-- Install-ClipCycle.bat            (builds and installs from source; SDK required)
|-- .github/workflows/
|   `-- windows-release.yml          (builds the self-contained Windows release)
|-- deployment/
|   |-- Install-ClipCycle.bat        (included in Releases; no SDK required)
|   |-- Launch-ClipCycle.bat         (portable launcher)
|   `-- CreateShortcuts.ps1
|-- resources/
|   |-- app.manifest
|   |-- ClipCycle.ico                 (Windows EXE, window, and tray icon)
|   |-- ClipCycle.png                 (1024x1024 master artwork)
|   `-- ClipCycle.svg                 (editable vector artwork)
|-- scripts/
|   `-- CreateShortcut.ps1
`-- src/
    |-- ClipCycle.csproj
    |-- Program.cs
    |-- MainForm.cs
    |-- SettingsForm.cs
    |-- QuickPickerForm.cs
    |-- BackupService.cs
    |-- AppSettings.cs
    |-- ThemeManager.cs
    |-- ClipboardEntry.cs
    |-- GearButton.cs
    `-- NativeMethods.cs
```

Build output is created under `src/bin/` and `src/obj/`.

## Where data is stored

Clipboard history, saved images, and app settings are stored locally under:

`%LOCALAPPDATA%\ClipCycle\`

- `history.json` stores clipboard history metadata, including pinned state and source app process names.
- `Images/` stores copied image files.
- `settings.json` stores language, theme, shortcuts, app exclusions, retention period, and Quick Picker preference.
- Private-mode ON/OFF state is session-only and resets to OFF when the app exits.

History and settings are not encrypted. Clipboard history may contain passwords, private messages, or other sensitive information, so do not use ClipCycle on a shared Windows account.

For copied files and folders, ClipCycle stores their paths rather than creating duplicate copies. If an original file is moved or deleted, restoring that entry may no longer work.

## Support ClipCycle

ClipCycle is free to use. If you find it useful, you may optionally support its development with a voluntary donation. Donations are not required and do not unlock features or provide services.

- **Token:** USDC
- **Network:** Ethereum Mainnet (ERC-20)
- **Wallet address:** `0x1e24F5309630d5615a27a04507812E88495ecB9C`

Send USDC only on Ethereum Mainnet to this address. Do not send USDC on another network, or a different token, unless the wallet owner has explicitly confirmed support for it. Crypto transactions are generally irreversible; double-check the network and address before sending.

## License and redistribution

ClipCycle is distributed under the **ClipCycle Free Redistribution License 1.0** in `LICENSE`.
The original author, **Veloid (@raak24324)**, retains ownership and authorship. Complete,
unmodified copies may be redistributed for free when the license and attribution notice
are included. Selling the software, distributing modified versions, or claiming authorship
requires the author's prior written permission. This is a custom redistribution license,
not an OSI-approved open-source license.

## Uninstalling

1. Right-click the ClipCycle tray icon and choose **Exit**.
2. Delete the desktop shortcut and the extracted ClipCycle project folder.
3. Optionally delete `%LOCALAPPDATA%\ClipCycle\` to remove saved clipboard history, images, and settings.
