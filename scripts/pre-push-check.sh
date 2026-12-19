#!/usr/bin/env bash
# P3 repo-hygiene gate (macOS/Linux twin of pre-push-check.ps1).
# Run before every push. It only READS git state: never stages,
# commits, pushes, or modifies anything, and never uses git add .
#
# Checks (FAIL = exit 1, fix before pushing):
#   1. Forbidden paths STAGED for commit: 01_OriginalSourceCode/,
#      02_ProjectDocuments/, 00_Project_MGMT/, _backup_*/ and other
#      backup folders, config.js (config.example.js is allowed),
#      bin/ obj/ package/ build output, packaged ZIPs, *.pfx/*.key.
#      Forbidden paths already TRACKED are a WARN (owner decision:
#      git rm --cached <path>), because this script must not rewrite
#      history or unstage the owner's work by itself.
#   2. Tracked csproj includes (delegates to
#      scripts/check-tracked-includes.sh - the CS2001 prevention).
#   3. Version consistency: version.txt (X.Y.Z) ==
#      AssemblyVersion/AssemblyFileVersion (X.Y.Z.0) in
#      Optimizer/Properties/AssemblyInfo.cs, and CHANGELOG.md has a
#      [X.Y.Z] section.
#   4. .gitignore still covers the forbidden patterns.
#   5. PDFsharp pin stays 6.2.4 (last MIT; see
#      docs/PDF_LIBRARY_DECISION.md) when packages.config exists.
# Hints (not failures): packaged /selftest (hover-catalog duplicates
# + EN/VN parity are gated there) and Optimizer.Tests - see
# docs/SMOKE_TEST.md and docs/REPO_HYGIENE.md.
# Exit: 0 clean (warnings allowed), 1 problems, 2 could not run.
set -u

script_dir="$(cd "$(dirname "$0")" && pwd)"
repo_root="${1:-$(dirname "$script_dir")}"

if ! command -v git >/dev/null 2>&1; then
  echo "FAIL pre-push-check: git not found on PATH."
  exit 2
fi
if ! git -C "$repo_root" rev-parse --is-inside-work-tree >/dev/null 2>&1; then
  echo "FAIL pre-push-check: not a git work tree: $repo_root"
  exit 2
fi

problems=0
warnings=0

is_forbidden() {
  # $1 = repo-relative path, forward slashes
  case "$1" in
    config.example.js|*/config.example.js) return 1 ;;
  esac
  case "$1" in
    01_OriginalSourceCode/*|02_ProjectDocuments/*|00_Project_MGMT/*) return 0 ;;
    _backup_*/*|*/_backup_*/*|backups/*|*/backups/*) return 0 ;;
    config.js|*/config.js) return 0 ;;
    bin/*|*/bin/*|obj/*|*/obj/*|package/*|*/package/*) return 0 ;;
    *.zip|*.pfx|*.key|*.suo|*.user) return 0 ;;
    *) return 1 ;;
  esac
}

echo "== 1. Forbidden paths staged / tracked"
staged="$(git -C "$repo_root" diff --cached --name-only)"
if [ -z "$staged" ]; then
  echo "  (nothing staged - stage explicit paths first, never git add .)"
fi
while IFS= read -r path; do
  [ -n "$path" ] || continue
  if is_forbidden "$path"; then
    echo "  FORBIDDEN STAGED (unstage it): $path"
    problems=$((problems + 1))
  fi
done <<EOF
$staged
EOF
while IFS= read -r path; do
  [ -n "$path" ] || continue
  if is_forbidden "$path"; then
    echo "  WARN forbidden path already tracked (owner: git rm --cached): $path"
    warnings=$((warnings + 1))
  fi
done <<EOF
$(git -C "$repo_root" ls-files)
EOF

echo "== 2. Tracked csproj includes (CS2001 prevention)"
if [ -f "$repo_root/scripts/check-tracked-includes.sh" ]; then
  if bash "$repo_root/scripts/check-tracked-includes.sh" "$repo_root"; then
    :
  else
    problems=$((problems + 1))
  fi
else
  echo "  FAIL scripts/check-tracked-includes.sh missing"
  problems=$((problems + 1))
fi

echo "== 3. Version consistency"
version=""
if [ -f "$repo_root/version.txt" ]; then
  version="$(tr -d ' \t\r\n' < "$repo_root/version.txt")"
fi
case "$version" in
  [0-9]*.[0-9]*.[0-9]*)
    echo "  version.txt = $version" ;;
  *)
    echo "  FAIL version.txt missing or not X.Y.Z: '$version'"
    problems=$((problems + 1)); version="" ;;
esac
if [ -n "$version" ]; then
  assembly_info="$repo_root/Optimizer/Properties/AssemblyInfo.cs"
  if [ -f "$assembly_info" ]; then
    for attr in AssemblyVersion AssemblyFileVersion; do
      if grep -Fq "$attr(\"$version.0\")" "$assembly_info"; then
        echo "  $attr = $version.0 OK"
      else
        echo "  FAIL $attr is not $version.0 in Optimizer/Properties/AssemblyInfo.cs"
        problems=$((problems + 1))
      fi
    done
  else
    echo "  FAIL Optimizer/Properties/AssemblyInfo.cs missing"
    problems=$((problems + 1))
  fi
  if [ -f "$repo_root/CHANGELOG.md" ] && grep -Fq "[$version]" "$repo_root/CHANGELOG.md"; then
    echo "  CHANGELOG.md has [$version] section OK"
  else
    echo "  FAIL CHANGELOG.md has no [$version] section"
    problems=$((problems + 1))
  fi
fi

echo "== 4. .gitignore forbidden patterns"
if [ -f "$repo_root/.gitignore" ]; then
  for pattern in "01_OriginalSourceCode/" "02_ProjectDocuments/" \
      "00_Project_MGMT/" "_backup_*/" "config.js" "/package/"; do
    if grep -Fq "$pattern" "$repo_root/.gitignore"; then
      echo "  .gitignore covers $pattern OK"
    else
      echo "  FAIL .gitignore does not cover $pattern"
      problems=$((problems + 1))
    fi
  done
else
  echo "  FAIL .gitignore missing"
  problems=$((problems + 1))
fi

echo "== 5. PDFsharp pin (MIT guard)"
packages_config="$repo_root/Optimizer/packages.config"
if [ -f "$packages_config" ]; then
  if grep -Fq 'id="PDFsharp-GDI" version="6.2.4"' "$packages_config"; then
    echo "  PDFsharp-GDI 6.2.4 OK"
  else
    echo "  FAIL PDFsharp-GDI is not pinned 6.2.4 (6.5+ is AGPL/commercial)"
    problems=$((problems + 1))
  fi
else
  echo "  (no Optimizer/packages.config - skipped)"
fi

echo "== Hints (manual gates, not checked here)"
echo "  - Packaged selftest: AIO_Helpdesk_<Version>.exe /selftest"
echo "    (hover-catalog duplicates + EN/VN parity + tools/rules; docs/SMOKE_TEST.md)"
echo "  - Unit tests: Optimizer.Tests.exe .  (CI runs it before packaging)"
echo "  - Commit name: Preview_<Version>_<Short change> (explicit paths, never git add .)"

if [ "$problems" -gt 0 ]; then
  echo "FAIL pre-push-check: $problems problem(s), $warnings warning(s). Fix before pushing."
  exit 1
fi
echo "PASS pre-push-check: no forbidden staged paths, includes tracked, version consistent ($warnings warning(s))."
exit 0
