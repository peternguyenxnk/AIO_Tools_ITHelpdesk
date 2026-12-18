# YARA Scanner — Malware & IOC Triage

**Status:** Implemented on the v1.0.2 baseline (Phase 2). Pending: CI green +
Windows 10/11 smoke test from the packaged release ZIP.
**Code:** `Optimizer/YaraScannerHelper.cs` (logic), `Optimizer/Controls/YaraScannerPanel.cs` (UI only), `rules/`, `tools/yara-release.json`, `scripts/package-release.ps1`.

## Beginner layer

### Purpose

YARA is a pattern-matching tool used by security teams to describe suspicious
content: a rule says "look for these text strings / byte patterns, and match
if this condition is true". The YARA Scanner tab lets a helpdesk technician
check a suspicious folder, file, Downloads/Temp/Startup locations, or a
running process against a set of rules, without installing a full security
suite. A match is an **indicator, not proof** of malware: it means "this
content looks like what the rule author described — investigate", not "this
file is definitely malicious". Legitimate files can match broad rules, and
malware that does not match any rule will not be flagged.

### How to use it

1. Confirm the engine was found (release ZIPs bundle `tools\yara64.exe`
   beside `Optimizer.exe`; the app auto-locates it, or you can browse to a
   custom path).
2. Tick the rule files you want active in the Rule Pack list. Rules live as
   plain `.yar` / `.yara` files in `rules\` (subfolders = categories), so IOC
   updates never require rebuilding the app.
3. Validate rules before scanning: validation runs the engine against an
   empty probe file, which forces every rule to compile.
4. Choose a target (folder/file, Downloads, Temp, Startup, or a running
   process by PID) and start the scan. Findings list rule, target, SHA-256
   hash and size.
5. Export a standalone HTML report, or generate the comprehensive system
   report — findings attach automatically as its Section 7.4.

### Safety notes for beginners

- The app **never downloads the YARA engine at runtime**. The pinned official
  engine is downloaded and hash-verified in CI and bundled in the release ZIP.
- Scanning reads files; it does not delete or change them. Quarantine is a
  separate, explicitly confirmed action (see entry 07).
- Do not run a matched file "to see what happens". Record its SHA-256, keep
  it isolated, and escalate per your organisation's procedure.

## Technical layer

### How it works

- The official `yara64.exe` CLI is invoked as an external process (no native
  `libyara` P/Invoke): no shell, per-argument quoting, `-N` (no symlink
  following), `-a` timeout, `-z` size cap, capped threads, timeout +
  cancellation, no orphan processes.
- Rule-pack management: import never overwrites existing files; syntax
  validation compiles rules against an empty probe file. Note the logged
  lesson: YARA `-C` means *compiled rules*, not validation — never assume CLI
  flags (see `PROJECT_INSTRUCTIONS.md` Build Issues Log).
- Every declared string must be referenced in the condition: the starter
  template originally failed CI packaging with
  `unreferenced string "$placeholder"`; the condition is now
  `$placeholder and false` (referenced, still never matches).
- Packaging: CI downloads the pinned official YARA 4.5.5-2368 win64 asset from
  `tools/yara-release.json`, verifies its SHA-256, checks
  `yara64.exe --version`, validates `rules/helpdesk_template.yar`, and zips
  `Optimizer.exe` + `tools/yara64.exe` + `rules/` + `LICENSES/YARA-COPYING.txt`
  + `SHA256SUMS.txt`. The YARA binary is **not committed to git** (owner
  decision: bundle in ZIP, rules stay external and easily updatable).
- Reporting: standalone HTML export; in the comprehensive report, findings
  are Section 7.4 (mapped to Annex A A.8.7 / A.5.24 as a mapping aid) and are
  covered by the report SHA-256 digest.

### Honest limitations

- Detection quality is exactly the quality of the rules you load. The bundled
  starter rules are a template, not a threat-intelligence feed.
- A clean scan means "no rule matched", never "this PC is clean".
- Process (memory) scanning depends on the permissions Windows grants; some
  processes cannot be opened and are reported as such, not silently skipped
  as clean.
- Very large files are bounded by the `-z` size cap and the `-a` timeout;
  a timeout is an incomplete scan, not a pass.

### Troubleshooting

| Symptom | Likely cause | Action |
|---|---|---|
| Engine not found | Running the bare exe outside the release ZIP layout | Extract the full ZIP (keep `tools\` and `rules\` beside the exe) or browse to `yara64.exe` manually |
| Rule validation fails | Syntax error, or a declared string not referenced in `condition:` | Read the engine error line; reference every `$string` in the condition |
| Scan finishes instantly, no findings | No rules ticked, or target empty | Tick at least one rule file; check the target path |
| Findings include known-good files | Rule too broad for your environment | Record SHA-256, verify against vendor source, tune/disable that rule — do not delete on match alone |
| CI packaging validation error | Template/rule compile error caught by probe validation | Fix the rule; the probe check exists to catch this before release |

### Verified references

- YARA documentation, *Writing YARA rules* (strings/condition structure):
  https://yara.readthedocs.io/en/v4.4.0/writingrules.html
- Project records: `README.md` §9, `CHECKPOINT.md` §1b/§1j,
  `PROJECT_INSTRUCTIONS.md` Build Issues Log (2026-12-18 YARA entries).

## Tóm tắt tiếng Việt

YARA Scanner quét thư mục/file/Downloads/Temp/Startup hoặc tiến trình đang
chạy bằng bộ quy tắc (rules) dạng file `.yar` trong thư mục `rules\`, dùng
engine chính thức `yara64.exe` đóng gói trong ZIP phát hành (CI tải bản cố
định và kiểm tra SHA-256; ứng dụng không tự tải engine khi chạy). Kết quả
khớp (match) chỉ là **dấu hiệu, không phải bằng chứng** mã độc — cần điều tra
thêm, không xóa file chỉ vì khớp quy tắc. Quét sạch nghĩa là "không quy tắc
nào khớp", không có nghĩa máy chắc chắn sạch. Lưu ý bài học đã ghi: cờ `-C`
của YARA là "compiled rules", không phải kiểm tra hợp lệ; mọi chuỗi khai báo
phải được tham chiếu trong `condition:`.
