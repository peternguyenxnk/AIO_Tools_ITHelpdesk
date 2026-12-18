# AIO Tools IT Helpdesk — Product Roadmap & Progress Tracker

This document tracks completed modules, in-progress engineering work, and prioritized IT Helpdesk features for upcoming releases.

---

## 1. Completed Milestones

- [x] **Core Upstream Stabilization** — Verified baseline against `01_OriginalSourceCode` (`hellzerg/optimizer` core).
- [x] **Execution Control v2 (`ExecutionControlPanel`)** — Horizontal tabs, multi-column live Registry/IFEO status table (Red/Green/Amber), top toolbar, HKCU test mode, syntax-highlighted inspector, and pending-changes `Apply` button.
- [x] **Network Monitor & Diagnostics (`NetworkMonitorPanel`)** — 8 tabs: Adapters + real-time GDI+ throughput chart, Connections (PID), Listening Ports (PID), Process Sockets, ARP + OUI Vendor, DNS Cache + Flush, Wi-Fi Analyzer, LAN Subnet Scanner.
- [x] **ISO/IEC 27001 Audit Reporting (`ApplicationConfigPanel`)** — HTML audit report with SHA-256 digest + Teams/Slack/Discord/Telegram/SMTP dispatch.
- [x] **UI/UX Modernization** — Obsidian Slate Dark theme, `Segoe UI Variable`/`Inter`/`Cascadia Mono` typography, single-line bottom system status bar (fixed top-left OS/version overlap), English default with First-Run language selector.
- [x] **CIS Benchmark Windows 11 + Restore Defaults (`CisBenchmarkPanel`)** — 19 live-probed Windows 11 CIS L1/L2 controls, live compliance score `%`, mandatory risk & side-effect comments, one-click Windows System Restore Point (`SystemRestore` WMI), and one-click **Restore Defaults**.
- [x] **Devices, Drivers, Wi-Fi Backup & Health (`DeviceDriverPanel`)** — 4 tabs: PnP Device Health (error filter + error code descriptions), Driver Backup/Install/Remove (`pnputil`) + Essential Driver Official Links (Audio/Wi-Fi/LAN/GPU), Wi-Fi Profiles & Password Backup/Restore (`netsh`), and System Health + Windows Admin Tools Launcher (`sfc`/`DISM`/Winsock/Event Viewer/Device Manager).
- [x] **GitHub Actions CI/CD** — Automated `windows-latest` MSBuild + `Optimizer.exe` artifact packaging.
- [x] **Phase 2 Panels (implemented, pending CI build + Windows smoke test)** — `DashboardPanel` (live CPU/RAM/Disk/Network gauges + `Win32_ReliabilityRecords` history), `YaraScannerPanel` (`yara64.exe` CLI + `rules/*.yar` management + ISO 27001 Section 7 attachment), `DiagnosticsPanel` (CPU/RAM stress, SMART + disk speed, network latency, battery wear). Code separated per module: helper = data/tests, panel = UI only, shared `PanelUi`.

---

## 2. Priority Next Features (IT Helpdesk Toolkit)

### P1 — Device Management (`DeviceManagerPanel`)
*High-value daily helpdesk tool for troubleshooting hardware, drivers, and peripherals.*
- [ ] **PnP Device Inventory & Health** (`Win32_PnPEntity` / `CM_Get_DevNode_Status`): Filter by **Error / Warning / Disabled / Unknown devices** (yellow bang `ConfigManagerErrorCode != 0`) with plain-English error explanations.
- [ ] **Quick Device Actions:** Enable / Disable device, Restart device, Open Driver Properties, Export Driver List (`pnputil /enum-drivers`), Backup 3rd-party drivers (`pnputil /export-driver * <dir>`).
- [ ] **USB & Peripheral History:** Inspect connected/historical USB storage devices (`HKLM\SYSTEM\CurrentControlSet\Enum\USBSTOR`), USB mass-storage block/allow toggle (`USBSTOR\Start = 4`), and Bluetooth/Audio/Camera quick check.
- [ ] **Laptop Battery & Disk SMART Health:** Battery design vs full-charge capacity, wear %, cycle count (`powercfg /batteryreport` or WMI `BatteryFullChargedCapacity`), plus Disk SMART failure prediction (`MSStorageDriver_FailurePredictStatus`).

