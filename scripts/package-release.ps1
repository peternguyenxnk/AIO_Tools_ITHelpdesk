<#
.SYNOPSIS
    Builds the AIO Tools IT Helpdesk release ZIP.

.DESCRIPTION
    Stages the build output under the owner published-name convention
    AIO_Helpdesk_Tools_<Version>.exe (for example AIO_Helpdesk_Tools_1.0.1.exe)
    with the pinned official YARA engine at
    tools\yara64.exe, the rules\ pack (including pinned bundled
    YARA Forge Core under rules\packs\yara-forge-core, SHA-256
    verified against the GitHub-published digest), and licenses.
    The YARA release asset is downloaded from the URL in
    tools\yara-release.json and must match the pinned SHA-256 before use.
    The pinned PDFium native DLL (pdfium.dll, beside the exe) is likewise
    downloaded per tools\pdfium-release.json; both the NuGet package and
    the extracted DLL must match their pinned SHA-256 hashes, and its
    license notices ship in LICENSES\PDFIUM-LICENSES.txt.

    Naming rules (packaging only - the csproj, assembly and project keep
    the Optimizer name, so MSBuild still produces Optimizer.exe):
      published exe    AIO_Helpdesk_Tools_<Version>.exe        (always clean)
      published config AIO_Helpdesk_Tools_<Version>.exe.config (always clean)
      CI/preview ZIP   AIO_Helpdesk_Tools_<Version>_b<YYYYMMDD.HHmm>.<run>.zip
      release ZIP      AIO_Helpdesk_Tools_<Version>.zip        (clean, -CleanZipName)
    The build stamp is UTC (CI runners are UTC; local runs convert to
    UTC too, so names sort chronologically and never depend on the
    machine timezone). <run> is the GitHub Actions run number
    (github.run_number / GITHUB_RUN_NUMBER: unique per workflow run,
    increments each new run) so two builds in the same minute still
    get different download names. Example:
    AIO_Helpdesk_Tools_1.0.1_b20261219.0016.42.zip = v1.0.1, built
    2026-12-19 00:16 UTC, workflow run 42. The exe inside the ZIP
    keeps the clean published name; only the ZIP/artifact name is
    stamped. GitHub Release assets stay clean (-CleanZipName) so
    release download URLs are stable and predictable.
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
    contained Optimizer.exe / Optimizer.exe.config, then
    AIO_Helpdesk_<Version>.exe. Scheduled tasks
    (weekly report / weekly YARA scan) registered by an older exe point
    at that old file name and path; after upgrading, re-create the task
    from the renamed exe (or keep the old folder) so Task Scheduler
    launches AIO_Helpdesk_Tools_<Version>.exe. Runtime code resolves its own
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
    [string] $Version,

    # Build stamp for CI/preview ZIP names: YYYYMMDD.HHmm.<run number>
    # (UTC). CI passes it explicitly so the workflow artifact name and
    # the ZIP file name are identical. When omitted, $env:AIO_BUILD_STAMP
    # is used, else a stamp is generated from the current UTC time plus
    # $env:GITHUB_RUN_NUMBER when present (local runs get date.time only).
    [Parameter(Mandatory = $false)]
    [string] $BuildStamp,

    # GitHub Release mode: clean ZIP name AIO_Helpdesk_Tools_<Version>.zip
    # with no build stamp (stable release download name).
    [Parameter(Mandatory = $false)]
    [switch] $CleanZipName,

    # Also produce the portable ZIP next to the normal ZIP:
    # AIO_Helpdesk_Tools_<Version>_portable.zip (clean name) or with
    # the build stamp in CI/preview mode, plus a .sha256 sidecar.
    # The portable ZIP is the same staged tree plus portable.txt and
    # README-PORTABLE.txt; the normal ZIP is created first and is
    # not modified by this step.
    [Parameter(Mandatory = $false)]
    [switch] $IncludePortable
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot = Split-Path -Parent $PSScriptRoot

# --- Version: single source of truth is version.txt -----------------------
# CI may pass -Version (from the release tag); a leading v/V is stripped
# (tag v1.0.1 -> version 1.0.1). The result must be X.Y.Z and, when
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
    throw "Invalid version '$resolvedVersion'. Expected X.Y.Z (for example 1.0.1); a leading v on a tag is stripped, anything else is rejected."
}
if (-not [string]::IsNullOrWhiteSpace($fileVersion) -and $fileVersion -ne $resolvedVersion) {
    throw "Version mismatch: -Version/tag resolves to '$resolvedVersion' but version.txt says '$fileVersion'. version.txt is the single source of truth - fix the tag or version.txt before packaging."
}
$publishedExeName = "AIO_Helpdesk_Tools_$resolvedVersion.exe"
$publishedConfigName = "$publishedExeName.config"

