# 📜 Changelog

## [Unreleased] — 1.1 (in development, not released)

- Main About uses hierarchical numbering by group
  (chapter.feature, e.g. 3.1, 3.2) with how-to-use guidance
  per chapter; Software naming applied throughout About.
- Quick Cleanup now routes directly to Utilities & Files /
  Cleanup after grouping repair, with the route logged.
- Navigation repair: Security (with General) sits right after
  Overview and Utilities & Files always forms; Registry and
  Integrator move into Utilities & Files instead of staying
  orphaned in the sidebar.
- Renamed the Apps group to Software (Phần mềm / 软件) in the
  sidebar, page title, Ctrl+K paths and main About; sub-tabs and
  features are unchanged.

- Final-plan batch (owner-confirmed): Security group now sits right
  after Overview; navigation verification repairs missing group hosts
  instead of only logging them, so Security / Apps / Utilities & Files
  always appear with every feature reachable by menu and Ctrl+K.
  Quick Cleanup lands on Cleanup inside Utilities & Files. Network
  Speed Test opens the official Cloudflare page in one click, while
  in-app measurement uses only a test-file URL the user chooses
  (Cloudflare measurement endpoints require third-party authorization),
  and the Network About now gives step-by-step
  Wake-on-LAN configuration. The nested About inside Hardware
  Inventory is removed (the group About covers it). Useful Commands
  PS/CMD Admin buttons follow the command shell, use full System32
  paths, and diagnose IFEO/policy/UAC blocks honestly. Main About
  gains a visual feature tree and architecture section in README
  format; Overview and Quick Tools route Simplified Chinese through
  the shared language table. README records the working agreement:
  plan first, owner confirms, then implement.

- Overview: removed the Security shortcut button; the action cluster
  (Administrator, Useful Commands, Restore Point, Quick Cleanup,
  Refresh, Pause) now spreads horizontally across the full header
  width in equal columns (3x2 on narrow windows) instead of bunching
  into a fixed right-hand column.

- Navigation now uses the approved 10-group sidebar: Overview (rich
  health dashboard), Apps, Utilities & Files, Network, Hardware &
  Diagnostics, Devices & Driver, Security, History & Recovery, Reports,
  Options, and main About last (below Options). Portable Apps uses the
  approved balanced card grid (filter chips, search, 3/2/1 equal short
  cards - name, platform/group, source, button; details on hover,
  official links only); Overview opens straight into the dashboard with
  one compact header; main About is an ISO-style vertical document
  (contents, numbered chapters, one feature per line). The sidebar now mirrors the approved tab
  order exactly (orphan pages can no longer appear below Options),
  and the new main About page is an in-app README: every feature
  group, admin intro, safety rules, requirements and support links
  (GitHub/WhatsApp/Telegram/Email) in EN/VI/zh-Hans. Existing workspaces move unchanged into group sub-tabs
  (Registry/Integrator into Utilities & Files, Folder Activity into
  Hardware & Diagnostics, Cloud Readiness into Reports, and General /
  Advanced (`/unsafe`) / Execution Control / CIS / Browser & Account /
  YARA / Playbooks into Security); no feature was removed. About is
  first in every group and never auto-opened, Option A tabs wrap with
  full labels, and Ctrl+K deep links land on the grouped sub-tabs.
- **IT Quick Tools & Support Bundle** (Tools menu / Ctrl+K, from main):
  1-click support bundle (.zip), Golden Profile export/dry-run/safe
  apply, Baseline Drift Check, IT Workbench, print spooler reset, DNS
  flush, domain/GPO check and Teams cache cleanup. Royal Blue accent
  harmony (red reserved for real danger) and rounded License cards
  also come from main; PDF stays basic-only per owner decision.
- **Browser Quick Inspection** (Security / Browser, lazy sub-tab):
  history domains, downloads, extension count, startup/search hijack
  checks, cookie metadata counts by host (third-party-like estimate,
  expiry, Secure/HttpOnly/persistent flags) with selective per-host
  deletion (browser closed, backup first, confirmed), URL heuristic
  checker with local allow/block domain policy, and bookmark
  export/import preview with confirmed merge for Chrome/Edge. Saved
  passwords are never extracted or restored; cookie values and
  session tokens are never read, shown, exported or logged.
- Removed the portable version entirely: no portable ZIP, marker file or beside-exe data mode; app data always uses ProgramData, so CI artifacts carry one standard ZIP only. Portable Apps remains an official-links-only catalog. Diagnostics command library is now named Useful Commands (Lệnh hữu ích / 实用命令), with an Overview shortcut and Ctrl+K keywords.

