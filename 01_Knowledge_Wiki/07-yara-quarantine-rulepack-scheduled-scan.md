# YARA Quarantine, Rule-Pack Update & Scheduled Scan

<!-- toc:start -->
## 📑 Table of Contents

- [Beginner layer](#beginner-layer)
- [Technical layer](#technical-layer)
- [Operational playbook (expanded, R3)](#operational-playbook-expanded-r3)
- [Tóm tắt tiếng Việt](#tóm-tắt-tiếng-việt)

<!-- toc:end -->


**Status:** Batch D, items 11–13, implemented locally on the v1.0.2 baseline.
Pending: CI green + Windows smoke test (harmless test file, traversal ZIP,
real `schtasks` , dispatch to safe test channels).
**Code:** `Optimizer/YaraQuarantineHelper.cs` , `Optimizer/YaraRulePackHelper.cs` ,
`Optimizer/ScheduledYaraScanHelper.cs` , `Optimizer/Controls/YaraScannerPanel.cs` ,
`Optimizer/Program.cs` (`/yarascan`). Base scanner: entry 01.

## Beginner layer

### Quarantine (item 11)

From Findings, **Quarantine Selected File** (strong confirmation; a match is
an *indicator, not proof*) moves the file to
`%APPDATA%\AIO_Tools_ITHelpdesk\quarantine\` renamed with a `.quarantine`
suffix, plus JSON metadata (original path, SHA-256, rule, time, size). The
**Quarantine** tab lists items with **Restore** (hash-verified, never
overwrites) and **Delete Permanently** (double confirmation). Think of it as
putting a suspect item in a sealed evidence bag: it cannot run from there by
accident, you can put it back exactly as it was, and every action is
recorded in a local audit log.

### Rule-pack update (item 12)

The **Rule Pack & Weekly Scan** tab imports a versioned pack: a ZIP or folder
containing `manifest.json` (name, version, SHA-256 per rule file) plus
`.yar` /`.yara` rules. Everything is verified **before** anything in `rules\`
is replaced, and the previous rules are backed up locally with a **Rollback**
button. An optional user-entered HTTPS ZIP URL + expected SHA-256 is
supported; no URL is built in and nothing auto-downloads. Only import packs
from sources you trust, and check the manifest version you expected.

### Weekly scheduled scan (item 13)

The same tab registers a weekly Task Scheduler task running
`Optimizer.exe /yarascan` : a silent recursive scan of Downloads + Startup
folders with all `rules\` rules and the bundled engine, working while the
GUI is open. Results save as JSON + HTML under
`%APPDATA%\AIO_Tools_ITHelpdesk\yara-scans\` . A summary is dispatched (entry
04 delivery log/retry) **only when there are matches or errors** — clean
weeks stay local, so the channel does not become spam people ignore. No
password is stored; off/logged-out weeks are skipped.

## Technical layer

### Quarantine mechanics

Move = copy to `quarantine\<timestamp-guid>_<name>.quarantine` , SHA-256
verified before/after, JSON sidecar written, then delete the original. A
locked original rolls the copy back honestly (no force-kill). Refused:
Windows folder, Program Files (both), the running exe itself,
already-quarantined files. Quarantine items and restore targets are never
overwritten; restore re-verifies the hash; permanent delete is
double-confirmed in UI; `quarantine-audit.json` is capped at 500 entries
(no secrets, no file contents).

### Rule-pack verification

Packs are staged under `%APPDATA%` first: path traversal (`../`, absolute,
drive paths) rejected; payload allowlist (`.yar`/`.yara` + manifest +
README only); size caps (ZIP 50 MB, rule 10 MB, 500 entries, 100 MB total);
the manifest must list **exactly** the rules present (map form also accepted,
one wrapping top folder allowed); every SHA-256 verified; probe-compile
validation required (refused without an engine) **before** `rules\` is
touched. Previous rules back up to
`%APPDATA%\AIO_Tools_ITHelpdesk\rulepack-backups\<stamp>` (local only, never
committed); Rollback validates the backup compiles and backs up current
first, so rollback toggles; a failed install auto-restores the backup. ZIP
reading uses `ZipArchive` + `entry.Open()` from the already-referenced
`System.IO.Compression` — `ZipFile` /`ExtractToFile` would need the
unreferenced `System.IO.Compression.FileSystem` assembly and were
deliberately avoided (check which assembly an API lives in before using it).
Optional HTTPS download: TLS 1.2, 50 MB streaming cap, expected-hash check,
then the same import path.

### Scheduled scan mechanics

Reuses the Batch C `schtasks` runner (`ScheduledReportHelper.RunSchtasks`,
flags Microsoft Learn re-verified: `/create /sc WEEKLY /d /st /it
/rl HIGHEST /f`, `/query /fo LIST /v` , `/delete /f` ; no password, logged-on
only — see entry 05 for why HIGHEST). `/yarascan` runs before the
single-instance mutex/UI: Downloads + Startup recursive, all `rules\` ,
bundled engine, 600 s / 256 MB caps, JSON+HTML+`latest.json` in
`yara-scans\` , dispatch summary via `SendChannelAsync` only on
matches/errors. Exit codes: 0 clean, 4 matches, 3 dispatch failed (queued),
1 could not run.

### Safety / privacy notes

- Quarantine is reversible by design; permanent delete is the only
destructive step and is double-confirmed. Restoring a truly malicious file
re-arms it — restore only with a reason.
- A rule pack is code-like input: manifest hashes prove integrity against
the manifest, not that the author is trustworthy. Source trust still
matters.
- Scheduled-scan dispatch contains match metadata (paths/hashes); redaction
settings (entry 04) govern what leaves the PC.

### Troubleshooting

| Symptom | Likely cause | Action |
|---|---|---|
| Quarantine refused | System/Program Files/running-exe path, or locked file | Expected protection; escalate instead of forcing |
| Restore refused | Target already exists, or hash mismatch | Never-overwrite is deliberate; inspect both files |
| Pack import rejected | Hash mismatch, manifest/rule set mismatch, traversal, non-rule payload, oversize, compile failure | Read the specific rejection; fix the pack, do not bypass checks |
| Rollback unavailable | No previous-rules backup yet | Import once successfully first; backups are local under `%APPDATA%` |
| Weekly scan silent for weeks | Clean scans stay local; or PC off/logged out | Check `yara-scans\latest.json` and Task Scheduler last-run result |

### Verified references

- YARA documentation, *Writing YARA rules*:
https://yara.readthedocs.io/en/v4.4.0/writingrules.html
- Microsoft Learn, *schtasks create*:
https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/schtasks-create
- Project records: `README.md` §9, `AUTOMATION.md` , `CHECKPOINT.md` §1j,
`PROJECT_INSTRUCTIONS.md` Build Issues Log (Batch D design risks).

## Operational playbook (expanded, R3)

### Quarantine as evidence handling

Quarantine exists to make a suspicious file safe without destroying the evidence it represents.

Moving a file into quarantine, recording its original path, hash, detection rule, and time, and preventing
execution lets you stabilise the machine while preserving the option of deeper analysis or vendor submission.

Treat quarantined material as hostile: never open it to "see what it does", never copy it to a shared folder
for a colleague to inspect casually, and never restore it because a user insists the file is important —
importance is a reason for careful analysis, not for bypassing controls.

If the file turns out to be a false positive, restore it through the recorded flow so the audit trail shows
detection, decision, and return, and report the false positive with the rule name and hash so the pack
improves.

If it is confirmed malicious, keep it quarantined until the incident is closed and retention rules say it may
be deleted, then delete it deliberately rather than letting quarantines accumulate forever on user machines.

### Rule packs and supply-chain discipline

A rule pack is executable-adjacent content: it decides what your scanner calls dangerous.

Only install packs from sources you can name, verify the manifest and hashes before activation, and keep the
previous known-good pack available so a bad update can be rolled back instead of leaving the scanner blind or
screaming.

Update packs on a cadence, test against a clean folder and a harmless test detection after each update, and
record pack versions in scan reports so results remain interpretable months later.

Be suspicious of urgency: "install this emergency rule pack from a chat link" is exactly how a defence tool
becomes an attack vector.

The same discipline applies to scheduled scans: a schedule is a standing instruction running with the user's or
system's privileges, so review what it scans, when, and where results go, and remove schedules from retired
machines.

### Designing a scheduled scan that helps

Schedule for coverage without harm: scan user-writable locations and download areas more often than entire
drives, run heavy scans outside working hours, and make sure results land somewhere a human actually reads — an
unread scheduled report is theatre.

Tune by outcome: if every run produces the same known false positive, fix the rule or the allow-listing
properly instead of training everyone to ignore the report, because the one real detection will hide in that
noise.

After an incident, temporarily increase frequency and scope, then return to baseline and document both changes.
Periodically prove the schedule works by checking the last run time and result, especially after password
changes, machine replacements, or rule-pack updates.

A scheduled scan that silently stopped months ago creates false assurance, which is worse than an honest manual
process.

### Incident sequence

On a scheduled-scan detection: preserve the report, quarantine through the flow, check the audit chain and
Alerts history for corroborating events, determine scope (one file, one user, or fleet-wide via the same rule),
and only then remediate and rescan.

Communicate in facts — rule, file, hash, action taken, current state — and avoid declaring a machine "clean"
from one rescan; say what was checked and what remains unexamined.

Close the loop by updating rules, schedules, or user guidance so the same detection next month is either
prevented or handled faster.

## Tóm tắt tiếng Việt

Batch D (mục 11–13): **Quarantine** chuyển file khớp quy tắc vào
`%APPDATA%\AIO_Tools_ITHelpdesk\quarantine\` với đuôi `.quarantine` + metadata
JSON, kiểm tra SHA-256 trước/sau, không bao giờ ghi đè, từ chối đường dẫn
hệ thống/Program Files/exe đang chạy, file bị khóa thì rollback trung thực;
Restore kiểm tra hash, xóa vĩnh viễn cần xác nhận hai lần. **Rule pack**
nhập ZIP/thư mục có `manifest.json` : kiểm tra hash, manifest phải liệt kê
đúng các rule hiện có, rule phải biên dịch được trước khi thay `rules\` ,
chặn path traversal/payload lạ/quá cỡ, sao lưu rule cũ cục bộ kèm Rollback;
URL HTTPS là tùy chọn do người dùng nhập, không có URL tích hợp. **Quét
tuần** qua Task Scheduler chạy `/yarascan` (Downloads + Startup), chỉ gửi
thông báo khi có khớp hoặc lỗi, không lưu mật khẩu.

Phần mở rộng R3 coi quarantine là xử lý bằng chứng (không mở file, không khôi phục theo yêu cầu miệng, khôi
phục qua luồng có audit khi false positive), kỷ luật chuỗi cung ứng rule pack (nguồn rõ ràng, kiểm tra
manifest/hash, giữ pack tốt trước đó để rollback), thiết kế lịch quét có người đọc kết quả và kiểm chứng lịch
còn chạy, cùng trình tự xử lý sự cố từ phát hiện đến quét lại.
