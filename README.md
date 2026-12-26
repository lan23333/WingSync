# Wing Sync

[Download for Windows x64](https://github.com/lan23333/WingSync/releases/latest) · [简体中文](README.zh-CN.md)

An unofficial in-game mod manager for **Never Die in Vain 0.7.9-alpha**. Press **F8** at the main menu to try data mods for the current session. When you join a supported host, Wing Sync checks the host's load order and files before passing the connection back to NDIV.

## Install or try it once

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

**Host** — Open **F8 → Host sharing**, enable sharing and select the mod IDs you have permission to distribute. Save and host normally. Only active data mods are listed. Players must supply matching local copies for entries without transferable files, including the game's bundled examples.

**Guest** — With Wing Sync installed, use **MULTIPLAYER → JOIN WING**. If a compatible host responds, the helper checks the contents and order. It can load additions immediately or restart NDIV and retry the original direct connection when required. A host without the service falls back to the regular join flow. Relay connections skip auto-sync.

**Network and trust.** Share only with trusted players. The host service listens on IPv4 TCP 17779 while hosting. This separate channel is unencrypted and unauthenticated. Anyone who can reach the port can read the list and fetch approved files, even when the room has a password. Use a private network or restrict access to friends. The helper does not configure routers or firewalls. Content hashes detect differences but cannot authenticate a host. Room passwords stay out of the mod packages. An automatic restart passes the original join request to local child processes through their environment.

If the host cannot run the service, `NDIV-ModSync.exe` can export a data-only `.ndivmods` package. The host can share a direct HTTPS URL with a checksum. Guests can map that original host address to the link in `ModSync\Data\sources.txt`, one `hostname=HTTPS_URL` entry per line. The helper does not upload files.

## Storage and recovery

Wing Sync keeps its own preferences, permissions, downloads and recovery journals in `ModSync\Data`. Do not share that folder. A restart-based session can temporarily switch ZIPs in the game's `mods` directory and its mod selection in `settings.cfg`. After NDIV exits, allow a few seconds for restoration.

If a session is interrupted, close NDIV and open `ModSync\NDIV-ModSync.exe` → **Restore setup** before uninstalling. Keep the folder until restoration succeeds. Run **Uninstall.cmd** after an interrupted portable launch if the registration remains. Setup errors appear in `ModSync\last-error.txt`.

## Build and checks

On Windows x64 run `Source\build.cmd` from the repository. It uses the .NET Framework C# compiler and writes `ModSync\NDIV-ModSync.exe`. Run `Source\package.ps1 -Version 0.1.0` in PowerShell to build a release under `dist`. Use a new version or archive the previous ZIP first.

For the isolated tests, run `Source\build.cmd tests "PATH_TO_EMPTY_TEST_FOLDER"`, then run `SyncTests.exe run` from that folder with NDIV closed. Fixtures remain in the chosen folder. An optional second argument points to a local game directory to check the example-mod exclusion.

Tested locally with NDIV 0.7.9-alpha on Windows, including loopback synchronization, live equipment changes, rollback and restart/rejoin initiation. A full two-PC internet session remains unverified. Versions with a different game menu or mod API may need changes.

Wing Sync is an independent project. No game files are included. [NDIV Mod Manager](https://github.com/Moistbobo/ndiv-mod-manager) informed the conflict and load-order UI.
