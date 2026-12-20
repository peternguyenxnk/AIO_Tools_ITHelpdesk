# AIO Tools IT Helpdesk 1.0.2 Preview — Feature Table

Version **1.0.2 Preview** builds on 1.0.1 with expanded PDF tools, stronger Secure Erase, Winget, printer/Windows Update troubleshooters, BSOD analysis, BitLocker status and a Quick Report. OCR and ticketing are intentionally not included.
The sidebar has **10 groups**: Overview, Apps, Utilities & Files,
Network, Hardware & Diagnostics, Devices & Driver, Security, History &
Recovery, Reports and Options. Existing workspaces live unchanged as
sub-tabs inside their group (Advanced inside Security, only with
`/unsafe`); no feature was removed. Every group has one About tab first
(leftmost), never auto-opened. English is the default language; Vietnamese and Simplified
Chinese have full UI coverage, and other languages use documented English fallback
for code-built panels.

## Features by workspace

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
| Hardware | Inventory and Diagnostics | Hardware inventory, partition and SMART data where exposed, Quick/Full/Stress diagnostic profiles, GPU/peripheral information, Useful Commands allowlist library and Error Catalog with easiest-first fix steps | Available; GPU/sensor values are N/A where Windows exposes no documented interface |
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

## Cross-cutting behaviour

| Area | Description | Status / Safety |
|---|---|---|
| Languages | English default; Vietnamese and Simplified Chinese full UI; 28 language files at key parity | Other languages: translated legacy controls, English fallback for code-built panels |
| Hover explanations | Beginner-friendly What / What happens / Caution explanations across workspaces | Available in English/Vietnamese; other languages fall back honestly |
| Theme | Light modern theme by default, dark theme and accent in Options | Available |
| Logs | Run logs beside the executable with AppData fallback | Available; secret-looking values redacted |
| Silent automation | JSON template apply, silent report and silent YARA scan switches | Available; see AUTOMATION.md |
| Packaging | `AIO_Helpdesk_Tools_1.0.2.exe` in `AIO_Helpdesk_Tools_1.0.2.zip`, bundled YARA engine and rules, PDF library DLLs and licenses, SHA-256 sums | Unsigned; verify `SHA256SUMS.txt` |

## New in 1.0.2 (final)

PDF Tools (basic) · File Compressor (estimate, ZIP/TAR/TAR.GZIP, parallel) · Copy Queue with scheduled SMB copy ·
Hardware Test and Disk Health · Portable Apps catalog (official-page links only for every entry incl. UniKey/7-Zip, Chinese input guidance; nothing bundled or downloaded; not a portable package of this app) · About tab in every workspace (EN/VI/zh-Hans) · shortcuts help
(Ctrl+/) · certificate expiry viewer · speaker left/right/both test · battery
health · settings export/import JSON · USB device history · HTML report
verdict/ticket summary/Owner-Due-Status · CMDB CSV/JSON export · CIS expanded
19 → 31 controls · automated core tests in CI.

## Known limitations

| Area | Current limit |
|---|---|
| Code signing | Release ZIPs are unsigned, so SmartScreen may warn on first run; verify `SHA256SUMS.txt` |
| CIS Benchmark | 31-control probed subset (30 on Windows 10 profile) with Windows 11/Windows 10 profiles; not the complete CIS Benchmark |
| Secure Erase | Clear implemented; Purge is guided/attested only (no destructive commands executed by the app); Destroy is a physical/vendor process |
| PDF Tools | Basic only: merge/extract/split/delete/rotate/reorder/metadata. No OCR, visual editor, password, stamps, annotations, watermark or page numbers; compress PDF via File Compressor |
| GPU and sensors | Honest N/A where Windows exposes no documented interface |
| Cloud | Readiness and design only; no cloud server, fleet management, RBAC, remote control or script push |
| License keys | Full key only when OA3 firmware exposes it; installed keys are partial by design |
| Office `ospp.vbs` commands | Supported volume-licensed Office only, not every Microsoft 365 installation |
| Desktop watermark | Hiding the watermark is cosmetic only and does not activate Windows |
| Languages | English default; Vietnamese and Simplified Chinese full UI; other languages use documented English fallback for code-built panels and report text |
| YARA | A completed No match scan is not a guarantee that a computer is safe |

## Requirements

- Windows 10 or 11, 64-bit recommended; Windows Server is supported for the advanced/server features.
- .NET Framework 4.8.
- Administrator rights — expect a UAC prompt on launch.

<div align="center">

**Design by Nguyen The Phuong**  
phuong.nguyenxnk@gmail.com · WhatsApp/Telegram: 0968677889

</div>

### Interface polish

- Hover explanations no longer shift the layout; the hovered item is
  highlighted and the explanation overlays beside it. Apps/Winget
  toolbars wrap instead of overlapping, app tiles show a short
  description with full detail on hover, and Devices & Driver admin
  tools sit at the top of the health tab.
- Every About tab has a larger search box with match count and
  next/previous navigation, clickable full reference URLs (CIS,
  Microsoft Learn and NIST references on CIS-related pages), and
  About is first (leftmost) in every group and never auto-opened;
  the functional tab is the landing tab.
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

### Supplementary tools (final)

- Windows activation card (Apps > Software & License): edition,
  channel, status, masked key, grace/evaluation end, Settings and
  Microsoft help links. Read-only; no key is changed or bypassed.
- ISO Mount & Burn and Hex Viewer (Utilities): mount/eject/burn via
  built-in Windows tools with SHA-256 verification; read-only hex
  paging, offset jump and pattern search for files of any size.
- Installed-software catalog (Apps & Startup): export
  TXT/HTML/CSV/XML/Excel with masking, local groups/notes; driver
  backup & restore preview (Devices & Drivers, pnputil + manifest);
  restore-point entry points (History & Recovery).
- Autoruns-lite (Apps & Startup), Wi-Fi Analyzer (Network) and Fast
  File Search (Utilities & Files): autostart review with protected
  entries read-only, channel-congestion advice with weak-security
  flags, and capped accent-insensitive folder search.
- File Recovery (Utilities & Files): Recycle Bin restore without
  overwriting and read-only Shadow Copy browsing/copy-out; no
  sector scanning. Disk Health Performance (benchmark, read-only by
  default) and Partitions (read-only) tabs; RAM Test Guidance
  (Hardware > Diagnostics); official-link-only catalog entries in
  Portable Apps (Rufus, SumatraPDF, Notepad++, VLC, Everything,
  CPU-Z, HWiNFO, Malwarebytes, ESET Online Scanner, Macrium
  Reflect) - nothing extra is downloaded or bundled.