# --- Build stamp: CI/preview ZIPs are stamped, release ZIP is clean ----
# Stamp format YYYYMMDD.HHmm.<run number>, always UTC. Resolution order:
# -BuildStamp parameter, then $env:AIO_BUILD_STAMP, then generated from
# the current UTC time (+ $env:GITHUB_RUN_NUMBER when CI provides it).
# -CleanZipName (GitHub Release) skips the stamp entirely.
$resolvedStamp = $null
if (-not $CleanZipName) {
    if (-not [string]::IsNullOrWhiteSpace($BuildStamp)) {
        $resolvedStamp = $BuildStamp.Trim()
    } elseif (-not [string]::IsNullOrWhiteSpace($env:AIO_BUILD_STAMP)) {
        $resolvedStamp = $env:AIO_BUILD_STAMP.Trim()
    } else {
        $resolvedStamp = (Get-Date).ToUniversalTime().ToString('yyyyMMdd.HHmm')
        if (-not [string]::IsNullOrWhiteSpace($env:GITHUB_RUN_NUMBER) -and $env:GITHUB_RUN_NUMBER.Trim() -match '^\d+$') {
            $resolvedStamp = "$resolvedStamp.$($env:GITHUB_RUN_NUMBER.Trim())"
        }
    }
    if ($resolvedStamp -notmatch '^\d{8}\.\d{4}(\.\d+)?$') {
        throw "Invalid build stamp '$resolvedStamp'. Expected YYYYMMDD.HHmm.<run number> in UTC (for example 20261219.0016.42), or pass -CleanZipName for a clean release ZIP name."
    }
}
if ($CleanZipName) {
    $publishedZipName = "AIO_Helpdesk_Tools_$resolvedVersion.zip"
} else {
    $publishedZipName = "AIO_Helpdesk_Tools_${resolvedVersion}_b${resolvedStamp}.zip"
}
Write-Host "Published names for version $resolvedVersion : $publishedExeName, $publishedConfigName, $publishedZipName" 

# PDFsharp-GDI is pinned to 6.2.4, the last MIT-licensed release.
# 6.5.0 and later are AGPL/commercial dual-licensed; fail packaging
# if the pin ever moves. (This guard lives here because the packaging
# script runs in both the CI and Release workflows.)
[xml] $packagesConfig = Get-Content -LiteralPath (Join-Path $repoRoot 'Optimizer\packages.config') -Raw
$pdfsharpPin = @($packagesConfig.packages.package | Where-Object { $_.id -eq 'PDFsharp-GDI' })
if ($pdfsharpPin.Count -ne 1 -or $pdfsharpPin[0].version -ne '6.2.4') {
    throw "PDFsharp-GDI must be pinned to exactly 6.2.4 (last MIT release); found: $($pdfsharpPin.version -join ', ')"
}
Write-Host 'PDFsharp-GDI pin verified: 6.2.4'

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

