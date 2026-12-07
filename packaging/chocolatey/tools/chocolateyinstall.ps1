$ErrorActionPreference = 'Stop'

$packageArgs = @{
  packageName    = $env:ChocolateyPackageName
  softwareName   = 'Codescovery Capture Manager'
  fileType       = 'exe'
  url64bit       = 'https://github.com/andradev-io/capture-manager/releases/download/v__VERSION__/CodescoveryCaptureManager-win-Setup.exe'
  checksum64     = '__SHA256__'
  checksumType64 = 'sha256'
  silentArgs     = '--silent'
  validExitCodes = @(0)
}

Install-ChocolateyPackage @packageArgs
