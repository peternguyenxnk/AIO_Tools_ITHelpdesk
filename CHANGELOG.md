# 📜 Changelog

## [Unreleased] — 1.1 work in progress (2026-12-20)

New workspaces and features added in this session. All change actions
confirm first, verify the real Windows state after applying, and write
to the hash-chained audit log. New module code was compile-verified
against .NET Framework 4.8 reference assemblies with
`TreatWarningsAsErrors` (0 warnings, 0 errors); full-app build and
runtime testing happen on the target PC.

### Added

- **Printer & Print Spooler** (`printerTab`, Apps & Maintenance):
  WMI printer list with default/offline/status/driver/port, per-printer
  job queue, Print Spooler service state, set default printer (verified
  by re-reading real state), print test page, cancel all jobs, restart
  spooler, network-printer test (ping + TCP 9100/631/515), shortcuts to
  Windows Printer Settings and Print Management. Playbook target
  `printer`.
- **Microsoft 365 Repair Center** (`microsoft365Tab`, Apps &
  Maintenance): read-only diagnostics for Office Click-to-Run version/
  update channel, Outlook profiles, OST/PST sizes (warning over
  40 GiB), local signatures, Teams classic/new and cache size, OneDrive
  state, running Office apps with continuous runtime and RAM (warning
  over 72 hours), and per-folder Office cache sizes.
  - Signature backup: classic Outlook signatures zipped with a SHA-256
    manifest; restore verifies hashes, guards against zip-slip and
    keeps current signatures as a timestamped backup folder.
  - Rules backup: packs a `.rwz` file the user exports inside Outlook
    (File > Manage Rules & Alerts > Options > Export Rules), plus an
    export/import guide. The app never automates Outlook or reads
    mailbox data (see Fixed below).
  - Cache reset: Excel/Word/Outlook cache (Office document cache,
    Offline Address Book, attachment temp) and classic Teams cache are
    renamed to timestamped backups, never deleted, with one-click
    restore; refuses while the apps are running. OST/PST, AutoRecover,
    profiles and credentials are never touched, so Outlook search
    index is not rebuilt.
  - Mail sign-in check: lists Outlook profiles/accounts found on the PC
    and shows the password-prompt checklist (web sign-in + MFA, stale
    Credential Manager entries, modern authentication, Connection
    Status, new-profile test). Stored passwords are never read or shown.
  - Shortcuts to Mail Profiles, Credential Manager and Office repair;
    diagnostic report export with username redacted from paths.
  - Playbook targets `microsoft365`, `outlook`, `teams`.
- **App Install Control** (`installControlTab`, Security): scan of
  Windows edition, administrator status, UAC, MSI/Store/winget/MSIX
  policy, Application Identity service and existing AppLocker policy.
  Confirmed, admin-gated toggles with previous-value backup, read-back
  verification and restore: block unmanaged MSI (`DisableMSI=1`, admin
  installs still work), block all MSI (`DisableMSI=2`, blocks repair
  too), allow MSI, block/allow Microsoft Store, block/allow winget,
  block MSIX for standard users. AppLocker AuditOnly starter policy
  export (logs only, never enforced from the app) with pilot guidance;
  shortcuts to Local Security Policy and Local Users. Playbook targets
  `installcontrol`, `applocker`.
- **Windows Update block/unblock** (same tab): policy-only block via
  `NoAutoUpdate=1`, `DisableWindowsUpdateAccess=1` and
  `SetDisableUXWUAccess=1` for all users including administrators;
  unblock removes the three values; separate button opens
  Settings > Windows Update. Services are never disabled. Scan shows
  the three values, `wuauserv`/`UsoSvc` state and pending-restart.
- **Central Monitoring / Grafana** (`monitoringTab`, Monitoring):
  client tab to configure ingestion endpoint, Grafana URL, device
  group, API token (DPAPI-stored) and interval; exact JSON payload
  preview before sending; Send Now collects manufacturer/model/serial,
  CPU, RAM sticks, disks, GPU, Windows version, installed software
  (name/version/publisher), Windows/Office license status with only the
  last 5 key characters, uptime, pending reboot, spooler state, volume
  free space and IPs. Playbook targets `monitoring`, `grafana`.
  - Server package in `server/`: Docker Compose with PostgreSQL 16
    (not exposed outside Docker), Bearer-token ingestion API on port
    8088 with `eventId` deduplication, Grafana OSS on port 3000 with a
    provisioned **AIO Fleet Overview** dashboard (devices, offline
    > 2 hours, license status, installed-software search, latest
    metrics). LAN-only by design; see `docs/GRAFANA_LOCAL_SETUP.md`.
- **Grouped, color-coded UI** for App Install Control and Microsoft 365
  tabs: four titled sections each, symbol prefixes on buttons
  (⛔ block, ✓ allow, ♻ cache reset, ↩ restore, ↓ save/export,
  ↗ open), and status values colored red/orange/green/gray.
- **Docs**: `docs/FEATURE_PLAN_1.1.md` (implementation plan),
  `docs/GRAFANA_LOCAL_SETUP.md` (server vs client setup for LAN use),
  `server/README.md` (deployment and database backup).

### Fixed / changed

- Microsoft 365 module reworked after Windows Defender flagged the
  Outlook repair feature: all Outlook COM/MAPI automation for reading
  rules removed, Outlook `RoamCache` removed from cache cleanup, rules
  backup now packs only a user-exported `.rwz`. Code signing and a
  Microsoft false-positive submission remain the long-term fix for the
  unsigned executable.
- Store block now warns by edition: `RemoveWindowsStore` is enforced
  only on Enterprise/Education and ignored on Pro/Home, where the real
  route is an AppLocker packaged-app deny rule after the audit period.
- Build environment: `packages\Newtonsoft.Json.13.0.4\lib\net45`
  populated from the bundled DLL so the project reference resolves;
  .NET Framework 4.8 Developer Pack required to build (MSB3644 without
  it), MSBuild located via `vswhere` since it is not on PATH.

### Known limits of the new work

- Monitoring sends on demand only; scheduled sending via Task
  Scheduler, HTTPS, Telegram/Jira alerts and network-device
  (router/switch/VPN/Gsea) collection are later phases. HTTP transport
  is for trusted LAN/VPN only, never port-forwarded.
- AppLocker is exported AuditOnly; enforcement is an IT decision after
  a 1–2 week pilot. Install control requires standard user accounts;
  local administrators can undo any policy.
- New Outlook signatures/rules live in the cloud; Exchange rules are
  largely server-side, so rules transfer still uses Outlook
  `.rwz` export/import.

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
