<div align="center">

# 🛠️ AIO Tools IT Helpdesk

### Version `1.0.2 Preview`

![Release](https://img.shields.io/badge/release-1.0.2%20Preview-orange?style=for-the-badge)
![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011%20%7C%20Server-0078D4?style=for-the-badge)
![.NET](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?style=for-the-badge)

**One portable toolkit for IT helpdesk diagnosis, hardening, security triage, recovery, and reporting.**

</div>

---

Welcome to **AIO Tools IT Helpdesk 1.0.2 Preview**. This preview builds on 1.0.1
with expanded PDF tools, stronger Secure Erase, Winget, printer and Windows
Update troubleshooters, BSOD analysis, BitLocker status, a one-page Quick
Report beside the unchanged full HTML report.
OCR and ticketing are intentionally not included.

## ✨ What's new since 1.0.1

| | Feature | Description |
|---|---|---|
| 📄 | **PDF Tools (basic)** | Merge, extract/split/delete/rotate/reorder pages, metadata. Compress PDF via File Compressor (estimate, ZIP/TAR/TAR.GZIP, parallel, verified) |
| 🧹 | **Secure Erase** | Completed NIST SP 800-88 Clear, guided Purge for eligible secondary drives, Destroy guidance and attested records |
| ⌨️ | **Ctrl+K + hash tools** | Command palette, SHA-256/SHA-1/MD5 hashing, duplicate finder (never auto-deletes) |
| 🩺 | **Diagnostics & snapshots** | Redacted diagnostic bundle and before/after snapshots with diff |
| 📦 | **Winget** | Search, upgrade list, confirmed install/upgrade, standard-list import/export |
| 🖨️ | **Troubleshooters + BSOD** | Printer and Windows Update checks/fixes, minidump bugcheck explanations |
| 🔐 | **BitLocker status** | Read-only protection state and protector types; recovery key never shown by default |
| 📋 | **Quick Report** | One-page offline HTML verdict, KPIs, top risks/actions, copy-paste summary |
| 🛠️ | **Troubleshoot Commands + Error Catalog** | Reviewed command library (copy, run with output, or PowerShell/CMD as administrator) and plain-language error fixes, easiest first |
| 🧰 | **Supplementary tools** | Activation card, ISO mount/burn, hex viewer, software catalog export, driver backup preview, Autoruns-lite, Wi-Fi analyzer, fast file search, Recycle Bin/Shadow Copy recovery, disk benchmark/partitions, RAM guidance, official-link catalog |

Full feature table: [FEATURES_1.0.2.md](FEATURES_1.0.2.md). Version history:
[CHANGELOG.md](CHANGELOG.md).

## 💻 Requirements

- Windows 10 or 11, 64-bit recommended; Windows Server is supported for the advanced/server features.
- .NET Framework 4.8.
- Administrator rights — expect a UAC prompt on launch.

## 📦 Installation

1. Download `AIO_Helpdesk_Tools_1.0.2.zip` from GitHub Releases.
2. Extract the whole ZIP to a stable folder, for example `C:\Tools\AIO_Helpdesk_Tools\`. Do not run from inside the ZIP.
3. Keep `AIO_Helpdesk_Tools_1.0.2.exe`, `AIO_Helpdesk_Tools_1.0.2.exe.config`, the PDF library DLLs beside the executable, `tools\` and `rules\` together.
4. Verify `SHA256SUMS.txt`, then run `AIO_Helpdesk_Tools_1.0.2.exe` and approve the UAC prompt.
5. Pick the UI language on first launch; English is pre-selected.

> [!WARNING]
> The release ZIP is **unsigned**, so SmartScreen may warn on first run.
> Verify `SHA256SUMS.txt` and use *More info → Run anyway* only for a download
> obtained from this repository's Releases page.

Upgrading from 1.0.1: scheduled tasks registered by the 1.0.1 executable point
at the old exe name/path; re-register them from the 1.0.2 executable.

## New in 1.0.2 (final)

PDF Tools (basic) · File Compressor (estimate, ZIP/TAR/TAR.GZIP, parallel) · Copy Queue with scheduled SMB copy ·
Hardware Test and Disk Health · Portable Apps catalog (official-page links only for every entry incl. UniKey/7-Zip, Chinese input guidance; nothing bundled or downloaded; not a portable package of this app) · About tab in every workspace (EN/VI/zh-Hans) · shortcuts help
(Ctrl+/) · certificate expiry viewer · speaker left/right/both test · battery
health · settings export/import JSON · USB device history · HTML report
verdict/ticket summary/Owner-Due-Status · CMDB CSV/JSON export · CIS expanded
19 → 31 controls · automated core tests in CI.

## ⚠️ Known limitations

| Area | Current limit |
|---|---|
| Code signing | Release ZIPs are unsigned, so SmartScreen may warn on first run; verify `SHA256SUMS.txt` |
| PDF Tools | No OCR and no true in-place text editing; highlight is area-based; strong compression depends on embedded JPEG images |
| Secure Erase | Clear implemented; Purge is guided/attested only (the app executes no destructive purge commands); Destroy is a physical/vendor process |
| CIS Benchmark | 31-control probed subset (30 on Windows 10 profile) with Windows 11/Windows 10 profiles; not the complete CIS Benchmark |
| Cloud | Readiness and design only; no cloud server, fleet management, RBAC, remote control or script push |
| Languages | English default; Vietnamese and Simplified Chinese full UI; other languages use documented English fallback for code-built panels and report text |
| YARA | A completed No match scan is not a guarantee that a computer is safe |

### Interface polish

- Hover explanations no longer shift the layout; the hovered item is
  highlighted and the explanation overlays beside it. Apps/Winget
  toolbars wrap instead of overlapping, app tiles show a short
  description with full detail on hover, and Devices & Driver admin
  tools sit at the top of the health tab.
- Every About tab has a larger search box with match count and
  next/previous navigation, clickable full reference URLs (CIS,
  Microsoft Learn and NIST references on CIS-related pages), and
  About is shown first when a workspace is opened, then the last
  sub-tab is remembered for the session.
- Navigation is grouped: Utilities & Files (Cleanup, File handling,
  Secure Erase with its own warning strip) and Apps (Apps/Winget,
  Software & License, Portable Apps). Inner features are unchanged;
  Ctrl+K deep links route to the grouped sub-tabs.
- Portable Apps keeps only UniKey and 7-Zip (Windows) as offline
  copies; every other entry links to its official page. Duplicate
  About tabs are removed.
- YARA Forge Core rules are bundled in the package (pinned version,
  SHA-256 verified at packaging) so scanning works offline; the
  in-app catalog still updates rules. A rule match is a lead, not a
  verdict - false positives are possible.
- Startup items show an estimated boot impact and a plain-language
  keep/turn-off suggestion (an estimate, not a measurement).
- The About & support page adds direct contact/community links and
  a plain statement of the GPL-3.0, no-telemetry model.
