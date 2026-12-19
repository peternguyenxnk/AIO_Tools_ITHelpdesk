# Smoke Test Gate — AIO Tools IT Helpdesk

> P0 verification gates (2026-12-19, v1.0.3 Preview, pending CI + Windows
> smoke). This is the release gate checklist: **no version is confirmed or
> released until every gate below passes.** It replaces ad-hoc "click the
> exe and see" testing, which is how the silent-startup and CS2001
> failures of 2026-12-19 reached the owner.

## Gate 0 — Before pushing (owner/agent, any OS)

```bash
# Every csproj include exists and is git-tracked; every Optimizer/*.cs
# is included. Prevention for CS2001 (untracked source files).
./scripts/check-tracked-includes.sh        # macOS/Linux
# Windows PowerShell: .\scripts\check-tracked-includes.ps1
git status --short                          # no _backup_*/, config.js,
                                            # 01_OriginalSourceCode/ staged
```

## Gate 1 — CI (automatic, GitHub Actions)

Both workflows (`.github/workflows/build.yml` for push/PR,
`.github/workflows/ci.yaml` for a tagged release) now fail the run if:

1. `scripts/check-tracked-includes.ps1` finds an untracked/missing
   csproj include or a `.cs` file missing from the csproj.
2. `Optimizer.csproj` does not embed `app.manifest`, or the manifest
   does not request `requireAdministrator`.
3. MSBuild `Release | Any CPU` fails (`TreatWarningsAsErrors` is on).
4. `scripts/verify-package.ps1` rejects the ZIP: wrong name for the
   mode (CI stamped `AIO_Helpdesk_<Version>_b<YYYYMMDD.HHmm>.<run>.zip`
   vs release clean `AIO_Helpdesk_<Version>.zip`), missing
   exe/config/`tools/yara64.exe`/`tools/yara-release.json`/`rules/`/
   `LICENSES/YARA-COPYING.txt`/`SHA256SUMS.txt`, a forbidden entry
   (`Optimizer.exe`, `config.js`, `_backup_*`, `01_OriginalSourceCode/`),
   a `SHA256SUMS.txt` hash that does not match the exe, or no embedded
   `requireAdministrator` manifest in the exe.
5. The packaged exe's own `/selftest` exits non-zero (Gate 2 checks,
   run unattended on the runner against the package folder).

## Gate 2 — Headless selftest (packaged folder, Windows)

Extract the ZIP to a fresh folder (never test from `bin\release` — the
gate checks the shipped layout), open PowerShell **in that folder**, run:

```powershell
# WinExe (GUI subsystem): PowerShell does not wait for it, so plain
# `.\AIO_Helpdesk_1.0.3.exe /selftest` + $LASTEXITCODE is unreliable.
# Start-Process -Wait -PassThru returns the real exit code:
$proc = Start-Process -FilePath .\AIO_Helpdesk_1.0.3.exe -ArgumentList '/selftest' -Wait -PassThru -NoNewWindow
$proc.ExitCode   # must be 0
```

Expected: one `PASS` line per check and `SELFTEST PASS (exit 0)`, also
appended to `logs\selftest.log`:

| Check | Meaning |
|---|---|
| `version` | Published exe-name version matches the assembly version |
| `logs writable` | Probe file create/write/delete in the log folder (no secrets) |
| `tools/rules presence` | `tools\yara64.exe`, `tools\yara-release.json`, `rules\helpdesk_template.yar`, ≥1 rule |
| `i18n EN/VN parity` | Embedded EN/VN resources expose the same key set |
| `hover catalog duplicates` | No duplicate scope+label hover key, EN+VN text present |

Honest limits: the exe manifest is `requireAdministrator`, so Windows
shows a UAC prompt even for `/selftest` (the checks need no privilege;
only the launch does). `/selftest` opens no window, takes no
single-instance mutex, and loads no settings, so it can run while the
GUI is open. A bare dev `bin\` folder is expected to FAIL
`tools/rules presence` — that is the gate working, not a bug.

## Gate 3 — Windows GUI smoke (owner, Windows 10 and 11)

From the same extracted ZIP folder:

1. Launch `AIO_Helpdesk_<Version>.exe` → UAC prompt → window opens
   (no silent failure; if nothing appears, read
   `logs\startup-trace.log` tail and `logs\crash.log`).
2. First-run language picker (fresh profile) → English default, VN switch.
3. Every sidebar tab opens without a `SafeInit` failure in
   `logs\startup-trace.log`; sidebar scrolls at DPI 100/125/150%.
4. Spot-check the newest batch's feature end-to-end on test data only
   (destructive flows: VM or throwaway files, never production data).
5. Hover a non-obvious control on several tabs (EN and VN): detailed
   beginner tip appears.
6. Close and relaunch: settings persist, no "already running" dialog.

Record the result (CI run link, ZIP name, `/selftest` exit code, Windows
versions, screenshots) in `CHECKPOINT.md` before owner confirmation.
Only then: finalize release notes and publish the clean-name ZIP.

---

## Tiếng Việt (tóm tắt)

Cổng kiểm tra P0: không xác nhận/phát hành phiên bản nào cho đến khi mọi
cổng đều đạt. (0) Trước khi push: chạy
`scripts/check-tracked-includes.sh` (hoặc `.ps1`) để chắc mọi file trong
csproj đã được git theo dõi — phòng lỗi CS2001. (1) CI tự động kiểm tra
manifest nhúng `requireAdministrator`, nội dung/tên ZIP, `SHA256SUMS.txt`
và chạy `/selftest` trên bản đóng gói. (2) Giải nén ZIP vào thư mục mới,
chạy `.\AIO_Helpdesk_1.0.3.exe /selftest`, mã thoát phải là 0 (Windows
vẫn hỏi UAC vì manifest yêu cầu quyền admin; bản thân kiểm tra không cần
quyền). (3) Mở giao diện trên Windows 10/11 từ chính thư mục ZIP đó,
kiểm tra mọi tab, DPI, hover EN/VN, ghi kết quả vào `CHECKPOINT.md` rồi
mới xác nhận phát hành.
