# End-to-end testing (no test projects exist)

`.claude/scripts/e2e-focus.ps1` drives the real app through Windows UI Automation (UIA): opens Notepad + the app, opens the picker, selects Notepad by search, Apply, then switches the foreground window and reads which overlay the capture window shows.

Run (Debug build, no other app instance running, Edge open for the focus script):

```bash
dotnet build src/Codescovery.CaptureManager.sln
powershell -File .claude/scripts/e2e-focus.ps1
```

Expected output: `0) … BLANK + NoFocus message` (nothing shown right after Apply), `A) … BLANK + NoFocus message`, `B) fixed=Notepad … CAPTURING`, `C) … BLANK + NoFocus message`.

## How it observes state
- Overlay text elements are in the UIA tree only while visible: `No selected window is focused` = blank view, `Share only the windows you choose` = nothing picked (first-run guide), neither = a window is being shown.
- It cannot see the composition visual itself (pixels); "CAPTURING" means "no overlay", inferred from `WindowCaptureService.IsCapturing()` driving `UpdateEmptyState()`.

## Gotchas learned
- The picker is an **owned** window: find it as a Window *descendant of the main window element*, not under the UIA root.
- Moving focus needs an Alt key tap before `SetForegroundWindow` (foreground lock).
- Make the script DPI aware (`SetProcessDPIAware`) before using UIA rectangles for real mouse clicks; the app may sit on a monitor with negative coordinates.
- A running app instance locks `bin\Debug` DLLs; build with `-p:OutDir=<other dir>` or close the app first. Stale instances caused a false "still captures unfocused windows" report once.

## Scripts
- `e2e-focus.ps1`: focus-follow, blank-on-unpicked, fallback modes (self-contained).
- `e2e-profiles.ps1`: save profile from picker, menu, `profiles.json`, restore + auto-apply after restart. Uses `CAPTURE_MANAGER_DATA_DIR` so real profiles are untouched.
- `e2e-lib.ps1`: shared UIA helpers (`Start-TestApp`, `Open-Picker-And-Select`, `Overlay-State`, `Get-Menu-Items`, …) for new scripts.

## Invite (`e2e-invite.ps1`)
Drives the Invite UI against the DEBUG-only `FakeRemoteShareService` (no network, no Worker). Debug build only: the fake is compiled out of Release.

```bash
dotnet build src/Codescovery.CaptureManager.sln -p:SkipWebBuild=true
powershell -File .claude/scripts/e2e-invite.ps1
```

The script starts its own app instance (`CAPTURE_MANAGER_FAKE_INVITE=1`, private `CAPTURE_MANAGER_DATA_DIR`, seeded `exitOnClose`), stops only that instance and prints PASS / FAIL per check, ending with `E2E INVITE: PASS`. It takes about 1.5 minutes because it follows the fake's timeline (see the header of `App/Remote/FakeRemoteShareService.cs`): Ana joins at 5 s, `<b>Bo</b>` (markup + direction override) at 8 s, Cy at 11 s, Dee at 14 s (Dee never connects); Reconnecting for 5 s every 20 s from 18 s; the first share lasts min(settings, 300 s), later shares 15 s.
Checks: Invite -> link / Copy / time left counting down; join prompt appears without taking foreground (main window focused first, real mouse click on Allow); Allow -> Watching; Deny; Remove; connect-failed message; status bar "Shared by link: N watching" and Reconnecting; Stop sharing -> state gone and exactly one `StopAsync(UserStopped)` in the log; expiry message once; Settings clamps (limit 1..10, lifetime 5..480); closing the window calls `StopAsync(AppClosing)` once.

Other fake switches (manual): `CAPTURE_MANAGER_FAKE_INVITE_AVAILABLE=0` (feature hidden, as under policy), `CAPTURE_MANAGER_FAKE_INVITE_ERROR=ServiceNotConfigured|ServiceUnreachable|ServiceRefused|DisabledByPolicy` (start error text), `CAPTURE_MANAGER_FAKE_INVITE_LIFETIME_SECONDS=<n>`. Without `CAPTURE_MANAGER_FAKE_INVITE=1` no Invite control exists anywhere.

Gotchas: the script assumes a mostly idle desktop. If you switch windows while it runs, the focus checks can fail (it retries focusing the app for a few seconds). The join prompt is a separate top-level window named `Join request` (not owned by the main window); the Invite panel is an owned window named `Invite`. Row buttons are found by name (`Allow Ana`, `Deny Ana`, `Remove Ana`), the status bar button's name is its text (`Invite` or `Shared by link: N watching`).

Unit tests: `dotnet test src/Codescovery.CaptureManager.sln` (xUnit, `src/Tests`).

- Settings are a window now (`SettingsButton` -> owned window `Settings`; nav items `GeneralNav` / `FocusNav` / `WebViewerNav` / `AboutNav`, fallback radios by name). `e2e-focus.ps1` was updated for it but NOT re-run after the change. The scripts start Notepad: Windows 11 Notepad restores its previous session, so close private files first.
