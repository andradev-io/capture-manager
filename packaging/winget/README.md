# Winget

Package id `andradev.CaptureManager`, publisher "andradev.io", name "Capture Manager".

`manifests/a/andradev/CaptureManager/2.0.0/` holds the three manifests (version, installer, `locale.en-US`, ManifestVersion 1.12.0) for v2.0.0, with the real URL and SHA256 of the published `CodescoveryCaptureManager-win-Setup.exe`. The folder has the same path as in microsoft/winget-pkgs, so it is the first submission as it is. Check it with:

```powershell
winget validate --manifest packaging/winget/manifests/a/andradev/CaptureManager/2.0.0
```

(`winget validate` reads every file in the folder it gets, so do not point it at `packaging/winget`: this README fails as YAML.)

## Installer facts

Velopack `Setup.exe`, type `exe`, per-user (`Scope: user`), silent switch `--silent`, installs to `%LocalAppData%\CodescoveryCaptureManager`. Uninstall entry: HKCU key `CodescoveryCaptureManager` (`ProductCode`), `DisplayName` "Codescovery Capture Manager", `Publisher` "Codescovery" (vpk `--packTitle` / `--packAuthors`). These differ from the package name and publisher, so `AppsAndFeaturesEntries` lists them: winget needs them to match the installed app. Self-contained: no runtime dependency.

## First submission (owner, once)

1. Fork [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs).
2. Submit, either:
   - with wingetcreate (`winget install Microsoft.WingetCreate`):
     ```powershell
     wingetcreate submit --token <classic PAT> packaging/winget/manifests/a/andradev/CaptureManager/2.0.0
     ```
     It pushes a branch to your fork and opens the pull request.
   - or by hand: copy the folder to `manifests/a/andradev/CaptureManager/2.0.0/` in your fork, commit, open a pull request to microsoft/winget-pkgs (title e.g. "New package: andradev.CaptureManager version 2.0.0").
3. Sign the Microsoft CLA when the bot asks (comment `@microsoft-github-policy-service agree` on the pull request).
4. Wait for validation and moderator review. Answer comments on the pull request; the installer is not code signed, so expect SmartScreen / antivirus checks to be part of the review.

## Later versions (automatic)

`.github/workflows/packages.yml` runs for every published, non-prerelease `vX.Y.Z` release (see the comment at its top for how it is started) and calls `vedantmgoyal9/winget-releaser@v2`. It opens a pull request to microsoft/winget-pkgs based on the newest version already there. It only runs when:

- the secret `WINGET_TOKEN` is set: a **classic** PAT with `public_repo` and `workflow` scopes (winget-releaser README; `workflow` lets it sync the fork, without it sync the fork by hand when the action fails with `UpdateRef`). Fine-grained PATs are not supported.
- a fork of winget-pkgs exists under the repository owner (`andradev-io`), or under the account named in the repository variable `WINGET_FORK_USER`. The PAT's account must be able to push to that fork.
- at least one version is already in winget-pkgs (the first submission above).

Do not run the Packages workflow by hand for winget with tag `v2.0.0`: that version is the manual submission.
