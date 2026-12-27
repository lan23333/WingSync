# NDIV 0.7.13-alpha compatibility

Wing Sync v0.4.7-preview is an exact-game-version update from v0.4.6-preview. The helper catalog and mod manifest checks and the in-game guard target 0.7.13. No protocol, synchronization limits, resource allowlists, UI layout, automatic-install or rollback rules changed. Packages explicitly tied to 0.7.12 remain rejected; do not relabel them. The earlier preview is still the matching build for 0.7.12.

## Official build and isolated testing

The official downloaded 0.7.13 Windows test-branch archive was 5,005,220,702 bytes (SHA-256 E4D637A18E1A5445436B4618E0713DD871CA609BA2CE6509013C6A4A83ECBBE1). 7-Zip 24.09 tested and extracted all 255 entries (192 files; 63 directories; 5,086,637,718 expanded bytes) with exit code 0 and “Everything is Ok.” The same ZIP64 “Headers Error” warning was reproduced on the previous official 0.7.12 archive, which also passed CRC testing. The 0.7.13 changelog is a fixes-only update. The modding kit content compared byte-for-byte with the previous official installation except its translation template (ndiv.pot). No downloaded third-party mod code was executed and no game files are distributed here.

Actual native startup identified 0.7.13-alpha (build 980d9d9+), Godot 4.7.2. The old v0.4.6 menu guard disabled itself on this build as intended, and the test helper rejected a 0.7.13-targeted fixture before the version bump. After the bump, these separate positive and negative checks passed:

| Checks | Passed |
| --- | ---: |
| Full helper regression with official bundled example | 95/95 |
| Synthetic loopback room-switch transaction | 15/15 |
| Real installed game menu, mouse clicks, empty room selection, responsive layout | 45/45 |
| Real native shortcut, persistence, invalid legacy preference | 41/41 |
| Real native live layer / room-switch guard | 15/15 |
| Real startup-based room switch across three game processes and two loopback hosts | 11/11 |

A synthetic cosmetic fixture left at exact 0.7.12 was independently skipped by the actual 0.7.13 native game. Rebuilding that *test fixture only* for 0.7.13 resulted in the final 15/15 live-switch pass.

The actual restart test applied host A's approved version, verified content digest, then selected a distinct host B through the recovery guard. Cancel preserved A. Restore and restart returned to the original local version, and B got an entirely fresh preview. Cancelling B made no changes. Original synthetic mod files and settings matched their SHA-256 values, including the exact enabled/order configuration; no recovery journal remained. New native screenshots show the unchanged launcher placement. The graphical test deliberately used OpenGL, and the room list was empty without any discovery or remote connection.

The tests used separate game directories and APPDATA/LOCALAPPDATA profiles. The version bump does not claim that every older mod runs with the game update, that community companion scripts are safe, or that a full third-party mod installation has been revalidated. Actual two-PC multiplayer, live combat, and manual third-party extension installation remain untested. Always fully restore any active temporary session with the matching old helper before upgrading.