# Delete guard: $packageFull is recursively deleted below, so refuse
# anything that could wipe the repo, the build output, the ZIP location,
# a drive root, or a shallow/unrelated directory.
function Test-IsSameOrAncestor([string] $ancestor, [string] $path) {
    $a = $ancestor.TrimEnd('\', '/') + '\'
    $p = $path.TrimEnd('\', '/') + '\'
    return $p.StartsWith($a, [System.StringComparison]::OrdinalIgnoreCase)
}
$packageLeaf = [System.IO.Path]::GetFileName($packageFull.TrimEnd('\', '/'))
if ($packageFull -eq [System.IO.Path]::GetPathRoot($packageFull) -or
    (Test-IsSameOrAncestor $packageFull $repoFull) -or
    (Test-IsSameOrAncestor $packageFull $buildOutputFull) -or
    (Test-IsSameOrAncestor $packageFull $zipFull) -or
    ($packageFull.TrimEnd('\', '/').Split('\').Count -lt 3) -or
    ($packageLeaf -notmatch '^AIO_Helpdesk_Tools_\d+\.\d+\.\d+$' -and $packageLeaf -ne 'package')) {
    throw "Refusing to use unsafe package directory (it is recursively deleted): $packageFull. Use a dedicated folder named AIO_Helpdesk_Tools_<Version>."
}

$zipLeaf = [System.IO.Path]::GetFileName($zipFull)
if ($zipLeaf -ne $publishedZipName) {
    throw "ZIP must be named '$publishedZipName' for version $resolvedVersion (got '$zipLeaf'). Pass -ZipPath ending in $publishedZipName (CI/preview: stamped name with -BuildStamp; GitHub Release: clean name with -CleanZipName)."
}

$optimizerExe = Join-Path $buildOutputFull 'Optimizer.exe'
$optimizerConfig = Join-Path $buildOutputFull 'Optimizer.exe.config'
foreach ($required in @($optimizerExe, $optimizerConfig)) {
    if (-not (Test-Path -LiteralPath $required -PathType Leaf)) {
        throw "Build output not found: $required"
    }
}

# FileVersion must match version.txt, or the ZIP name would lie about
# the binary inside it.
$exeFileVersion = (Get-Item -LiteralPath $optimizerExe).VersionInfo.FileVersion
if ([string]::IsNullOrWhiteSpace($exeFileVersion) -or
    $exeFileVersion.Trim() -ne "$resolvedVersion.0") {
    throw "Optimizer.exe FileVersion '$exeFileVersion' does not match version.txt '$resolvedVersion.0'. Bump AssemblyInfo/version.txt together before packaging."
}
Write-Host "Optimizer.exe FileVersion verified: $exeFileVersion"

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

    # Bundled YARA Forge Core rules (offline out of the box): pinned
    # weekly release tag, downloaded from the official YARAHQ/yara-forge
    # GitHub release and verified against the SHA-256 digest GitHub
    # publishes for that exact asset (packaging fails if the API gives
    # no digest, the size/hash differ, or the pin drifts from
    # Constants.cs). Core is the highest-quality / lowest-false-positive
    # tier (~5k rules, ~1.7 MB ZIP at pin time). Per-rule upstream
    # licenses are retained in rule metadata (YARA Forge tool: GPL-3.0);
    # a NOTICE with source/tag/hash ships beside the rules and in
    # LICENSES. Staged as rules\packs\yara-forge-core with pack.json
    # ("bundled": true) so the app detects it offline; the in-app
    # catalog update path to a newer weekly release is unchanged and
    # backs this version up for rollback like any other pack update.
    $forgeTag = '20261213'
    $forgeAsset = 'yara-forge-rules-core.zip'
    $constantsSource = Get-Content -LiteralPath (Join-Path $repoRoot 'Optimizer\Constants.cs') -Raw
    if ($constantsSource -notmatch [regex]::Escape($forgeTag) -or
        $constantsSource -notmatch [regex]::Escape($forgeAsset)) {
        throw "YARA Forge pin drift: tag $forgeTag / asset $forgeAsset not pinned in Constants.cs."
    }
    $forgeHeaders = @{ 'User-Agent' = 'AIO-Tools-ITHelpdesk-Packaging'; 'Accept' = 'application/vnd.github+json' }
    if (-not [string]::IsNullOrWhiteSpace($env:GITHUB_TOKEN)) {
        $forgeHeaders['Authorization'] = "Bearer $env:GITHUB_TOKEN"
    }
    $forgeRelease = Invoke-RestMethod -Uri "https://api.github.com/repos/YARAHQ/yara-forge/releases/tags/$forgeTag" -Headers $forgeHeaders
    $forgeAssetInfo = @($forgeRelease.assets | Where-Object { $_.name -eq $forgeAsset })
    if ($forgeAssetInfo.Count -ne 1) {
        throw "YARA Forge asset '$forgeAsset' not found in pinned release $forgeTag."
    }
    $forgeDigest = [string] $forgeAssetInfo[0].digest
    if ($forgeDigest -notmatch '^sha256:([0-9a-fA-F]{64})$') {
        throw "GitHub published no SHA-256 digest for $forgeAsset ($forgeTag); refusing to bundle unverified rules."
    }
    $forgeExpectedHash = $Matches[1].ToLowerInvariant()
    $forgeExpectedSize = [long] $forgeAssetInfo[0].size
    if ($forgeExpectedSize -le 0 -or $forgeExpectedSize -gt 10MB) {
        throw "YARA Forge Core asset size $forgeExpectedSize is outside the expected 0-10 MB range."
    }
    $forgeZip = Join-Path $tempDir $forgeAsset
    Write-Host "Downloading pinned YARA Forge Core $forgeTag asset: $forgeAsset"
    Invoke-WebRequest -Uri $forgeAssetInfo[0].browser_download_url -OutFile $forgeZip -UseBasicParsing -Headers $forgeHeaders
    $forgeActualHash = (Get-FileHash -LiteralPath $forgeZip -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($forgeActualHash -ne $forgeExpectedHash) {
        throw "YARA Forge Core SHA-256 mismatch. Expected $forgeExpectedHash, got $forgeActualHash."
    }
    if ((Get-Item -LiteralPath $forgeZip).Length -ne $forgeExpectedSize) {
        throw "YARA Forge Core size mismatch for $forgeAsset."
    }
    Write-Host "YARA Forge Core $forgeTag SHA-256 verified: $forgeActualHash"
    $forgeExtract = Join-Path $tempDir 'yara-forge-core'
    Expand-Archive -LiteralPath $forgeZip -DestinationPath $forgeExtract -Force
    $forgePackDir = Join-Path $packageFull 'rules\packs\yara-forge-core'
    if (Test-Path -LiteralPath $forgePackDir) {
        Remove-Item -LiteralPath $forgePackDir -Recurse -Force
    }
    New-Item -ItemType Directory -Path $forgePackDir -Force | Out-Null
    $forgeFiles = @()
    foreach ($forgeFile in @(Get-ChildItem -LiteralPath $forgeExtract -File -Recurse)) {
        $forgeRel = $forgeFile.FullName.Substring($forgeExtract.Length).TrimStart('\', '/')
        if ($forgeFile.Extension -in @('.exe', '.dll', '.bat', '.cmd', '.ps1', '.vbs', '.js', '.jar', '.msi', '.com', '.scr')) {
            throw "YARA Forge Core asset contains an executable/script payload: $forgeRel"
        }
        $keepForge = $forgeFile.Extension -in @('.yar', '.yara') -or
            $forgeFile.Name -match '^(LICENSE|LICENCE|NOTICE|README|COPYING)'
        if (-not $keepForge) { continue }
        $forgeDest = Join-Path $forgePackDir $forgeRel
        New-Item -ItemType Directory -Path (Split-Path -Parent $forgeDest) -Force | Out-Null
        Copy-Item -LiteralPath $forgeFile.FullName -Destination $forgeDest
        if ($forgeFile.Extension -in @('.yar', '.yara')) {
            $forgeFiles += [ordered]@{
                path = $forgeRel.Replace('\', '/')
                sha256 = (Get-FileHash -LiteralPath $forgeDest -Algorithm SHA256).Hash.ToLowerInvariant()
            }
        }
    }
    if ($forgeFiles.Count -eq 0) {
        throw 'YARA Forge Core asset contained no .yar/.yara rule files.'
    }
    $forgeLicense = 'Per-rule upstream licenses retained in rule metadata (YARA Forge tool: GPL-3.0). Keep author/license metadata when sharing.'
    $forgeNotice = @"
YARA Forge Core rule pack (bundled)
===================================
Source: https://github.com/YARAHQ/yara-forge
Pinned release: $forgeTag
Asset: $forgeAsset
Asset SHA-256: $forgeActualHash
License: $forgeLicense
Core is the highest-quality, lowest-false-positive YARA Forge tier.
A YARA match is a clue, not proof of malware: legitimate tools can
match a rule (false positive). Verify before deleting anything.
Update in the app via Rule Pack Catalog, or replace this folder with
a newer verified pack.
"@
    Set-Content -LiteralPath (Join-Path $forgePackDir 'NOTICE.txt') -Value $forgeNotice -Encoding UTF8
    Set-Content -LiteralPath (Join-Path $packageFull 'LICENSES\YARA-FORGE-NOTICE.txt') -Value $forgeNotice -Encoding UTF8
    $forgePackJson = [ordered]@{
        id = 'yara-forge-core'
        name = 'YARA Forge Core (recommended)'
        version = $forgeTag
        family = 'yara-forge'
        sourceUrl = 'https://github.com/YARAHQ/yara-forge'
        license = $forgeLicense
        zipSha256 = $forgeActualHash
        installedUtc = [DateTime]::UtcNow.ToString('o')
        enabled = $true
        bundled = $true
        files = $forgeFiles
    } | ConvertTo-Json -Depth 4
    Set-Content -LiteralPath (Join-Path $forgePackDir 'pack.json') -Value $forgePackJson -Encoding UTF8
    Write-Host "Bundled YARA Forge Core $forgeTag staged: $($forgeFiles.Count) rule file(s) under rules\packs\yara-forge-core"

    # Portable Apps catalog (compact): UniKey + 7-Zip are bundled in
    # portable_apps; EVKey/Rime download on demand in the app; guides
    # and UltraViewer are link-only. Bundled files are downloaded from
    # the pinned official URLs in portable_apps/manifest.json and must
    # match the pinned SHA-256 (UniKeyNT.exe signature must also be
    # Valid) or packaging fails - same rule as the YARA asset above.
    $portableManifestPath = Join-Path $repoRoot 'portable_apps\manifest.json'
    if (-not (Test-Path -LiteralPath $portableManifestPath -PathType Leaf)) {
        throw "Required packaging file not found: $portableManifestPath"
    }
    $portableManifest = Get-Content -LiteralPath $portableManifestPath -Raw | ConvertFrom-Json
    # The app pins download hashes in PortableAppsCatalog.cs; the
    # manifest and the app must never drift apart.
    $catalogSource = Get-Content -LiteralPath (Join-Path $repoRoot 'Optimizer\PortableAppsCatalog.cs') -Raw
    foreach ($downloadItem in @($portableManifest.download)) {
        if ($catalogSource -notmatch [regex]::Escape([string] $downloadItem.sha256)) {
            throw "Portable Apps pin drift: $($downloadItem.id) SHA-256 in manifest.json is not pinned in PortableAppsCatalog.cs."
        }
        if ($catalogSource -notmatch [regex]::Escape([string] $downloadItem.url)) {
            throw "Portable Apps pin drift: $($downloadItem.id) URL in manifest.json is not pinned in PortableAppsCatalog.cs."
        }
    }
    $portableStage = Join-Path $packageFull 'portable_apps'
    New-Item -ItemType Directory -Path $portableStage -Force | Out-Null
    Copy-Item -LiteralPath $portableManifestPath -Destination (Join-Path $portableStage 'manifest.json')
    $portableTotal = 0
    foreach ($bundledItem in @($portableManifest.bundled)) {
        $bundledDownload = Join-Path $tempDir $bundledItem.file
        Write-Host "Downloading pinned Portable App $($bundledItem.name) $($bundledItem.version): $($bundledItem.file)"
        Invoke-WebRequest -Uri $bundledItem.url -OutFile $bundledDownload -UseBasicParsing
        $bundledHash = (Get-FileHash -LiteralPath $bundledDownload -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($bundledHash -ne ([string] $bundledItem.sha256).ToLowerInvariant()) {
            throw "Portable App $($bundledItem.id) SHA-256 mismatch. Expected $($bundledItem.sha256), got $bundledHash."
        }
        Write-Host "Portable App $($bundledItem.id) SHA-256 verified: $bundledHash"
        $portableTotal += (Get-Item -LiteralPath $bundledDownload).Length
        if ($bundledItem.id -eq 'unikey-win') {
            $unikeyStage = Join-Path $portableStage 'UniKey'
            Expand-Archive -LiteralPath $bundledDownload -DestinationPath $unikeyStage -Force
            $unikeyExe = Join-Path $unikeyStage 'UniKeyNT.exe'
            if (-not (Test-Path -LiteralPath $unikeyExe -PathType Leaf)) {
                throw 'UniKeyNT.exe was not found in the pinned UniKey ZIP.'
            }
            $unikeySignature = Get-AuthenticodeSignature -LiteralPath $unikeyExe
            if ($unikeySignature.Status -ne 'Valid') {
                throw "UniKeyNT.exe signature is not Valid (status: $($unikeySignature.Status)). Refusing to bundle."
            }
            Write-Host "UniKeyNT.exe signature verified: $($unikeySignature.SignerCertificate.Subject)"
        } elseif ($bundledItem.id -eq '7zip-win') {
            $sevenZipStage = Join-Path $portableStage '7-Zip'
            New-Item -ItemType Directory -Path $sevenZipStage -Force | Out-Null
            Copy-Item -LiteralPath $bundledDownload -Destination (Join-Path $sevenZipStage $bundledItem.file)
        } else {
            throw "Unknown bundled Portable App id in manifest.json: $($bundledItem.id)"
        }
        $noticeSource = Join-Path $repoRoot ($bundledItem.licenseNotice -replace '/', '\')
        if (-not (Test-Path -LiteralPath $noticeSource -PathType Leaf)) {
            throw "Required packaging file not found: $noticeSource"
        }
        Copy-Item -LiteralPath $noticeSource -Destination (Join-Path $packageFull ($bundledItem.licenseNotice -replace '/', '\'))
    }
    foreach ($stagedPortable in @(
        'portable_apps\manifest.json',
        'portable_apps\UniKey\UniKeyNT.exe',
        'portable_apps\UniKey\keymap.txt',
        'portable_apps\7-Zip\7z2606-x64.exe',
        'LICENSES\UNIKEY-NOTICE.txt',
        'LICENSES\7ZIP-LGPL-NOTICE.txt')) {
        if (-not (Test-Path -LiteralPath (Join-Path $packageFull $stagedPortable) -PathType Leaf)) {
            throw "Packaged Portable Apps file missing: $stagedPortable"
        }
    }
    Write-Host "Portable Apps bundled download total: $portableTotal bytes (UniKey + 7-Zip only)"

    # PDFsharp-GDI 6.2.4 (last MIT release; 6.5.0+ is AGPL/commercial,
    # never upgrade past 6.2.4) plus its NuGet dependency closure ship
    # as DLLs next to the exe, copied from the restored packages folder
    # so the ZIP contents do not depend on MSBuild copy-local behavior.
    $pdfDlls = @(
        'PDFsharp-GDI.6.2.4\lib\net462\PdfSharp-gdi.dll',
        'PDFsharp-GDI.6.2.4\lib\net462\PdfSharp.Shared.dll',
        'PDFsharp-GDI.6.2.4\lib\net462\PdfSharp.System.dll',
        'PDFsharp-GDI.6.2.4\lib\net462\PdfSharp.Cryptography.dll',
        'PDFsharp-GDI.6.2.4\lib\net462\PdfSharp.BarCodes-gdi.dll',
        'PDFsharp-GDI.6.2.4\lib\net462\PdfSharp.Charting-gdi.dll',
        'PDFsharp-GDI.6.2.4\lib\net462\PdfSharp.Quality-gdi.dll',
        'PDFsharp-GDI.6.2.4\lib\net462\PdfSharp.Snippets-gdi.dll',
        'PDFsharp-GDI.6.2.4\lib\net462\PdfSharp.WPFonts.dll',
        'Microsoft.Extensions.Logging.Abstractions.8.0.3\lib\net462\Microsoft.Extensions.Logging.Abstractions.dll',
        'Microsoft.Extensions.DependencyInjection.Abstractions.8.0.2\lib\net462\Microsoft.Extensions.DependencyInjection.Abstractions.dll',
        'Microsoft.Bcl.AsyncInterfaces.8.0.0\lib\net462\Microsoft.Bcl.AsyncInterfaces.dll',
        'System.Threading.Tasks.Extensions.4.5.4\lib\net461\System.Threading.Tasks.Extensions.dll',
        'System.Runtime.CompilerServices.Unsafe.4.5.3\lib\net461\System.Runtime.CompilerServices.Unsafe.dll',
        'System.Buffers.4.5.1\lib\net461\System.Buffers.dll',
        'System.Memory.4.5.5\lib\net461\System.Memory.dll',
        'System.Numerics.Vectors.4.4.0\lib\net46\System.Numerics.Vectors.dll',
        'System.Security.Cryptography.Pkcs.8.0.1\lib\net462\System.Security.Cryptography.Pkcs.dll'
    )
    foreach ($pdfDll in $pdfDlls) {
        $pdfDllSource = Join-Path $repoRoot (Join-Path 'packages' $pdfDll)
        if (-not (Test-Path -LiteralPath $pdfDllSource -PathType Leaf)) {
            throw "Bundled PDF DLL not found (run nuget restore first): $pdfDllSource"
        }
        Copy-Item -LiteralPath $pdfDllSource -Destination $packageFull
    }
    $pdfLicensePath = Join-Path $repoRoot 'LICENSES\PDFSHARP-MIT.txt'
    if (-not (Test-Path -LiteralPath $pdfLicensePath -PathType Leaf)) {
        throw "Required packaging file not found: $pdfLicensePath"
    }
    Copy-Item -LiteralPath $pdfLicensePath -Destination (Join-Path $packageFull 'LICENSES\PDFSHARP-MIT.txt')
    foreach ($pdfDll in $pdfDlls) {
        $stagedDll = Join-Path $packageFull ([System.IO.Path]::GetFileName($pdfDll))
        if (-not (Test-Path -LiteralPath $stagedDll -PathType Leaf)) {
            throw "Packaged PDF DLL missing: $stagedDll"
        }
    }

    # PDFium native renderer: pinned like YARA. Download the NuGet
    # package named in tools\pdfium-release.json, verify its SHA-256,
    # extract only the win-x64 pdfium.dll entry, verify the DLL's own
    # SHA-256, and stage it beside the exe with its license notices.
    $pdfiumManifestPath = Join-Path $repoRoot 'tools\pdfium-release.json'
    if (-not (Test-Path -LiteralPath $pdfiumManifestPath -PathType Leaf)) {
        throw "Required packaging file not found: $pdfiumManifestPath"
    }
    $pdfiumManifest = Get-Content -LiteralPath $pdfiumManifestPath -Raw | ConvertFrom-Json
    $pdfiumAssetPath = Join-Path $tempDir $pdfiumManifest.asset
    Write-Host "Downloading pinned PDFium $($pdfiumManifest.version) asset: $($pdfiumManifest.asset)"
    Invoke-WebRequest -Uri $pdfiumManifest.url -OutFile $pdfiumAssetPath -UseBasicParsing

    $pdfiumAssetHash = (Get-FileHash -LiteralPath $pdfiumAssetPath -Algorithm SHA256).Hash.ToLowerInvariant()
    $pdfiumExpectedAssetHash = ([string] $pdfiumManifest.sha256).ToLowerInvariant()
    if ($pdfiumAssetHash -ne $pdfiumExpectedAssetHash) {
        throw "PDFium asset SHA-256 mismatch. Expected $pdfiumExpectedAssetHash, got $pdfiumAssetHash."
    }
    Write-Host "PDFium asset SHA-256 verified: $pdfiumAssetHash"

    # A .nupkg is a ZIP archive; extract only the pinned DLL entry.
    # Entry paths inside the archive use forward slashes, exactly as
    # recorded in dllPathInPackage, so do not rewrite them to '\'.
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $pdfiumDllTempPath = Join-Path $tempDir 'pdfium.dll'
    $pdfiumArchive = [System.IO.Compression.ZipFile]::OpenRead($pdfiumAssetPath)
    try {
        $pdfiumEntry = $pdfiumArchive.GetEntry([string] $pdfiumManifest.dllPathInPackage)
        if ($null -eq $pdfiumEntry) {
            throw "PDFium DLL entry '$($pdfiumManifest.dllPathInPackage)' was not found in the pinned PDFium package."
        }
        [System.IO.Compression.ZipFileExtensions]::ExtractToFile($pdfiumEntry, $pdfiumDllTempPath, $true)
    }
    finally {
        $pdfiumArchive.Dispose()
    }

    $pdfiumDllHash = (Get-FileHash -LiteralPath $pdfiumDllTempPath -Algorithm SHA256).Hash.ToLowerInvariant()
    $pdfiumExpectedDllHash = ([string] $pdfiumManifest.dllSha256).ToLowerInvariant()
    if ($pdfiumDllHash -ne $pdfiumExpectedDllHash) {
        throw "PDFium DLL SHA-256 mismatch. Expected $pdfiumExpectedDllHash, got $pdfiumDllHash."
    }

    Copy-Item -LiteralPath $pdfiumDllTempPath -Destination (Join-Path $packageFull 'pdfium.dll')
    Copy-Item -LiteralPath $pdfiumManifestPath -Destination (Join-Path $packageFull 'tools\pdfium-release.json')
    $pdfiumLicensePath = Join-Path $repoRoot 'LICENSES\PDFIUM-LICENSES.txt'
    if (-not (Test-Path -LiteralPath $pdfiumLicensePath -PathType Leaf)) {
        throw "Required packaging file not found: $pdfiumLicensePath"
    }
    Copy-Item -LiteralPath $pdfiumLicensePath -Destination (Join-Path $packageFull 'LICENSES\PDFIUM-LICENSES.txt')
    foreach ($pdfiumStaged in @('pdfium.dll', 'LICENSES\PDFIUM-LICENSES.txt', 'tools\pdfium-release.json')) {
        if (-not (Test-Path -LiteralPath (Join-Path $packageFull $pdfiumStaged) -PathType Leaf)) {
            throw "Packaged PDFium file missing: $pdfiumStaged"
        }
    }
    Write-Host "PDFium $($pdfiumManifest.version) verified and staged: pdfium.dll (SHA-256 $pdfiumDllHash)"

    $packagedYara = Join-Path $packageFull 'tools\yara64.exe'
    $packagedTemplate = Join-Path $packageFull 'rules\helpdesk_template.yar'
    $packagedBaseline = Join-Path $packageFull 'rules\windows_baseline.yar'
    foreach ($required in @($packagedYara, $packagedTemplate, $packagedBaseline)) {
        if (-not (Test-Path -LiteralPath $required -PathType Leaf)) {
            throw "Packaged file missing: $required"
        }
    }

    $versionOutput = (& $packagedYara --version 2>&1 | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or $versionOutput -notmatch [regex]::Escape([string] $manifest.version)) {
        throw "Bundled YARA version check failed. Output: $versionOutput"
    }
    Write-Host "Bundled YARA version: $versionOutput"

    # Syntax guard (2026-12-19 owner error): the probe used to compile
    # only helpdesk_template.yar, so a syntax error in
    # windows_baseline.yar ("unexpected ==" in Baseline_PE_RWX_Section)
    # shipped and every scan ended Incomplete. Compile EVERY packaged
    # rule file with the bundled engine; any failure fails packaging.
    $probePath = Join-Path $tempDir 'yara-probe.empty'
    New-Item -ItemType File -Path $probePath | Out-Null
    $packagedRules = @(Get-ChildItem -LiteralPath (Join-Path $packageFull 'rules') -File -Recurse |
        Where-Object { $_.Extension -in @('.yar', '.yara') } |
        Sort-Object FullName)
    if ($packagedRules.Count -eq 0) {
        throw 'No packaged YARA rule files found under rules\.'
    }
    foreach ($ruleFile in $packagedRules) {
        $ruleOutput = (& $packagedYara -N $ruleFile.FullName $probePath 2>&1 | Out-String).Trim()
        if ($LASTEXITCODE -ne 0) {
            throw "Bundled YARA rule validation failed for $($ruleFile.Name) with exit code $LASTEXITCODE. Output: $ruleOutput"
        }
        Write-Host "Bundled YARA rule validated: $($ruleFile.Name)"
    }

    # Combined compile: scans load every enabled rule together, so a
    # duplicate rule name between the bundled YARA Forge Core pack and
    # the shipped template/baseline must fail packaging, not the scan.
    $combinedArgs = @('-N') + @($packagedRules | ForEach-Object { $_.FullName }) + @($probePath)
    $combinedOutput = (& $packagedYara @combinedArgs 2>&1 | Out-String).Trim()
    if ($LASTEXITCODE -ne 0) {
        throw "Bundled YARA combined rule validation failed with exit code $LASTEXITCODE. Output: $combinedOutput"
    }
    Write-Host 'Bundled YARA rules validated together (no duplicate rule names).'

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

    if ($IncludePortable) {
        # Portable ZIP: identical staged tree plus the portable.txt
        # marker (app keeps settings/logs in Data\ beside the exe)
        # and a short readme. Built from a copy so the normal staged
        # tree and ZIP above stay untouched.
        if ($CleanZipName) {
            $portableZipName = "AIO_Helpdesk_Tools_${resolvedVersion}_portable.zip"
        } else {
            $portableZipName = "AIO_Helpdesk_Tools_${resolvedVersion}_b${resolvedStamp}_portable.zip"
        }
        $portableStage = Join-Path $tempDir 'portable-stage'
        New-Item -ItemType Directory -Path $portableStage | Out-Null
        Copy-Item -Path (Join-Path $packageFull '*') -Destination $portableStage -Recurse -Force
        Set-Content -LiteralPath (Join-Path $portableStage 'portable.txt') -Encoding ASCII -Value @(
            'AIO Tools IT Helpdesk - portable mode marker.',
            'While this file sits next to the executable, settings, logs and',
            'other app data are kept in the Data folder beside the exe',
            'instead of ProgramData. Delete this file to use the standard',
            'ProgramData location again.'
        )
        Set-Content -LiteralPath (Join-Path $portableStage 'README-PORTABLE.txt') -Encoding ASCII -Value @(
            "AIO Tools IT Helpdesk $resolvedVersion - Portable",
            '',
            '1. Extract this ZIP to any folder (USB drive works).',
            '2. Run the AIO_Helpdesk_Tools exe inside; approve the',
            '   Administrator (UAC) prompt - the app needs admin rights.',
            '3. Settings, logs and app data stay in the Data folder next',
            '   to the exe (portable.txt enables this). Nothing is',
            '   installed; delete the folder to remove the app and its data.',
            '4. Verify downloads with SHA256SUMS.txt inside this ZIP and',
            '   the .sha256 file published next to the ZIP.',
            'Note: the exe is not code-signed, so Windows SmartScreen may',
            'warn on first run. Scheduled tasks created from this folder',
            'point at this path; recreate them if you move the folder.'
        )
        # Regenerate sums for the portable tree (adds marker/readme).
        $portableHashLines = Get-ChildItem -LiteralPath $portableStage -File -Recurse |
            Where-Object { $_.Name -ne 'SHA256SUMS.txt' } |
            Sort-Object FullName |
            ForEach-Object {
                $relative = $_.FullName.Substring($portableStage.Length).TrimStart('\', '/').Replace('\', '/')
                $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
                "$hash  $relative"
            }
        Set-Content -LiteralPath (Join-Path $portableStage 'SHA256SUMS.txt') -Value $portableHashLines -Encoding ASCII

        $portableZipFull = Join-Path $zipDir $portableZipName
        if (Test-Path -LiteralPath $portableZipFull) {
            Remove-Item -LiteralPath $portableZipFull -Force
        }
        Compress-Archive -Path (Join-Path $portableStage '*') -DestinationPath $portableZipFull -CompressionLevel Optimal
        $portableHash = (Get-FileHash -LiteralPath $portableZipFull -Algorithm SHA256).Hash.ToLowerInvariant()
        Set-Content -LiteralPath "$portableZipFull.sha256" -Encoding ASCII -Value "$portableHash  $portableZipName"
        Write-Host "Portable package created: $portableZipFull"
        Write-Host "Portable SHA-256: $portableHash"
    }
}
finally {
    if (Test-Path -LiteralPath $tempDir) {
        Remove-Item -LiteralPath $tempDir -Recurse -Force
    }
}
