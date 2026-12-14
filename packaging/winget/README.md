# Winget

Package id `andradev-io.capture-manager`, publisher "andradev.io", name "Capture Manager".

`manifests/a/andradev-io/capture-manager/0.0.0/` is a **template**, not a release: version `0.0.0`, the URL pattern of the Setup asset and a zero SHA256. No stable release exists at the moment (v2.0.0 was deleted with the rename on 2026-12-07; the pre-release v1.0.0-rc1 of 2026-12-08 is never sent to winget), so there are no real values to put in. The folder has the same path as in microsoft/winget-pkgs. It passes:

```powershell
winget validate --manifest packaging/winget/manifests/a/andradev-io/capture-manager/0.0.0
```

(`winget validate` reads every file in the folder it gets, so do not point it at `packaging/winget`: this README fails as YAML.)

## Installer facts

Velopack `Setup.exe` (`andradev-io.capture-manager-win-Setup.exe`), type `exe`, per-user (`Scope: user`), silent switch `--silent`, installs to `%LocalAppData%\andradev-io.capture-manager`. Uninstall entry: HKCU key `andradev-io.capture-manager` (`ProductCode`), `DisplayName` "Capture Manager", `Publisher` "andradev.io" (vpk `--packId` / `--packTitle` / `--packAuthors` in `release.yml`). `AppsAndFeaturesEntries` repeats them so winget matches the installed app. Self-contained: no runtime dependency.

## First submission (owner, once, after the first release)

**Done on 2026-12-14 for 1.0.0**: pull request `microsoft/winget-pkgs` 506488 (validation passed; check there whether it is merged). The steps stay for reference; `wingetcreate submit <filled folder>` without `--token` also works (it logs in through the browser). With `wingetcreate new`, type the identifier exactly `andradev-io.capture-manager`. The automatic update (`packages.yml`, job `winget`) is off until repository variable `WINGET_ENABLED=true` is set: set it once that pull request is merged.

1. Copy the template folder to `<version>/` (outside the repository or in a branch you do not merge), and fill in `PackageVersion` (three files), `InstallerUrl` (`.../releases/download/v<version>/andradev-io.capture-manager-win-Setup.exe`), `InstallerSha256` (printed by `packaging/sign-release.ps1` and in the Packages run summary), `ReleaseNotesUrl`, optionally `ReleaseDate`, and remove the `TEMPLATE` comments. Run `winget validate` on it.
2. Fork [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs).
3. Submit, either:
   - with wingetcreate (`winget install Microsoft.WingetCreate`):
     ```powershell
     wingetcreate submit --token <classic PAT> <filled folder>
     ```
     It pushes a branch to your fork and opens the pull request.
   - or by hand: copy the filled folder to `manifests/a/andradev-io/capture-manager/<version>/` in your fork, commit, open a pull request to microsoft/winget-pkgs (title e.g. "New package: andradev-io.capture-manager version <version>").
4. Sign the Microsoft CLA when the bot asks (comment `@microsoft-github-policy-service agree` on the pull request).
5. Wait for validation and moderator review. Answer comments on the pull request; until releases are code signed, expect SmartScreen / antivirus checks to be part of the review.

## Later versions (automatic)

`.github/workflows/packages.yml` runs for every published, non-prerelease `vX.Y.Z` release (see the comment at its top for how it is started) and calls `vedantmgoyal9/winget-releaser@v2` with identifier `andradev-io.capture-manager` and installers-regex `andradev-io\.capture-manager-win-Setup\.exe$`. It opens a pull request to microsoft/winget-pkgs based on the newest version already there. It only runs when:

- the secret `WINGET_TOKEN` is set: a **classic** PAT with `public_repo` and `workflow` scopes (winget-releaser README; `workflow` lets it sync the fork, without it sync the fork by hand when the action fails with `UpdateRef`). Fine-grained PATs are not supported.
- a fork of winget-pkgs exists under the repository owner (`andradev-io`), or under the account named in the repository variable `WINGET_FORK_USER`. The PAT's account must be able to push to that fork.
- at least one version is already in winget-pkgs (the first submission above).

Do not run the Packages workflow by hand for winget with the version of the manual first submission.
