# Chocolatey

Package id `capture-manager`, title "Capture Manager". The package holds no binaries: `tools/chocolateyinstall.ps1` downloads `andradev-io.capture-manager-win-Setup.exe` from the GitHub release, checks its SHA256 and runs it with `--silent`. `tools/chocolateyuninstall.ps1` runs `Update.exe --uninstall --silent` from the HKCU uninstall entry `andradev-io.capture-manager`, then removes that install folder, and does nothing if the app is already gone. It starts `Update.exe` itself instead of using `Uninstall-ChocolateyPackage`: Velopack's self-delete (`cmd /C choice /T 3 & rmdir`) never ends while stdin is an idle pipe (Chocolatey over WinRM) and the helper waits for the redirected streams it holds, which hung the moderator's verifier for 45 minutes (1.0.0 sent back, 2026-12-15; with this script it passed the verifier and was approved the same day). Keep stdin closed and do not wait on stdout/stderr.

`__VERSION__` and `__SHA256__` are placeholders filled by `.github/workflows/packages.yml` in a copy before `choco pack`; never commit filled values.

The installer is per-user: the app lands in `%LocalAppData%\andradev-io.capture-manager` and HKCU of the account that runs `choco` (with UAC elevation of your own account that is you; from another admin account, SYSTEM or a management agent it is that account). Uninstall must run as the same account.

## Owner setup (once)

1. Create an account on [community.chocolatey.org](https://community.chocolatey.org/) (the account that pushes becomes the package maintainer).
2. Copy the API key from the account page.
3. Add it as the repository secret `CHOCO_API_KEY`.
4. First push: run the Packages workflow by hand for an existing release (Actions > Packages > Run workflow, its tag, targets `chocolatey`), or wait for the next release. Prereleases are never sent to Chocolatey. The first version goes through the automated validator and verifier and then human moderation, which can take days; follow the package page and answer the moderator there. Done for 1.0.0: pushed 2026-12-14, sent back 2026-12-15 for the hanging uninstall, pushed again and approved the same day. Users install it with `choco install capture-manager`.

Later versions are pushed by `packages.yml` for every published, non-prerelease `vX.Y.Z` release; they are moderated too until the package is trusted.

## Test locally

```powershell
$work = Join-Path $env:TEMP 'choco-test'
Copy-Item packaging/chocolatey "$work/src" -Recurse
Remove-Item "$work/src/README.md"
$hash = (Get-FileHash <downloaded Setup.exe> -Algorithm SHA256).Hash
Get-ChildItem "$work/src" -Recurse -Include *.nuspec, *.ps1 | ForEach-Object {
  (Get-Content $_.FullName -Raw).Replace('__VERSION__', '<version>').Replace('__SHA256__', $hash) |
    Set-Content $_.FullName -NoNewline
}
choco pack "$work/src/capture-manager.nuspec" --outputdirectory "$work/out"
# Elevated shell, installs for the current account:
choco install capture-manager --source "$work/out" -y
choco uninstall capture-manager -y
```
