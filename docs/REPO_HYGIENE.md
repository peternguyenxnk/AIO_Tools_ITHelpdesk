# Repo Hygiene — AIO Tools IT Helpdesk

> P3 (2026-12-19). Purpose: forbidden/local-only areas can never be
> committed by accident, version numbers cannot drift silently, and
> dead/legacy code is **listed for an owner decision — never removed
> by an agent batch**. Companion gates: `scripts/pre-push-check.sh` /
> `.ps1` (run before every push), `scripts/check-tracked-includes.*`
> (CS2001 prevention), `docs/SMOKE_TEST.md` (packaged `/selftest`).

## Forbidden / local-only areas (never commit or push)

| Path | Why | Enforced by |
|---|---|---|
| `01_OriginalSourceCode/` | Original upstream source, unrelated to this project; never touch | `.gitignore` + pre-push staged check |
| `02_ProjectDocuments/` | Owner project documents, not source | `.gitignore` + pre-push |
| `00_Project_MGMT/` | Owner project management, not source | `.gitignore` + pre-push |
| `_backup_*/`, `backups/` | Local rollback backups; local only, never GitHub | `.gitignore` + pre-push |
| `config.js` (any folder) | Real webhook/token/SMTP secrets. The tracked template is `config.example.js` — that one **is** committed | `.gitignore` (`!config.example.js`) + pre-push |
| `bin/`, `obj/`, `package/` | Build/packaging output | `.gitignore` + pre-push |
| `*.zip`, `*.pfx`, `*.key` | Packaged downloads; signing private keys | `.gitignore` + pre-push |

Important git fact: **`.gitignore` only stops new untracked files.**
If a forbidden path was ever tracked, ignoring it changes nothing —
the pre-push check therefore **fails on forbidden staged paths**
and **warns on forbidden already-tracked paths**; the owner removes
those with `git rm --cached <path>` (keeps the local file) in a
dedicated commit. Agents never stage with `git add .` / `git add -A`;
explicit paths only, so a forbidden folder cannot ride along.

## Pre-push check (`scripts/pre-push-check.sh` / `.ps1`)

Read-only; never stages/commits/pushes. Exit 0 clean, 1 problems,
2 could not run. Checks:

1. Forbidden paths staged (FAIL) / already tracked (WARN), table above.
2. Tracked csproj includes — delegates to
   `scripts/check-tracked-includes.sh` / `.ps1` (every include exists
   and is git-tracked; every `Optimizer/*.cs` included; the 6 legacy
   forms below are the only allowlisted exclusions).
3. Version consistency — `version.txt` (`X.Y.Z`) ==
   `AssemblyVersion`/`AssemblyFileVersion` (`X.Y.Z.0`) in
   `Optimizer/Properties/AssemblyInfo.cs`, and `CHANGELOG.md` has a
   `[X.Y.Z]` section.
4. `.gitignore` still covers the forbidden patterns.
5. PDFsharp-GDI pin stays **6.2.4** (last MIT; 6.5+ AGPL/commercial —
   `docs/PDF_LIBRARY_DECISION.md`).

Hints it prints but does not run: packaged
`AIO_Helpdesk_<Version>.exe /selftest` (hover-catalog duplicates +
EN/VN parity + tools/rules gates) and `Optimizer.Tests.exe .`
(CI runs the tests before packaging). Run it from the repo root:

```bash
bash scripts/pre-push-check.sh        # macOS / Linux
```
```powershell
powershell -ExecutionPolicy Bypass -File scripts\pre-push-check.ps1   # Windows
```

## Dead code / legacy forms review (list only — nothing removed)

Method (2026-12-19, static): every `.cs` under `Optimizer/` compared
against `Optimizer.csproj` Compile includes (190 files, all included
except the 6 legacy forms below), plus a type-reference scan
(declaration-only types with zero references elsewhere). Reflection,
designer serialization, and silent-mode JSON can reference types by
name, so **every item needs an owner-approved removal batch with a
build + smoke test** — this list is evidence, not a delete order.

### Legacy forms intentionally excluded from the csproj (not compiled)

Kept on disk for reference; allowlisted in
`scripts/check-tracked-includes.*` so the reverse check does not
flag exactly these six:

- `Optimizer/Forms/FileUnlockForm.cs` + `FileUnlockForm.Designer.cs`
- `Optimizer/Forms/SplashForm.cs` + `SplashForm.Designer.cs`
- `Optimizer/Forms/SubForm.cs` + `SubForm.Designer.cs`

Owner options: delete in a dedicated cleanup commit, move to an
archive folder outside the repo, or keep as reference. Until then
they must stay excluded — re-adding them to the csproj without a
review would resurrect unmaintained upstream UI.

### Declaration-only types (zero references found by static scan)

| Type | File | Note |
|---|---|---|
| `ColorHelper` (322 lines) | `Optimizer/ColorHelper.cs` | Upstream HSV/RGB helper; theme code now uses `Theme/Palette.cs` + `ColorOverrider`. Largest dead-code candidate. |
| `MoonTabHelper` | `Optimizer/Controls/MoonTabs.cs` (end of file) | Static helper beside the used `MoonTabs` control; no callers. |
| `UpdateWebClient` | `Optimizer/Forms/MainForm.cs` (nested) | Leftover of the old replace-running-exe updater removed in P1; `UpdateService.GitHubWebClient` is the live one. |
| `LogType` enum | `Optimizer/Models/Enums.cs` | No references; `AppLog` uses string categories. |
| `ToggleSwitchAlignment`, `ToggleSwitchButtonAlignment` enums | `Optimizer/Models/Enums.cs` | Upstream toggle enums; `MoonToggle` does not use them. |

Not listed: the many nested/private types used only inside their
own file (DTOs, P/Invoke structs, panel sub-controls) — those are
normal encapsulation, not dead code. `LEGACY.md` at the repo root is
a one-line upstream image link; keep or remove with the legacy
forms decision.

### Suggested cleanup order (owner-approved batches only)

1. `UpdateWebClient` + the 3 enums (small, clearly orphaned) —
   build + smoke.
2. `MoonTabHelper`, then `ColorHelper` (check no silent-mode or
   reflection path names them first).
3. Legacy forms decision (delete vs archive outside repo), then
   shrink the check-tracked-includes allowlist to match.

## Tóm tắt tiếng Việt

Tài liệu vệ sinh repo (P3): các vùng cấm/cục bộ (`01_OriginalSourceCode/`,
`02_ProjectDocuments/`, `00_Project_MGMT/`, `_backup_*/`, `config.js`,
`bin/`/`obj/`/`package/`, `*.zip`/`*.pfx`/`*.key`) được chặn bằng
`.gitignore` **và** script `scripts/pre-push-check.sh`/`.ps1` chạy
trước mỗi lần push (chặn file cấm đã stage, cảnh báo file cấm đã
tracked, kiểm tra include csproj đã tracked, nhất quán phiên bản
`version.txt` = AssemblyInfo = CHANGELOG, ghim PDFsharp 6.2.4).
Lưu ý: `.gitignore` không gỡ file đã tracked — chủ dự án dùng
`git rm --cached`. Phần code chết/form legacy chỉ **liệt kê** để chủ
dự án quyết định (6 form legacy không biên dịch; `ColorHelper`,
`MoonTabHelper`, `UpdateWebClient`, 3 enum không còn tham chiếu),
không tự ý xoá trong batch này.
