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
  <img src="https://img.shields.io/badge/Version-1.0.3%20Preview-orange?style=for-the-badge" alt="Version 1.0.3 Preview">
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011%20%7C%20Server-0078D6?style=for-the-badge" alt="Windows 10, 11 and Server">
  <img src="https://img.shields.io/badge/.NET%20Framework-4.8-purple?style=for-the-badge" alt=".NET Framework 4.8">
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-GPL--3.0-green?style=for-the-badge" alt="License: GPL-3.0"></a>
</p>

<p align="center">
  <a href="#-highlights">Highlights</a> ·
  <a href="#-install--run">Install</a> ·
  <a href="#-25-workspaces">Workspaces</a> ·
  <a href="#-safety-by-design">Safety</a> ·
  <a href="#-reports-yara--automation">Reports &amp; YARA</a> ·
  <a href="#-known-limitations">Limitations</a> ·
  <a href="#-documentation">Docs</a> ·
  <a href="#-tóm-tắt-tiếng-việt">Tiếng Việt</a>
</p>

> [!IMPORTANT]
> **1.0.3 is currently a Preview.** The last owner-confirmed baseline is **1.0.2**.
> Publish 1.0.3 as a final release only after CI is green on the pushed commit,
> the packaged ZIP passes a Windows smoke test, and the owner confirms that exact build.
> See [VERSION_DIFF_1.0.3_vs_1.0.2.md](VERSION_DIFF_1.0.3_vs_1.0.2.md) for the maintained difference list.

---

## ✨ Highlights

| | Capability | What it gives you |
|---|---|---|
| 🩺 | **Overview health** | Health score with stated methodology, live CPU/RAM/disk/battery/driver cards, charts and shortcuts into the owning workspace. Missing sensors are shown as unavailable, never invented. |
| 🎛️ | **Real-state toggles** | General and Advanced hardening switches are read from Windows on open/refresh. One switch, visible ON/OFF, beginner hover explanation, disabled state with a reason when policy or edition prevents a change. |
| 🛡️ | **CIS + Execution Control** | CIS Benchmark with Windows 11 (default) and Windows 10 scoring profiles, expected-vs-actual detail and per-item restore. Script-extension and LOLBin blocking with live status and clean unblock data. |
| 🔎 | **YARA triage** | Bundled, hash-verified YARA engine; folder/file/Downloads/Temp/Startup/process scans; honest grey/amber/green/red verdicts; rule packs with validation, enable/disable and rollback; manual quarantine only. |
| 🌐 | **Network & hardware** | Toolbox, Monitor and Hosts in one Network workspace; hardware inventory/diagnostics, devices/drivers, Wi-Fi, LAN scan, traceroute, DNS and port checks. |
| ↩️ | **History & Recovery** | System/scan history, tweak undo, Global Restore Defaults preview, and restore-point creation with preflight diagnostics and new-sequence verification. |
| 📋 | **Audit reporting** | Offline HTML report in the app language, Computer Health Report, ISO/IEC 27001 mapping aid, risk register, asset/change diff, redaction, SHA-256 digest and dispatch to Teams, Slack, Discord, Telegram or SMTP. |
| 🧰 | **Helpdesk utilities** | Apps & Startup, Cleaner, File Handles, Registry, Integrator, Software & License, guided Playbooks, screenshot/PDF/image utilities. |
| 🌍 | **Languages** | English by default; Vietnamese and Simplified Chinese full UI; 28 language files at key parity, with documented English fallback for code-built panels in other languages. |

<p align="center">
  <img src="docs/assets/logo.png" alt="AIO Tools IT Helpdesk logo" width="96">
</p>

## 🚀 Install & Run

### Requirements

- Windows 10 or 11, 64-bit recommended; Windows Server is supported for the advanced/server features.
- .NET Framework 4.8.
- Administrator rights — expect a UAC prompt on launch.

### Release ZIP

