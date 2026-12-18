# Comprehensive Standards-Based System Report (ISO Sections First)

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