Phase B/C feature merge, in order. Each panel is a lazy sub-tab inside
an existing workspace (placeholder page, built on first selection),
with EN/VI/zh-Hans text, an About section in its workspace's single
About tab, and Ctrl+K deep entries. The Cleanup & Files group is
renamed Utilities & Files (Tiện ích & Tệp / 实用工具与文件)
everywhere user-visible; its internal host name is unchanged.

- **Printer & Print Spooler** (Devices & Drivers / Printer): WMI
  printer/queue/spooler inventory, set default and cancel jobs and
  restart spooler with confirmation and read-back verification, test
  page, network printer ping + TCP 9100/631/515 probe, Settings/Print
  Management shortcuts, audit-logged changes. The Playbooks printer
  button now shortcuts here instead of opening a second tool.
- **Microsoft 365 Repair Center** (Apps / Microsoft 365): read-only
  Office/Outlook/Teams/OneDrive diagnostics with email addresses
  masked everywhere including the exported report; signature backup
  (SHA-256 manifest) plus a user-exported rules .rwz, signature
  restore with previous signatures kept; reversible Teams and
  Excel/Word/Outlook cache reset by rename-to-backup, blocked while
  those apps run, with restore. Mail/document content and stored
  passwords are never read.
- **App Install Control** (Execution Control / App Install):
  diagnose and toggle MSI, Microsoft Store, winget and non-admin
  MSIX install policy with confirmation, previous-value backup
  (including unset) that must succeed before any change, and
  read-back verification; restore only accepts known policy values.
  Windows Update is diagnose-and-open only in this version — it is
  never blocked. AppLocker is an AuditOnly starter-policy export for
  IT review, never applied by the app. A local administrator can undo
  all of this; daily users must be standard accounts.

- **Central Monitoring / Grafana** (Reports, Alerts & Audit /
  Monitoring): manual HTTPS inventory send to your own monitoring
  server for Grafana. No built-in server address (blank default),
  plain HTTP rejected including localhost, off by default with no
  automatic/scheduled sending, exact payload preview with serial
  numbers and IP addresses masked in the payload itself, product
  keys last-5 only, DPAPI-encrypted token never shown or logged,
  confirm before send, 30-second timeout with honest errors, and
  Delete Configuration to remove endpoint/URL/token.

## [1.0.2] — Preview

Version **1.0.2 Preview** builds on 1.0.1 with expanded PDF tools, stronger
Secure Erase and new IT support tools. The full
ISO-oriented HTML report is unchanged; a one-page Quick Report is added beside
it. OCR and ticketing are intentionally not included.

Release package: `AIO_Helpdesk_Tools_1.0.2.zip`, containing
`AIO_Helpdesk_Tools_1.0.2.exe`. Full detail:
[FEATURES_1.0.2.md](FEATURES_1.0.2.md) ·
[RELEASE_NOTES_1.0.2.md](RELEASE_NOTES_1.0.2.md).

### Fixed

- Startup no longer blocks building the Network toolbox: it loads lazily on first open, saved data loads asynchronously, and tab sizing cannot feedback-loop at high DPI.

### Interface polish

- Production now follows the approved frontend sample tokens and
  geometry: sample canvas/sidebar/accent colors, 14 px cards,
  10 px controls and tabs, filled selected tabs, sample sidebar
  width and spacing, and bordered Overview shortcut buttons. The
  Overview Security shortcut opens the Security group.
- Every workspace now uses one compact layout: About first (leftmost,
  never auto-opened), the functional tab as the landing tab, a single
  compact title/status line instead of stacked banners, and wrapped
  text that grows its row instead of clipping or overlapping at
  100/125/150% DPI in English, Vietnamese and Simplified Chinese.
- Tab strips (including nested numbered strips) size to the widest
  full label and wrap to a second row instead of ellipsis; panel
  descriptions use a compact shared banner in secondary text color
  (red is reserved for real warnings); duplicate in-panel titles are
  removed; tables fit all columns to the visible width; Portable
  Apps uses a responsive card grid.

### Troubleshoot Commands & Error Catalog

- Diagnostics gains two sub-tabs: a reviewed command library grouped by
  problem area and sorted basic to advanced (copy, run with captured
  output, or open PowerShell/CMD as administrator), and an error catalog
  with plain-language causes and easiest-first fix steps.
- Allowlist only, no free-form shell; parameters are validated, exact
  commands are previewed and confirmed by risk level, boot repair is
  guidance-only, and exported logs are redacted.

### PDF Tools

- Merge PDFs and page tools: extract by range, split, delete, rotate
  (90/180/270) and reorder pages; edit metadata; drag-and-drop support.
- Basic only by design: no visual editor, password setting/unlock, stamps,
  annotations, watermark or page numbers in the UI. Compress a PDF via File
  Compressor (one compression path); password-protected or damaged PDFs are
  reported honestly.
