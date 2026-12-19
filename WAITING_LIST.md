# AIO Tools IT Helpdesk — Waiting List

<!-- toc:start -->
## 📑 Table of Contents

- [Status legend](#status-legend)
- [Integrated snapshot (do not re-queue the done part)](#integrated-snapshot-do-not-re-queue-the-done-part)
- [1. Local core remainders (standalone `.exe`, no cloud required)](#1-local-core-remainders-standalone-exe-no-cloud-required)
- [2. Future cloud plan only (separate project scope — readiness code only, no server)](#2-future-cloud-plan-only-separate-project-scope--readiness-code-only-no-server)
- [3. CIS Benchmark Windows 11 remainder — MOVED TO v1.0.3 — Batch 2 implemented locally 2026-12-19, pending CI + Windows smoke test (ROADMAP §6 item 2, Detailed CIS checklist)](#3-cis-benchmark-windows-11-remainder--moved-to-v103--batch-2-implemented-locally-2026-12-19-pending-ci--windows-smoke-test-roadmap-6-item-2-detailed-cis-checklist)
- [4. Restore Defaults remainder — MOVED TO v1.0.3 — Batch 1 implemented locally 2026-12-19, pending CI + Windows smoke test (ROADMAP §6 item 1, Global Restore Default / undo + restore point)](#4-restore-defaults-remainder--moved-to-v103--batch-1-implemented-locally-2026-12-19-pending-ci--windows-smoke-test-roadmap-6-item-1-global-restore-default--undo--restore-point)
- [5. Drivers remainder — PARTIAL (R3 implemented locally, pending CI + Windows smoke)](#5-drivers-remainder--partial-r3-implemented-locally-pending-ci--windows-smoke)
- [Suggested sequencing (owner decides)](#suggested-sequencing-owner-decides)
- [Tóm tắt tiếng Việt](#tóm-tắt-tiếng-việt)
- [Final-review remainders (2026-12-19)](#final-review-remainders-2026-12-19)
- [Next-phase proposal (2026-12-19) — prioritized options, proposal only](#next-phase-proposal-2026-12-19--prioritized-options-proposal-only)
- [Enterprise / Fleet feature plan (owner-approved 2026-12-19) — WAITING, planned only](#enterprise--fleet-feature-plan-owner-approved-2026-12-19--waiting-planned-only)

<!-- toc:end -->


- **Owner-filtered:** 2026-12-19
- **Baseline:** last owner-confirmed `1.0.2` (backed up locally at `_backup_v1.0.2_2026-12-19/` , never
  committed/pushed).
- **v1.0.3 Preview in progress since 2026-12-19 (Batch 0):** `version.txt` = `1.0.3` for development only — not
    released/confirmed until CI green + Windows 10/11 smoke test + owner confirmation.
- Items moved into v1.0.3 are marked **MOVED TO v1.0.3 — IN PROGRESS** below (§1.4, §1.6, §1.8, §3, §4); every
    other item stays **WAITING** / FUTURE PLAN ONLY / DESIGN-FIRST as marked.
- **Purpose:** the single queue of *remainders only*. Work already integrated locally is marked **DONE** or
  **PARTIAL** below and is **not** re-queued; only the missing remainder of a PARTIAL item appears as a waiting
  item.
- **Status of integrated work:** Batches 0 / B / C / G / D / E / F and the CS0219 fix are applied locally on
  the Mac and are still **pending GitHub Actions CI + Windows 10/11 smoke test**. "DONE" in this file means
  *implemented locally, pending that verification* — it does not mean released or owner-confirmed.
- **Rules for every waiting item:** docs/plan only until the owner approves a batch; no invented code or
  unverified APIs/flags (verify against official documentation first); honest `N/A` / "not exposed" instead of
  fake values; destructive or security-changing actions need confirmation, a before-state snapshot or restore
  point, and a rollback path; secrets never stored in plaintext or committed
- backups stay local only and are never committed/pushed.

## Status legend

| Mark | Meaning |
|---|---|
| **DONE** | Integrated locally; pending CI + Windows smoke test only. Not queued again. |
| **PARTIAL** | A working subset is integrated locally (pending CI + smoke); only the named remainder is queued below. |
| **WAITING** | Not implemented. Queued for a future owner-approved batch. |
| **MOVED TO v1.0.3 — IN PROGRESS** | Selected into the v1.0.3 Preview cycle (ROADMAP §6). In progress, not done, not released; still needs its own batch + CI + Windows smoke test + owner confirmation. |
| **FUTURE PLAN ONLY** | Architecture/planning only. No code in the standalone `.exe` until the owner approves a separate design. |
| **DESIGN-FIRST** | High risk. A written design + owner approval must come before any implementation. |

## Integrated snapshot (do not re-queue the done part)

| Area | Mark | What is already integrated locally (pending CI + Windows smoke) | Remainder queued in |
|---|---|---|---|
| Hardware inventory rework | **DONE** | Grouped/classified Hardware tabs, deduplicated rows, partition cards with Used/Free bars, GiB units, disk model/interface/firmware/serial, SSD temperature/wear/power-on hours when exposed (honest "not exposed" otherwise), Save/Copy without duplicates | — |
| Hardware diagnostics | **PARTIAL** | Quick Test sweep; verified CPU/RAM stress; disk SMART/health + sequential speed; network latency/DNS; battery wear; classified results + CSV | §1.1 |
| Dashboard (live monitor) | **PARTIAL** | Bounded CPU/RAM/Disk/Network arc gauges + sparklines, warm-up sampling, Pause/Resume + 1/2/5 s refresh, beginner hovers | §1.4, §1.5 |
| System history | **PARTIAL** | Reliability timeline (`Win32_ReliabilityRecords` + Event Log crashes/hangs/BSOD/unexpected shutdowns/updates), 7/30/90-day range, category filter, CSV; network scan history and YARA scan history exist in their own tabs | §1.3 |
| CIS Benchmark Windows 11 | **PARTIAL** | 19 live-probed L1/L2 controls, live compliance score %, risk rating + plain-language impact comment per control, Create System Restore Point, Restore Windows Defaults; per-check detail also in the comprehensive report §3 | §3, §4 |
| Comprehensive ISO system report | **PARTIAL** | Standards-based HTML report (ISO sections first, Annex A assessment, risk register, CIS detail, asset/software/process/network/security/reliability sections, recommendations, change diff, SHA-256 digest, redaction before digest, print stylesheet); dispatch hardening, asset JSON/CSV + change diff + weekly schedule integrated alongside | §1.9 |
| Cleaner | **PARTIAL** | Drive & Browser Cleaner (Temp, BSOD dumps, Chrome/Edge/Firefox/Brave), rebalanced layout with selected-count guidance | §1.8 (secure erase is a separate, design-first item — not a cleaner extension) |
| Quick-fix / admin tools | **PARTIAL** | Network Quick Fix (Flush DNS, DHCP renew, Winsock/TCP-IP reset with confirmation), Windows Admin Tools launcher (`sfc`/`DISM`/Event Viewer/Device Manager/…), YARA quarantine + versioned rule-pack update + weekly scan, public IP / speed test / Wake-on-LAN | §1.10 |
| Drivers & Wi-Fi | **PARTIAL** | PnP device health, `pnputil` driver backup/install/remove, official vendor links (Audio/Wi-Fi/LAN/GPU), Wi-Fi profile view/export/restore; **R3:** per-device driver date/status, Catalog search, Authenticode-verified installer run, encrypted Wi-Fi export/import (opt-in passwords) | §5 (per-device versioned backup history only) |
| Knowledge Wiki + hover text | **PARTIAL** | In-repo wiki (index + 8 entries ≥1,500 words each after R3, EN + VN summary); detailed tweak hovers EN/VN/DE/FR/ES/PT/IT/NL/ID (69 each), remaining 19 UI languages keep short tips (RTL AR/FA/KU/UR need native review) | Remaining 19 hover languages (owner/native-review decision) |

---

## 1. Local core remainders (standalone `.exe`, no cloud required)

### 1.1 GPU test + peripherals test + Quick/Full/Stress profiles — IMPLEMENTED locally in Remaining-features
Batch R1 (2026-12-19), pending CI + Windows smoke; true GPU compute/stress + mic-input test remain WAITING (see
below)
- **Scope:** GPU test (identity/driver sanity plus a bounded, cancellable load/render check only if a
  documented, safe method is verified — no invented DirectX/driver tricks); peripherals test for keyboard,
  mouse, audio (input/output), and camera with guided pass/fail steps the user confirms
- named test profiles **Quick / Full / Stress** that compose the existing CPU/RAM/disk/network/battery tests
    plus the new ones, with per-profile duration, thermal/load warning, and cancel.
- **Priority:** P2 (high helpdesk value; diagnostics is already PARTIAL without it).
- **Risk / effort:** Medium risk, medium–large effort. Stress load can heat/throttle weak machines; camera/mic
  tests touch privacy-sensitive devices and must be opt-in, local-only, and never record/store media. GPU load
  testing is the riskiest part — design and verify the method before coding.
- **Depends on:** existing `DiagnosticsPanel` /`HardwareDiagnosticsHelper` result table; a verified GPU-test
  approach (official docs) before implementation.
- **Implemented in R1 (pending verification, not released):** Profiles Quick/Full/Stress in Diagnostics tab 1
  (Stress: thermal warning, cancel, classified results); GPU inventory/driver/reported AdapterRAM via
  `Win32_VideoController` (uint32 caveat printed) + bounded offscreen GDI+ 2D render smoke explicitly labelled
  NOT GPU stress (no DXGI/DirectX load invented)
- peripheral presence via `Win32_Keyboard`
    /`Win32_PointingDevice`/`Win32_SoundDevice`/`Win32_Printer`/`Win32_PnPEntity` Camera/Image (presence only,
    no capture) + guided keyboard/mouse test area + 880 Hz `Console.Beep` tone with operator Heard/Not Heard.
- **Still WAITING remainder:** true GPU compute/3D stress (needs a verified documented approach), microphone
    input level test (privacy/opt-in design), printer functional test page.
- Original scope below kept for traceability.

### 1.2 Browser inventory/extensions + local-account policy UI detail — PARTIAL (collectors + UI implemented in
v1.0.3 Batch 3 Browser & Account Security tab, pending CI + Windows smoke; report-collector sharing +
Brave/custom profiles still WAITING, see §1.6 remainder)
- **Scope:** installed browsers with versions and their extensions (name, version, enabled state, source/store
  where readable) collected read-only; richer local-account policy detail in the UI
  (account/admin/lockout/password-policy posture beyond what the report §7 already collects), plain-language
  meaning per row.
- **Priority:** P2.
- **Risk / effort:** Low–medium risk, medium effort. Extension stores differ per browser and per profile; read
  only documented/stable locations, tolerate locked/missing profile files, never read browsing history,
  cookies, or saved passwords. Account policy values must be probed, never assumed.
- **Depends on:** report collectors (`SystemReportCollectors`) so UI and report share one collector; redaction
  rules for usernames.

### 1.3 Restore-point list/create UI + scan-history timeline — PARTIAL (restore-point list/create implemented
in v1.0.3 Batch 1 Restore & Undo tab, pending CI + Windows smoke; unified scan-history timeline implemented
locally in R1, pending CI + Windows smoke)
- **Scope:** list existing Windows System Restore Points (date, description, type) with a Create button in a
  classified UI (creation already exists in the CIS panel); one unified scan-history timeline merging what
  already exists separately — reliability history, network LAN scan history, YARA scan results, diagnostics
  runs — filterable by type/date with CSV export.
- **Priority:** P2 (restore-point list is a quick win; unified timeline is the larger half).
- **Risk / effort:** Low risk, medium effort. Restore-point enumeration/creation APIs must be verified against
  Microsoft Learn; deleting restore points is out of scope unless separately approved (destructive). Timeline
  must not duplicate or mutate the source histories.
- **Depends on:** existing history/scan stores (`scan-history.json`, `yara-scans/` , reliability timeline); §4
  snapshot work benefits from the same restore-point UI.
- **Implemented in R1 (pending verification, not released):** `ScanHistoryStore` persists
  diagnostic/YARA/report events to `%APPDATA%\AIO_Tools_ITHelpdesk\scan-history.json` (cap 1000, titles/counts
  only, URL-redacted, best-effort so recording never breaks a scan); recording hooks in Diagnostics `RunSuite`
  + guided records, YARA scan completion, and `AuditReportGenerator.BuildAndSave`
- Dashboard & History tab 3 timeline with type (Diagnostic/YARA/Report) + date-range filters and filtered CSV
    export.
- It does not merge/mutate the reliability, LAN-scan, or YARA source histories — those stay in their tabs.
- Original scope below kept for traceability.

### 1.4 Dashboard GPU / temperature / fan / battery live tiles — MOVED TO v1.0.3 — Batch 5 implemented locally 2026-12-19, pending CI + Windows smoke test (ROADMAP §6 item 5, Modern Overview dashboard)

- **Implemented in Batch 5 (pending verification, not released):** Overview/Tổng quan first/home tab with
  summary strip (incl.
- GPU identity/driver), health score + deductions/not-counted, PASS/WARN/CRIT/INFO cards, live bars + 60 s dual
    charts for CPU/temperature/RAM/clock/disk/battery; temperature via disk reliability counter then ACPI
    thermal zone (labelled), battery %/wear/charging, honest "—"/not-counted where not exposed.
- **Still not implemented (by design, no documented interface):** fan speed and GPU utilization values - listed
    as not counted in-panel; a future batch would need a verified documented source before showing either.
- **R1 addition (pending CI + smoke):** Dashboard live tab sensor strip probes GPU name/driver + battery
    charge/wear, points temperature to Overview (disk/ACPI when exposed, else N/A), and shows
    fan/GPU-utilization/GPU-temperature as N/A with reasons.
- Remainder stays WAITING on a verified documented sensor source.
- Original scope below kept for traceability.
- **Scope:** additional live tiles beside CPU/RAM/Disk/Network: GPU utilization, temperature, fan speed, and
  battery (charge %, charging state, wear) — each tile shows an honest **N/A / "not exposed by this
  hardware/driver"** when the value cannot be read through a documented interface.
- No estimated or invented sensor values.
- **Priority:** P2.
- **Risk / effort:** Medium risk, medium effort.
- Sensor access is the hard part: many laptops/desktops expose no documented temperature/fan API to a .NET
    Framework app, and vendor/kernel-driver approaches are out of scope for the standalone `.exe` .
- Expect N/A on much hardware; the tile design must make N/A look intentional, not broken.
- **Depends on:** Batch 0 dashboard sampling/gauge framework; a verified sensor-source decision per tile before
  coding (battery is the most tractable, fan the least).

### 1.5 Notification center + opt-in threshold alerts — IMPLEMENTED locally in Remaining-features Batch R2 (2026-12-19), pending CI + Windows smoke test

- **Implemented in R2 (pending verification, not released):** Alerts & Audit tab 1-2, master opt-in default
  OFF, disk/SMART/battery/temp/WU-Event20/startup-baseline checks, start+manual+periodic-while-running,
  snooze/dismiss/history, tray balloon separate opt-in.
- **Remainder WAITING:** alert forwarding is §2.3 cloud; firewall/AV-off and pending-update-count alerts not
    added (would need their own verified collectors/threshold design).
- **Scope:** in-app notification center (list, unread state, dismiss, history) plus **opt-in** threshold alerts
  (e.g. low disk, SMART warning, firewall/AV off, pending updates, repeated critical errors) with per-alert
  enable/disable and quiet behavior.
- Alerts are local by default; forwarding them anywhere is §2 cloud scope, not this item.
- **Priority:** P2–P3.
- **Risk / effort:** Low–medium risk, medium effort.
- Alert fatigue and false positives are the main risks; thresholds need sensible defaults, hysteresis/cooldown,
    and plain-language "what to do" text.
- Background monitoring must stay bounded (no sampling while hidden, as the dashboard already enforces) unless
    the owner approves a tray/background design.
- **Depends on:** dashboard/health collectors; §1.4 tiles if temperature/battery alerts are wanted.

### 1.6 Browser-extension audit + MFA/account posture — MOVED TO v1.0.3 — Batch 3 implemented locally 2026-12-19, pending CI + Windows smoke test (ROADMAP §6 item 3)

- **Implemented in Batch 3 (pending verification, not released):** Browser & Account Security tab — read-only
  Chrome/Edge manifest + Firefox extensions.json audit with LOW/REVIEW/HIGH-ATTENTION EN+VN review prompts,
  local accounts/administrators + NetUserModalsGet password/lockout policy, honest not-verifiable labelling for
  Microsoft-vs-local, cloud MFA and Windows Hello/PIN/biometric, EN+VN guidance.
- **Still WAITING remainder:** Firefox granted-permission assessment and Chromium enabled-state (need verified
    preference-store/permission formats), Brave/other Chromium browsers (profile paths not yet verified),
    custom `--user-data-dir` profiles, report §7 integration of extension/account posture.
- Original scope below kept for traceability.
- **Scope:** audit view over §1.2 extension inventory (unknown/sideloaded extensions, broad permissions where
  readable, stale versions — flagged as *review prompts*, not malware verdicts); MFA/account posture summary
  (local vs Microsoft/Entra account type, Windows Hello/PIN presence where probeable, admin-account count,
  guest/built-in admin state) with plain-language guidance.
- **Priority:** P3 (after §1.2).
- **Risk / effort:** Medium risk, medium effort. Posture probing can easily over-claim: anything not directly
  probeable must read "not assessed", consistent with the report's never-fake-Pass rule. No credential, token,
  or authenticator data is ever read.
- **Depends on:** §1.2 inventory collectors; report §7 security-posture collectors for consistency.

### 1.7 Signed append-only local audit log — IMPLEMENTED locally in R2 (2026-12-19), pending CI + Windows smoke test

- **Implemented in R2 (pending verification, not released):** hash-chained JSONL + HMAC-SHA256 DPAPI local key,
  verify/export UI, hooks via RecordAudit (undo/CIS/restore/erase) + quarantine + dispatch + playbooks.
- Tamper-evident only, limit printed.
- **Remainder WAITING:** central audit §2.5; log rotation/anchoring to external timestamp authority not
    implemented.
- **Scope:** a local, append-only audit log of security-relevant actions taken through the app (hardening
  applies, CIS applies/restores, quarantine actions, driver installs, report dispatches, secure-erase actions
  if ever built): timestamp, action, target, before/after where safe, result — hash-chained (each entry covers
  the previous entry's hash) and signed/anchored so tampering or truncation is detectable
- viewer + export; no secrets or file contents in entries.
- **Priority:** P2 (foundation for §1.10 playbooks, §3 safe-apply, §4 rollback, and any future §2 central log).
- **Risk / effort:** Medium risk, medium effort. "Signed" needs an honest design: a local key the same user can
  replace only proves tamper-evidence, not non-repudiation — wording must say so. Log growth, rotation, and
  privacy (usernames/paths) need redaction-aware rules.
- **Depends on:** existing per-feature logs (delivery log, quarantine audit) as entry sources; key-storage
  decision (DPAPI pattern from Batch B).

### 1.8 Secure Erase / Media Sanitization (NIST SP 800-88) — MOVED TO v1.0.3 — Batch 4 implemented locally 2026-12-19, pending CI + Windows smoke test (ROADMAP §6 item 4)

- **Implemented in Batch 4 (pending verification, not released):** Secure Erase tab — Decide
  (Clear/Purge/Destroy EN+VN, media advice, decision helper), file/folder Clear overwrite (preview, 1/3 passes,
  zero/random, Flush(true), sampled verification, rename+truncate+delete, protected/link/UNC/drive-root
  refusal, locked-file reporting, progress/cancel), bounded free-space wipe (non-system drive only, ≥1 GiB/5%
  reserve, cleanup in finally), sanitization certificate JSON+TXT+HTML in `%APPDATA%` with record SHA-256 +
  Batch 1 audit entry, typed confirmation + acknowledgement + double confirm.
- **Guidance-only remainder (by design, not queued as code):** Purge (manufacturer/BIOS Secure Erase/Sanitize,
    BitLocker crypto-erase) and Destroy (certified service) are documented in-tab with operator-attested
    records; disk/partition erase and system-drive sanitization from the running app remain deliberately
    unimplemented and would need a new design + owner approval.
- Original scope below kept for traceability.
- **Scope (design only until approved):** a written design mapping the feature to **NIST SP 800-88**
  media-sanitization guidance (method selection per media type, verification, and a sanitization
  record/certificate), target-disk identification safeguards, and failure handling — *before* any code.
- **Never one-click:** no single button may erase a disk; any future flow needs multi-step confirmation,
    unambiguous target identity (model/serial/size), system/boot-disk refusal, and a completion record.
- Free-space wiping, file shredding, and whole-disk sanitization are different operations and must not be
    conflated in UI wording.
- **Priority:** P3, and blocked on design + explicit owner approval regardless of priority.
- **Risk / effort:** **High risk**, large effort. Wrong-target erasure is irreversible data loss; SSD/NVMe
  behavior (wear-leveling, over-provisioning) makes overwrite claims easy to overstate, so claims must match
  what the chosen method actually guarantees. This is the highest-risk item on this list.
- **Depends on:** §1.7 audit log (sanitization record). §1.3/§4 restore/snapshot concepts do **not** protect
  against erasure and must not be presented as if they do.

### 1.9 License-key display (where legally/technically readable) + unused-software hints + UI tab — IMPLEMENTED locally in R2 (2026-12-19), pending CI + Windows smoke test

- **Implemented in R2 (pending verification, not released):** Software & License tab
  inventory/license/unused>180d; Windows partial key + OA3 masked/reveal in-memory only; Office ClickToRun
  info, no Office key; last-used unknown (no UserAssist).
- **Remainder WAITING:** none queued unless owner wants a verified last-used source design.
- **Scope:** a classified UI tab showing license/activation information **only where it is legally and
  technically readable** through documented interfaces (e.g.
- Windows activation state; product keys only where Windows itself exposes them to the owner/admin — no
    key-recovery tricks, no bypassing protection); unused-software hints (installed software with install
    date/size and last-used signals where honestly available, labelled as hints for review, never
    auto-uninstall); the tab also hosts the installed-software list the report already collects.
- **Priority:** P3.
- **Risk / effort:** Medium risk, medium effort.
- License keys are sensitive: masking by default, reveal on explicit action, excluded from reports/dispatch
    unless the owner separately approves, redaction-aware. "Unused" inference is unreliable — wording must
    prevent accidental removal of needed software.
- **Depends on:** Batch G installed-software collector; Batch B redaction/DPAPI patterns for any stored value
  (prefer not storing keys at all).

### 1.10 PDF export + guided remediation playbooks with rollback — IMPLEMENTED locally in R2 (2026-12-19), pending CI + Windows smoke test (PDF = print guidance decision, no library)

- **Implemented in R2 (pending verification, not released):** PDF decision = guidance (Export PDF (print) opens
  print-ready HTML + Microsoft Print to PDF EN/VN steps, no dependency, no automation claim); Playbooks tab 5
  playbooks restore-point-first, linked tools, verify/rollback guidance, audit-logged.
- **Remainder WAITING:** PDF library only if owner later approves dependency/license review; more playbooks
    (firewall/AV off, failed service, CIS fail) as catalog additions.
- **Scope (PDF):** export the comprehensive HTML report to PDF — first decide *guidance vs library*: either
  documented print-to-PDF guidance using the existing print stylesheet (zero new dependency), or a PDF library
  decision (license, size, .NET Framework 4.8 compatibility, offline rendering fidelity) approved by the owner
  before adding any dependency.
- **Scope (playbooks):** guided remediation playbooks for common findings (e.g. firewall/AV off, low disk,
  failed service, CIS fail) as step-by-step flows: explain → snapshot/restore point → apply one change → verify
  → **rollback** if verification fails or the user aborts; every step logged.
- **Priority:** P2 for the PDF decision (small), P2–P3 for playbooks (larger, high helpdesk value).
- **Risk / effort:** PDF guidance = low risk/small effort; PDF library = medium (dependency + licensing +
  rendering differences).
- Playbooks = medium–high risk, large effort: automated remediation touches system state, so each playbook
    needs its own before-state capture and tested rollback; no playbook ships without its rollback path.
- **Depends on:** report print stylesheet (exists); §1.7 audit log, §4 snapshot/rollback engine, §3 per-item
  restore for CIS playbooks.

---

### 1.11 Utilities remainders — PDF library features + WebP + PDF compression — PARTIAL (Utilities batch implemented locally 2026-12-19, pending CI + Windows smoke; items below WAITING)

- **Implemented in Utilities batch (pending verification, not released):** Utilities tab (amber) — PDF info /
  images-to-PDF / extract embedded JPEGs (dependency-free), screenshot capture+annotate+history+opt-in hotkey,
  batch image compression (Light/Balanced/Strong). See README §14.
- **PDF library decision (recorded):** CI runs `nuget restore` (build.yml/ci.yaml) and `packages.config` exists
  (Newtonsoft.Json 13.0.4, embedded as resource; release ZIP ships exe+config+YARA+rules only).
- PDFsharp: MIT up to **6.2.4**, dual **AGPL-3.0/commercial from 6.5.0** with a mandatory license call in code.
- Pinning 6.2.4 (netstandard2.0 core / net462 GDI) into this old-style packages.config net48 project, embedding
    or packaging its DLL(s) + MIT license file, and proving offline behaviour cannot be verified without a CI
    run + Windows smoke test; an accidental future package update would silently cross into AGPL.
- Decision: **no PDF dependency in this batch** (consistent with R2 print-guidance decision); revisit only as
    an owner-approved pinned-version batch with license file in `LICENSES/` , packaging updated, and a "never
    update past 6.2.4 without legal review" guard.
- **WAITING on that decision:** PDF merge, split, rotate, reorder pages, password protect/remove, metadata
  editing, true PDF compression (recompressing images inside a PDF), extracting non-JPEG embedded images
  (Flate/JPX/CCITT), reading metadata/pages hidden in compressed object streams.
- **WAITING (separate dependency):** WebP decode/encode — `System.Drawing` on .NET Framework 4.8 has no WebP
  codec (verified against GDI+ encoder list behaviour); needs its own library decision. WebP files are
  currently reported SKIPPED with the reason.
- **Priority:** P2 (merge/split are common helpdesk asks); **Risk/effort:** medium (licensing trap + packaging
  + net48 restore), small code once the library is proven in CI.
- **Depends on:** owner approval of pinned PDFsharp 6.2.4 (MIT) or an alternative; CI proof of
  restore+build+packaging; Windows smoke test with real-world PDFs (object streams, encrypted, scanned).

---

## 2. Future cloud plan only (separate project scope — readiness code only, no server)

> **R3 readiness (2026-12-19, pending CI + smoke):** local Cloud Readiness tab (disabled default, HTTPS
> endpoint settings saved locally and never contacted), payload schemas (`docs/cloud/`), local signed-script
> verifier, and [CLOUD_ROADMAP.md](CLOUD_ROADMAP.md) now exist.
>
> Everything below (server, sync, RBAC, push, forwarding, central audit) remains **WAITING/FUTURE PLAN ONLY**
> exactly as written.

> Planning only. The standalone `.exe` must keep working fully offline with no mandatory cloud backend.
> Anything below needs its own architecture, threat model, privacy review, and owner approval before
> implementation, and would likely be a separate service/agent rather than a feature bolted into the current
> app.

### 2.1 Fleet Inventory Sync — FUTURE PLAN ONLY

- **Scope:** opt-in sync of asset inventory (Batch C asset ID/profile/collectors) from many endpoints to a
  central fleet view, with per-device consent, data-minimization (what fields leave the machine), and offline
  queueing.
- **Priority:** Future (after local core remainders).
- **Risk / effort:** High risk, large effort. Inventory data is sensitive (serials, users, IPs, software
  lists); transport security, identity, retention, and deletion must be designed first. Redaction defaults from
  Batch B are the starting point, not a substitute for a privacy design.
- **Depends on:** Batch C asset inventory (integrated); §2.4 grouping/RBAC for who may see the fleet.

### 2.2 Remote Policy/Script Push (signed, admin approval, audit) — FUTURE PLAN ONLY

- **Scope:** centrally authored policies/scripts pushed to endpoints only when **signed**, **approved by an
  admin**, scoped to a device/group, with dry-run/preview, expiry, and a full audit trail on both sides;
  endpoints reject unsigned, expired, or out-of-scope payloads.
- **Priority:** Future; last among the cloud items to build, first to design carefully.
- **Risk / effort:** **High risk**, large effort. This is remote code execution by design — signing-key
  custody, approval workflow, rollback of a bad push, and abuse resistance decide whether it is safe at all.
  Never reuse report-dispatch channels (Teams/Slack/Telegram/email) as a command channel.
- **Depends on:** §1.7 audit log, §2.4 RBAC, §2.5 central audit; a signing design the owner approves.

### 2.3 Alert Forwarding — FUTURE PLAN ONLY

- **Scope:** forward §1.5 threshold alerts (and selected health events) to a central destination with
  per-device opt-in, deduplication/cooldown, and offline store-and-forward; local notification center remains
  the source of truth on the device.
- **Priority:** Future.
- **Risk / effort:** Medium–high risk, medium–large effort. Alert storms, sensitive content in alerts, and
  channel abuse are the main risks; payloads must be minimal and redaction-aware.
- **Depends on:** §1.5 notification center + thresholds; §2.1 identity/transport design.

### 2.4 Device Grouping + basic RBAC — FUTURE PLAN ONLY

- **Scope:** group devices (site/department/role) and basic role-based access (viewer / operator / admin)
  governing who can see inventory, receive alerts, approve pushes, and read audit logs.
- **Priority:** Future, but design before §2.1–§2.3 ship anything.
- **Risk / effort:** High risk, large effort. Authorization mistakes expose the whole fleet; needs a real
  identity provider decision — do not invent home-grown auth.
- **Depends on:** identity/auth architecture decision; §2.1 fleet identity.

### 2.5 Central Audit Log — FUTURE PLAN ONLY

- **Scope:** central, append-only collection of §1.7 local audit entries (hash-chain verifiable end-to-end),
  with retention, search, and export; gaps/tampering on an endpoint must be detectable centrally.
- **Priority:** Future.
- **Risk / effort:** Medium–high risk, large effort. Clock skew, offline gaps, and privacy/retention rules need
  explicit handling; central log becomes a high-value target.
- **Depends on:** §1.7 local signed append-only log format; §2.4 RBAC for log access.

---

## 3. CIS Benchmark Windows 11 remainder — MOVED TO v1.0.3 — Batch 2 implemented locally 2026-12-19, pending CI + Windows smoke test (ROADMAP §6 item 2, Detailed CIS checklist)

Implemented in Batch 2 (pending verification, not released): detailed checklist over the existing 19 controls
(18 L1 + 1 L2) — per-item category/level/PASS-FAIL-N/A (N/A excluded from
denominator)/expected-vs-actual/equal-weight score with printed methodology + L1/L2 sub-scores
(scored/not-scored not recorded in app data, labelled honestly), EN+VN meaning + blind-tick risk (19/19),
status/level/category filters + search, bulk apply limited to safe L1+Low subset, per-item apply (risky
confirmation + restore-point prompt + re-probe + audit), per-item restore to Windows default.

**Still WAITING remainder:** expanding the catalog beyond the current 19 controls toward the full CIS Windows
11 Benchmark (each added control needs a verified probe + pinned Benchmark version/scored status), and exact
before-value snapshot restore (current per-item restore = recorded Windows default).

The bullets below are the original remainder scope, kept for traceability. Already integrated before Batch 2
(PARTIAL): 19 live-probed L1/L2 controls, compliance score %, risk rating + impact comment per control,
restore-point creation, Restore Windows Defaults, report §3 detail.

- **Full in-app checklist** — expand beyond the current 19 controls toward the full CIS Windows 11 benchmark
  checklist in-app, with level/profile filtering and search.
- *Priority P2; effort large (catalog size + per-control probe/apply/restore); risk medium — every added
    control needs a verified probe, never a guessed registry value.
- Depends on a maintainable control-catalog format.*
- **CIS score/level** — score broken down by level (L1 vs L2) and category, with the denominator and exclusions
  stated (not-assessed controls never counted as pass).
- *Priority P2; effort small–medium once the catalog exists; risk low if methodology is printed beside the
    score, as the report already does.*
- **Plain-language meaning comment per item** — extend the existing impact comment pattern so *every* checklist
  item explains in beginner language: what it means, why it matters, what may break, and who should skip it.
- *Priority P2; effort medium (writing, EN + VN); risk low.
- Depends on the full checklist.*
- **Blind-tick risk warning** — explicit guardrails against ticking everything: bulk-select warnings, high-risk
  items excluded from bulk apply, per-item acknowledgement for breaking changes.
- *Priority P1 within this section (safety); effort small–medium; risk of *not* doing it is misconfiguration on
    real machines.*
- **Expected vs actual** — show expected value and actual probed value side by side per item (report §3 already
  does this; bring it fully into the in-app checklist). *Priority P2; effort medium; risk low. Depends on probe
  returning raw values, not just pass/fail.*
- **Safe-apply** — apply flow with pre-checks, restore point/snapshot first, one control or a reviewed subset
  at a time, post-apply re-probe verification, and honest failure reporting.
- *Priority P1–P2; effort medium–large; risk medium–high without it.
- Depends on §4 snapshot/rollback and §1.7 audit log.*
- **Per-item restore** — restore a single control to its before-state (or Windows default) without resetting
  everything.
- *Priority P2; effort medium; risk medium.
- Depends on before-state capture per item (§4) — controls applied before capture existed can only offer
    default-restore, and the UI must say so.*

---

## 4. Restore Defaults remainder — MOVED TO v1.0.3 — Batch 1 implemented locally 2026-12-19, pending CI + Windows smoke test (ROADMAP §6 item 1, Global Restore Default / undo + restore point)

Implemented in Batch 1 (pending verification, not released): Restore & Undo tab with recorded tweak toggle
history + Undo Selected/Undo All (existing inverse handlers, honest toggle-state-only snapshot limit), Global
Restore Defaults with preview + two confirmations + optional CIS defaults, restore-point list/create with
verification and honest 24-hour-throttle reporting, audit entries.

The bullets below are the original remainder scope, kept for traceability; anything beyond toggle-state undo
(raw registry/service before-value snapshots, Execution Control undo, silent-template changes) remains
unimplemented and would need a new owner-approved batch.

Already integrated before Batch 1 (PARTIAL): CIS-panel Restore Windows Defaults + Create System Restore Point.

- **Global tweak undo** — undo Optimizer tweaks (General / Windows 10-11 / Advanced), Execution Control blocks,
  and service changes from one place, not only CIS controls.
- *Priority P1–P2; effort large (every tweak needs a defined inverse); risk medium–high — an incorrect inverse
    is worse than none, so undo must be per-tweak verified.
- Depends on before-state capture below.*
- **Settings snapshot before change** — automatically capture before-state (registry/policy/service values)
  before the first change in a session/batch, stored locally with timestamp and scope.
- *Priority P1 within this section (foundation); effort medium; risk low–medium (snapshot contents are
    local-only, never committed; exclude secrets).
- Depends on §1.7 audit log for the record of what changed.*
- **One-click rollback** — roll back a whole batch/session to its snapshot in one reviewed action, with a
  preview of what will change and post-rollback verification.
- *Priority P2; effort medium–large; risk medium — partial rollback must be reported honestly, never as full
    success.
- Depends on snapshot + per-item restore (§3).*
- **Restore-point integration** — offer/create a Windows System Restore Point as part of apply flows (not only
  from the CIS panel), show the §1.3 restore-point list before/after, and explain the difference between app
  snapshot rollback and Windows System Restore.
- *Priority P2; effort small–medium; risk low.
- Depends on §1.3 restore-point UI.*

---

## 5. Drivers remainder — PARTIAL (R3 implemented locally, pending CI + Windows smoke)

Already integrated (PARTIAL): PnP device health, `pnputil` driver backup/install/remove, official vendor links
for Audio/Wi-Fi/LAN/GPU, Wi-Fi profile view/export/restore.

**R3 added:** per-device status/provider/version/driver-date, Microsoft Update Catalog hardware-ID search,
install/rollback guidance, Authenticode verification with run-only-when-trusted + explicit confirmation +
restore-point prompt, encrypted Wi-Fi export/import (opt-in passwords, AES/PBKDF2 or DPAPI).

No drivers bundled (licence/size unverified). Queued remainder only:

- **Backup/restore polish, per-device versioned** — per-device driver backup history with versions/dates,
  selective restore of one device's driver, and clear labelling of which backup matches which hardware.
- *Priority P2; effort medium; risk medium — restoring a wrong/older driver can break a device, so hardware-ID
    matching and confirmation are required.
- Depends on existing `pnputil` export/import.*
- **Encrypted Wi-Fi profile export/restore — IMPLEMENTED locally in R3 (pending CI + smoke).** Original scope:
  export Wi-Fi profiles (which contain passwords) only into an encrypted file with a user-set passphrase, and
  restore from it; plaintext `key=clear` export stays behind its existing warning.
- *Priority P1–P2 (security); effort medium; risk medium — passphrase handling and format choice must use
    documented, standard cryptography, never home-grown encryption.
- Depends on a verified crypto/format decision; exported files are local-only secrets, never committed.*
- **Basic driver install assistance — IMPLEMENTED locally in R3 (pending CI + smoke; guidance + verified
  installer, no bundled drivers).** Original scope: guided install for the four essential categories: bundle a
  small driver **only if license and size allow**, otherwise link to the official vendor download (current
  behavior); **Install / Remove buttons** per device with confirmation
- **signature verification** before install (publisher/signature check with honest result — unsigned or
    mismatched drivers are refused or require explicit owner-level acknowledgement, never silently installed).
- *Priority P2–P3; effort medium–large; risk high if done loosely (wrong driver = broken display/network;
    untrusted driver = kernel-level compromise), which is why signature verification and official-source-only
    rules are part of the item, not optional extras.
- Depends on per-device versioned backup above so a bad install can be rolled back.*

---

## Suggested sequencing (owner decides)

1. **Safety foundations first:** §4 snapshot-before-change, §3 blind-tick warning + safe-apply, §1.7 audit log,
  §5 encrypted Wi-Fi export.
2. **Helpdesk value next:** §1.1 diagnostics profiles/peripherals, §1.3 restore-point UI + timeline, §1.4
  dashboard tiles (honest N/A), §1.5 notifications, §3 full CIS checklist.
3. **Then:** §1.2/§1.6 browser + account posture, §1.9 license/unused-software tab, §1.10 PDF decision then
  playbooks, §5 driver install polish.
4. **Design-gated:** §1.8 Secure Erase (design + owner approval before any code).
5. **Separate future project:** §2 cloud plan (design/RBAC/privacy first; remote push last).

---

## Tóm tắt tiếng Việt

- **Mục đích:** Đây là danh sách chờ duy nhất, do chủ dự án lọc ngày 2026-12-19, chỉ chứa **phần còn thiếu**.
- Việc đã tích hợp cục bộ được đánh dấu **DONE** (xong, chờ CI + kiểm thử Windows) hoặc **PARTIAL** (xong một
    phần) và không xếp hàng lại.
- Batches 0/B/C/G/D/E/F và bản sửa CS0219 đã áp dụng trên máy Mac, vẫn chờ GitHub Actions CI và smoke test
    Windows 10/11; chưa tăng phiên bản (vẫn `1.0.2` ).
- **Đã xong / một phần:** Làm lại màn hình Hardware = **DONE** (chờ CI). Diagnostics, Dashboard, History, CIS,
  báo cáo ISO toàn diện, Cleaner, Quick-fix = **PARTIAL** — chỉ phần thiếu mới nằm trong danh sách chờ.
- **§1 Phần lõi cục bộ còn thiếu:** kiểm tra GPU + thiết bị ngoại vi (bàn phím/chuột/âm thanh/camera) + hồ sơ
  Quick/Full/Stress; kiểm kê trình duyệt/extension + chi tiết chính sách tài khoản cục bộ; danh sách/tạo
  Restore Point + dòng thời gian lịch sử quét; ô Dashboard GPU/nhiệt độ/quạt/pin (hiển thị N/A trung thực khi
  không đọc được); trung tâm thông báo + cảnh báo ngưỡng tùy chọn (opt-in)
- kiểm toán extension + tư thế MFA/tài khoản; nhật ký kiểm toán cục bộ append-only có ký/hash-chain; **Secure
    Erase theo NIST SP 800-88 là DESIGN-FIRST, rủi ro cao, không bao giờ một-click**; hiển thị license key chỉ
    khi đọc được hợp pháp/kỹ thuật + gợi ý phần mềm ít dùng + tab UI; xuất PDF (quyết định hướng dẫn in hay thư
    viện) + playbook khắc phục có hướng dẫn kèm rollback.
- **§2 Cloud — chỉ là kế hoạch tương lai:** Fleet Inventory Sync; Remote Policy/Script Push (có ký, admin phê
  duyệt, audit); Alert Forwarding; Device Grouping + RBAC cơ bản; Central Audit Log.
- Không viết code vào bản `.exe` độc lập cho đến khi có thiết kế riêng được chủ dự án duyệt; bản standalone
    phải chạy offline hoàn toàn.
- **§3 CIS Windows 11 còn thiếu:** checklist đầy đủ trong app, điểm/level CIS rõ phương pháp tính, bình luận ý
  nghĩa dễ hiểu cho từng mục, cảnh báo chống tick mù (blind-tick), expected vs actual, safe-apply
  (snapshot/restore point trước, kiểm chứng sau), khôi phục từng mục (per-item restore).
- **§4 Restore Default còn thiếu:** hoàn tác tweak toàn cục, snapshot cài đặt trước khi thay đổi, rollback
  một-click có xem trước, tích hợp Restore Point vào luồng áp dụng (khôi phục CIS hiện có là PARTIAL).
- **§5 Drivers còn thiếu:** sao lưu/khôi phục theo từng thiết bị có phiên bản, xuất/khôi phục Wi-Fi profile
  **mã hóa**, cài driver cơ bản audio/Wi-Fi/LAN/display (chỉ đóng gói nhỏ khi giấy phép/dung lượng cho phép,
  còn lại liên kết chính thức; nút Install/Remove; xác minh chữ ký trước khi cài).
- Các tab hiện có là PARTIAL.
- **Thứ tự gợi ý:** nền tảng an toàn trước (snapshot, cảnh báo blind-tick/safe-apply, audit log, Wi-Fi mã hóa),
  rồi giá trị helpdesk, Secure Erase phải qua thiết kế + duyệt riêng, cloud là dự án tương lai tách biệt.
- Mọi mục đều cần chủ dự án duyệt theo batch trước khi triển khai; tài liệu này không tự nó cho phép viết code.

## Final-review remainders (2026-12-19)

- Sidebar group headers, animated gauge interpolation, card hover elevation, per-module header gradient,
  100/125/150 % DPI screenshot pass, RTL native review — design direction in `docs/DESIGN_SYSTEM.md` §9; each
  needs an owner-approved batch + Windows screenshots.
- Nothing here is implemented by being listed.

## Next-phase proposal (2026-12-19) — prioritized options, proposal only

Full table with effort/risk/value/dependencies: [ROADMAP.md](ROADMAP.md) §7. Summary queue (each item still
needs an owner-approved batch; nothing is implemented by being listed):

| Priority | Option | Effort | Risk | Value | Depends on |
|---|---|---|---|---|---|
| P0 | CI + Windows 10/11 smoke test + release 1.0.3 (owner commit/push, packaged-ZIP verification, owner confirmation, GitHub Release from draft) | S | Low | Highest | Owner git + Windows test machine |
| P1 | PDF library decision (pin PDFsharp 6.2.4 MIT vs 6.5+ AGPL/commercial vs dependency-free), then merge/split/rotate/reorder/password/metadata/PDF-compression (§1.11) | S decision / M build | Medium (licence) | High | Owner licence decision, CI embedding proof |
| P1 | Code signing, then installer/MSIX (signed ZIP first) | M (MSIX M–L) | Medium | High | Cert budget/identity, CI secrets |
| P1 | Auto-update (signed feed, verify-before-apply, rollback, opt-in) | M | Medium–High | High | Code signing, P0 release discipline |
| P2 | Sidebar group headers/animation/DPI screenshot pass (`docs/DESIGN_SYSTEM.md` §9) | S–M | Low | Medium | P0 screenshot baseline |
| P2 | Hover detailed catalog for remaining 19 languages + native/RTL review | M | Low–Medium | Medium | Native reviewers |
| P2 | Sensor drivers for temp/fan/GPU-util (or keep honest N/A) | M–L | High if ring-0 | Medium | Licence + driver-signing + security review |
| P2 | Secure Erase Purge partner path (manufacturer/BIOS/certified Destroy hand-off, attested records; no in-app purge code) | S–M | Medium | Medium | Owner-approved design |
| P2 | CIS catalog expansion beyond 19 probed controls; true GPU compute test | M | Medium | Medium | Verified probes per item |
| P3 | Cloud backend MVP — read-only fleet inventory + central audit + alert forwarding (§2) | L | High | High (fleet) | Separate architecture/privacy design |
| P3 | Fleet grouping + RBAC (§2.4) | L | High | High (fleet) | Cloud MVP |
| P3 last | Signed script/policy push with approval/rollout/revoke (§2.2) | L | Highest | High (fleet) | MVP + RBAC + signing + key management |

- **Tóm tắt:** Ưu tiên P0 là CI + smoke test Windows + phát hành 1.0.3; tiếp theo quyết định thư viện PDF, ký
  số (code signing) rồi auto-update; các mục P2 là hoàn thiện/polish; cloud/fleet/RBAC/script-push là dự án
  riêng, thiết kế và duyệt trước, script-push làm cuối cùng.
- Chi tiết effort/risk/value/dependencies ở ROADMAP §7.

## Enterprise / Fleet feature plan (owner-approved 2026-12-19) — WAITING, planned only

Full plan, rationale, and deferred-item table: [ROADMAP.md](ROADMAP.md) §8. Current local app is
**26 tabs** (not 31 as the external analysis stated); History & Recovery, CIS Win11/Win10 profiles,
YARA Forge packs, and License Copy button already exist locally and are not re-queued. Everything below
is **WAITING / planned, not implemented**; each item needs its own owner-approved batch + CI + Windows
smoke. Overview stays protected (no code affecting it without explicit owner confirmation).

| Priority | Item | Status | Safety shape |
|---|---|---|---|
| P0 | Finish 1.0.3 (push/CI/Windows smoke/owner confirm/release) | WAITING (gate) | Feature freeze until gate passes |
| P0 | Authenticode signing (cert, timestamp, CI secrets, verify) | WAITING | Signed ZIP before installer |
| P0 | Headless audit JSON export (redacted, schema-validated, exit codes) | WAITING | No GUI, no secrets, offline |
| P1 | Incident Ticket Bundle (redacted ZIP + SHA-256 manifest) | WAITING | No ticket credentials in exe |
| P1 | AD/Entra/GPO/NTP diagnostics | WAITING | Read-only, conflict warnings |
| P1 | Infra Service Matrix + TLS expiry + inbound firewall audit | WAITING | Read-only |
| P1 | Role Lock L1 mode (signed/admin config, fail closed) | WAITING | Hides Secure Erase/IFEO/Registry/unsafe |
| P1 | Policy Exporter (.reg / Intune PS / AppLocker XML) | WAITING | Review-only, never auto-apply to domain |
| P2 | Fleet Aggregator (folder/SMB JSON, read-only dashboard) | WAITING | No agent, no remote commands |
| P2 | Patch/EOL baseline catalog + version-risk wording | WAITING | No invented CVE claims |
| P2 | Department baselines + drift measurement | WAITING | Apply via exporter + AD/Intune only |
| P2 | Hardware refresh planning report | WAITING | Aggregated export only |
| P3 | On-prem Fleet Hub + GLPI/Snipe-IT/Wazuh/Grafana connectors | FUTURE PLAN ONLY | Separate project, read-only first |
| P3 | Signed pull policy + grouping/RBAC | DESIGN-FIRST | Signing/RBAC/threat model first |

**Deferred/rejected for the exe (reasons + alternatives + conditions in ROADMAP §8):** remote
control/commands (RMM risk), auto-push GPO (domain-wide lockout risk; export-only instead), active
rogue-DHCP probing (network disturbance; passive only), LLDP/CDP (capture driver/EDR/proprietary;
optional module only), CVE feed in exe (stale/mapping risk; hub/catalog instead), becoming RMM/EDR
(different product). None of these is implemented or approved by being listed.

- **Tóm tắt:** P0 chốt 1.0.3 + ký số + headless JSON; P1 Ticket Bundle, AD/Entra/GPO/NTP chỉ đọc,
  Infra Matrix/TLS/Firewall audit, Role Lock L1, Policy Exporter chỉ xuất file review; P2 Fleet
  Aggregator đọc JSON, Patch/EOL, baseline phòng ban, báo cáo thay thiết bị; P3 Fleet Hub/connector/
  signed pull/RBAC là project riêng. Hoãn/loại trong exe: điều khiển từ xa, tự đẩy GPO, dò rogue DHCP
  chủ động, LLDP/CDP, CVE feed trong exe, biến app thành RMM/EDR — lý do và điều kiện xem lại ở
  ROADMAP §8.
