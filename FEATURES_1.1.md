# Features — 1.1 (in development, not released)

Phase B merges three panels from the 1.1 feature package, in order.
Central Monitoring/Grafana is deferred to the fleet (2.0) work and is
not included. Every panel is a lazy sub-tab inside an existing
workspace (placeholder page, constructed on first selection), uses the
approved Option A layout with no redesign, and ships EN/VI/zh-Hans
text, an About section in its workspace's single About tab, and
Ctrl+K deep entries.

## Printer & Print Spooler — Devices & Drivers / Printer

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

## App Install Control — Execution Control / App Install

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