1. Download `AIO_Helpdesk_Tools_<Version>.zip` from GitHub Releases. CI/preview ZIPs include a build stamp.
2. Extract the **whole ZIP** to a stable folder, for example `C:\Tools\AIO_Helpdesk_Tools\`.
3. Keep the executable, its `.exe.config`, `tools\` and `rules\` together. Do not run from inside the ZIP.
4. Verify `SHA256SUMS.txt`, then run `AIO_Helpdesk_Tools_<Version>.exe` and approve UAC.
5. Pick the UI language on first launch; English is pre-selected.

> [!WARNING]
> Release ZIPs are currently **unsigned**, so SmartScreen may warn on first run.
> Verify the SHA-256 sums and use *More info → Run anyway* only for a download obtained
> from this repository's Releases page. A SignPath test-signed build, when present, uses an
> untrusted test certificate and is not a trusted signature.

### Package contents

| Path | Purpose |
|---|---|
| `AIO_Helpdesk_Tools_<Version>.exe` | Application |
| `AIO_Helpdesk_Tools_<Version>.exe.config` | .NET configuration; its name must follow the executable |
| `tools/yara64.exe` | Pinned YARA engine, verified during packaging |
| `rules/` | Bundled YARA rules, including the Windows baseline |
| `config.example.js` | Example report-dispatch configuration |
| `SHA256SUMS.txt` | SHA-256 values for packaged files |
| `LICENSES/YARA-COPYING.txt` | YARA license |

Logs are written to `<exe folder>\logs\`, with `%APPDATA%\AIO_Helpdesk\logs` as fallback.
Use **Options → Troubleshooting → Open logs folder** for `app.log`, `startup-trace.log` and `crash.log`.

## 🧭 25 Workspaces

The interface is organized into **25 workspaces**. Related tools are grouped with subtabs instead of
spreading every function across the sidebar.

| Area | Workspaces |
|---|---|
| **Home & recovery** | Overview · History & Recovery |
| **Hardening & policy** | General · Advanced · Execution Control · CIS Benchmark · Browser & Account Security |
| **Security triage** | YARA Scanner · Secure Erase |
| **Network & devices** | Network (Toolbox \| Monitor \| Hosts) · Folder Activity · Hardware (Inventory \| Diagnostics) · Devices & Drivers |
| **Everyday helpdesk** | Apps · Apps & Startup · Cleaner · File Handles · Registry · Integrator · Software & License · Playbooks · Utilities |
| **Reporting & configuration** | Reports, Alerts & Audit · Cloud Readiness · Options |

### What changed in the 1.0.3 Preview

- Dashboard/History and Restore/Undo were merged into **History & Recovery**; the duplicate
  real-time dashboard UI was removed while shared Overview helpers were preserved.
- Report/Dispatch and Alerts/Audit were merged into **Reports, Alerts & Audit**.
- CIS Benchmark gained Windows 11 and Windows 10 scoring profiles.
- License Commands became a curated, copy-only command library with detailed explanations.
- YARA gained an async sidecar service, baseline rules, clearer scan cards and safer rule packs.
- Restore Point creation gained preflight diagnostics and honest success verification.
- The owner-redesigned UI and design standard were adopted across the project.
- English, Vietnamese and Simplified Chinese UI coverage was completed for code-built panels.

The complete, maintained list is in
[VERSION_DIFF_1.0.3_vs_1.0.2.md](VERSION_DIFF_1.0.3_vs_1.0.2.md).

## 🛡️ Safety by Design

- **Real state first.** Toggle and posture values are read from Windows, not from the app's last saved value.
- **Undo where possible.** Toggle changes are recorded; CIS items can be restored individually;
  HOSTS edits are backed up; YARA quarantine and rule-pack changes are reversible.
- **Confirm destructive work.** Uninstall, secure erase, free-space wipe, process kill,
  scheduled-task changes and driver removal require explicit confirmation.
- **No fake success.** Incomplete YARA scans are never reported clean; a restore point skipped by
  Windows' 24-hour rule is not reported as created; unavailable sensors stay unavailable.
- **Secrets stay local.** Dispatch secrets and the optional license-key vault use DPAPI.
  Logs redact secret-looking values and never contain report bodies, passwords or tokens.
- **Honest partials.** Cloud is not deployed, CIS is a probed subset, Secure Erase implements
  NIST SP 800-88 Clear, and the HTML report is an evidence/mapping aid — not ISO certification.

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
AIO_Helpdesk_Tools_1.0.3.exe /unsafe

# Apply a JSON configuration template
AIO_Helpdesk_Tools_1.0.3.exe /config=templates\template-windows11.json

# Silent report / YARA scan
AIO_Helpdesk_Tools_1.0.3.exe /sendreport
AIO_Helpdesk_Tools_1.0.3.exe /yarascan
```

See [AUTOMATION.md](AUTOMATION.md) for switches, schemas and exit codes.

## 🔨 Build & Packaging

```powershell
nuget restore .\Optimizer.sln -NonInteractive
msbuild .\Optimizer.sln /t:Rebuild /m /p:Configuration=Release '/p:Platform=Any CPU' /verbosity:minimal
```

| Artifact | Name |
|---|---|
| Published executable | `AIO_Helpdesk_Tools_<Version>.exe` |
| Published configuration | `AIO_Helpdesk_Tools_<Version>.exe.config` |
| CI/preview ZIP | `AIO_Helpdesk_Tools_<Version>_b<YYYYMMDD.HHmm>.<run>.zip` |
| GitHub Release ZIP | `AIO_Helpdesk_Tools_<Version>.zip` |

`version.txt` is the version source of truth. Internal legacy identifiers such as the
`Optimizer` project/namespace and settings folder are retained deliberately so existing
settings, logs and execution-control blocks continue to work; they are not the product name.

