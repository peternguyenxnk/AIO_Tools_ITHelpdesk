<#
.SYNOPSIS
    Builds the AIO Tools IT Helpdesk release ZIP.

.DESCRIPTION
    Stages the build output under the owner published-name convention
    AIO_Helpdesk_<Version>.exe (for example AIO_Helpdesk_1.0.2.exe,
    AIO_Helpdesk_1.0.3.exe) with the pinned official YARA engine at
    tools\yara64.exe, the rules\ pack, and the YARA BSD-3-Clause license.
    The YARA release asset is downloaded from the URL in
    tools\yara-release.json and must match the pinned SHA-256 before use.

    Naming rules (packaging only - the csproj, assembly and project keep
    the Optimizer name, so MSBuild still produces Optimizer.exe):
      published exe    AIO_Helpdesk_<Version>.exe
      published config AIO_Helpdesk_<Version>.exe.config
      release ZIP      AIO_Helpdesk_<Version>.zip
    The .exe.config name is not cosmetic: .NET Framework loads the
    application configuration file named <executable name>.exe.config
    from the same directory as the executable (Microsoft Learn,
    "Configuring Apps by using Configuration Files"), so renaming the
    exe without renaming Optimizer.exe.config to match would silently
    stop the config from loading.

    <Version> is X.Y.Z. The single source of truth is version.txt in the
    repo root: -Version may be passed by CI (derived from the release
    tag, leading v stripped there and here), but when version.txt is
    present the two must match or packaging fails. Without -Version the
    version is read from version.txt.

    Backward-compatibility note: ZIPs published before this convention
    contained Optimizer.exe / Optimizer.exe.config. Scheduled tasks
    (weekly report / weekly YARA scan) registered by an older exe point
    at that old file name and path; after upgrading, re-create the task
    from the renamed exe (or keep the old folder) so Task Scheduler
    launches AIO_Helpdesk_<Version>.exe. Runtime code resolves its own
    path (Process.MainModule / AppDomain base directory), never a
    hard-coded Optimizer.exe name.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $BuildOutputDir,

    [Parameter(Mandatory = $true)]
    [string] $PackageDir,

    [Parameter(Mandatory = $true)]
    [string] $ZipPath,

    [Parameter(Mandatory = $false)]
    [string] $Version
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot = Split-Path -Parent $PSScriptRoot

# --- Version: single source of truth is version.txt -----------------------
# CI may pass -Version (from the release tag); a leading v/V is stripped
# (tag v1.0.3 -> version 1.0.3). The result must be X.Y.Z and, when
# version.txt exists, must equal it - a tag/version.txt mismatch fails
# packaging instead of publishing a misnamed ZIP.
$versionFilePath = Join-Path $repoRoot 'version.txt'
$fileVersion = $null
if (Test-Path -LiteralPath $versionFilePath -PathType Leaf) {
    $fileVersion = (Get-Content -LiteralPath $versionFilePath -Raw).Trim()
    if ($fileVersion -match '^[vV]') { $fileVersion = $fileVersion.Substring(1) }
}
$resolvedVersion = $null
if (-not [string]::IsNullOrWhiteSpace($Version)) {
    $resolvedVersion = $Version.Trim()
    if ($resolvedVersion -match '^[vV]') { $resolvedVersion = $resolvedVersion.Substring(1) }
} elseif (-not [string]::IsNullOrWhiteSpace($fileVersion)) {
    $resolvedVersion = $fileVersion
} else {
    throw 'No version available: pass -Version X.Y.Z or add version.txt to the repo root.'
}
if ($resolvedVersion -notmatch '^\d+\.\d+\.\d+$') {
    throw "Invalid version '$resolvedVersion'. Expected X.Y.Z (for example 1.0.3); a leading v on a tag is stripped, anything else is rejected."
}
if (-not [string]::IsNullOrWhiteSpace($fileVersion) -and $fileVersion -ne $resolvedVersion) {
    throw "Version mismatch: -Version/tag resolves to '$resolvedVersion' but version.txt says '$fileVersion'. version.txt is the single source of truth - fix the tag or version.txt before packaging."
}
$publishedExeName = "AIO_Helpdesk_$resolvedVersion.exe"
$publishedConfigName = "$publishedExeName.config"
$publishedZipName = "AIO_Helpdesk_$resolvedVersion.zip"
Write-Host "Published names for version $resolvedVersion : $publishedExeName, $publishedConfigName, $publishedZipName"

