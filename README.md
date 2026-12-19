<p align="center">
  <img src="banner.png" alt="AIO Tools IT Helpdesk banner" width="720">
</p>

<h1 align="center">AIO Tools IT Helpdesk</h1>

<p align="center">
  <strong>All-in-one Windows endpoint hardening, network diagnostics, execution control<br>
and ISO/IEC 27001 audit toolkit for IT Helpdesk engineers</strong>
</p>

<p align="center">
  <a href="https://github.com/peternguyenxnk/AIO_Tools_ITHelpdesk/actions"><img src="https://img.shields.io/badge/CI-GitHub%20Actions%20(Windows)-blue?style=flat-square" alt="CI: GitHub Actions on Windows"></a>
  <img src="https://img.shields.io/badge/Version-1.0.3%20Preview-orange?style=flat-square" alt="Version 1.0.3 Preview">
  <img src="https://img.shields.io/badge/.NET%20Framework-4.8-purple?style=flat-square" alt=".NET Framework 4.8">
  <img src="https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011%20%7C%20Server-0078D6?style=flat-square" alt="Platform: Windows 10, 11, Server">
  <img src="https://img.shields.io/badge/License-GPL--3.0-green?style=flat-square" alt="License GPL-3.0">
</p>

<p align="center">
  <a href="#-highlights">Highlights</a> ·
  <a href="#-install--run">Install &amp; Run</a> ·
  <a href="#-feature-map">Feature Map</a> ·
  <a href="#-the-27-tabs">27 Tabs</a> ·
  <a href="#-safety-undo--honesty-rules">Safety</a> ·
  <a href="#-report--dispatch">Report &amp; Dispatch</a> ·
  <a href="#-build-ci--packaging">Build &amp; CI</a> ·
  <a href="#-troubleshooting">Troubleshooting</a> ·
  <a href="#-tóm-tắt-tiếng-việt">Tiếng Việt</a>
</p>

---

> [!IMPORTANT]
> **Version status — Preview 1.0.3 is NOT released yet (2026-12-19).**
> `version.txt` reads `1.0.3` for development; the last owner-confirmed baseline is **1.0.2**.
> The 1.0.3 Preview batch (combined General tab, `AIO_Helpdesk_Tools` rename, Uninstall Software,
> menu/dock overlap fix, this README) is implemented locally and still **pending GitHub Actions CI
> green + a Windows 10/11 smoke test from the packaged ZIP + owner confirmation**.
> Draft release notes: [RELEASE_NOTES_1.0.3_DRAFT.md](RELEASE_NOTES_1.0.3_DRAFT.md) — do not publish yet.
> Latest local batch (2026-12-19, also pending CI + Windows smoke): **License
> copy-only commands + desktop watermark hide toggle + single-language UI**.
> License Commands is now **copy-only — the app never auto-runs a command and
> never opens CMD/PowerShell for you**: left-click copies the exact command
> (toast + status confirm), you paste it into your own elevated CMD/PowerShell
> and press Enter. Curated Check/Manage/KMS groups (24 rows): Windows CMD
> `slmgr.vbs` /dli /dlv /xpr /ipk /ato /upk /cpky /rearm /rilc /skms /ckms +
> `winver` + `slui 3`; PowerShell CIM OA3 key, SoftwareLicensingProduct
> partial key, `Get-ComputerInfo`; Office CMD `ospp.vbs` (detected path, honest
> not-found) /dstatus /inpkey /act /unpkey /sethst /setprt /remhst /chngpid
> (legacy). Top fields (Product key / KMS host / Port / Office last 5) are
> validated and substituted into the copied command; missing/invalid blocks
> the copy. Risk badge + What/Click/Don't/Caution hover, app language only.
> New General toggle **Hide desktop version watermark** (ON = hide,
> `HKCU\Control Panel\Desktop` `PaintDesktopVersion` = 0, OFF = show = 1,
> absent reads hidden; state read from real registry, undo recorded, Explorer
> restart prompted never forced; cosmetic only — does not activate Windows
> and may not remove the "Activate Windows" notice). Bilingual EN+VN side
> text removed app-wide from labels/descriptions/hovers/status (app language
> only; docs/report bilingual exceptions kept). Backup:
> `_backup_Pre_1.0.3_license-copy-watermark_2026-12-19/` (local only, never
> commit; keep-5: nothing pruned). Verification: Roslyn net48 warnaserror
> 187 files exit 0, i18n 675/675, nav 27 — NOT Windows-proven.
> Latest local batch (2026-12-19, also pending CI + Windows smoke): **License Commands
> subtab** — Software & License subtabs are now Installed Software | License & Activation |
> **License Commands / Lệnh bản quyền** | Unused Candidates (main nav stays 27). The old
> license admin buttons + 4 unlabeled inputs (hidden cscript, output buried in a detail
> box, placeholder only in tooltips — why they "seemed not to work") became grouped
> Windows (`slmgr.vbs` /dli /dlv /xpr /ipk /ato /upk /cpky /rearm /skms /ckms) and Office
> (`ospp.vbs` /dstatus /inpkey /unpkey /act /sethst /remhst) command rows: name EN/VN,
> description EN/VN, exact monospace command with full `cscript //nologo` paths, risk badge
> (LOW/REVIEW/HIGH-ATTENTION). **Left-click a row copies the exact command AND runs it in a
> visible elevated PowerShell `-NoExit` window** (script via `-EncodedCommand` Base64
> UTF-16LE, no shell interpolation); input commands prompt + validate (5x5 key, KMS
> host/port, Office last-5) and destructive commands confirm (default No) before any
> copy/run. KMS is only the organization host the owner types — no public KMS. `ospp.vbs`
> is located in the documented Office16/15/14 paths (both Program Files roots) or shown
> honestly not-found. Full-key honesty EN/VN on the License tab: OA3 firmware key full when
> present; installed Windows/Office keys partial last-5 only; digital license may have no
> full key; `DigitalProductId` never decoded. Optional owner-entered key vault:
> DPAPI-CurrentUser encrypted, masked list, explicit show/copy, delete, never
> logged/exported/reported. All inputs now have visible EN/VN labels, standard 18/13/10/9
> type, auto-height wrapping (no clipping), light/dark. Backup:
> `_backup_Pre_1.0.3_license-commands_2026-12-19/` (local only, never commit; keep-5:
> nothing pruned).
> Latest local batch (2026-12-19, also pending CI + Windows smoke): **Network + Network
> Monitor + Hosts merged into one Network tab** — subtabs **Toolbox | Monitor | Hosts**
> (nav 29 -> 27). Toolbox keeps the DNS switcher, Pinger and the Tools page (Overview /
> Traceroute / DNS Lookup / Port Checker / Quick Fix / Public IP / Speed Test / Wake-on-LAN /
> Scan History); Monitor keeps adapters + live throughput, connections/ports/processes, ARP,
> DNS cache, Wi-Fi analyzer and LAN scanner; Hosts keeps the HOSTS editor with
> backup-before-overwrite. Menu Tools, tray Network/Hosts, Overview widget, playbook steps and
> the Toolbox LAN/Wi-Fi/Connections buttons open the correct subtab (and Monitor section);
> disabling Pinger or the Hosts editor removes only that subtab. Backup:
> `_backup_Pre_1.0.3_network-merge_2026-12-19/` (local only, never commit).
> Latest local batch (2026-12-19, also pending CI + Windows smoke): **Hardware + Hardware
> Diagnostics merged into one Hardware tab** — subtabs **Inventory | Diagnostics** (nav 30 -> 29).
> Inventory keeps the grouped hardware inventory (Overview / CPU / RAM / Storage /
> Graphics & Board / Network & Devices / Battery & Power, Refresh/Save/Copy); Diagnostics keeps
> all six classified test sections (Profiles, CPU & RAM Stress, Disk & SMART, Network & Battery,
> GPU & 2D Render, Peripherals) with results/log/export. Menu Tools, tray, Overview widget,
> playbook and Storage buttons open the correct subtab; disabling the hardware inventory removes
> only the Inventory subtab. Same local backup as the Dashboard batch below covers this addition
> (`_backup_Pre_1.0.3_dashboard-network-compact_2026-12-19/`, taken before both; no second backup).
> Latest local batch (2026-12-19, also pending CI + Windows smoke): **Dashboard Live Monitor
> compact + Network red-X / RAM N/A fix** - every gauge Paint is guarded (log once per gauge +
> fallback card, NaN/Infinity rejected before Paint, so no WinForms red-X box); RAM now uses a
> `MEMORYSTATUSEX` **struct** by ref with `dwLength = Marshal.SizeOf` (the old class-by-ref was a
> pointer-to-pointer, so `GlobalMemoryStatusEx` always failed) plus a documented fallback
> (`Memory\Available MBytes` + WMI total) and honest N/A; four equal CPU/RAM/Disk/Network cards
> (title, big value, exactly one subline, sparkline), compact GPU/Battery/Temp/Fan chips with
> tooltip-only explanations, toolbar Pause + refresh interval + Live/Paused dot + Updated time +
> clickable warning count + **?** How-to-read, and a collapsible **Activity & Warnings** log
> (collapsed by default, auto-expands on a new warning/error). Standard type ramp 18/13/10/9,
> light/dark, EN/VN Live-tab strings, nav stays 30.
> Latest local batch (2026-12-19, also pending CI + Windows smoke): **Options restored to
> original standard layout** — simple standard page (padding 20, gap 20, max content width
> 1280 centred, 2 columns wide / 1 narrow: left Behavior/Appearance/Language, right
> Updates/Troubleshooting/About), section cards (padding 16/12), rows 52 gap 8, wrapping
> label+description left with control right (integrated 52x28 switch, inset 16), buttons
> 36 high measured auto-width wrapping, combo 220, flag 30x20, chips 36, vertical scroll
> only with scrollbar reserved, diagnostic header removed (log only, geometry assertions
> logged incl. simulated 100/150/200% DPI). Fixes right/bottom clipping from the single
> full-width table with unwrapped labels, stale summed heights and mixed logical/device
> sizing. All real settings/language/theme/accent/about/contact/handlers/persistence and
> EN/VN hover unchanged; Options stays separate tab 31.
> Latest local batch (2026-12-19, also pending CI + Windows smoke): **General standard toggle
> sizing** — standard logical specs (page padding 20, column/section gap 20, row 52, row gap 8,
> card padding 16/10), ONE integrated switch per row (ON/OFF text + 52x28 track, no separate
> pill, right inset 16, scrollbar reserved, 2 columns wide / 1 narrow), fixing DPI double-scale
> that made rows huge and clipped the switch. Obsolete = disabled switch + OBSOLETE text + hover.
> Real Windows state, one switch per feature and the 30-tab order (Startup merged into Apps & Startup).
> Latest local batch (2026-12-19, also pending CI + Windows smoke): **Overview/Options blank
> root cause found in owner logs** — `TabPages.Insert(0, overviewTab)` before the handle exists
> created a phantom page (Parent set, not in Controls), so setting its Text threw index -1 and
> cascaded into 8 init failures (Disk Activity, Execution strings, translation, Toggle Catalog).
> Tabs are now append-only with text set before adding, guarded tab-text updates, Overview is the
> selected landing tab, and both Overview/Options have a high-contrast diagnostic header.
> **Light modern theme is the new default** (one-time migration; dark stays in Options).
> Overview also shows Windows updates/devices from real probes. Target on Windows: `initFailures=0` .
> Latest local batch (2026-12-19, also pending CI + Windows smoke): Devices toolbar buttons no longer
> clip (measured button sizes + auto-height wrapping toolbars across panels), YARA Findings/process
> rows gained a colour Status column + Recommended Action + summary bar (green check No match only
> after a completed scan; red Match — investigate; amber Incomplete/error; grey Not scanned yet;
> no match is **not** a guarantee of safety), and Overview section failures are isolated with
> placeholders/logging so one failing section cannot blank the tab.
> Latest local batch (2026-12-19, also pending CI + Windows smoke): **Options (tab 31, kept
> separate) empty-tab fix** — scrollable auto-height table with static Appearance / Language /
> Behavior / Updates / Troubleshooting / About sections, each isolated with a placeholder on
> failure and refreshed from real settings/Windows state on open; real controls only (dark mode,
> accent color, language, tray icon, start with Windows, High-DPI config, notify-only update
> check + Open GitHub Releases, open logs folder, Copy diagnostics, About links).

> [!NOTE]
> **No fake features.** Anything not deployed or not measurable is labelled as such in the UI:
> **Cloud Readiness has no server and makes no network calls**; YARA incomplete scans are never
> reported CLEAN; Secure Erase outputs are self-issued **Records**, not certificates; Folder
> Activity watches a folder (not disk I/O); update check is notify-only; release ZIPs are unsigned
> (the SignPath workflow uses an untrusted self-signed test certificate).

