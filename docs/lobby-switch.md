# Lobby switching safety (0.7.12-alpha)

The original 0.4.2 menu integration allowed a new native Join while the previous host's live layer remained prepared or while its native connection was still in flight. It also bypassed synchronization whenever the game had resumed from a restart or a recovery journal existed.

The corrected path restores the exact pre-sync live layers before preparing another room, including relay and vanilla fallbacks. If the previous native join has not yet resolved, it waits rather than stacking another join. The user can still choose the exact prepared direct room and use the game's own multiplayer compatibility checks; the prepared destination is consumed on join. Manual edits to prepared live layers require Reset session first. A failed restoration keeps the snapshot and blocks continuing until restoration succeeds or NDIV is restarted.

For startup/restart sync, the new room requires a second confirmation: **Restore & restart**. The old controller exits its game, restores the original temporary-file journal with the existing verification/rollback and closed-game guards, then opens a clean main menu. Select the new room and review its mods again; the next destination and credentials are not stored or auto-joined. A stranded journal without its controller presents an explicit Exit/Restore setup/manual restart path. Cancel leaves the previous setup unchanged. Failed rollback does not launch another game. A recognized one-time journal-key decision is consumed only by the current controller; no addresses/passwords are logged.

An installed mod with the same ID but a different host version is reviewed, moved to backup only for the approved restart transaction, and restored byte-for-byte at the previous path. Other conflicting/excluded relevant data or TSF packages are temporarily disabled according to host load order; local pure cosmetics remain. Missing local-only content blocks confirmation. No permanent overwrites or automatic Keep installations. Session-only hot layers do not persist across a game process restart. The native multiplayer compatibility check remains the authority; this does not hook private connection recovery logic or bypass game authentication.

See the synthetic loopback tests and local isolated native probe. Actual two-PC gameplay is outside this verification.
## Scenario guide

| Situation | What Wing Sync does |
| --- | --- |
| A was synced live; you choose B | Restores the exact pre-A live stack before preparing B. If A's native connection is unresolved, wait or leave it; select B again. |
| A was synced by restarting NDIV; you choose B | Explicit **Restore & restart**: exit, restore original files/order, then reopen a clean main menu. Select B again and review its mods; never auto-joins B. |
| Prior controller is gone, or recovery fails | Close NDIV, use **NDIV-ModSync.exe → Restore setup**, resolve any changed/conflicting paths and restart manually. Never overwrites a conflicting recovery destination or launches after a failed automatic restore. |
| Exact installed MOD (same ID/version/content hash) | Reuses the local file, no download. Native JOIN retains the game's compatibility check. |
| Different digest/version of same ID | Preview shows local replacement. Verified B files are staged after approval; original ZIP/folder is backed up for the temporary transaction and restored to its prior path/order. |
| Different IDs, overlapping data/TSF resources | Excluded local relevant MODs are listed as temporarily disabled; approved host order determines precedence among required MODs (last wins). Independent purely cosmetic MODs stay enabled, not accidentally treated as gameplay data. |
| Missing / mismatched local-only MOD | Blocks confirmation. Obtain the exact compatible copy from a trusted source; no forced replacement or unsafe transfer. |
| Previously downloaded mods | Revalidate and reuse matching cache; still review changes. Cache is not a permanent installation. |
| Cancel or transfer/verification failure | No new host changes; on live switching, old temporary layers were already restored. Cancel restart-recovery prompt to keep A. Failed restoration blocks new sync and preserves recovery material. |
| Keep downloads | Explicitly select and approve files/destination; game install only after exit. Export/manager checks dependencies and conflicts; not auto-enabled or permanently installed by joining. |
| Native JOIN / Sync Mod | JOIN remains native; Sync Mod reviews a direct host and returns to machine selection. Join the exact prepared destination. Relay or unavailable-service native fallback only after previous temporary setup restored. |
| Host vs guest | Host explicitly chooses which mods to share; guest reviews and verifies temporary mods. No bypass of native authority, authentication or multiplayer compatibility checks. |

No destination credentials are retained for the next room; reselecting B after a clean restart is intentional. Session-only hot layers do not persist across process restarts. Saved progress/loadouts are not rolled back. If the same address/port is reused by a different host, native compatibility still applies. Actual two-PC multiplayer has not been validated.

[中文场景说明](lobby-switch.zh-CN.md)。

Verification in a separate 0.7.12-alpha (e88dd6f+) installation: 93 existing helper checks, 15 new synthetic transaction checks, 15 final native live-layer/guard checks, and 11 checks over three actual native starts (local v1 + independent cosmetic → approved A v2 → restore/reopen → fresh B review and cancellation). The two synthetic hosts used loopback addresses only. The native compatibility handoff was observed through an isolated test callback; actual internet/LAN multiplayer was not tested.
