# P3 repo-hygiene gate (Windows twin of pre-push-check.sh).
# Run before every push:  powershell -ExecutionPolicy Bypass -File scripts\pre-push-check.ps1
# It only READS git state: never stages, commits, pushes, or modifies
# anything, and never uses git add .
#
# Checks (FAIL = exit 1, fix before pushing):
#   1. Forbidden paths STAGED: 01_OriginalSourceCode/,
#      02_ProjectDocuments/, 00_Project_MGMT/, _backup_*/ and other
#      backup folders, config.js (config.example.js allowed),
#      bin/ obj/ package/, packaged ZIPs, *.pfx/*.key.
#      Forbidden paths already TRACKED are a WARN (owner decision:
#      git rm --cached <path>).
#   2. Tracked csproj includes (delegates to
#      scripts\check-tracked-includes.ps1 - CS2001 prevention).
#   3. Version consistency: version.txt (X.Y.Z) ==
#      AssemblyVersion/AssemblyFileVersion (X.Y.Z.0), CHANGELOG.md
#      has a [X.Y.Z] section.
#   4. .gitignore still covers the forbidden patterns.
#   5. PDFsharp pin stays 6.2.4 (last MIT) when packages.config exists.
# Hints: packaged /selftest (hover-catalog duplicates + EN/VN parity
# gated there) and Optimizer.Tests - docs\SMOKE_TEST.md,
# docs\REPO_HYGIENE.md.
# Exit: 0 clean (warnings allowed), 1 problems, 2 could not run.
param([string]$RepoRoot = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'

if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
    Write-Host 'FAIL pre-push-check: git not found on PATH.'
    exit 2
}
& git -C $RepoRoot rev-parse --is-inside-work-tree *> $null
if ($LASTEXITCODE -ne 0) {
    Write-Host "FAIL pre-push-check: not a git work tree: $RepoRoot"
    exit 2
}

$script:Problems = 0
$script:Warnings = 0

function Test-ForbiddenPath([string]$Path) {
    $p = $Path -replace '\\', '/'
    if ($p -eq 'config.example.js' -or $p.EndsWith('/config.example.js')) {
        return $false
    }
    $patterns = @(
        '01_OriginalSourceCode/*', '02_ProjectDocuments/*',
        '00_Project_MGMT/*', '_backup_*/*', '*/_backup_*/*',
        'backups/*', '*/backups/*', 'config.js', '*/config.js',
        'bin/*', '*/bin/*', 'obj/*', '*/obj/*',
        'package/*', '*/package/*',
        '*.zip', '*.pfx', '*.key', '*.suo', '*.user'
    )
    foreach ($pattern in $patterns) {
        if ($p -like $pattern) { return $true }
    }
    return $false
}

Write-Host '== 1. Forbidden paths staged / tracked'
$staged = @(& git -C $RepoRoot diff --cached --name-only)
if ($staged.Count -eq 0) {
    Write-Host '  (nothing staged - stage explicit paths first, never git add .)'
}
foreach ($path in $staged) {
    if ($path -and (Test-ForbiddenPath $path)) {
        Write-Host "  FORBIDDEN STAGED (unstage it): $path"
        $script:Problems++
    }
}
foreach ($path in @(& git -C $RepoRoot ls-files)) {
    if ($path -and (Test-ForbiddenPath $path)) {
        Write-Host "  WARN forbidden path already tracked (owner: git rm --cached): $path"
        $script:Warnings++
    }
}

Write-Host '== 2. Tracked csproj includes (CS2001 prevention)'
$includesScript = Join-Path $RepoRoot 'scripts\check-tracked-includes.ps1'
if (Test-Path $includesScript) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File $includesScript $RepoRoot
    if ($LASTEXITCODE -ne 0) { $script:Problems++ }
} else {
    Write-Host '  FAIL scripts\check-tracked-includes.ps1 missing'
    $script:Problems++
}

Write-Host '== 3. Version consistency'
$version = ''
$versionFile = Join-Path $RepoRoot 'version.txt'
if (Test-Path $versionFile) {
    $version = (Get-Content $versionFile -Raw).Trim()
}
if ($version -match '^\d+\.\d+\.\d+$') {
    Write-Host "  version.txt = $version"
} else {
    Write-Host "  FAIL version.txt missing or not X.Y.Z: '$version'"
    $script:Problems++
    $version = ''
}
if ($version) {
    $assemblyInfo = Join-Path $RepoRoot 'Optimizer\Properties\AssemblyInfo.cs'
    if (Test-Path $assemblyInfo) {
        $text = Get-Content $assemblyInfo -Raw
        foreach ($attr in @('AssemblyVersion', 'AssemblyFileVersion')) {
            if ($text.Contains("$attr(`"$version.0`")")) {
                Write-Host "  $attr = $version.0 OK"
            } else {
                Write-Host "  FAIL $attr is not $version.0 in Optimizer\Properties\AssemblyInfo.cs"
                $script:Problems++
            }
        }
    } else {
        Write-Host '  FAIL Optimizer\Properties\AssemblyInfo.cs missing'
        $script:Problems++
    }
    $changelog = Join-Path $RepoRoot 'CHANGELOG.md'
    if ((Test-Path $changelog) -and
        (Get-Content $changelog -Raw).Contains("[$version]")) {
        Write-Host "  CHANGELOG.md has [$version] section OK"
    } else {
        Write-Host "  FAIL CHANGELOG.md has no [$version] section"
        $script:Problems++
    }
}

Write-Host '== 4. .gitignore forbidden patterns'
$gitignore = Join-Path $RepoRoot '.gitignore'
if (Test-Path $gitignore) {
    $text = Get-Content $gitignore -Raw
    foreach ($pattern in @('01_OriginalSourceCode/', '02_ProjectDocuments/',
            '00_Project_MGMT/', '_backup_*/', 'config.js', '/package/')) {
        if ($text.Contains($pattern)) {
            Write-Host "  .gitignore covers $pattern OK"
        } else {
            Write-Host "  FAIL .gitignore does not cover $pattern"
            $script:Problems++
        }
    }
} else {
    Write-Host '  FAIL .gitignore missing'
    $script:Problems++
}

Write-Host '== 5. PDFsharp pin (MIT guard)'
$packagesConfig = Join-Path $RepoRoot 'Optimizer\packages.config'
if (Test-Path $packagesConfig) {
    if ((Get-Content $packagesConfig -Raw).Contains(
            'id="PDFsharp-GDI" version="6.2.4"')) {
        Write-Host '  PDFsharp-GDI 6.2.4 OK'
    } else {
        Write-Host '  FAIL PDFsharp-GDI is not pinned 6.2.4 (6.5+ is AGPL/commercial)'
        $script:Problems++
    }
} else {
    Write-Host '  (no Optimizer\packages.config - skipped)'
}

Write-Host '== Hints (manual gates, not checked here)'
Write-Host '  - Packaged selftest: AIO_Helpdesk_<Version>.exe /selftest'
Write-Host '    (hover-catalog duplicates + EN/VN parity + tools/rules; docs\SMOKE_TEST.md)'
Write-Host '  - Unit tests: Optimizer.Tests.exe .  (CI runs it before packaging)'
Write-Host '  - Commit name: Preview_<Version>_<Short change> (explicit paths, never git add .)'

if ($script:Problems -gt 0) {
    Write-Host "FAIL pre-push-check: $($script:Problems) problem(s), $($script:Warnings) warning(s). Fix before pushing."
    exit 1
}
Write-Host "PASS pre-push-check: no forbidden staged paths, includes tracked, version consistent ($($script:Warnings) warning(s))."
exit 0