- Originals are never overwritten, output is verified before success is
  reported, operations are cancellable, and password errors are explicit.
- PDFsharp-GDI 6.2.4 (MIT) is pinned; its DLLs and license ship in the package.
  No OCR and no in-place text editing.

### Secure Erase

- Completed NIST SP 800-88 Clear: alternate data streams, sparse/compressed/EFS
  files, locked-file reporting, long paths and reparse-point handling, with
  pre-erase warnings (Shadow Copy, cloud-sync folders, SSD limitations).
- Optional full read-back verification and hash-chained audit records with
  chain verification; guidance wording follows NIST SP 800-88 Rev. 2.
- Guided Purge for eligible secondary drives behind `/unsafe`, administrator
  rights and typed confirmation, with hard blocks and no override for
  system/boot/pagefile/crash-dump/dynamic/virtual/removable and other unsafe
  targets. The app does not execute destructive purge commands itself;
  BitLocker crypto-erase is a guided, attested flow.
- Destroy remains a physical/vendor process, with decision guidance, a
  checklist and attested records (serial required).

### Recovery, disk tools and official links

- File Recovery in Utilities & Files: list the Recycle Bin on every drive and
  restore to a chosen folder (or the original folder) without overwriting;
  browse Shadow Copy / Previous Versions snapshots read-only and copy files
  out. No sector scanning; overwritten files are honestly out of scope.
- Disk Health gains a Performance tab (sequential + random 4K benchmark,
  read-only by default; optional capped write test with SSD-wear warning,
  free-space check, cancel and temp-file cleanup) and a read-only
  Partitions tab (GPT/MBR, EFI/MSR/Recovery, BitLocker state).
- Hardware Diagnostics gains RAM Test Guidance: Windows Memory Diagnostic
  and official MemTest86/MemTest86+ pages, with restart warnings.
- Portable Apps catalog adds official-link-only entries: Rufus, SumatraPDF,
  Notepad++, VLC, Everything, CPU-Z, HWiNFO, Malwarebytes, ESET Online
  Scanner and Macrium Reflect. Nothing is downloaded, bundled or copied;
  every entry (including UniKey and 7-Zip) is an official-page link only.

### Productivity and IT support tools

- Ctrl+K command palette across workspaces and tools (EN/VN keywords,
  diacritics-insensitive).
- File hash tool (SHA-256/SHA-1/MD5 with expected-hash verification) and a
  duplicate-file finder that reports reclaimable space and never auto-deletes.
- One-click diagnostic bundle (ZIP with HTML summary, redacted, with a
  section preview before generating) and before/after state snapshots with a
  diff view and HTML/TXT export.
- Winget integration in Apps: availability check, package search, upgrade
  list, install/upgrade only after confirmation listing exact package IDs,
  and company standard-list import/export (JSON) with per-item results.
- Printer and Windows Update troubleshooters with read-only checks first and
  confirmed, rollback-friendly fixes.
- BSOD minidump analysis: crash-dump list with bugcheck explanation and an
  exportable summary; no root cause is claimed.
- BitLocker status (read-only): protection state, encryption percentage,
  protector types and backup reminders. The recovery key value is never shown
  by default, logged or exported; viewing requires administrator rights and
  strong confirmation, is masked, and auto-closes.

### Reports and packaging

- Export Quick Report: one-page offline HTML with a verdict banner, health
  score, KPI cards, top risks/actions and a copy-paste summary block,
  respecting redaction settings. The full ISO-oriented HTML report is unchanged.
- Solution renamed to `AIO_Tools_Helpdesk.sln`; internal project, namespace and
  settings identifiers are unchanged.

### Final 1.0.2 additions

- File Compressor: images, PDF, Office embedded images and ZIP/TAR/TAR.GZIP
  archives with Email/Web/Archive presets, pre-run size estimate,
  limited-parallel batches, before/after report and verified outputs.
- Copy Queue: queued copy jobs (Diff/Copy/Sync/Move/Delete) with preview,
  filters, SHA-256 verify, audit log, SMB/NAS destinations and scheduled
  runs (hourly/daily/weekly) via Windows Task Scheduler. Destructive modes
  require preview and typed confirmation and quarantine by default.
- Hardware Test (keyboard, display, speaker left/right/both, microphone,
  webcam, mouse/touchpad) with a pass/fail summary, battery health, and
  Disk Health (read-only SMART/NVMe wear, power-on hours, temperature,
  host reads/writes and honest N/A for USB enclosures without health data).
- Portable Apps catalog: official-page links only for every entry
  (including UniKey and 7-Zip) and Chinese input guidance; nothing is
  bundled, downloaded or copied, so no `portable_apps` payload or PDFium
  DLL is staged in packaging. This is a tools catalog, not a portable
  package of this app.
