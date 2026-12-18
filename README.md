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
- **Beginner Hover Explanations:** Hovering any tweak toggle shows a detailed teaching tip — *What it does / When ON / When OFF / Caution* — in plain language (catalog: `Optimizer/TweakDescriptions.cs`, 69 detailed entries each in EN, VN, DE, FR, ES and PT (Batch F item 18 added DE/FR/ES/PT complete; `Apply` maps the language code to its catalog); the remaining 22 UI languages (AR, BG, CN, CZ, EL, FA, HR, HU, ID, IT, JA, KO, KU, NE, NL, PL, RO, RU, TR, TW, UA, UR) keep their existing short translated tip until a quality/native-reviewed detailed catalog is done — completeness per language over partial coverage, fallback unchanged). Security-relevant toggles (SmartScreen, System Restore, VBS, updates) explicitly warn what protection is lost.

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
- **Public IP / Speed Test / Wake-on-LAN / Scan History** (Batch E items 14-16, Toolbox tabs 6-9, logic in `NetworkExtrasHelper`): **Public IP** is opt-in button only (never auto on tab open, privacy note shown first) — HTTPS to ipify `api.ipify.org` (officially documented plain-text public IP) with Cloudflare `cloudflare.com/cdn-cgi/trace` (`ip=`/`colo=`/`loc=`) fallback, strict parsing, 10 s timeout, 4 KB response cap, source + timestamp shown; **ISP/organization is not available from either documented response and is never guessed**. **Speed Test** measures latency (ICMP ping) + download timing against a **user-entered test-file URL** (5/10/25 MB cap, progress, cancel, data-usage confirmation with approximate MB, plain-language Mbps result); upload is measured only against an optional user-entered POST URL (random payload, 10 MB cap) and otherwise honestly reported as not measured — Cloudflare's `speed.cloudflare.com/__down`/`__up` endpoints are **not** hard-coded because Cloudflare's Network Quality docs require an authorization token on every request (private beta, authorized clients only), so they are not a documented no-key endpoint for third-party apps. **Wake-on-LAN** sends the standard 102-byte magic packet (6x `0xFF` + MAC x16) by UDP broadcast (port 9 default, MAC validation/normalization, subnet broadcast pre-filled), with saved devices in `%APPDATA%\AIO_Tools_ITHelpdesk\wol-devices.json` (add/remove/send, beginner BIOS/adapter guidance; sending never claims the target woke). **Scan History** persists finished Network Monitor LAN scans (timestamp/subnet/IP/MAC/hostname/vendor/latency, last 30, cancelled scans excluded) to `%APPDATA%\AIO_Tools_ITHelpdesk\scan-history.json` with history view, CSV export and clear.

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
- Sidebar menu **Report & Dispatch** (renamed from Application Config). Generates a self-contained, offline **comprehensive standards-based system report** (Batch G; dark mode, sticky contents, print stylesheet, collapsible tables, table filter, no external JS/CSS) with ISO sections first, then technical detail: **0** cover/executive summary (asset ID, collector version, timestamp+timezone, posture score with stated methodology, top risks/recommendations, redaction state, SHA-256 digest over the canonical payload of all sections, redaction applied before digest) + Vietnamese summary, **1** ISO/IEC 27001:2022 Annex A assessment (Pass/Partial/Fail/Not Assessed - unprobed controls are never fake Pass), **2** ISO/IEC 27005-style risk register (asset/threat/vulnerability/likelihood/impact), **3** CIS Benchmark per-check detail, **4** asset inventory (hardware, installed software from registry uninstall keys, hotfixes, drivers), **5** processes/services/startup/scheduled tasks, **6** network (adapters, listening ports with owning PID, firewall, Wi-Fi profile names only - passwords never collected), **7** security posture (Defender/AV, BitLocker, Secure Boot/TPM, UAC, accounts, execution control, YARA as §7.4), **8** reliability/health, **9** prioritized recommendations roadmap, **10** change diff vs the Batch C snapshot, plus a methodology/limitations appendix. **Disclaimer printed in every report: mapping/evidence aid only, not ISO certification or a compliance claim.** Generation is async with progress in the UI; per-collector timeouts record honest "not collected/not exposed + reason" notes instead of blanks. Dispatch and silent `/sendreport` are unchanged.
- **Standards mapping used** (verified against published control lists; CIS/NIST are frameworks, not ISO):

