<#
.SYNOPSIS
    Signs, packs and publishes a Capture Manager release on the owner's PC.

.DESCRIPTION
    Releases are signed with a Certum "Open Source Code Signing in the Cloud"
    certificate. Its private key stays in Certum's cloud (SimplySign) and only
    shows up in Cert:\CurrentUser\My while SimplySign Desktop is logged in, so
    GitHub Actions cannot sign. With the repository variable LOCAL_SIGNING=true
    the Release workflow only builds and uploads the publish folder as the
    artifact "publish-<version>"; this script does the rest:

      1. Checks gh, dotnet, signtool and vpk (version pinned in release.yml).
      2. Picks the Certum code signing certificate.
      3. Finds the successful Release run for the tag, checks it built the
         tag's commit and downloads the publish artifact.
      4. Refuses if a published (non-draft) GitHub release exists for the tag.
      5. Downloads the previous release (delta packages; may fail).
      6. Runs "vpk pack" with the arguments of the "Pack" step of release.yml,
         plus --signParams (signtool via SimplySign).
      7. Verifies signature and timestamp of Setup.exe and of the main exe and
         Update.exe inside the portable zip.
      8. Prints the SHA256 of Setup.exe, asks for the tag, then uploads and
         publishes with "vpk upload github --publish" (plus --pre for a
         prerelease tag vX.Y.Z-<suffix>, e.g. v1.0.0-rc1).
      9. Prints a summary.

    -DryRun does everything that does not need the certificate: no signing, no
    verification, no upload, no prompt. Output goes to -WorkDir (default a new
    folder under %TEMP%), never into the repository.

.PARAMETER Tag
    Release tag, for example v2.1.0, or v1.0.0-rc1 for a prerelease.

.PARAMETER Thumbprint
    SHA1 thumbprint of the signing certificate in Cert:\CurrentUser\My.
    Optional when exactly one Certum code signing certificate is present.

.PARAMETER Repo
    GitHub repository (owner/name). Default andradev-io/capture-manager.

.PARAMETER TimestampUrl
    RFC 3161 timestamp server. Default http://time.certum.pl.

.PARAMETER WorkDir
    Empty or missing folder outside the repository for all output.
    Default: a new folder under %TEMP%.

.PARAMETER DryRun
    Build the packages without signing, verifying, asking or uploading.

.PARAMETER PublishDir
    Dry run only: use this local publish folder instead of the CI artifact
    (made with the same "dotnet publish" command as release.yml).

.EXAMPLE
    .\packaging\sign-release.ps1 -Tag v2.1.0

.EXAMPLE
    .\packaging\sign-release.ps1 -Tag v9.9.9 -DryRun -PublishDir $env:TEMP\cm-publish
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$Tag,

    [string]$Thumbprint,

    [string]$Repo = 'andradev-io/capture-manager',

    [string]$TimestampUrl = 'http://time.certum.pl',

    [string]$WorkDir,

    [switch]$DryRun,

    [string]$PublishDir
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2.0

$CodeSigningOid = '1.3.6.1.5.5.7.3.3'

function Write-Step {
    param([int]$Number, [string]$Text)
    Write-Host ''
    Write-Host ("== [{0}/9] {1}" -f $Number, $Text) -ForegroundColor Cyan
}

function Write-Info {
    param([string]$Text)
    Write-Host ('    ' + $Text)
}