$manifestPath = Join-Path $repoRoot 'tools\yara-release.json'
$licensePath = Join-Path $repoRoot 'LICENSES\YARA-COPYING.txt'
$rulesDir = Join-Path $repoRoot 'rules'
$templateRule = Join-Path $rulesDir 'helpdesk_template.yar'

foreach ($required in @($manifestPath, $licensePath, $templateRule)) {
    if (-not (Test-Path -LiteralPath $required -PathType Leaf)) {
        throw "Required packaging file not found: $required"
    }
}

$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$buildOutputFull = [System.IO.Path]::GetFullPath($BuildOutputDir)
$packageFull = [System.IO.Path]::GetFullPath($PackageDir)
$zipFull = [System.IO.Path]::GetFullPath($ZipPath)
$repoFull = [System.IO.Path]::GetFullPath($repoRoot)

if ($packageFull -eq $repoFull -or $packageFull -eq [System.IO.Path]::GetPathRoot($packageFull)) {
    throw "Refusing to use unsafe package directory: $packageFull"
}

$zipLeaf = [System.IO.Path]::GetFileName($zipFull)
if ($zipLeaf -ne $publishedZipName) {
    throw "Release ZIP must be named '$publishedZipName' for version $resolvedVersion (got '$zipLeaf'). Pass -ZipPath ending in $publishedZipName."
}

$optimizerExe = Join-Path $buildOutputFull 'Optimizer.exe'
$optimizerConfig = Join-Path $buildOutputFull 'Optimizer.exe.config'
foreach ($required in @($optimizerExe, $optimizerConfig)) {
    if (-not (Test-Path -LiteralPath $required -PathType Leaf)) {
        throw "Build output not found: $required"
    }
}

