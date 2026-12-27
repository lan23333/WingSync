# Menu shortcut conflict regression

The report was that ResearchTree already uses F8 in the main menu. A read-only inspection of the locally available Xinba 4.1.6 package found the F8 toggle in NDIV_Research/Board.gd (lines 878, 1082 and 1122) without a Ctrl/Shift discriminator. Its separate lighting action uses Alt+F7. No third-party script was installed or executed. A modified F8 default would therefore still not be a safe separation.

NDIV 0.7.12's own README/FAQ/changelog document F1, F3–F6, F11 and F12 actions. A real native InputMap query on the official 0.7.12-alpha build e88dd6f+ found no actions bound to either F9 or F10, including logical and physical bindings. F9 is therefore the default. Wing Sync accepts only the six explicit choices listed in the README, exact modifiers, a press rather than a release, and no echo. Escape still closes modal windows. Its own F8 input is left unhandled where other listeners can receive it.

Verification in isolated Windows game copies and separate APPDATA/LOCALAPPDATA profiles, using official Godot 4.7.2; no original user game or save files opened:

- Unmodified 45a2f0b baseline: native probe had three expected failing assertions. F8 opened Wing Sync, F8 did not reach the unhandled-input listener and bare F9 did not open Wing Sync.
- Fixed runtime, fresh preference: 24/24 assertions passed, including actual Input.parse_input_event for the main menu, F8 delivered to a separate unhandled-input listener, F9 opens, the native selector fits, choosing Ctrl+F10 writes the preference, exact modifier matching, echo handling, the existing Keep worker and modal close behavior, and Escape.
- Fixed runtime restarted with the same isolated profile: 7/7 assertions passed; the selected Ctrl+F10 worked and plain F10/F9 did not activate it.
- Fixed runtime with an invalid manually written F8 preference: 7/7 assertions passed; safely fell back to default F9 without overwriting the invalid preference.
- All three fixed native probes exited 0. The existing complete helper suite with the optional built-in example exclusion passed 93/93; no failure.

Source/shortcut-probe.gd is test-only. In a disposable native game copy, install the freshly built ModSync folder and use a second test autoload of that script. Set WING_SHORTCUT_TEST to fresh, then reload in the same disposable profile, then invalid after putting the text F8 into that copy's ModSync/Data/menu-shortcut.txt. The test inspects the actual native InputMap and uses the engine's event path plus native Window.window_input signals. The original research-tree mod is deliberately not launched; this supports the verified separation of key handling, not a claim of full third-party runtime compatibility.
