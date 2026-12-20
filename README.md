<p align="center">
  <img src="docs/assets/banner.png" alt="AIO Tools IT Helpdesk — Diagnose, Harden, Recover, Report" width="100%">
</p>

<h1 align="center">AIO Tools IT Helpdesk</h1>

<p align="center">
  <strong>One Windows toolkit for endpoint diagnosis, hardening, recovery and audit reporting.</strong><br>
  Built for IT Helpdesk, Desktop Support and SysAdmin work on real machines — with real state,
  clear warnings and an undo path wherever the platform allows one.
</p>

<p align="center">
  <a href="https://github.com/peternguyenxnk/AIO_Tools_ITHelpdesk/actions"><img src="https://img.shields.io/badge/CI-GitHub%20Actions-blue?style=for-the-badge" alt="CI: GitHub Actions"></a>
  <img src="https://img.shields.io/badge/Version-1.0.2%20Preview-orange?style=for-the-badge" alt="Version 1.0.2 Preview">
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011%20%7C%20Server-0078D6?style=for-the-badge" alt="Windows 10, 11 and Server">
  <img src="https://img.shields.io/badge/.NET%20Framework-4.8-purple?style=for-the-badge" alt=".NET Framework 4.8">
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-GPL--3.0-green?style=for-the-badge" alt="License: GPL-3.0"></a>
</p>

<p align="center">
  <a href="#-highlights">Highlights</a> ·
  <a href="#-install--run">Install</a> ·
  <a href="#-25-workspaces">Workspaces</a> ·
  <a href="#-feature-table">Features</a> ·
  <a href="#-safety-by-design">Safety</a> ·
  <a href="#-known-limitations">Limitations</a> ·
  <a href="#-documentation">Docs</a> ·
  <a href="#-tóm-tắt-tiếng-việt">Tiếng Việt</a>
</p>

> [!NOTE]
> **Version 1.0.2 Preview** adds expanded PDF tools, stronger Secure Erase,
> Winget, printer/Windows Update troubleshooters, BSOD analysis, BitLocker
> status and a Quick Report. The release package is
> `AIO_Helpdesk_Tools_1.0.2.zip`, with `AIO_Helpdesk_Tools_1.0.2.exe` inside. See
> [RELEASE_NOTES_1.0.2.md](RELEASE_NOTES_1.0.2.md) and
> [FEATURES_1.0.2.md](FEATURES_1.0.2.md).

---

## ✨ Highlights

| | Capability | What it gives you |
|---|---|---|
| 🩺 | **Overview health** | Health score with stated methodology, live CPU/RAM/disk/battery/driver cards, charts and shortcuts into the owning workspace. Missing sensors are shown as N/A, never invented. |
| 🎛️ | **Real-state toggles** | General and Advanced hardening switches are read from Windows on open/refresh. One switch, visible ON/OFF, beginner hover explanation, disabled state with a reason when policy or edition prevents a change. |
| 🛡️ | **CIS + Execution Control** | CIS Benchmark with Windows 11 (default) and Windows 10 scoring profiles, expected-vs-actual detail and per-item restore. Script-extension and LOLBin blocking with live status and clean unblock data. |
| 🔎 | **YARA triage** | Bundled, hash-verified YARA engine; folder/file/Downloads/Temp/Startup/process scans; honest grey/amber/green/red verdicts; rule packs with validation, enable/disable and rollback; manual quarantine only. |
| 🌐 | **Network & hardware** | Toolbox, Monitor and Hosts in one Network workspace; hardware inventory/diagnostics, devices/drivers, Wi-Fi, LAN scan, traceroute, DNS and port checks. |
| ↩️ | **History & Recovery** | System/scan history, tweak undo, Global Restore Defaults, and restore-point creation with preflight diagnostics and new-sequence verification. |
| 📋 | **Audit reporting** | Offline HTML report in the app language, Computer Health Report, ISO/IEC 27001 mapping aid, risk register, asset/change diff, redaction, SHA-256 digest and dispatch to Teams, Slack, Discord, Telegram or SMTP. |
| 🧰 | **Helpdesk utilities** | Apps & Startup, Cleaner, File Handles, Registry, Integrator, Software & License, 13 guided Playbooks, screenshot/PDF/image utilities. |
| 🌍 | **Languages** | English by default; Vietnamese and Simplified Chinese full UI; other languages use documented English fallback for code-built panels. |