# Runs a native program. stdout and stderr are kept apart; $Secret is masked
# in everything shown. Throws on a non-zero exit code unless -AllowFailure.
function Invoke-Native {
    param(
        [Parameter(Mandatory = $true)][string]$Exe,
        [string[]]$Arguments = @(),
        [string]$Secret,
        [switch]$AllowFailure,
        [switch]$Quiet,
        [string]$What
    )
    if (-not $What) { $What = Split-Path -Leaf $Exe }
    $stdout = New-Object System.Collections.Generic.List[string]
    $stderr = New-Object System.Collections.Generic.List[string]
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        & $Exe @Arguments 2>&1 | ForEach-Object {
            $isError = $_ -is [System.Management.Automation.ErrorRecord]
            $line = "$_"
            if ($Secret) { $line = $line.Replace($Secret, '***') }
            if ($isError) { $stderr.Add($line) } else { $stdout.Add($line) }
            if (-not $Quiet) { Write-Host ('    ' + $line) }
        }
        $code = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previous
    }
    if ($code -ne 0 -and -not $AllowFailure) {
        if ($Quiet) {
            foreach ($l in $stderr) { Write-Host ('    ' + $l) -ForegroundColor Yellow }
        }
        throw ("{0} failed (exit code {1})." -f $What, $code)
    }
    return New-Object PSObject -Property @{
        ExitCode = $code
        Stdout   = $stdout.ToArray()
        Stderr   = $stderr.ToArray()
    }
}

function ConvertFrom-NativeJson {
    param($Result)
    $text = ($Result.Stdout -join "`n").Trim()
    if (-not $text) { return $null }
    return ($text | ConvertFrom-Json)
}

function Find-SignTool {
    $kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    if (Test-Path -LiteralPath $kits) {
        $dirs = Get-ChildItem -LiteralPath $kits -Directory |
            Where-Object { $_.Name -match '^\d+\.\d+\.\d+\.\d+$' } |
            Sort-Object -Property @{ Expression = { [version]$_.Name } } -Descending
        foreach ($d in $dirs) {
            $candidate = Join-Path $d.FullName 'x64\signtool.exe'
            if (Test-Path -LiteralPath $candidate) { return $candidate }
        }
    }
    $cmd = Get-Command signtool.exe -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    return $null
}

function Get-Vpk {
    param([string]$Version)
    $list = Invoke-Native -Exe 'dotnet' -Arguments @('tool', 'list', '--global') -Quiet -What 'dotnet tool list'
    $installed = $null
    foreach ($line in $list.Stdout) {
        if ($line -match '^\s*vpk\s+(\S+)\s') { $installed = $Matches[1] }
    }
    if (-not $installed) {
        Write-Info ("vpk is not installed; installing vpk {0} as a dotnet global tool." -f $Version)
        Invoke-Native -Exe 'dotnet' -Arguments @('tool', 'install', '--global', 'vpk', '--version', $Version) -What 'dotnet tool install vpk' | Out-Null
    }
    elseif ($installed -ne $Version) {
        throw ("vpk {0} is installed but release.yml pins {1}. Run: dotnet tool update --global vpk --version {1}" -f $installed, $Version)
    }
    $path = Join-Path $env:USERPROFILE '.dotnet\tools\vpk.exe'
    if (Test-Path -LiteralPath $path) { return $path }
    $cmd = Get-Command vpk -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    throw 'vpk is installed but not found. Add %USERPROFILE%\.dotnet\tools to PATH.'
}

