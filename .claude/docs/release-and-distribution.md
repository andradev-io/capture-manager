# Release & distribution

- **CI** `.github/workflows/ci.yml`: build on push to main + PRs (windows-latest, .NET 10 SDK). Second job `invite-worker` (ubuntu-latest, Node 22): `npm ci`, `npm run typecheck`, `npm test` in `src/Remote/invite-worker`.
- **Invite hand-shake Worker** is not part of the release: it is deployed to the owner's Cloudflare account by the workflow `deploy invite worker`, started by hand from `main` (invite-worker.md, "Deploy"); no push or release deploys it. Live at `https://cm.wk.andradev.io` since 2026-12-05 (app default); no release includes Invite yet. Notices: `THIRD-PARTY-NOTICES.md`. **A release that contains Invite must repeat the SIPSorcery licence notice (BSD-3-Clause plus its additional use restriction, as in the README "Licence notice") in its release notes** (owner decision 2026-12-05, known-issues 21).
- **CD** `.github/workflows/release.yml`: on tag `vX.Y.Z`:
  1. `dotnet publish` win-x64, **self-contained, single file** (`PublishSingleFile`, `IncludeNativeLibrariesForSelfExtract`). No .NET install needed. **No `EnableCompressionInSingleFile`**: see the table below.
  2. `vpk download github` (previous release, for delta packages; allowed to fail on first release).
  3. `vpk pack --runtime win-x64 --packAuthors Codescovery` (Velopack, tool pinned `VPK_VERSION`) -> `CodescoveryCaptureManager-win-Setup.exe`, `-win-Portable.zip`, full/delta `.nupkg`, `releases.win.json` in `Releases/`. Without `--runtime` vpk marks the package x86 (warning only).
  4. `vpk upload github --publish` -> GitHub Release for the tag.
  5. Optional Chocolatey push (secret `CHOCO_API_KEY`): installs the Setup.exe silently (`--silent`), checksum filled by workflow.
  6. Optional winget update (secret `WINGET_TOKEN`, `vedantmgoyal9/winget-releaser`); first version submitted manually (`packaging/winget/README.md`).
- Release a version: `git tag vX.Y.Z && git push origin vX.Y.Z`. The repo already has a 2021 release tagged `1.0.0` (no `v`, no Velopack files), so the next version must be above 1.0.0.
- **Update off-switch** (2026-12-07): `AppSettings.CheckForUpdates` (`checkForUpdates` in settings.json, default true, missing field = true), switch "Check for updates automatically" in Settings > General, read once at start. `UpdateCheckPolicy.ShouldCheck` (Domain/Updates) is asked in `UpdateService.StageUpdateAsync` before the `UpdateManager` exists: off means no network call for updates. Added because signing services ask for an off switch on anything sent unasked.
- **Auto-update** (Velopack, open source MIT): `Program.Main` runs `VelopackApp.Build()...Run()` first (handles install/update/uninstall hooks; the uninstall hook removes the "Start with Windows" Run entry); `App.xaml` is a `Page` (not `ApplicationDefinition`) so our `Main` is the entry. After the window shows, `Updates/UpdateService.StageUpdateAsync` checks `GithubSource` (repo releases), downloads, and applies when the app exits (`WaitExitThenApplyUpdates(update, silent: true, restart: false)`; never interrupts a stream, never reopens the app). Works for the Setup install **and** the portable zip (it ships `Update.exe`); a plain dev build skips. The outcome is written to the log (logging.md).
- `CAPTURE_MANAGER_UPDATE_SOURCE` (folder or http(s) URL with `releases.win.json` + packages) replaces the GitHub source: lets an update be tested without publishing.
- Updating package-manager installs: the app updates itself; winget/choco versions lag until their next publish, harmless.
- `global.json` pins SDK 10.0.401 temporarily because the .NET 11 RC SDK install needs a reboot; remove it when retargeting to net11 (and update ci/release `dotnet-version`).