<p align="center">
  <img src="docs/assets/logo.png" alt="AIO Tools IT Helpdesk logo" width="96">
</p>

## 🚀 Install & Run

### Requirements

- Windows 10 or 11, 64-bit recommended; Windows Server is supported for the advanced/server features.
- .NET Framework 4.8.
- Administrator rights — expect a UAC prompt on launch.

### Release ZIP

1. Download `AIO_Helpdesk_Tools_1.0.2.zip` from GitHub Releases.
2. Extract the whole ZIP to a stable folder, for example `C:\Tools\AIO_Helpdesk_Tools\`. Do not run from inside the ZIP.
3. Keep `AIO_Helpdesk_Tools_1.0.2.exe`, `AIO_Helpdesk_Tools_1.0.2.exe.config`, the PDF library DLLs beside the executable, `tools\` and `rules\` together.
4. Verify `SHA256SUMS.txt`, then run `AIO_Helpdesk_Tools_1.0.2.exe` and approve the UAC prompt.
5. Pick the UI language on first launch; English is pre-selected.

Logs are written to `<exe folder>\logs\`, with `%APPDATA%\AIO_Helpdesk\logs` as fallback.

> [!WARNING]
> Release ZIPs are currently **unsigned**, so SmartScreen may warn on first run.
> Verify the SHA-256 sums and use *More info → Run anyway* only for a download obtained
> from this repository's Releases page.

### Package contents

| Path | Purpose |
|---|---|
| `AIO_Helpdesk_Tools_1.0.2.exe` | Application |
| `AIO_Helpdesk_Tools_1.0.2.exe.config` | .NET configuration; its name must follow the executable |
| `tools/yara64.exe` | Pinned YARA engine, verified during packaging |
| `rules/` | Bundled YARA rules, including the Windows baseline |
| `config.example.js` | Example report-dispatch configuration |
| `SHA256SUMS.txt` | SHA-256 values for packaged files |
| `PdfSharp*.dll` and dependency DLLs | PDF library (PDFsharp-GDI 6.2.4, MIT) beside the executable |
| `LICENSES/YARA-COPYING.txt` | YARA license |
| `LICENSES/PDFSHARP-MIT.txt` | PDFsharp license |

Use **Options → Troubleshooting → Open logs folder** for `app.log`, `startup-trace.log` and `crash.log`.

## 🧭 10 Groups

The sidebar shows **10 groups** in this order: Overview, Security,
Apps, Utilities & Files, Network, Hardware & Diagnostics,
Devices & Driver, History & Recovery, Reports and Options, followed
by About last (in-app README: feature tree, architecture, admin intro
and support links). Existing workspaces
live unchanged as sub-tabs inside their group; no feature was removed.
Advanced appears inside Security only with `/unsafe`. Every group has
one About tab first (leftmost) that is never auto-opened; the functional
tab is the landing tab. Option A tabs wrap to a second row with full
labels instead of ellipsis.

| Group | Sub-tabs |
|---|---|
| **Overview** | Rich health dashboard: score with deductions, identity, live load, charts, recent activity and shortcuts |
| **Security** | General · Advanced (`/unsafe`) · Execution/App Install Control · CIS · Browser & Account · YARA · Playbooks |
| **Apps** | Download/Winget · Installed & Startup · Microsoft 365 · Software & License · Portable Apps (official links only) |
| **Utilities & Files** | Cleanup · File Unlock · Secure Erase (warning strip) · PDF basic · File Compressor · Copy Queue · ISO · Hex · USB history · Screenshot · Hash · File Recovery/Search · Registry · Integrator |
| **Network** | Toolbox · Monitor · Hosts · Wi-Fi Analyzer |
| **Hardware & Diagnostics** | Inventory · Diagnostics (incl. Useful Commands and Error Catalog) · Disk Health · Folder Activity |
| **Devices & Driver** | Devices/drivers · Printer |
| **History & Recovery** | System & Scan History · Restore & Undo |
| **Reports** | Reports & Dispatch · Alerts & Audit · Monitoring · Cloud Readiness |
| **Options** | Application settings |
| **About** | Feature tree, architecture, safety, requirements, administrator and support information |

## 📋 Feature Table

| Workspace | Feature | Description | Status / Safety |
|---|---|---|---|
| Overview | Health score and live machine summary | Health score with stated methodology, live CPU/RAM/disk/battery/driver cards, charts, Windows Update and device OK/problem summary, shortcuts into the owning workspace | Available; missing sensors shown as N/A, never invented |
| General | Windows tweaks and Toggle Catalog | Privacy, performance/gaming, Explorer/UI, security, Windows Update and system toggles, including desktop-watermark hide | Available; state read from real Windows, one switch with ON/OFF, undo recorded; watermark hide is cosmetic only |
| Advanced | Advanced and Windows Server tweaks | Deeper policy/service options for experienced administrators | Hidden by default; shown only with `/unsafe`, confirm before applying |
| Execution Control | Script, interpreter and LOLBin blocking | Block script extensions and living-off-the-land binaries with live status and an inspector for block data | Available; wrong blocks can break admin scripts, unblock path provided |
| CIS Benchmark | CIS scoring profiles | 31 probed controls (30 on Windows 10 profile) scored with Windows 11 (default) or Windows 10 profile, expected-vs-actual detail, blind-tick risk notes, per-item apply and restore | Partial; probed subset, not the complete CIS Benchmark |
| History & Recovery | History, undo and restore points | System and scan history, tweak undo, Global Restore Defaults, restore-point creation with preflight diagnostics | Available; restore success only on a verified new sequence number |
| Browser & Account Security | Browser, account and BitLocker posture | Read-only Chrome/Edge/Firefox extension audit, local account/administrator review, password and lockout policy, MFA guidance, BitLocker status (protection state, encryption %, protector types) | Available read-only; cloud MFA and Hello/PIN cannot be verified locally; recovery key value is never shown by default, logged or exported |
| YARA Scanner | YARA triage | File, folder, Downloads, Temp, Startup and process scans; bundled hash-verified engine and baseline rules; rule packs with digest check, compile validation, enable/disable and rollback; manual quarantine; scheduled scans | Available; green No match only after a completed scan and never a guarantee of safety; matches never auto-delete |
| Secure Erase | NIST SP 800-88 Clear, guided Purge, Destroy records | File/folder overwrite (ADS, sparse/compressed/EFS, locked files, long paths) and non-system free-space wipe with typed confirmation, optional full read-back verification and hash-chained records; guided BitLocker crypto-erase Purge for eligible secondary drives; Destroy decision guidance, checklist and attested records | Clear implemented; Purge is a guided, attested flow behind `/unsafe` with hard blocks — the app executes no destructive purge commands; Destroy is a physical/vendor process |
| Network | Toolbox, Monitor and Hosts | Adapters, connections, listening ports, ARP, DNS cache/lookup, Wi-Fi analysis, LAN scan, traceroute, port check, ping, DNS switcher, Wake-on-LAN, HOSTS editor with backup | Available; resets and HOSTS edits confirm first |
| Folder Activity | Disk and folder activity | Disk activity and usage view for finding busy or growing locations | Available read-only |
| Hardware | Inventory and Diagnostics | Hardware inventory, partition and SMART data where exposed, Quick/Full/Stress diagnostic profiles, GPU/peripheral information | Available; GPU/sensor values are N/A where Windows exposes no documented interface |
| Devices & Drivers | Devices, drivers and Wi-Fi | PnP device health, driver backup/install/remove assistance with Authenticode check, Wi-Fi profile export/import including encrypted export | Available; removal confirms first, no bundled vendor drivers |
| Apps | App downloader and Winget | Curated application install links and actions, plus Winget search, upgrade list and confirmed install/upgrade with exact package IDs and standard-list import/export | Available; network required, verify publisher before installing; Winget is never auto-installed |
| Apps & Startup | Installed apps, uninstall and startup | Windows-style installed-app list from registry/AppX data, uninstall, startup entries enable/disable | Available; uninstall confirms first |
| Cleaner | Category cleanup | Analyze before cleaning, per-category selection with guidance and live selected count | Available; review selection before deleting |
| File Handles | Locking-process finder | Find which process locks a file and release the handle | Available; forcing unlock can corrupt open files |
| Registry | Registry repair | Targeted registry fixes for common Windows component problems | Available; restore point advised |
| Integrator | Explorer integration | Context-menu integration such as Take Ownership and Open CMD here | Available; reversible |
| Software & License | License status and License Commands | Windows/Office license status, software inventory, 24 curated copy-only command cards with validated Product Key/KMS host/port/last-5 substitution | Available copy-only; commands are never auto-run; Office `ospp.vbs` commands apply to supported volume-licensed Office, not every Microsoft 365 install |
| Playbooks | 13 guided playbooks, troubleshooters, BSOD analysis | Step-by-step help for common incidents, starting with read-only checks, then confirmed changes with restore point, verification and rollback notes; printer and Windows Update troubleshooters; BSOD minidump list with bugcheck explanation | Available; guidance, not silent auto-fix; no crash root cause is claimed |
| Reports, Alerts & Audit | Reports, Quick Report, diagnostics, snapshots, dispatch, alerts and audit | Offline HTML report in the app language with Computer Health Report, ISO/IEC 27001 mapping aid, risk register, asset inventory, change diff, redaction, SHA-256 digest, dispatch to Teams/Slack/Discord/Telegram/SMTP, threshold alerts, hash-chained audit log, scheduled reports; one-page Quick Report; redacted diagnostic bundle; before/after snapshots with diff | Available; mapping aid, not ISO certification; secrets protected with DPAPI |
| Cloud Readiness | Cloud readiness checks | Local readiness settings, payload schemas and signed-script verification | Not deployed; no server, fleet management, RBAC, remote control or script push |
| Utilities & Files | Cleanup, File Unlock, Secure Erase, PDF basic, File Compressor, Copy Queue, ISO, Hex, USB history, screenshot, hash, recovery, file search; Ctrl+K palette | PDF merge/extract/split/delete/rotate/reorder/metadata only (compress PDF via File Compressor); File Compressor with estimate, ZIP/TAR/TAR.GZIP, limited-parallel batches and verified outputs; SHA-256/SHA-1/MD5 hashing and duplicate finder; Ctrl+K deep links | Available; no OCR, no visual PDF editor/password/stamps/annotations; duplicates are never auto-deleted; Portable Apps (in Apps) is official links only, nothing bundled/downloaded |
| Options | Application settings | Language, light/dark theme and accent, app settings, logs folder access | Available; English default, Vietnamese and Simplified Chinese full UI, other languages use documented English fallback for code-built panels |

## 🛡️ Safety by Design

- **Real state first.** Toggle and posture values are read from Windows, not from the app's last saved value.
- **Undo where possible.** Toggle changes are recorded; CIS items can be restored individually;
  HOSTS edits are backed up; YARA quarantine and rule-pack changes are reversible.
- **Confirm destructive work.** Uninstall, secure erase, free-space wipe, process kill,
  scheduled-task changes and driver removal require explicit confirmation.
- **No fake success.** Incomplete YARA scans are never reported clean; a restore point skipped by
  Windows' 24-hour rule is not reported as created; unavailable sensors stay N/A.
- **Secrets stay local.** Dispatch secrets and the optional license-key vault use DPAPI.
  Logs redact secret-looking values and never contain report bodies, passwords or tokens.
- **Honest partials.** Cloud is not deployed, CIS is a probed subset, Secure Erase implements NIST SP 800-88 Clear with guided Purge and Destroy
  records, and the HTML report is an evidence/mapping aid — not ISO certification.

See [SECURITY.md](SECURITY.md) for secret handling and disclosure guidance.

## 📋 Reports, YARA & Automation

### Reports, Alerts & Audit

- **Reports & Dispatch:** offline HTML report, Computer Health Report, asset inventory,
  change diff, redaction, digest, delivery queue/log and channel validation/test send.
- **Alerts & Audit:** opt-in threshold alerts and a tamper-evident, hash-chained audit log.
- Report language follows the app: English and Vietnamese are complete; other languages use
  the documented English fallback for report text.

### YARA

- The engine runs as an external `yara64.exe` process; the app does not download it at runtime.
- Packaging verifies the pinned engine and compile-probes every packaged rule.
- A match never auto-deletes or auto-quarantines a file.
- Green **No match** appears only after a completed scan and is not a guarantee of safety.

Details: [docs/YARA_BEST_PRACTICE.md](docs/YARA_BEST_PRACTICE.md).

### Silent automation

```powershell
# Advanced / Windows Server features
AIO_Helpdesk_Tools_1.0.2.exe /unsafe

