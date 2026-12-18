<p align="center">
  <img src="banner.png" alt="AIO Tools IT Helpdesk Banner">
</p>

<h1 align="center">AIO Tools IT Helpdesk</h1>
<p align="center">
  <strong>All-in-One Windows Endpoint Hardening, Network Diagnostics, Execution Control &amp; ISO/IEC 27001 Audit Toolkit for IT Helpdesk Engineers</strong>
</p>

<p align="center">
  <a href="https://github.com/peternguyenxnk/AIO_Tools_ITHelpdesk/actions"><img src="https://img.shields.io/badge/CI-GitHub%20Actions%20Windows-blue?style=flat-square" alt="CI"></a>
  <img src="https://img.shields.io/badge/.NET%20Framework-4.8-purple?style=flat-square" alt=".NET Framework 4.8">
  <img src="https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011%20%2F%20Server-0078D6?style=flat-square" alt="Windows">
  <img src="https://img.shields.io/badge/License-GPL--3.0-green?style=flat-square" alt="License">
</p>

---

## Overview

**AIO Tools IT Helpdesk** is a standalone Windows administration and endpoint engineering utility built on top of the proven `hellzerg/optimizer` core, extended specifically for **IT Helpdesk, Desktop Support, and SysAdmin workflows**.

- **Zero external DLLs:** `Newtonsoft.Json.dll` is embedded directly into the executable.
- **Obsidian Dark UI:** Modern dark-first Fluent interface with `Segoe UI Variable` / `Inter` / `Cascadia Mono` typography and a single-line bottom system status bar.
- **English default with First-Run Language Picker:** Prompts on first launch to choose among 28 languages (English pre-selected by default).
- **Silent Automation:** Unattended JSON template deployment for fresh workstation imaging.

---

## Implemented Feature Modules (Production)

### 1. System Hardening & Privacy (Upstream Core + CIS Mapped)
- **Privacy & Telemetry:** Disable telemetry services/tasks, advertising ID, Cortana/Web search, Xbox Live/Game Bar, Office/Browser/NVIDIA telemetry, Recall/Copilot AI (Win11).
- **Performance & Services:** Disable Superfetch/SysMain, network throttling, NTFS last access timestamp, Modern Standby, Print/Fax/Search/Error Reporting, Windows Update policy control, Driver update exclusion.
- **Windows 10 / 11 UI & Policies:** Classic context menu, taskbar alignment, Widgets/Chat removal, Long Paths, Classic Photo Viewer, TPM/VBS toggles (`/unsafe`).
- **Beginner Hover Explanations:** Hovering any tweak toggle shows a detailed teaching tip — *What it does / When ON / When OFF / Caution* — in plain language (catalog: `Optimizer/TweakDescriptions.cs`, EN for General/Windows 11/Advanced, VN for all 69 tweaks; other languages keep their short translated tip). Security-relevant toggles (SmartScreen, System Restore, VBS, updates) explicitly warn what protection is lost.

### 2. Execution Control (Script, Interpreter & LOLBin Blocking)
- **Horizontal Multi-Column UI:** Live system status probed directly from Windows Registry (`BLOCKED` in Red, `NOT BLOCKED` in Green, `PENDING` in Amber).
- **File Extension Blocking:** Redirects dangerous script extensions (`.ps1`, `.vbs`, `.js`, `.bat`, `.cmd`, `.hta`, etc.) safely to `OpenWithNotepad`, `DenyExecute`, or custom blocker, with automatic `Optimizer_OriginalProgId` backup and **HKCU Test Mode**.
- **Interpreter & LOLBin Blocking (IFEO):** Blocks `powershell.exe`, `pwsh.exe`, `wscript.exe`, `mshta.exe`, `certutil.exe`, `bitsadmin.exe`, `msbuild.exe`, etc. via Image File Execution Options, with safety confirmation for `cmd.exe`.
- **Import / Export JSON & Silent Mode:** Supports `ProcessControl.BlockExtensions` in JSON templates.

### 3. Network Monitor & Diagnostics (`NetworkMonitorPanel`)
- **Adapters:** Real-time GDI+ Download/Upload throughput chart (KB/s, MB/s) and NIC IPv4/Gateway/MAC/Link Speed details.
- **Connections & Listening Ports:** Native Win32 `GetExtendedTcpTable` / `GetExtendedUdpTable` mapping every TCP/UDP socket to its owning **PID & Process Name**.
- **Process Socket Footprint:** Per-process breakdown of Established TCP, Listening TCP, UDP endpoints, and RAM usage.
- **ARP Table:** Safe Win32 `GetIpNetTable` reader with OUI MAC vendor lookup.
- **DNS Cache:** Resolver cache inspector + one-click **Flush DNS Cache**.
- **Wi-Fi Analyzer:** Nearby SSID, Signal `%`, Channel, `802.11*` radio type, Authentication, and BSSID discovery.
- **LAN Subnet Scanner:** Async `/24` ICMP + ARP + Reverse DNS host discovery with Cancel support.
- **Network Toolbox** (Toolbox tab beside Ping/DNS, `NetworkToolsHelper` + `NetworkToolsPanel`): Overview (IP/gateway/DNS), Traceroute, DNS Lookup (A/AAAA/CNAME/MX/TXT/NS), TCP Port Checker, Quick Fix (Flush DNS, DHCP renew, Winsock/TCP-IP reset with confirmation) — beginner hover explanations, async/cancellable.