## ⚠️ Known Limitations

| Area | Current limit |
|---|---|
| Release status | 1.0.3 remains Preview until CI, packaged-ZIP Windows smoke and owner confirmation pass |
| Code signing | Release ZIPs are unsigned; trusted signing is still planned |
| CIS | 19 probed controls, not the complete CIS Benchmark |
| Secure Erase | NIST SP 800-88 Clear only; Purge/Destroy are guidance |
| PDF | Dependency-free subset; merge/split/password work is not faked |
| Cloud | Readiness previews and schemas only — no server, fleet, RBAC or remote control |
| License keys | Full key only when OA3 firmware exposes it; installed keys are partial by design |
| Screenshots | Current-UI screenshots will be added after the packaged build is confirmed; old `images/` files are historical and are not presented as the current UI |

## 🗺️ Roadmap

Near-term work is deliberately conservative: finish and prove 1.0.3, trusted signing,
headless audit JSON, incident ticket bundles, read-only AD/Entra/GPO/NTP diagnostics,
infrastructure checks, role lock and review-only policy export. Fleet aggregation and any
central hub remain separate, later work — this executable is not being turned into an
RMM/EDR agent.

See [ROADMAP.md](ROADMAP.md) and [WAITING_LIST.md](WAITING_LIST.md).

## 📚 Documentation

| Document | Purpose |
|---|---|
| [PROJECT_INSTRUCTIONS.md](PROJECT_INSTRUCTIONS.md) | Agent working rules, build-issue log and pre-push checklist |
| [docs/PROJECT_GOVERNANCE.md](docs/PROJECT_GOVERNANCE.md) | Owner-approved commit, backup, Overview-protection, version-diff and release-changelog rules |
| [CHECKPOINT.md](CHECKPOINT.md) | Batch history, verification evidence and pending gates |
| [CHANGELOG.md](CHANGELOG.md) | Version history |
| [VERSION_DIFF_1.0.3_vs_1.0.2.md](VERSION_DIFF_1.0.3_vs_1.0.2.md) | Maintained 1.0.3 difference list for the final changelog |
| [ROADMAP.md](ROADMAP.md) · [WAITING_LIST.md](WAITING_LIST.md) | Planned work and honest partial/waiting items |
| [AUTOMATION.md](AUTOMATION.md) | CLI switches and silent JSON automation |
| [SECURITY.md](SECURITY.md) | Security and secret-handling policy |
| [docs/DESIGN_SYSTEM.md](docs/DESIGN_SYSTEM.md) | UI tokens, typography, cards and layout rules |
| [docs/YARA_BEST_PRACTICE.md](docs/YARA_BEST_PRACTICE.md) | YARA architecture, rules and smoke checks |
| [CLOUD_ROADMAP.md](CLOUD_ROADMAP.md) | Cloud readiness plan; not deployed |
| [FAQ.md](FAQ.md) | Frequently asked questions |

## 🙏 Attribution & License

AIO Tools IT Helpdesk is built on
[hellzerg/optimizer](https://github.com/hellzerg/optimizer) and extended for IT Helpdesk,
Desktop Support and SysAdmin workflows. Upstream attribution and GPL history are preserved.
See [LICENSE](LICENSE). Bundled YARA remains under its own license.

---

## 🇻🇳 Tóm tắt tiếng Việt

**AIO Tools IT Helpdesk** là bộ công cụ Windows cho kỹ thuật viên IT Helpdesk, Desktop Support
và SysAdmin: chẩn đoán máy, tăng cường bảo mật, kiểm soát thực thi, quét YARA, khôi phục/hoàn tác,
xử lý sự cố theo playbook và xuất báo cáo kiểm toán.

- Giao diện hiện có **25 workspace**, Overview là trang chính.
- Trạng thái toggle được đọc từ Windows thật; thao tác nguy hiểm có cảnh báo, xác nhận và đường hoàn tác khi có thể.
- CIS Benchmark có hồ sơ chấm Windows 11 mặc định và Windows 10.
- License Commands chỉ copy lệnh để người dùng tự dán vào CMD/PowerShell; ứng dụng không tự chạy lệnh bản quyền.
- Báo cáo HTML theo ngôn ngữ ứng dụng; tiếng Anh và tiếng Việt đầy đủ.
- Cloud **chưa triển khai**; không có điều khiển từ xa, RMM hay EDR.
- **1.0.3 vẫn là Preview** cho đến khi CI xanh, bản ZIP đóng gói được kiểm thử trên Windows
  và chủ dự án xác nhận đúng bản đó. Bản ổn định gần nhất được xác nhận là **1.0.2**.

<div align="center">

**Design by Nguyen The Phuong**  
phuong.nguyenxnk@gmail.com · WhatsApp/Telegram: 0968677889

</div>
