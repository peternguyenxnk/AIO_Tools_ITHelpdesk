<#
.SYNOPSIS
    Builds the AIO Tools IT Helpdesk release ZIP.

.DESCRIPTION
    Stages Optimizer.exe with the pinned official YARA engine at
    tools\yara64.exe, the rules\ pack, and the YARA BSD-3-Clause license.
    The YARA release asset is downloaded from the URL in
    tools\yara-release.json and must match the pinned SHA-256 before use.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $BuildOutputDir,

    [Parameter(Mandatory = $true)]
    [string] $PackageDir,

    [Parameter(Mandatory = $true)]
    [string] $ZipPath
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot = Split-Path -Parent $PSScriptRoot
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

    Copy-Item -LiteralPath $optimizerExe -Destination $packageFull
    Copy-Item -LiteralPath $optimizerConfig -Destination $packageFull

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
