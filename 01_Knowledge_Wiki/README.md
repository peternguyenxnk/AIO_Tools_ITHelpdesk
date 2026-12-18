# 01_Knowledge_Wiki — AIO Tools IT Helpdesk

> Owner-approved under KFR-01 (Batch F, item 17, 2026-12-19). This folder lives
> inside the project repository so entries are versioned and reviewable with the
> code they describe. Note: `PROJECT_INSTRUCTIONS.md` historically pointed to
> `../../../01_Knowledge_Wiki/` (outside the repo); that path did not exist when
> checked on 2026-12-19, and the Batch F task specified creating
> `01_Knowledge_Wiki/` with an index and including it in the git-add scope.
> Owner: please confirm this in-repo location, or move the folder and update
> this note + `PROJECT_INSTRUCTIONS.md` together.
>
> This is **not** `01_OriginalSourceCode/` (the original upstream source,
> never to be touched).

## How to read these entries

Each entry has two layers:

- **Beginner layer** — plain language: what the feature is for, what you will
  see, and what is safe to click.
- **Technical layer** — how it is implemented, which files own the logic, what
  the honest limitations are, and how to troubleshoot.

Since Remaining Batch R3 (2026-12-19) every entry is at least 1,500 words:
the original beginner/technical layers plus an operational playbook
(when to use it, disciplined sequence, interpreting results, escalation,
and evidence handling), verified by word count at expansion time
(1,594–1,795 words per entry).

English is primary. Each entry ends with a Vietnamese summary
(**Tóm tắt tiếng Việt**), matching the project's bilingual owner-communication
rule (complete English first, then Vietnamese).

## Entries

| # | Entry | Covers |
|---|-------|--------|
| 01 | [YARA Scanner](01-yara-scanner.md) | Engine, rules, targets, findings, reporting |
| 02 | [Dashboard & History](02-dashboard-history.md) | Live gauges, sampling, reliability timeline |
| 03 | [Hardware Diagnostics](03-hardware-diagnostics.md) | Quick Test, CPU/RAM stress, SMART, battery |
| 04 | [Report & Dispatch Hardening](04-report-dispatch-hardening.md) | Validate/Test Send, delivery log + retry, DPAPI, redaction (Batch B, items 4–7) |
| 05 | [Asset Inventory, Diff & Schedule](05-asset-inventory-diff-schedule.md) | Asset ID, JSON/CSV export, change diff, weekly `/sendreport` (Batch C, items 8–10) |
| 06 | [ISO Comprehensive System Report](06-iso-comprehensive-report.md) | Standards mapping, posture score, collectors, digest (Batch G) |
| 07 | [YARA Quarantine, Rule Pack & Scheduled Scan](07-yara-quarantine-rulepack-scheduled-scan.md) | Quarantine, manifest rule packs, weekly `/yarascan` (Batch D, items 11–13) |
| 08 | [Network: Public IP, Speed Test, Wake-on-LAN, Scan History](08-network-public-ip-speed-wol-history.md) | Toolbox tabs 6–9 (Batch E, items 14–16) |

## Accuracy rules for this wiki

- Entries describe **implemented behaviour** on the v1.0.2 baseline plus the
  locally applied batches (0/B/C/G/D/E). Where a feature is pending CI or a
  Windows smoke test, the entry says so — implemented is not the same as
  verified.
- No invented facts (Evidence Rule R18): external flags, APIs and endpoints are
  cited to primary documentation (Microsoft Learn, YARA documentation) or to
  the verification already recorded in `CHECKPOINT.md` / `README.md`.
- Honest limitations are part of the entry, not fine print: e.g. the speed
  test needs a user-supplied test-file URL, ISP is not available from the
  public-IP sources, and the report posture score is an internal methodology,
  not an ISO grade.
- Update the entry in the same change that changes the behaviour, and add a
  `CHANGELOG.md` [Unreleased] line (KFR-02/KFR-03: substantive, additive,
  continuously refreshed).

## Tóm tắt tiếng Việt

Thư mục này chứa tài liệu kiến thức (Knowledge Wiki) cho AIO Tools IT
Helpdesk, được chủ dự án phê duyệt theo KFR-01 (Batch F, mục 17). Mỗi bài
gồm lớp cho người mới (dễ hiểu) và lớp kỹ thuật (cách triển khai, giới hạn
trung thực, cách khắc phục sự cố), tiếng Anh là chính và có tóm tắt tiếng
Việt ở cuối. Lưu ý: thư mục này khác với `01_OriginalSourceCode/` (mã nguồn
gốc, tuyệt đối không chạm vào). Chủ dự án cần xác nhận vị trí trong repo này
là đúng ý, vì `PROJECT_INSTRUCTIONS.md` trước đây trỏ tới đường dẫn ngoài repo.
