# NDIV 0.7.12 native resource compatibility (local release candidate)

**Historical results for NDIV 0.7.12 only.** Wing Sync v0.4.7-preview targets 0.7.13. The same closed resource rules and hash checks remain in place, but the helper rejects exact 0.7.12 mod manifests rather than relabeling them. The 0.7.12 native-data port has not been revalidated as a 0.7.13 package. These counts are not a current-version guarantee.

Wing Sync compares packages by canonical content, not ZIP timestamps. Many ordinary JSON and self-contained TSF Builder GLB packages already work. This change adds a **closed list of reviewed builds**; it is not a general Godot resource loader, or blanket approval for an author's future builds. Install the same candidate helper on both sides and restart for newly supported content. Nothing in this repository contains Xinba/game asset payloads.

| Tested set | Recognized as relevant to sync | Transferable | Must match locally |
| --- | ---: | ---: | ---: |
| Local 4.1.0 native-data port of the tech tree for NDIV 0.7.12 | 60 of 63 | 60 (43 existing + 17 pinned) | 0 of the 60 |
| Author's unmodified v4.1.6 full archive for NDIV 0.7.12 | 62 of 63 nested mod archives | 49 (45 existing + 4 pinned) | 13 of the 62 |

The native port is **not** the author's v4.1.6 full build. The four new official fingerprints belong to A-10C, AMWS120, Armory and Racks. Three local native-port manifest-only packages and one official main package do not meet the default data/TSF selection criteria; that is not a claim they were downloaded.

## Full official mod and safety

The 12 official firearm packages for A97, A97M2B, GWS9, J11AC, J36AC, J36L, JF120, MK57, OTH1200, RAIL99, TYPE82, and YF23AC contain global engine settings/UID/script-class caches. These are **not** equivalent to a namespaced model and are not distributed by this tool. A simple deletion would change the package digest and could change resource resolution. The official T94P3 pack contains a custom binary mesh; the author's extension opens the original mod archive by its exact filename. These 13 packages need matching local installs. The helper fails closed if they're missing, before changing game settings.

The outer archive also contains user-trusted code and settings (107 GDScript files, shader sources and an override configuration), which Wing Sync **does not** transfer, execute, configure or verify. The main Xinba package includes a CAWS resource outside native data discovery. Install the author's full package separately on both machines if you want the complete experience. In particular, the optional BMPT body and T94P3 features open `mods/ndiv_bmpt.zip` and `mods/ndiv_t94p3.zip` by name; a temporary sync ZIP is not a substitute for those original names. A selected archive reported transferable means its native data can be replicated, not every add-on script was exercised.

## What is verified

- The sender and receiver independently recompute the canonical SHA-256 over every ordinally ordered entry's exact path, length and bytes. Only **matching** game version, mod ID, total size, entry count, path formats and full-package digest grant the exception. A modified or renamed file is not silently removed. A recompressed but byte-for-byte identical set of entries has the same identity.
- The closed list covers 13 reviewed model/remap sets (12 with textures), 2 text-scene packs, the inherited base-model A-10C and T94P3's local-port PNG/GLB combination. Unknown caches, arbitrary scenes, scripts, dynamic modules, external model URIs or over-budget content gain no new transfer rights. No expanded global allocation limits; archive entries and symlinks undergo the existing checks, and the receiver repacks approved content before installation.
- The offline developer audit script does not instantiate any Godot objects or run any mod code. It reads the Godot import graph, checks binary scene classes/object references, absence of non-null scripts/connections, declared texture/scene remaps and constrained data formats. It is intended only to reproduce an **already completed** review, not as a way for hosts to approve private edits automatically. See Godot's [binary resource loader](https://github.com/godotengine/godot/blob/4.5/core/io/resource_format_binary.cpp) and [packed scene state](https://github.com/godotengine/godot/blob/4.5/scene/resources/packed_scene.cpp) for format context.
- A-10C in the native port inherits the built-in F-4 visual; its native registration is **not** proof it has a custom mesh.

## Verification (Windows)

Use an isolated test folder; do **not** point a test guest at your game or save directory. Set `APPDATA` and `LOCALAPPDATA` to isolated directories before starting a headless game. Do not run any scripts supplied with the official full archive to perform these checks.

```text
Source\build.cmd tests <test-out>
<test-out>\SyncTests.exe run <authorized-local-game-copy>
<test-out>\SyncTests.exe assets <local-native-port-mods-dir>
<test-out>\SyncTests.exe asset-census <official-v4.1.6-inner-zip-dir>
<test-out>\SyncTests.exe official-loop <official-v4.1.6-inner-zip-dir>
python Source/audit/native_assets.py <local-native-port-mods-dir>
python Source/audit/native_assets.py <official-v4.1.6-inner-zip-dir> a10c amws120 armory racks
```

The optional review tool requires Node with native zstd support (tested on Node 24.22) plus Python 3. For a GUI build, run `Source\build.cmd` after checking out or merging the candidate; this source commit does not update a release binary or publish any package.

Observed on NDIV 0.7.12: the legacy suite plus the installed-example check passed (54). The new 17-build harness passed 16 checks, including rejecting mutations, unexpected sizes, missing dependencies, unsafe paths, scripts and global files on both host and receiver. Full native-port test sent **60/60** on real loopback, rebooted a disposable game copy, saw all 60 packages, **43 custom TSF registrations, 16 guns and 7 racks**, then restored the original empty mod list. The official 4.1.6 loopback test blocked a fresh guest, transferred 49 after preinstalling the required 13 unchanged locally, staged 62, and restored the original 13 without running the author’s scripts. This is not two-PC combat testing, a GPU visual check, or a research purchase/reward test.
