# AIO Tools IT Helpdesk — Product Roadmap & Progress Tracker

<!-- toc:start -->
## 📑 Table of Contents

- [1. Completed Milestones](#1-completed-milestones)
- [2. Priority Next Features (IT Helpdesk Toolkit)](#2-priority-next-features-it-helpdesk-toolkit)
- [3. Recommended Repository & Folder Structure (Future Refactor)](#3-recommended-repository--folder-structure-future-refactor)
- [4. Screened Waiting List (Feasibility & Integration Backlog)](#4-screened-waiting-list-feasibility--integration-backlog)
- [5. Owner Waiting List (2026-12-19) — see WAITING_LIST.md](#5-owner-waiting-list-2026-12-19--see-waitinglistmd)
- [6. v1.0.3 Preview — In Progress (started 2026-12-19, Batch 0)](#6-v103-preview--in-progress-started-2026-12-19-batch-0)
- [7. Next-Phase Proposal — Deployment / Implementation Options (2026-12-19, proposal only)](#7-next-phase-proposal--deployment--implementation-options-2026-12-19-proposal-only)
- [8. Enterprise / Fleet Feature Plan (owner-approved 2026-12-19 — planned, not implemented)](#8-enterprise--fleet-feature-plan-owner-approved-2026-12-19--planned-not-implemented)

<!-- toc:end -->


This document tracks completed modules, in-progress engineering work, and prioritized IT Helpdesk features for
upcoming releases.

---

## 1. Completed Milestones

- [x] **Core Upstream Stabilization** — Verified baseline against `01_OriginalSourceCode` (`hellzerg/optimizer`
  core).
- [x] **Execution Control v2 (`ExecutionControlPanel`)** — Horizontal tabs, multi-column live Registry/IFEO
  status table (Red/Green/Amber), top toolbar, HKCU test mode, syntax-highlighted inspector, and
  pending-changes `Apply` button.
- [x] **Network Monitor & Diagnostics (`NetworkMonitorPanel`)** — 8 tabs: Adapters + real-time GDI+ throughput
  chart, Connections (PID), Listening Ports (PID), Process Sockets, ARP + OUI Vendor, DNS Cache + Flush, Wi-Fi
  Analyzer, LAN Subnet Scanner.
- [x] **ISO/IEC 27001 Audit Reporting (`ApplicationConfigPanel`)** — HTML audit report with SHA-256 digest +
  Teams/Slack/Discord/Telegram/SMTP dispatch.
- [x] **UI/UX Modernization** — Obsidian Slate Dark theme, `Segoe UI Variable` /`Inter`/`Cascadia Mono`
  typography, single-line bottom system status bar (fixed top-left OS/version overlap), English default with
  First-Run language selector.
- [x] **CIS Benchmark Windows 11 + Restore Defaults (`CisBenchmarkPanel`)** — 19 live-probed Windows 11 CIS
  L1/L2 controls, live compliance score `%` , mandatory risk & side-effect comments, one-click Windows System
  Restore Point (`SystemRestore` WMI), and one-click **Restore Defaults**.
- [x] **Devices, Drivers, Wi-Fi Backup & Health (`DeviceDriverPanel`)** — 4 tabs: PnP Device Health (error
  filter + error code descriptions), Driver Backup/Install/Remove (`pnputil`) + Essential Driver Official Links
  (Audio/Wi-Fi/LAN/GPU), Wi-Fi Profiles & Password Backup/Restore (`netsh`), and System Health + Windows Admin
  Tools Launcher (`sfc`/`DISM`/Winsock/Event Viewer/Device Manager).
- [x] **GitHub Actions CI/CD** — Automated `windows-latest` MSBuild + `Optimizer.exe` artifact packaging.
- [x] **Phase 2 Panels (implemented, pending CI build + Windows smoke test)** — `DashboardPanel` (live
  CPU/RAM/Disk/Network gauges + `Win32_ReliabilityRecords` history), `YaraScannerPanel` (`yara64.exe` CLI +
  `rules/*.yar` management + ISO 27001 Section 7 attachment), `DiagnosticsPanel` (CPU/RAM stress, SMART + disk
  speed, network latency, battery wear).
- Code separated per module: helper = data/tests, panel = UI only, shared `PanelUi` .

---

## 2. Priority Next Features (IT Helpdesk Toolkit)

### P1 — Device Management (`DeviceManagerPanel`)

*High-value daily helpdesk tool for troubleshooting hardware, drivers, and peripherals.*
- [ ] **PnP Device Inventory & Health** (`Win32_PnPEntity` / `CM_Get_DevNode_Status` ): Filter by **Error /
  Warning / Disabled / Unknown devices** (yellow bang `ConfigManagerErrorCode != 0` ) with plain-English error
  explanations.
- [ ] **Quick Device Actions:** Enable / Disable device, Restart device, Open Driver Properties, Export Driver
  List (`pnputil /enum-drivers`), Backup 3rd-party drivers (`pnputil /export-driver * <dir>`).
- [ ] **USB & Peripheral History:** Inspect connected/historical USB storage devices
  (`HKLM\SYSTEM\CurrentControlSet\Enum\USBSTOR`), USB mass-storage block/allow toggle (`USBSTOR\Start = 4`),
  and Bluetooth/Audio/Camera quick check.
- [ ] **Laptop Battery & Disk SMART Health:** Battery design vs full-charge capacity, wear %, cycle count
  (`powercfg /batteryreport` or WMI `BatteryFullChargedCapacity` ), plus Disk SMART failure prediction
  (`MSStorageDriver_FailurePredictStatus`).

### P2 — YARA Rule Malware & IOC Triage Scanner (`YaraScannerPanel`)

*Feasible and high-value for Helpdesk incident triage — recommended architecture below.*
- [x] **Engine Architecture:** Auto-locate official `yara64.exe` (next to exe / `tools\` / PATH / browse) as an
  external CLI engine via `ProcessStartInfo` — no shell, quoted arguments, `-N` /`-a`/`-z`, capped threads,
  timeout + cancellation, stdout parsing.
- Never auto-downloaded (supply-chain safety).
- No native `libyara.dll` P/Invoke.
- [x] **Rule Pack Management:** Local `rules/` directory (`.yar` / `.yara` , subfolder categories),
  tick-to-enable, import without overwrite, syntax validation against an empty probe file. **Correction:** YARA
  `-C` means *compiled rules*, not validation — do not use it as a validator.
- [x] **Targeted Helpdesk Scans:** Suspicious folder/file, Downloads, Temp, Startup folders, or running process
  memory (`yara64.exe <rules> <PID>`).
- [x] **Action & Reporting:** SHA-256 + size per finding, copy-hash, open matched folder, standalone HTML
  export, and findings attach automatically as Section 7 (A.8.7 / A.5.24) of the ISO 27001 HTML Audit Report.
- (Quarantine copy intentionally not implemented — destructive action needs its own owner-approved design.)

### P3 — Windows Troubleshooting & Incident Triage

- [ ] **Event Log & BSOD Crash Analyzer:** Parse `System` / `Application` Critical & Error events (last 24h/7d)
  + `C:\Windows\Minidump\*.dmp` summary with top error codes.
- [ ] **One-Click System Repair Suite:** Guided progress UI for `sfc /scannow` ,
  `DISM /Online /Cleanup-Image /RestoreHealth` , `chkdsk /scan` , Windows Update cache reset
  (`SoftwareDistribution`), and Print Spooler queue reset.
- [ ] **Windows Services & Scheduled Tasks Manager:** Quick search/restart for common helpdesk services
  (`Spooler`, `wuauserv` , `Winmgmt` , `Dhcp` , `Dnscache` , `LanmanWorkstation` , `AudioSrv` ).
- [ ] **Network Quick-Fix Toolkit:** One-click Winsock reset (`netsh winsock reset`), TCP/IP stack reset
  (`netsh int ip reset`), DHCP renew (`ipconfig /release && /renew`), Proxy/WinHTTP inspector & reset, and
  Port/TCP connectivity tester (`Test-NetConnection` equivalent).

### P4 — Enterprise / Domain / Active Directory Helpdesk Utilities

- [ ] **Domain & GPO Diagnostics:** Display AD domain join status (`dsregcmd /status` for Entra ID / Hybrid
  Join), logon server, `gpupdate /force` , and `gpresult /h` HTML export.
- [ ] **User Profile & Disk Space Analyzer:** Identify bloated folders (`%TEMP%`, `WinSxS` ,
  `SoftwareDistribution` , Outlook `.ost` /`.pst`, Downloads), large file finder (>100 MB), and safe profile
  cleanup.
- [ ] **Quick Support & Remote Assistance Launcher:** Quick buttons for System Info export, Screenshot/Steps
  Recorder, Quick Assist, RDP status toggle, and Helpdesk Ticket Bundle (ZIP of logs + specs + network
  diagnostics).

### P5 — Security Hardening & Packaging

- [ ] **Attack Surface Reduction (ASR) & Protocol Hardening:** Toggle LLMNR, NetBIOS over TCP/IP, WPAD, SMB
  signing, and Defender ASR rules.
- [ ] **AppLocker / WDAC Policy Exporter:** Export Execution Control selections as Enterprise GPO/Intune XML
  policies.
- [ ] **Code Signing & Rebranding Pipeline:** Parameterized build script (`AssemblyInfo`, icon, accent palette)
  and Authenticode signing in GitHub Actions.

---

## 3. Recommended Repository & Folder Structure (Future Refactor)

When ready to standardize the repository layout for a multi-module enterprise toolkit:

```text
ITHelpdesk-Toolkit/                 # or AIO-Helpdesk-Suite / HelpdeskOps-Toolkit
├── .github/workflows/              # build.yml (CI artifact) + release.yml
├── docs/                           # AUTOMATION.md, FAQ.md, ROADMAP.md, ARCHITECTURE.md
├── rules/                          # Optional YARA .yar rule packs
├── templates/                      # Unattended JSON deployment profiles (Win10/Win11)
├── src/
│   ├── HelpdeskToolkit.sln         # Renamed from Optimizer.sln
│   └── HelpdeskToolkit/            # Renamed from Optimizer/
│       ├── Core/                   # Helpers (Utilities, Options, Logger, Audit)
│       ├── Diagnostics/            # NetworkMonitor, NetworkScanner, DeviceManager, YaraEngine
│       ├── Hardening/              # OptimizeHelper, ExecutionControl, SilentOps
│       ├── UI/                     # Forms/, Controls/, Theme/
│       └── Resources/              # i18n/, Scripts/, Assets/
└── tests/                          # Unit tests (config parsing, OUI lookup, rule validation)
```

*(Keep `01_OriginalSourceCode/` excluded in `.gitignore` and stored outside the published repo once upstream
comparison is complete.)*

---

## 4. Screened Waiting List (Feasibility & Integration Backlog)

*All items below were screened for a standalone `.NET Framework 4.8` Windows Helpdesk `.exe` (no mandatory
cloud backend or proprietary kernel drivers).*

### Summary Feasibility Matrix

| # | Feature | Verdict | Priority | Notes / Technical Approach |
|---|---------|---------|----------|----------------------------|
| 1 | **CIS Benchmark Windows 11 (Interactive Checklist + Score + Risk Notes)** | ✅ **Integrate** | **P1 (High)** | Live Registry/Policy/Service check (`PASS`/`FAIL`), CIS ID, plain-language explanation & breaking-change warning per item, compliance score %, export to ISO 27001 HTML report. |
| 2 | **Restore Defaults & Rollback Engine** | ✅ **Integrate** | **P1 (High)** | Auto-create Windows System Restore Point (`SystemRestore` WMI) + JSON/Registry before-state snapshot + one-click "Restore All to Windows Defaults". |
| 3 | **Driver & Wi-Fi Backup / Essential Driver Manager** | ✅ **Integrate (Hybrid)** | **P1 (High)** | `pnputil /export-driver *` for full driver backup, `netsh wlan export profile key=clear` for Wi-Fi SSID/password backup, PCI Hardware ID detection + curated `drivers-feed.json` download links (Audio/Wi-Fi/LAN/GPU) + `pnputil` Install/Remove buttons. *(Do not bundle 100MB+ vendor drivers inside the `.exe`.)* |
| 4 | **Real-Time Health Dashboard** | ✅ **Integrate** | **P2** | Single-screen overview: live CPU/RAM/Disk/Network gauges (`PerformanceCounter` + `NetworkMonitor`), security status (Firewall/AV), disk space warnings, quick actions. |
| 5 | **Enhanced System Information (Security & Software Posture)** | ✅ **Integrate** | **P2** | Extend `IndiciumHelper` with `root\SecurityCenter2` (Antivirus, Firewall, AntiSpyware), installed browsers/versions, startup summary, and OS activation/uptime. |
| 6 | **System History & Reliability Timeline** | ✅ **Integrate** | **P2** | Query `Win32_ReliabilityRecords` (app crashes, Windows updates, failures), Event Log unexpected shutdowns (ID `41`/`6008`), Restore Points, and local hardware/software snapshot diffs. |
| 7 | **Monitoring & Alert Center** | ✅ **Integrate** | **P2** | In-app notification banner/carousel + optional tray alerts for low disk (<15%), pending Windows Updates, Firewall/AV off, SMART warnings, and recent critical errors. |
| 8 | **Windows Admin Tools & Support Hub** | ✅ **Integrate (Quick Win)** | **P2** | One-click launcher for `devmgmt.msc`, `services.msc`, `eventvwr.msc`, `resmon`, `msinfo32`, `dxdiag`, `ncpa.cpl`, `appwiz.cpl`, `gpedit.msc`, elevated PowerShell/CMD. |
| 9 | **Hardware Diagnostics Suite (Practical Subset)** | ⚠️ **Partial (15–25 Core Tests)** | **P3** | Implement practical Helpdesk tests (CPU stress, RAM allocation test, Disk SMART + Read/Write speed, Network latency/DNS, Battery wear, Audio endpoint check). **Skip** "300+ ring-0 PC-Doctor hardware tests" (requires proprietary kernel drivers). |
| 10 | **Toolbox Remote (Cloud Fleet Management)** | ❌ **Defer / Separate Project** | **Out of Scope** | Requires cloud backend, auth/RBAC, database, and persistent endpoint agent (full RMM platform). Recommend pairing with open-source RMM (MeshCentral / Tactical RMM) or Intune instead of embedding in standalone `.exe`. |

---

### Detailed Waiting List Checklist

#### A. CIS Benchmark Windows 11 Module (`CisBenchmarkPanel`)

- [ ] Structured JSON catalog (`cis-win11-benchmark.json`) containing CIS Level 1 & Level 2 controls for
  Windows 11.
- [ ] Columns: `CIS ID` | `Control Name` | `Level (L1/L2)` | `Current State (PASS/FAIL)` |
  `Risk & Side-Effect Explanation` .
- [ ] Mandatory human-readable warning comment on every control (explains what breaks if enabled, e.g., Windows
  Hello, Store, Print Spooler, SMBv1 legacy devices) to prevent accidental misconfiguration.
- [ ] Live Compliance Score (`%` passed) + selective apply (never blind "select all") + export into the ISO/IEC
  27001 Audit Report.

#### B. Restore Defaults & Safety Rollback

- [ ] Pre-apply checkpoint: prompt to create a Windows System Restore Point before bulk hardening.
- [ ] Automatic JSON/Registry snapshot (`Backups/baseline_<timestamp>.json`) capturing original values before
  first change.
- [ ] One-click **Restore Windows Defaults** button (reverts all Optimizer tweaks, Execution Control blocks,
  and service changes safely) + per-tab reset.

#### C. Driver & Wi-Fi Backup / Essential Driver Manager (`DriverManagerPanel`)

- [ ] **Backup Drivers:** One-click export of all 3rd-party drivers (`pnputil /export-driver * <folder>`) +
  Restore from backup folder (`pnputil /add-driver <folder>\*.inf /subdirs /install`).
- [ ] **Backup Wi-Fi Profiles & Passwords:** Export saved SSIDs & passwords (`netsh wlan export profile
  folder=<folder> key=clear`) with security warning + one-click import on new machine (`netsh wlan add
  profile`).
- [ ] **Essential Driver Hub (Audio, Wi-Fi, LAN, Display):**
- Auto-detect active PCI/PnP hardware (`Win32_PnPSignedDriver` — Realtek, Intel, NVIDIA, AMD, Qualcomm,
    Broadcom).
- Lightweight drivers/utilities: direct install/remove button via `pnputil` .
- Heavy drivers (GPU/Chipset/OEM bundles): official vendor download links managed via `drivers-feed.json` so
    users download & install safely without bloating `Optimizer.exe` .

#### D. PC-Doctor-Style Monitoring & Diagnostics (Screened)

- [ ] **Real-Time Dashboard:** Live CPU, RAM, Disk I/O, Network RX/TX, Health Score, and Alert Carousel.
- [ ] **System Information Pro:** Add Antivirus/Firewall (`root\SecurityCenter2`), Browsers, Startup, and
  Windows Update status to Hardware Inspector.
- [ ] **System History:** Timeline of unexpected shutdowns (`41`/`6008`), app crashes
  (`Win32_ReliabilityRecords`), Restore Points, and hardware/software changes.
- [ ] **Core Hardware Diagnostics:** Quick & Stress tests for CPU, RAM, Disk SMART & speed, Network, Battery
  wear, and Audio.
- [ ] **Windows Tools Launcher:** Quick shortcuts to native Windows administrative consoles.

---

## 5. Owner Waiting List (2026-12-19) — see WAITING_LIST.md

The authoritative, owner-filtered queue of **remainders only** is **[WAITING_LIST.md](WAITING_LIST.md)**
(linked from the README Documentation Index).

It supersedes the screened list in §4 above wherever they overlap: work integrated locally (Batches
0/B/C/G/D/E/F + CS0219, pending CI + Windows smoke test) is marked **DONE/PARTIAL** there and is not re-queued;
only the missing remainder is listed, each with a priority suggestion, risk/effort note, and dependency.

- **§1 Local core remainders:** GPU + peripherals test + Quick/Full/Stress profiles; browser
  inventory/extensions + local-account policy UI; restore-point list/create UI + scan-history timeline;
  Dashboard GPU/temperature/fan/battery tiles (honest N/A); notification center + opt-in threshold alerts;
  browser-extension audit + MFA/account posture; signed append-only local audit log
- Secure Erase / Media Sanitization (NIST SP 800-88, design-first, high risk, never one-click); license-key
    display where legally/technically readable + unused-software hints + UI tab; PDF export
    (guidance-or-library decision); guided remediation playbooks with rollback.
- **§2 Future cloud plan only:** Fleet Inventory Sync; Remote Policy/Script Push (signed, admin approval,
  audit); Alert Forwarding; Device Grouping + basic RBAC; Central Audit Log. Planning only — the standalone
  `.exe` stays fully offline until a separate design is owner-approved.
- **§3 CIS Windows 11 remainder:** full in-app checklist, CIS score/level, plain-language meaning comment per
  item, blind-tick risk warning, expected vs actual, safe-apply, per-item restore (current 19 controls + score
  + restore = PARTIAL).
- **§4 Restore Defaults remainder:** global tweak undo, settings snapshot before change, one-click rollback,
  restore-point integration (CIS restore exists = PARTIAL).
- **§5 Drivers remainder:** per-device versioned backup/restore polish, encrypted Wi-Fi profile export/restore,
  basic driver install for audio/Wi-Fi/LAN/display (bundle small only if license/size allow, else official
  links; install/remove buttons; signature verification; existing tabs = PARTIAL).

Nothing in WAITING_LIST.md is implemented by being listed; each item still needs an owner-approved batch. EN
primary + VN summary in that file.

---

## 6. v1.0.3 Preview — In Progress (started 2026-12-19, Batch 0)

> **Status: in-progress / Preview only — NOT released.** `version.txt` is bumped to `1.0.3` for development;
> v1.0.3 is not a confirmed or released version until GitHub Actions CI is green, the Windows 10/11 smoke test
> passes from the packaged ZIP, and the owner confirms the completed version.
>
> Last owner-confirmed baseline remains `1.0.2` , backed up locally (never committed/pushed) at
> `_backup_v1.0.2_2026-12-19/` before any v1.0.3 edit.
>
> Commit names during this cycle: `Preview_1.0.3_<Short change or error name>` .

Owner-selected v1.0.3 scope (moved from [WAITING_LIST.md](WAITING_LIST.md) ; all other waiting items stay
WAITING):

- [x] **(1) Global Restore Default / undo + restore point — implemented locally in Batch 1 (2026-12-19),
  pending CI + Windows smoke test, NOT done/released** — Restore & Undo tab: recorded tweak toggle history
  (before/after state snapshot in `%APPDATA%` , honest toggle-state-only limit) with Undo Selected/Undo All
  replaying the existing inverse handlers, Global Restore Defaults with preview + two confirmations + per-tweak
  results (optional CIS defaults via existing helper), restore-point list/create with post-create verification
  and honest 24-hour-throttle/System-Protection-off reporting, audit entries for every action (WAITING_LIST §4,
  plus the restore-point UI part of §1.3
- the unified scan-history timeline half of §1.3 stays WAITING).
- Remaining verification: CI green, then Windows smoke (toggle -> history -> undo, cancelled-confirmation
    switches record nothing, undo-all, global preview/restore, restore-point list/create incl. throttled second
    create).
- Suggested commit name: `Preview_1.0.3_Global Restore Default undo restore point` .
- [x] **(2) Detailed CIS checklist — implemented locally in Batch 2 (2026-12-19), pending CI + Windows smoke
  test, NOT done/released** — detailed in-app checklist over the existing **19 probed controls (18 L1 + 1 L2
- subset, not the full CIS Benchmark — expanding the catalog beyond 19 remains future work)**: per-item
    category/level-profile/PASS-FAIL-N/A (N/A excluded from denominator)/risk/expected-vs-actual/weight,
    equal-weight score with printed methodology + L1/L2 sub-scores (scored/not-scored not recorded in app data,
    labelled honestly, no invented CIS IDs/scores), EN+VN meaning + blind-tick risk per item (19/19 catalog),
    status/level/category filters + search, bulk apply limited to safe L1+Low subset (risky checked items
    skipped/reported), per-item apply with risky-item confirmation + restore-point prompt + re-probe
    verification + audit, per-item restore to Windows default (WAITING_LIST §3).
- Suggested commit name: `Preview_1.0.3_Detailed CIS checklist score meaning risk restore` .
- [x] **(3) Browser-extension audit + MFA/account posture — implemented locally in Batch 3 (2026-12-19),
  pending CI + Windows smoke test, NOT done/released** — Browser & Account Security tab
  (`BrowserAccountPostureHelper` + `BrowserAccountSecurityPanel` ): read-only Chrome/Edge manifest + Firefox
  extensions.json audit (profiles never modified, cookies/passwords/history never read) with
  LOW/REVIEW/HIGH-ATTENTION EN+VN review prompts (broad host access, sensitive permissions, no update_url, MV2,
  stale, non-AMO source), search/filter/CSV
- local accounts/admins (Win32_UserAccount/GroupUser, SID-based kind) + password/lockout policy
    (NetUserModalsGet, no shell parsing); honest limits — Microsoft-vs-local not reliably distinguishable,
    cloud MFA not verifiable locally, Windows Hello/PIN/biometric not verifiable from .NET 4.8 WinForms (WinRT
    probe), EN+VN guidance instead (WAITING_LIST §1.6 + the §1.2 inventory collectors it needs
- Firefox permissions/Chromium enabled state not assessed).
- Suggested commit name: `Preview_1.0.3_Browser extension MFA account posture` .
- [x] **(4) Secure Erase / Media Sanitization (NIST SP 800-88) — implemented locally in Batch 4 (2026-12-19),
  pending CI + Windows smoke test, NOT done/released** — Secure Erase tab (`SecureEraseHelper` +
  `Controls/SecureErasePanel` ): Decide tab (Clear/Purge/Destroy EN+VN classification per NIST SP 800-88 Rev.
- 1 primary source, Rev.
- 2 supersession stated, media advice + decision helper + beginner warnings); **implemented Clear only** —
    file/folder overwrite (preview, 1 NIST pass/optional 3, zero/random, Flush(true), sampled verification,
    rename+truncate+delete, progress/cancel, locked-file reporting, protected/link/UNC/drive-root refusal) and
    bounded free-space wipe (non-system drive only, ≥1 GiB/5% reserve, cleanup in finally)
- **Purge/Destroy guidance-only** (manufacturer/BIOS Secure Erase, BitLocker crypto-erase conditions, certified
    Destroy; no disk/partition erase code, system-drive refusal explained) with operator-attested records;
    sanitization certificate JSON+TXT+HTML in `%APPDATA%` with record SHA-256 + Batch 1 audit entry; typed
    confirmation + acknowledgement + double confirm (WAITING_LIST §1.8).
- Suggested commit name: `Preview_1.0.3_Secure Erase NIST 800-88 wizard certificate` .
- [x] **(5) Modern Overview dashboard — implemented locally in Batch 5 (2026-12-19), pending CI + Windows smoke
  test, NOT done/released** — new Overview/Tổng quan **first/home tab** (`OverviewHealthHelper` +
  `Controls/OverviewPanel` , Dashboard & History kept): admin badge, Quick Cleanup -> Cleaner, summary strip
  Machine/OS/CPU/RAM/Disk/GPU/Battery/System-drive (physical vs logical cores, RAM sticks/GiB, SSD
  model/interface/GiB-primary, GPU, battery %/wear/charging, C: free/total), health score 0-100 with printed
  deduction methodology (shutdowns, C: free <15/<10%, SMART/disk health, battery wear, driver problems, RAM
  pressure, exposed temperature, disabled TPM) + explicit not-counted list
  (temperature/TPM/SMART/battery/fan/GPU-utilization when not exposed), PASS/WARN/CRIT/INFO health cards, 1 s
  live severity bars with hatched warn/crit zones + amber-red gradients (CPU/temp/RAM/clock/disk MB/s/battery),
  60 s dual charts (CPU+clock
- temp+RAM+disk), Obsidian dark + light Palette, responsive wrap, EN+VN hovers (WAITING_LIST §1.4;
    fan/GPU-utilization remain honest not-counted - no documented interface).
- Suggested commit name: `Preview_1.0.3_Modern Overview health score severity dashboard` .

- [x] **(6) Packaging — published exe rename (owner convention, implemented locally 2026-12-19, pending CI
  packaging run + Windows smoke test, NOT done/released)** — published names `AIO_Helpdesk_Tools_<Version>.exe`
  / `AIO_Helpdesk_Tools_<Version>.exe.config` / `AIO_Helpdesk_Tools_<Version>.zip` (e.g.
- `AIO_Helpdesk_Tools_1.0.3.exe` in `AIO_Helpdesk_Tools_1.0.3.zip` , CI artifact `AIO_Helpdesk_Tools_1.0.3` )
- packaging only (csproj/assembly stay `Optimizer` ), config renamed with the exe per .NET Framework
    `<executable name>.exe.config` rule, `version.txt` single source of truth with `X.Y.Z` validation, tag
    leading `v` stripped and tag/`version.txt` mismatch failing packaging, `SHA256SUMS.txt` lists published
    names, one hard-coded `Optimizer.exe` scheduled-task fallback fixed to the running exe's actual name.
- Suggested commit name: `Preview_1.0.3_Rename published exe AIO_Helpdesk version` .

- [x] **(7) Remaining-features Batch R1 — diagnostics profiles + GPU/peripherals + scan-history timeline +
  sensor strip — implemented locally 2026-12-19, pending CI + Windows smoke test, NOT done/released** —
  Diagnostics Profiles Quick/Full/Stress (Stress thermal warning + cancel), GPU inventory
  (`Win32_VideoController`, AdapterRAM uint32 caveat) + GDI+ 2D render smoke labelled not-GPU-stress,
  peripheral presence (WMI/PnP, camera presence only, no capture) + guided keyboard/mouse/audio-tone
  confirmation (`GpuPeripheralDiagnosticsHelper`)
- unified scan-history timeline (`ScanHistoryStore`, local JSON cap 1000) recording diagnostic/YARA/report
    events, Dashboard tab 3 filter type/date + CSV; Dashboard sensor strip (GPU/battery probed, temp via
    Overview, fan/GPU-util N/A with reasons).
- WAITING_LIST §1.1/§1.3 timeline/§1.4 remainder updated.
- Suggested commit name: `Preview_1.0.3_Remaining diagnostics profiles scan timeline` .
- [x] **(8) Remaining-features Batch R2 — notification center + opt-in threshold alerts, hash-chained audit
  log, license/unused-software UI, PDF print guidance, guided playbooks — implemented locally 2026-12-19,
  pending CI + Windows smoke test, NOT done/released** — Alerts & Audit tab (default-off alerts:
  disk/SMART/battery/temp/WU Event 20/startup baseline, snooze/dismiss/history, tray balloon opt-in
- JSONL SHA-256+HMAC DPAPI audit chain with verify/export and hooks for
    undo/CIS/quarantine/erase/dispatch/restore/playbooks, tamper-evident limit stated); Software & License tab
    (Uninstall inventory + CSV no keys, Windows partial key, OA3 masked/reveal, Office info, >180d candidates
    observation-only); Export PDF (print) guidance with no new dependency
- Playbooks tab (5 playbooks, restore point first, linked existing tools, verify/rollback, audit-logged).
- WAITING_LIST §1.5/§1.7/§1.9/§1.10 updated.
- Suggested commit: `Preview_1.0.3_Remaining alerts audit license PDF playbooks` .
- [x] **(9) Remaining-features Batch R3 — driver install assistance, encrypted Wi-Fi export, mask ICO, hover
  IT/NL/ID, Wiki ≥1,500 words/entry, cloud readiness — implemented locally 2026-12-19, pending CI + Windows
  smoke test, NOT done/released** — Devices & Drivers per-device status/provider/version/date + official
  vendor/Microsoft Catalog links + Authenticode-verified installer run (signature shown, explicit confirm,
  restore-point prompt
- no bundled drivers); encrypted Wi-Fi export/import (opt-in passwords, AES-256+HMAC/PBKDF2 or DPAPI,
    preview-then-confirm `netsh` import, secret-free audit); `optimizer.ico` regenerated 16–256 px from LogoArt
    mask (`scripts/generate-optimizer-ico.py`); detailed hovers complete for IT/NL/ID (69 each; 19 languages
    remain short-tip, RTL needs native review); Wiki 8 entries ≥1,500 words
- Cloud Readiness tab (disabled default, HTTPS settings local-only/no network, payload schemas in `docs/cloud/`
    , local signed-script verifier, `CLOUD_ROADMAP.md` ; server = WAITING).
- Suggested commit: `Preview_1.0.3_Remaining drivers wifi ico hover wiki cloud readiness` .

Nothing above is implemented by being listed here; each item lands in its own owner-approved batch with
separated helper/UI code, beginner hover text, self-review, and CI + Windows smoke verification before it can
be called done.

- [x] **(10) Final total review + aesthetics polish — implemented locally 2026-12-19, pending CI + Windows
  screenshot smoke test, NOT done/released** — static audit (csproj/catch/escaping/i18n/YAML/PowerShell),
  sidebar scrolling fix, logical tab order, module accents + semantic severity tokens, body fonts ≥10 pt, EN/VN
  tab keys, `docs/DESIGN_SYSTEM.md` .
- **Verification:** matrix in CHECKPOINT §1x.
- Suggested commit: `Preview_1.0.3_Final review UI polish aesthetics` .

- [x] **(11) Utilities batch — PDF Tools / Screenshot / File Compression — implemented locally 2026-12-19,
  pending CI + Windows smoke test, NOT done/released** — new Utilities tab (amber, one sub-tab per feature):
  dependency-free PDF info/images-to-PDF/extract-JPEGs
  (merge/split/rotate/reorder/password/metadata/PDF-compression WAITING on pinned PDFsharp 6.2.4-MIT vs
  6.5-AGPL decision, WAITING_LIST §1.11)
- screenshot full/window/region + annotate/pixelate/undo/clipboard/save/history/opt-in hotkey; batch image
    compression Light/Balanced/Strong with before/after % (WebP unsupported honestly).
- Suggested commit: `Preview_1.0.3_Utilities pdf screenshot compression` .

---

## 7. Next-Phase Proposal — Deployment / Implementation Options (2026-12-19, proposal only)

> **Proposal only — nothing here is implemented or approved by being listed.** Each option still needs its own
> owner-approved batch, separated helper/UI code, self-review, CI green, and Windows smoke verification. v1.0.3
> itself is completed locally (Batches 0–5, rename, R1–R3, final review, Utilities — CHECKPOINT §1z) and stays
> **Preview / not released** until CI + Windows 10/11 smoke test + owner confirmation.
>
> Effort: S ≤1 batch, M = 2–4 batches, L = multi-week/separate project.
>
> Risk = chance of breaking users, security/privacy harm, or licence trouble if done carelessly.
>
> Value = helpdesk/user benefit if done well.

| Priority | Option | Effort | Risk | Value | Dependencies / gate |
|---|---|---|---|---|---|
| **P0** | **CI + Windows smoke test + release 1.0.3** — owner commit/push (CHECKPOINT §1z sequence), fix/log any CI error, verify packaged `AIO_Helpdesk_Tools_1.0.3.zip` + `SHA256SUMS.txt`, smoke + screenshot/DPI pass on Windows 10/11, owner confirms, publish GitHub Release from the draft notes | S (owner time; fixes unknown until CI runs) | Low (process risk only; the code risk is already taken and this is how it is retired) | **Highest** — converts all local work into a verified, distributable release; every later option builds on a green baseline | Owner git access + a Windows 10/11 test machine/VM; no new code unless CI/smoke finds defects |
| **P1** | **PDF library decision, then full PDF Tools** — decide: pin PDFsharp **6.2.4 (MIT)** and prove DLL embedding/packaging in CI, accept 6.5+ AGPL/commercial terms, or stay dependency-free; then merge/split/rotate/reorder/password/metadata-edit/PDF-compression + WebP decision (WAITING_LIST §1.11) | Decision S; implementation M | Medium — AGPL-on-update trap, old-style packages.config/net48 embedding, licence notices in ZIP | High — completes the Utilities tab users will ask about first | Owner licence decision first; CI proof batch before feature code; never silently upgrade past 6.2.4 |
| **P1** | **Code signing + installer/MSIX** — Authenticode-sign exe/ZIP contents (cert procurement, CI secret handling, timestamping), then optionally an installer or MSIX; signed ZIP first, installer second | M (cert + CI plumbing); MSIX M–L | Medium — cert cost/identity vetting, SmartScreen reputation builds slowly, MSIX sandboxing vs admin WinForms needs proof | High — trust, fewer SmartScreen blocks, enterprise deployability | Owner budget/identity for a cert; signing must precede auto-update; MSIX only after a packaging spike on Windows |
| **P1** | **Auto-update** — signed update feed/manifest, hash + signature verification before apply, staged rollout, rollback to previous version, opt-in only, offline-safe | M | Medium–High — a compromised/buggy updater is a supply-chain hole; must fail closed | High — fleet stays current without manual ZIP handling | Code signing (above) + release discipline from P0; design-first, threat-model the feed |
| **P2** | **Sidebar group headers + animation + DPI pass** — group headers (Overview/Hardening/Security/Monitoring/Utilities/Reporting/Options), subtle gauge interpolation/card hover elevation/header gradients per `docs/DESIGN_SYSTEM.md` §9, 100/125/150% DPI screenshot verification | S–M | Low — visual only if no new timers/P-Invoke rendering hacks; animation must respect reduced-motion/perf | Medium — polish and findability across 30+ tabs | P0 screenshots as baseline; owner-approved aesthetics batch |
| **P2** | **Hover remaining languages + native/RTL review** — detailed What/ON/OFF/Caution for the 19 short-tip languages, native review for RTL (AR/FA/KU/UR) instead of machine text; completeness per language over partial coverage | M (translation volume; can batch 3 languages at a time like IT/NL/ID) | Low–Medium — wrong security wording is the risk; native review mitigates | Medium — beginner safety in every UI language | Native reviewers per language (esp. RTL); key-set equality checks as in R3 |
| **P2** | **Sensor drivers (temperature/fan/GPU utilization)** — evaluate a documented, licence-clean sensor source vs keeping honest N/A; any kernel-driver component needs its own security review | M–L | **High** if a ring-0 driver is bundled (signing, vulnerabilities, AV flags); Low if the answer stays N/A | Medium — fills Overview/Dashboard tiles on more hardware | Licence + driver-signing + security review gate; default remains honest N/A |
| **P2** | **Secure Erase Purge partner path** — guided hand-off to manufacturer/BIOS Secure Erase, BitLocker crypto-erase conditions, and certified Destroy partners with operator-attested records; still no in-app disk/partition purge code without a separate design | S–M (guidance/workflow) | Medium — destructive domain; guidance must never imply the app performed Purge/Destroy | Medium — completes the NIST SP 800-88 story for decommissioning | Owner-approved design; partner/certification criteria; certificate wording review |
| **P2** | **CIS catalog expansion + true GPU compute test** — grow beyond the 19 probed controls only with verified probes and EN+VN meaning/risk per item; GPU compute via a documented API, labelled honestly vs the current GDI+ smoke | M | Medium — blind-tick harm grows with catalog size; GPU APIs vary by vendor | Medium — deeper compliance/diagnostics credibility | Per-item probe verification on Windows; safe-apply subset rules unchanged |
| **P3** | **Cloud backend MVP (read-only fleet first)** — separate service: tenant/auth, fleet inventory sync from the existing payload schemas (`docs/cloud/`), central audit log ingestion, alert forwarding; endpoint stays fully offline-capable and cloud is opt-in | L (separate project) | High — privacy, data residency, auth, hosting cost/ops; a breach exposes fleet data | High for multi-machine helpdesks; zero for standalone users | Owner-approved architecture + privacy/RBAC design; CLOUD_ROADMAP; P0 release first |
| **P3** | **Fleet management + RBAC** — device grouping, roles/permissions, policy assignment on top of the MVP | L | High — authorization mistakes expose or misconfigure many machines at once | High (with MVP) | Cloud MVP + RBAC design + audit; least-privilege defaults |
| **P3 (last)** | **Signed script/policy push** — signed packages, admin approval, staged rollout, per-device audit, instant revoke/rollback; local verifier already exists (R3) but execution stays disabled until this design is approved | L | **Highest** — remote code execution by design; signing-key compromise is catastrophic | High for fleet ops, dangerous without the controls | Cloud MVP + RBAC + code signing + key-management/HSM decision + threat model; never before the above |

**Recommended order:** P0 release first (retires all current risk) → PDF decision + code signing in parallel
(unblock Utilities completeness and trust) → auto-update once signing exists → P2 polish/coverage batches as
capacity allows → cloud only as a separate, design-approved project, read-only fleet before RBAC, signed push
last.

---

## 8. Enterprise / Fleet Feature Plan (owner-approved 2026-12-19 — planned, not implemented)

> **Current-state correction:** the external analysis that prompted this section described 31 tabs; the
> current local app has **26 tabs** (History & Recovery merge, CIS Benchmark Windows 11/Windows 10
> profiles, YARA Forge rule packs, License Copy button). Those are not re-planned here.
> **Status of everything below: PLANNED / WAITING — nothing is implemented by being listed.** Each item
> needs its own owner-approved batch, separated helper/UI code, self-review, CI green, and Windows smoke
> verification. Overview remains protected: no code affecting Overview without explicit owner confirmation.
> Architecture principle: the standalone offline-first `.exe` stays a diagnostic/collector/policy-design
> tool; fleet aggregation and any server component are separate, read-only first.

### P0 — Finish and trust the baseline

- [ ] **Finish 1.0.3:** push → CI green → Windows 10/11 smoke from packaged ZIP → owner confirmation →
  GitHub Release. Freeze new features until this gate passes (same gate as §7 P0; not duplicated work).
- [ ] **Authenticode code signing:** certificate owner/identity, timestamping, CI secret handling,
  signature verification in packaging; signed ZIP before any installer/MSIX (extends §7 P1).
- [ ] **Headless audit JSON export:** extend existing CLI/report paths to write redacted, schema-validated
  JSON (`docs/cloud/` schemas) to a specified path without GUI, with documented exit codes, so
  GPO/SCCM/PDQ/Intune can collect fleet data before any server exists.

### P1 — Safe, feasible, high ROI (read-only or review-only first)

- [ ] **Incident Ticket Bundle:** one-click redacted ZIP — HTML/JSON report, last-24h Critical/Error
  events, network summary, minidump metadata (not raw dumps by default), SHA-256 manifest; attachable to
  Jira/GLPI/Freshservice manually; no ticket-system credentials stored in the exe.
- [ ] **AD / Entra ID / GPO / NTP diagnostics (read-only):** domain/Hybrid Join state (`dsregcmd`), secure
  channel, logon server, time offset vs domain, applied/resultant GPO, and conflict warnings where local
  tweaks disagree with policy. No policy modification from the app.
- [ ] **Infra Service Matrix + TLS + Firewall audit (read-only):** reachability chain Client → Gateway →
  DNS/Kerberos/LDAP/SMB → VPN/SaaS, TLS certificate expiry for named internal services, inbound firewall
  rules open to Any (RDP/SMB/WinRM/custom ports) flagged for review.
- [ ] **Role Lock (L1 Helpdesk mode):** signed or admin-protected config; L1 hides/locks Secure Erase,
  Execution Control/IFEO, Registry, unsafe tweaks; fail closed on invalid config; unlock audited.
- [ ] **Policy Exporter (review-only):** export selected CIS / Execution Control settings as reviewable
  `.reg`, Intune remediation PowerShell, or AppLocker XML. The app never applies policy to a domain;
  an admin reviews and deploys via AD/Intune.

### P2 — Fleet visibility without RMM

- [ ] **Fleet Aggregator (folder/SMB, read-only):** read many redacted JSON reports from a folder or
  write-only SMB share; dashboard for CIS compliance %, drift vs baseline, missing patches, SSD/battery/
  RAM refresh candidates. No agent, no remote commands.
- [ ] **Patch / EOL baseline:** maintained local catalog of minimum safe versions + OS end-of-service dates;
  version-risk wording only, no invented CVE claims; catalog updates are data, reviewed like code.
- [ ] **Department baselines + drift:** exported profiles per role (Accounting/Developer/Reception/Server)
  with measured configuration drift in the aggregator; applying profiles stays Policy Exporter + AD/Intune.
- [ ] **Hardware refresh planning report:** age, battery wear, SSD health, RAM pressure aggregated into a
  quarterly upgrade/replace proposal export.

### P3 — Separate project (design-first)

- [ ] **On-prem Fleet Hub:** independent service (API + DB, Docker) receiving schema payloads over HTTPS
  with device tokens; read-only aggregation first (extends §7 P3 / CLOUD_ROADMAP).
- [ ] **Connectors:** GLPI / Snipe-IT (assets/lifecycle), Wazuh/Graylog/ELK (audit/YARA/CIS events),
  Grafana dashboards — export/integration, not embedded in the exe.
- [ ] **Signed pull policy + RBAC:** endpoints pull owner-signed profiles and verify before applying;
  grouping/RBAC on the hub; least-privilege defaults, staged rollout, revoke/rollback.

### Deferred / rejected for the exe — with reasons, alternatives, and conditions

| Item | Why not in the exe now | Safer alternative | Condition to reconsider |
|---|---|---|---|
| Remote control / remote commands | Turns the tool into RMM; auth/encryption/audit failure = fleet compromise | Use Intune/MeshCentral/Tactical RMM; exe stays collector | Separate server, signed commands, RBAC, MFA, threat model |
| Auto-push GPO from app | One bad policy can lock out logon/network domain-wide | Policy Exporter (review-only) + admin deploys via AD/Intune | Never direct; export-only is the design |
| Active rogue-DHCP probing | Fake DHCP Discover can disturb addressing and looks like an attack to security tooling | Passive log/switch/DHCP-server analysis | Passive-only design with owner approval |
| LLDP/CDP switch-port discovery | Needs L2 packet capture (Npcap/driver), admin rights, EDR conflicts; CDP is Cisco-proprietary | Switch-side lookup by MAC; optional separate module | Optional signed module, no bundled capture driver by default |
| CVE feed inside exe | Fast-changing data; wrong version mapping = false alarms/missed risk | Inventory export + Fleet Hub/catalog matching | Maintained catalog with source + review process (P2) |
| Becoming RMM/EDR | Needs background agent, tamper resistance, telemetry, update SLA — a different product | Integrate with existing RMM/EDR/SIEM | Separate product decision, not an exe feature |

