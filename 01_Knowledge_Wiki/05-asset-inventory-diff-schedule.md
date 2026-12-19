# Asset Inventory, Change Diff & Weekly Schedule

<!-- toc:start -->
## 📑 Table of Contents

- [Beginner layer](#beginner-layer)
- [Technical layer](#technical-layer)
- [Operational playbook (expanded, R3)](#operational-playbook-expanded-r3)
- [Tóm tắt tiếng Việt](#tóm-tắt-tiếng-việt)

<!-- toc:end -->


**Status:** Batch C, items 8–10, implemented locally on the v1.0.2 baseline.
Pending: CI green + Windows smoke test, including real `schtasks`
create/query/delete on Windows.
**Code:** `Optimizer/AssetInventoryHelper.cs` , `Optimizer/ScheduledReportHelper.cs` ,
`Optimizer/Controls/AssetSchedulePanel.cs` , `Optimizer/Program.cs` (`/sendreport`).

## Beginner layer

### Purpose

Helpdesks need to know which machine this is, what changed since last time,
and to receive that report every week without someone remembering to click
Send. The Asset & Schedule tab (in Report & Dispatch, classified sub-tabs,
beginner hovers, async collect with progress) provides all three.

### Asset inventory (item 8)

Each PC gets a stable asset ID, short form `AST-XXXXXX-XXXXXX` , derived from
hostname + serial. If firmware exposes no usable serial, the ID is honestly
labelled **hostname-only** — it is not dressed up as hardware-verified.
Assigned-user and department are editable and stored locally as non-secret
JSON (`%APPDATA%\AIO_Tools_ITHelpdesk\asset-profile.json`). The inventory
(hardware via deduplicated collectors, security via CIS probe + health
alerts + execution-control flags, software summary) exports as companion
**JSON/CSV**. Batch B redaction toggles govern serials/usernames/IPs in the
export; MAC addresses are included for asset matching. The full installed-
software list lives in the comprehensive HTML report (§4, entry 06); the
asset summary export does not embed it and says so.

### Change diff (item 9)

A snapshot (`asset-snapshot.json`) is stored locally; the next collect is
compared across Identity / Hardware / Software / Security / Network with
Added/Removed/Changed lines. First run shows a baseline message — there is
no fake diff against nothing. Volatile values such as free space are
excluded so every compare is not noise. The diff exports as redaction-aware
text. The HTML report format/digest are deliberately unchanged; the weekly
silent report notes only the change count in the operator note.

### Weekly schedule (item 10)

The Weekly Schedule sub-tab registers a Windows Task Scheduler task running
`Optimizer.exe /sendreport` silently: generate + dispatch to every
enabled+valid channel through the delivery log/retry queue (entry 04), retry
due deliveries, refresh the asset baseline. It works while the GUI is open.
**No password is stored**: the task runs only while you are logged on
(`/it`); off/logged-out weeks are skipped and the PC is not woken. Create/
remove ask for strong confirmation showing the exact command. Keep the app
in a stable folder afterwards — moving the exe breaks the registered path.

## Technical layer

### How it works

- Asset ID = SHA-256(hostname|serial); serial from `Win32_BIOS.SerialNumber` ,
fallback `Win32_ComputerSystemProduct.IdentifyingNumber` (Microsoft Learn
verified). Placeholder firmware serials (e.g. `To be filled by O.E.M.` )
are rejected, with hostname-only basis labelled. The snapshot stores the
serial as a hash-only marker — raw serial is never stored in the snapshot;
the asset-ID hash detects serial changes. Assigned user/IPs/MACs in the
snapshot are local-only, and the assigned-user diff line is explicitly
masked on export (it may differ from `Environment.UserName` , so the
generic redaction sweep alone would miss it).
- Scheduling runs the absolute System32 `schtasks.exe` (no shell, 30 s
timeout, async stdout+stderr to avoid pipe deadlock) with per-argument
Windows quoting, including the nested quoted exe path inside `/tr` .
Flags verified on Microsoft Learn: `/create /tn <name> /tr "<exe>
/sendreport" /sc WEEKLY /d MON-SUN /st HH:mm /it /rl HIGHEST /f`;
`/query /tn <name> /fo LIST /v` ; `/delete /tn <name> /f` . No `/ru` /`/rp`
means no stored password. `/rl HIGHEST` is required because the app
manifest is `requireAdministrator` — a LIMITED task would stop at a UAC
prompt instead of sending silently. Status is queried on first tab show
(HandleCreated, not constructor — Batch 0 lesson).
- `/sendreport` is handled in `Program.cs` before the single-instance mutex/
UI: load config (DPAPI-aware), collect inventory + diff-count note,
generate report, dispatch via Batch B `SendChannelAsync` , retry due
deliveries, save asset baseline. Exit codes: 0 sent, 3 some channels
failed (queued), 2 no enabled+valid channel, 1 generation failed.

### Honest limitations

- Logged-on only is a real limitation: a PC off or logged out at the
scheduled time simply skips that week. This is the price of storing no
password, and it is documented in the UI rather than worked around.
- Hostname-only asset IDs change if the hostname changes; treat them as
labels, not hardware identity.
- Known races, recorded in CHECKPOINT: delivery-log file race if GUI retry
and silent run overlap (atomic replace, last writer wins); report filename
second-resolution collision only if GUI+scheduler generate in the same
second.

### Troubleshooting

| Symptom | Likely cause | Action |
|---|---|---|
| Asset ID says hostname-only | Firmware serial missing/placeholder (common in VMs) | Expected honest label; check BIOS serial exposure |
| Diff shows everything changed | Hostname/serial changed, or baseline from another PC | Re-baseline deliberately; investigate identity change first |
| Weekly report never arrives | PC off/logged out, app moved, no enabled+valid channel | Check task in Task Scheduler, exe path, channel badges (entry 04), delivery log |
| Task creation fails | Permissions / quoting / path with spaces | Read the exact command in the confirmation and the schtasks error; keep app in a stable, simple path |
| Export contains MACs | By design for asset matching | Redaction toggles govern serials/usernames/IPs; review before external sharing |

### Verified references

- Microsoft Learn, *schtasks create*:
https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/schtasks-create
- Project records: `README.md` §6 (Asset & Schedule), `AUTOMATION.md` ,
`CHECKPOINT.md` §1h, `PROJECT_INSTRUCTIONS.md` Build Issues Log (Batch C).

## Operational playbook (expanded, R3)

### What an asset record is for

Asset inventory turns "a laptop somewhere" into a record you can diff, schedule, and audit: identity, hardware,
operating system, installed software, and posture, exported as JSON for machines and CSV for humans. Its value
compounds over time.

A single snapshot helps a ticket; a series of snapshots shows drift — new software, removed protection, a disk
filling steadily, a driver that changed the night before symptoms began.

That is why stable identity matters: the asset ID and machine identity fields exist so this month's export can
be compared with last month's without guessing whether two similarly named machines are the same device. Treat
exports as sensitive operational data.

An inventory is a map of what to attack and what is unpatched, so store it where you store other security
records, share it through approved channels, and never commit a real fleet export to a public repository.

### Taking a good snapshot

Take the baseline when the machine is known-good: after provisioning, after a major upgrade, and before handing
a device to a new user. Note the context in the ticket (provisioning baseline, pre-repair, post-incident)
because a diff without context invites wrong conclusions.

Prefer exporting both JSON and CSV from the same run: JSON preserves structure for tooling and diffing, CSV
lets a human scan quickly in a spreadsheet, and generating them together guarantees they describe the same
moment.

Check the export actually contains the sections you expect before closing the task; a truncated export
discovered months later cannot be recreated retroactively.

For scheduled sending, verify the schedule exists, the destination is still correct, and the first scheduled
run actually arrived — a schedule that silently stopped after a password change is worse than no schedule,
because everyone believes coverage exists.

### Reading a diff like an investigator

A diff is a list of questions, not accusations.

Sort changes into expected (Windows updates, approved software, disk growth from a known project), explainable
(a user-installed tool with a business reason), and concerning (protection disabled, unknown remote-access
software, new local administrators, startup items nobody recognises).

Correlate timestamps with tickets, change windows, and the audit chain before confronting a user; many alarming
diffs are the helpdesk's own earlier work recorded properly.

Pay attention to removals as well as additions: disappearing backup agents and endpoint protection are
higher-signal than a new browser.

When a diff reveals a real problem, preserve the before/after exports as evidence, remediate through the normal
tools, then take a fresh snapshot proving the state you intended.

Over a fleet, aggregate diffs answer management questions honestly — patch lag, unsupported operating systems,
licence exposure — without manual surveys.

### Scheduling and lifecycle discipline

Schedule at a cadence matched to change rate: weekly suits most fleets, daily only where churn or risk
justifies the noise and storage.

Review the receiving side as carefully as the sending side: who reads the reports, where they accumulate, how
long they are retained, and when old exports are deleted. Retention forever is both a privacy liability and an
attacker gift; retention too short destroys trend value.

When a machine is retired, take a final snapshot, mark the asset retired in whatever register consumes the
exports, and remove its schedules and credentials so a wiped device does not keep reporting or, worse, a reused
hostname inherits trust.

The discipline is unglamorous, and that is the point: inventory that is boringly current is what makes incident
response fast.

## Tóm tắt tiếng Việt

Batch C (mục 8–10): mỗi máy có mã tài sản ổn định `AST-XXXXXX-XXXXXX` từ
SHA-256(hostname+serial), serial lấy từ `Win32_BIOS` /`Win32_ComputerSystemProduct`,
serial giả của firmware bị loại và khi đó mã được ghi rõ là chỉ dựa trên
hostname. Kiểm kê xuất JSON/CSV theo cài đặt redaction; snapshot lưu cục bộ
(không lưu serial gốc) để so sánh thay đổi Identity/Hardware/Software/
Security/Network, lần đầu chỉ tạo baseline. Lịch tuần đăng ký Task Scheduler
qua `schtasks.exe` chạy `Optimizer.exe /sendreport` (`/it` chỉ khi đang đăng
nhập, không lưu mật khẩu; `/rl HIGHEST` vì ứng dụng yêu cầu quyền admin).
Tuần nào máy tắt/chưa đăng nhập sẽ bị bỏ qua — giới hạn trung thực này được
ghi rõ trong giao diện.

Phần mở rộng R3 hướng dẫn vòng đời asset inventory: chụp baseline khi máy tốt, xuất JSON+CSV cùng một lần chạy,
bảo vệ export như dữ liệu an ninh, đọc diff theo nhóm kỳ vọng/giải thích được/đáng lo và đối chiếu ticket/audit
trước khi kết luận, chú ý cả phần mềm bị gỡ (backup/antivirus biến mất), đặt lịch theo tốc độ thay đổi, kiểm
tra lần chạy đầu tiên thật sự đến nơi, và xử lý khi máy nghỉ hưu.
