# Comprehensive Standards-Based System Report (ISO Sections First)

<!-- toc:start -->
## 📑 Table of Contents

- [Beginner layer](#beginner-layer)
- [Technical layer](#technical-layer)
- [Operational playbook (expanded, R3)](#operational-playbook-expanded-r3)
- [Tóm tắt tiếng Việt](#tóm-tắt-tiếng-việt)

<!-- toc:end -->


**Status:** Batch G, implemented locally on the v1.0.2 baseline (plus the
separate CS0219 fix, entry 03). Pending: CI green + Windows smoke test +
browser/print render check.
**Code:** `Optimizer/SystemReportCollectors.cs` (evidence),
`Optimizer/SystemReportAssessment.cs` (assessment),
`Optimizer/SystemReportHtmlRenderer.cs` (rendering),
`Optimizer/AuditReportGenerator.cs` (orchestration + digest).

## Beginner layer

### Purpose

One self-contained, offline HTML report that a technician can hand to a
manager or auditor: ISO-framed assessment first, then the technical evidence
behind it. It opens in any browser with no external JS/CSS (dark mode,
sticky contents, print stylesheet, collapsible tables, table filter), and a
Vietnamese summary is included. Generation is async with progress in Report
& Dispatch; dispatch and silent `/sendreport` (entries 04–05) are unchanged.

### What is inside

**0** Cover/executive summary (asset ID, collector version, timestamp +
timezone, posture score with stated methodology, top risks/recommendations,
redaction state, SHA-256 digest) · **1** ISO/IEC 27001:2022 Annex A
assessment (Pass/Partial/Fail/**Not Assessed**) · **2** ISO/IEC 27005-style
risk register · **3** CIS Benchmark per-check detail · **4** Asset inventory
(hardware, installed software from registry uninstall keys, hotfixes,
drivers) · **5** Processes/services/startup/scheduled tasks · **6** Network
(adapters, listening ports with owning PID, firewall, Wi-Fi profile names
only) · **7** Security posture (Defender/AV, BitLocker, Secure Boot/TPM,
UAC, accounts, execution control, YARA as §7.4) · **8** Reliability/health ·
**9** Prioritized recommendations roadmap · **10** Change diff vs the Batch C
snapshot · methodology/limitations appendix.

### How to read the grades — honestly

- **Not Assessed** means "this tool did not probe evidence for that control".
Unprobed controls are **never** fake-Passed.
- The **posture score is an internal methodology** printed in the report,
not an ISO grade, certification, or compliance claim. The disclaimer is
printed in every report: *mapping/evidence aid only*.
- Risk severity is qualitative likelihood × impact (ISO/IEC 27005 style).
There are **no CVSS scores**, because there is no CVE feed to base them on.

## Technical layer

### Standards mapping (as labelled in Batch G)

| Reference | Used for | Kind |
|---|---|---|
| ISO/IEC 27001:2022 Annex A (93 controls) | §1 rows (A.5.9, A.5.15, A.5.24, A.5.30, A.8.1, A.8.2, A.8.7, A.8.8, A.8.9, A.8.13, A.8.15, A.8.16, A.8.17, A.8.19, A.8.20, A.8.21, A.8.22, A.8.24, A.8.32 + Not Assessed themes) | ISO standard |
| ISO/IEC 27002:2022 | Implementation guidance for the same control set | ISO standard |
| ISO/IEC 27005:2022 | §2 risk identification/analysis style | ISO guidance |
| ISO/IEC 20000-1:2018 Clause 8.2 / 8.5 | Asset/configuration (§4), change context (§10) | ISO standard |
| NIST CSF 2.0 (GV/ID/PR/DE/RS/RC), SP 800-53 Rev. 5 families | Cross-map column only | Framework (not ISO) |
| CIS Controls v8 + CIS Windows 11 Benchmark subset (19 checks) | Cross-map; §3 detail (not the full benchmark) | Framework/benchmark (not ISO) |

Annex A numbers/titles were checked against the published ISO/IEC 27001:2022
list during Batch G. CIS/NIST are always labelled frameworks, never ISO.

### How it works

- Separated layers: collectors gather evidence only (asset/CIS reuse, new
installed-software registry collector HKLM/HKCU 64/32-bit deduped+capped,
`Win32_QuickFixEngineering` hotfixes, processes/services/startup/schtasks
tasks, adapters/listening PID/firewall/Wi-Fi names, Defender/BitLocker/
SecureBoot/TPM/UAC/accounts, drivers/health/history/diagnostics);
assessment turns evidence into Annex A rows, risk register, posture score
and roadmap; renderer produces the HTML. Per-collector timeouts record
honest "not collected/not exposed + reason" notes instead of blanks.
- Canonical SHA-256 covers **all** sections, with redaction (entry 04)
applied **before** the digest, so the digest verifies the exact dispatched
content. YARA findings embed as §7.4 via a heading overload; standalone
YARA export is unchanged.

### Safety / privacy notes

- The report **never collects Wi-Fi passwords** (profile names only), even
though an interactive tool elsewhere may show keys: dispatched reports
must never collect secrets.
- Process publisher text is labelled **unverified** — it is not a verified
signer claim.
- Redaction defaults mask IPs/usernames/Wi-Fi/serials, but the report still
contains detailed inventory. Treat it as sensitive; dispatch only to
intended channels (entry 04).

### Troubleshooting

| Symptom | Likely cause | Action |
|---|---|---|
| Section says "not collected" | Collector timeout or data not exposed (VM, localized Windows) | Read the reason note; it is honest state, not a blank bug |
| Many Not Assessed rows | Controls without probed evidence by design | Expected; do not read as Pass or Fail |
| Digest mismatch after editing HTML | Digest covers canonical payload of all sections | Any edit invalidates it — regenerate instead of editing |
| Report generation slow | Many collectors on real hardware | Progress is shown; per-collector timeouts bound the total — record timing in smoke test |
| Print layout odd | Print stylesheet untested on that browser | Check TOC/collapsibles/page breaks; report browser + version |

### Verified references

- Standards/frameworks as tabled above (names/editions verified in Batch G;
no ISO text is reproduced — consult the published standards for control
wording).
- Project records: `README.md` §6, `CHECKPOINT.md` §1i,
`PROJECT_INSTRUCTIONS.md` Build Issues Log (Batch G design risks).

## Operational playbook (expanded, R3)

### What "standards-based" does and does not claim

The comprehensive report organises evidence using the structure and vocabulary of recognised standards —
ISO/IEC 27001 control themes, CIS Benchmark hardening ideas, and NIST guidance where relevant — so findings can
be discussed with auditors, management, and other technicians in a shared language.

It does not certify compliance, and the internal posture score is a transparent local methodology, not an ISO
grade.

That honesty is operationally important: overstating a report destroys credibility the first time an auditor
asks for the certification body, while a clearly scoped evidence report is genuinely useful in an audit as
supporting material.

When presenting results, say exactly what was collected, when, from which machine, and which checks were not
applicable or not exposed, rather than rounding the story up to "compliant".

Decision-makers can handle scoped truth; what they cannot handle is discovering later that a green summary hid
unexamined areas.

### Reading the report in order

Read the executive summary and assessment first for the shape of the risk, then the vulnerability and
recommendation sections for what to fix, and only then the detailed hardware, software, and process inventories
when a specific claim needs checking.

For each finding, look for the trio that makes it actionable: evidence (what was observed), impact (why it
matters on this machine), and remediation (the concrete next step, ideally linked to a tool in this app such as
CIS checklist, Restore & Undo, or Devices & Drivers).

Findings without evidence are opinions; evidence without impact is trivia; impact without remediation is
anxiety.

Use the report digest/hash when filing or dispatching so recipients can confirm the file they received is the
file that was generated, and generate a fresh report after remediation instead of annotating the old one — the
pair shows progress with provenance.

### Prioritising remediation

Fix in risk order, not report order. Exposed remote access, disabled protection, unsupported operating systems,
and unpatched known-exploited software outrank cosmetic configuration drift.

Group fixes that share a maintenance window and a restore point: create the restore point, apply the batch,
verify with the relevant panel, then regenerate the report.

Where a recommendation conflicts with a business requirement — legacy software needing an old protocol, a
vendor requiring an exception — record the exception, its owner, and its review date rather than silently
skipping the item; an explicit risk acceptance is a control, a silent skip is a future surprise.

For CIS-related items, use the detailed checklist's per-item explanations and blind-tick warnings instead of
bulk-applying: hardening that breaks the user's work gets reverted wholesale, while understood, staged
hardening survives.

### Sharing and retention

A comprehensive report is among the most sensitive files this app produces: it maps hardware, software,
accounts posture, network details, and weaknesses in one document.

Dispatch it only to audiences who need that depth, through the hardened channels, with redaction appropriate to
the audience, and store filed copies with access control and retention limits. For vendor or external sharing,
prefer an extract covering the relevant finding over the full report.

Keep generated reports out of source control and shared downloads folders. Finally, schedule regeneration after
major changes and periodically for trend: a single report is a photograph, a dated series is a control
operating over time, and auditors and managers both trust the series more.

## Tóm tắt tiếng Việt

Batch G xây dựng lại báo cáo HTML thành báo cáo hệ thống toàn diện theo
chuẩn, phần ISO đặt trước: tóm tắt điều hành + điểm posture (phương pháp
nội bộ, ghi rõ trong báo cáo — **không phải** điểm/chứng nhận ISO), đánh giá
Annex A ISO/IEC 27001:2022 (Pass/Partial/Fail/Not Assessed; kiểm soát chưa
có bằng chứng không bao giờ được ghi Pass giả), sổ rủi ro kiểu ISO/IEC
27005 (likelihood × impact, không có điểm CVSS vì không có nguồn CVE), chi
tiết CIS, kiểm kê tài sản/phần mềm, tiến trình/dịch vụ, mạng, tư thế bảo mật
(YARA ở §7.4), độ tin cậy, lộ trình khuyến nghị và diff thay đổi. CIS/NIST
được ghi nhãn là framework, không phải ISO. Báo cáo không bao giờ thu thập
mật khẩu Wi-Fi, redaction áp dụng trước SHA-256 bao phủ mọi phần, và tuyên
bố miễn trừ "chỉ là công cụ hỗ trợ ánh xạ/bằng chứng" được in trong mọi báo cáo.

Phần mở rộng R3 làm rõ báo cáo chuẩn hoá không phải chứng nhận tuân thủ và điểm posture là phương pháp nội bộ
minh bạch, cách đọc báo cáo theo thứ tự tóm tắt–đánh giá–khuyến nghị–chi tiết, yêu cầu bằng chứng/tác động/biện
pháp cho mỗi phát hiện, ưu tiên khắc phục theo rủi ro kèm restore point và ghi nhận ngoại lệ có chủ sở hữu,
cùng kỷ luật chia sẻ/lưu trữ vì báo cáo là bản đồ điểm yếu của máy.