# Reads VPK_VERSION / PACK_ID (top-level env) and the "Pack" step arguments
# from release.yml, so the local pack cannot drift from the CI pack.
function Read-Workflow {
    param([string]$Path, [string]$Version, [string]$TagName)
    $lines = @(Get-Content -LiteralPath $Path -Encoding UTF8)

    $envVars = @{}
    $inEnv = $false
    foreach ($line in $lines) {
        if ($line -match '^env:\s*$') { $inEnv = $true; continue }
        if ($inEnv) {
            if ($line -match '^\s+([A-Za-z_][A-Za-z0-9_]*):\s*(\S.*?)\s*$') { $envVars[$Matches[1]] = $Matches[2]; continue }
            if ($line -match '^\S') { $inEnv = $false }
        }
    }
    foreach ($name in @('VPK_VERSION', 'PACK_ID')) {
        if (-not $envVars.ContainsKey($name)) { throw "$name not found in the env block of $Path." }
    }

    $start = -1
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match '^\s*-\s*name:\s*Pack\s*$') { $start = $i; break }
    }
    if ($start -lt 0) { throw "Step 'Pack' not found in $Path." }
    $runIndex = -1
    $runIndent = 0
    for ($i = $start + 1; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match '^\s*-\s') { break }
        if ($lines[$i] -match '^(\s*)run:\s*>-?\s*$') { $runIndex = $i; $runIndent = $Matches[1].Length; break }
    }
    if ($runIndex -lt 0) { throw "Step 'Pack' in $Path has no folded 'run: >' block." }
    $parts = @()
    for ($i = $runIndex + 1; $i -lt $lines.Count; $i++) {
        $line = $lines[$i]
        if ($line.Trim() -eq '') { break }
        $indent = $line.Length - $line.TrimStart().Length
        if ($indent -le $runIndent) { break }
        $parts += $line.Trim()
    }
    $command = $parts -join ' '

    foreach ($m in [regex]::Matches($command, '\$\{\{\s*([^}]+?)\s*\}\}')) {
        $expr = $m.Groups[1].Value
        $value = $null
        if ($expr -match '^env\.([A-Za-z_][A-Za-z0-9_]*)$' -and $envVars.ContainsKey($Matches[1])) { $value = $envVars[$Matches[1]] }
        elseif ($expr -eq 'steps.version.outputs.value') { $value = $Version }
        elseif ($expr -eq 'github.ref_name') { $value = $TagName }
        if ($null -eq $value) { throw "Cannot resolve '$($m.Value)' in the Pack step of $Path; update sign-release.ps1." }
        $command = $command.Replace($m.Value, $value)
    }

    $tokens = @()
    foreach ($m in [regex]::Matches($command, '"[^"]*"|\S+')) {
        $t = $m.Value
        if ($t.Length -ge 2 -and $t.StartsWith('"') -and $t.EndsWith('"')) { $t = $t.Substring(1, $t.Length - 2) }
        $tokens += $t
    }
    if ($tokens.Count -lt 3 -or $tokens[0] -ne 'vpk' -or $tokens[1] -ne 'pack') {
        throw "The Pack step of $Path does not start with 'vpk pack'."
    }

    return New-Object PSObject -Property @{
        VpkVersion = $envVars['VPK_VERSION']
        PackId     = $envVars['PACK_ID']
        PackArgs   = $tokens[2..($tokens.Count - 1)]
        Command    = $command
    }
}

function Get-OptionValue {
    param([string[]]$ArgList, [string]$Name)
    for ($i = 0; $i -lt $ArgList.Count - 1; $i++) {
        if ($ArgList[$i] -eq $Name) { return $ArgList[$i + 1] }
    }
    return $null
}

function Test-HasCodeSigningEku {
    param($Cert)
    foreach ($ext in $Cert.Extensions) {
        if ($ext -is [System.Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension]) {
            foreach ($oid in $ext.EnhancedKeyUsages) {
                if ($oid.Value -eq $CodeSigningOid) { return $true }
            }
        }
    }
    return $false
}

function Test-UsableCert {
    param($Cert)
    $now = Get-Date
    return ((Test-HasCodeSigningEku $Cert) -and $Cert.HasPrivateKey -and $Cert.NotBefore -le $now -and $Cert.NotAfter -gt $now)
}

