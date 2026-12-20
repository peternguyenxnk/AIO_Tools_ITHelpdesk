# Features — 1.1 (in development, not released)

Phase B merges three panels from the 1.1 feature package, in order
(Printer, then Microsoft 365, then App Install Control); Phase C
adds Central Monitoring with the safety rules below and renames the
Utilities & Files group (formerly Cleanup & Files; internal host
name unchanged). Every panel is a lazy sub-tab inside an existing
workspace (placeholder page, constructed on first selection), uses the
approved Option A layout with no redesign, and ships EN/VI/zh-Hans
text, an About section in its workspace's single About tab, and
Ctrl+K deep entries.

Navigation uses the approved 10-group sidebar: Overview, Apps,
Utilities & Files, Network, Hardware & Diagnostics, Devices & Driver,
Security, History & Recovery, Reports and Options. Printer lives in
Devices & Driver, Microsoft 365 in Apps, App Install Control in
Security (Execution Control), and Monitoring plus Cloud Readiness in
Reports. About is first in every group and never auto-opened.

## Printer & Print Spooler — Devices & Driver / Printer

- WMI inventory: printers (default, status, jobs, driver, port,
  location), selected printer's queue, Print Spooler state.
- Set as Default, Print Test Page, Cancel All Jobs, Restart Spooler:
  destructive actions confirm first; results are read back from
  Windows, never assumed; changes are audit-logged.
- Test Network Printer: ping plus TCP 9100/631/515 probe from the
  port host; USB/WSD/shared queues honestly report no host to probe.
- Shortcuts to Windows printer Settings and Print Management. The
  Playbooks printer button shortcuts to this tab.

## Microsoft 365 Repair Center — Apps / Microsoft 365

- Read-only diagnostics: Office Click-to-Run, running Office apps,
  cache sizes, Outlook profiles/accounts, OST/PST sizes, signatures,
  Teams, OneDrive. Email addresses are masked everywhere, including
  the exported diagnostic report; profile paths are redacted.
- Signature backup ZIP with SHA-256 manifest, plus a rules .rwz file
  the user exported inside Outlook (no Outlook automation, no mailbox
  reading). Signature restore keeps current signatures as a
  timestamped backup and refuses unsafe package paths.
- Teams and Excel/Word/Outlook cache reset renames folders to
  timestamped backups (nothing deleted), is blocked while those apps
  run, and can be restored. OST/PST and AutoRecover are never touched.
- Mail sign-in checklist; stored passwords are never read or shown.
  Shortcuts: Credential Manager, Mail Profiles, Office Repair.

## App Install Control — Security / Execution Control / App Install

- Diagnose edition/account, UAC, MSI, Store, winget, MSIX, Windows
  Update and AppLocker policy state.
- Toggle MSI (unmanaged/all/allow), Store, winget and non-admin MSIX
  policy: administrator only, confirmation, previous value backed up
  first (including unset; backup failure refuses the change), and
  read-back verification. Restore Previous Policy only accepts the
  known policy values from its backup file.
- Windows Update is diagnose-and-open only in this version; the app
  never blocks updates.
- AppLocker starter policy is exported AuditOnly for IT review and
  pilot import; the app never applies or enforces AppLocker.
- A local administrator can undo all of this and install anyway;
  daily users must be standard accounts.

## Central Monitoring / Grafana — Reports / Monitoring

- Manual inventory send to your own monitoring server: hostname,
  group, logged-on user, masked IP addresses, manufacturer/model,
  masked BIOS/disk serials, OS, CPU/RAM/disks/GPU, installed
  software, Windows/Office license status (last 5 key characters
  only), volumes, uptime, pending reboot, Print Spooler state.
  The server stores it for Grafana dashboards; server operation
  (ingestion API, database, Grafana, token issuing, retention) is
  IT's, not this app's.
- No server address is built in: endpoint and Grafana URL start
  blank and come from IT. HTTPS is required — plain HTTP is
  rejected, including localhost — and URLs with embedded
  passwords/fragments are refused.
- Off by default, manual send only: no automatic or scheduled
  sending in this version. Save, Preview Payload (the exact JSON
  that will be sent; serials masked to last 4, IPs to first three
  octets inside the payload itself), then Send Now and confirm.
- API token is stored DPAPI-encrypted for the current Windows
  user, never shown, never logged/audit-logged, and not part of
  the payload. Delete Configuration removes the saved endpoint,
  Grafana URL and token. Sends time out after 30 seconds and
  report rejection/unreachable/timeout honestly.

## Browser Quick Inspection — Security / Browser

- Lazy sub-tab: history domains, downloads, extension count,
  startup/search hijack checks, cookie metadata counts by host
  (third-party-like estimate, expiry, Secure/HttpOnly/persistent).
- Selective per-host cookie deletion: browser closed, database
  backed up first, confirmed; the user is signed out of that host.
- URL heuristic checker (HTTPS, shortlinks, IP hosts, punycode,
  brand look-alikes) with local allow/block domain policy. Not a
  reputation service; LOW is not a safety guarantee.
- Bookmark HTML export, import preview (new/duplicate/unsafe counts)
  and confirmed merge into Chrome/Edge with backup first.
- Hard boundary: saved passwords are never extracted or restored;
  cookie values and session tokens are never read, shown, exported
  or logged. Metadata only.

## URL / File Check (offline) — Security / YARA

- Paste a URL: brand-spoof, punycode, shortlink, IP-host, HTTP,
  @-trick, subdomain and TLD heuristics, local allow/block policy,
  optional cached URLhaus hostfile blocklist (manual HTTPS update).
- Drop a file: SHA-256/SHA-1/MD5, magic-byte type, disguise checks
  (double extension, executable-as-document, RTLO names, shortcuts,
  disk images), Mark-of-the-Web, Authenticode trust/signer, bundled
  YARA scan, targeted Defender scan with remediation disabled.
- VirusTotal is a manual web search link only — no API key, no
  upload by the app. No signal found is not a guarantee of safety.
