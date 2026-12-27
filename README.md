# Wing Sync

[Releases (choose the matching game version)](https://github.com/lan23333/WingSync/releases) · [简体中文](README.zh-CN.md)

An unofficial in-game mod manager for **Never Die in Vain (NDIV)**. Click **WING SYNC** in the upper-left of the title/main menu or lower-right of offline room selection (or press **F9**) to manage session mods, or review the host's load order and missing files before joining.

**Choose the build that matches the game:** use the existing stable **v0.2.0** build for **NDIV 0.7.9-alpha** and **Wing Sync v0.4.6-preview** for **NDIV 0.7.12-alpha**, and **Wing Sync v0.4.7-preview** for **NDIV 0.7.13-alpha**. Do not mix game versions or use a preview as an upgrade for 0.7.9.

## Install or try it once

1. On a fresh installation, run NDIV once and save game settings so its settings.cfg exists. Close NDIV. Download the **Windows x64 ZIP** matching your game version from [Releases](https://github.com/lan23333/WingSync/releases). For 0.7.13-alpha, the file is **WingSync-v0.4.7-preview-win-x64.zip**. For 0.7.12-alpha keep v0.4.6-preview. The source archive requires a build.
2. Extract the single `ModSync` folder beside `NDIV.exe`. Keep its name. Windows x64 with .NET Framework 4.8 or later is recommended. No separate Godot installation is needed.
3. Choose how to start.

| Action | What happens |
| --- | --- |
| `ModSync\Play.cmd` | Runs NDIV with Wing Sync for this session. After a normal exit the helper removes any registration it added. An existing installation stays active. |
| `ModSync\Install.cmd` | Registers Wing Sync in `override.cfg` so the usual `NDIV.exe` shortcut works. Run it again if you move the game. |
| `ModSync\Uninstall.cmd` | With the game closed, removes the Wing Sync registration. After it succeeds, you can remove the whole `ModSync` folder. |

**Updating from an older preview:** close NDIV and finish Restore setup first if a temporary recovery journal is present. Replace the distributed files in the existing ModSync folder but keep ModSync/Data, your mods, and your saves. Do not remove a pending journal.

NDIV reports **CODE MOD** while Wing Sync is active. Its executable and base resource pack stay intact. The menu defaults to English. Use **简体中文** in the top right to switch languages without changing the game's language.

## Screenshots

Actual native 0.7.13-alpha (980d9d9+) menu captures from the graphical compatibility test. At the title/main menu the button is upper-left; in offline room selection it is lower-right. The empty server list has no real room addresses or players. The renderer warning is from the isolated game test, not Wing Sync.

[![WING SYNC button on the main menu](https://raw.githubusercontent.com/lan23333/WingSync/v0.4.7-preview/docs/screenshots/v0.4.7/main-menu.png)](https://github.com/lan23333/WingSync/blob/v0.4.7-preview/docs/screenshots/v0.4.7/main-menu.png)

[![WING SYNC button on the empty native room selector](https://raw.githubusercontent.com/lan23333/WingSync/v0.4.7-preview/docs/screenshots/v0.4.7/room-selection.png)](https://github.com/lan23333/WingSync/blob/v0.4.7-preview/docs/screenshots/v0.4.7/room-selection.png)

## Use the menu (visible WING SYNC button; optional F9 shortcut)

Wing Sync no longer claims **F8**, avoiding the main-menu hotkey conflict with ResearchTree. Choose the shortcut using **Menu key** in the Wing Sync window: F9, F10, Ctrl+F9, Ctrl+F10, Ctrl+Shift+F9 or Ctrl+Shift+F10. Your choice is saved locally in the Game/ModSync/Data/menu-shortcut.txt preference and takes effect immediately, including in the Keep window. Delete that preference with NDIV closed to reset to F9. The bindings require exact modifiers and ignore repeated key presses; Escape still closes the window.

The 0.4.7 preview keeps Wing Sync in the blue-gray and amber NDIV interface. Keep downloads now stays inside the game, with a scrollable verified cache list, native folder chooser and explicit review. No standalone Keep window is needed.

At the offline main menu, click **WING SYNC** (or press the **F9** default shortcut) and choose **Load** or **Unload**. Use **Up** and **Down** to change priority. Hover over a conflict warning to see which file wins. **Reset session** restores the startup selection. Use the built-in MODS page for mods already active at startup.

Live loading supports JSON-only callsigns, guns, shields and custom mission data. The live session is limited to 32 mods, 2,048 files and 16 MiB of data across all layers. Larger supported packages are staged for restart instead of hot-loaded. Assets, native research trees, namespaced JSON patches and changes to startup mods require a restart. Switching during a mission is disabled.

## Sync with friends

For 0.7.13, install **v0.4.7-preview on both PCs**. The direct wire protocol is unchanged, but catalogs for other exact game versions are rejected. Exact 0.7.12 mod manifests remain incompatible: Wing Sync never rewrites or silently relabels them. Install packages that explicitly target 0.7.13 or its supported 0.7 family. The 0.7.12 and 0.7.9 builds must not be mixed in.

**Host** — Open **WING SYNC → Host sharing**, enable sharing and select the mod IDs you have permission to distribute. Save and host normally. Active data mods are listed, along with approved TSF Builder mods. Players must supply matching copies of local-only entries, including the game's bundled examples.

**Guest** — Go to **MULTIPLAYER → JOIN WING**. Pick the flow that fits your loadout.

| Button | What happens |
| --- | --- |
| **Sync Mod** | Open the host list from a room row or the direct address box. Confirm to prepare mods and stay offline. Pick a machine in **SETTINGS → TSF MODEL** or **HANGAR → LOADOUT → MACHINE**, then use **JOIN**. |
| **JOIN** | If changes are needed, review them and choose **Sync & Join**. NDIV connects after sync. Matching setups can join directly. |
| **Cancel** | Close the preview without requesting mod files, changing your setup or joining. |

The preview shows names, IDs, versions, package sizes, load order, replacements, temporary removals and the download total. A missing local-only entry blocks confirmation. The direct transfer requests only missing files after approval and stops if the host manifest changes between requests. While the helper downloads in the background, the game shows actual received bytes, progress, a smoothed download rate and an estimated time remaining, followed by verification and preparation. Only the sync service's list is shown. Unshared cosmetics are excluded.

Supported JSON additions can load live. New **[TSF]** machine packs, native research trees, namespaced JSON patches and changes to startup mods can trigger one automatic restart. NDIV's loading screen will appear. A restart in **Sync Mod** mode returns you to the menu. **Sync & Join** retries the original direct connection. A host without the service falls back to regular joining only when you choose **JOIN**. Relay connections skip synchronization.

TSF Builder mods must contain paired `tsf/<id>/tsf.json` and `tsf/<id>/<id>.glb` files with embedded model resources. The closed reviewed resource rules originated with 0.7.12; packages must still pass the current game-version check and exact fingerprints. The following counts are historical 0.7.12 results, not a 0.7.13 compatibility promise. Of the author's full Xinba v4.1.6 set, 49 of 62 relevant archives transfer and 13 must match locally. In the separate native-data port, all 60 selected archives transfer. See [native resource compatibility](docs/native-asset-support.md) for the exact distinction; companion scripts and global caches are not distributed. Direct transfers are limited to 128 mods, 256 MiB compressed and 512 MiB expanded, with at most 8,192 entries per archive. These separate budgets prevent unbounded decompression and very large overlays from blocking the game.

**Network and trust.** Share only with trusted players. The host service listens on IPv4 TCP 17779 while hosting. This separate channel is unencrypted and unauthenticated. Anyone who can reach the port can read the list and fetch approved files, even when the room has a password. Use a private network or restrict access to friends. The helper does not configure routers or firewalls. Content hashes detect differences but cannot authenticate a host. Room passwords stay out of the mod packages. An automatic restart passes the original join request to local child processes through their environment.

For optional static hosting, `NDIV-ModSync.exe` can export a `.ndivmods` package. Set one `hostname=HTTPS_URL` entry per line in `ModSync\Data\sources.txt`. Use a direct URL with a checksum and HTTP byte-range support. The in-game preview requests the header first. When changes are approved, this method fetches the entire package. The helper does not upload files.

## Storage and recovery

Live session layers revert after returning to the offline menu, and before selecting another room. Before joining, use **WING SYNC → Reset session** to undo a prepared live setup. For startup-based sync, selecting a different room offers **Restore & restart**: the previous files and load order are restored after NDIV exits, then the clean menu opens. Select the next room and review its mods again. If the previous worker is no longer available, exit NDIV, use **Restore setup** in the helper and relaunch manually. Cancel leaves the previous setup intact. Do not edit the startup mod list during a temporary session. Switch back to a locally available machine if needed; Wing Sync does not roll back saved loadouts or progress. [Room switching, conflicts and recovery scenario guide](docs/lobby-switch.md).

Wing Sync keeps its own preferences, permissions, downloads and recovery journals in `ModSync\Data`. Do not share that folder. A restart-based session can temporarily switch ZIPs in the game's `mods` directory and its mod selection in `settings.cfg`. After NDIV exits, allow a few seconds for restoration.

If a session is interrupted, close NDIV and open `ModSync\NDIV-ModSync.exe` → **Restore setup** before uninstalling. Keep the folder until restoration succeeds. Run **Uninstall.cmd** after an interrupted portable launch if the registration remains. Setup errors appear in `ModSync\last-error.txt`. For a sync issue, use **WING SYNC → Copy support log** or open `ModSync\Data\diagnostics.log` and `diagnostics.previous.log`. These two bounded files (128 KiB each) contain UTC timestamps, versions, anonymous session IDs, transfer and verification outcomes, and restart/rollback events, but no room passwords, network addresses or local paths. Review before sharing.



### Keep a downloaded mod

From the offline main menu, open **WING SYNC → Keep downloads**. Select cached downloads and choose a destination inside the game. Nothing is kept as an installed mod by default. New live-session downloads and restored restart-session downloads are available while their verified local cache exists.

Select explicitly, then review the mod IDs, versions, destination, and any missing dependencies that will be included. Wing Sync revalidates the cached data before saving each normal ZIP with its root `mod.json`. Existing identical content is reused; conflicting IDs or filenames are refused. It never re-enables a mod or changes load order on its own.

- **Install to NDIV (after exit):** choose the game destination, review the exact ZIPs and missing dependencies, then click **Install & exit NDIV**. The game exits normally after the local helper acknowledges your confirmation. The helper verifies that NDIV is closed before saving the ZIPs to the game mods folder. On the next launch, the result appears in Wing Sync; enable desired mods manually in MODS. No restart or enabling is automatic.
- **Add to Manager store:** choose the **Mods folder** configured in [NDIV Mod Manager](https://github.com/Moistbobo/ndiv-mod-manager), usually `store` beside its executable. This is **not** the game's `mods` folder. Refresh or reopen the manager, then use its own profiles to deploy, disable, or delete the mod. Enable the mod/dependencies in NDIV's MODS menu if needed. Do not install the same ID to both locations; the manager refuses to replace unmanaged files in the game directory.
- **Export ZIPs:** save to a separate folder and drag the ZIPs into the manager to import them. This is useful if you don't know the configured store location.

Community compatibility refers to the [v0.5.0 manager's ZIP import and separate store format](https://github.com/Moistbobo/ndiv-mod-manager/releases/tag/v0.5.0), not assurance that all its features work with NDIV 0.7.13. Game compatibility comes from the package's actual data, not the file name. Wing Sync does not copy or run the companion scripts or `override.cfg` some community packages need. Those components remain manual-only. A failed batch restores files it successfully published, provided they were not changed externally. If the process is forcibly interrupted, check the destination: each published ZIP is complete, but the entire list may not have been saved.

## Build and checks

On Windows x64 run `Source\build.cmd` from the repository. It uses the .NET Framework C# compiler and writes `ModSync\NDIV-ModSync.exe`. Run `Source\package.ps1` in PowerShell to build a release under `dist`. Use a new version or archive the previous ZIP first.

For the isolated tests, run `Source\build.cmd tests "PATH_TO_EMPTY_TEST_FOLDER"`, then run `SyncTests.exe run` from that folder with NDIV closed. Fixtures remain in the chosen folder. An optional second argument points to a local game directory to check the example-mod exclusion.

**0.7.13 verification (980d9d9+):** on disposable Windows installations and profiles, 95 helper regressions and 15 room-switch transaction checks passed, including rejection of 0.7.12 exact manifests and peer catalogs. Native graphical launch/menu/room selector passed 45 checks, shortcuts 41, live room switches 15, and an actual three-start loopback restart/restore/review sequence passed 11 checks. Startup settings and original synthetic mod files were byte-identical after rollback. Tests did not involve a second PC, real remote rooms, combat, or third-party extension execution. See [0.7.13 verification](docs/compat-0713.md).

The original 0.7.12 preview was checked on an isolated 0.7.12-alpha (e88dd6f+) Windows game copy: real loopback download and progress, interrupted download, 601-file live apply and rollback, permanent ZIP retention, and restart for native model/research data. Automated coverage and hardware limits are in [native resource compatibility](docs/native-asset-support.md). Real two-PC multiplayer and the full author mod's companion extensions are not validated by these tests.

Wing Sync is an independent project. No game files are included. [NDIV Mod Manager](https://github.com/Moistbobo/ndiv-mod-manager) informed the conflict and load-order UI.
