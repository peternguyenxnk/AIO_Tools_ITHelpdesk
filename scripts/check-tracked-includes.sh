#!/usr/bin/env bash
# P0 gate (macOS/Linux twin of check-tracked-includes.ps1): every file
# Optimizer.csproj and Optimizer.Tests.csproj include must exist on
# disk AND be tracked by git; every .cs file under Optimizer/ and
# Optimizer.Tests/ must be included in its project (P1 extension,
# 2026-12-19: the test project links pure Optimizer sources, so an
# unstaged test file or linked helper is the same CS2001 trap).
#
# Prevention for the repeated CI failure CS2001 "source file not found"
# (2026-12-19, twice: files existed locally but were never committed).
# Explicit paths only: never stages/commits/modifies anything, never
# uses `git add .`. Forbidden areas (01_OriginalSourceCode/, _backup_*/,
# config.js) are not scanned and must never be added to fix a failure.
# Exit: 0 clean, 1 problems listed, 2 could not run.
set -u

script_dir="$(cd "$(dirname "$0")" && pwd)"
repo_root="${1:-$(dirname "$script_dir")}"
csproj="$repo_root/Optimizer/Optimizer.csproj"

if [ ! -f "$csproj" ]; then
  echo "FAIL check-tracked-includes: csproj not found: $csproj"
  exit 2
fi
if ! command -v git >/dev/null 2>&1; then
  echo "FAIL check-tracked-includes: git not found on PATH."
  exit 2
fi
if ! git -C "$repo_root" rev-parse --is-inside-work-tree >/dev/null 2>&1; then
  echo "FAIL check-tracked-includes: not a git work tree: $repo_root"
  exit 2
fi

tracked_file="$(mktemp)"
includes_file="$(mktemp)"
included_cs_file="$(mktemp)"
trap 'rm -f "$tracked_file" "$includes_file" "$included_cs_file"' EXIT
git -C "$repo_root" ls-files | sort > "$tracked_file"

problems=0
count=0

# Legacy upstream forms intentionally excluded from Optimizer.csproj
# (not compiled; kept on disk for reference). The reverse check must
# not flag exactly these six - anything else unincluded still fails.
is_legacy_excluded() {
  case "$1" in
    optimizer/forms/fileunlockform.cs|optimizer/forms/fileunlockform.designer.cs|\
    optimizer/forms/splashform.cs|optimizer/forms/splashform.designer.cs|\
    optimizer/forms/subform.cs|optimizer/forms/subform.designer.cs)
      return 0 ;;
    *) return 1 ;;
  esac
}

# check_project <csproj-relative-path> <source-dir-relative-path>
check_project() {
  proj_csproj="$repo_root/$1"
  source_dir="$2"
  if [ ! -f "$proj_csproj" ]; then
    echo "  MISSING project file (CS2001 on CI): $1"
    problems=$((problems + 1))
    return
  fi

  # File-naming includes only (Compile/EmbeddedResource/None/Content).
  grep -oE '<(Compile|EmbeddedResource|None|Content) Include="[^"]+"' "$proj_csproj" \
    | sed -E 's/.*Include="([^"]+)"/\1/' > "$includes_file"
  : > "$included_cs_file"

  while IFS= read -r include; do
    [ -n "$include" ] || continue
    count=$((count + 1))
    case "$include" in
      *'*'*|*'$('*)
        echo "  wildcard/property include needs manual review: $include"
        problems=$((problems + 1)); continue ;;
    esac
    # Resolve relative to the project folder, normalise ../ and
    # backslashes (includes here use at most one leading ../).
    rel="$(printf '%s' "$include" | tr '\\' '/')"
    case "$rel" in
      ../*) rel="${rel#../}" ;;
      *)    rel="$source_dir/$rel" ;;
    esac
    case "$rel" in
      *.cs) printf '%s\n' "$rel" | tr '[:upper:]' '[:lower:]' >> "$included_cs_file" ;;
    esac
    if [ ! -f "$repo_root/$rel" ]; then
      echo "  MISSING on disk (CS2001 on CI): $rel"
      problems=$((problems + 1))
    elif ! grep -Fxq "$rel" "$tracked_file"; then
      echo "  UNTRACKED csproj include (CS2001 on CI): $rel"
      problems=$((problems + 1))
    fi
  done < "$includes_file"

  # Reverse check: .cs under the source dir not included in the csproj.
  while IFS= read -r cs_file; do
    rel="${cs_file#"$repo_root"/}"
    case "$rel" in */bin/*|*/obj/*) continue ;; esac
    lower="$(printf '%s' "$rel" | tr '[:upper:]' '[:lower:]')"
    if is_legacy_excluded "$lower"; then continue; fi
    if ! grep -Fxq "$lower" "$included_cs_file"; then
      echo "  NOT in csproj (forgotten include?): $rel"
      problems=$((problems + 1))
    fi
  done <<EOF
$(find "$repo_root/$source_dir" -name '*.cs' -type f 2>/dev/null | sort)
EOF
}

check_project "Optimizer/Optimizer.csproj" "Optimizer"
check_project "Optimizer.Tests/Optimizer.Tests.csproj" "Optimizer.Tests"

if [ "$problems" -gt 0 ]; then
  echo "FAIL check-tracked-includes: $problems problem(s), $count csproj includes checked."
  echo "Fix by staging the exact paths above, for example:"
  echo "  git add Optimizer/SelfTestHelper.cs"
  echo "Never git add . / git add -A, and never stage 01_OriginalSourceCode/, _backup_*/ or config.js."
  exit 1
fi
echo "PASS check-tracked-includes: $count csproj includes exist and are git-tracked; every Optimizer/*.cs and Optimizer.Tests/*.cs is included (6 legacy forms excluded)."
exit 0
