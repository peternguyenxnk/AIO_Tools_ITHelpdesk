<div align="center">

# 🛠️ AIO Tools IT Helpdesk

### Version `1.0.1`

![Release](https://img.shields.io/badge/release-1.0.1-2ea44f?style=for-the-badge)
![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011%20%7C%20Server-0078D4?style=for-the-badge)
![.NET](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?style=for-the-badge)

**One portable toolkit for IT helpdesk diagnosis, hardening, security triage, recovery, and reporting.**

</div>

---

Welcome to **AIO Tools IT Helpdesk 1.0.1**, the first release of this toolkit in
this repository. It brings endpoint diagnosis, Windows hardening, execution
control, CIS scoring, YARA triage, network and hardware tools, guided playbooks,
recovery and audit reporting into one administrator application with **25
workspaces** (24 visible by default, plus Advanced with `/unsafe`). English is
the default language, with Vietnamese and Simplified Chinese full UI coverage.

Safety is built in: toggle state is read from real Windows, destructive work
asks for confirmation, undo paths are recorded where the platform allows them,
partial capabilities are labelled honestly, and a YARA No match result is shown
only after a completed scan.

## ✨ Highlights

| | Feature | Description |
|---|---|---|
| 🩺 | **Overview** | Health score, live system cards and charts, Windows Update and device status |
| 🎛️ | **Real-state toggles** | One switch with ON/OFF, state read from Windows, undo recorded |
| 🛡️ | **CIS + Execution Control** | Windows 11/Windows 10 CIS profiles and script/LOLBin blocking |
| 🔎 | **YARA triage** | Bundled verified engine, honest verdicts, rule packs, manual quarantine |
| ↩️ | **History & Recovery** | History, tweak undo, restore points with preflight diagnostics |
| 📋 | **Reports, Alerts & Audit** | Computer Health Report, dispatch, alerts and hash-chained audit log |
| 🧭 | **13 Playbooks** | Guided incident steps starting with read-only checks |
| 🌍 | **Languages** | English default, Vietnamese and Simplified Chinese full UI |

## 📋 Feature Table

| Workspace | Feature | Description | Status / Safety |
|---|---|---|---|
| Overview | Health score and live machine summary | Health score with stated methodology, live CPU/RAM/disk/battery/driver cards, charts, Windows Update and device OK/problem summary, shortcuts into the owning workspace | Available; missing sensors shown as N/A, never invented |
| General | Windows tweaks and Toggle Catalog | Privacy, performance/gaming, Explorer/UI, security, Windows Update and system toggles, including desktop-watermark hide | Available; state read from real Windows, one switch with ON/OFF, undo recorded; watermark hide is cosmetic only |
| Advanced | Advanced and Windows Server tweaks | Deeper policy/service options for experienced administrators | Hidden by default; shown only with `/unsafe`, confirm before applying |
| Execution Control | Script, interpreter and LOLBin blocking | Block script extensions and living-off-the-land binaries with live status and an inspector for block data | Available; wrong blocks can break admin scripts, unblock path provided |
| CIS Benchmark | CIS scoring profiles | 19 probed controls scored with Windows 11 (default) or Windows 10 profile, expected-vs-actual detail, blind-tick risk notes, per-item apply and restore | Partial; probed subset, not the complete CIS Benchmark |
| History & Recovery | History, undo and restore points | System and scan history, tweak undo, Global Restore Defaults, restore-point creation with preflight diagnostics | Available; restore success only on a verified new sequence number |
| Browser & Account Security | Browser and account posture | Read-only Chrome/Edge/Firefox extension audit, local account/administrator review, password and lockout policy, MFA guidance | Available read-only; cloud MFA and Hello/PIN cannot be verified locally |
| YARA Scanner | YARA triage | File, folder, Downloads, Temp, Startup and process scans; bundled hash-verified engine and baseline rules; rule packs with digest check, compile validation, enable/disable and rollback; manual quarantine; scheduled scans | Available; green No match only after a completed scan and never a guarantee of safety; matches never auto-delete |
| Secure Erase | NIST SP 800-88 Clear | File/folder overwrite and non-system free-space wipe with typed confirmation and completion certificates | Partial; Clear only, Purge/Destroy are guidance only |
| Network | Toolbox, Monitor and Hosts | Adapters, connections, listening ports, ARP, DNS cache/lookup, Wi-Fi analysis, LAN scan, traceroute, port check, ping, DNS switcher, Wake-on-LAN, HOSTS editor with backup | Available; resets and HOSTS edits confirm first |
| Folder Activity | Disk and folder activity | Disk activity and usage view for finding busy or growing locations | Available read-only |
| Hardware | Inventory and Diagnostics | Hardware inventory, partition and SMART data where exposed, Quick/Full/Stress diagnostic profiles, GPU/peripheral information | Available; GPU/sensor values are N/A where Windows exposes no documented interface |
| Devices & Drivers | Devices, drivers and Wi-Fi | PnP device health, driver backup/install/remove assistance with Authenticode check, Wi-Fi profile export/import including encrypted export | Available; removal confirms first, no bundled vendor drivers |
| Apps | App downloader | Curated application install links and actions | Available; network required, verify publisher before installing |
| Apps & Startup | Installed apps, uninstall and startup | Windows-style installed-app list from registry/AppX data, uninstall, startup entries enable/disable | Available; uninstall confirms first |
| Cleaner | Category cleanup | Analyze before cleaning, per-category selection with guidance and live selected count | Available; review selection before deleting |
| File Handles | Locking-process finder | Find which process locks a file and release the handle | Available; forcing unlock can corrupt open files |
| Registry | Registry repair | Targeted registry fixes for common Windows component problems | Available; restore point advised |
| Integrator | Explorer integration | Context-menu integration such as Take Ownership and Open CMD here | Available; reversible |
| Software & License | License status and License Commands | Windows/Office license status, software inventory, 24 curated copy-only command cards with validated Product Key/KMS host/port/last-5 substitution | Available copy-only; commands are never auto-run; Office `ospp.vbs` commands apply to supported volume-licensed Office, not every Microsoft 365 install |
| Playbooks | 13 guided playbooks | Step-by-step help for common incidents, starting with read-only checks, then confirmed changes with restore point, verification and rollback notes | Available; guidance, not silent auto-fix |
| Reports, Alerts & Audit | Reports, dispatch, alerts and audit | Offline HTML report in the app language with Computer Health Report, ISO/IEC 27001 mapping aid, risk register, asset inventory, change diff, redaction, SHA-256 digest, dispatch to Teams/Slack/Discord/Telegram/SMTP, threshold alerts, hash-chained audit log, scheduled reports | Available; mapping aid, not ISO certification; secrets protected with DPAPI |
| Cloud Readiness | Cloud readiness checks | Local readiness settings, payload schemas and signed-script verification | Not deployed; no server, fleet management, RBAC, remote control or script push |
| Utilities | Screenshot, PDF and image tools | Screenshot with annotation, dependency-free PDF subset, batch image compression | Partial PDF subset; merge/split/password work is not faked |
| Options | Application settings | Language, light/dark theme and accent, app settings, logs folder access | Available; English default, Vietnamese and Simplified Chinese full UI, other languages use documented English fallback for code-built panels |

## 💻 Requirements

- Windows 10 or 11, 64-bit recommended; Windows Server is supported for the advanced/server features.
- .NET Framework 4.8.
- Administrator rights — expect a UAC prompt on launch.

## 📦 Installation

1. Download `AIO_Helpdesk_Tools_1.0.1.zip` from GitHub Releases.
2. Extract the whole ZIP to a stable folder, for example `C:\Tools\AIO_Helpdesk_Tools\`. Do not run from inside the ZIP.
3. Keep `AIO_Helpdesk_Tools_1.0.1.exe`, `AIO_Helpdesk_Tools_1.0.1.exe.config`, `tools\` and `rules\` together.
4. Verify `SHA256SUMS.txt`, then run `AIO_Helpdesk_Tools_1.0.1.exe` and approve the UAC prompt.
5. Pick the UI language on first launch; English is pre-selected.

Logs are written to `<exe folder>\logs\`, with `%APPDATA%\AIO_Helpdesk\logs` as fallback.

> [!WARNING]
> This release ZIP is **unsigned**, so SmartScreen may warn on first run.
> Verify `SHA256SUMS.txt` and use *More info → Run anyway* only for a download
> obtained from this repository's Releases page.

## 🔒 Security & Safety

> [!IMPORTANT]
> AIO Tools is an administrator toolkit. Review each action before applying it,
> especially security, service, registry, execution-control, and erase operations.

- Risky changes use restore points, undo history, blind-tick warnings, and destructive-action confirmations.
- Dispatch secrets and the optional license-key vault are protected with DPAPI.
- Product keys are never written to application logs or exported reports.
- Reports support redaction, and the Computer Health Report masks serial and license information.
- The bundled YARA engine is hash-verified during packaging.
- A YARA match never automatically deletes or quarantines a file.

## ⚠️ Known Limitations

| Area | Current limit |
|---|---|
| Code signing | Release ZIPs are unsigned, so SmartScreen may warn on first run; verify `SHA256SUMS.txt` |
| CIS Benchmark | 19-control probed subset with Windows 11/Windows 10 profiles; not the complete CIS Benchmark |
| Secure Erase | NIST SP 800-88 Clear only; Purge and Destroy are guidance only |
| PDF Tools | Dependency-free subset; not a complete PDF editor |
| GPU and sensors | Honest N/A where Windows exposes no documented interface |
| Cloud | Readiness and design only; no cloud server, fleet management, RBAC, remote control or script push |
| License keys | Full key only when OA3 firmware exposes it; installed keys are partial by design |
| Office `ospp.vbs` commands | Supported volume-licensed Office only, not every Microsoft 365 installation |
| Desktop watermark | Hiding the watermark is cosmetic only and does not activate Windows |
| Languages | English default; Vietnamese and Simplified Chinese full UI; other languages use documented English fallback for code-built panels and report text |
| YARA | A completed No match scan is not a guarantee that a computer is safe |

---

<div align="center">

**Design by Nguyen The Phuong**  
phuong.nguyenxnk@gmail.com · WhatsApp/Telegram: 0968677889

</div>