| Reference | Used for |
|---|---|
| ISO/IEC 27001:2022 Annex A (93 controls) | §1 assessment rows (A.5.9, A.5.15, A.5.24, A.5.30, A.8.1, A.8.2, A.8.7, A.8.8, A.8.9, A.8.13, A.8.15, A.8.16, A.8.17, A.8.19, A.8.20, A.8.21, A.8.22, A.8.24, A.8.32 + Not Assessed themes) |
| ISO/IEC 27002:2022 | Implementation guidance for the same control set |
| ISO/IEC 27005:2022 (guidance) | §2 risk identification/analysis style (likelihood x impact, not CVSS - no CVE feed) |
| ISO/IEC 20000-1:2018 Clause 8.2 / 8.5 | Asset/configuration management (§4) and change context (§10) |
| NIST CSF 2.0 (GV/ID/PR/DE/RS/RC), SP 800-53 Rev. 5 families | Framework cross-map column only |
| CIS Controls v8 + CIS Windows 11 Benchmark subset (19 checks) | Framework/benchmark cross-map; §3 detail (not the full benchmark) |
- Dispatches reports to **MS Teams**, **Slack**, **Discord**, **Telegram**, and **SMTP Email** via `config.js`, with per-channel icon tabs and full-width balanced layout.
- **Per-channel Validate + Test Send:** every channel tab shows a `CONFIGURED` / `INVALID` / `MISSING` badge; **Validate (no send)** checks URL/token/address shape without sending (secrets stay masked), **Test Send** sends one clearly labeled `[TEST]` message with no audit data and shows the result on that tab.
- **Delivery Log & offline retry queue:** every test/report attempt is logged locally (`%APPDATA%\AIO_Tools_ITHelpdesk\delivery-log.json`, no secrets, no report body) and survives restart; a failed report send queues with backoff (1/2/4/8 min, max 5 attempts), retries automatically when due while the panel is open, and can be retried/cleared manually in the **Delivery Log & Retry** tab. Retry re-reads the local HTML artifact.
- **DPAPI secret protection:** on Save, webhook URLs, bot tokens and the SMTP password are encrypted with Windows DPAPI (`ProtectedData`, CurrentUser scope) into `%APPDATA%\AIO_Tools_ITHelpdesk\protected-secrets.json` and blanked in `config.js`. A legacy plaintext `config.js` still loads (with a warning) and migrates on the next Save; **Privacy & Secrets > Restore plaintext to config.js** is the explicit rollback. Copying `config.js` to another PC/user does not copy secrets. See [SECURITY.md](SECURITY.md).
- **Report redaction:** **Privacy & Secrets** toggles mask IP addresses, usernames, Wi-Fi SSID/passwords and device serials (privacy-first defaults: all masked), applied before the SHA-256 digest with the redaction state printed in the report; choices persist locally as non-secret settings.
- **Asset & Schedule** tab (classified sub-tabs): **Asset Inventory** with a stable asset ID (SHA-256 of hostname+serial, short form `AST-XXXXXX-XXXXXX`; honestly labelled hostname-only when firmware exposes no usable serial), editable assigned-user/department fields stored locally as non-secret JSON in `%APPDATA%\AIO_Tools_ITHelpdesk\asset-profile.json`, collector version, timestamp+timezone, and hardware/software/security summary reusing the deduplicated Indicium/CIS/health collectors - exportable as companion **JSON/CSV** (async with progress; Batch B redaction toggles govern serials/usernames/IPs in the export, MAC addresses are included for asset matching). Installed desktop software is collected in the comprehensive HTML report (§4); the asset summary export does not embed the full list and says so. **Change Diff** compares a fresh collect against the stored snapshot (`asset-snapshot.json`, raw serial never stored - the asset-ID hash detects serial changes) across Identity/Hardware/Software/Security/Network, with a baseline message on first run and a redaction-aware diff text export; the HTML report format/digest is unchanged (the weekly silent report notes only the change count). **Weekly Schedule** registers a Windows Task Scheduler task via `schtasks.exe` (no shell, individually quoted arguments, flags verified against Microsoft Learn: `/create /sc WEEKLY /d <MON-SUN> /st HH:mm /it /rl HIGHEST /f`, `/query /fo LIST /v`, `/delete /f`) running `Optimizer.exe /sendreport` silently - generate + dispatch to every enabled+valid channel through the delivery log/retry queue, retry due deliveries, refresh the asset baseline. **No password is stored** (`/it`: runs only while you are logged on; off/logged-out weeks are skipped, the PC is not woken) and `/rl HIGHEST` is required because the app manifest is `requireAdministrator` (LIMITED would stop at a UAC prompt). Create/remove ask for strong confirmation showing the exact command; keep the app in a stable folder afterwards.
- **Hardware** inventory is grouped into classified tabs (Overview / CPU / RAM / Storage / Graphics & Board / Network & Devices / Battery & Power) with per-tab summary, colored PASS/INFO/WARN/FAIL badges, deduplicated rows (identical CPUs grouped, partitions keyed by volume ID), consistent GiB units, partition cards with Used/Free bars and low-space warnings, disk model/interface (NVMe/SATA/USB/virtual) + firmware/serial, SSD temperature/wear/power-on hours when the bus exposes them (honest "not exposed" otherwise), boot time + uptime, Save/Copy export without duplicates, and one-click links to Hardware Diagnostics for speed/SMART tests.