# Returns a certificate, or $null (dry run) / throws (real run) with $Problem.
function Select-Certificate {
    param([string]$Requested, [bool]$IsDryRun)
    $problem = $null
    $cert = $null
    if ($Requested) {
        $clean = ($Requested -replace '\s', '').ToUpperInvariant()
        $cert = Get-Item -LiteralPath ("Cert:\CurrentUser\My\" + $clean) -ErrorAction SilentlyContinue
        if (-not $cert) {
            $problem = "Certificate $clean is not in Cert:\CurrentUser\My. Log in to SimplySign Desktop, then run again."
        }
        elseif (-not (Test-UsableCert $cert)) {
            $problem = "Certificate $clean is not usable for code signing (needs Code Signing EKU, a private key, and to be within its validity period)."
            $cert = $null
        }
        elseif ($cert.Issuer -notmatch 'Certum') {
            Write-Warning "Certificate $clean is not issued by Certum: $($cert.Issuer)"
        }
    }
    else {
        $found = @(Get-ChildItem -LiteralPath 'Cert:\CurrentUser\My' |
            Where-Object { $_.Issuer -match 'Certum' -and (Test-UsableCert $_) })
        if ($found.Count -eq 0) {
            $problem = 'No valid Certum code signing certificate with a private key in Cert:\CurrentUser\My. Log in to SimplySign Desktop, then run again.'
        }
        elseif ($found.Count -gt 1) {
            foreach ($c in $found) {
                Write-Info ("{0}  {1}  expires {2:yyyy-MM-dd}" -f $c.Thumbprint, $c.Subject, $c.NotAfter)
            }
            $problem = 'Several Certum code signing certificates found (listed above). Pass one with -Thumbprint.'
        }
        else {
            $cert = $found[0]
        }
    }
    if ($problem) {
        if ($IsDryRun) {
            Write-Warning ("Dry run, continuing without a certificate: " + $problem)
            return $null
        }
        throw $problem
    }
    Write-Info ("Subject:    " + $cert.Subject)
    Write-Info ("Issuer:     " + $cert.Issuer)
    Write-Info ("Expires:    " + $cert.NotAfter.ToString('yyyy-MM-dd HH:mm'))
    Write-Info ("Thumbprint: " + $cert.Thumbprint)
    return $cert
}

function Get-TagCommit {
    param([string]$RepoName, [string]$TagName)
    $ref = ConvertFrom-NativeJson (Invoke-Native -Exe 'gh' -Arguments @('api', "repos/$RepoName/git/ref/tags/$TagName") -Quiet -What "gh api git/ref/tags/$TagName")
    $obj = $ref.object
    $hops = 0
    while ($obj.type -eq 'tag') {
        # Annotated tag: follow the tag object to what it points at.
        $hops++
        if ($hops -gt 5) { throw "Tag ${TagName}: too many nested tag objects." }
        $tagObj = ConvertFrom-NativeJson (Invoke-Native -Exe 'gh' -Arguments @('api', "repos/$RepoName/git/tags/$($obj.sha)") -Quiet -What 'gh api git/tags')
        $obj = $tagObj.object
    }
    if ($obj.type -ne 'commit') { throw "Tag $TagName points at a $($obj.type), not a commit." }
    return $obj.sha
}

# Returns $null when there is no release for the tag, else the release (isDraft, url).
function Get-ExistingRelease {
    param([string]$RepoName, [string]$TagName)
    $r = Invoke-Native -Exe 'gh' -Arguments @('release', 'view', $TagName, '--repo', $RepoName, '--json', 'isDraft,url') -Quiet -AllowFailure -What 'gh release view'
    if ($r.ExitCode -eq 0) { return (ConvertFrom-NativeJson $r) }
    if (($r.Stderr -join ' ') -match 'release not found') { return $null }
    foreach ($l in $r.Stderr) { Write-Host ('    ' + $l) -ForegroundColor Yellow }
    throw "Could not check whether release $TagName exists (gh exit code $($r.ExitCode))."
}

function Assert-NoPublishedRelease {
    param([string]$RepoName, [string]$TagName, [bool]$IsDryRun)
    $release = Get-ExistingRelease -RepoName $RepoName -TagName $TagName
    if ($null -eq $release) {
        Write-Info "No GitHub release for $TagName yet."
        return
    }
    if ($release.isDraft) {
        Write-Warning "A draft release exists for $TagName ($($release.url)). vpk upload may refuse it; delete the draft on GitHub if it does."
        return
    }
    $msg = "Release $TagName is already published ($($release.url)). Refusing to overwrite a published release."
    if ($IsDryRun) { Write-Warning ("Dry run, continuing. A real run stops here: " + $msg); return }
    throw $msg
}

function Test-SignedFile {
    param([string]$SignTool, [string]$File, [string]$ExpectedThumbprint)
    Write-Info ("Verifying " + $File)
    $r = Invoke-Native -Exe $SignTool -Arguments @('verify', '/pa', '/v', $File) -Quiet -AllowFailure -What 'signtool verify'
    if ($r.ExitCode -ne 0) {
        foreach ($l in ($r.Stdout + $r.Stderr)) { Write-Host ('    ' + $l) -ForegroundColor Yellow }
        throw "signtool verify failed for $File (exit code $($r.ExitCode))."
    }
    if (($r.Stdout -join "`n") -notmatch 'The signature is timestamped') {
        throw "$File is signed but not timestamped."
    }
    $sig = Get-AuthenticodeSignature -LiteralPath $File
    if ($sig.Status -ne 'Valid') { throw "$File signature status is $($sig.Status)." }
    if ($sig.SignerCertificate.Thumbprint -ne $ExpectedThumbprint) {
        throw "$File is signed by $($sig.SignerCertificate.Thumbprint), expected $ExpectedThumbprint."
    }
    if ($null -eq $sig.TimeStamperCertificate) { throw "$File has no timestamp." }
    Write-Info ("  OK, signed by " + $sig.SignerCertificate.Subject + ", timestamped by " + $sig.TimeStamperCertificate.Subject)
}

# ---------------------------------------------------------------------------

$token = $null
try {
    if ($Tag -notmatch '^v(\d+\.\d+\.\d+)(-[0-9A-Za-z][0-9A-Za-z.-]*)?$') {
        throw "Tag must look like vX.Y.Z or vX.Y.Z-<suffix> (got '$Tag')."
    }
    $numericVersion = $Matches[1]
    $version = $Tag.Substring(1)
    # vX.Y.Z-<suffix> (e.g. v1.0.0-rc1): uploaded as a GitHub prerelease (--pre),
    # same test as release.yml (the tag contains '-').
    $isPrerelease = $Tag.Contains('-')
    $repoUrl = 'https://github.com/' + $Repo

    if ($PublishDir -and -not $DryRun) {
        throw '-PublishDir is only allowed with -DryRun: a release must be built by CI.'
    }

    $repoRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
    $workflowPath = Join-Path $repoRoot '.github\workflows\release.yml'

    if (-not $WorkDir) {
        $WorkDir = Join-Path $env:TEMP ('capture-manager-sign-{0}-{1}' -f $Tag, (Get-Date -Format 'yyyyMMdd-HHmmss'))
    }
    $WorkDir = [System.IO.Path]::GetFullPath($WorkDir)
    if ($WorkDir.StartsWith($repoRoot.TrimEnd('\') + '\', [System.StringComparison]::OrdinalIgnoreCase) -or $WorkDir -ieq $repoRoot) {
        throw "WorkDir must be outside the repository ($WorkDir)."
    }
    if (Test-Path -LiteralPath $WorkDir) {
        if (@(Get-ChildItem -LiteralPath $WorkDir -Force).Count -gt 0) { throw "WorkDir $WorkDir is not empty." }
    }
    else {
        New-Item -ItemType Directory -Path $WorkDir | Out-Null
    }
    $releasesDir = Join-Path $WorkDir 'Releases'

    if ($DryRun) {
        Write-Host "DRY RUN: nothing is signed, verified or uploaded." -ForegroundColor Yellow
    }
    Write-Host ("Tag {0}, version {1}, repo {2}" -f $Tag, $version, $Repo)
    if ($isPrerelease) {
        Write-Host 'Prerelease tag: uploaded with --pre (not Latest; never sent to Chocolatey or winget).' -ForegroundColor Yellow
    }
    Write-Host ("WorkDir: " + $WorkDir)

    # 1 ---------------------------------------------------------------------
    Write-Step 1 'Preconditions'
    $wf = Read-Workflow -Path $workflowPath -Version $version -TagName $Tag
    $packArgs = @($wf.PackArgs)
    $mainExe = Get-OptionValue -ArgList $packArgs -Name '--mainExe'
    $packVersion = Get-OptionValue -ArgList $packArgs -Name '--packVersion'
    if (-not $mainExe) { throw 'The Pack step has no --mainExe.' }
    if ($packVersion -ne $version) { throw "The Pack step resolves --packVersion to '$packVersion', expected '$version'." }
    foreach ($opt in @('--outputDir', '-o', '--signParams', '-n', '--signTemplate')) {
        if ($packArgs -contains $opt) { throw "The Pack step already has $opt; sign-release.ps1 sets it itself." }
    }
    Write-Info ("release.yml: VPK_VERSION {0}, PACK_ID {1}, mainExe {2}" -f $wf.VpkVersion, $wf.PackId, $mainExe)

    foreach ($tool in @('gh', 'dotnet')) {
        if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) { throw "$tool not found on PATH." }
    }
    Invoke-Native -Exe 'gh' -Arguments @('auth', 'status', '--hostname', 'github.com') -Quiet -What 'gh auth status (run gh auth login)' | Out-Null
    Write-Info 'gh: authenticated'
    $signTool = Find-SignTool
    if (-not $signTool) { throw 'signtool.exe not found. Install the Windows SDK (Signing Tools).' }
    Write-Info ("signtool: " + $signTool)
    $vpk = Get-Vpk -Version $wf.VpkVersion
    Write-Info ("vpk {0}: {1}" -f $wf.VpkVersion, $vpk)

    # 2 ---------------------------------------------------------------------
    Write-Step 2 'Signing certificate'
    $cert = Select-Certificate -Requested $Thumbprint -IsDryRun ([bool]$DryRun)

    # 3 ---------------------------------------------------------------------
    Write-Step 3 'CI build'
    $run = $null
    if ($PublishDir) {
        Write-Info 'Skipped (-PublishDir, dry run): using a local publish folder, no CI run or tag check.'
        $publishPath = (Resolve-Path -LiteralPath $PublishDir).Path
    }
    else {
        # "gh run list --branch <tag>" matches runs whose head ref is the tag
        # (tag pushes report the tag name as headBranch).
        $runs = ConvertFrom-NativeJson (Invoke-Native -Exe 'gh' -Arguments @(
                'run', 'list', '--repo', $Repo, '--workflow', 'release.yml', '--branch', $Tag, '--event', 'push',
                '--limit', '20', '--json', 'databaseId,status,conclusion,headSha,headBranch,url,createdAt') -Quiet -What 'gh run list')
        $runs = @($runs | Where-Object { $null -ne $_ -and $_.headBranch -eq $Tag } | Sort-Object -Property createdAt -Descending)
        if ($runs.Count -eq 0) { throw "No Release workflow run found for $Tag. Was the tag pushed?" }
        $run = $runs[0]
        Write-Info ("Run:      " + $run.url)
        Write-Info ("Head SHA: " + $run.headSha)
        if ($run.status -ne 'completed') { throw "The latest Release run for $Tag is still $($run.status). Wait for it to finish." }
        if ($run.conclusion -ne 'success') { throw "The latest Release run for $Tag ended with '$($run.conclusion)'. Refusing." }
        $tagSha = Get-TagCommit -RepoName $Repo -TagName $Tag
        Write-Info ("Tag commit: " + $tagSha)
        if ($tagSha -ne $run.headSha) { throw "The run built $($run.headSha) but $Tag points at $tagSha. Refusing." }

        $publishPath = Join-Path $WorkDir 'publish'
        $artifact = 'publish-' + $version
        $dl = Invoke-Native -Exe 'gh' -Arguments @('run', 'download', [string]$run.databaseId, '--repo', $Repo, '--name', $artifact, '--dir', $publishPath) -AllowFailure -What 'gh run download'
        if ($dl.ExitCode -ne 0) {
            throw "Could not download artifact $artifact from the run. It exists only when LOCAL_SIGNING=true and is kept 14 days."
        }
        Write-Info ("Downloaded " + $artifact + " to " + $publishPath)
    }
    $mainExePath = Join-Path $publishPath $mainExe
    if (-not (Test-Path -LiteralPath $mainExePath)) { throw "$mainExe not found in $publishPath." }
    $fileVersion = (Get-Item -LiteralPath $mainExePath).VersionInfo.FileVersion
    Write-Info ("{0} file version {1}" -f $mainExe, $fileVersion)
    if (-not ($fileVersion -eq $numericVersion -or $fileVersion.StartsWith($numericVersion + '.'))) {
        throw "$mainExe has file version $fileVersion, expected $numericVersion."
    }

    # 4 ---------------------------------------------------------------------
    Write-Step 4 'Existing GitHub release'
    Assert-NoPublishedRelease -RepoName $Repo -TagName $Tag -IsDryRun ([bool]$DryRun)

    # 5 ---------------------------------------------------------------------
    Write-Step 5 'Previous release (for delta packages)'
    $tokenResult = Invoke-Native -Exe 'gh' -Arguments @('auth', 'token') -Quiet -What 'gh auth token'
    $token = ($tokenResult.Stdout -join '').Trim()
    if (-not $token) { throw 'gh auth token returned nothing. Run gh auth login.' }
    $dlPrev = Invoke-Native -Exe $vpk -Arguments @('download', 'github', '--repoUrl', $repoUrl, '--token', $token, '--outputDir', $releasesDir) -Secret $token -AllowFailure -What 'vpk download github'
    if ($dlPrev.ExitCode -ne 0) { Write-Warning 'vpk download failed: no delta package this time (allowed).' }

    # 6 ---------------------------------------------------------------------
    Write-Step 6 'vpk pack'
    $finalArgs = @()
    for ($i = 0; $i -lt $packArgs.Count; $i++) {
        $a = $packArgs[$i]
        $finalArgs += $a
        if (($a -eq '--packDir' -or $a -eq '--icon') -and $i + 1 -lt $packArgs.Count) {
            $i++
            $value = $packArgs[$i]
            if ($a -eq '--packDir') { $value = $publishPath }
            elseif (-not [System.IO.Path]::IsPathRooted($value)) { $value = Join-Path $repoRoot ($value -replace '/', '\') }
            $finalArgs += $value
        }
    }
    $finalArgs += @('--outputDir', $releasesDir)
    if ($DryRun) {
        Write-Info 'Dry run: packing WITHOUT --signParams.'
    }
    else {
        $finalArgs += @('--signParams', ("/sha1 {0} /fd SHA256 /tr {1} /td SHA256" -f $cert.Thumbprint, $TimestampUrl))
    }
    Write-Info ('vpk pack ' + (($finalArgs | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }) -join ' '))
    Push-Location -LiteralPath $WorkDir
    try {
        Invoke-Native -Exe $vpk -Arguments (@('pack') + $finalArgs) -What 'vpk pack' | Out-Null
    }
    finally {
        Pop-Location
    }
    $setupExe = Join-Path $releasesDir ($wf.PackId + '-win-Setup.exe')
    $portableZip = Join-Path $releasesDir ($wf.PackId + '-win-Portable.zip')
    $fullNupkg = Join-Path $releasesDir ('{0}-{1}-full.nupkg' -f $wf.PackId, $version)
    $feed = Join-Path $releasesDir 'releases.win.json'
    foreach ($f in @($setupExe, $portableZip, $fullNupkg, $feed)) {
        if (-not (Test-Path -LiteralPath $f)) { throw "vpk pack did not produce $f." }
        Write-Info ("Produced " + $f)
    }

    # 7 ---------------------------------------------------------------------
    Write-Step 7 'Verify signatures'
    $portableDir = Join-Path $WorkDir 'verify-portable'
    Expand-Archive -LiteralPath $portableZip -DestinationPath $portableDir
    $portableFiles = @(Get-ChildItem -LiteralPath $portableDir -Recurse -File | Where-Object { $_.Name -eq $mainExe -or $_.Name -eq 'Update.exe' })
    if (@($portableFiles | Where-Object { $_.Name -eq $mainExe }).Count -eq 0) { throw "$mainExe not found in $portableZip." }
    if (@($portableFiles | Where-Object { $_.Name -eq 'Update.exe' }).Count -eq 0) { throw "Update.exe not found in $portableZip." }
    $toVerify = @($setupExe) + @($portableFiles | ForEach-Object { $_.FullName })
    if ($DryRun) {
        Write-Info 'Skipped (dry run). A real run verifies signature and timestamp of:'
        foreach ($f in $toVerify) {
            Write-Info ("  {0} (now: {1})" -f $f, (Get-AuthenticodeSignature -LiteralPath $f).Status)
        }
    }
    else {
        foreach ($f in $toVerify) { Test-SignedFile -SignTool $signTool -File $f -ExpectedThumbprint $cert.Thumbprint }
    }

    # 8 ---------------------------------------------------------------------
    Write-Step 8 'Publish'
    $sha256 = (Get-FileHash -LiteralPath $setupExe -Algorithm SHA256).Hash
    Write-Info ("SHA256 " + (Split-Path -Leaf $setupExe) + ": " + $sha256)
    $releaseUrl = $null
    if ($DryRun) {
        Write-Info 'Dry run: nothing uploaded, no confirmation asked.'
        if ($isPrerelease) { Write-Info 'A real run uploads with --publish --pre (GitHub prerelease).' }
    }
    else {
        Assert-NoPublishedRelease -RepoName $Repo -TagName $Tag -IsDryRun $false
        $answer = Read-Host ("Type the tag to publish ({0}); anything else cancels" -f $Tag)
        if ($answer -cne $Tag) {
            Write-Host 'Cancelled: nothing uploaded.' -ForegroundColor Yellow
            Write-Host ("Signed packages are in " + $releasesDir)
            exit 1
        }
        $uploadArgs = @('upload', 'github', '--repoUrl', $repoUrl, '--token', $token, '--publish')
        if ($isPrerelease) { $uploadArgs += '--pre' }
        $uploadArgs += @('--releaseName', ('v' + $version), '--tag', $Tag, '--outputDir', $releasesDir)
        Invoke-Native -Exe $vpk -Arguments $uploadArgs -Secret $token -What 'vpk upload github' | Out-Null
        $rel = Get-ExistingRelease -RepoName $Repo -TagName $Tag
        if ($rel) { $releaseUrl = $rel.url }
    }

    # 9 ---------------------------------------------------------------------
    Write-Step 9 'Summary'
    if ($DryRun) {
        Write-Host '    DRY RUN finished. Nothing was signed or uploaded.' -ForegroundColor Yellow
    }
    else {
        Write-Info 'Signed (vpk --signParams, verified above):'
        foreach ($f in $toVerify) { Write-Info ("  " + $f) }
        Write-Info '  plus the app binaries inside the nupkg packages'
        Write-Info ("Certificate: {0} ({1})" -f $cert.Subject, $cert.Thumbprint)
    }
    if ($run) { Write-Info ("CI run:   " + $run.url + " (" + $run.headSha + ")") }
    Write-Info ("Packages: " + $releasesDir)
    Write-Info ("Setup.exe SHA256: " + $sha256)
    if ($releaseUrl) { Write-Info ("Release:  " + $releaseUrl) }
    elseif (-not $DryRun) { Write-Info ("Release:  " + $repoUrl + '/releases/tag/' + $Tag) }
}
catch {
    Write-Host ''
    Write-Host ('FAILED: ' + $_.Exception.Message) -ForegroundColor Red
    exit 1
}
finally {
    $token = $null
}