# Apply a JSON configuration template
AIO_Helpdesk_Tools_1.0.2.exe /config=templates\template-windows11.json

# Silent report / YARA scan
AIO_Helpdesk_Tools_1.0.2.exe /sendreport
AIO_Helpdesk_Tools_1.0.2.exe /yarascan
```

See [AUTOMATION.md](AUTOMATION.md) for switches, schemas and exit codes.

## 🔨 Build & Packaging

```powershell
nuget restore .\AIO_Tools_Helpdesk.sln -NonInteractive
msbuild .\AIO_Tools_Helpdesk.sln /t:Rebuild /m /p:Configuration=Release '/p:Platform=Any CPU' /verbosity:minimal
```

| Artifact | Name |
|---|---|
| Published executable | `AIO_Helpdesk_Tools_1.0.2.exe` |
| Published configuration | `AIO_Helpdesk_Tools_1.0.2.exe.config` |
| CI ZIP | `AIO_Helpdesk_Tools_1.0.2_b<YYYYMMDD.HHmm>.<run>.zip` |
| GitHub Release ZIP | `AIO_Helpdesk_Tools_1.0.2.zip` |

`version.txt` is the version source of truth and contains `1.0.2`. Internal legacy
identifiers such as the `Optimizer` project/namespace and settings folder are retained
deliberately so settings, logs and execution-control blocks continue to work; they are
not the product name.

## ⚠️ Known Limitations

| Area | Current limit |
|---|---|
| Code signing | Release ZIPs are unsigned, so SmartScreen may warn on first run; verify `SHA256SUMS.txt` |
| CIS Benchmark | 31-control probed subset (30 on Windows 10 profile) with Windows 11/Windows 10 profiles; not the complete CIS Benchmark |
| Secure Erase | Clear implemented; Purge is guided/attested only (no destructive commands executed by the app); Destroy is a physical/vendor process |
| PDF Tools | No OCR and no true in-place text editing; highlight is area-based; strong compression depends on embedded JPEG images |
| GPU and sensors | Honest N/A where Windows exposes no documented interface |
| Cloud | Readiness and design only; no cloud server, fleet management, RBAC, remote control or script push |
| License keys | Full key only when OA3 firmware exposes it; installed keys are partial by design |
| Office `ospp.vbs` commands | Supported volume-licensed Office only, not every Microsoft 365 installation |
| Desktop watermark | Hiding the watermark is cosmetic only and does not activate Windows |
| Languages | English default; Vietnamese and Simplified Chinese full UI; other languages use documented English fallback for code-built panels and report text |
| YARA | A completed No match scan is not a guarantee that a computer is safe |

## 📚 Documentation

| Document | Purpose |
|---|---|
| [RELEASE_NOTES_1.0.2.md](RELEASE_NOTES_1.0.2.md) | Release notes for version 1.0.2 Preview |
| [FEATURES_1.0.2.md](FEATURES_1.0.2.md) | Full feature table for version 1.0.2 Preview |
| [RELEASE_NOTES_1.0.1.md](RELEASE_NOTES_1.0.1.md) | Release notes for version 1.0.1 |
| [FEATURES_1.0.1.md](FEATURES_1.0.1.md) | Full feature table for version 1.0.1 |
| [CHANGELOG.md](CHANGELOG.md) | Version history |
| [AUTOMATION.md](AUTOMATION.md) | CLI switches and silent JSON automation |
| [SECURITY.md](SECURITY.md) | Security and secret-handling policy |
| [docs/DESIGN_SYSTEM.md](docs/DESIGN_SYSTEM.md) | UI tokens, typography, cards and layout rules |
| [docs/YARA_BEST_PRACTICE.md](docs/YARA_BEST_PRACTICE.md) | YARA architecture, rules and smoke checks |
| [FAQ.md](FAQ.md) | Frequently asked questions |

## 🤝 Working Agreement

- Present a plan first and implement only after the project owner confirms it.
- Production must match the approved frontend sample; a real screenshot is
  the evidence, and green CI alone does not prove the interface matches.
- Do not change the current font or interface style unless the owner asks
  for a specific change; fix grouping, menu order, overlap and clipping
  under the existing rules.
- Verify one screen at a time against the approved sample before moving to
  the next group, and merge or release only after the owner approves real
  screenshots.

## 🙏 Attribution & License

AIO Tools IT Helpdesk is built on
[hellzerg/optimizer](https://github.com/hellzerg/optimizer) and extended for IT Helpdesk,
Desktop Support and SysAdmin workflows. Upstream attribution and GPL history are preserved.
See [LICENSE](LICENSE). Bundled YARA remains under its own license.

---

## 🇻🇳 Tóm tắt tiếng Việt

**AIO Tools IT Helpdesk 1.0.2 Preview** là bộ công cụ Windows cho kỹ thuật viên IT Helpdesk, Desktop Support
và SysAdmin: chẩn đoán máy, tăng cường bảo mật, kiểm soát thực thi, quét YARA, khôi phục/hoàn tác,
xử lý sự cố theo playbook và xuất báo cáo kiểm toán.

- Giao diện có **25 workspace** (24 hiển thị mặc định, Advanced chỉ hiện với `/unsafe`), Overview là trang chính.
- Trạng thái toggle được đọc từ Windows thật; thao tác nguy hiểm có cảnh báo, xác nhận và đường hoàn tác khi có thể.
- CIS Benchmark có hồ sơ chấm Windows 11 mặc định và Windows 10; đây là tập con 31 control (30 ở hồ sơ Windows 10) đã kiểm chứng, không phải toàn bộ CIS.
- License Commands chỉ copy lệnh để người dùng tự dán vào CMD/PowerShell; ứng dụng không tự chạy lệnh bản quyền.
- Báo cáo HTML theo ngôn ngữ ứng dụng; tiếng Anh và tiếng Việt đầy đủ, ngôn ngữ khác dùng tiếng Anh dự phòng đã ghi rõ.
- Cloud **chưa triển khai**; không có điều khiển từ xa, RMM hay EDR.
- Gói phát hành: `AIO_Helpdesk_Tools_1.0.2.zip`, chạy `AIO_Helpdesk_Tools_1.0.2.exe` với quyền Administrator.

<div align="center">

**Design by Nguyen The Phuong**  
phuong.nguyenxnk@gmail.com · WhatsApp/Telegram: 0968677889

</div>