### 7. Classic Helpdesk Utilities
- **Drive & Browser Cleaner** (Temp, BSOD dumps, Chrome/Edge/Firefox/Brave)
- **Startup Manager** (Registry + Startup folders + Task Manager approval state + Backup/Restore)
- **HOSTS Editor**, **Pinger & Quick DNS Switcher**, **Uninstall Software** (Microsoft Store/UWP apps), **Apps Downloader (`feed.json`)**, **Registry Repair**, **File Handle Unlocker**, **Disk Activity Monitor**, **Hardware Inspector (Indicium)**, and **Context Menu Integrator**.

### 8. Real-Time Dashboard & System History (`DashboardPanel`) — Monitoring / Observability
- **Live Monitor:** Bounded arc-gauge cards (~300 px tall, 4-across wrapping to 2×2 on narrow windows; title/value/detail/sparkline each in its own zone so nothing clips) with per-metric accents — CPU violet, RAM cyan, Disk amber/orange, Network green — gradient arcs that shift amber ≥75% / red ≥90%, and colored 60-sample sparklines. CPU (`GetSystemTimes`), RAM (`GlobalMemoryStatusEx`), Disk busy % + throughput (`PhysicalDisk` counters, degrades to N/A with a logged warning on localized Windows), Network utilization + download/upload rates (per-adapter statistics). Sampling starts when the tab is shown (warm-up re-baseline + quick second sample, so delta values appear in ~0.5 s instead of after a full interval), Pause/Resume + 1/2/5 s refresh apply immediately, errors surface in the status line and log, and no sampling runs while the tab is hidden. Beginner hover explanations on every gauge and control.
- **System History:** Reliability timeline from `Win32_ReliabilityRecords` merged with Event Log — application crashes/hangs, bugchecks (BSOD), unexpected shutdowns (Kernel-Power 41 / EventLog 6008), updates — with 7/30/90-day range, category filter, and CSV export.

