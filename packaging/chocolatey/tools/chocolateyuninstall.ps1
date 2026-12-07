$ErrorActionPreference = 'Stop'

# The Velopack installer is per-user: its uninstall entry is in HKCU of the
# account that ran the install. Missing entry or Update.exe = already removed.
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\CodescoveryCaptureManager'
$updateExe = $null
$entry = Get-ItemProperty -LiteralPath $key -ErrorAction SilentlyContinue
if ($entry) {
  $quiet = $entry.PSObject.Properties['QuietUninstallString']
  $location = $entry.PSObject.Properties['InstallLocation']
  if ($quiet -and "$($quiet.Value)" -match '^\s*"([^"]+)"') {
    $updateExe = $Matches[1]
  }
  elseif ($location -and $location.Value) {
    $updateExe = Join-Path $location.Value 'Update.exe'
  }
}

if (-not $updateExe -or -not (Test-Path -LiteralPath $updateExe)) {
  Write-Warning "Capture Manager is not installed for user $env:USERNAME (no uninstall entry or Update.exe). Nothing to uninstall."
  return
}

$packageArgs = @{
  packageName    = $env:ChocolateyPackageName
  softwareName   = 'Codescovery Capture Manager'
  fileType       = 'exe'
  file           = $updateExe
  silentArgs     = '--uninstall --silent'
  validExitCodes = @(0)
}

Uninstall-ChocolateyPackage @packageArgs