## ✨ Highlights

| | |
|---|---|
| 🛡️ **Hardening with real state** | One combined **General** tab (incl. all former Windows Features sections) + Advanced: every toggle row shows **one large switch + a visible ON/OFF pill** (catalog state read from real Windows on open/refresh — never the app's last saved value. Detail lives in the hover tip; an unchangeable item is a disabled switch. |
| 🚫 **Execution Control** | Block script extensions and LOLBin interpreters (IFEO) with live `BLOCKED / NOT BLOCKED / PENDING` status probed from the registry, original ProgId backup and HKCU Test Mode. |
| 📊 **Overview + Dashboard** | Live health score with printed methodology, CPU/RAM/disk/battery/driver cards, 60-second charts and clickable widgets (Benchmark, YARA, CIS, Restore, Network, Security Posture). No invented sensor values — missing sensors say so. |
| 🌐 **Network toolkit** | Adapters, PID-mapped TCP/UDP connections, ARP, DNS cache, Wi-Fi analyzer, LAN scanner, traceroute / DNS lookup / port checker, opt-in Public IP, speed test, Wake-on-LAN, scan history. |
| 🔎 **YARA triage** | Pinned official `yara64.exe` bundled in the release ZIP (`tools/` + `rules/`), rule-pack import with hash verification and rollback, quarantine with SHA-256 verification, weekly scheduled scan. Findings and process rows show a colour **Status** (✓ No match only after a completed scan · ✕ Match — investigate · ⚠ Incomplete/error · ○ Not scanned yet) plus a **Recommended Action** per row; no match is not a guarantee of safety. |
| 📋 **ISO/IEC 27001 report** | Self-contained offline HTML report in the app language (English/Vietnamese full; other app languages documented English fallback), including Section 11 COMPUTER HEALTH REPORT (I-X) with Before/After session comparison and compact one-page print layout: Annex A assessment, risk register, CIS detail, asset inventory, posture, change diff — SHA-256 digest, redaction, dispatch to Teams / Slack / Discord / Telegram / SMTP. Mapping aid, **not certification**. |
| ↩️ **Undo first** | Tweak undo history, Global Restore Defaults, per-item CIS restore, and verified System Restore Point creation before risky changes. |
| 🗑️ **Apps & Startup** | Installed Apps + Startup Apps subtabs.  Windows-style list of desktop programs (registry Uninstall keys) + Microsoft Store/UWP apps: icon, name, publisher, installed date, size, version, purpose/type, source — search, sort, confirm, shell-free uninstall. |
| 🌍 **Bilingual help** | English default, first-run language picker (28 UI languages), detailed EN+VN beginner hover tips (*What it does / What happens / If you don't / Caution*) across tabs. |

**Engineering notes:** .NET Framework 4.8 WinForms, `Newtonsoft.Json.dll` embedded (no external DLLs
beside the exe), Obsidian dark-first Fluent UI with light-theme support, silent JSON template
automation for workstation imaging, per-panel startup isolation with full run logs.

## 📑 Table of Contents

- [Install & Run](#-install--run)
- [Screenshots](#-screenshots)
- [Feature Map](#-feature-map) — classified feature tree
- [The 27 Tabs](#-the-27-tabs) — usage guide per tab
- [Detailed Module Guide](#-detailed-module-guide)
- [Safety, Undo & Honesty Rules](#-safety-undo--honesty-rules)
- [Report & Dispatch](#-report--dispatch)
- [YARA Bundle](#-yara-bundle)
- [Command-Line & Silent Automation](#-command-line--silent-automation)
- [Build, CI & Packaging](#-build-ci--packaging)
- [Commit Naming Convention](#-commit-naming-convention)
- [Documentation Index](#-documentation-index)
- [Roadmap & Waiting List](#-roadmap--waiting-list)
- [Troubleshooting](#-troubleshooting)
- [Upstream Attribution & License](#-upstream-attribution--license)
- [Tóm tắt tiếng Việt](#-tóm-tắt-tiếng-việt)

## 🚀 Install & Run

### Requirements

- Windows 10 / 11 (or Windows Server for the `/unsafe` server tweaks), 64-bit recommended
- .NET Framework 4.8 (preinstalled on supported Windows versions)
- Administrator rights — the app manifest is `requireAdministrator` , so **expect a UAC prompt on launch**

### From a release ZIP (recommended)

1. Download `AIO_Helpdesk_Tools_<Version>.zip` from GitHub Releases
(CI/preview downloads are build-stamped, see [Packaging](#packaging-naming-owner-rule) ).
2. Extract the **whole ZIP** to a stable folder (e.g. `C:\Tools\AIO_Helpdesk_Tools\` ) —
keep the exe, its `.config` , `tools\` and `rules\` together; do not run from inside the ZIP.
3. Run `AIO_Helpdesk_Tools_<Version>.exe` and approve the UAC prompt.
4. On first launch, pick a UI language (English pre-selected).
5. Optional: verify downloads against `SHA256SUMS.txt` inside the ZIP.

> [!WARNING]
> Release ZIPs are **unsigned**, so SmartScreen may warn on first run. Verify the SHA-256 sums,
> then choose *More info → Run anyway* only if the source is this repository's Releases page.
> The SignPath workflow produces a **test-signed (self-signed, untrusted)** build for pipeline
> testing only — it is not a trusted signature.

### What's inside the ZIP

| Path | Purpose |
|---|---|
| `AIO_Helpdesk_Tools_<Version>.exe` | The application (clean name, no build stamp) |
| `AIO_Helpdesk_Tools_<Version>.exe.config` | .NET config — must keep the exe's name (see Packaging) |
| `config.example.js` | Example dispatch configuration (copy to `config.js` beside the exe) |
| `tools/yara64.exe` + `tools/yara-release.json` | Pinned official YARA engine + its release/hash record |
| `rules/` | Bundled YARA rules (incl. `helpdesk_template.yar`) |
| `LICENSES/YARA-COPYING.txt` | YARA license |
| `SHA256SUMS.txt` | SHA-256 of the published files inside the ZIP |

### Where data and logs live

| Location | Contents |
|---|---|
| `<exe folder>\logs\` | `app.log`, `startup-trace.log`, `crash.log` (fallback: `%APPDATA%\AIO_Helpdesk\logs` if the exe folder is not writable) |
| `%APPDATA%\AIO_Tools_ITHelpdesk\` | Undo history, delivery log, scan history, quarantine, rule-pack backups, asset profile/snapshot, DPAPI-protected secrets, secure-erase records |
| `config.js` beside the exe | Dispatch channels (secrets are DPAPI-encrypted on Save and blanked here) |
| `ProgramData\Optimizer\` | Legacy settings folder — kept deliberately so existing settings keep working (see [Rename note](#packaging-naming-owner-rule)) |

## 🖼️ Screenshots

Current-UI (Preview 1.0.3) screenshots are **pending the Windows smoke test** and will be added
here after owner confirmation. The PNG files under [`images/`](images/) are upstream-era
(hellzerg/optimizer) screenshots kept for history — they do **not** show the current interface,
so they are intentionally not presented as current screenshots. The banner above is the
project banner (`banner.png`).

## 🗂️ Feature Map

```text
AIO Tools IT Helpdesk (27 tabs)
├─ Home & Monitoring
│  ├─ Overview ................ health score, live cards/charts, clickable widgets
│  ├─ Dashboard & History ..... live gauges, reliability timeline, scan history
│  ├─ Network ................. Toolbox | Monitor | Hosts subtabs: DNS/Pinger/tools,
│  │                            adapters/connections/ARP/Wi-Fi/LAN scan, HOSTS editor
│  └─ Folder Activity ......... folder watcher (not disk I/O)
├─ Hardening & Policy
│  ├─ General ................. privacy/telemetry/performance/UI toggles + ALL former
│  │                            Windows Features sections + both live-state toggle catalogs
│  ├─ Advanced ................ advanced/server tweaks (/unsafe)
│  ├─ Execution Control ....... script-extension + interpreter/LOLBin blocking (IFEO)
│  ├─ CIS Benchmark Win11 ..... 19 probed controls, PASS/FAIL/N/A, safe bulk apply
│  ├─ Restore & Undo .......... undo history, Global Restore Defaults, restore points
│  └─ Browser & Account ....... extension audit + local account/MFA posture guidance
├─ Security Triage
│  ├─ YARA Scanner ............ bundled engine, rule packs, quarantine, weekly scan
│  ├─ Secure Erase ............ NIST SP 800-88 Clear + Purge/Destroy guidance + records
│  └─ Alerts & Audit .......... opt-in threshold alerts, hash-chained audit log
├─ Hardware & Devices
│  ├─ Hardware ................ Inventory | Diagnostics subtabs: classified inventory
│  │                            (GiB units, export) + quick/full/stress, SMART, speed, battery
│  └─ Devices & Drivers ....... PnP health, driver backup/install, Wi-Fi backup, admin tools
├─ Everyday Helpdesk
│  ├─ Apps .................... app downloader (feed.json, HTTPS, never auto-runs installers)
│  ├─ Apps & Startup ............. Installed Apps | Startup Apps subtabs
│  ├─ Cleaner ................. temp/BSOD dumps/browser caches, Recycle Bin
│  ├─ File Handles ............ locked-file finder/unlocker
│  ├─ Registry ................ registry repair (verified-restored count)
│  ├─ Integrator .............. context-menu integration
│  ├─ Software & License ...... inventory CSV, Windows/Office activation posture
│  ├─ Playbooks ............... guided disk-full/network/startup/update/driver flows
│  └─ Utilities ............... PDF tools, screenshot+annotate, image compression
├─ Reporting & Future
│  ├─ Report & Dispatch ....... ISO/IEC 27001 HTML report + Teams/Slack/Discord/Telegram/SMTP
│  └─ Cloud Readiness ......... NOT DEPLOYED: local previews only, no server, no network
└─ Options .................... appearance, language, behavior (tray/autostart/DPI), updates (notify-only + Releases), troubleshooting (logs, copy diagnostics), about
```

## 🧭 The 27 Tabs

Sidebar order is fixed as below (Overview first, Options last). Hover any non-obvious control for
a beginner explanation (EN+VN). Toggle state is always read from real Windows on open/refresh.

| # | Tab (EN / VN) | What you do there |
|---|---|---|
| 1 | **Overview** / Tổng quan | Home dashboard: health score + deductions, live CPU/RAM/disk/battery/driver cards, charts, widgets that jump to the owning tab, Quick Cleanup shortcut |
| 2 | **Dashboard & History** / — | Live gauges (CPU/RAM/disk/network), sensor strip with honest N/A, reliability timeline, scan-history timeline, CSV export |
| 3 | **General** / Chung | All everyday + former Windows Features toggles as classified sections, plus both live-state toggle catalogs (one ON/OFF switch each) |
| 4 | **Advanced** / Nâng cao | Advanced and Windows Server tweaks (some need `/unsafe`); legacy toggles labelled as saved-state |
| 5 | **Execution Control** / Kiểm soát thực thi | Block script extensions + interpreters/LOLBins; live status, HKCU Test Mode, JSON import/export |
| 6 | **CIS Benchmark Win11** | 19 probed CIS controls with expected-vs-actual, risk, safe bulk apply, per-item restore |
| 7 | **Restore & Undo** / Khôi phục & Hoàn tác | Undo tweak changes, Global Restore Defaults, list/create verified restore points |
| 8 | **Browser & Account Security** / Bảo mật trình duyệt & tài khoản | Read-only extension audit (Chrome/Edge/Firefox), local accounts/admins, MFA/Hello guidance |
| 9 | **YARA Scanner** | Scan folder/file/Downloads/Temp/Startup/process, rule packs, quarantine, weekly scan |
| 10 | **Secure Erase** / Xóa an toàn | NIST SP 800-88 decision helper, file/folder Clear, free-space wipe, records |
| 11 | **Alerts & Audit** / Cảnh báo & Kiểm toán | Opt-in threshold alerts (default OFF), tamper-evident hash-chained audit log |
| 12 | **Network** / Mạng | Subtabs: Toolbox (DNS switcher, Pinger, Tools: traceroute/DNS lookup/port checker/quick fix/public IP/speed test/Wake-on-LAN/scan history) \| Monitor (throughput chart, connections+PID, ARP, DNS cache, Wi-Fi analyzer, LAN scanner) \| Hosts (edit the HOSTS file with timestamped backup before overwrite) |
| 13 | **Folder Activity** | Watch a folder's file activity (not raw disk I/O) |
| 14 | **Hardware** / Phần cứng | Subtabs: Inventory (classified CPU/RAM/storage/GPU/board/network/battery, export) \| Diagnostics (Quick/Full/Stress profiles, SMART, disk speed, battery wear, CSV export) |
| 15 | **Devices & Drivers** / Thiết bị & Driver | PnP errors, driver backup/install/rollback guidance, Wi-Fi profile backup, admin launchers |
| 16 | **Apps** / Ứng dụng | Curated app downloader (`feed.json`); unsigned installers are never auto-run |
| 17 | **Apps & Startup** / Ứng dụng & Khởi động | Subtabs: Installed Apps (desktop + Store/UWP, search/sort/uninstall) \| Startup Apps (entries, approval state, backup/restore) |
| 18 | **Cleaner** / Dọn dẹp | Temp, BSOD dumps, browser caches, Recycle Bin (with confirmation) |
| 19 | **File Handles** | Find which process locks a file; guarded kill with PID/path confirmation |
| 20 | **Registry** | Registry repair with verified-restored count |
| 21 | **Integrator** / Tích hợp | Explorer context-menu shortcuts |
| 22 | **Software & License** / Phần mềm & Giấy phép | Installed-software CSV (no keys), auto-shown own-machine OA3/partial keys, documented slmgr/ospp admin buttons |
| 23 | **Playbooks** / Sổ tay xử lý sự cố | Guided incident flows that link the existing tools, with verify + rollback steps |
| 24 | **Utilities** / Tiện ích | PDF info/images-to-PDF/extract, screenshot + annotate, batch image compression |
| 25 | **Report & Dispatch** | Generate the ISO/IEC 27001 HTML report; dispatch to Teams/Slack/Discord/Telegram/SMTP |
| 26 | **Cloud Readiness** / Sẵn sàng Cloud | **Not deployed** — local payload previews + signed-script verifier only; nothing is contacted |
| 27 | **Options** / Tuỳ chọn | Appearance (dark mode, accent color), language, behavior (tray icon, start with Windows, High-DPI), updates (version/build, notify-only check, Open GitHub Releases, update on launch), troubleshooting (logs folder, Copy diagnostics, configuration folder, Repair, Reinforce), About & support links — state read from real settings/Windows on open |

## 📖 Detailed Module Guide

Click a module to expand its full detail, limits and honesty notes.

<details>
<summary><strong>1. System Hardening & Privacy (Upstream Core + CIS Mapped)</strong></summary>

- **Privacy & Telemetry:** Disable telemetry services/tasks, advertising ID, Cortana/Web search, Xbox Live/Game
  Bar, Office/Browser/NVIDIA telemetry, Recall/Copilot AI (Win11).
- **Performance & Services:** Disable Superfetch/SysMain, network throttling, NTFS last access timestamp,
  Modern Standby, Print/Fax/Search/Error Reporting, Windows Update policy control, Driver update exclusion.
- **Windows 10 / 11 UI & Policies:** Classic context menu, taskbar alignment, Widgets/Chat removal, Long Paths,
  Classic Photo Viewer, TPM/VBS toggles (`/unsafe`).
- **Beginner Hover Explanations (all tabs):** Hovering any non-obvious feature control (button/checkbox/combo)
  on any tab shows a detailed teaching tip — *What it does / What happens / If you don't / Caution* — EN+VN,
  catalog `Optimizer/FeatureDescriptions.cs` (190 entries, scope+label keyed, additive only, no handler/logic
  change; obvious Refresh/Close/Cancel/Copy controls intentionally skipped).
- Panels that already had EN+VN hovers keep them; YARA/Network Toolbox/Dashboard EN-only tooltips were routed
    through the catalog for VN.
- Hovering any tweak toggle shows a detailed teaching tip — *What it does / When ON / When OFF / Caution* — in
    plain language (catalog: `Optimizer/TweakDescriptions.cs` , 69 detailed entries each in EN, VN, DE, FR, ES,
    PT, IT, NL and ID (`Apply` maps the language code to its catalog)
- the remaining 19 UI languages (AR, BG, CN, CZ, EL, FA, HR, HU, JA, KO, KU, NE, PL, RO, RU, TR, TW, UA, UR)
    keep their existing short translated tip until a quality/native-reviewed detailed catalog is done —
    completeness per language over partial coverage, fallback unchanged).
- Security-relevant toggles (SmartScreen, System Restore, VBS, updates) explicitly warn what protection is
    lost.

</details>

<details>
<summary><strong>2. Execution Control (Script, Interpreter & LOLBin Blocking)</strong></summary>

- **Horizontal Multi-Column UI:** Live system status probed directly from Windows Registry (`BLOCKED` in Red,
  `NOT BLOCKED` in Green, `PENDING` in Amber).
- **File Extension Blocking:** Redirects dangerous script extensions (`.ps1`, `.vbs` , `.js` , `.bat` , `.cmd`
  , `.hta` , etc.) safely to `OpenWithNotepad` , `DenyExecute` , or custom blocker, with automatic
  `Optimizer_OriginalProgId` backup and **HKCU Test Mode**.
- **Interpreter & LOLBin Blocking (IFEO):** Blocks `powershell.exe` , `pwsh.exe` , `wscript.exe` , `mshta.exe`
  , `certutil.exe` , `bitsadmin.exe` , `msbuild.exe` , etc. via Image File Execution Options, with safety
  confirmation for `cmd.exe` .
- **Import / Export JSON & Silent Mode:** Supports `ProcessControl.BlockExtensions` in JSON templates.

</details>

<details>
<summary><strong>3. Network — Toolbox | Monitor | Hosts (`NetworkToolsPanel` / `NetworkMonitorPanel` / Hosts editor)</strong></summary>

- **Adapters:** Real-time GDI+ Download/Upload throughput chart (KB/s, MB/s) and NIC IPv4/Gateway/MAC/Link
  Speed details.
- **Connections & Listening Ports:** Native Win32 `GetExtendedTcpTable` / `GetExtendedUdpTable` mapping every
  TCP/UDP socket to its owning **PID & Process Name**.
- **Process Socket Footprint:** Per-process breakdown of Established TCP, Listening TCP, UDP endpoints, and RAM
  usage.
- **ARP Table:** Safe Win32 `GetIpNetTable` reader with OUI MAC vendor lookup.
- **DNS Cache:** Resolver cache inspector + one-click **Flush DNS Cache**.
- **Wi-Fi Analyzer:** Nearby SSID, Signal `%` , Channel, `802.11*` radio type, Authentication, and BSSID
  discovery.
- **LAN Subnet Scanner:** Async `/24` ICMP + ARP + Reverse DNS host discovery with Cancel support.
- **Network Toolbox** (Network > Toolbox subtabs DNS | Pinger | Tools, `NetworkToolsHelper` +
  `NetworkToolsPanel` ): Overview
  (IP/gateway/DNS), Traceroute, DNS Lookup (A/AAAA/CNAME/MX/TXT/NS), TCP Port Checker, Quick Fix (Flush DNS,
  DHCP renew, Winsock/TCP-IP reset with confirmation) — beginner hover explanations, async/cancellable.
- **Public IP / Speed Test / Wake-on-LAN / Scan History** (Batch E items 14-16, Tools sections 6-9, logic in
  `NetworkExtrasHelper` ): **Public IP** is opt-in button only (never auto on tab open, privacy note shown
  first) — HTTPS to ipify `api.ipify.org` (officially documented plain-text public IP) with Cloudflare
  `cloudflare.com/cdn-cgi/trace` (`ip=`/`colo=`/`loc=`) fallback, strict parsing, 10 s timeout, 4 KB response
  cap, source + timestamp shown
- **ISP/organization is not available from either documented response and is never guessed**.
- **Speed Test** measures latency (ICMP ping) + download timing against a **user-entered test-file URL**
    (5/10/25 MB cap, progress, cancel, data-usage confirmation with approximate MB, plain-language Mbps result)
- upload is measured only against an optional user-entered POST URL (random payload, 10 MB cap) and otherwise
    honestly reported as not measured — Cloudflare's `speed.cloudflare.com/__down` /`__up` endpoints are
    **not** hard-coded because Cloudflare's Network Quality docs require an authorization token on every
    request (private beta, authorized clients only), so they are not a documented no-key endpoint for
    third-party apps.
- **Wake-on-LAN** sends the standard 102-byte magic packet (6x `0xFF` + MAC x16) by UDP broadcast (port 9
    default, MAC validation/normalization, subnet broadcast pre-filled), with saved devices in
    `%APPDATA%\AIO_Tools_ITHelpdesk\wol-devices.json` (add/remove/send, beginner BIOS/adapter guidance; sending
    never claims the target woke).
- **Scan History** persists finished Network > Monitor LAN scans
    (timestamp/subnet/IP/MAC/hostname/vendor/latency, last 30, cancelled scans excluded) to
    `%APPDATA%\AIO_Tools_ITHelpdesk\scan-history.json` with history view, CSV export and clear.

</details>

<details>
<summary><strong>4. CIS Benchmark Windows 11 — Detailed Checklist & Restore Defaults (`CisBenchmarkPanel`, v1.0.3 Batch 2, pending CI + Windows smoke test)</strong></summary>

- Live probe of the **19 Windows 11 CIS controls this app has always checked (18 Level 1 + 1 Level 2)** — a
  subset, **not the full CIS Microsoft Windows 11 Benchmark**.
- Per CIS, Level 1 is the base profile (apply fairly promptly, no extensive impact) and Level 2 is "defense in
    depth" that can have an adverse effect without due care; test first.
- **Detailed checklist per item:** name, category, level/profile, **PASS / FAIL / N/A** badge (N/A = service
  not installed or probe error, excluded from the score, never counted as PASS), risk rating, **expected vs
  actual** value, score weight, plain-language **meaning + blind-tick risk (what may break — printing/Spooler,
  SMBv1/NTLM legacy devices, RDP vs Remote Assistance, telemetry, screen-lock) in EN + VN** in the inspector
  (catalog in `CisBenchmarkHelper` , keyed by the existing check IDs
- no CIS IDs invented).
- **Score methodology (printed in the panel):** score = PASS / applicable items × 100, with Level 1 and Level 2
  sub-scores; every applicable item has **equal weight** (100 / applicable count) because the app data records
  **no CIS scored/not-scored flag and no pinned Benchmark version** — scored status is labelled "not recorded",
  never invented.
- It is an app score over 19 controls, not a CIS compliance claim.
- **Beginner-safe apply:** filter by status/level/category + search; **bulk apply only applies the safe subset
  (Level 1 + Low risk)** and skips/reports checked Medium/High or Level 2 items; risky items apply **one by
  one** with an explanation confirmation; a restore-point prompt (create verified point first / continue
  without / cancel, Batch 1 helper) precedes applies; post-apply re-probe verifies the result
- every apply/restore writes an audit entry.
- **Per-item restore** returns one control to its recorded Windows default (honest limit: not a snapshot of the
  exact before-value) without touching the others, plus **Create System Restore Point** and **Restore All
  Defaults**.
- The comprehensive report §3 uses the same PASS/FAIL/N/A semantics and expected values.

</details>

<details>
<summary><strong>4b. Restore & Undo — Global Restore Default / Undo + Restore Points (`RestoreUndoPanel`, v1.0.3 Batch 1, pending CI + Windows smoke test)</strong></summary>

- **Undo History:** every tweak toggle change (69 General (incl. former Windows Features sections) / Advanced
  switches) is recorded locally in `%APPDATA%\AIO_Tools_ITHelpdesk\tweak-undo-history.json` (timestamp, tweak,
  category, OFF/ON before -> after; atomic write, 500-entry cap, no secrets).
- **Undo Selected** / **Undo All** (newest first, confirmation with count, partial failures reported and left
    recorded) set the switch back through its existing inverse handler — no second copy of tweak logic.
- Honest limit: only toggle state is recorded, because that is what the toggle mechanism exposes; raw
    registry/service before-values are not snapshotted.
- Changes made before this feature, by silent templates, or outside the app have no history entry.
- **Global Restore Defaults:** preview lists every tweak currently ON, then two confirmations turn them all OFF
  (the Windows default for these switches), with per-tweak restored/failed results; an option also restores the
  CIS Benchmark defaults through the existing `CisBenchmarkHelper` (same action as the CIS tab, not a
  duplicate).
- It does not uninstall apps, delete files, or undo Execution Control blocks.
- **System Restore Points:** list existing points (created time, description, type, sequence) by enumerating
  `SystemRestore` WMI instances in `root\default` (the objects `Get-ComputerRestorePoint` returns; there is no
  `GetRestorePoints` method), and create a named point through the existing CIS helper (`CreateRestorePoint`,
  `MODIFY_SETTINGS` = 12, `BEGIN_SYSTEM_CHANGE` = 100, verified against Microsoft Learn).
- Creation is verified against the list afterwards: since Windows 8 a new point is normally skipped if one was
    created within the past 24 hours while success may still be reported, so a skipped creation is reported
    honestly, as are System Protection being off and other WMI failures.
- Beginner explanations and EN/VN hover text on every action; every undo / global restore / restore-point
    action appends an audit entry to the history.

</details>

<details>
<summary><strong>4c. Browser & Account Security — Extension Audit + MFA/Account Posture (`BrowserAccountSecurityPanel`, v1.0.3 Batch 3, pending CI + Windows smoke test)</strong></summary>

- **Browsers & Extensions (read-only):** Chrome/Edge detected via App Paths registration + profile folders
  (`%LOCALAPPDATA%\Google\Chrome\User Data\*\Extensions\*\*\manifest.json`, Edge equivalent), Firefox via
  `%APPDATA%\Mozilla\Firefox\Profiles\*\extensions.json` (incl.
- MSIX/Store profile location).
- Manifest name (localized `__MSG_` resolved from `_locales` ), version, permissions,
    host_permissions/content-script matches, update_url host; newest version folder per extension ID; caps (20
    profiles/browser, 200 extensions/profile, 1,000 total, 8 MB/file), locked/corrupt files noted and skipped.
- **Profiles are never modified; cookies, passwords and history are never read.** Chromium enabled state is not
    read (would need preference-store parsing) and Firefox granted permissions are not assessed — both stated
    in-panel.
- **Risk badges are review prompts, not accusations:** LOW / REVIEW / HIGH-ATTENTION from observed flags —
  broad host access (`<all_urls>`, `*://*/*` ), sensitive permissions (cookies, webRequest, nativeMessaging,
  debugger, management, …), no `update_url` (sideloaded/unpacked/built-in), Manifest V2, files not updated in
  2+ years, Firefox non-AMO/unknown install source or Firefox-disabled state — each with plain EN + VN
  explanation (legitimate ad blockers/password managers can score REVIEW).
- Search + badge filter, async refresh, CSV export.
- **Accounts & Sign-in:** local users from `Win32_UserAccount` (kind by SID RID 500/501 so localized names
  classify, disabled/lockout/password-required/expires/changeable), Administrators members via
  `Win32_GroupUser` (group found by SID `S-1-5-32-544` ), password/lockout policy via `NetUserModalsGet` levels
  0/3 (no locale-dependent `net accounts` parsing).
- **Honest limits:** `LocalAccount=True` covers both pure local and Microsoft-account-linked profiles, cloud
    MFA cannot be verified locally, and Windows Hello/PIN/biometric enrolment is **not verifiable from this
    app** (documented probe is WinRT/UWP `KeyCredentialManager` /`UserConsentVerifier`, unavailable to .NET
    Framework 4.8 WinForms
- no registry guesses) — the Guidance tab (EN + VN) walks through Microsoft-account MFA, Windows Hello setup,
    separate admin account, extension hygiene and lockout threshold.

</details>

<details>
<summary><strong>4d. Secure Erase / Media Sanitization — NIST SP 800-88 (`SecureErasePanel`, v1.0.3 Batch 4, pending CI + Windows smoke test)</strong></summary>

- **Categories (NIST SP 800-88 Rev.
- 1 primary source; Rev.
- 1 withdrawn 2025-09-26, superseded by Rev.
- 2, categories carry over):** **Clear** = logical overwrite via standard read/write, simple-recovery
    protection, media reusable; **Purge** = laboratory-resistant (ATA/NVMe Secure Erase/Sanitize, cryptographic
    erase, degauss magnetic only); **Destroy** = laboratory-resistant and media unusable.
- **Verification:** (sampled read-back) + documentation are part of the flow.
- Tab 1 **Decide** classifies the three in EN+VN with media advice (HDD/SSD/NVMe/USB) and a decision helper
    (media/reuse/sensitivity/working) plus beginner warnings (backup first, recovery impossible, legal hold,
    SSD wear).
- **Implemented (Clear only, never one-click):** tab 2 **File/Folder Clear** — read-only preview (file
  count/total size, incomplete preview blocks erase), 1 pass (NIST-documented Clear for modern HDDs; optional 3
  passes labelled slower/more wear, not extra NIST assurance), zero/random pattern, `Flush(true)` , sampled
  read-back verification (blocks incl. start/middle/end
- verification failure keeps the file), rename + truncate + delete, progress/cancel (cancelled file may be
    partially overwritten and is not deleted), locked files reported never force-closed.
- Windows/Program Files/this app/its records/drive roots/user-profile root/links (reparse points)/UNC paths are
    refused at preview and again per file.
- Honest limits printed in-panel: no free-space/metadata/journal/alternate-data-stream/shadow-copy
    sanitization, SSD/NVMe/USB flash hidden cells not reached.
- Tab 3 **Free-Space Wipe** — bounded filler-file fill on a **non-system drive only** (running Windows drive
    refused), reserve of at least 1 GiB or 5% always kept free and rechecked, 256 MiB chunks, progress/cancel,
    filler cleanup in `finally` (leftover paths reported if cleanup fails).
- **Guidance only (labelled, no fake execution):** tab 4 **Purge/Destroy Guidance** — manufacturer/BIOS-UEFI
  Secure Erase/NVMe Sanitize steps, BitLocker crypto-erase conditions (only trustworthy if encrypted before
  sensitive data), certified Destroy/chain-of-custody, and why disk/partition erase buttons are deliberately
  absent (system disk cannot sanitize itself while Windows runs).
- An **operator-attested record** form documents external Purge/Destroy (media/serial/method/verification)
    clearly marked not executed/verified by this app.
- **Certificate/log:** every executed Clear/free-space wipe and attested record saves JSON + TXT + HTML in
  `%APPDATA%\AIO_Tools_ITHelpdesk\secure-erase\` (target/media description, serial or honest N/A, method
  class/method, passes, pattern, verification result, operator username, machine, UTC timestamp, SHA-256 of the
  record without the hash field) with tab 5 **Certificates** list/preview/export, plus an audit entry in the
  Batch 1 Restore & Undo history.
- Typed confirmation (`ERASE <count>` / `WIPE <drive>` ) + acknowledgement checkbox + double confirmation
    precede every erase.
- **Test only with dummy files in a VM first.**

</details>

<details>
<summary><strong>4e. Modern Overview — Home Dashboard + Health Score (`OverviewPanel`, v1.0.3 Batch 5, pending CI + Windows smoke test)</strong></summary>

- **First/home tab** (Overview / Tổng quan, Heart glyph, selected at launch; Dashboard & History keeps its own
  tab): header with administrator badge (WindowsPrincipal), **Quick Cleanup** button navigating to the Cleaner
  tab, Refresh and Pause/Resume; summary strip Machine / OS / CPU / RAM / Disk / GPU / Battery / System drive;
  health-score card
- CPU/RAM/Disk-health/C:/Battery/Driver health cards with PASS/WARN/CRIT/INFO badges; live severity bars (CPU
    %, temperature, RAM %, reported CPU clock, disk MB/s + busy %, battery %) with owner-drawn **hatched
    warn/crit zones** and green/cyan healthy vs amber-to-red near-full/overload gradients; 60-second dual
    charts (CPU % + clock GHz
- temperature + RAM % + disk MB/s) with legends/current values and hatched 75/90% bands.
- Obsidian dark theme with light-theme respect (painting reads the active Palette), responsive 8/6/6/2-column
    wide, 4/3/3/2 medium, 2/2/2/1 narrow wrap with scrolling, ellipsis + full-text tooltips, beginner hovers
    EN+VN, last-read/live timestamps.
- **Health score methodology (printed in-panel, logic in `OverviewHealthHelper.cs` ):** start 100, subtract
  only probed evidence, clamp 0-100, grade Excellent/Good/Fair/Poor/Critical - unexpected shutdowns 30 d (1-2:
  -3, 3-5: -6, 6+: -10), system drive free <15% (-8) / <10% (-15), disk health Warning (-12) / Unhealthy or
  SMART failure predicted (-25), battery health <80% (-6) / <60% (-12), driver/device problems excl.
  disabled/not-connected (1-2: -4, 3+: -8), RAM pressure >=90% (-5) / >=95% (-10), exposed temperature disk
  >=70 °C or within 5 °C of rated max (-6) / >=80 °C (-12), ACPI zone >=85 °C (-6) / >=95 °C (-12), TPM present
  but disabled/not activated (-4).
- Deductions are listed with reasons; **not counted** is listed whenever a sensor/state is not exposed
    (temperature, TPM, SMART, battery wear/no battery, fan speed and GPU utilization - no documented interface
    for the last two in .NET Framework 4.8 WinForms).
- No invented sensor values.
- **Data correctness/reuse:** live sampling reuses `SystemDashboardHelper.LiveMonitor` (1 s, warm-up baselines,
  pause, hidden-tab guard); CPU/RAM/GPU inventory reuses deduplicated `IndiciumHelper` collectors (physical
  cores vs logical threads labelled, RAM sticks + total GiB, GPU name/driver with reported-memory caveat)
- disk model/interface/capacity from `MSFT_PhysicalDisk` in **GiB primary** with decimal GB stated once as the
    same disk; SMART via `HardwareDiagnosticsHelper.DiskSmart` , battery %/wear/charging via `Win32_Battery` +
    root\\WMI capacities, driver errors via `DeviceDriverHelper` (disabled/not-connected excluded), C:
    free/total via `DriveInfo` .
- Temperature: `MSFT_StorageReliabilityCounter` disk sensor first, `MSAcpi_ThermalZoneTemperature` ACPI zone
    second (tenths of kelvin, labelled not a CPU-core sensor), otherwise "—" with reason; clock is
    `Win32_Processor` reported clock (may be fixed base, labelled as such); TPM via `Win32_Tpm`
    IsEnabled/IsActivated, unreadable = not counted.
- All WMI properties verified against Microsoft Learn 2026-12-19.

- **Overview realtime widgets polish (2026-12-19, pending CI + Windows smoke):** 1 s live timer now stops while
  the Overview tab is hidden (restart + warm-up on return); one logical-thread source everywhere
  (`Environment.ProcessorCount` wins when VM WMI under-reports, physical cores then shown as not exposed
  instead of a contradictory 1/1)
- card values wrap to two lines with font shrink (no more `Parallels Internationa...` truncation), taller
    balanced rows, measured health-deduction lines, light-theme-readable not-counted text; GPU falls back to
    `Win32_VideoController` when the Indicium collector misses a VM/basic adapter, EN/VN driver/reported-memory
    detail.
- New **widget row** (click card/button opens the owning tab, order untouched): **Benchmark/Diagnostics** =
    last `ScanHistoryStore` Diagnostic suite (pass/warn/fail + date, or "Not run yet" - no invented score),
    **YARA** = engine found/version + rule-file count + last recorded matches, **CIS Score** = existing
    `CisBenchmarkHelper` probe/`ComputeScore` (N/A excluded), **Restore/Undo** = restore-point count/latest +
    undoable tweak changes, **Network** = primary adapter IPv4/gateway/link speed + one 800 ms gateway ping,
    **Security Posture** = probed admin/TPM/driver/CIS/YARA summary.
- Widget collection is async with the static refresh (`OverviewHealthHelper.CollectWidgets`, per-section
    isolation, honest N/A); EN/VN labels + beginner hovers (`FeatureDescriptions` OverviewPanel entries).

</details>

<details>
<summary><strong>5. Devices, Drivers, Wi-Fi Backup & Health (`DeviceDriverPanel`)</strong></summary>

- **Device Health (PnP):** Lists Windows PnP devices with an **Errors Only** filter, human-readable Device
  Manager error codes, and `pnputil /scan-devices` .
- **Driver Backup & Install:** Full 3rd-party driver export (`pnputil /export-driver *`), `.inf` folder
  installation, OEM driver removal, and curated official download links for Audio, Wi-Fi, LAN, and GPU drivers.
- **Wi-Fi Profiles & Passwords:** View saved SSIDs (mask/reveal WPA2/WPA3 keys), export XML profiles (`netsh
  wlan export profile key=clear`), and restore profiles on new machines.
- **System Health & Admin Tools:** Disk space, Antivirus (`root\SecurityCenter2`), PnP errors, 7-day unexpected
  shutdowns (`Event ID 41/6008`), Battery status, and one-click launchers (`devmgmt.msc`, `services.msc` ,
  `eventvwr.msc` , `sfc /scannow` , `DISM` , Winsock reset).

</details>

<details>
<summary><strong>6. Report & Dispatch — ISO/IEC 27001 Audit Reporting (`ApplicationConfigPanel`)</strong></summary>

- Sidebar menu **Report & Dispatch** (renamed from Application Config).
- Generates a self-contained, offline **comprehensive standards-based system report** (Batch G
- dark mode, sticky contents, print stylesheet, collapsible tables, table filter, no external JS/CSS) with ISO
    sections first, then technical detail: **0** cover/executive summary (asset ID, collector version,
    timestamp+timezone, posture score with stated methodology, top risks/recommendations, redaction state,
    SHA-256 digest over the canonical payload of all sections, redaction applied before digest) **1** ISO/IEC
    27001:2022 Annex A assessment (Pass/Partial/Fail/Not Assessed - unprobed controls are never fake Pass),
    **2** ISO/IEC 27005-style risk register (asset/threat/vulnerability/likelihood/impact), **3** CIS Benchmark
    per-check detail, **4** asset inventory (hardware, installed software from registry uninstall keys,
    hotfixes, drivers), **5** processes/services/startup/scheduled tasks, **6** network (adapters, listening
    ports with owning PID, firewall, Wi-Fi profile names only - passwords never collected), **7** security
    posture (Defender/AV, BitLocker, Secure Boot/TPM, UAC, accounts, execution control, YARA as §7.4), **8**
    reliability/health, **9** prioritized recommendations roadmap, **10** change diff vs the Batch C snapshot,
    plus **11 COMPUTER HEALTH REPORT (I-X**: general info, executive summary, health score, hardware, battery,
    storage, 30-day error history BSOD/sudden shutdown/WHEA/disk/app crash-hang/faulty devices, security &
    Windows incl. masked license/OEM key, Before (app open) / After (export) health score, free system drive,
    startup enabled, saved tweaks applied, RAM %, conclusion/recommendations
- real collectors only, honest N/A/not counted in VMs, serial partial/redacted per redaction settings, compact
    print CSS tries to fit this section on one printed page), plus a methodology/limitations appendix.
- **Report language follows the app language** (English/Vietnamese fully localized; other app languages use
    documented English fallback stated in the report; Windows/collector evidence values stay verbatim).
- Footer: Prepared by app name + version + date; Design by Nguyen The Phuong - phuong.nguyenxnk@gmail.com -
    Whatsapp/Telegram: 0968677889.
- **Disclaimer printed in every report: mapping/evidence aid only, not ISO certification or a compliance
    claim.** Generation is async with progress in the UI; per-collector timeouts record honest "not
    collected/not exposed + reason" notes instead of blanks.
- Dispatch and silent `/sendreport` are unchanged.
- **Standards mapping used** (verified against published control lists; CIS/NIST are frameworks, not ISO):

| Reference | Used for |
|---|---|
| ISO/IEC 27001:2022 Annex A (93 controls) | §1 assessment rows (A.5.9, A.5.15, A.5.24, A.5.30, A.8.1, A.8.2, A.8.7, A.8.8, A.8.9, A.8.13, A.8.15, A.8.16, A.8.17, A.8.19, A.8.20, A.8.21, A.8.22, A.8.24, A.8.32 + Not Assessed themes) |
| ISO/IEC 27002:2022 | Implementation guidance for the same control set |
| ISO/IEC 27005:2022 (guidance) | §2 risk identification/analysis style (likelihood x impact, not CVSS - no CVE feed) |
| ISO/IEC 20000-1:2018 Clause 8.2 / 8.5 | Asset/configuration management (§4) and change context (§10) |
| NIST CSF 2.0 (GV/ID/PR/DE/RS/RC), SP 800-53 Rev. 5 families | Framework cross-map column only |
| CIS Controls v8 + CIS Windows 11 Benchmark subset (19 checks) | Framework/benchmark cross-map; §3 detail (not the full benchmark) |
- Dispatches reports to **MS Teams**, **Slack**, **Discord**, **Telegram**, and **SMTP Email** via `config.js`
  , with per-channel icon tabs and full-width balanced layout.
- **Per-channel Validate + Test Send:** every channel tab shows a `CONFIGURED` / `INVALID` / `MISSING` badge;
  **Validate (no send)** checks URL/token/address shape without sending (secrets stay masked), **Test Send**
  sends one clearly labeled `[TEST]` message with no audit data and shows the result on that tab.
- **Delivery Log & offline retry queue:** every test/report attempt is logged locally
  (`%APPDATA%\AIO_Tools_ITHelpdesk\delivery-log.json`, no secrets, no report body) and survives restart; a
  failed report send queues with backoff (1/2/4/8 min, max 5 attempts), retries automatically when due while
  the panel is open, and can be retried/cleared manually in the **Delivery Log & Retry** tab.
- Retry re-reads the local HTML artifact.
- **DPAPI secret protection:** on Save, webhook URLs, bot tokens and the SMTP password are encrypted with
  Windows DPAPI (`ProtectedData`, CurrentUser scope) into
  `%APPDATA%\AIO_Tools_ITHelpdesk\protected-secrets.json` and blanked in `config.js` .
- A legacy plaintext `config.js` still loads (with a warning) and migrates on the next Save; **Privacy &
    Secrets > Restore plaintext to config.js** is the explicit rollback.
- Copying `config.js` to another PC/user does not copy secrets.
- See [SECURITY.md](SECURITY.md) .
- **Report redaction:** **Privacy & Secrets** toggles mask IP addresses, usernames, Wi-Fi SSID/passwords and
  device serials (privacy-first defaults: all masked), applied before the SHA-256 digest with the redaction
  state printed in the report; choices persist locally as non-secret settings.
- **Asset & Schedule** tab (classified sub-tabs): **Asset Inventory** with a stable asset ID (SHA-256 of
  hostname+serial, short form `AST-XXXXXX-XXXXXX`
- honestly labelled hostname-only when firmware exposes no usable serial), editable assigned-user/department
    fields stored locally as non-secret JSON in `%APPDATA%\AIO_Tools_ITHelpdesk\asset-profile.json` , collector
    version, timestamp+timezone, and hardware/software/security summary reusing the deduplicated
    Indicium/CIS/health collectors - exportable as companion **JSON/CSV** (async with progress
- Batch B redaction toggles govern serials/usernames/IPs in the export, MAC addresses are included for asset
    matching).
- Installed desktop software is collected in the comprehensive HTML report (§4); the asset summary export does
    not embed the full list and says so.
- **Change Diff** compares a fresh collect against the stored snapshot (`asset-snapshot.json`, raw serial never
    stored - the asset-ID hash detects serial changes) across Identity/Hardware/Software/Security/Network, with
    a baseline message on first run and a redaction-aware diff text export; the HTML report format/digest is
    unchanged (the weekly silent report notes only the change count).
- **Weekly Schedule** registers a Windows Task Scheduler task via `schtasks.exe` (no shell, individually quoted
    arguments, flags verified against Microsoft Learn:
    `/create /sc WEEKLY /d <MON-SUN> /st HH:mm /it /rl HIGHEST /f` , `/query /fo LIST /v` , `/delete /f` )
    running the published exe with `/sendreport` silently - generate + dispatch to every enabled+valid channel
    through the delivery log/retry queue, retry due deliveries, refresh the asset baseline.
- **No password is stored** (`/it`: runs only while you are logged on; off/logged-out weeks are skipped, the PC
    is not woken) and `/rl HIGHEST` is required because the app manifest is `requireAdministrator` (LIMITED
    would stop at a UAC prompt).
- Create/remove ask for strong confirmation showing the exact command; keep the app in a stable folder
    afterwards.
- **Hardware** inventory is grouped into classified tabs (Overview / CPU / RAM / Storage / Graphics & Board /
  Network & Devices / Battery & Power) with per-tab summary, colored PASS/INFO/WARN/FAIL badges, deduplicated
  rows (identical CPUs grouped, partitions keyed by volume ID), consistent GiB units, partition cards with
  Used/Free bars and low-space warnings, disk model/interface (NVMe/SATA/USB/virtual) + firmware/serial, SSD
  temperature/wear/power-on hours when the bus exposes them (honest "not exposed" otherwise), boot time +
  uptime, Save/Copy export without duplicates, and one-click links to Hardware > Diagnostics for speed/SMART
  tests.

</details>

<details>
<summary><strong>7. Classic Helpdesk Utilities</strong></summary>

- **Drive & Browser Cleaner** (Temp, BSOD dumps, Chrome/Edge/Firefox/Brave)
- **Startup Manager** (Registry + Startup folders + Task Manager approval state + Backup/Restore)
- **HOSTS Editor**, **Pinger & Quick DNS Switcher**, **Uninstall Software** (desktop programs + Microsoft
  Store/UWP apps: icon, publisher, installed date, size, version, purpose/type, source, search/sort), **Apps
  Downloader (`feed.json`)**, **Registry Repair**, **File Handle Unlocker**, **Disk Activity Monitor**,
  **Hardware Inspector (Indicium)**, and **Context Menu Integrator**.

</details>

<details>
<summary><strong>8. Real-Time Dashboard & System History (`DashboardPanel`) — Monitoring / Observability</strong></summary>

- **Live Monitor:** Bounded arc-gauge cards (~300 px tall, 4-across wrapping to 2×2 on narrow windows;
  title/value/detail/sparkline each in its own zone so nothing clips) with per-metric accents — CPU violet, RAM
  cyan, Disk amber/orange, Network green — gradient arcs that shift amber ≥75% / red ≥90%, and colored
  60-sample sparklines.
- CPU (`GetSystemTimes`), RAM (`GlobalMemoryStatusEx`), Disk busy % + throughput (`PhysicalDisk` counters,
    degrades to N/A with a logged warning on localized Windows), Network utilization + download/upload rates
    (per-adapter statistics).
- Sampling starts when the tab is shown (warm-up re-baseline + quick second sample, so delta values appear in
    ~0.5 s instead of after a full interval), Pause/Resume + 1/2/5 s refresh apply immediately, errors surface
    in the status line and log, and no sampling runs while the tab is hidden.
- Beginner hover explanations on every gauge and control.
- **Sensor strip (Preview 1.0.3, pending CI + Windows smoke):** under the gauges, GPU name/driver
  (`Win32_VideoController`) and battery charge/wear are probed live; temperature points to the Overview tab
  (disk/ACPI sensor when exposed, otherwise N/A)
- fan speed and GPU utilization/temperature are shown as **N/A with the reason** (no documented interface for a
    .NET Framework 4.8 app without vendor/kernel drivers) — never estimated.
- **Scan History Timeline (R1):** tab 3 lists diagnostic runs, YARA scans, and report generations recorded
  locally in `%APPDATA%\AIO_Tools_ITHelpdesk\scan-history.json` (titles/counts only, capped at 1000,
  URL-redacted), filterable by type and 7/30/90-day/all-time range, with CSV export of the filtered view.
- **System History:** Reliability timeline from `Win32_ReliabilityRecords` merged with Event Log — application
  crashes/hangs, bugchecks (BSOD), unexpected shutdowns (Kernel-Power 41 / EventLog 6008), updates — with
  7/30/90-day range, category filter, and CSV export.

</details>

<details>
<summary><strong>9. YARA Malware & IOC Triage (`YaraScannerPanel`) — Security / Threat Triage</strong></summary>

- **Engine:** Official `yara64.exe` CLI invoked as an external process (no native `libyara` P/Invoke).
- Release ZIPs bundle the pinned engine at `tools\yara64.exe` beside the published exe; the app auto-locates
    it, and a custom path can still be browsed manually.
- The app itself never downloads the engine at runtime.
- Scans use `-N` (no symlink following), `-a` timeout, `-z` size cap, capped threads, and per-argument quoting
    (no shell).
- **Rule Pack:** `rules/*.yar` / `*.yara` with subfolder categories, tick-to-enable, import (never overwrites),
  and syntax validation against an empty probe file (YARA `-C` means *compiled rules*, not validation).
- **Targets:** Suspicious folder/file, Downloads, Temp, Startup folders, or a running process (memory scan by
  PID). Findings show rule, target, **SHA-256** and size.
- **Reporting:** Standalone HTML export, and findings attach automatically as **Section 7.4 (A.8.7 / A.5.24)**
  of the next comprehensive system report, covered by its SHA-256 digest.
- **Quarantine (Batch D item 11):** From Findings, **Quarantine Selected File** (strong confirmation; a match
  is an *indicator, not proof*) moves the file to `%APPDATA%\AIO_Tools_ITHelpdesk\quarantine\` renamed with a
  `.quarantine` suffix plus JSON metadata (original path, SHA-256, rule, time, size).
- SHA-256 is verified before/after the move, existing quarantine items are never overwritten, locked files fail
    honestly with rollback (no force-kill), and files in the Windows folder, Program Files, or the running exe
    itself are refused.
- The **Quarantine** tab lists items with **Restore** (hash-verified, never overwrites) and **Delete
    Permanently** (double confirmation); every action is recorded in a local `quarantine-audit.json` (no
    secrets, no file contents).
- **Versioned rule-pack update (item 12):** **Rule Pack & Weekly Scan** tab imports a pack ZIP or folder
  containing `manifest.json` (`name`, `version` , SHA-256 per rule file) + `.yar` /`.yara` rules.
- All hashes are verified, the manifest must list exactly the rules present, and the rules must compile (probe
    validation) **before** anything in `rules\` is replaced; path traversal (`../`, absolute paths), non-rule
    payloads, and oversize packs (ZIP >50 MB, rule >10 MB, >500 entries, >100 MB total) are rejected.
- The previous rules are backed up under `%APPDATA%\AIO_Tools_ITHelpdesk\rulepack-backups\` (local only, never
    committed) with a **Rollback** button.
- Optional user-entered HTTPS ZIP URL + expected SHA-256 is supported (download is size-capped and
    hash-verified, then the same import path); no URL is built in and nothing auto-downloads.
- **Weekly scheduled scan (item 13):** The same tab registers a Task Scheduler task via `schtasks.exe` (flags
  verified on Microsoft Learn, same pattern as the weekly report:
  `/create /sc WEEKLY /d <MON-SUN> /st HH:mm /it /rl HIGHEST /f` , `/query /fo LIST /v` , `/delete /f` )
  running the published exe with `/yarascan` — a silent recursive scan of Downloads + Startup folders with all
  `rules\` rules and bundled `tools\yara64.exe` , working while the GUI is open.
- Results save as JSON + HTML under `%APPDATA%\AIO_Tools_ITHelpdesk\yara-scans\` (`latest.json` pointer); a
    summary is dispatched via the delivery log/retry queue to enabled channels only when there are matches or
    errors (clean weeks stay local).
- **No password is stored** (`/it` logged-on only; off/logged-out weeks are skipped).

</details>

<details>
<summary><strong>10. Hardware > Diagnostics (`DiagnosticsPanel`) — Core Hardware Diagnostics</strong></summary>

- **Profiles (Preview 1.0.3, pending CI + Windows smoke):** **Quick** (~1 min sweep), **Full** (longer, plus
  GPU inventory + 2D render smoke + peripheral presence), and **Stress** (60 s all-thread CPU + 2 GiB RAM ×3
  passes + 512 MiB disk, behind a thermal/load warning, cancellable).
- Results stay classified PASS/WARN/FAIL/INFO/SKIPPED and every run is recorded to the scan-history timeline.
- **GPU & 2D Render (R1):** GPU name/driver/date/reported AdapterRAM from `Win32_VideoController` (AdapterRAM
  is `uint32` and may under-report above ~4 GiB — the result says so; use Task Manager/dxdiag for exact VRAM),
  plus a bounded offscreen GDI+ **2D render smoke** test that is explicitly **not** a GPU stress/compute test.
- **Peripherals (R1):** keyboard/mouse/audio/printer/camera **presence** from WMI/PnP (`Win32_Keyboard`,
  `Win32_PointingDevice` , `Win32_SoundDevice` , `Win32_Printer` , `Win32_PnPEntity` Camera/Image class) —
  camera/microphone media is never captured — plus guided confirmation: type in the test box, click the mouse
  area, play an 880 Hz tone (`Console.Beep`, default sound device) and record Heard/Not Heard.
- Guided rows are labelled operator-confirmed, not automated measurements.
- **Quick Test:** One sweep across CPU, RAM, disk, network and battery. **CPU & RAM Stress:** Verified SHA-256
  compute load (30/60/120 s, all threads) and pattern-verified RAM allocation test — both bounded and
  cancellable.
- **Disk & SMART:** `MSFT_PhysicalDisk` health, `MSStorageDriver_FailurePredictStatus` SMART prediction, drive
  inventory, plus sequential write/read speed test on a single verified temp file that is always deleted
  afterwards.
- **Network & Battery:** Gateway/internet ICMP latency + jitter, DNS resolution timing, and battery wear % from
  design vs full-charge capacity (`root\WMI` battery classes + `Win32_Battery` , cycle count when exposed).
- All results land in one classified table (Category / Test / Status / Metric / Detail) with CSV export.

</details>

<details>
<summary><strong>11. Alerts, Audit, Software/License & Playbooks (Preview 1.0.3, pending CI + Windows smoke)</strong></summary>

- **Alerts & Audit** (`NotificationAuditPanel` + `AlertCenterHelper` /`AuditChainHelper`): opt-in threshold
  alerts, **default OFF** (disk free, SMART, battery wear, temperature when exposed, Windows Update failures,
  new startup item vs baseline; start/manual/periodic while running, no background service;
  snooze/dismiss/history
- tray balloon opt-in) plus hash-chained append-only audit log (SHA-256 + HMAC, DPAPI local key, verify/export;
    tamper-evident, not non-repudiation).
- **Software & License** (`SoftwareLicensePanel` + `SoftwareLicenseHelper` ): installed-software inventory (CSV
  without keys), Windows activation/partial key, OA3 OEM key masked with explicit reveal (never exported),
  Office info, unused candidates installed >180 days ago (observation only, last-used unknown).
- **Playbooks** (`PlaybooksPanel` + `PlaybookHelper` ): guided disk-full / network / slow-startup /
  update-failed / driver-error flows — restore point first, steps link existing tools, verify + rollback
  guidance, audit-logged.
- **Export PDF (print)** in Report & Dispatch: print-ready HTML + Microsoft Print to PDF guidance, no PDF
  library added.

</details>

<details>
<summary><strong>12. Drivers, Encrypted Wi-Fi, Icon, Hover, Wiki & Cloud Readiness (Preview 1.0.3, pending CI + Windows smoke)</strong></summary>

- **Driver install assistance** (Devices & Drivers, `DriverInstallHelper` + `DeviceDriverPanel` ): per-device
  status/provider/version/**driver date**/INF/signed joined from `Win32_PnPEntity` + `Win32_PnPSignedDriver` ;
  official Intel/AMD/NVIDIA/Realtek pages + Microsoft Update Catalog search by hardware ID; install/rollback
  guidance
- downloaded-installer **Authenticode verification** (`WinVerifyTrust` + signer certificate + SHA-256) with Run
    enabled only when Windows trusts the signature, after re-verification, signature display, explicit
    confirmation, and a restore-point prompt; OEM package removal via quoted
    `pnputil /delete-driver "oem#.inf" /uninstall` (never `/force` ).
- **No drivers are bundled** (size/redistribution licence unverified).
- **Encrypted Wi-Fi export/import** (`WifiEncryptedExportHelper`): passwords only on explicit opt-in, never
  plaintext by default; AES-256-CBC + encrypt-then-MAC HMAC-SHA256 with PBKDF2-HMAC-SHA256 (600,000 iterations,
  format `AIOWIFI1` documented in code) or DPAPI CurrentUser mode (same PC/user only); preview-then-confirm
  import via `netsh wlan add profile ... user=current`
- audit entries contain counts/flags only, never secrets.
- Legacy plaintext XML export remains behind an explicit warning.
- **App icon**: `Optimizer/optimizer.ico` regenerated from the `LogoArt` mask drawing
  (16/20/24/32/40/48/64/128/256 px; reproducible via `scripts/generate-optimizer-ico.py` ); csproj
  `ApplicationIcon` already pointed at this file.
- **Hover text**: detailed What/ON/OFF/Caution tweak hovers now complete (69 each) for
  EN/VN/DE/FR/ES/PT/**IT/NL/ID**; remaining 19 UI languages keep short tips (RTL AR/FA/KU/UR need native
  review, not machine text).
- **Knowledge Wiki**: all 8 entries expanded to ≥1,500 words (EN operational playbook + VN summary) in
  `01_Knowledge_Wiki/` .
- **Cloud readiness** (`CloudReadinessPanel` + `CloudReadinessHelper` , [CLOUD_ROADMAP.md](CLOUD_ROADMAP.md) ,
  `docs/cloud/*.schema.json` ): endpoint settings **disabled by default**, HTTPS-validated, saved locally,
  **never contacted**; fleet/alert/audit payload previews; local signed-script package verifier (hash +
  Authenticode + admin-pinned signer
- manifest `signature` is an honest placeholder, scripts are never executed).
- Server components remain WAITING.

</details>

<details>
<summary><strong>13. Final Review + UI Polish (Preview 1.0.3, pending CI + Windows smoke)</strong></summary>

- **Static audit** of the 1.0.3 changed/new code (csproj includes, catch order, HTML escaping, i18n JSON,
  YAML/PowerShell structure) — findings and verification matrix in `CHECKPOINT.md` §1x; lessons in
  `PROJECT_INSTRUCTIONS.md` Build Issues Log.
- **Navigation:** sidebar now scrolls (mouse wheel + thumb + keyboard ensure-visible; 30+ tabs overflowed the
  window with lower modules unreachable), tabs reordered logically (Overview → Hardening → Security →
  Monitoring → Utilities → Reporting → Options), Cloud tab glyph added, selected bar/glyph carry the
  feature-family accent.
- **Design system:** [docs/DESIGN_SYSTEM.md](docs/DESIGN_SYSTEM.md) — semantic severity tokens
  (`Success/Warning/Danger/Info`, INFO no longer amber), module accents, typography scale (body ≥10 pt), card
  radius/elevation, iconography, micro-animation limits, empty/loading/N/A states, chart styling, light/dark
  rules.
- Safe polish implemented via `Palette` tokens + `PanelUi` ; no unverified rendering hacks.
- EN/VN tab labels completed for Alerts & Audit / Software & License / Playbooks.

</details>

<details>
<summary><strong>14. Utilities — PDF Tools / Screenshot / File Compression (`UtilitiesPanel`, v1.0.3 Preview — pending CI + Windows smoke test)</strong></summary>

- **New Utilities tab** (amber module accent, `ModuleKind.Utilities` ) with one sub-tab per feature; logic
  separated in `PdfToolsHelper` / `ScreenshotHelper` / `ImageCompressionHelper` , beginner EN/VN hovers, async
  + cancellable batch work, originals never overwritten (unique numbered outputs).
- **PDF Tools (dependency-free subset):** PDF info (header version, page-count estimate, `/Encrypt` flag,
  metadata strings; compressed object-stream limits stated), images-to-PDF (one image per A4 page; JPEG
  embedded losslessly as `DCTDecode` , PNG/BMP/GIF/TIFF re-encoded JPEG q90 on white), extract embedded JPEG
  (`DCTDecode`) images byte-for-byte.
- **Library decision:** CI does run `nuget restore` , but PDFsharp is MIT only up to 6.2.4 and AGPL/commercial
    from 6.5.0; pinning the MIT build into this old-style `packages.config` net48 project + embedding/packaging
    its DLL/license is unverified without CI, so
    merge/split/rotate/reorder/password/metadata-edit/PDF-compression stay **WAITING** (WAITING_LIST §1.11)
    instead of being faked.
- **Screenshot / Capture:** full screen (all monitors), foreground window, region pick on a dimmed overlay with
  live pixel dimensions (Esc/Enter), optional delay; annotate
  pen/arrow/rectangle/text/highlighter/pixelate-blur (mosaic destroys pixels under it — for hiding secrets)
  with 20-step undo
- clipboard copy, save PNG/JPG (no overwrite), local history thumbnails (newest 30, app-data only), opt-in
    configurable global hotkey (default OFF, `RegisterHotKey` ; conflict reported, never forced).
- **File Compression:** batch JPG/PNG/BMP/GIF/TIFF queue with preview thumbnails, three explained levels (Light
  q92 keep size / Balanced q80 max 2560 px / Strong q62 max 1600 px), before/after + saved % per file,
  output-folder choice, no overwrite.
- WebP is honestly unsupported (no `System.Drawing` codec on .NET Framework 4.8); PDF compression is WAITING
    with the PDF-library decision (workaround in UI: extract → compress → images-to-PDF).

</details>

<details>
<summary><strong>Toggle Catalog (General tab, incl. former Windows Features sections)</strong></summary>

General and Windows Features are combined into one **General** tab (2026-12-19): all former Windows Features
sections and both toggle catalogs live inside General as classified sections, other tab order unchanged.

Structured toggles with live Windows state: each entry carries id, category, type, requires_admin,
requires_restart, requires_explorer_restart, risk_level and supported_os. ON means the feature is enabled.

State is read from real Windows registry/policy/WMI/firewall/power settings on every refresh — never from saved
app settings — and re-read after every change; the UI shows one switch + ON/OFF only, with managed-by-policy /
unsupported / unknown detail in the hover tip and a disabled switch when the item cannot be changed here (Guide
button = status-only).

Legacy toggles show saved app settings, not live state, and are labelled as such. Defender real-time
protection, exclusions, Windows Sandbox, Hyper-V, WSL, metered connection and Startup Apps are
status/guidance-only: the app never force-installs optional features or silently disables Defender.

</details>

## 🛡️ Safety, Undo & Honesty Rules

- **Real state, never cached claims.** Catalog toggles read registry/policy/WMI/firewall/power
state from Windows on every open/refresh and re-read after every change. Managed-by-policy,
unsupported-edition and restart-needed cases are shown in the hover tip with a disabled switch
instead of claiming success. Legacy toggles are labelled as saved-settings state.
- **Undo paths.** Every catalog/legacy toggle change is recorded (Restore & Undo); Global Restore
Defaults previews first and asks twice; CIS items restore individually; Execution Control keeps
the original ProgId (`Optimizer_OriginalProgId`) so blocks can be removed cleanly; HOSTS edits
back up before overwrite; YARA quarantine is hash-verified and restorable; rule-pack import
backs up the previous rules with a Rollback button.
- **Restore points.** Risky applies (CIS, Playbooks, driver install) prompt to create a verified
System Restore Point first. Creation is verified against the list afterwards — a point skipped
by Windows' 24-hour rule is reported honestly, not as success.
- **Confirmations where it matters.** Uninstall, Secure Erase (typed confirmation), free-space
wipe, Recycle Bin, process kill, scheduled-task create/remove and driver-package removal all
confirm first, showing exactly what will happen. Destructive defaults are OFF (alerts, global
screenshot hotkey, cloud endpoint, Public IP lookup is button-only).
- **Secrets stay local.** Dispatch secrets are DPAPI-encrypted (CurrentUser); logs and the
delivery log never contain passwords, tokens, webhook URLs or report bodies; Wi-Fi passwords
are never collected into reports; encrypted Wi-Fi export is opt-in (AES-256 + HMAC, PBKDF2
600k iterations, or DPAPI). See [SECURITY.md](SECURITY.md) .
- **Honest partials.** CIS covers the 19 controls this app probes, not the full Benchmark;
PDF merge/split/password work is WAITING on a verified library decision; fan speed and GPU
utilization are N/A (no documented .NET Framework 4.8 interface); cloud is not deployed;
the HTML report is a mapping/evidence aid, not ISO certification.

## 📋 Report & Dispatch

The **Report & Dispatch** tab generates a self-contained, offline HTML system report
(**theo ngôn ngữ ứng dụng (Anh/Việt đầy đủ, ngôn ngữ khác dùng tiếng Anh dự phòng)**, regardless of app
language; dark mode, sticky contents, print stylesheet,
collapsible tables, table filter, no external JS/CSS):

| § | Section |
|---|---|
| 0 | Cover / executive summary — asset ID, collector version, timestamp+timezone, posture score with stated methodology, top risks, redaction state, SHA-256 digest (redaction applied before digest) |
| 1 | ISO/IEC 27001:2022 Annex A assessment — Pass/Partial/Fail/**Not Assessed** (unprobed controls are never fake Pass) |
| 2 | ISO/IEC 27005-style risk register (likelihood × impact, no CVSS claim) |
| 3 | CIS Benchmark per-check expected-vs-actual detail |
| 4 | Asset inventory — hardware, installed software, hotfixes, drivers |
| 5 | Processes / services / startup / scheduled tasks |
| 6 | Network — adapters, listening ports with owning PID, firewall, Wi-Fi names only |
| 7 | Security posture — Defender/AV, BitLocker, Secure Boot/TPM, UAC, accounts, execution control, YARA (§7.4) |
| 8 | Reliability / health |
| 9 | Prioritized recommendations roadmap |
| 10 | Change diff vs the stored asset snapshot |
| A | Methodology & limitations appendix (standards mapping: 27001/27002/27005, 20000-1, NIST CSF 2.0 / SP 800-53 and CIS v8 labelled as frameworks) |

**Dispatch:** MS Teams, Slack, Discord, Telegram and SMTP via `config.js` , each with a
`CONFIGURED / INVALID / MISSING` badge, **Validate (no send)** and a labelled `[TEST]` send.
Every attempt lands in a local delivery log; failures queue with backoff (1/2/4/8 min, max 5)
and retry while the panel is open or on the next silent run. Redaction toggles (IPs, usernames,
Wi-Fi, serials — privacy-first defaults) apply before the digest. **Asset & Schedule** adds a
stable asset ID, JSON/CSV companion export, change diff, and a weekly Task Scheduler report
(`/sendreport`, logged-on only, no stored password). **Export PDF (print)** produces print-ready
HTML for Microsoft Print to PDF — no PDF library is bundled.

## 🔎 YARA Bundle

- **Engine:** official `yara64.exe` CLI as an external process (no native `libyara` P/Invoke).
Release ZIPs bundle the pinned engine at `tools\yara64.exe` beside the exe; the app
auto-locates it, a custom path can be browsed manually, and the app **never downloads the
engine at runtime**. The YARA binary is **not committed to git** — CI downloads the pinned
official asset from `tools/yara-release.json` , verifies its SHA-256, checks
`yara64.exe --version` , and validates `rules/helpdesk_template.yar` before zipping.
- **Rules:** `rules/*.yar` / `*.yara` with subfolder categories, tick-to-enable, import that
never overwrites, and syntax validation against an empty probe file.
- **Scans:** folder/file, Downloads, Temp, Startup folders, or a running process by PID;
`-N` (no symlink following), timeout, size cap, capped threads, per-argument quoting (no shell).
Findings show rule, target, SHA-256 and size; incomplete scans are never reported CLEAN.
- **Quarantine / rule packs / weekly scan:** hash-verified quarantine with restore/delete,
manifest-verified rule-pack import with backup + rollback, and an optional weekly scheduled
scan (`/yarascan`) that only dispatches a summary when there are matches or errors.

## ⌨️ Command-Line & Silent Automation

Examples use the published exe name; the MSBuild output name is `Optimizer.exe` (same switches).

```powershell
# Launch with Advanced / Windows Server tweaks unlocked
AIO_Helpdesk_Tools_1.0.3.exe /unsafe

# Run an unattended JSON configuration template (fresh workstation imaging)
AIO_Helpdesk_Tools_1.0.3.exe /config=templates\template-windows11.json

# Reset tool configuration
AIO_Helpdesk_Tools_1.0.3.exe /repair

# Silent weekly report (Asset & Schedule task; no UI, works while GUI is open)
# Exit codes: 0 sent, 3 some channels failed (queued), 2 no valid channel, 1 generation failed
AIO_Helpdesk_Tools_1.0.3.exe /sendreport

# Silent weekly YARA scan (Downloads + Startup; no UI)
# Exit codes: 0 no matches, 4 matches found, 3 dispatch failed (queued), 1 could not run
AIO_Helpdesk_Tools_1.0.3.exe /yarascan

# Disable a tab by key, e.g. Uninstall Software (/disable=uwp is a legacy alias)
AIO_Helpdesk_Tools_1.0.3.exe /disable=uninstall
```

Full JSON schema and switch list: [AUTOMATION.md](AUTOMATION.md) .

## 🔨 Build, CI & Packaging

### Local Windows build (MSBuild)

```powershell
nuget restore .\Optimizer.sln -NonInteractive
msbuild .\Optimizer.sln /t:Rebuild /m /p:Configuration=Release '/p:Platform=Any CPU' /verbosity:minimal
# Output: bin\release\Optimizer.exe and bin\release\Optimizer.exe.config
```

### Automated CI (GitHub Actions)

| Workflow | Trigger | Result |
|---|---|---|
| [.github/workflows/build.yml](.github/workflows/build.yml) | Every push / PR to `main` | Builds `Release \| Any CPU` on `windows-latest`, packages a **build-stamped** ZIP and uploads it as an Actions artifact |
| [.github/workflows/ci.yaml](.github/workflows/ci.yaml) | Manual, with a version tag (`1.0.3` or `v1.0.3`, must match `version.txt`) | Publishes the **clean-named** ZIP as the GitHub Release asset |
| [.github/workflows/signpath.yaml](.github/workflows/signpath.yaml) | Manual | TEST-signs with a self-signed, **untrusted** certificate for pipeline testing only |

### Packaging naming (owner rule)

| Artifact | Name |
|---|---|
| Published exe (inside ZIP, always clean) | `AIO_Helpdesk_Tools_<Version>.exe` |
| Published config (must follow the exe name) | `AIO_Helpdesk_Tools_<Version>.exe.config` |
| CI / preview ZIP + artifact (build-stamped, UTC + run number) | `AIO_Helpdesk_Tools_<Version>_b<YYYYMMDD.HHmm>.<run>.zip` |
| GitHub Release ZIP (clean, stable download name) | `AIO_Helpdesk_Tools_<Version>.zip` |

- The `.exe.config` name must follow the exe name or .NET Framework will not load it
(Microsoft Learn: the application configuration file is `<executable name>.exe.config`
in the same folder). `SHA256SUMS.txt` lists the published names inside the ZIP.
- Build-stamped example: `AIO_Helpdesk_Tools_1.0.3_b20261219.0016.42.zip` = v1.0.3 built
2026-12-19 00:16 UTC, Actions run 42 — repeated downloads never collide and sort chronologically.
- `version.txt` (`X.Y.Z`) is the single source of truth; packaging **fails** if a release tag
and `version.txt` differ. `scripts/package-release.ps1` stages everything and refuses unsafe
package directories.
- **Rename scope (deliberate):** only published/user-facing names changed. The internal
namespace, folder, `Optimizer.csproj` / `Optimizer.sln` , assembly name, embedded-resource
names, `ProgramData\Optimizer` settings folder, single-instance mutex,
`OptimizerBlocked_` / `Optimizer_OriginalProgId` registry values and the
`%APPDATA%\AIO_Helpdesk\logs` fallback are kept so existing settings, logs and blocks keep
working. The autostart Run value migrated to `AIO_Helpdesk_Tools` (legacy value removed).
Upstream `hellzerg/optimizer` attribution and GPL history are preserved.
- **Upgrading:** scheduled tasks registered by an older exe (`Optimizer.exe`, then
`AIO_Helpdesk_<Version>.exe` ) point at the old name/path — re-create the weekly report/YARA
tasks from the renamed exe after upgrading.

## 🏷️ Commit Naming Convention

After each change, before pushing, the agent gives the owner a ready-to-copy commit name:

```text
Preview_<Version>_<Short change or error name>
```

- `<Version>` is the current Preview version (currently `1.0.3` ; last owner-confirmed
baseline `1.0.2` ) — do not invent a further bump.
- Examples: `Preview_1.0.3_Combine General Windows Features fix menu overlap` ,
`Preview_1.0.3_Rename AIO_Helpdesk_Tools Uninstall Software list` ,
`Preview_1.0.2_Fix YARA template unreferenced string` .
- One commit = one logical change; several unrelated changes get one name each.
- Stage explicit paths only — **never `git add .` **; local `_backup_*/` folders are never
committed or pushed.

## 💾 Backup Policy — Global Rule (owner-approved 2026-12-19)

**Git is the primary history.** Local `_backup_*/` folders are a short-term safety net for
risky batches only — not a substitute for commits, and never committed or pushed to GitHub
(`.gitignore` covers `_backup_*/` ).

**Create ONE backup BEFORE a batch when it is risky:** code/UI/layout redesign, version
bump, packaging/release changes, revert/restore, or any multi-file change that is hard to
undo from `git diff` alone. One backup per batch — not per file, per agent, or per retry.
Also create a verified milestone backup after the owner confirms a completed version.

**No backup for:** routine edits, documentation/wiki updates, lesson confirmations, plan
approvals, passing tests, handoffs, or a small isolated fix fully covered by `git diff` .

**Naming & contents:** `_backup_Pre_<version>_<batch>_<YYYY-MM-DD>/` (milestones:
`_backup_v<version>_<YYYY-MM-DD>/` ). Exclude `01_OriginalSourceCode/` ,
`02_ProjectDocuments/` , `00_Project_MGMT/` , `config.js` secrets, existing backups, `.git/` ,
`bin/` , `obj/` , and package output. Verify entry count, `version.txt` , and exclusions
before starting the batch; an unverified backup does not count.

**Retention — keep only the 5 latest backups.** Prune older ones only after a newer
verified backup exists, the exact prune list has been shown to the owner, and the owner
confirms. Never prune the last owner-confirmed baseline backup until a newer
owner-confirmed baseline replaces it (that protected baseline may temporarily make the
total 5 + 1). Never delete backups silently or as a side effect of another task.

## 🔒 Overview Protected — Global Rule (owner-approved 2026-12-19)

Overview is complete. **Do not touch code affecting Overview without explicit owner
confirmation** — including `OverviewPanel`, Overview helpers, its navigation/deep links,
shared helpers it depends on, and layout/theme changes that alter its rendering. If another
batch needs such a change, stop and ask the owner first; keep shared helpers Overview
depends on even when removing duplicate UI elsewhere.

## 📋 Version Diff Maintenance — Global Rule (owner-approved 2026-12-19)

Maintain `VERSION_DIFF_1.0.3_vs_1.0.2.md` in **every batch** that changes user-visible
behaviour, packaging, safety, or known limitations: Added / Changed / Removed / Fixed /
Security / Known partials, with source batch and proof status. The final GitHub Release
changelog is generated from this diff after CI green + Windows smoke + owner confirmation;
never mark an item confirmed without evidence.

## 📝 GitHub Release Changelog Format (owner-approved)

Owner-approved 2026-12-19 for **all future** ready-to-copy GitHub Release changelogs
(in addition to updating [CHANGELOG.md](CHANGELOG.md) ). Keep this structure and order;
update the version, baseline, badges, and status honestly for each release:

1. **Centered header** — `<div align="center">` , app title, then version
(e.g. `### Preview \` 1.0.3\``) and a one-line summary.
2. **Shields badges** (`style=for-the-badge`) — status, baseline, Windows, .NET Framework.
3. **Preview warning** — `> [!WARNING]` callout while Preview / CI / Windows smoke /
owner confirmation is pending; remove or replace it only when those gates pass.
4. **✨ Highlights** — icon table (`| | Feature | Description |`), one row per headline change.
5. **➕ Added** — grouped under themed sub-headings (e.g. Security & Compliance,
Monitoring & Diagnostics, Hardening & Utilities, Reporting).
6. **🔄 Changed**, then **🐛 Fixed** — user-visible changes and root-cause fixes.
7. **🔒 Security & Safety** — `> [!IMPORTANT]` callout plus safety/secret-handling notes.
8. **⚠️ Known Issues / Partial Features** — honest table (`| Area | Status |`);
never present a partial or not-deployed feature as complete.
9. **📦 Installation** — numbered steps (extract ZIP fully, keep exe + `.exe.config` +
`tools/` + `rules/` together, verify `SHA256SUMS.txt` , run as administrator / UAC,
log location) and requirements line.
10. **Centered contact footer** — `<div align="center">` with
**Design by Nguyen The Phuong**, phuong.nguyenxnk@gmail.com · WhatsApp/Telegram: 0968677889.

## 📚 Documentation Index

| Document | Purpose |
|---|---|
| [PROJECT_INSTRUCTIONS.md](PROJECT_INSTRUCTIONS.md) | Working rules for all agents, incl. **Build Issues Log & Prevention Rules** and the pre-push checklist — read before coding |
| [CHECKPOINT.md](CHECKPOINT.md) | Session checkpoint: completed batches, verification evidence, pending gates |
| [CHANGELOG.md](CHANGELOG.md) | Version history (v1.0.3 = Unreleased / Preview, in progress) |
| [RELEASE_NOTES_1.0.3_DRAFT.md](RELEASE_NOTES_1.0.3_DRAFT.md) | **DRAFT** GitHub Release notes for v1.0.3 — publish only after CI + smoke + owner confirmation |
| [ROADMAP.md](ROADMAP.md) | Product roadmap & progress tracker |
| [WAITING_LIST.md](WAITING_LIST.md) | Owner-filtered waiting list: remainders only, DONE/PARTIAL marked honestly |
| [AUTOMATION.md](AUTOMATION.md) | Silent deployment JSON templates & CLI switches |
| [SECURITY.md](SECURITY.md) | Security policy, secret handling, responsible disclosure |
| [CLOUD_ROADMAP.md](CLOUD_ROADMAP.md) | Cloud readiness plan (not deployed) + payload schemas in `docs/cloud/` |
| [docs/DESIGN_SYSTEM.md](docs/DESIGN_SYSTEM.md) | Design tokens, typography, cards, severity colors, light/dark rules |
| [01_Knowledge_Wiki/README.md](01_Knowledge_Wiki/README.md) | Knowledge Wiki: 8 operational entries (EN playbook + VN summary) |
| [FAQ.md](FAQ.md) | Frequently asked questions and safety notes |
| [CONFS.md](CONFS.md) · [FEED.md](FEED.md) · [IMAGES.md](IMAGES.md) · [LEGACY.md](LEGACY.md) | Config/feed/images/legacy notes inherited from upstream |
| [LICENSE](LICENSE) | GPL-3.0 license text |

## 🗺️ Roadmap & Waiting List

**Now (Preview 1.0.3):** owner commit/push → CI green → Windows 10/11 smoke from the packaged
ZIP (UAC first; 27 tabs; General combined; Apps & Startup + Hardware + Network
(Toolbox/Monitor/Hosts) subtabs; menu/buttons not clipped at
100/150/200% DPI, light+dark; `logs\startup-trace.log` has no `FAILED` lines) → owner
confirmation → publish the GitHub Release from the draft notes.

**Waiting / partial (honest list — see [WAITING_LIST.md](WAITING_LIST.md) and [ROADMAP.md](ROADMAP.md) ):**

- ☁️ **Cloud server** — not deployed; only local readiness previews and schemas exist.
- 📄 **PDF merge/split/rotate/password/compression** — waiting on a verified PDF-library
decision (licence + packaging), not faked.
- 🖊️ **Trusted code signing** — releases are unsigned; SignPath test certificate is untrusted.
- 🌍 **Detailed hover catalogs** for the remaining 19 UI languages (native review, esp. RTL).
- 🖼️ **Current-UI screenshots** — after the Windows smoke test.
- 🔐 Deeper CIS coverage beyond the 19 probed controls; AD/GPO helpdesk utilities (roadmap P4).

## 🩺 Troubleshooting

If the app does not start, a panel is missing, or a feature fails, check the run logs first —
every session is logged for exactly this purpose:

- **Location:** `logs` folder **next to the exe** (`<exe folder>\logs\`); if not writable
(e.g. Program Files), automatic fallback to `%APPDATA%\AIO_Helpdesk\logs` .
Logging never blocks startup. Fast access: **Options → Troubleshooting → Open logs folder**;
**Copy diagnostics** there copies version/build/Windows/language/theme/log-folder details
(no passwords, tokens or settings values) for a support report.
- **Files:** `app.log` (session events, panel opens, actions, errors),
`startup-trace.log` (step-by-step startup milestones incl. each panel init),
`crash.log` (fatal errors with stack traces). Each log caps at 5 MB with 3 archives.
- **One broken panel cannot kill startup:** each panel initializes in isolation (`SafeInit`);
a failure is logged and named in the trace (`MainForm ctor: <name> FAILED`) and the rest of
the app still opens.
- **What to send support:** the three log files (or the tail of `startup-trace.log` +
`crash.log` for a startup failure). Logs never contain passwords, tokens, webhook URLs or
report bodies (secret-looking values are redacted), but they do contain error details and
file paths — review before sharing publicly.

<details>
<summary><strong>Common first-run issues</strong></summary>

| Symptom | Likely cause / fix |
|---|---|
| SmartScreen warning | Unsigned ZIP — verify `SHA256SUMS.txt`, then *More info → Run anyway* only from this repo's Releases |
| No window after launch | Check the system tray (overflow arrow); if still nothing, end `AIO_Helpdesk_Tools` in Task Manager → Details and relaunch; then read `logs\startup-trace.log` |
| YARA engine not found | Extract the whole ZIP so `tools\yara64.exe` + `rules\` sit beside the exe, or browse to the engine in YARA Scanner → Rules & Engine |
| YARA status is amber/grey | Amber = scan incomplete/errored (not safe to conclude — fix and rescan); grey = not scanned yet. Green ✓ No match appears only after a completed scan and is not a guarantee of safety |
| Overview section shows Reading/failed | Sections load independently; check `<exe folder>\logs\app.log` for `overview EnsureReady` (size/root/control count/scroll) and the failing section name, then press Refresh |
| Toolbar buttons wrap to a second row | Expected at high DPI / long VN labels: toolbars are auto-height and wrap instead of clipping button text |
| Toggle switch disabled | The item is managed by policy, unsupported on this edition, or status-only — hover the row for the reason |
| Weekly task stopped after upgrade | Re-create it from the renamed exe (old tasks point at the old exe name/path) |
| Settings seem reset | Settings live in `ProgramData\Optimizer\` (legacy folder kept on purpose) — check that folder still exists |

</details>

## 🙏 Upstream Attribution & License

Built on [hellzerg/optimizer](https://github.com/hellzerg/optimizer) (GPL-3.0), extended for IT
Helpdesk / Desktop Support / SysAdmin workflows. Upstream attribution and license history are
preserved; see [LICENSE](LICENSE) . Bundled YARA is © its authors under its own license
(`LICENSES/YARA-COPYING.txt` in the release ZIP).

---

## 🇻🇳 Tóm tắt tiếng Việt

**AIO Tools IT Helpdesk** là bộ công cụ Windows tất-cả-trong-một cho kỹ thuật viên IT Helpdesk:
tăng cường bảo mật (hardening), chẩn đoán mạng, kiểm soát thực thi script/LOLBin, quét YARA,
báo cáo kiểm toán ISO/IEC 27001 và gửi báo cáo qua Teams/Slack/Discord/Telegram/Email.

> [!IMPORTANT]
> **Phiên bản 1.0.3 hiện là Preview — chưa phát hành** (bản ổn định gần nhất được chủ dự án xác
> nhận là **1.0.2**). Bản Preview đã gộp tab **General + Windows Features thành một tab General**
> (tổng **29 tab**: Startup đã gộp vào Apps & Startup, Chẩn đoán phần cứng đã gộp vào tab Phần cứng), đổi tên file phát hành thành **`AIO_Helpdesk_Tools_<Version>.exe`**, thay tab
> UWP cũ bằng **Uninstall Software / Gỡ cài đặt phần mềm** (danh sách chương trình desktop +
> Microsoft Store/UWP kiểu Windows: biểu tượng, tên, nhà phát hành, ngày cài, dung lượng, phiên
> bản, mục đích/loại, nguồn), và sửa lỗi menu/header che nút bấm. Vẫn còn chờ **CI xanh + kiểm
> thử thực tế trên Windows 10/11 + chủ dự án xác nhận** trước khi phát hành.

**Điểm chính:**

- **Trạng thái thật:** mỗi công tắc (toggle) chỉ gồm một switch + ON/OFF, đọc trực tiếp từ
Windows khi mở/làm mới — không dùng giá trị app đã lưu. Chi tiết nằm ở tooltip khi rê chuột;
mục không đổi được sẽ bị vô hiệu hóa kèm lý do.
- **Không có tính năng giả:** Cloud **chưa triển khai** (không máy chủ, không gọi mạng); quét
YARA chưa hoàn tất không bao giờ báo CLEAN; Secure Erase chỉ cấp **biên bản (Record)** tự
phát hành, không phải chứng chỉ; báo cáo HTML **chỉ tiếng Anh**; file ZIP phát hành **chưa ký
số** (chứng chỉ SignPath chỉ để thử nghiệm, không đáng tin cậy).
- **An toàn & hoàn tác:** lịch sử hoàn tác tweak, khôi phục mặc định toàn cục, điểm khôi phục hệ
thống được xác minh, xác nhận rõ ràng trước mọi thao tác phá hủy, bí mật được mã hóa DPAPI.
- **Cài đặt:** tải ZIP từ GitHub Releases, giải nén toàn bộ vào thư mục cố định, chạy
`AIO_Helpdesk_Tools_<Version>.exe` và chấp nhận UAC (quyền Administrator). Nhật ký chạy nằm ở
`<thư mục exe>\logs\` (dự phòng `%APPDATA%\AIO_Helpdesk\logs` ).
- **Đóng gói:** exe/config trong ZIP luôn giữ tên sạch `AIO_Helpdesk_Tools_<Version>.exe(.config)` ;
ZIP CI/preview có dấu thời gian build `..._b<YYYYMMDD.HHmm>.<run>.zip` ; ZIP Release giữ tên
sạch. Tên nội bộ (`Optimizer.csproj`, namespace, thư mục settings cũ) được giữ nguyên có chủ
đích để không mất cài đặt/log cũ; ghi công upstream `hellzerg/optimizer` (GPL-3.0) được giữ.
- **Quy ước commit:** `Preview_<Version>_<Mô tả ngắn>` ; chỉ stage đường dẫn cụ thể, không bao
giờ `git add .` ; thư mục `_backup_*/` chỉ lưu local, không commit/push.
