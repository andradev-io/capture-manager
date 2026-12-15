$ErrorActionPreference = 'Stop'

# Runs Velopack's 'Update.exe --uninstall --silent' and removes its folder.
#
# Not Uninstall-ChocolateyPackage / Start-ChocolateyProcessAsAdmin: they
# redirect stdout/stderr and wait until both close. Update.exe ends by starting
# 'cmd /C choice /C Y /N /D Y /T 3 & rmdir /s /q <folder>' with our handles to
# delete its own folder, and 'choice /T 3' never times out while stdin is an
# idle pipe (Chocolatey over WinRM, as in the community verifier): the streams
# never close and Chocolatey hangs. So Update.exe gets a stdin that is closed at
# once (choice then fails at once and rmdir runs), keeps our stdout/stderr, and
# we wait for Update.exe alone.
function Invoke-CaptureManagerUninstall {
  param(
    [Parameter(Mandatory = $true)][string] $UpdateExe,
    [int] $TimeoutSeconds = 180
  )

  $UpdateExe = [System.IO.Path]::GetFullPath($UpdateExe)
  $psi = New-Object System.Diagnostics.ProcessStartInfo $UpdateExe, '--uninstall --silent'
  $psi.UseShellExecute = $false
  $psi.CreateNoWindow = $true
  $psi.RedirectStandardInput = $true
  $process = [System.Diagnostics.Process]::Start($psi)
  $process.StandardInput.Close()

  if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
    try { $process.Kill() } catch { }
    throw "Update.exe --uninstall did not finish within $TimeoutSeconds s and was stopped."
  }
  if ($process.ExitCode -ne 0) {
    throw "Update.exe --uninstall failed with exit code $($process.ExitCode)."
  }

  # Update.exe may still hold its own file for a moment, and its scheduled
  # rmdir may have run before it exited. Only ever delete the folder that
  # holds this Update.exe, and only when it is the app's install folder.
  $root = Split-Path -Parent $UpdateExe
  if ((Split-Path -Leaf $root) -ne 'andradev-io.capture-manager') {
    Write-Warning "Not removing '$root': not the Capture Manager install folder."
    return
  }
  $deadline = (Get-Date).AddSeconds(15)
  while (Test-Path -LiteralPath $root) {
    try {
      Remove-Item -LiteralPath $root -Recurse -Force
    }
    catch {
      if ((Get-Date) -gt $deadline) {
        Write-Warning "Could not remove '$root': $($_.Exception.Message)"
        return
      }
      Start-Sleep -Milliseconds 500
    }
  }
}

# The Velopack installer is per-user: its uninstall entry is in HKCU of the
# account that ran the install. Missing entry or Update.exe = already removed.
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\andradev-io.capture-manager'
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

Invoke-CaptureManagerUninstall -UpdateExe $updateExe