$tempDir = Join-Path ([System.IO.Path]::GetTempPath()) ('aio-tools-yara-' + [System.Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tempDir | Out-Null

try {
    $assetPath = Join-Path $tempDir $manifest.asset
    Write-Host "Downloading pinned YARA $($manifest.version) asset: $($manifest.asset)"
    Invoke-WebRequest -Uri $manifest.url -OutFile $assetPath -UseBasicParsing

    $actualHash = (Get-FileHash -LiteralPath $assetPath -Algorithm SHA256).Hash.ToLowerInvariant()
    $expectedHash = ([string] $manifest.sha256).ToLowerInvariant()
    if ($actualHash -ne $expectedHash) {
        throw "YARA asset SHA-256 mismatch. Expected $expectedHash, got $actualHash."
    }
    Write-Host "YARA asset SHA-256 verified: $actualHash"

    $extractDir = Join-Path $tempDir 'extracted'
    Expand-Archive -LiteralPath $assetPath -DestinationPath $extractDir -Force
    $yaraExe = Get-ChildItem -LiteralPath $extractDir -Filter $manifest.executable -File -Recurse |
        Select-Object -First 1
    if ($null -eq $yaraExe) {
        throw "Executable '$($manifest.executable)' was not found in the pinned YARA asset."
    }

    if (Test-Path -LiteralPath $packageFull) {
        Remove-Item -LiteralPath $packageFull -Recurse -Force
    }
    New-Item -ItemType Directory -Path (Join-Path $packageFull 'tools') -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $packageFull 'rules') -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $packageFull 'LICENSES') -Force | Out-Null

    Copy-Item -LiteralPath $optimizerExe -Destination (Join-Path $packageFull $publishedExeName)
    Copy-Item -LiteralPath $optimizerConfig -Destination (Join-Path $packageFull $publishedConfigName)

    # Config name must follow the renamed exe or .NET Framework will
    # not load it; assert both published files and no build-name exe.
    foreach ($publishedName in @($publishedExeName, $publishedConfigName)) {
        if (-not (Test-Path -LiteralPath (Join-Path $packageFull $publishedName) -PathType Leaf)) {
            throw "Staged published file missing: $publishedName"
        }
    }
    if (Test-Path -LiteralPath (Join-Path $packageFull 'Optimizer.exe') -PathType Leaf) {
        throw 'Staging error: Optimizer.exe must not ship under the build-output name.'
    }

    $configExample = Join-Path $repoRoot 'config.example.js'
    if (Test-Path -LiteralPath $configExample -PathType Leaf) {
        Copy-Item -LiteralPath $configExample -Destination $packageFull
    }

    Copy-Item -LiteralPath $yaraExe.FullName -Destination (Join-Path $packageFull 'tools\yara64.exe')
    Copy-Item -LiteralPath $manifestPath -Destination (Join-Path $packageFull 'tools\yara-release.json')
    Copy-Item -Path (Join-Path $rulesDir '*') -Destination (Join-Path $packageFull 'rules') -Recurse -Force
    Copy-Item -LiteralPath $licensePath -Destination (Join-Path $packageFull 'LICENSES\YARA-COPYING.txt')

    $packagedYara = Join-Path $packageFull 'tools\yara64.exe'
    $packagedTemplate = Join-Path $packageFull 'rules\helpdesk_template.yar'
    foreach ($required in @($packagedYara, $packagedTemplate)) {
        if (-not (Test-Path -LiteralPath $required -PathType Leaf)) {
            throw "Packaged file missing: $required"
        }
    }

    $versionOutput = (& $packagedYara --version 2>&1 | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or $versionOutput -notmatch [regex]::Escape([string] $manifest.version)) {
        throw "Bundled YARA version check failed. Output: $versionOutput"
    }
    Write-Host "Bundled YARA version: $versionOutput"

    $probePath = Join-Path $tempDir 'yara-probe.empty'
    New-Item -ItemType File -Path $probePath | Out-Null
    & $packagedYara -N $packagedTemplate $probePath | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "Bundled template rule validation failed with exit code $LASTEXITCODE."
    }
    Write-Host 'Bundled template rule validated.'

    # SHA256SUMS is generated from the staged tree, so it lists the
    # published AIO_Helpdesk versioned exe/config names automatically.
    $hashLines = Get-ChildItem -LiteralPath $packageFull -File -Recurse |
        Sort-Object FullName |
        ForEach-Object {
            $relative = $_.FullName.Substring($packageFull.Length).TrimStart('\', '/').Replace('\', '/')
            $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
            "$hash  $relative"
        }
    Set-Content -LiteralPath (Join-Path $packageFull 'SHA256SUMS.txt') -Value $hashLines -Encoding ASCII

    $zipDir = Split-Path -Parent $zipFull
    if (-not [string]::IsNullOrWhiteSpace($zipDir)) {
        New-Item -ItemType Directory -Path $zipDir -Force | Out-Null
    }
    if (Test-Path -LiteralPath $zipFull) {
        Remove-Item -LiteralPath $zipFull -Force
    }
    Compress-Archive -Path (Join-Path $packageFull '*') -DestinationPath $zipFull -CompressionLevel Optimal

    Write-Host "Release package created: $zipFull"
    Get-ChildItem -LiteralPath $packageFull -File -Recurse |
        Sort-Object FullName |
        ForEach-Object { Write-Host ('  ' + $_.FullName.Substring($packageFull.Length).TrimStart('\', '/')) }
}
finally {
    if (Test-Path -LiteralPath $tempDir) {
        Remove-Item -LiteralPath $tempDir -Recurse -Force
    }
}