- About tab in every workspace explaining sub-tabs, theory and standards
  (EN/VI/zh-Hans), keyboard shortcuts help (Ctrl+/), read-only certificate
  expiry viewer, settings export/import JSON without secrets, and read-only
  USB device history.
- Reports: HTML verdict banner, copy-paste ticket summary and
  Owner/Due/Status columns; CMDB export with GUI CSV/JSON choice.
- CIS Benchmark expanded from 19 to 31 probed controls (30 on the
  Windows 10 profile) with expected-vs-actual evidence.
- Automated core tests run in CI (PDF, hash/duplicates, snapshot diff,
  redaction); EN/VI/zh-Hans and DPI layout review.
- Windows activation card in Software & License: edition, license
  channel, status, masked partial key, grace/evaluation end, plus
  links to Activation Settings and Microsoft help. Read-only and
  legitimate-status only; no key is installed, changed or bypassed.
- ISO Mount & Burn in Utilities & Files: mount/eject an ISO as a read-only
  virtual drive with the built-in Windows storage tools, open the
  drive, verify SHA-256, or burn with the Windows disc image burner.
- Hex Viewer (read-only) in Utilities & Files: offset/hex/ASCII pages for
  files of any size, offset jump and text/hex-pattern search. No
  edit or save path.
- Installed-software catalog in Apps & Startup: diacritics-insensitive
  search, source/group filters, architecture and scope columns,
  export of selected or filtered rows (TXT/HTML/CSV/XML/Excel .xls)
  with optional masking of user/machine/paths, and local group/note
  marks. License keys are never exported.
- Driver backup & restore preview in Devices & Drivers: pnputil-based
  backup with a manifest and an INF preview before any restore;
  restore-point entry points in History & Recovery and beside risky
  actions. Preview first; nothing is installed silently.
- Autoruns-lite in Apps & Startup: Run keys, Startup folders,
  Winlogon, automatic services, logon/boot tasks, drivers and
  browser extensions in one list. Non-protected entries can be
  disabled/re-enabled (never deleted) with a backup log line;
  system/security/driver entries are read-only.
- Wi-Fi Analyzer in Network: nearby networks with signal, channel,
  band and security (weak security flagged) plus least-congested
  channel advice for 2.4 GHz (1/6/11) and 5 GHz. Read-only.
- Fast File Search in Utilities & Files: accent-insensitive name
  search in a chosen folder with extension/size/date filters,
  capped results, cancel, and no background indexing service.

### Notes

- The release ZIP is **unsigned**, so SmartScreen may warn on first run. Verify
  `SHA256SUMS.txt` and use *More info → Run anyway* only for a download obtained
  from this repository's Releases page.
- Scheduled tasks registered by the 1.0.1 executable point at the old exe
  name/path; re-register them from the 1.0.2 executable.

## [1.0.1] — Initial feature release

Version **1.0.1** is the first release of AIO Tools IT Helpdesk in this
repository: a Windows toolkit for IT Helpdesk, Desktop Support and SysAdmin
work, organized into **25 workspaces** (24 visible by default, plus Advanced
shown only with `/unsafe`). English is the default language; Vietnamese and
Simplified Chinese have full UI coverage, and other languages use documented
English fallback for code-built panels.

Release package: `AIO_Helpdesk_Tools_1.0.1.zip` containing
`AIO_Helpdesk_Tools_1.0.1.exe`. Full detail:
[FEATURES_1.0.1.md](FEATURES_1.0.1.md) ·
[RELEASE_NOTES_1.0.1.md](RELEASE_NOTES_1.0.1.md).

### Feature table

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

### Known limitations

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

### Requirements

- Windows 10 or 11, 64-bit recommended; Windows Server is supported for the advanced/server features.
- .NET Framework 4.8.
- Administrator rights — expect a UAC prompt on launch.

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
  the functional tab is the landing tab and the last sub-tab is
  remembered for the session.
- Navigation is grouped: Utilities & Files (Cleanup, File handling,
  Secure Erase with its own warning strip) and Apps (Apps/Winget,
  Software & License, Portable Apps). Inner features are unchanged;
  Ctrl+K deep links route to the grouped sub-tabs.
- Portable Apps is an official-links-only catalog (including UniKey
  and 7-Zip); nothing is bundled or downloaded by the app. Duplicate
  About tabs are removed.
- YARA Forge Core rules are bundled in the package (pinned version,
  SHA-256 verified at packaging) so scanning works offline; the
  in-app catalog still updates rules. A rule match is a lead, not a
  verdict - false positives are possible.
- Startup items show an estimated boot impact and a plain-language
  keep/turn-off suggestion (an estimate, not a measurement).
- The About & support page adds direct contact/community links and
  a plain statement of the GPL-3.0, no-telemetry model.