### 4. CIS Benchmark Windows 11 & Restore Defaults (`CisBenchmarkPanel`)
- Live compliance probe for **19 Windows 11 CIS Level 1 / Level 2 controls** with real-time compliance score (`%` passed).
- Every control includes a **Risk Rating (`Low`/`Medium`/`High`)** and a plain-language **Impact & Side-Effect Comment** so Helpdesk engineers avoid breaking printing, legacy shares, or user workflows.
- Built-in **Create System Restore Point** (`SystemRestore` WMI) and one-click **Restore Windows Defaults** rollback.

### 5. Devices, Drivers, Wi-Fi Backup & Health (`DeviceDriverPanel`)
- **Device Health (PnP):** Lists Windows PnP devices with an **Errors Only** filter, human-readable Device Manager error codes, and `pnputil /scan-devices`.
- **Driver Backup & Install:** Full 3rd-party driver export (`pnputil /export-driver *`), `.inf` folder installation, OEM driver removal, and curated official download links for Audio, Wi-Fi, LAN, and GPU drivers.
- **Wi-Fi Profiles & Passwords:** View saved SSIDs (mask/reveal WPA2/WPA3 keys), export XML profiles (`netsh wlan export profile key=clear`), and restore profiles on new machines.
- **System Health & Admin Tools:** Disk space, Antivirus (`root\SecurityCenter2`), PnP errors, 7-day unexpected shutdowns (`Event ID 41/6008`), Battery status, and one-click launchers (`devmgmt.msc`, `services.msc`, `eventvwr.msc`, `sfc /scannow`, `DISM`, Winsock reset).

### 6. Report & Dispatch — ISO/IEC 27001 Audit Reporting (`ApplicationConfigPanel`)
- Sidebar menu **Report & Dispatch** (renamed from Application Config). Generates self-contained dark-mode **HTML Audit Reports** with SHA-256 integrity digest covering asset baseline (`A.5.9`/`A.8.1`), hardening posture (`A.8.9`), execution control (`A.8.7`), network/HOSTS (`A.8.20`), and security exceptions.
- Dispatches reports to **MS Teams**, **Slack**, **Discord**, **Telegram**, and **SMTP Email** via `config.js`, with per-channel icon tabs and full-width balanced layout.
- **Hardware** inventory is grouped into classified tabs (Overview / CPU / RAM / Storage / Graphics & Board / Network & Devices / Battery & Power) with per-tab summary, colored PASS/INFO/WARN/FAIL badges, deduplicated rows (identical CPUs grouped, partitions keyed by volume ID), consistent GiB units, partition cards with Used/Free bars and low-space warnings, disk model/interface (NVMe/SATA/USB/virtual) + firmware/serial, SSD temperature/wear/power-on hours when the bus exposes them (honest "not exposed" otherwise), boot time + uptime, Save/Copy export without duplicates, and one-click links to Hardware Diagnostics for speed/SMART tests.

### 7. Classic Helpdesk Utilities
- **Drive & Browser Cleaner** (Temp, BSOD dumps, Chrome/Edge/Firefox/Brave)
- **Startup Manager** (Registry + Startup folders + Task Manager approval state + Backup/Restore)
- **HOSTS Editor**, **Pinger & Quick DNS Switcher**, **Uninstall Software** (Microsoft Store/UWP apps), **Apps Downloader (`feed.json`)**, **Registry Repair**, **File Handle Unlocker**, **Disk Activity Monitor**, **Hardware Inspector (Indicium)**, and **Context Menu Integrator**.

### 8. Real-Time Dashboard & System History (`DashboardPanel`) — Monitoring / Observability
- **Live Monitor:** Arc gauges with 60-sample sparklines for CPU (`GetSystemTimes`), RAM (`GlobalMemoryStatusEx`), Disk busy % + throughput (`PhysicalDisk` counters, degrades to N/A on localized Windows), and Network utilization + download/upload rates (per-adapter statistics). Pause + 1/2/5 s refresh; sampling stops while the tab is hidden.
- **System History:** Reliability timeline from `Win32_ReliabilityRecords` merged with Event Log — application crashes/hangs, bugchecks (BSOD), unexpected shutdowns (Kernel-Power 41 / EventLog 6008), updates — with 7/30/90-day range, category filter, and CSV export.

