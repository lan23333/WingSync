# Wing Sync

[中文说明](README.zh-CN.md)

## Choose your NDIV version

| Game version | Wing Sync download |
| --- | --- |
| 0.7.12-alpha | [v0.4.6-preview (Windows x64)](https://github.com/lan23333/WingSync/releases/tag/v0.4.6-preview) |
| 0.7.9-alpha | [v0.2.0 (Windows x64)](https://github.com/lan23333/WingSync/releases/tag/v0.2.0) |

Both players must use the same compatible version. 0.7.11 and 0.7.13 are untested. For 0.7.12, use the preview release instructions; the main branch guide below is for v0.2.0 / 0.7.9.


An unofficial in-game mod manager for **Never Die in Vain 0.7.9-alpha**. Press **F8** at the main menu to try data mods for the current session. When you join a supported host, Wing Sync checks the host's load order and files before passing the connection back to NDIV.

## NDIV 0.7.12-alpha preview: v0.4.6

The current preview has a visible WING SYNC button and configurable shortcut (F9 by default, leaving F8 to ResearchTree). Switching rooms restores the previous temporary setup before preparing the next host. Restart-based setups offer Restore & restart; reselect the next room and review it again. Installed MODs remain protected and Keep downloads requires explicit approval. See the [current preview instructions](https://github.com/lan23333/WingSync/blob/v0.4.6-preview/README.md) and the [room switching, conflicts and recovery scenario guide](https://github.com/lan23333/WingSync/blob/v0.4.6-preview/docs/lobby-switch.md).

Close NDIV and finish any pending recovery before updating; retain ModSync/Data, your installed MODs and saves. On 0.7.12-alpha use v0.4.6-preview on both peers. The stable 0.7.9 release is unchanged.

## Current preview screenshots

Actual native 0.7.12-alpha final menu-launcher validation captures, at 1280×800. Not a live two-PC session; the server list is deliberately empty. The renderer notice in the main menu belongs to the isolated game test, not Wing Sync.

**Main menu:** WING SYNC at upper left.

[![Wing Sync main menu launcher](https://raw.githubusercontent.com/lan23333/WingSync/v0.4.6-preview/docs/screenshots/v0.4.6/main-menu.png)](https://github.com/lan23333/WingSync/blob/v0.4.6-preview/docs/screenshots/v0.4.6/main-menu.png)

**Offline room selection:** WING SYNC at lower right.

[![Wing Sync native room selector launcher](https://raw.githubusercontent.com/lan23333/WingSync/v0.4.6-preview/docs/screenshots/v0.4.6/room-selection.png)](https://github.com/lan23333/WingSync/blob/v0.4.6-preview/docs/screenshots/v0.4.6/room-selection.png)

### Historical preview screenshots (v0.4.1–v0.4.2)

These native captures show the older session manager, host review, transfer and Keep workflow. The old F8 session-manager shortcut shown below was replaced by the configurable shortcut in v0.4.6 (default F9).

**Historical F8 session manager (v0.4.1):** redesigned two-row controls.

![Wing Sync F8 session manager](docs/screenshots/v0.4.1/01-f8.png)

**Review host mods:** a scrollable list with visible trust notice, Cancel and Sync.

![Wing Sync host review](docs/screenshots/v0.4.1/02-review.png)

**Downloading:** real transferred bytes, speed and ETA.

![Wing Sync download progress](docs/screenshots/v0.4.1/03-transfer.png)

**Keep downloads:** fully native Godot in-game list and destination picker, with no separate Windows dialog.

![Wing Sync native Keep downloads](docs/screenshots/v0.4.2/01-native-keep.png)

**Permanent installation review:** exact selected packages and dependencies; explicit Install & Exit confirmation (Chinese, 960×540).

![Wing Sync permanent installation review](docs/screenshots/v0.4.2/02-review-zh.png)

**Next-launch receipt:** game files were installed only after the game exited; no mods were enabled automatically.

![Wing Sync installation receipt](docs/screenshots/v0.4.2/03-installed-receipt.png)

**Interrupted transfer:** localized failure at 960×540.

![Wing Sync localized transfer failure](docs/screenshots/v0.4.1/05-error-zh.png)

## Stable v0.2.0 guide (NDIV 0.7.9-alpha)

### Install or try it once

1. Close NDIV. Download the **Windows x64 ZIP** from Releases. The source archive requires a build.
2. Extract the single `ModSync` folder beside `NDIV.exe`. Keep its name. Windows x64 with .NET Framework 4.8 or later is recommended. No separate Godot installation is needed.
3. Choose how to start.

| Action | What happens |
| --- | --- |
| `ModSync\Play.cmd` | Runs NDIV with Wing Sync for this session. After a normal exit the helper removes any registration it added. An existing installation stays active. |
| `ModSync\Install.cmd` | Registers Wing Sync in `override.cfg` so the usual `NDIV.exe` shortcut works. Run it again if you move the game. |
| `ModSync\Uninstall.cmd` | With the game closed, removes the Wing Sync registration. After it succeeds, you can remove the whole `ModSync` folder. |

NDIV reports **CODE MOD** while Wing Sync is active. Its executable and base resource pack stay intact. The menu defaults to English. Use **简体中文** in the top right to switch languages without changing the game's language.

## Use the F8 menu

At the offline main menu, press **F8** and choose **Load** or **Unload**. Use **Up** and **Down** to change priority. Hover over a conflict warning to see which file wins. **Reset session** restores the startup selection. Use the built-in MODS page for mods already active at startup.

Live loading supports JSON-only callsigns, guns, shields and custom mission data. The session limit is 32 mods and 16 MiB of data, with up to 512 files per mod. Assets and changes to startup mods can require a restart. Switching during a mission is disabled.

## Sync with friends

Use **v0.2.0 on both PCs**. The direct sync protocol changed to support reviewing mods before download.

**Host** — Open **F8 → Host sharing**, enable sharing and select the mod IDs you have permission to distribute. Save and host normally. Active data mods are listed, along with approved TSF Builder mods. Players must supply matching copies of local-only entries, including the game's bundled examples.

**Guest** — Go to **MULTIPLAYER → JOIN WING**. Pick the flow that fits your loadout.

| Button | What happens |
| --- | --- |
| **Sync Mod** | Open the host list from a room row or the direct address box. Confirm to prepare mods and stay offline. Pick a machine in **SETTINGS → TSF MODEL** or **HANGAR → LOADOUT → MACHINE**, then use **JOIN**. |
| **JOIN** | If changes are needed, review them and choose **Sync & Join**. NDIV connects after sync. Matching setups can join directly. |
| **Cancel** | Close the preview without requesting mod files, changing your setup or joining. |

The preview shows names, IDs, versions, package sizes, load order, replacements, temporary removals and the download total. A missing local-only entry blocks confirmation. The direct transfer requests only missing files after approval and stops if the host manifest changes between requests. Only the sync service's list is shown. Unshared cosmetics are excluded.

Supported JSON additions can load live. New **[TSF]** machine packs, changes to startup mods and other assets can trigger one automatic restart. NDIV's loading screen will appear. A restart in **Sync Mod** mode returns you to the menu. **Sync & Join** retries the original direct connection. A host without the service falls back to regular joining only when you choose **JOIN**. Relay connections skip synchronization.

TSF Builder mods must contain paired `tsf/<id>/tsf.json` and `tsf/<id>/<id>.glb` files with embedded model resources. Direct transfers are limited to 128 mods, 256 MiB compressed and 512 MiB expanded. Use only trusted mods. File validation cannot guarantee that a model or its gameplay data will work.

**Network and trust.** Share only with trusted players. The host service listens on IPv4 TCP 17779 while hosting. This separate channel is unencrypted and unauthenticated. Anyone who can reach the port can read the list and fetch approved files, even when the room has a password. Use a private network or restrict access to friends. The helper does not configure routers or firewalls. Content hashes detect differences but cannot authenticate a host. Room passwords stay out of the mod packages. An automatic restart passes the original join request to local child processes through their environment.

For optional static hosting, `NDIV-ModSync.exe` can export a `.ndivmods` package. Set one `hostname=HTTPS_URL` entry per line in `ModSync\Data\sources.txt`. Use a direct URL with a checksum and HTTP byte-range support. The in-game preview requests the header first. When changes are approved, this method fetches the entire package. The helper does not upload files.

## Storage and recovery

Live session layers revert after returning to the offline menu. Before joining, use **F8 → Reset session** to undo a prepared live setup. A restart-based session keeps the new selection until you quit **NDIV completely**. Avoid changing the startup mod list while it is active. If you use a custom machine, switch back to a locally available machine before exiting. Wing Sync restores mod files and load order. It does not roll back saved loadouts or progress.

Wing Sync keeps its own preferences, permissions, downloads and recovery journals in `ModSync\Data`. Do not share that folder. A restart-based session can temporarily switch ZIPs in the game's `mods` directory and its mod selection in `settings.cfg`. After NDIV exits, allow a few seconds for restoration.

If a session is interrupted, close NDIV and open `ModSync\NDIV-ModSync.exe` → **Restore setup** before uninstalling. Keep the folder until restoration succeeds. Run **Uninstall.cmd** after an interrupted portable launch if the registration remains. Setup errors appear in `ModSync\last-error.txt`.

## Build and checks

On Windows x64 run `Source\build.cmd` from the repository. It uses the .NET Framework C# compiler and writes `ModSync\NDIV-ModSync.exe`. Run `Source\package.ps1 -Version 0.2.0` in PowerShell to build a release under `dist`. Use a new version or archive the previous ZIP first.

For the isolated tests, run `Source\build.cmd tests "PATH_TO_EMPTY_TEST_FOLDER"`, then run `SyncTests.exe run` from that folder with NDIV closed. Fixtures remain in the chosen folder. An optional second argument points to a local game directory to check the example-mod exclusion.

Tested locally with NDIV 0.7.9-alpha on Windows, including loopback synchronization, live equipment changes, rollback and restart/rejoin initiation. A full two-PC internet session remains unverified. Versions with a different game menu or mod API may need changes.

Wing Sync is an independent project. No game files are included. [NDIV Mod Manager](https://github.com/Moistbobo/ndiv-mod-manager) informed the conflict and load-order UI.
