# Wing Sync 0.7.12 preview UI verification

Use a **disposable game copy** and independent APPDATA / LOCALAPPDATA directories. These scripts are source-side test probes, excluded from the release archive. Never attach them to an active player installation or save. The flow probe changes only its fixture's language and sharing preferences; the local host listens on loopback and sends synthetic payloads.

## Layout regressions

Attach Source/ui-probe.gd as a separate test autoload in the isolated game, alongside ModSync/WingSync.gd. Set WING_UI_CAPTURE to a fresh screenshot directory. Set the fixture's ModSync/Data/language.txt to en or zh_CN, then launch the game with its native renderer and the desired window resolution. The probe exits nonzero on any layout assertion failure. It checks each required action's actual rectangle, the window bounds and fixed confirmation actions with a long, synthetic 48-package list.

Baseline v0.4.0-preview at 1280x800: F8 Close extended beyond 780 px; sharing dialog measured 608x4946; review measured 676x2604. V0.4.1-preview: 13/13 assertions at 1280x800 English and 13/13 at 960x540 Chinese. Scrolling lists, trust instructions, and footer buttons remain visible.

## Real UI flows

Build Source/build.cmd tests into a separate directory. Start SyncTests.exe loop-progress success, cancel, or broken on the same test machine. Each scenario must use an empty separate local cache. Attach Source/ui-flow-probe.gd instead of the geometry probe. Set WING_UI_FLOW to the matching mode and WING_UI_CAPTURE to the isolated image directory. The probe checks both language toggles, actual host preference Save/Cancel while offline, blocked review, the real review action and expected terminal state. Use a fresh profile between runs.

Real rendered verification of the packaged UI: 1920x1080 English success (601 downloaded JSON files from 602 ZIP entries, actual received bytes, MiB/s and ETA); 1280x800 Chinese cancel (server confirmed no payload request); 960x540 Chinese interrupted stream (actual progress and translated failure, no partial cache or live changes). Existing helper test suite: 81/81.

## WinForms Keep window

KeepLayoutProbe.cs is a test entry point, not part of the production build. Compile the same helper sources plus that file, using /main:WingSync.KeepLayoutProbe and references to System.Windows.Forms.dll and System.Drawing.dll in addition to the standard helper references. Prepare a disposable directory with an empty settings.cfg, mods directory, ModSync/Data directory, and wing-ui-fixture.flag file. Do not include NDIV.exe. Pass its path and en or zh_CN to the probe. It checks actual WinForms layout after setting a 620x460 client area, independently of installation code. Both languages passed all five button bounds checks and the language check. The separate permanent-install helper tests verify unchanged ZIP validation and explicit selection.

No two-PC multiplayer or third-party mod scripts were exercised in these UI tests.