### 9. YARA Malware & IOC Triage (`YaraScannerPanel`) — Security / Threat Triage
- **Engine:** Official `yara64.exe` CLI invoked as an external process (no native `libyara` P/Invoke). Release ZIPs bundle the pinned engine at `tools\yara64.exe` beside `Optimizer.exe`; the app auto-locates it, and a custom path can still be browsed manually. The app itself never downloads the engine at runtime. Scans use `-N` (no symlink following), `-a` timeout, `-z` size cap, capped threads, and per-argument quoting (no shell).
- **Rule Pack:** `rules/*.yar` / `*.yara` with subfolder categories, tick-to-enable, import (never overwrites), and syntax validation against an empty probe file (YARA `-C` means *compiled rules*, not validation).
- **Targets:** Suspicious folder/file, Downloads, Temp, Startup folders, or a running process (memory scan by PID). Findings show rule, target, **SHA-256** and size.
- **Reporting:** Standalone HTML export, and findings attach automatically as **Section 7 (A.8.7 / A.5.24)** of the next ISO/IEC 27001 audit report, covered by its SHA-256 digest.

### 10. Core Hardware Diagnostics (`DiagnosticsPanel`) — Hardware / Core Diagnostics
- **Quick Test:** One sweep across CPU, RAM, disk, network and battery. **CPU & RAM Stress:** Verified SHA-256 compute load (30/60/120 s, all threads) and pattern-verified RAM allocation test — both bounded and cancellable.
- **Disk & SMART:** `MSFT_PhysicalDisk` health, `MSStorageDriver_FailurePredictStatus` SMART prediction, drive inventory, plus sequential write/read speed test on a single verified temp file that is always deleted afterwards.
- **Network & Battery:** Gateway/internet ICMP latency + jitter, DNS resolution timing, and battery wear % from design vs full-charge capacity (`root\WMI` battery classes + `Win32_Battery`, cycle count when exposed).
- All results land in one classified table (Category / Test / Status / Metric / Detail) with CSV export.

---

## Command-Line & Silent Automation

```powershell
# Launch with Advanced / Windows Server tweaks unlocked
Optimizer.exe /unsafe

# Run unattended JSON configuration template
Optimizer.exe /config=templates\template-windows11.json

# Reset tool configuration
Optimizer.exe /repair
```

See [AUTOMATION.md](AUTOMATION.md) for the full JSON schema and all CLI switches.

---

## Build & Packaging

### Automated CI Build (GitHub Actions)
- **Every Push / PR to `main`:** [.github/workflows/build.yml](.github/workflows/build.yml) builds `Release | Any CPU` on `windows-latest`, packages `Optimizer-Release.zip`, and uploads it under the **Actions** tab.
- **Tagged Release:** Run [.github/workflows/ci.yaml](.github/workflows/ci.yaml) manually with a version tag (e.g., `1.2`) to publish `AIO-Tools-ITHelpdesk-<tag>.zip` as a GitHub Release.
- **Release ZIP contents:** `Optimizer.exe`, `Optimizer.exe.config`, `config.example.js` (when present), `tools/yara64.exe`, `tools/yara-release.json`, `rules/`, `LICENSES/YARA-COPYING.txt`, and `SHA256SUMS.txt`. CI downloads the pinned official YARA asset from `tools/yara-release.json`, verifies its SHA-256, checks `yara64.exe --version`, and validates `rules/helpdesk_template.yar` before zipping. The YARA binary is not committed to git.

### Local Windows Build (MSBuild)
```powershell
nuget restore .\Optimizer.sln -NonInteractive
msbuild .\Optimizer.sln /t:Rebuild /m /p:Configuration=Release '/p:Platform=Any CPU' /verbosity:minimal
# Output: bin\release\Optimizer.exe and bin\release\Optimizer.exe.config
```

### Commit Naming Convention (all agents, before every push)

After each change, before pushing, the agent must give the owner a ready-to-copy commit name in this structure:

```text
Preview_<Version>_<Short change or error name>
```

- `<Version>` is the current confirmed baseline version (currently `1.0.2`) until the owner confirms a new version — do not invent a bump.
- `<Short change or error name>` is a concise English summary of the fix/feature in that commit.
- Example: `Preview_1.0.2_Fix YARA template unreferenced string`
- Example: `Preview_1.0.2_Fix CS0160 catch ordering in PanelUi`
- One commit = one logical change; if a push contains several unrelated changes, propose one commit name per change.

---

## Documentation Index

| Document | Purpose |
|----------|---------|
| [PROJECT_INSTRUCTIONS.md](PROJECT_INSTRUCTIONS.md) | Working rules for all agents, incl. **Build Issues Log & Prevention Rules** (every CI/build error, root cause, fix, and pre-push checklist — read before coding) |
| [ROADMAP.md](ROADMAP.md) | Prioritized IT Helpdesk feature tracker (Device Manager, YARA Scanner, Event Log/BSOD, AD/GPO, etc.) |
| [AUTOMATION.md](AUTOMATION.md) | Silent deployment JSON templates & CLI switches |
| [CHANGELOG.md](CHANGELOG.md) | Version history and release notes |
| [FAQ.md](FAQ.md) | Frequently asked questions and safety notes |
| [SECURITY.md](SECURITY.md) | Security policy and responsible disclosure |

---

## Upstream Attribution & License

Built on [hellzerg/optimizer](https://github.com/hellzerg/optimizer) (GPL-3.0). See [LICENSE](LICENSE) for details.