### P2 — YARA Rule Malware & IOC Triage Scanner (`YaraScannerPanel`)
*Feasible and high-value for Helpdesk incident triage — recommended architecture below.*
- [x] **Engine Architecture:** Auto-locate official `yara64.exe` (next to exe / `tools\` / PATH / browse) as an external CLI engine via `ProcessStartInfo` — no shell, quoted arguments, `-N`/`-a`/`-z`, capped threads, timeout + cancellation, stdout parsing. Never auto-downloaded (supply-chain safety). No native `libyara.dll` P/Invoke.
- [x] **Rule Pack Management:** Local `rules/` directory (`.yar` / `.yara`, subfolder categories), tick-to-enable, import without overwrite, syntax validation against an empty probe file. **Correction:** YARA `-C` means *compiled rules*, not validation — do not use it as a validator.
- [x] **Targeted Helpdesk Scans:** Suspicious folder/file, Downloads, Temp, Startup folders, or running process memory (`yara64.exe <rules> <PID>`).
- [x] **Action & Reporting:** SHA-256 + size per finding, copy-hash, open matched folder, standalone HTML export, and findings attach automatically as Section 7 (A.8.7 / A.5.24) of the ISO 27001 HTML Audit Report. (Quarantine copy intentionally not implemented — destructive action needs its own owner-approved design.)

### P3 — Windows Troubleshooting & Incident Triage
- [ ] **Event Log & BSOD Crash Analyzer:** Parse `System` / `Application` Critical & Error events (last 24h/7d) + `C:\Windows\Minidump\*.dmp` summary with top error codes.
- [ ] **One-Click System Repair Suite:** Guided progress UI for `sfc /scannow`, `DISM /Online /Cleanup-Image /RestoreHealth`, `chkdsk /scan`, Windows Update cache reset (`SoftwareDistribution`), and Print Spooler queue reset.
- [ ] **Windows Services & Scheduled Tasks Manager:** Quick search/restart for common helpdesk services (`Spooler`, `wuauserv`, `Winmgmt`, `Dhcp`, `Dnscache`, `LanmanWorkstation`, `AudioSrv`).
- [ ] **Network Quick-Fix Toolkit:** One-click Winsock reset (`netsh winsock reset`), TCP/IP stack reset (`netsh int ip reset`), DHCP renew (`ipconfig /release && /renew`), Proxy/WinHTTP inspector & reset, and Port/TCP connectivity tester (`Test-NetConnection` equivalent).

### P4 — Enterprise / Domain / Active Directory Helpdesk Utilities
- [ ] **Domain & GPO Diagnostics:** Display AD domain join status (`dsregcmd /status` for Entra ID / Hybrid Join), logon server, `gpupdate /force`, and `gpresult /h` HTML export.
- [ ] **User Profile & Disk Space Analyzer:** Identify bloated folders (`%TEMP%`, `WinSxS`, `SoftwareDistribution`, Outlook `.ost`/`.pst`, Downloads), large file finder (>100 MB), and safe profile cleanup.
- [ ] **Quick Support & Remote Assistance Launcher:** Quick buttons for System Info export, Screenshot/Steps Recorder, Quick Assist, RDP status toggle, and Helpdesk Ticket Bundle (ZIP of logs + specs + network diagnostics).

### P5 — Security Hardening & Packaging
- [ ] **Attack Surface Reduction (ASR) & Protocol Hardening:** Toggle LLMNR, NetBIOS over TCP/IP, WPAD, SMB signing, and Defender ASR rules.
- [ ] **AppLocker / WDAC Policy Exporter:** Export Execution Control selections as Enterprise GPO/Intune XML policies.
- [ ] **Code Signing & Rebranding Pipeline:** Parameterized build script (`AssemblyInfo`, icon, accent palette) and Authenticode signing in GitHub Actions.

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

*(Keep `01_OriginalSourceCode/` excluded in `.gitignore` and stored outside the published repo once upstream comparison is complete.)*

---

## 4. Screened Waiting List (Feasibility & Integration Backlog)

*All items below were screened for a standalone `.NET Framework 4.8` Windows Helpdesk `.exe` (no mandatory cloud backend or proprietary kernel drivers).*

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
- [ ] Structured JSON catalog (`cis-win11-benchmark.json`) containing CIS Level 1 & Level 2 controls for Windows 11.
- [ ] Columns: `CIS ID` | `Control Name` | `Level (L1/L2)` | `Current State (PASS/FAIL)` | `Risk & Side-Effect Explanation`.
- [ ] Mandatory human-readable warning comment on every control (explains what breaks if enabled, e.g., Windows Hello, Store, Print Spooler, SMBv1 legacy devices) to prevent accidental misconfiguration.
- [ ] Live Compliance Score (`%` passed) + selective apply (never blind "select all") + export into the ISO/IEC 27001 Audit Report.

#### B. Restore Defaults & Safety Rollback
- [ ] Pre-apply checkpoint: prompt to create a Windows System Restore Point before bulk hardening.
- [ ] Automatic JSON/Registry snapshot (`Backups/baseline_<timestamp>.json`) capturing original values before first change.
- [ ] One-click **Restore Windows Defaults** button (reverts all Optimizer tweaks, Execution Control blocks, and service changes safely) + per-tab reset.

#### C. Driver & Wi-Fi Backup / Essential Driver Manager (`DriverManagerPanel`)
- [ ] **Backup Drivers:** One-click export of all 3rd-party drivers (`pnputil /export-driver * <folder>`) + Restore from backup folder (`pnputil /add-driver <folder>\*.inf /subdirs /install`).
- [ ] **Backup Wi-Fi Profiles & Passwords:** Export saved SSIDs & passwords (`netsh wlan export profile folder=<folder> key=clear`) with security warning + one-click import on new machine (`netsh wlan add profile`).
- [ ] **Essential Driver Hub (Audio, Wi-Fi, LAN, Display):**
  - Auto-detect active PCI/PnP hardware (`Win32_PnPSignedDriver` — Realtek, Intel, NVIDIA, AMD, Qualcomm, Broadcom).
  - Lightweight drivers/utilities: direct install/remove button via `pnputil`.
  - Heavy drivers (GPU/Chipset/OEM bundles): official vendor download links managed via `drivers-feed.json` so users download & install safely without bloating `Optimizer.exe`.

#### D. PC-Doctor-Style Monitoring & Diagnostics (Screened)
- [ ] **Real-Time Dashboard:** Live CPU, RAM, Disk I/O, Network RX/TX, Health Score, and Alert Carousel.
- [ ] **System Information Pro:** Add Antivirus/Firewall (`root\SecurityCenter2`), Browsers, Startup, and Windows Update status to Hardware Inspector.
- [ ] **System History:** Timeline of unexpected shutdowns (`41`/`6008`), app crashes (`Win32_ReliabilityRecords`), Restore Points, and hardware/software changes.
- [ ] **Core Hardware Diagnostics:** Quick & Stress tests for CPU, RAM, Disk SMART & speed, Network, Battery wear, and Audio.
- [ ] **Windows Tools Launcher:** Quick shortcuts to native Windows administrative consoles.

---

## 5. Owner Waiting List (2026-12-19) — see WAITING_LIST.md

The authoritative, owner-filtered queue of **remainders only** is **[WAITING_LIST.md](WAITING_LIST.md)** (linked from the README Documentation Index). It supersedes the screened list in §4 above wherever they overlap: work integrated locally (Batches 0/B/C/G/D/E/F + CS0219, pending CI + Windows smoke test) is marked **DONE/PARTIAL** there and is not re-queued; only the missing remainder is listed, each with a priority suggestion, risk/effort note, and dependency.

- **§1 Local core remainders:** GPU + peripherals test + Quick/Full/Stress profiles; browser inventory/extensions + local-account policy UI; restore-point list/create UI + scan-history timeline; Dashboard GPU/temperature/fan/battery tiles (honest N/A); notification center + opt-in threshold alerts; browser-extension audit + MFA/account posture; signed append-only local audit log; Secure Erase / Media Sanitization (NIST SP 800-88, design-first, high risk, never one-click); license-key display where legally/technically readable + unused-software hints + UI tab; PDF export (guidance-or-library decision); guided remediation playbooks with rollback.
- **§2 Future cloud plan only:** Fleet Inventory Sync; Remote Policy/Script Push (signed, admin approval, audit); Alert Forwarding; Device Grouping + basic RBAC; Central Audit Log. Planning only — the standalone `.exe` stays fully offline until a separate design is owner-approved.
- **§3 CIS Windows 11 remainder:** full in-app checklist, CIS score/level, plain-language meaning comment per item, blind-tick risk warning, expected vs actual, safe-apply, per-item restore (current 19 controls + score + restore = PARTIAL).
- **§4 Restore Defaults remainder:** global tweak undo, settings snapshot before change, one-click rollback, restore-point integration (CIS restore exists = PARTIAL).
- **§5 Drivers remainder:** per-device versioned backup/restore polish, encrypted Wi-Fi profile export/restore, basic driver install for audio/Wi-Fi/LAN/display (bundle small only if license/size allow, else official links; install/remove buttons; signature verification; existing tabs = PARTIAL).

Nothing in WAITING_LIST.md is implemented by being listed; each item still needs an owner-approved batch. EN primary + VN summary in that file.
