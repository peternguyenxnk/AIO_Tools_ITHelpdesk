<#
.SYNOPSIS
    P0 gate: every file Optimizer.csproj and Optimizer.Tests.csproj
    include must exist on disk AND be tracked by git; every .cs file
    under Optimizer\ and Optimizer.Tests\ must be included in its
    project (P1 extension, 2026-12-19: the test project links pure
    Optimizer sources, so an unstaged test file or linked helper is
    the same CS2001 trap).

.DESCRIPTION
    Prevention for the repeated CI failure CS2001 "source file not found"
    (2026-12-19, twice: 13 then 7 files existed locally but were never
    committed because per-batch `git add` scopes missed them). MSBuild on
    a clean CI checkout only sees tracked files, so an untracked csproj
    include is a guaranteed red build - this script fails fast, locally
    and in CI, listing each offending path and the exact `git add` line.

    Explicit paths only: this script never stages, commits or modifies
    anything, and never uses `git add .` / `git add -A`. Forbidden areas
    (01_OriginalSourceCode\, _backup_*\, config.js) are not scanned and
    must never be added to fix a failure here.

    Exit code: 0 = clean, 1 = problems listed, 2 = could not run
    (git/csproj not found).
#>
[CmdletBinding()]
param(
    # Repo root; defaults to the parent of this script's folder.
    [Parameter(Mandatory = $false)]
    [string] $RepoRoot
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = Split-Path -Parent $PSScriptRoot
}
$repoFull = [System.IO.Path]::GetFullPath($RepoRoot)
$csprojPath = Join-Path $repoFull 'Optimizer\Optimizer.csproj'
if (-not (Test-Path -LiteralPath $csprojPath -PathType Leaf)) {
    Write-Host "FAIL check-tracked-includes: csproj not found: $csprojPath"
    exit 2
}
$git = Get-Command git -ErrorAction SilentlyContinue
if ($null -eq $git) {
    Write-Host 'FAIL check-tracked-includes: git not found on PATH.'
    exit 2
}

# Tracked set, repo-relative with forward slashes (git's own format).
$script:tracked = @{}
$trackedLines = & git -C $repoFull ls-files
if ($LASTEXITCODE -ne 0) {
    Write-Host "FAIL check-tracked-includes: 'git ls-files' failed in $repoFull"
    exit 2
}
foreach ($line in $trackedLines) {
    if (-not [string]::IsNullOrWhiteSpace($line)) { $script:tracked[$line.Trim()] = $true }
}

$script:problems = New-Object System.Collections.Generic.List[string]
$script:includeCount = 0

# Legacy upstream forms intentionally excluded from Optimizer.csproj
# (not compiled; kept on disk for reference). The reverse check must
# not flag exactly these six - anything else unincluded still fails.
$script:legacyExcluded = @{
    'optimizer/forms/fileunlockform.cs' = $true
    'optimizer/forms/fileunlockform.designer.cs' = $true
    'optimizer/forms/splashform.cs' = $true
    'optimizer/forms/splashform.designer.cs' = $true
    'optimizer/forms/subform.cs' = $true
    'optimizer/forms/subform.designer.cs' = $true
}

function Test-ProjectIncludes {
    param(
        [string] $CsprojRelative,
        [string] $SourceDirRelative
    )
    $projPath = Join-Path $repoFull $CsprojRelative
    if (-not (Test-Path -LiteralPath $projPath -PathType Leaf)) {
        $script:problems.Add("MISSING project file (CS2001 on CI): $($CsprojRelative.Replace('\', '/'))")
        return
    }

    # csproj includes that name files (Compile/EmbeddedResource/None/Content).
    # Wildcards and MSBuild properties are reported, not silently skipped.
    [xml] $csproj = Get-Content -LiteralPath $projPath -Raw
    $includedCs = @{}
    foreach ($node in $csproj.SelectNodes('//*[local-name()="Compile" or local-name()="EmbeddedResource" or local-name()="None" or local-name()="Content"]')) {
        $include = $node.GetAttribute('Include')
        if ([string]::IsNullOrWhiteSpace($include)) { continue }
        $script:includeCount++
        if ($include.Contains('*') -or $include.Contains('$(')) {
            $script:problems.Add("wildcard/property include needs manual review: $include")
            continue
        }
        # Resolve relative to the project folder and normalise to
        # repo-relative (linked test includes use ..\Optimizer\...).
        $full = [System.IO.Path]::GetFullPath((Join-Path (Join-Path $repoFull $SourceDirRelative) $include))
        if (-not $full.StartsWith($repoFull, [System.StringComparison]::OrdinalIgnoreCase)) {
            $script:problems.Add("include escapes the repo (manual review): $include")
            continue
        }
        $relative = $full.Substring($repoFull.Length).TrimStart('\', '/').Replace('\', '/')
        if ($relative.ToLowerInvariant().EndsWith('.cs')) { $includedCs[$relative.ToLowerInvariant()] = $true }
        if (-not (Test-Path -LiteralPath $full -PathType Leaf)) {
            $script:problems.Add("MISSING on disk (CS2001 on CI): $relative")
        } elseif (-not $script:tracked.ContainsKey($relative)) {
            $script:problems.Add("UNTRACKED csproj include (CS2001 on CI): $relative")
        }
    }

    # Reverse check: a .cs file under the source dir that the csproj
    # does not include is dead code or a forgotten include.
    $sourceDir = Join-Path $repoFull $SourceDirRelative
    if (Test-Path -LiteralPath $sourceDir -PathType Container) {
        foreach ($file in (Get-ChildItem -LiteralPath $sourceDir -Filter '*.cs' -File -Recurse)) {
            $relative = $file.FullName.Substring($repoFull.Length).TrimStart('\', '/').Replace('\', '/')
            if ($relative -match '(^|/)(bin|obj)/') { continue }
            $lower = $relative.ToLowerInvariant()
            if ($script:legacyExcluded.ContainsKey($lower)) { continue }
            if (-not $includedCs.ContainsKey($lower)) {
                $script:problems.Add("NOT in csproj (forgotten include?): $relative")
            }
        }
    }
}

Test-ProjectIncludes 'Optimizer\Optimizer.csproj' 'Optimizer'
Test-ProjectIncludes 'Optimizer.Tests\Optimizer.Tests.csproj' 'Optimizer.Tests'

if ($script:problems.Count -gt 0) {
    Write-Host "FAIL check-tracked-includes: $($script:problems.Count) problem(s), $($script:includeCount) csproj includes checked."
    foreach ($problem in $script:problems) { Write-Host "  $problem" }
    Write-Host 'Fix by staging the exact paths above, for example:'
    Write-Host '  git add Optimizer/SelfTestHelper.cs'
    Write-Host 'Never git add . / git add -A, and never stage 01_OriginalSourceCode/, _backup_*/ or config.js.'
    exit 1
}
Write-Host "PASS check-tracked-includes: $($script:includeCount) csproj includes exist and are git-tracked; every Optimizer\*.cs and Optimizer.Tests\*.cs is included (6 legacy forms excluded)."
exit 0