### 9. YARA Malware & IOC Triage (`YaraScannerPanel`) — Security / Threat Triage
- **Engine:** Official `yara64.exe` CLI invoked as an external process (no native `libyara` P/Invoke). Release ZIPs bundle the pinned engine at `tools\yara64.exe` beside `Optimizer.exe`; the app auto-locates it, and a custom path can still be browsed manually. The app itself never downloads the engine at runtime. Scans use `-N` (no symlink following), `-a` timeout, `-z` size cap, capped threads, and per-argument quoting (no shell).
- **Rule Pack:** `rules/*.yar` / `*.yara` with subfolder categories, tick-to-enable, import (never overwrites), and syntax validation against an empty probe file (YARA `-C` means *compiled rules*, not validation).
- **Targets:** Suspicious folder/file, Downloads, Temp, Startup folders, or a running process (memory scan by PID). Findings show rule, target, **SHA-256** and size.
- **Reporting:** Standalone HTML export, and findings attach automatically as **Section 7.4 (A.8.7 / A.5.24)** of the next comprehensive system report, covered by its SHA-256 digest.
- **Quarantine (Batch D item 11):** From Findings, **Quarantine Selected File** (strong confirmation; a match is an *indicator, not proof*) moves the file to `%APPDATA%\AIO_Tools_ITHelpdesk\quarantine\` renamed with a `.quarantine` suffix plus JSON metadata (original path, SHA-256, rule, time, size). SHA-256 is verified before/after the move, existing quarantine items are never overwritten, locked files fail honestly with rollback (no force-kill), and files in the Windows folder, Program Files, or the running exe itself are refused. The **Quarantine** tab lists items with **Restore** (hash-verified, never overwrites) and **Delete Permanently** (double confirmation); every action is recorded in a local `quarantine-audit.json` (no secrets, no file contents).
- **Versioned rule-pack update (item 12):** **Rule Pack & Weekly Scan** tab imports a pack ZIP or folder containing `manifest.json` (`name`, `version`, SHA-256 per rule file) + `.yar`/`.yara` rules. All hashes are verified, the manifest must list exactly the rules present, and the rules must compile (probe validation) **before** anything in `rules\` is replaced; path traversal (`../`, absolute paths), non-rule payloads, and oversize packs (ZIP >50 MB, rule >10 MB, >500 entries, >100 MB total) are rejected. The previous rules are backed up under `%APPDATA%\AIO_Tools_ITHelpdesk\rulepack-backups\` (local only, never committed) with a **Rollback** button. Optional user-entered HTTPS ZIP URL + expected SHA-256 is supported (download is size-capped and hash-verified, then the same import path); no URL is built in and nothing auto-downloads.
- **Weekly scheduled scan (item 13):** The same tab registers a Task Scheduler task via `schtasks.exe` (flags verified on Microsoft Learn, same pattern as the weekly report: `/create /sc WEEKLY /d <MON-SUN> /st HH:mm /it /rl HIGHEST /f`, `/query /fo LIST /v`, `/delete /f`) running `Optimizer.exe /yarascan` — a silent recursive scan of Downloads + Startup folders with all `rules\` rules and bundled `tools\yara64.exe`, working while the GUI is open. Results save as JSON + HTML under `%APPDATA%\AIO_Tools_ITHelpdesk\yara-scans\` (`latest.json` pointer); a summary is dispatched via the delivery log/retry queue to enabled channels only when there are matches or errors (clean weeks stay local). **No password is stored** (`/it` logged-on only; off/logged-out weeks are skipped).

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

# Silent weekly report (used by the Asset & Schedule weekly task; no UI,
# works while the GUI is open). Exit codes: 0 sent, 3 some channels failed
# (queued for retry), 2 no enabled+valid channel, 1 generation failed.
Optimizer.exe /sendreport

# Silent weekly YARA scan (Downloads + Startup; used by the YARA Scanner
# weekly task; no UI, works while the GUI is open). Exit codes: 0 no
# matches, 4 matches found, 3 dispatch failed (queued), 1 could not run.
Optimizer.exe /yarascan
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
| [WAITING_LIST.md](WAITING_LIST.md) | Owner-filtered waiting list (2026-12-19): remainders only — local core, future cloud plan, CIS Win11, Restore Defaults, Drivers; integrated work marked DONE/PARTIAL (pending CI + Windows smoke), EN primary + VN summary |
| [AUTOMATION.md](AUTOMATION.md) | Silent deployment JSON templates & CLI switches |
| [CHANGELOG.md](CHANGELOG.md) | Version history and release notes |
| [FAQ.md](FAQ.md) | Frequently asked questions and safety notes |
| [SECURITY.md](SECURITY.md) | Security policy and responsible disclosure |
| [01_Knowledge_Wiki/README.md](01_Knowledge_Wiki/README.md) | Knowledge Wiki (KFR-01, Batch F item 17): beginner + technical entries with VN summaries for YARA Scanner, Dashboard & History, Hardware Diagnostics, Report & Dispatch hardening, Asset/Diff/Schedule, ISO comprehensive report, YARA quarantine/rule-pack/scheduled scan, Network public IP/speed/WoL/history. Not `01_OriginalSourceCode/` (never touched). Owner to confirm in-repo location vs the historical `../../../01_Knowledge_Wiki/` path in PROJECT_INSTRUCTIONS.md |

---

## Upstream Attribution & License

Built on [hellzerg/optimizer](https://github.com/hellzerg/optimizer) (GPL-3.0). See [LICENSE](LICENSE) for details.
