<#
.SYNOPSIS
    P0 gate: assert a packaged AIO Tools IT Helpdesk ZIP is shippable.

.DESCRIPTION
    Fails (exit 1, every problem listed) unless ALL of these hold:
      * ZIP name matches the naming rule for the mode:
        -Stamped  AIO_Helpdesk_<Version>_b<YYYYMMDD.HHmm>.<run>.zip
                  (CI/preview; UTC stamp + GitHub run number)
        -Clean    AIO_Helpdesk_<Version>.zip (GitHub Release asset)
        With neither switch, either pattern is accepted.
      * ZIP contains exactly the published layout:
        AIO_Helpdesk_<Version>.exe, AIO_Helpdesk_<Version>.exe.config,
        config.example.js, tools/yara64.exe, tools/yara-release.json,
        rules/helpdesk_template.yar (+ at least one rules/*.yar),
        LICENSES/YARA-COPYING.txt, LICENSES/PDFSHARP-MIT.txt,
        SHA256SUMS.txt, and the pinned PDFsharp-GDI 6.2.4 (MIT) DLL
        closure beside the exe (PdfSharp-gdi.dll + 10 dependency DLLs;
        6.5.0+ AGPL/commercial must never ship - see
        docs/PDF_LIBRARY_DECISION.md).
      * ZIP contains none of: Optimizer.exe (build name), config.js
        (secrets), _backup_* or 01_OriginalSourceCode (local-only).
      * SHA256SUMS.txt lists the published exe and the listed hash
        matches the exe bytes inside the ZIP.
      * The exe carries an embedded manifest requesting
        requireAdministrator (the app.manifest regression of 2026-12-19:
        manifest file existed but was not embedded, so the exe launched
        unelevated and failed silently). The manifest XML is stored as
        plain text in the PE manifest resource, so a byte search for
        'requireAdministrator' is a reliable gate; it is not a full
        PE resource parse and is documented as such.

    Read-only: never modifies the ZIP. Exit 0 = pass, 1 = problems,
    2 = could not run.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $ZipPath,

    [Parameter(Mandatory = $true)]
    [string] $Version,

    [Parameter(Mandatory = $false)]
    [switch] $Stamped,

    [Parameter(Mandatory = $false)]
    [switch] $Clean
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$version = $Version.Trim()
if ($version -match '^[vV]') { $version = $version.Substring(1) }
if ($version -notmatch '^\d+\.\d+\.\d+$') {
    Write-Host "FAIL verify-package: version must be X.Y.Z, got '$Version'."
    exit 2
}
if ($Stamped -and $Clean) {
    Write-Host 'FAIL verify-package: pass -Stamped or -Clean, not both.'
    exit 2
}
$zipFull = [System.IO.Path]::GetFullPath($ZipPath)
if (-not (Test-Path -LiteralPath $zipFull -PathType Leaf)) {
    Write-Host "FAIL verify-package: ZIP not found: $zipFull"
    exit 2
}

$problems = New-Object System.Collections.Generic.List[string]
$zipLeaf = [System.IO.Path]::GetFileName($zipFull)
$escapedVersion = [regex]::Escape($version)
$stampedPattern = "^AIO_Helpdesk_${escapedVersion}_b\d{8}\.\d{4}\.\d+\.zip$"
$cleanPattern = "^AIO_Helpdesk_${escapedVersion}\.zip$"
if ($Stamped -and $zipLeaf -notmatch $stampedPattern) {
    $problems.Add("ZIP name '$zipLeaf' is not build-stamped AIO_Helpdesk_${version}_b<YYYYMMDD.HHmm>.<run>.zip")
} elseif ($Clean -and $zipLeaf -notmatch $cleanPattern) {
    $problems.Add("ZIP name '$zipLeaf' is not the clean release name AIO_Helpdesk_${version}.zip")
} elseif (-not $Stamped -and -not $Clean -and
          $zipLeaf -notmatch $stampedPattern -and $zipLeaf -notmatch $cleanPattern) {
    $problems.Add("ZIP name '$zipLeaf' matches neither the stamped nor the clean naming rule for $version")
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::OpenRead($zipFull)
try {
    $names = @{}
    foreach ($entry in $archive.Entries) {
        $name = $entry.FullName.Replace('\', '/')
        if (-not $name.EndsWith('/')) { $names[$name] = $entry }
    }

    $exeName = "AIO_Helpdesk_${version}.exe"
    $required = @(
        $exeName,
        "$exeName.config",
        'config.example.js',
        'tools/yara64.exe',
        'tools/yara-release.json',
        'rules/helpdesk_template.yar',
        'LICENSES/YARA-COPYING.txt',
        'LICENSES/PDFSHARP-MIT.txt',
        'SHA256SUMS.txt',
        'PdfSharp-gdi.dll',
        'PdfSharp.Shared.dll',
        'PdfSharp.System.dll',
        'Microsoft.Extensions.Logging.Abstractions.dll',
        'Microsoft.Extensions.DependencyInjection.Abstractions.dll',
        'Microsoft.Bcl.AsyncInterfaces.dll',
        'System.Threading.Tasks.Extensions.dll',
        'System.Memory.dll',
        'System.Buffers.dll',
        'System.Numerics.Vectors.dll',
        'System.Runtime.CompilerServices.Unsafe.dll'
    )
    foreach ($name in $required) {
        if (-not $names.ContainsKey($name)) { $problems.Add("ZIP is missing required entry: $name") }
    }
    $ruleCount = @($names.Keys | Where-Object { $_ -match '^rules/[^/]+\.yara?$' }).Count
    if ($ruleCount -eq 0) { $problems.Add('ZIP contains no rules/*.yar entry') }

    foreach ($name in $names.Keys) {
        if ($name -eq 'Optimizer.exe' -or $name -eq 'Optimizer.exe.config') {
            $problems.Add("ZIP ships the build-output name (must be $exeName): $name")
        }
        if ($name -eq 'config.js' -or $name.EndsWith('/config.js')) {
            $problems.Add("ZIP contains config.js (secrets must never ship): $name")
        }
        if ($name -match '(^|/)_backup_' -or $name -match '(^|/)01_OriginalSourceCode/') {
            $problems.Add("ZIP contains a local-only path that must never ship: $name")
        }
    }

    # SHA256SUMS must list the published exe with a matching hash, and
    # the exe must carry the embedded requireAdministrator manifest.
    if ($names.ContainsKey($exeName)) {
        $exeEntry = $names[$exeName]
        $stream = $exeEntry.Open()
        try {
            $memory = New-Object System.IO.MemoryStream
            $stream.CopyTo($memory)
            $exeBytes = $memory.ToArray()
        } finally { $stream.Dispose() }

        $sha = [System.Security.Cryptography.SHA256]::Create()
        try { $exeHash = ([System.BitConverter]::ToString($sha.ComputeHash($exeBytes))).Replace('-', '').ToLowerInvariant() }
        finally { $sha.Dispose() }

        if ($names.ContainsKey('SHA256SUMS.txt')) {
            $sumsStream = $names['SHA256SUMS.txt'].Open()
            try {
                $reader = New-Object System.IO.StreamReader($sumsStream)
                $sumsText = $reader.ReadToEnd()
            } finally { $sumsStream.Dispose() }
            $listed = $null
            foreach ($line in ($sumsText -split "`r?`n")) {
                if ($line -match '^([0-9a-fA-F]{64})\s+\*?(.+)$' -and $Matches[2].Trim() -eq $exeName) {
                    $listed = $Matches[1].ToLowerInvariant()
                }
            }
            if ($null -eq $listed) {
                $problems.Add("SHA256SUMS.txt does not list $exeName")
            } elseif ($listed -ne $exeHash) {
                $problems.Add("SHA256SUMS.txt hash for $exeName does not match the exe inside the ZIP")
            }
        }

        $exeText = [System.Text.Encoding]::ASCII.GetString($exeBytes)
        if (-not $exeText.Contains('requireAdministrator')) {
            $problems.Add("$exeName has no embedded requireAdministrator manifest (check <ApplicationManifest>app.manifest</ApplicationManifest> in Optimizer.csproj)")
        }
    }
}
finally {
    $archive.Dispose()
}

if ($problems.Count -gt 0) {
    Write-Host "FAIL verify-package: $($problems.Count) problem(s) in $zipLeaf"
    foreach ($problem in $problems) { Write-Host "  $problem" }
    exit 1
}
Write-Host "PASS verify-package: $zipLeaf layout, naming, SHA256SUMS and embedded requireAdministrator manifest verified."
exit 0