## Tested locally on 2026-11-18 (same publish and pack commands as the workflow, vpk 1.2.161)
- `Setup.exe --silent`: exit 0, installs to `%LocalAppData%\CodescoveryCaptureManager` (`current\`, `Update.exe`), desktop + Start menu shortcuts, uninstall entry under HKCU (`DisplayName` Codescovery Capture Manager, `QuietUninstallString` = `Update.exe --uninstall --silent`). The app is **not** started by a silent install.
- Installed app runs (version from the package, web viewer answers 200).
- Update: 1.9.0 -> 1.9.1 through a 190 KB delta, and 1.9.1 -> 1.9.3 skipping a version. Downloaded at start, applied after the process ends, uninstall entry version updated.
- Against the real GitHub releases (only the 2021 release exists): "No update available", no error.
- Portable zip: runs, and checks for updates too.
- `Update.exe --uninstall --silent`: folder, shortcuts and uninstall entry removed; the Run entry is removed by our hook. `%AppData%\CodescoveryCaptureManager` (profiles, settings, logs) is left in place.
- `choco pack` of `packaging/chocolatey` with version and hash filled in: package built. `winget validate` of `packaging/winget` (three files): passes.

Single-file compression, measured (working set a few seconds after a hidden start):

| Build | exe on disk | Setup.exe | Memory |
|-------|-------------|-----------|--------|
| Dev build (not single file) | - | - | 235 MB |
| Single file, compressed | 80 MB | 84.8 MB | 367 MB |
| Single file, not compressed (current) | 191 MB | 86.9 MB | 200 to 221 MB |

Compression only saved disk space (the Velopack package is compressed anyway) and cost about 150 MB of memory.

Found and fixed by the test: the app reopened itself (window visible) after quitting when an update was pending; package marked x86; uninstall left the Run entry; publisher shown as the package id; winget template was one file and failed validation.

## First real release: v2.0.0 (2026-11-18)
- PR codescovery/capture-manager#1 merged into `main` (CI green on the PR and on `main`), then tag `v2.0.0` pushed on the merge commit. Chosen as 2.0.0, not 1.1.0: the app was largely rewritten since the 2021 release.
- Release workflow passed on its first run (run 44333731538): publish, `vpk download github` (nothing usable to download, step still green), pack, `vpk upload github --publish`, checksum. Release is public and marked Latest with `CodescoveryCaptureManager-win-Setup.exe` (86.9 MB), `-win-Portable.zip` (79.4 MB), `CodescoveryCaptureManager-2.0.0-full.nupkg`, `releases.win.json`, `RELEASES`.
- Chocolatey and winget steps were skipped: the repository has no `CHOCO_API_KEY` / `WINGET_TOKEN` secrets.
- Workflow warnings, not failures: `actions/checkout@v4`, `setup-dotnet@v4`, `setup-node@v4` target the deprecated Node 20 runtime (same in `ci.yml`); `App.Exit()` hides `Application.Exit` (`App.xaml.cs`).
- `main` requires one approving review and verified commit signatures (classic branch protection, admins not enforced). The branch commits were unsigned; the PR was merged by the repository admin.

## Not tested
- The published `Setup.exe` was not downloaded and installed (only the equivalent local build was). The update path against the real GitHub feed (2.0.0 -> next version, delta built from `vpk download github`) can only be seen with the next release.
- Chocolatey: `choco install` (needs the published download URL and an elevated shell), push, community moderation. There is no `chocolateyuninstall.ps1`; uninstall relies on Chocolatey's automatic uninstaller finding the HKCU entry.
- winget: a real `winget install` (local manifests need an admin setting), the first submission, the `winget-releaser` step.
- Installer UI (non-silent), SmartScreen / antivirus reaction to the unsigned Setup.exe (no code signing), install on a clean machine or another Windows user, update while the app is streaming, update when the app is closed by Windows shutdown.
- `Setup.exe --silent -- <app args>` crashes inside Velopack's setup (vpk 1.2.161, `EXE_ARGS` panic, process hangs): do not pass app arguments to the installer.

## Code signing (state 2026-12-07: nothing is signed)
- No release is signed. Route chosen by the owner on 2026-12-07: SignPath Foundation (free for open source, publisher "SignPath Foundation", application at `signpath.org/apply`). The application is not sent: the owner wants reputation first (0 stars, 19 downloads of v2.0.0 on that date; the form asks for proof the project is widely used or trusted). SIPSorcery's licence is not OSI-approved and must be disclosed if asked. Certum Open Source cloud certificate (about 49 EUR/year, no official GitHub Actions path) was set aside. Azure Artifact Signing (9.99 USD/month, publisher = the owner's verified identity) is not available, see next item.
- Azure Artifact Signing, checked 2026-12-07: the owner has a signing account (`andradev-io`, resource group `andradev.io`, Brazil South, Basic, billed monthly from creation) with the role "Artifact Signing Identity Verifier" assigned to the owner. Identity validations > Individuals > New identity > Public refuses a billing account in Brazil: "The country on this billing account is not currently supported for individual identity validation. Please select a billing account with a supported country." No validation was submitted, no certificate profile exists. Organization validation was not tried (Microsoft's list of supported countries does not include Brazil either). Unless that changes, the account cannot sign anything and only costs money.
- SignPath Foundation conditions read on 2026-12-07 (`signpath.org/terms`, marked draft) and where the project stands: reputation proof required (0 stars, 19 downloads of v2.0.0); OSI licence "for all components" (SIPSorcery in Invite is not OSI); privacy policy and an off switch for data sent unasked (done: `PRIVACY.md`, update off-switch); "Code signing policy" on home and download pages (done: `CODE_SIGNING.md`, README, site Install line and footer); same product name and version on every signed file (app exe and Domain dll: `Product` = "Capture Manager" from `src/Directory.Build.props`, version from `-p:Version`; Velopack's `Setup.exe` / `Update.exe` not checked); MFA for all members; every release signing approved by hand; GitHub-hosted runners only.
- `Product` is display metadata only: package id, install folder, `%AppData%` folder, Run entry and mutex names are literals, so existing installs are not affected. `vpk pack --packTitle` is still "Codescovery Capture Manager"; changing it may rename shortcuts and the uninstall entry on update: test locally before changing.
- Rehearsal project in the owner's SignPath organization (2026-12-07): `Capture Manager`, slug `capture-manager`, artifact configuration "Portable Executable"; self-signed certificate `capture-manager-test` (test signing, software key store, valid to 2027-12-07) and policy `test-signing` (owner as submitter and approver, self-approval allowed, no trusted build system or origin check); status VALID. No signing request sent yet; nothing signed with it is trusted by Windows.
- `PRIVACY.md` and `CODE_SIGNING.md` at the repository root are user-facing statements: change them in the same commit as any change to what the program sends (update check, Invite, issue report URL).
- Free and independent of signing, not done: GitHub artifact attestations in `release.yml`; winget and Chocolatey secrets and first submissions.
