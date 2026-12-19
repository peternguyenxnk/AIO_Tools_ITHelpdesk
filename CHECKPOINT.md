### Reports, Alerts & Audit merge + design standard + playbooks (2026-12-19, pending CI + Windows smoke)

- Backup `_backup_Pre_1.0.3_reports-alerts-design-playbooks_2026-12-19/` local-only verified (34 visible + `.gitignore`/`.github`, version 1.0.3, 490 scanned, exclusions checked); nothing pruned, never commit backup.
- Design standard: owner working UI codified `docs/DESIGN_SYSTEM.md` §11 + PROJECT_INSTRUCTIONS (tokens/module accents, 18/13/10/9, FluentButton/ToggleCard/SidebarNav/LayoutPanels/MoonToggle/Palette, geometry + screenshot gate). Overview untouched.
- Merge: Report & Dispatch + Alerts & Audit -> Reports, Alerts & Audit, nav 26 -> 25, subtabs Reports & Dispatch | Alerts & Audit (`MainForm.ReportsAlerts.cs` host wrapper, panels unchanged, alert timer unaffected, menu/playbook/balloon deep links preserved, fail-safe standalone). Sidebar: REPORTING & CONFIG = merged + Cloud Readiness; UTILITIES & TOOLS = Utilities + Options last; new APPS & MAINTENANCE group; all 25 tabs explicitly classified, no orphans.
- Playbooks: 12 requested (No Internet, Printer Offline, Outlook Profile, Teams Cache, Slow PC, Disk Full, Windows Update Stuck, Wi-Fi Captive Portal, Domain Trust, BSOD Evidence, Suspected Malware, New Employee Setup) + Driver kept = 13; READ-ONLY/CHANGE/EVIDENCE step kinds, read-only first, confirm + verified restore point before first change, evidence/report step + button, no fake actions.
- Roslyn 190 exit 0, i18n 681/681, nav 25 classified 25/25, Overview untouched; Windows pending. Smoke: nav/groups/subtabs/deep links, alert balloon, playbook gate flow, EN/VN light/dark DPI 100/150/200 screenshots, [Geometry] issues=0.
- Commit: `Preview_1.0.3_Reports Alerts Audit design playbooks` (exact file list in owner handoff; never `git add .`, never stage `_backup_*`).

### Owner UI redesign checkpoint (2026-12-19 17:45 +07, owner-confirmed working)

- Owner changed the UI themselves (with another agent) after the handoff backup `_backup_Pre_1.0.3_ui-redesign-handoff_2026-12-19/` and confirmed at 17:45 +07: UI works well. Checkpoint backup `_backup_1.0.3_ui-redesigned-owner_2026-12-19/` local-only, verified exclusions, never commit; nothing pruned.
- Owner-modified UI files (mtime after handoff): `Optimizer/Forms/MainForm.cs`, `Optimizer/Controls/ToggleCatalogPanel.cs`, `FluentButton.cs`, `ToggleCard.cs`, `SidebarNav.cs`, `LayoutPanels.cs`, `MoonToggle.cs`, `Optimizer/Theme/Palette.cs`.
- This checkpoint made no code/Overview edits; Overview protected rule unchanged. 1.0.3 remains Preview: CI + packaged-ZIP Windows smoke + owner version confirmation still required before release; owner UI-working confirmation is not a 1.0.3 release confirmation.

### YARA best-practice sidecar + License Commands clean layout (2026-12-19, pending CI + Windows smoke)

- Backup `_backup_Pre_1.0.3_yara-bestpractice-license-clean_2026-12-19/` local-only verified (11 top entries, version 1.0.3, exclusions checked); nothing pruned, never commit backup.
- YARA: `YaraMatch`/`YaraScanResult`/`YaraScanOptions`, `ScanPathAsync`/`ScanTargetsAsync`, validate-before-spawn, `-w -N -p 2 -z -r`, `-a 20` single-path default (operator timeout min 20 multi-target), UTF-8 stdout/stderr, bounded clean kill, never auto-delete/quarantine; `rules/windows_baseline.yar` 5 low-FP rules + csproj PreserveNewest copy; comparison + smoke in `docs/YARA_BEST_PRACTICE.md`. Forge/quarantine/verdict/scheduled/Scan Targets preserved.
- License Commands: short intro, grouped inputs, counted section headers, compact cards title+[Copy]+[Details]+badges, one-line muted purpose, collapsible/hover detail, selectable command; 24 commands + substitution + copy-only + invalid-disables-Copy preserved; AuditGeometry `License.Commands`.
- Roslyn 189 exit 0, i18n 678/678, nav 26, Overview untouched; Windows pending. Smoke: YARA missing-engine/clean/harmless-match/cancel/timeout + License EN/VN light/dark DPI screenshots, geometry issues=0.

### YARA Scan Targets layout (2026-12-19, pending CI + Windows smoke)

- Backup `_backup_Pre_1.0.3_yara-scan-targets_2026-12-19/` local-only verified (317 items, exclusions checked); nothing pruned, never commit backup.
- Root cause fixed 80px target row + fixed 104px log/status row clipping wrapping toolbars/verdict at DPI; options+Scan+Cancel crammed in one bar, unequal subtle quick buttons.
- Layout/highlight only, logic/handlers preserved, Overview untouched: AutoSize section cards Target path+Browse/segmented quick targets, Scan options+primary Scan/Cancel+Status & verdict/log, Running processes fills height. Padding 20, 18/13/10/9 typography, muted body, accent primary only, wrap, single-language + hovers, PanelUi.AuditGeometry `Yara.ScanTargets` log.
- Roslyn 189 exit 0, i18n 675/675 recounted, nav 26; Windows pending. Smoke: EN/VN light/dark DPI 100/150/200 screenshot, quick/Startup/process scan, Cancel verdict Incomplete, geometry issues=0.

### Restore point creation diagnostics (2026-12-19, pending CI + Windows smoke)

- Backup `_backup_Pre_1.0.3_restore-point-diagnostics_2026-12-19/` local-only verified; nothing pruned.
- Root cause generic swallowed WMI result/no preflight. New RestorePointHelper: admin/protection shadow-storage/policy DisableSR+DisableConfig/VSS+swprv/free space/frequency/latest point; detailed return code/HRESULT/next step; verify new sequence only.
- UI diagnostics + Enable System Protection confirm/allocation increase-only/retry + Open Settings; never disable/shrink/policy override. CIS/Playbook reuse helper. Overview untouched.
- Roslyn 189 exit 0, i18n 678/678, nav 26; Windows pending. Smoke: protection off -> enable -> retry sequence; policy/service/disk/frequency cases; logs [restore-point].

### License copy button + Fonts preview + layout guard (2026-12-19, pending CI + Windows smoke)

- Backup `_backup_Pre_1.0.3_license-copybtn-fonts-layout_2026-12-19/` local-only verified.
- License Commands: no row-click/Click-to-copy; Title+[Copy], Verified/Conditional+risk badges, detailed Purpose/When/Result/Admin/Risk/Undo app-language, selectable readonly command, live substitution, invalid disables Copy with reason. 24 commands Microsoft-docs verified: 8 Verified/16 Conditional/0 Deprecated; `/chngpid` replaced by `/dstatusall`; ospp volume-LTSC only.
- Integrator Fonts preview measured AutoSize/bounded font/contrast; PanelUi geometry guard + DESIGN_SYSTEM §10. Overview untouched.
- Roslyn 188 exit 0, i18n 678/678, nav 26; Windows pending. Next: push, CI, ZIP after b20261219.0924.52, smoke License copy/select + Fonts preview DPI/light-dark, check [Geometry] logs.

### License Commands invisible rows fix (2026-12-19, pending CI + Windows smoke)

- Backup `_backup_Pre_1.0.3_license-commands-rows_2026-12-19/` local-only.
- Root cause Dock=Fill panels in AutoSize rows collapsed; explicit 64px cards/34px headers, padding 20, wrapped muted intro, responsive inputs, vertical scroll, geometry/catalog logs. Copy-only preserved, Overview untouched.
- Catalog audit 24: Windows 13, PowerShell 3, Office 8; first win-dli, last office-remhst.
- Roslyn 188 exit 0, i18n 678/678, nav 26; Windows pending.

### History & Recovery merge + CIS profiles + YARA rule packs (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_history-recovery-cis-yara_2026-12-19/` local-only, never commit.
- **History & Recovery:** Dashboard & History + Restore & Undo merged, nav 27 → 26;
  System & Scan History | Restore & Undo subtabs preserved. Real-time Dashboard UI removed
  after dependency audit; `SystemDashboardHelper` kept untouched because Overview depends
  on it. Overview code untouched.
- **Overview protected:** governance rule recorded — no Overview-affecting code without
  explicit owner confirmation.
- **CIS Benchmark:** renamed from CIS Benchmark Win11; Windows 11 profile default,
  Windows 10 profile persisted; 19 vs 18 counted controls, Copilot not counted on Win10,
  honest subset/not-full-benchmark wording.
- **YARA packs:** catalog YARA Forge Core/Extended/Full with GitHub digest verification,
  user confirmation, traversal/executable guards, staging compile validation, additive
  `rules\packs\` install, enable/disable, per-pack rollback; signature-base/Elastic
  documented-only.
- **Version diff:** `VERSION_DIFF_1.0.3_vs_1.0.2.md` created and maintained every batch.
- **Verification:** Roslyn net48 `/warn:4 /warnaserror` 188 files exit 0; i18n 678/678;
  nav 26. Windows/CI not yet proven.

# Session Checkpoint — AIO Tools IT Helpdesk

<!-- toc:start -->
## 📑 Table of Contents

- [Backup retention rule + inventory (2026-12-19, docs-only, no backup taken)](#backup-retention-rule--inventory-2026-12-19-docs-only-no-backup-taken)
- [1. Completed Work (Phase 1 Ready for CI Build & Windows Test)](#1-completed-work-phase-1-ready-for-ci-build--windows-test)
- [1b. Phase 2 Implemented (Owner-Confirmed Feature Set, Pending Windows Smoke Test)](#1b-phase-2-implemented-owner-confirmed-feature-set-pending-windows-smoke-test)
- [1c. Owner-Confirmed Feature Set (2026-12-18 23:12)](#1c-owner-confirmed-feature-set-2026-12-18-2312)
- [1d. UI Pass 2 + Network Toolbox (2026-12-18 23:44-23:45 owner feedback, pending CI + screenshot smoke test)](#1d-ui-pass-2--network-toolbox-2026-12-18-2344-2345-owner-feedback-pending-ci--screenshot-smoke-test)
- [1e. Hardware Tab Rework (2026-12-18 23:50 owner Storage review, pending CI + screenshot smoke test)](#1e-hardware-tab-rework-2026-12-18-2350-owner-storage-review-pending-ci--screenshot-smoke-test)
- [1f. Dashboard Live Monitor Fix — Batch 0 (2026-12-18 late, owner screenshot, pending CI + Windows smoke test)](#1f-dashboard-live-monitor-fix--batch-0-2026-12-18-late-owner-screenshot-pending-ci--windows-smoke-test)
- [1g. Report & Dispatch Hardening — Batch B Items 4-7 (2026-12-18 late, pending CI + Windows smoke test)](#1g-report--dispatch-hardening--batch-b-items-4-7-2026-12-18-late-pending-ci--windows-smoke-test)
- [1h. Asset Management — Batch C Items 8-10 (2026-12-19, pending CI + Windows smoke test)](#1h-asset-management--batch-c-items-8-10-2026-12-19-pending-ci--windows-smoke-test)
- [1i. Comprehensive ISO System Report — Batch G + CS0219 CI Fix (2026-12-19, pending CI + Windows smoke + browser/print render)](#1i-comprehensive-iso-system-report--batch-g--cs0219-ci-fix-2026-12-19-pending-ci--windows-smoke--browserprint-render)
- [1j. YARA Quarantine / Rule Pack / Scheduled Scan — Batch D Items 11-13 (2026-12-19, pending CI + Windows smoke test)](#1j-yara-quarantine--rule-pack--scheduled-scan--batch-d-items-11-13-2026-12-19-pending-ci--windows-smoke-test)
- [1k. Network Public IP / Speed Test / Wake-on-LAN / Scan History — Batch E Items 14-16 (2026-12-19, pending CI + Windows smoke test)](#1k-network-public-ip--speed-test--wake-on-lan--scan-history--batch-e-items-14-16-2026-12-19-pending-ci--windows-smoke-test)
- [1l. Knowledge Wiki + Detailed Hover DE/FR/ES/PT — Batch F Items 17-18 (2026-12-19, pending CI + Windows language-switch smoke test)](#1l-knowledge-wiki--detailed-hover-defrespt--batch-f-items-17-18-2026-12-19-pending-ci--windows-language-switch-smoke-test)
- [1m. Waiting List — Docs Batch (2026-12-19, docs only, nothing implemented)](#1m-waiting-list--docs-batch-2026-12-19-docs-only-nothing-implemented)
- [2. Immediate Next Steps on Resume](#2-immediate-next-steps-on-resume)
- [1n. v1.0.3 Preview Batch 0 — Backup, Roadmap, Version Bump (2026-12-19, docs/version only)](#1n-v103-preview-batch-0--backup-roadmap-version-bump-2026-12-19-docsversion-only)
- [1o. v1.0.3 Batch 1 — Global Restore Default / Undo + Restore Point (2026-12-19, pending CI + Windows smoke test)](#1o-v103-batch-1--global-restore-default--undo--restore-point-2026-12-19-pending-ci--windows-smoke-test)
- [1p. v1.0.3 Batch 2 — Detailed CIS Checklist (2026-12-19, pending CI + Windows smoke test)](#1p-v103-batch-2--detailed-cis-checklist-2026-12-19-pending-ci--windows-smoke-test)
- [1q. v1.0.3 Batch 3 — Browser-Extension Audit + MFA/Account Posture (2026-12-19, pending CI + Windows smoke test)](#1q-v103-batch-3--browser-extension-audit--mfaaccount-posture-2026-12-19-pending-ci--windows-smoke-test)
- [1r. v1.0.3 Batch 4 — Secure Erase / Media Sanitization, NIST SP 800-88 (2026-12-19, pending CI + Windows smoke test)](#1r-v103-batch-4--secure-erase--media-sanitization-nist-sp-800-88-2026-12-19-pending-ci--windows-smoke-test)
- [1s. v1.0.3 Batch 5 — Modern Overview dashboard (2026-12-19, pending CI + Windows smoke test)](#1s-v103-batch-5--modern-overview-dashboard-2026-12-19-pending-ci--windows-smoke-test)
- [1t. v1.0.3 Packaging — Published Exe Rename (2026-12-19, pending CI packaging run + Windows smoke test)](#1t-v103-packaging--published-exe-rename-2026-12-19-pending-ci-packaging-run--windows-smoke-test)
- [1u. Remaining-features Batch R1 — Diagnostics Profiles, GPU/Peripherals, Scan Timeline, Sensor Strip (2026-12-19, pending CI + Windows smoke test)](#1u-remaining-features-batch-r1--diagnostics-profiles-gpuperipherals-scan-timeline-sensor-strip-2026-12-19-pending-ci--windows-smoke-test)
- [1v. Remaining-features Batch R2 — Alerts, Audit Chain, License, PDF, Playbooks (2026-12-19, pending CI + Windows smoke test)](#1v-remaining-features-batch-r2--alerts-audit-chain-license-pdf-playbooks-2026-12-19-pending-ci--windows-smoke-test)
- [1w. Remaining-features Batch R3 — Drivers, Encrypted Wi-Fi, ICO, Hover, Wiki, Cloud Readiness (2026-12-19, pending CI + Windows smoke test)](#1w-remaining-features-batch-r3--drivers-encrypted-wi-fi-ico-hover-wiki-cloud-readiness-2026-12-19-pending-ci--windows-smoke-test)
- [1x. Final Total Review + Aesthetics Polish (2026-12-19, pending CI + Windows screenshot smoke test)](#1x-final-total-review--aesthetics-polish-2026-12-19-pending-ci--windows-screenshot-smoke-test)
- [1y. Utilities Batch — PDF Tools / Screenshot / File Compression (2026-12-19, pending CI + Windows smoke test)](#1y-utilities-batch--pdf-tools--screenshot--file-compression-2026-12-19-pending-ci--windows-smoke-test)
- [1z. Final Checkpoint — v1.0.3 Preview Completed Locally, Pending CI / Smoke / Owner Confirmation (2026-12-19)](#1z-final-checkpoint--v103-preview-completed-locally-pending-ci--smoke--owner-confirmation-2026-12-19)
- [1aa. Detailed Hover Explanations on All Tabs (2026-12-19, owner request, pending CI + Windows hover smoke)](#1aa-detailed-hover-explanations-on-all-tabs-2026-12-19-owner-request-pending-ci--windows-hover-smoke)
- [1ab. Build-Stamped Artifact Naming Rule (2026-12-19, owner request, pending CI run)](#1ab-build-stamped-artifact-naming-rule-2026-12-19-owner-request-pending-ci-run)
- [App run logs + startup index -1 isolation (2026-12-19)](#app-run-logs--startup-index--1-isolation-2026-12-19)
- [Owner-ordered revert to pre-enhance v1.0.3 (2026-12-19)](#owner-ordered-revert-to-pre-enhance-v103-2026-12-19)
- [Selective re-apply on pre-enhance v1.0.3 (2026-12-19)](#selective-re-apply-on-pre-enhance-v103-2026-12-19)
- [Pre_1.0.3 Checkpoint — Backup + State Freeze (2026-12-19)](#pre103-checkpoint--backup--state-freeze-2026-12-19)
- [Overview realtime widgets polish (2026-12-19, pending CI + Windows smoke)](#overview-realtime-widgets-polish-2026-12-19-pending-ci--windows-smoke)
- [Toggle Catalog live-state batch (2026-12-19)](#toggle-catalog-live-state-batch-2026-12-19)
- [Full Feature Audit Pre_1.0.3 (2026-12-19, pending CI + Windows smoke + owner confirmation)](#full-feature-audit-pre103-2026-12-19-pending-ci--windows-smoke--owner-confirmation)
- [UI Simplify Pre_1.0.3 backup+state freeze (2026-12-19)](#ui-simplify-pre103-backupstate-freeze-2026-12-19)
- [UI Simplify Pre_1.0.3 — Overview + toggles + English HTML report (2026-12-19)](#ui-simplify-pre103--overview--toggles--english-html-report-2026-12-19)
- [Combine-rename Pre_1.0.3 backup+state freeze (2026-12-19)](#combine-rename-pre103-backupstate-freeze-2026-12-19)
- [Combine General + Windows Features + header/menu overlap fix (2026-12-19, pending CI + Windows smoke)](#combine-general--windows-features--headermenu-overlap-fix-2026-12-19-pending-ci--windows-smoke)
- [Part 2 — Optimizer rename audit + Uninstall Software (2026-12-19, pending CI + Windows smoke)](#part-2--optimizer-rename-audit--uninstall-software-2026-12-19-pending-ci--windows-smoke)
- [FINAL — Combine-rename-README batch complete (Parts 1–3, 2026-12-19, pending CI + Windows smoke)](#final--combine-rename-readme-batch-complete-parts-13-2026-12-19-pending-ci--windows-smoke)
- [Devices-YARA-Overview Pre_1.0.3 backup+state freeze (2026-12-19)](#devices-yara-overview-pre103-backupstate-freeze-2026-12-19)
- [FINAL — Devices-YARA-Overview batch complete (2026-12-19, pending CI + Windows smoke)](#final--devices-yara-overview-batch-complete-2026-12-19-pending-ci--windows-smoke)
- [Options-fix Pre_1.0.3 backup+state freeze (2026-12-19)](#options-fix-pre103-backupstate-freeze-2026-12-19)
- [FINAL — Options-fix batch complete (2026-12-19, pending CI + Windows smoke)](#final--options-fix-batch-complete-2026-12-19-pending-ci--windows-smoke)
- [Health-report Pre_1.0.3 backup+state freeze (2026-12-19)](#health-report-pre103-backupstate-freeze-2026-12-19)
- [Health report + app-language + Overview/Options plain-visible final (2026-12-19)](#health-report--app-language--overviewoptions-plain-visible-final-2026-12-19)
- [Overview/Options failsafe batch - FREEZE (2026-12-19)](#overviewoptions-failsafe-batch---freeze-2026-12-19)
- [Overview/Options failsafe + light default - FINAL (2026-12-19, local only)](#overviewoptions-failsafe--light-default---final-2026-12-19-local-only)
- [YARA status fix - FREEZE (2026-12-19)](#yara-status-fix---freeze-2026-12-19)
- [YARA status fix - FINAL (2026-12-19, local only, pending CI + Windows smoke)](#yara-status-fix---final-2026-12-19-local-only-pending-ci--windows-smoke)
- [General redesign - FINAL (2026-12-19, local only, pending CI + Windows smoke)](#general-redesign---final-2026-12-19-local-only-pending-ci--windows-smoke)
- [General standard toggle sizing - FINAL (2026-12-19, local only, pending CI + Windows smoke)](#general-standard-toggle-sizing---final-2026-12-19-local-only-pending-ci--windows-smoke)
- [Options original-standard - FREEZE / backup+audit only (2026-12-19)](#options-original-standard---freeze--backupaudit-only-2026-12-19)
- [Options original-standard - FINAL (2026-12-19, local only, pending CI + Windows smoke)](#options-original-standard---final-2026-12-19-local-only-pending-ci--windows-smoke)
- [Dashboard network-compact - FINAL (2026-12-19, local only, pending CI + Windows smoke)](#dashboard-network-compact---final-2026-12-19-local-only-pending-ci--windows-smoke)

<!-- toc:end -->

## License copy commands + watermark toggle (2026-12-19)

### License copy commands + watermark toggle + single-language UI (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_license-copy-watermark_2026-12-19/` local-only
  (6 entries: Optimizer + `version.txt` 1.0.3 + 4 docs; sizes verified;
  exclusions honored; never commit). Keep-5: nothing pruned.
- **License copy-only:** removed elevated PowerShell auto-run entirely;
  click = copy exact CMD/PowerShell command + toast/status. Check/Manage/KMS
  groups, 24 rows (slmgr /dli /dlv /xpr /ipk /ato /upk /cpky /rearm /rilc
  /skms /ckms, winver, slui 3; PS CIM OA3 + partial + Get-ComputerInfo;
  ospp /dstatus /inpkey /act /unpkey /sethst /setprt /remhst /chngpid legacy,
  detected path/honest missing). Top fields substitute after validation;
  missing/invalid blocks copy. Risk badge; What/Click/Don't/Caution hover;
  app language only.
- **Watermark toggle:** `desktop_watermark_hide` in General/Explorer catalog;
  ON hide PaintDesktopVersion=0, OFF show=1, absent=hidden; real-registry
  read, undo record via catalog, Explorer restart prompt (not forced),
  cosmetic/not-activation honesty in name hover + apply message.
- **Single-language UI:** EN+VN side text removed from labels/descriptions/
  hovers/status/detail across License/Overview/Restore/Browser-Account/
  Alerts/Playbooks/SecureErase/Cloud/Utilities/alerts/obsolete note; docs/
  report exceptions kept; i18n preserved + new keys EN/VN.
- **Files:** `Optimizer/LicenseAdminHelper.cs`, `Optimizer/Controls/SoftwareLicensePanel.cs`, `Optimizer/ToggleCatalog.cs`, `Optimizer/ToggleStateReader.cs`, `Optimizer/Controls/OverviewPanel.cs`, `Optimizer/Controls/RestoreUndoPanel.cs`, `Optimizer/Controls/BrowserAccountSecurityPanel.cs`, `Optimizer/Controls/NotificationAuditPanel.cs`, `Optimizer/Controls/PlaybooksPanel.cs`, `Optimizer/Controls/SecureErasePanel.cs`, `Optimizer/Controls/CloudReadinessPanel.cs`, `Optimizer/Controls/UtilitiesPanel.cs`, `Optimizer/AlertCenterHelper.cs`, `Optimizer/SecureEraseHelper.cs`, `Optimizer/Forms/MainForm.cs`, `Optimizer/Resources/i18n/EN.json`, `Optimizer/Resources/i18n/VN.json`, README/CHANGELOG/CHECKPOINT/PROJECT_INSTRUCTIONS.
- **Verification:** Roslyn net48 warnaserror 187 files exit 0; i18n 675/675;
  nav 27; hover duplicates none. NOT Windows-proven — smoke: click /dli
  (copied only, no window opens, paste in elevated CMD works), /ipk with
  empty/bad key blocked, valid key substituted + field cleared, KMS host/port
  + Office last-5/setprt substitution, ospp missing honesty, watermark
  ON/OFF + Explorer restart prompt + undo, VN app shows VN only / EN app EN
  only (labels, hovers, status), light+dark, 125/150% DPI no clipping.
- **Commit:** `Preview_1.0.3_License copy commands watermark toggle`.

## License command subtab + PowerShell (2026-12-19)

### License command subtab + PowerShell (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_license-commands_2026-12-19/` local-only (6 entries:
  Optimizer + `version.txt` 1.0.3 + 4 docs; exclusions verified; never commit).
  Keep-5: nothing pruned (pruning needs verified replacement + owner-confirmed list).
- **Diagnosis:** hidden cscript + buried output + 4 unlabeled inputs (tooltip-only
  placeholders, masked key box, fixed-height flow) made admin commands seem broken.
- **Change:** admin buttons converted to `3 · License Commands / Lệnh bản quyền`
  subtab (nav 27 unchanged), Windows/Office groups, 16 documented commands with
  name/description EN/VN, exact monospace `cscript //nologo` command, risk badge.
  Left-click = copy exact command + visible elevated PowerShell `-NoExit`
  (`-EncodedCommand` Base64 UTF-16LE, validated substitutions, prompt for
  key/KMS host-port/last-5, destructive confirm default No before copy/run).
  ospp.vbs documented-path search (Office16/15/14, both Program Files roots),
  honest not-found, re-check button. Full-key EN/VN explanation (OA3 full;
  installed partial last-5; digital license may have none; no DigitalProductId
  decoding) + optional DPAPI-CurrentUser owner key vault (explicit show/copy,
  delete, never logged/exported/reported). Labeled inputs, 18/13/10/9 type,
  auto-height wrap, light/dark.
- **Files:** `Optimizer/LicenseAdminHelper.cs`,
  `Optimizer/Controls/SoftwareLicensePanel.cs`,
  `Optimizer/Resources/i18n/EN.json`, `Optimizer/Resources/i18n/VN.json`,
  README/CHANGELOG/CHECKPOINT/PROJECT_INSTRUCTIONS.
- **Verification:** Roslyn net48 `/warn:4 /warnaserror` 187 files exit 0;
  i18n 671/671; nav 27. NOT Windows-proven — smoke: open License Commands,
  click /dli (UAC, PS window stays, output visible, clipboard = exact command),
  click a destructive row and answer No (nothing copied/run), prompt validation
  rejects a bad key/host, Office rows match ospp.vbs presence, vault save/show/
  copy/delete, light+dark, VN labels, no clipping at 125/150% DPI.
- **Commit:** `Preview_1.0.3_License command subtab PowerShell`.

## License admin + colored tab icons (2026-12-19)

### License admin + colored tab icons (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_license-icons_2026-12-19/` local-only; never commit.
- **Crash root cause:** license `SelectedIndexChanged` re-rendered and re-selected the row,
  recursing until stack overflow. Selection now only updates detail; render is guarded.
- **Auto-show:** own-machine OA3 key full when present; Windows/Office installed keys
  partial last-5 only (documented Microsoft exposure; no DigitalProductId decoding).
  Keys never logged/exported/reported; copy explicit.
- **Admin:** documented `slmgr.vbs` view/detailed/expiry/install/activate/uninstall/
  clear-registry/rearm/KMS set-clear and `ospp.vbs` status/install/uninstall-last5/
  activate/KMS set-remove. Validated inputs, destructive confirmations, timeout,
  no shell, output key-redacted, KMS only owner-typed organization host.
- **Icons:** 27 distinct colored vector glyphs (Overview Home vs Dashboard Gauge),
  contrast-checked light/dark, sidebar + page title.
- **Verification:** Roslyn net48 `/warn:4 /warnaserror` 187 files exit 0; i18n 665/665;
  nav 27. NOT Windows-proven.
- **Commit:** `Preview_1.0.3_License admin colored tab icons`.




## Backup retention rule + inventory (2026-12-19, docs-only, no backup taken)

- Global Backup Policy written to README governance + PROJECT_INSTRUCTIONS R20 (see CHANGELOG). No backup was
  created for this docs-only rule edit, per the rule itself. **No backup was deleted.**
- Inventory (metadata only, newest first; directory sizes not reported by the file API): 19 `_backup_*`
  folders.
- **Keep — latest 5:** `_backup_Pre_1.0.3_options-original-standard_2026-12-19/` ,
  `_backup_Pre_1.0.3_general-standard_2026-12-19/` , `_backup_Pre_1.0.3_yara-general-design_2026-12-19/` ,
  `_backup_Pre_1.0.3_overview-options-failsafe_2026-12-19/` , `_backup_Pre_1.0.3_health-report_2026-12-19/` .
- **Keep — protected baseline:** `_backup_v1.0.2_2026-12-19/` (last owner-confirmed baseline; prune only after
  a newer owner-confirmed baseline replaces it).
- **Prune candidates (13, awaiting owner confirmation — do not delete yet):**
  `_backup_Pre_1.0.3_options-fix_2026-12-19/` , `_backup_Pre_1.0.3_devices-yara-overview_2026-12-19/` ,
  `_backup_Pre_1.0.3_combine-rename_2026-12-19/` , `_backup_Pre_1.0.3_ui-simplify_2026-12-19/` ,
  `_backup_Pre_1.0.3_full-audit_2026-12-19/` , `_backup_Pre_1.0.3_toggles_2026-12-19/` ,
  `_backup_Pre_1.0.3_2026-12-19/` , `_backup_v1.0.3_enhanced_scrambled_2026-12-19/` ,
  `_backup_v1.0.3_pre-uifix_2026-12-19/` , `_backup_v1.0.3_pre-enhance_2026-12-19/` ,
  `_backup_v1.0.3_pre-hover_2026-12-19/` , `_backup_v1.0.3_preview_2026-12-19/` , `_backup_v1.0.0/` .
- Next: owner confirms prune list (or edits it) → delete exactly those folders → recount = 6 (5 latest +
  protected 1.0.2 baseline) until 1.0.3 is owner-confirmed.
- Commit: `Preview_1.0.3_Backup retention keep five rule` (README.md, PROJECT_INSTRUCTIONS.md, CHANGELOG.md,
  CHECKPOINT.md).

- **Date:** 2026-12-18 23:12 (Asia/Ho_Chi_Minh) — owner confirmed the feature set is temporarily stable ("tạm
  ổn")
- **Baseline version:** last owner-confirmed `1.0.2` ; **v1.0.3 Preview in progress since 2026-12-19**
  (`version.txt` = `1.0.3` for development, NOT released/confirmed — see §1n)
- **Workspace Path:** `/Users/Anonymous/NTphuongPro/Knowledge/MyLabs/03_MiniProJect/AIO_Tools_ITHelpdesk`
- **GitHub Repository:** `https://github.com/peternguyenxnk/AIO_Tools_ITHelpdesk` (branch: `main` )
- **Upstream Reference:** `01_OriginalSourceCode/` (excluded in `.gitignore` )

---

## 1. Completed Work (Phase 1 Ready for CI Build & Windows Test)

| Module | Key Files | Status |
|---|---|---|
| **Core Stabilization & Repo URLs** | `Optimizer/Constants.cs`, `Optimizer/Forms/MainForm.cs`, `.gitignore` | ✅ Fixed `peternguyenxnk/AIO_Tools_ITHelpdesk` (`main`) URLs & excluded `01_OriginalSourceCode/` |
| **Pro Obsidian Dark UI & Typography** | `Optimizer/Theme/Palette.cs`, `Optimizer/Theme/Typography.cs`, `Optimizer/OptionsHelper.cs` | ✅ Obsidian Slate Dark default (`#14171F`, `#38BDF8` accent), `Segoe UI Variable` / `Inter` / `Cascadia Mono` |
| **Header Overlap Fix & Bottom Status Bar** | `Optimizer/Forms/MainForm.cs` (`BottomStatusBar`) | ✅ Moved OS / Bitness / .NET / Hostname to single-line bottom status bar |
| **First-Run Language Default (EN)** | `Optimizer/Forms/FirstRunForm.cs`, `Optimizer/Program.cs` | ✅ English pre-selected by default on first launch (`FirstRunForm`) |
| **Execution Control v2** | `Optimizer/Controls/ExecutionControlPanel.cs`, `Optimizer/Utilities.cs`, `Optimizer/SilentOps.cs` | ✅ Horizontal tabs, multi-column Red/Green/Amber live Registry/IFEO table, HKCU Test Mode, syntax-highlighted inspector, pending-changes `Apply` |
| **Network Monitor & Diagnostics** | `Optimizer/NetworkMonitor.cs`, `Optimizer/NetworkScanner.cs`, `Optimizer/Controls/NetworkMonitorPanel.cs` | ✅ Fixed `MIB_IPNETROW` crash, added PID-mapped TCP/UDP (`GetExtendedTcpTable`/`UdpTable`), 8-tab UI with live throughput chart |
| **CIS Benchmark Win11 + Restore Defaults** | `Optimizer/CisBenchmarkHelper.cs`, `Optimizer/Controls/CisBenchmarkPanel.cs` | ✅ 19 live-probed Win11 CIS L1/L2 controls, compliance score `%`, impact/risk comments, System Restore Point, Restore Defaults |
| **Devices, Drivers, Wi-Fi & Health** | `Optimizer/DeviceDriverHelper.cs`, `Optimizer/Controls/DeviceDriverPanel.cs` | ✅ 4 tabs: PnP Device Health, `pnputil` Driver Backup/Install/Remove + Vendor Links, Wi-Fi Password Backup/Restore, Health & 12 Admin Tools |
| **ISO/IEC 27001 Audit & Dispatch** | `Optimizer/Controls/ApplicationConfigPanel.cs`, `Optimizer/AuditReportGenerator.cs`, `Optimizer/ReportDeliveryService.cs` | ✅ HTML report with SHA-256 + Teams/Slack/Discord/Telegram/SMTP |
| **CI/CD Packaging & Docs** | `.github/workflows/build.yml`, `.github/workflows/ci.yaml`, `README.md`, `ROADMAP.md` | ✅ Automated `windows-latest` MSBuild + `Optimizer-Release` artifact |

---

## 1b. Phase 2 Implemented (Owner-Confirmed Feature Set, Pending Windows Smoke Test)

| Module | Key Files | Status |
|---|---|---|
| **Real-Time Dashboard & System History** | `Optimizer/SystemDashboardHelper.cs`, `Optimizer/Controls/DashboardPanel.cs` | ✅ Live CPU/RAM/Disk/Network gauges + sparklines; `Win32_ReliabilityRecords` + Event Log timeline (crash/hang/BSOD/unexpected shutdown), CSV export |
| **YARA Malware & IOC Triage** | `Optimizer/YaraScannerHelper.cs`, `Optimizer/Controls/YaraScannerPanel.cs`, `rules/`, `tools/yara-release.json`, `scripts/package-release.ps1` | ✅ Dedicated YARA Scanner menu; safe `yara64.exe` CLI, rule-pack management + validation, folder/Downloads/Temp/Startup/process scans, SHA-256 findings, ISO 27001 Section 7 attachment. Owner chose release-ZIP bundling: CI downloads pinned official YARA 4.5.5 win64, verifies SHA-256, and packages `tools/yara64.exe` + `rules/` + BSD license |
| **Core Hardware Diagnostics** | `Optimizer/HardwareDiagnosticsHelper.cs`, `Optimizer/Controls/DiagnosticsPanel.cs` | ✅ Quick Test + CPU/RAM stress (verified), SMART/health + disk speed, network latency/DNS, battery wear; classified results + CSV |
| **Shared UI + Integration** | `Optimizer/Controls/PanelUi.cs`, `Optimizer/Forms/MainForm.cs`, `Optimizer/AuditReportGenerator.cs`, `Optimizer/Optimizer.csproj` | ✅ Three classified tabs (Monitoring → Security Triage → Hardware Diagnostics) before Application Config; helper/UI separation per module |

**CI evidence so far (owner-pasted logs, 2026-12-18 evening):** first run failed `CS0160` in `PanelUi.cs`
(catch ordering — fixed, logged in `PROJECT_INSTRUCTIONS.md` Build Issues Log)

next run passed MSBuild, downloaded pinned YARA 4.5.5, verified SHA-256 `352396c8…0163e4` ,
`yara64.exe --version` OK, then failed validating the template rule's unreferenced `$placeholder` string (fixed
to `$placeholder and false` , logged).

Owner then confirmed the feature set is temporarily stable at 23:12 and asked for this checkpoint.

**Not yet verified:** Windows 10/11 runtime smoke test from the packaged ZIP (Dashboard gauges/history, YARA
bundled engine auto-locate + template validation + Downloads scan, Diagnostics Quick Test, ISO report YARA
section). Do not bump the version or publish a release until the owner confirms a completed version after smoke
testing.

---

## 1c. Owner-Confirmed Feature Set (2026-12-18 23:12)

| Category | Features |
|---|---|
| **System Hardening & Privacy** | General / Windows 10-11 / Advanced tweaks, privacy & telemetry controls, performance & services, UI/policy options, silent JSON automation + CLI switches |
| **Security & Compliance** | Execution Control (script extensions, interpreters, LOLBins), CIS Benchmark Windows 11 (score, restore point, Restore Defaults), **YARA Scanner** (Phase 2) |
| **Monitoring & Diagnostics** | **Dashboard & History** (Phase 2), Network Monitor, Network/Pinger + DNS switcher, Disk Activity, Hardware Inspector, **Hardware Diagnostics** (Phase 2), Devices & Drivers |
| **Classic Helpdesk Utilities** | Uninstall Software (Microsoft Store/UWP apps),  Startup Manager, Apps Downloader, Cleaner, File Handles unlocker, HOSTS Editor, Registry repair, Integrator |
| **Reporting & Configuration** | Application Config + ISO/IEC 27001 HTML audit report (SHA-256 digest, Teams/Slack/Discord/Telegram/SMTP dispatch, YARA Section 7), Options |

**Working rules confirmed this session:** re-read README + project .md files before every session
(multi-agent); log every error with root cause/fix/prevention in `PROJECT_INSTRUCTIONS.md` Build Issues Log;
commit names `Preview_<Version>_<Short change or error name>` given before every push

YARA engine bundled in release ZIP (`tools/yara64.exe`), rules stay external in `rules/` for easy IOC updates
(not embedded in the exe); backups local only, `01_OriginalSourceCode/` never touched.

---

## 1d. UI Pass 2 + Network Toolbox (2026-12-18 23:44-23:45 owner feedback, pending CI + screenshot smoke test)

- Detailed tweak hovers completed to **69 EN + 69 VN** (Windows 11/Advanced VN added).
- **UWP Apps renamed to Uninstall Software** (EN.json labels; internal names unchanged); Apps tab larger fonts;
  logo redrawn in code (original white mask, red accents, dark rounded square in `Theme/LogoArt.cs` ;
  `optimizer.ico` exe/taskbar icon unchanged - follow-up to regenerate).
- Cleaner rebalanced: category column 44%, larger fonts, right summary guidance + selected count before
  Analyze.
- **Network Toolbox** new tab beside Ping/DNS: Overview / Traceroute / DNS Lookup (A/AAAA/CNAME/MX/TXT/NS) /
  Port Checker / Quick Fix (Flush DNS, DHCP renew, Winsock/TCP-IP reset with confirmation);
  `NetworkToolsHelper.cs` + `Controls/NetworkToolsPanel.cs` , async/cancellable, beginner hovers, shortcuts to
  Network Monitor instead of duplicating LAN/Wi-Fi/Connections.
- Unverified: compile (no MSBuild here), logo at small size, Cleaner balance/buttons, Uninstall Software label,
  Apps fonts, Windows 11 hovers VN/EN, Network Toolbox tools on Windows.

---

## 1e. Hardware Tab Rework (2026-12-18 23:50 owner Storage review, pending CI + screenshot smoke test)

- **Root cause:** of duplicate partitions: `IndiciumHelper.GetVolumes()` appended to static `Volumes` without
  clearing (same for network adapters/peripherals) - every refresh duplicated rows.
- Fixed by clearing per query + dedupe by volume DeviceID in `HardwarePanel` ; identical CPUs grouped,
    NICs/peripherals deduped, Save/Copy duplicate-free.
- Storage: partition cards (letter + label + filesystem, Used/Free bars, amber <15% / red <10% free), disk
  summary (model/interface NVMe/SATA/USB/virtual/firmware/serial/health badge), consistent GiB (decimal GB once
  in summary), friendly SMART not-exposed wording, SSD temperature/wear/power-on hours/uncorrected errors via
  `MSFT_StorageReliabilityCounter` when exposed, Measure speed / Quick SMART buttons navigate to Hardware
  Diagnostics.
- All Hardware tabs: per-tab summary, PASS/INFO/WARN/FAIL badge chips (INFO amber), RAM slot/part + in-use %,
  GPU driver version/date, NIC link speed, battery wear guidance.
- Unverified: compile, Storage dedupe/cards/badges on VM + real NVMe/SATA, SMART wording, speed-link
  navigation, other tabs at wide/narrow widths.

---

## 1f. Dashboard Live Monitor Fix — Batch 0 (2026-12-18 late, owner screenshot, pending CI + Windows smoke test)

- Screenshot evidence: giant empty rings filling the cards, CPU/MEMORY (RAM)/DISK/NETWORK labels clipped at
  top, values "—", status stuck "Sampling..." at 5 s refresh.
- **Root causes:** (1) `DashboardPanel` constructor called `SampleLive()` before the handle existed (panel
  created inside a not-yet-selected tab); `PanelUi.Ui` dropped the completion callback when `!IsHandleCreated`
  , so `_sampling` never reset and all later samples were refused — timer/visibility logic could never recover.
- (2) Gauge row was `SizeType.Percent` , so cards stretched to full window height and the arc (diameter from
    card width, title/detail/sparkline at fixed offsets) filled/clipped them.
- (3) First-sample deltas (CPU/network/disk) had no warm-up, so even a working first sample showed N/A for a
    full interval; sampling errors were swallowed silently.
- **Fix:** `PanelUi.Ui` queues for `HandleCreated` (exactly-once gate); sampling starts on
  handle/visibility/tab-show and every tick re-checks handle+visibility+selected tab+pause without latching;
  warm-up = `LiveMonitor.ResetBaselines()` + 450 ms + real sample (values in ~0.5 s); Pause/Resume + 1/2/5 s
  interval restart/apply immediately; errors in status + log
- helper primed/thread-locked baselines, `WarmingUp` flag, API-failure warnings, capped adapter summary.
- Gauge cards bounded ~302 px (2×2 wrap < ~860 px, ~262 px cards), zoned geometry
    (title/arc/value/detail/sparkline), per-metric accents (CPU violet, RAM cyan, Disk amber/orange, Network
    green), gradient arc amber ≥75% / red ≥90%, colored sparkline + fill, accent border/tint, beginner hovers.
- History range auto-refreshes; filter/CSV unchanged.
- Files: `Optimizer/Controls/DashboardPanel.cs` , `Optimizer/Controls/PanelUi.cs` ,
  `Optimizer/SystemDashboardHelper.cs` + README/CHANGELOG/CHECKPOINT/PROJECT_INSTRUCTIONS. No new files (csproj
  includes already present), no version bump.
- Unverified: compile (no MSBuild on Mac — GitHub Actions must be green), gauge look at wide/narrow + light
  theme, values appearing on first show, pause/resume/interval, localized-Windows disk N/A warning, History
  range/filter/CSV on Windows 10/11.

## 1g. Report & Dispatch Hardening — Batch B Items 4-7 (2026-12-18 late, pending CI + Windows smoke test)

- **Item 4 Validate + Test Send:** per-channel `CONFIGURED` /`INVALID`/`MISSING` badges
  (`ChannelValidationHelper`, format checks only, secrets masked, disabled-but-valid explained); Test Send
  sends one labeled `[TEST]` payload with no audit data via the existing channel formats, result on the channel
  tab + delivery log.
- Telegram chat ID shape tightened (numeric or @channel) in both validator and `IsValid` .
- **Item 5 Delivery log + offline retry:** `%APPDATA%\AIO_Tools_ITHelpdesk\delivery-log.json` (Newtonsoft,
  atomic write, 200-entry cap, no secrets/no report body, URLs stripped from errors).
- Real-send failures queue with 1/2/4/8-min backoff, max 5 attempts, auto-retry every minute when due while the
    panel is open (timer starts on HandleCreated), manual Retry selected / Retry due / Clear finished / Clear
    all in the Delivery Log tab; retry rebuilds from the local HTML artifact + stored metadata and fails
    honestly if the file is gone.
- Test sends logged, never queued.
- All dispatch now flows through `ReportDeliveryService.SendChannelAsync` .
- **Item 6 DPAPI:** `SecretProtectionHelper` (`ProtectedData`, CurrentUser, app entropy; verified against
  Microsoft Learn, .NET Framework 4.8; `System.Security` reference added).
- Save migrates secrets to `%APPDATA%\AIO_Tools_ITHelpdesk\protected-secrets.json` and blanks `config.js` ;
    plaintext `config.js` still loads with warning, protected values win on load; DPAPI failure falls back to
    plaintext (no secret loss); explicit Restore-plaintext rollback clears the store; removing all secrets +
    Save clears stale protected values.
- Migration/rollback/portability documented in README + SECURITY.md + config.example.js.
- **Item 7 Redaction:** Privacy & Secrets toggles mask IPs, usernames, Wi-Fi SSID/passwords, serials (defaults
  all masked), persisted in `report-redaction.json` ; applied to operator/NIC/HOSTS inputs, canonical text
  before SHA-256, summary, and a final HTML sweep (covers YARA paths); redaction state printed in HTML +
  summary.
- Username pattern deliberately avoids mangling relative paths (`tools\yara64.exe`).
- Files: new `Optimizer/ChannelValidationHelper.cs` , `Optimizer/DeliveryLogStore.cs` ,
  `Optimizer/SecretProtectionHelper.cs` , `Optimizer/ReportRedactionHelper.cs` ; edited
  `Controls/ApplicationConfigPanel.cs` , `ReportDeliveryService.cs` , `AuditReportGenerator.cs` ,
  `Models/ReportAppConfig.cs` , `Optimizer.csproj` , `config.example.js` + docs.
- Batch 0 Dashboard fix untouched.
- No version bump.
- Unverified: compile (no MSBuild on Mac — GitHub Actions must be green), badge/tab layout at wide/narrow,
  Validate/Test against SAFE test channels only, queue retry after restart + offline failure, DPAPI
  migrate/reload/rollback on Windows, redacted report digest/state, light theme.

## 1h. Asset Management — Batch C Items 8-10 (2026-12-19, pending CI + Windows smoke test)

- **Item 8 Asset inventory JSON/CSV:** new Asset & Schedule tab in Report & Dispatch
  (`Controls/AssetSchedulePanel.cs`, classified sub-tabs, beginner hovers, async collect with progress).
- Stable asset ID = SHA-256(hostname|serial), serial from `Win32_BIOS.SerialNumber` fallback
    `Win32_ComputerSystemProduct.IdentifyingNumber` (Microsoft Learn verified), placeholder serials rejected,
    hostname-only basis labelled honestly; short form `AST-XXXXXX-XXXXXX` .
- Editable assigned-user/department in `%APPDATA%\AIO_Tools_ITHelpdesk\asset-profile.json` (non-secret).
- Hardware via deduplicated Indicium collectors, security via CIS probe + health alerts +
    execution-control/exception flags, software = OS/.NET/tool/execution-control (installed-software collector
    does not exist yet - Batch G, stated in export).
- JSON/CSV companion export respects Batch B redaction (serial/username explicit masking + final text sweep for
    IPs; MACs included for asset matching), redaction state recorded.
- **Item 9 Change diff:** snapshot in `asset-snapshot.json` (atomic write, raw serial never stored - asset-ID
  hash detects change; assigned user/IPs/MACs stored locally only).
- Diff sections Identity/Hardware/Software/Security/Network, set-based Added/Removed + scalar Changed, volatile
    free space excluded, first run = baseline message (no fake diff).
- UI list + redaction-aware diff .txt export (assigned-user line explicitly masked).
- HTML report/digest deliberately unchanged; weekly silent report notes only the change count in the operator
    note.
- **Item 10 Scheduled/silent sending:** `ScheduledReportHelper` runs System32 `schtasks.exe` (no shell,
  per-argument quoting incl. nested quoted exe path in `/tr` , 30 s timeout, async stdout/stderr).
- Flags verified on Microsoft Learn (schtasks create/query/delete):
    `/create /tn <name> /tr "<exe> /sendreport" /sc WEEKLY /d MON-SUN /st HH:mm /it /rl HIGHEST /f` ;
    `/query /tn <name> /fo LIST /v` ; `/delete /tn <name> /f` .
- No `/ru` /`/rp` = no password stored; `/it` = logged-on only (skipped-week limitation documented in
    UI/README); `/rl HIGHEST` required because manifest is `requireAdministrator` (LIMITED would UAC-prompt
    instead of sending silently).
- Strong confirmation shows exact command; status query on first tab show (HandleCreated, not constructor).
- New `/sendreport` switch in `Program.cs` handled before single-instance mutex/UI (works while GUI open): load
    config (DPAPI-aware), collect inventory + diff count note, generate report, dispatch to enabled+valid
    channels via Batch B `SendChannelAsync` (log + retry queue), retry due deliveries, save asset baseline;
    exit codes 0/3/2/1.
- Known limits: delivery-log file race if GUI retry and silent run overlap (atomic replace, last writer wins);
    report filename second-resolution collision only if GUI+scheduler generate in the same second;
    `LoadSettings` failure path still exits 0 (pre-existing).
- Files: new `Optimizer/AssetInventoryHelper.cs` , `Optimizer/ScheduledReportHelper.cs` ,
  `Optimizer/Controls/AssetSchedulePanel.cs` ; edited `Controls/ApplicationConfigPanel.cs` (tab + theme),
  `Program.cs` (`/sendreport`), `Optimizer.csproj` (3 includes), `AUTOMATION.md` ,
  README/CHANGELOG/CHECKPOINT/PROJECT_INSTRUCTIONS.
- Batches 0/B untouched.
- No version bump/commit/push/backup.
- Unverified: compile (no MSBuild on Mac - GitHub Actions must be green), inventory/diff/export on real
  hardware + VM placeholder serial, redacted vs unredacted exports, **schtasks create/query/delete on real
  Windows** (incl. exe path with spaces, task visible in Task Scheduler, next-run time), silent run while GUI
  open + while logged out (must skip), dispatch to SAFE test channels only, snapshot baseline flow, light theme
  + wide/narrow tab layout.

## 1i. Comprehensive ISO System Report — Batch G + CS0219 CI Fix (2026-12-19, pending CI + Windows smoke + browser/print render)

- **CS0219 CI fix (separate commit on top of pushed #24):** GitHub Actions MSBuild failed
  `HardwareDiagnosticsHelper.cs(202,18) CS0219 'storageFound' assigned but never used` (TreatWarningsAsErrors).
- **Fix:** uses the flag meaningfully: when `MSFT_PhysicalDisk` returns zero disks, an Info "not exposed" row
    is added (not failure wording).
- No pragma/discard.
- **Commit:** name: `Preview_1.0.2_Fix CS0219 unused storageFound variable` .
- **Batch G report rebuild:** separated layers - `Optimizer/SystemReportCollectors.cs` (evidence only:
  asset/CIS reuse, NEW installed-software registry collector HKLM/HKCU 64/32-bit deduped+capped,
  Win32_QuickFixEngineering, processes/services/startup/schtasks tasks, adapters/listening PID/firewall/Wi-Fi
  names only, Defender/BitLocker/SecureBoot/TPM/UAC/accounts, drivers/health/history/diagnostics
- per-collector timeouts, honest not-collected notes, Wi-Fi passwords never read, process signer not claimed),
    `Optimizer/SystemReportAssessment.cs` (ISO/IEC 27001:2022 Annex A table Pass/Partial/Fail/Not Assessed,
    ISO/IEC 27005-style risk register from real findings, posture score with methodology, roadmap),
    `Optimizer/SystemReportHtmlRenderer.cs` (sticky TOC, print CSS, collapsible, badges, SVG score, filter,
    beginner intros, VN summary, self-contained offline).
- `AuditReportGenerator` orchestrates, canonical SHA-256 now covers all sections (redaction before digest),
    async `BuildAndSaveAsync` + progress wired in Report & Dispatch (export + send); silent `/sendreport` ,
    dispatch/delivery/DPAPI/redaction unchanged.
- YARA embedded as §7.4 via new heading overload; standalone YARA export unchanged.
- Asset export note updated (software list lives in report §4).
- **Standards verification:** Annex A numbers/titles checked against published ISO/IEC 27001:2022 list; 27002
  same set; 27005 guidance style; ISO/IEC 20000-1 Clause 8.2/8.5; NIST CSF 2.0 categories + SP 800-53 families
  and CIS Controls v8 labelled frameworks; no CVSS scores (no CVE feed).
- Disclaimer in report: mapping aid, not certification/compliance.
- Files: new 3 SystemReport*.cs; edited `AuditReportGenerator.cs` , `Controls/ApplicationConfigPanel.cs` ,
  `YaraScannerHelper.cs` , `AssetInventoryHelper.cs` (note text), `Optimizer.csproj` (3 includes),
  `HardwareDiagnosticsHelper.cs` (CS0219, separate commit) + README/CHANGELOG/CHECKPOINT/PROJECT_INSTRUCTIONS.
- Batches 0/B/C untouched otherwise.
- No version bump/commit/push/backup.
- Unverified: compile (no MSBuild on Mac - GitHub Actions must be green), Windows 10/11 report generation
  timing/timeouts, every collector on real hardware + VM (placeholder serial, no TPM/BitLocker/Secure Boot,
  localized Windows), redacted vs unredacted digest, browser render + print/PDF (TOC, collapsibles, page
  breaks), dispatch + `/sendreport` with the larger HTML, YARA §7.4 + standalone export.

## 1j. YARA Quarantine / Rule Pack / Scheduled Scan — Batch D Items 11-13 (2026-12-19, pending CI + Windows smoke test)

- **Item 11 Quarantine:** `Optimizer/YaraQuarantineHelper.cs` + Findings button + new Quarantine tab.
- Move = copy to `%APPDATA%\AIO_Tools_ITHelpdesk\quarantine\<timestamp-guid>_<name>.quarantine` , SHA-256
    verified before/after, JSON sidecar (original path/hash/rule/time/size), then delete original; locked
    original rolls the copy back (no force-kill).
- Refuses Windows folder, Program Files (both), running exe, already-quarantined.
- Never overwrites quarantine items or restore targets; restore re-verifies hash; permanent delete
    double-confirmed in UI; `quarantine-audit.json` capped at 500 (no secrets/contents).
- UI states match = indicator, not proof.
- **Item 12 Rule-pack update:** `Optimizer/YaraRulePackHelper.cs` + Rule Pack & Weekly Scan tab.
- ZIP/folder with `manifest.json` (name/version/files[{path,sha256}], map form also accepted; one wrapping top
    folder allowed).
- Staged under `%APPDATA%` , traversal/absolute/drive/`..` rejected, only .yar/.yara+manifest+README, caps ZIP
    50 MB / rule 10 MB / 500 entries / 100 MB total, manifest must list exactly the rules present, every
    SHA-256 verified, probe-compile validation required (refused without engine) BEFORE replacing `rules\` .
- Previous rules backed up to `%APPDATA%\AIO_Tools_ITHelpdesk\rulepack-backups\<stamp>` (local only) + Rollback
    (validates backup compiles, backs up current first, so rollback toggles).
- Failed install auto-restores backup.
- ZIP via `ZipArchive` +`entry.Open()` (Microsoft Learn verified; `System.IO.Compression` already in csproj;
    `ZipFile` /`ExtractToFile` would need the unreferenced FileSystem assembly - deliberately avoided).
- Optional HTTPS URL + expected ZIP SHA-256 implemented (TLS 1.2, 50 MB streaming cap, hash check, same import
    path); no built-in URL/auto-download.
- **Item 13 Scheduled scan:** `Optimizer/ScheduledYaraScanHelper.cs` reusing Batch C schtasks runner
  (`ScheduledReportHelper.RunSchtasks` made internal; flags Microsoft Learn re-verified:
  `/create /sc WEEKLY /d /st /it /rl HIGHEST /f` , `/query /fo LIST /v` , `/delete /f` ; no password, logged-on
  only).
- New `/yarascan` in `Program.cs` before mutex/UI: Downloads + Startup recursive, all `rules\` , bundled
    engine, 600 s/256 MB caps, JSON+HTML+`latest.json` in `%APPDATA%\AIO_Tools_ITHelpdesk\yara-scans\` ,
    dispatch summary via Batch B `SendChannelAsync` (delivery log/retry, HTML artifact re-readable) only on
    matches/errors.
- Exit codes 0 clean / 4 matches / 3 dispatch failed / 1 could not run.
- UI create/remove/status with exact-command confirmation + beginner hovers.
- Files: new 3 helpers; edited `Controls/YaraScannerPanel.cs` (tabs 4-5, quarantine button, hovers, ToolTip
  disposal), `Program.cs` (`/yarascan`), `ScheduledReportHelper.cs` (RunSchtasks internal), `Optimizer.csproj`
  (3 includes; no new references), README/CHANGELOG/CHECKPOINT/PROJECT_INSTRUCTIONS/AUTOMATION.
- Batches 0/B/C/G untouched otherwise.
- No version bump/commit/push/backup.
- Unverified: compile (no MSBuild on Mac - GitHub Actions must be green
- static review only: usings, catch specific->base, brace balance, unused-var scan, async UI marshaling via
    PanelUi.Ui), Windows smoke: quarantine/restore/permanent-delete with a harmless test file (incl. locked
    file, system-path refusal, restore-overwrite refusal), rule-pack import (good pack, hash mismatch,
    traversal ZIP, non-rule payload, rollback), HTTPS pack download with correct/wrong hash, schtasks
    create/query/delete + `/yarascan` while GUI open + dispatch to SAFE test channels, wide/narrow tab layout +
    light theme.

## 1k. Network Public IP / Speed Test / Wake-on-LAN / Scan History — Batch E Items 14-16 (2026-12-19, pending CI + Windows smoke test)

- **Endpoint verification first (R18):** ipify official site documents `GET https://api.ipify.org` = caller's
  public IP as plain text (`?format=json` = `{"ip": ...}` ), IP only, no ISP field.
- Cloudflare official docs use `https://cloudflare.com/cdn-cgi/trace` with key=value `ip=` /`colo=`/`loc=`
    (Privacy Proxy get-started + Fundamentals `/cdn-cgi/` endpoint), also no ISP.
- Cloudflare speed endpoints `speed.cloudflare.com/__down` /`__up` are documented under Network Quality as
    requiring `Authorization: Bearer <token>` on every request (private beta, authorized clients, byte budget)
    — therefore NOT hard-coded as a no-key endpoint; speed test is user-configurable URL only.
- WoL magic packet = 6x 0xFF + MAC x16 = 102 bytes, UDP broadcast port 9 (no RFC; AMD Magic Packet format).
- **Item 14 Public IP:** Toolbox tab 6, opt-in button only (constructor/tab-open never fetches; only local
  WoL/history JSON loads), privacy note before the button result, HTTPS TLS 1.2+, 10 s timeout, 4 KB streaming
  cap, redirects off, strict single-IP / key=value parsing (colo/loc shape-validated), source + local/UTC
  timestamp, ISP stated not available, combined graceful failure.
- Cancellable via shared Toolbox CTS.
- **Item 15 Speed test (partial by design):** tab 7
- latency = 4x ICMP ping to download host (avg/min/max/loss, honest not-available if ping blocked), download =
    timed streaming GET discarding body, 5/10/25 MB cap + 35 s timeout + progress bar/phase log + cancel, URL
    validation (absolute http/https, credentials rejected, URLs never persisted), data-usage confirmation with
    approximate MB + hosts before start, Mbps + MB/s explanation + rough plain-language guide + method limits
    (single connection, setup included, small-file warnings).
- Upload only if user enters a POST URL (random incompressible payload, 10 MB cap, progress content); otherwise
    not measured, never faked.
- **Item 16 WoL + scan history:** tab 8 WoL (name/MAC/broadcast/port, subnet broadcast pre-filled via adapter
  IP|~mask, MAC normalize/validate incl. multicast rejection, 102-byte packet sent 3x UDP, saved devices
  `%APPDATA%\AIO_Tools_ITHelpdesk\wol-devices.json` cap 100 atomic write, add/update/remove/send/last-sent,
  BIOS/adapter/wired guidance, sent != woke).
- Tab 9 Scan History + hook in `NetworkMonitorPanel.StartSubnetScanAsync` completion: finished (non-cancelled)
    scans recorded via `NetworkExtrasHelper.RecordScan` (never throws into scanner, status notes save
    success/failure) to `scan-history.json` (last 30, timestamp/subnet/IP/MAC/hostname/vendor/latency),
    scan+device lists, CSV export (UTF-8 BOM), clear with confirmation.
- Files: new `Optimizer/NetworkExtrasHelper.cs` ; edited `Controls/NetworkToolsPanel.cs` (tabs 6-9),
  `Controls/NetworkMonitorPanel.cs` (history hook only), `Optimizer.csproj` (1 include; `System.Net.Http`
  already referenced), README/CHANGELOG/CHECKPOINT/PROJECT_INSTRUCTIONS.
- Batches 0/B/C/G/D untouched.
- No version bump/commit/push/backup.
- Unverified: compile (no MSBuild on Mac — GitHub Actions must be green
- static review only: usings, catch specific->base, brace balance, unused-var/field scan, async UI marshaling
    via PanelUi.Ui, HttpClient/UdpClient/Ping disposal), Windows smoke: public IP online/offline/VPN + fallback
    path, speed test against a real user test file (download cap/cancel/progress, upload POST server,
    ping-blocked host, metered warning), **WoL to a real sleeping wired device** (BIOS/adapter enabled
- also wrong-MAC and Wi-Fi-only negative cases), saved-device persistence across restart, LAN scan -> history
    record/CSV/clear + cancelled scan not recorded, wide/narrow tab layout + light theme.

## 1l. Knowledge Wiki + Detailed Hover DE/FR/ES/PT — Batch F Items 17-18 (2026-12-19, pending CI + Windows language-switch smoke test)

- **Item 17 Knowledge Wiki (KFR-01 owner-approved):** `01_Knowledge_Wiki/` did not exist inside the repo nor at
  the historical `../../../01_Knowledge_Wiki/` path from PROJECT_INSTRUCTIONS.md (both checked 2026-12-19)
- created inside the repo per Batch F task (index README + 8 entries: 01 YARA Scanner, 02 Dashboard & History,
    03 Hardware Diagnostics, 04 Report & Dispatch hardening, 05 Asset/Diff/Schedule, 06 ISO comprehensive
    report, 07 YARA quarantine/rule-pack/scheduled scan, 08 Network public IP/speed/WoL/history).
- Each: purpose, how it works, safety/privacy, troubleshooting, verified references (Microsoft Learn
    ProtectedData/schtasks/GetSystemTimes/GlobalMemoryStatusEx, YARA writing-rules docs
- ISO/CIS/NIST framework labelling as Batch G), beginner + technical layers, EN primary + VN summary, honest
    limitations (speed test user-entered URL + upload only with user POST URL, ISP not available, posture score
    internal not ISO grade, Not Assessed never fake Pass, match = indicator not proof, sent != woke).
- **Partial vs KFR-02:** entries ~950-1,170 words, below the 1,500-word anti-stub floor; no padding added,
    expansion owed.
- **Owner decision needed:** confirm in-repo wiki location or move + update PROJECT_INSTRUCTIONS.md.
- `01_OriginalSourceCode/` untouched.
- **Item 18 Detailed hover other languages:** inspected `Optimizer/Resources/i18n/` = 28 language JSON files
  (AR BG CN CZ DE EL EN ES FA FR HR HU ID IT JA KO KU NE NL PL PT RO RU TR TW UA UR VN) with short `*Tip` keys;
  `TweakDescriptions.cs` had 69 EN + 69 VN, `Apply` mapped only VN/EN and returned for others (fallback = short
  translated tip).
- Added complete detailed What/ON/OFF/Caution catalogs for **DE, FR, ES, PT (69 each, caution keys identical to
    EN's 12)**; `Apply` now also maps DE/FR/ES/PT.
- Totals: 6 languages x 69 = 414 detailed entries.
- **Remaining 22 languages** (AR, BG, CN, CZ, EL, FA, HR, HU, ID, IT, JA, KO, KU, NE, NL, PL, RO, RU, TR, TW,
    UA, UR) keep short tips: not done in this batch because quality/native review (incl.
- RTL AR/FA/UR/KU) could not be assured for all at once; completeness per language prioritized over partial
    coverage.
- Fallback verified in code (`catalog == null` returns, short tip untouched).
- No i18n JSON edited; note existing JSON uses literal newlines inside strings (Newtonsoft-lenient,
    pre-existing) so strict-JSON validity is not claimed for those files.
- Files: new `01_Knowledge_Wiki/README.md` + 8 entry .md files; edited `Optimizer/TweakDescriptions.cs` (4
  catalogs + Apply mapping + summary comment; no csproj change, existing include), README/CHANGELOG/CHECKPOINT.
  Batches 0/B/C/G/D/E untouched. No version bump/commit/push/backup.
- Unverified: compile (no MSBuild on Mac - GitHub Actions must be green; static review only: brace balance,
  catalog key counts 6x69, caution-set parity, no unused vars added, conservative C#), Windows smoke: switch
  language to DE/FR/ES/PT and hover General/Windows 11/Advanced toggles (detailed text, Caution sections, edge
  positioning), switch to a remaining language (e.g.
- IT/RU) and confirm short tip still shows, switch back to EN/VN unchanged, native-speaker review of
    DE/FR/ES/PT wording.

## 1m. Waiting List — Docs Batch (2026-12-19, docs only, nothing implemented)

- New `WAITING_LIST.md` (owner-filtered 2026-12-19): remainders only, integrated work marked DONE (hardware
  inventory rework, pending CI) / PARTIAL (diagnostics, dashboard, history, CIS, ISO report, cleaner,
  quick-fix, drivers, wiki/hover) with only the missing remainder queued; each item has priority + risk/effort
  + dependency; EN primary + VN summary.
- Sections: §1 local core remainders (GPU/peripherals + Quick/Full/Stress, browser/extensions + account policy
    UI, restore-point UI + scan-history timeline, Dashboard GPU/temp/fan/battery honest-N/A tiles, notification
    center + opt-in alerts, extension audit + MFA posture, signed append-only audit log, Secure Erase NIST SP
    800-88 design-first/high-risk/never one-click, license-key where legally/technically readable +
    unused-software hints + tab, PDF guidance-or-library decision, guided playbooks with rollback); §2 future
    cloud plan only (Fleet Sync, signed/admin-approved/audited Remote Push, Alert Forwarding, Grouping + basic
    RBAC, Central Audit Log); §3 CIS remainder; §4 Restore Defaults remainder; §5 Drivers remainder.
- Linked from README Documentation Index; `ROADMAP.md` new §5 points to it (supersedes ROADMAP §4 screened list
  where they overlap); CHANGELOG [Unreleased] entry added. No code, no commit/push, no version bump in this
  batch; Batches 0/B/C/G/D/E/F + CS0219 remain pending CI + Windows smoke test.
- **Git availability check (2026-12-19):** device tooling for this Mac exposes file operations (`files.*`) plus
  `system.which` (locates a binary, runs nothing — `git` found at `/usr/bin/git` ); there is **no shell/exec
  command**, so `git status` cannot be run from here and working-tree state (incl. unrelated changes) is
  **unknown** to the agent.
- Coordinator/owner decides commits; suggested name for this batch:
    `Preview_1.0.2_Waiting list local cloud CIS restore drivers` .

## 2. Immediate Next Steps on Resume

1. **Confirm latest GitHub Actions run is green** after the UI layout polish commit (tab auto-size/highlight,
  Report & Dispatch rename + channel icons, grouped Hardware tabs, full-width lists/forms).
2. **Smoke-test on Windows 10/11** from `Optimizer-Release.zip` : tab titles fully readable + selected
  highlight, YARA list fills width (no white strip), Report & Dispatch layout/icons, Hardware grouped tabs +
  Save/Copy, Dashboard gauges + history/CSV, YARA scan (bundled `tools/yara64.exe` , template validation,
  Downloads scan), Diagnostics Quick Test, ISO 27001 report YARA section + digest, **tweak hover tips**
  (General EN+VN detailed What/ON/OFF/Caution, positioning at screen edges, click-to-pin, no flicker).
3. **Owner confirms completed version** after smoke testing → only then finalize `CHANGELOG.md` and publish the
  GitHub Release changelog (draft: `RELEASE_NOTES_1.0.3_DRAFT.md` ).

## 1n. v1.0.3 Preview Batch 0 — Backup, Roadmap, Version Bump (2026-12-19, docs/version only)

- **Backup first:** local-only `_backup_v1.0.2_2026-12-19/` created BEFORE any v1.0.3 edit via `files.copy`
  (folder-recursive): `Optimizer/` , `01_Knowledge_Wiki/` , `rules/` , `scripts/` , `tools/` , `templates/` ,
  `images/` , `LICENSES/` , `.github/` + all root files incl.
- `.gitignore` , `config.example.js` , `version.txt` .
- Excluded: `01_OriginalSourceCode/` , `02_ProjectDocuments/` , `00_Project_MGMT/` , `config.js` , existing
    `_backup_*/` , `.git/` , bin/obj/package (none present at project/Optimizer top level).
- **Verified:** backup listing shows `Optimizer/` , `README.md` , `version.txt` = `1.0.2` ; recursive search
    counted 432 entries (hidden `.github` /`.gitignore` not counted by search).
- `.gitignore` now covers `_backup_*/` (was only `_backup_v1.0.0/` ).
- **Backup:** is local only — never commit/push.
- **Scope (ROADMAP §6, in-progress):** (1) Global Restore Default/undo + restore point, (2) Detailed CIS
  checklist, (3) Browser-extension audit + MFA/account posture, (4) Secure Erase NIST SP 800-88 (design-first,
  high risk, never one-click), (5) Modern Overview dashboard.
- WAITING_LIST §1.4/§1.6/§1.8/§3/§4 marked MOVED TO v1.0.3 — IN PROGRESS; all other items stay WAITING.
- **Version bump (Preview, not a release):** `version.txt` `1.0.2` -> `1.0.3` ;
  `Optimizer/Properties/AssemblyInfo.cs` `1.0.0.0` -> `1.0.3.0` (Assembly + File); `Optimizer/Optimizer.csproj`
  ApplicationVersion `1.0.0.*` -> `1.0.3.*` (both were stale at 1.0.0).
- CHANGELOG `[Unreleased]` retitled `[1.0.3] - Unreleased / Preview (in progress — NOT released)` with Batch 0
    entry; README version-status note + commit naming now `Preview_1.0.3_...` ; `RELEASE_NOTES_1.0.3_DRAFT.md`
    created (DRAFT).
- **Honest status:** no feature code in Batch 0; Batches 0/B/C/G/D/E/F + CS0219 from the 1.0.2 cycle remain
  pending CI + Windows smoke test. v1.0.3 must not be called released/confirmed until CI green + Windows 10/11
  smoke + owner confirmation.
- No commit/push by agent (file ops only, no shell/git).
- Suggested commit name: `Preview_1.0.3_Batch 0 backup roadmap version bump` .

## 1o. v1.0.3 Batch 1 — Global Restore Default / Undo + Restore Point (2026-12-19, pending CI + Windows smoke test)

- **Design (integrate, not duplicate):** inspected the toggle mechanism first — 69 tweak `ToggleCard` s wired
  individually in `MainForm.EnableToggleEvents` (after initial state load), each handler applying an existing
  `OptimizeHelper` enable/disable pair and storing only toggle state in Options; CIS Restore Defaults + Create
  Restore Point already existed in `CisBenchmarkHelper` .
- So: recorder subscribed **after** each tweak handler with last-known-state comparison (confirmation-cancelled
    switches — System Restore, Uninstall OneDrive — revert to last known state and record no false change);
    undo/global-restore set the switch back through the existing inverse handler and verify it moved; CIS
    defaults and restore-point creation reuse `CisBenchmarkHelper` (optional CIS checkbox in Global Restore
- CIS-tab actions now also write audit entries).
- **Snapshot store:** `Optimizer/TweakUndoHelper.cs` — `%APPDATA%\AIO_Tools_ITHelpdesk\tweak-undo-history.json`
  (timestamp, tweak id/name, category from parent tab, OFF/ON before->after, status, detail; atomic write,
  lock, 500 cap dropping oldest finished/audit first, never throws into the toggle handler).
- **Honest limit:** toggle state only — the mechanism exposes no raw registry/service before-values, so none
    are claimed; pre-feature / silent-template / external changes have no entry (UI says so).
- Audit entries for Undo/UndoAll/GlobalRestore/RestorePoint incl. failures; partial undo/global results
    reported per tweak, failed entries stay Recorded.
- **UI:** new **Restore & Undo** tab after CIS Benchmark (`Controls/RestoreUndoPanel.cs`, PanelUi factory,
  classified tabs 1 Undo History / 2 Global Restore Defaults / 3 System Restore Points, beginner explanations +
  EN/VN hovers, ToolTip disposed, WMI list/create async via Task.Run + PanelUi.Ui, buttons disabled while
  busy).
- Global Restore = preview list -> two confirmations -> per-tweak results; no silent mass change; does not
    uninstall apps/delete files/undo Execution Control.
- `restoreUndoTab` label EN+VN + Translate fallback; sidebar glyph Shield; csproj includes for both new files
    (System.Management already referenced).
- **Restore point verification (Microsoft Learn, 2026-12-19):** Checkpoint-Computer uses `CreateRestorePoint`
  of the `SystemRestore` class with BEGIN_SYSTEM_CHANGE and cannot create more than one point per day since
  Windows 8
- Get-ComputerRestorePoint returns `SystemRestore` WMI objects
    (CreationTime/Description/SequenceNumber/EventType/RestorePointType) — **no `GetRestorePoints` method
    exists**, listing enumerates instances in `root\default` ; RESTOREPOINTINFO confirms MODIFY_SETTINGS=12,
    BEGIN_SYSTEM_CHANGE=100 (existing CIS values)
- Calling SRSetRestorePoint confirms Windows may skip creation inside 24 h while reporting success — therefore
    create is verified against the list and a skipped point is reported honestly, as are
    System-Protection-off/WMI failures.
- **Files:** new `Optimizer/TweakUndoHelper.cs` , `Optimizer/Controls/RestoreUndoPanel.cs`
- edited `Optimizer/Forms/MainForm.cs` (fields, RegisterTweakUndoCards/recorder/undo/preview/execute,
    InitRestoreUndoTab, glyph, Translate fallback), `Optimizer/Controls/CisBenchmarkPanel.cs` (audit entries
    only), `Optimizer/Optimizer.csproj` (2 includes), `Optimizer/Resources/i18n/EN.json` + `VN.json` (tab
    label), README/CHANGELOG/CHECKPOINT/ROADMAP/WAITING_LIST/PROJECT_INSTRUCTIONS.
- Forbidden paths untouched; no backup/commit/push by agent.
- **Self-review (static only, no MSBuild on Mac):** usings checked per new file, brace balance, no unused
  vars/fields found, catch specific->base (ManagementException before Exception
- Format/Overflow/InvalidCast in ToUInt32), definite-assignment fix in GlobalRestore, async UI marshaling,
    ToolTip disposal, recorder suppression during undo/global so programmatic sets create no new undoable
    entries (audit instead), last-known state updated from actual switch state after every programmatic set.
- **Unverified:** compile (GitHub Actions must be green), Windows 10/11 smoke: toggle a tweak -> history row ->
  Undo Selected (switch + setting revert, restart note), Undo All with a repeated tweak, System Restore /
  OneDrive switches with No at the prompt record nothing, Global preview counts only ON tweaks + restore turns
  them OFF (+ CIS checkbox), restore-point list on a machine with/without System Protection, create point then
  create again inside 24 h (honest skipped message), history survives restart, wide/narrow + light theme + VN
  label.
- Suggested commit name: `Preview_1.0.3_Global Restore Default undo restore point` .

## 1p. v1.0.3 Batch 2 — Detailed CIS Checklist (2026-12-19, pending CI + Windows smoke test)

- **Inspected first:** existing engine = `CisBenchmarkHelper.GetWindows11Controls()` **19 controls (18 L1 + 1
  L2 Spooler/High; Medium: NTLMv2, SMBv1, Remote Assistance; rest Low)** with
  CisId/Level/Category/Risk/ImpactComment/expected+default values, probe/apply/restore-default/restore-point;
  panel had score %, checkboxes, Select Safe L1, bulk apply (High warned), Restore All.
- **No scored/not-scored flag, no pinned Benchmark version in data.** CIS primary source verified 2026-12-19
    (cisecurity.org Benchmarks FAQ): Level 1 = base profile, implemented fairly promptly, no extensive
    performance impact, lowers attack surface while keeping machines usable; Level 2 = defense in depth,
    security-paramount, can have adverse effect without due care; STIG replaces old Level 3
- test in a test environment first.
- CIS-CAT docs: score percent = passed/max.
- No CIS IDs/scores invented.
- **Helper (`CisBenchmarkHelper.cs`, separated data/logic):** `IsNotApplicable` + `StatusText` PASS/FAIL/N/A
  (service not installed + probe error = N/A, excluded from denominator, never PASS); `CisCheckDetail` catalog
  keyed by existing CisId (**19/19 coverage**) with meaning EN+VN + blind-tick break-risk EN+VN grounded in
  each setting's actual effect (Spooler=all printing incl.
- Print-to-PDF, SMBv1/NTLMv1 legacy NAS/scanner/printer, Remote Assistance != RDP/Quick Assist/TeamViewer,
    telemetry vs Insider, inactivity lock vs kiosk, LLMNR/DNS, Defender vs third-party AV, Copilot HKCU
    per-user vs M365 Copilot), honest generic fallback for uncatalogued items
- `ComputeScore` (total/applicable/pass/fail/N/A/percent/per-item weight/L1+L2 sub-scores), `ScoreMethodology`
    text, `ExpectedValueText` , `ProfileText` (Unclassified fallback), `IsRisky` (Medium/High or L2),
    `IsSafeForBulk` (L1+Low only).
- **Score methodology:** PASS / applicable x 100, **equal weight per applicable item (100/applicable)**, L1 and
  L2 sub-scores shown, N/A excluded; stated in-panel that scored/not-scored is not recorded and this is an app
  score over 19 controls, not a full CIS Benchmark score/compliance claim.
- **Coverage limit:** catalog expansion beyond 19 toward the full Benchmark remains WAITING (needs verified
    probes + pinned version/scored data per added control).
- **Panel (`Controls/CisBenchmarkPanel.cs`, UI only):** score header + methodology + L1/L2/weight line; search
  + status/level/category filters (checked state preserved across filtering via checked-ID set, rebuild guard);
  table columns ID/Lvl/Status badge/Risk/Category/Control/Expected/Actual/Weight/Meaning-EN
- inspector with EN+VN meaning, EN+VN blind-tick risk (red+bold when risky), expected vs actual, weight/scored
    note, registry path; **bulk apply = safe L1+Low subset only** (checked risky items skipped + listed,
    all-risky selection applies nothing)
- **per-item Apply** with explanation confirmation (risky wording), **restore-point prompt** Yes=verified
    create (Batch 1 `CreateRestorePointVerified` )/No=continue/Cancel, post-apply re-probe verification
    message, audit entries (`CisApply`/`CisRestore`); **per-item Restore** to recorded Windows default with
    honest not-a-before-snapshot limit; Restore All + audit kept; restore-point button now uses verified
    creation.
- **Report consumers updated in same batch:** `SystemReportAssessment` CisTotal = applicable only, risk rows
  skip N/A, script-logging row uses StatusText; `SystemReportHtmlRenderer` N/A badge + expected text from
  helper.
- No new files, no csproj change (existing includes), forbidden paths untouched, no backup/commit/push by
    agent.
- **Self-review (static only, no MSBuild on Mac):** usings all used, brace balance, no unused vars/fields
  added, conservative C# (no pattern-matching locals added), catch clauses unchanged specific-safe (no new
  multi-catch), no async added (probe is local registry/service, existing sync pattern), no new disposable
  resources (brushes/pens in owner-draw remain using-scoped), FluentMessageBox YesNoCancel verified supported
  in its CreateButtons, PanelUi.Combo/Label/ApplyTheme signatures verified,
  TweakUndoHelper.RecordAudit/CreateRestorePointVerified signatures verified.
- **Unverified:** compile (GitHub Actions must be green), Windows 10/11 smoke: score math vs manual count incl.
  a not-installed service = N/A excluded, filters/search + checked persistence, Select Safe L1, bulk with a
  checked Medium/High item (skipped+listed), per-item apply of a Low item + a Medium item (confirmation,
  restore-point prompt Yes/No/Cancel, re-probe PASS, audit entry in Restore & Undo history), per-item restore
  (default returns, other items untouched), Spooler item warning text (do not actually disable printing on a
  printing machine), report §3 N/A badge + denominator, wide/narrow layout (header/filter/button rows,
  inspector text) + light theme + VN text rendering.
- Suggested commit name: `Preview_1.0.3_Detailed CIS checklist score meaning risk restore` .

## 1q. v1.0.3 Batch 3 — Browser-Extension Audit + MFA/Account Posture (2026-12-19, pending CI + Windows smoke test)

- **Verified first (primary docs):** Chrome User Data/profile layout + manifest
  permissions/host_permissions/content_scripts.matches/update_url/`<all_urls>` (Chrome for Developers, Chrome
  Enterprise FAQ); Edge manifest fields (Microsoft Learn manifest format + declare permissions; profile
  Extensions layout is Chromium-standard, `edge://version` authoritative, custom `--user-data-dir` not covered)
- Firefox `%APPDATA%\Mozilla\Firefox\Profiles` + MSIX Packages location (Mozilla Support) and `extensions.json`
    add-on DB fields id/version/type/defaultLocale/visible/active/sourceURI/updateURL (Mozilla XPIDatabase
    source); App Paths registration (Microsoft Learn)
- Win32_UserAccount fields + Win32_GroupUser Group/PartComponent association (Microsoft), RID 500/501 +
    Administrators SID S-1-5-32-544 (Microsoft Learn local accounts/well-known SIDs); NetUserModalsGet levels
    0/3 (Microsoft Learn)
- Windows Hello probe = WinRT `KeyCredentialManager.IsSupportedAsync` /`UserConsentVerifier` — **not available
    to .NET 4.8 WinForms**, so Hello/PIN/biometric = not verifiable, no registry guesses.
- **Helper (`BrowserAccountPostureHelper.cs`, separated logic):** browser detect (App Paths HKLM64/32/HKCU +
  FileVersionInfo + profile roots), Chromium profile/extension enumeration (newest version folder per ID,
  `__MSG_` locale resolution, MV2 host patterns in permissions + MV3 host_permissions + content-script matches,
  caps 20/200/1000/8 MB, shared-read, corrupt/locked noted), Firefox extensions.json (type=extension only,
  source/location/active/appDisabled/updateDate), LOW/REVIEW/HIGH-ATTENTION scoring with EN+VN explanations
  (broad host +3, sensitive perms capped +3, no update_url/MV2/stale-2y/non-AMO/unknown-source flags), accounts
  (WMI, SID kind, admin set from GroupUser), NetUserModalsGet policy text EN+VN, CSV builder.
- **Read-only: profiles never modified, cookies/passwords/history/credentials never read.**
- **Panel (`Controls/BrowserAccountSecurityPanel.cs`, UI only):** classified tabs Browsers & Extensions
  (browser table, search + badge filter, detail EN/VN, async refresh on HandleCreated + button, CSV export) /
  Accounts & Sign-in (account table, policy + current-user limits, admin members + notes) / Guidance (EN+VN
  MFA/Hello/separate-admin).
- MainForm tab + Lock glyph + Translate fallback, EN/VN i18n keys, csproj includes, PanelUi
    LOW/REVIEW/HIGH-ATTENTION chips (width grows with badge text).
- **Honest limits:** Chromium enabled state not read, Firefox granted permissions not assessed, Brave/other
  Chromium + custom profiles not covered (paths unverified), Microsoft-vs-local indistinguishable via
  LocalAccount, cloud MFA + Hello not verifiable locally. Remainder in WAITING_LIST §1.6/§1.2.
- **Self-review (static only, no MSBuild on Mac):** usings trimmed to used set, conservative C#, no
  multi-catch, busy flag reset in UI callback on success+error, tooltip disposed, WMI/registry/JSON readers
  using-scoped, NetApiBufferFree in finally, PanelUi.Ui marshal, no constructor async.
- **Unverified:** compile (CI must be green), Windows smoke: Chrome+Edge+Firefox (incl.
- MSIX) profile counts vs browser UI, known broad-permission extension = REVIEW/HIGH, store extension
    LOW/REVIEW as expected, corrupt manifest tolerance (test profile copy only — never edit a real profile),
    accounts vs `net user` /lusrmgr, policy vs `net accounts` , CSV open, wide/narrow + light theme + VN
    rendering.
- Suggested commit name: `Preview_1.0.3_Browser extension MFA account posture` .

## 1r. v1.0.3 Batch 4 — Secure Erase / Media Sanitization, NIST SP 800-88 (2026-12-19, pending CI + Windows smoke test)

- **Verified first (primary sources):** NIST SP 800-88 Rev.
- 1 (csrc.nist.gov/pubs/sp/800/88/r1/final) Clear = logical techniques via standard read/write to
    user-addressable locations vs simple non-invasive recovery; Purge = laboratory-infeasible; Destroy =
    laboratory-infeasible + media unusable; verification (full/sampled read-back) + documentation required;
    single fixed-pattern overwrite is the documented magnetic-media Clear technique.
- Rev.
- 1 withdrawn 2025-09-26, superseded by Rev.
- 2 (categories carry over) - stated in panel/docs, Rev.
- 1 wording kept per owner scope.
- Microsoft Learn: `FileStream.Flush(Boolean)` flushes to disk, `FileOptions.WriteThrough` ,
    `DriveInfo.AvailableFreeSpace` (quota-aware)/`TotalSize`/`DriveType`/`IsReady`, `RandomNumberGenerator` .
- **Helper (`SecureEraseHelper.cs`, separated logic):** protected-path refusal (Windows/System/Program
  Files/Common Files/app dir/executing-assembly dir/`%APPDATA%` app+record folders, drive roots, profile root,
  UNC, targets containing a protected root; checked at preview and again per file)
- read-only preview (recursive, links/junctions skipped -> incomplete preview blocks erase, inaccessible
    counted, NTFS encrypted/compressed/sparse noted, 50k file cap)
- file Clear (1 or 3 passes, zero or crypto-random repeated buffer so sampled verification can reconstruct
    expected bytes, WriteThrough + Flush(true) per pass, up to 16x64KiB sampled read-back incl.
    start/middle/end, verification failure keeps the file, rename GUID + truncate 0 + delete, read-only flag
    cleared, locked/access-denied reported per file, cancel leaves current file partially overwritten and
    undeleted, empty folders removed deepest-first only when empty)
- bounded free-space wipe (non-system Fixed/Removable only, running Windows drive refused, reserve max(1 GiB,
    5%) rechecked before each 256 MiB chunk, private `AIO_FreeSpaceWipe_<guid>` subfolder, cleanup in `finally`
    with leftover-path reporting); decision helper (media/reuse/sensitivity/working -> EN+VN recommendation)
- sanitization record store (`%APPDATA%\AIO_Tools_ITHelpdesk\secure-erase\sanitization-*.json/.txt/.html`,
    atomic temp+move, SHA-256 of canonical JSON without hash field,
    operator/machine/UTC/target/media/serial-or-N/A/class/method/passes/pattern/verification/result) + Batch 1
    `TweakUndoHelper.RecordAudit` entry; operator-attested Purge/Destroy records marked not
    app-executed/verified.
- **Panel (`Controls/SecureErasePanel.cs`, UI only):** classified tabs 1 Decide (EN+VN class table, media
  advice, decision helper, beginner warnings backup/legal-hold/SSD wear) / 2 File/Folder Clear (browse,
  preview, passes/pattern, acknowledgement checkbox, typed `ERASE <count>` , double confirm, progress/cancel,
  log+certificate paths) / 3 Free-Space Wipe (preview available/reserve/target, typed `WIPE <drive>` , double
  confirm, progress/cancel) / 4 Purge/Destroy Guidance (GUIDANCE ONLY label, manufacturer/BIOS Secure Erase,
  BitLocker crypto-erase conditions, certified Destroy, refusal explanation, attested-record form) / 5
  Certificates (list/preview/export HTML/TXT/JSON, open folder).
- MainForm tab after Browser & Account + Drive glyph + Translate fallback, EN/VN i18n keys, csproj includes.
- **No disk/partition erase code exists; Purge/Destroy never execute in-app.**
- **Honest limits:** file Clear does not sanitize free space/metadata/journals/alternate data streams/shadow
  copies or flash over-provisioned/wear-levelled cells; free-space wipe has no read-back verification (stated
  on certificate); physical disk serial not collected for file/volume Clear (N/A on record, volume
  label/format/size recorded); 3 passes labelled no extra NIST assurance.
- **Self-review (static only, no MSBuild on Mac):** usings checked per new file, brace balance, no unused
  vars/fields found, no multi-catch (specific IOException/Unauthorized before Exception), conservative C# (no
  out-var/pattern matching), async via Task.Run + PanelUi.Ui with throttled progress, busy flag reset on
  completion paths, cancel token + tooltip/CTS disposal, destructive paths re-validated at run time,
  cleanup-in-finally for filler files.
- **Unverified:** compile (CI must be green), Windows smoke IN A VM WITH DUMMY FILES ONLY: preview counts,
    protected-path refusals (Windows/Program Files/drive root/link), typed-confirm gating, 1-pass zero + random
    erase + verification + certificate contents/hash, locked-file reporting, cancel mid-large-file, folder
    erase + empty-folder removal, free-space preview refusal on system drive + small non-system/USB wipe +
    cancel cleanup (no leftover filler), attested record, certificate export, wide/narrow + light theme + VN
    rendering.
- Suggested commit name: `Preview_1.0.3_Secure Erase NIST 800-88 wizard certificate` .

## 1s. v1.0.3 Batch 5 — Modern Overview dashboard (2026-12-19, pending CI + Windows smoke test)

- **Verified first (Microsoft Learn, 2026-12-19):** `Win32_Processor` CurrentClockSpeed/MaxClockSpeed MHz +
  NumberOfCores (physical) vs NumberOfLogicalProcessors (threads); `MSFT_StorageReliabilityCounter`
  Temperature/TemperatureMax °C in `root\Microsoft\Windows\Storage` (same direct query HardwarePanel already
  uses)
- `MSAcpi_ThermalZoneTemperature.CurrentTemperature` in `root\WMI` = tenths of kelvin (°C = raw/10 - 273.15),
    an ACPI zone not a guaranteed CPU-core sensor; `Win32_Battery` EstimatedChargeRemaining + BatteryStatus
    codes (1 discharging, 2 AC, 3 full, 4/5 low/critical, 6-9 charging, 11 partial); `Win32_Tpm`
    IsEnabled/IsActivated methods in `root\CIMV2\Security\MicrosoftTpm` ; WindowsPrincipal administrator check.
- Fan speed + GPU utilization: no documented .NET Framework 4.8 WinForms interface - listed not-counted, never
    invented.
- **Helper (`OverviewHealthHelper.cs`, separated logic/scoring):** snapshot collect (machine/OS, deduped
  Indicium CPU/RAM/GPU, MSFT_PhysicalDisk summary disk = largest SSD else largest + worst health, Diagnostics
  DiskSmart prediction, DriveInfo system drive, battery Win32_Battery + root\WMI capacities, DeviceDriver PnP
  problems excl. error 22/45, GetHistory 30 d unexpected-shutdown count, temperature disk-then-ACPI, TPM
  methods, admin) + pure `Score(snapshot, ram%)` methodology (100 minus
  shutdowns/C:-free/SMART/battery-wear/driver/RAM-pressure/temperature/TPM deductions, clamp 0-100, grade,
  EN+VN deduction + not-counted lists) + `LiveSampler` wrapping Dashboard `LiveMonitor` with clock/battery
  extras and 5 s-cached temperature.
- **Panel (`Controls/OverviewPanel.cs`, UI only):** first/home tab (MainForm Insert(0) + selected at launch +
  Heart glyph + Quick Cleanup -> Cleaner + EN/VN `overviewTab` + language refresh
- Dashboard & History untouched), header admin badge/Quick Cleanup/Refresh/Pause, summary strip (8), score ring
    card + deductions/not-counted, health cards (6, PASS/WARN/CRIT/INFO), live bars (6, hatched warn/crit
    zones, green-cyan vs amber-red gradient, battery inverted), 60-sample dual charts (CPU+clock
- temp+RAM+disk MB/s, hatched 75/90 bands, legend current values, missing-sensor gaps), 1 s async sampling with
    warm-up/pause/hidden guards + busy-flag reset in UI callback, static collect async on first show/Refresh,
    score re-render only on change, responsive wide/medium/narrow grids with bounded rows + scroll MinimumSize,
    ellipsis + full-text tooltips, EN+VN hovers, Palette paint (Obsidian dark + light). csproj includes for
    both new files.
- **Self-review (static only, no MSBuild on Mac):** usings checked per new file, brace balance, no unused
  vars/fields found, no multi-catch, conservative C# (no out-var/pattern matching/switch expressions),
  owner-draw brushes/pens/paths/hatches/gradients in `using` , Typography cached fonts not disposed, WMI
  searchers/collections/rows using-scoped, timer/tooltip/sampler disposed, PanelUi.Ui marshal, no constructor
  async.
- **Unverified:** compile (CI must be green), Windows screenshot smoke wide + narrow + light + dark + VN/EN:
    home tab first/selected, summary values vs Hardware tab (cores/threads, RAM sticks/GiB, SSD
    model/interface/GiB vs decimal GB, GPU, battery), score deductions vs known state (e.g. shutdown count vs
    History, C: free), PASS/WARN/CRIT badges, live bars moving + hatched zones + amber/red at high load (stress
    test), temperature present/absent honesty, clock reported value, battery charging state, charts filling 60
    s, Quick Cleanup navigation, Pause/Resume, Refresh, admin badge.
- Suggested commit name: `Preview_1.0.3_Modern Overview health score severity dashboard` .

## 1t. v1.0.3 Packaging — Published Exe Rename (2026-12-19, pending CI packaging run + Windows smoke test)

- **Owner convention:** published exe `AIO_Helpdesk_<Version>.exe` (e.g.
- `AIO_Helpdesk_1.0.2.exe` , `AIO_Helpdesk_1.0.3.exe` ), config `AIO_Helpdesk_<Version>.exe.config` ,
    ZIP/artifact `AIO_Helpdesk_<Version>.zip` (artifact name `AIO_Helpdesk_<Version>` ).
- Packaging only — csproj/assembly/project not renamed, MSBuild output stays `Optimizer.exe` .
- **Verified first (Microsoft Learn):** .NET Framework application configuration file is named
  `<executable name>.exe.config` in the same directory as the executable ("Configuring Apps by using
  Configuration Files"; "How the Runtime Locates Assemblies"), so the config must be renamed with the exe or it
  silently stops loading.
- **`scripts/package-release.ps1`:** optional `-Version` (leading `v` stripped), validated `^\d+\.\d+\.\d+$`
  with clear failure; `version.txt` is the single source of truth (no `-Version` reads it; a supplied
  version/tag that differs fails packaging); ZIP leaf name enforced as `AIO_Helpdesk_<Version>.zip` ; stages
  renamed exe+config, asserts both present and no `Optimizer.exe` in the package
- `SHA256SUMS.txt` generated from the staged tree so it lists published names; YARA
    download/hash/version/template validation and `tools/` +`rules/` staging unchanged; backward-compatibility
    note in the script header (older ZIPs had `Optimizer.exe` , re-create weekly tasks after upgrading).
- **Workflows:** `build.yml` resolves version from `version.txt` (validate + strip `v` ), packages
  `package/AIO_Helpdesk_<Version>.zip` with `-Version` , uploads artifact `AIO_Helpdesk_<Version>` (was
  `Optimizer-Release` ).
- `ci.yaml` tag input now `X.Y.Z` or `vX.Y.Z` (was `X.X` ): tag kept verbatim for the GitHub Release tag/title,
    leading `v` stripped for file names, tag-vs-`version.txt` mismatch fails before building; release asset
    `AIO_Helpdesk_<Version>.zip` (was `AIO-Tools-ITHelpdesk-<tag>.zip` ).
- `signpath.yaml` untouched (signs build-output `Optimizer.exe` ; follow-up owner decision if its artifact name
    should follow the convention).
- **Runtime hard-coded-name audit (allowed code only):** Program.cs single-instance mutex is a fixed GUID
  (name-independent), elevation relaunch uses `Process.MainModule.FileName` , safe-mode restart is
  bcdedit+reboot; YARA engine/rules resolve from `AppDomain.CurrentDomain.BaseDirectory` (`tools\yara64.exe`,
  `rules\` ); `config.js` resolves beside the exe via base directory
- quarantine self-check uses `MainModule` , Secure Erase protects the base directory.
- **One fix:** `ScheduledReportHelper.CurrentExePath` fallback hard-coded `Optimizer.exe` (shared by weekly
    report + weekly YARA tasks) — now falls back to `AppDomain.CurrentDomain.FriendlyName` (the running exe's
    actual file name), returning the base directory (honest not-found) if that is blank.
- Doc comment updated.
- No other hard-coded `Optimizer.exe` runtime paths found in the audited files (Program, ScheduledReport/Yara
    helpers, YaraScannerHelper, ReportAppConfig, CoreHelper, Constants, YaraQuarantineHelper,
    SecureEraseHelper, IntegratorHelper, Utilities, SilentOps, OptionsHelper).
- **Docs:** README published-naming convention + Build & Packaging + CLI note, CHANGELOG, ROADMAP §6,
  RELEASE_NOTES_1.0.3_DRAFT asset/contents, PROJECT_INSTRUCTIONS Build Issues Log lesson (config naming +
  version single-source).
- Exact 1.0.3 names: exe `AIO_Helpdesk_1.0.3.exe` , config `AIO_Helpdesk_1.0.3.exe.config` , ZIP
    `AIO_Helpdesk_1.0.3.zip` , CI artifact `AIO_Helpdesk_1.0.3` .
- **Self-review (static only):** PowerShell param/brace/quote balance and variable flow re-read; YAML
  indentation/structure re-read (new steps, outputs referenced consistently, no tabs).
- **Unverified:** CI packaging run (script + both workflows), renamed exe launch + `.exe.config` load on
    Windows, weekly report/YARA scheduled-task create + run from `AIO_Helpdesk_1.0.3.exe` , YARA auto-locate +
    `config.js` beside the renamed exe, tag `v1.0.3` and mismatch-failure paths in `ci.yaml` .
- No commit/push/build claim by the agent.
- Suggested commit name: `Preview_1.0.3_Rename published exe AIO_Helpdesk version` .

## 1u. Remaining-features Batch R1 — Diagnostics Profiles, GPU/Peripherals, Scan Timeline, Sensor Strip (2026-12-19, pending CI + Windows smoke test)

- **Verified first (Microsoft Learn):** `Win32_VideoController` Name/Status/DriverVersion/DriverDate/AdapterRAM
  (uint32, under-reports above ~4 GiB)/resolution/refresh/ConfigManagerErrorCode; WMI hardware classes
  `Win32_Keyboard` /`Win32_PointingDevice`/`Win32_SoundDevice`/`Win32_Printer`/`Win32_PnPEntity` (PNPClass
  Camera = Windows 10 1709+ camera class, Image = legacy imaging)
- `Console.Beep(frequency, duration)` .NET Framework (from Windows 7 depends on default sound device);
    `System.Drawing.Graphics` GDI+ offscreen Bitmap drawing (FillEllipse/DrawRectangle).
- No DXGI P/Invoke used - not confident enough to ship unverified interop, so render check is honest GDI+ 2D
    smoke, never labelled GPU stress.
- **Helpers (separated logic):** new `GpuPeripheralDiagnosticsHelper.cs` (GPU inventory, Render2DSmoke
  bounded/cancellable, peripheral presence, PlayTestTone, SensorSummary with fan/GPU-util/temp N/A reasons)
  returning existing `HardwareDiagnosticsHelper.DiagnosticResult`
- new `ScanHistoryStore.cs` (JSON `%APPDATA%\AIO_Tools_ITHelpdesk\scan-history.json` , cap 1000, atomic
    temp+replace like DeliveryLogStore, URL-redacted/capped fields, Record never throws).
- Both added to csproj.
- **UI:** Diagnostics tab 1 = Profiles Quick/Full/Stress (Stress thermal warning + cancel; Full adds
  GPU/render/peripherals), tab 5 GPU & 2D Render, tab 6 Peripherals (presence + key box + mouse click area +
  tone Heard/Not Heard guided records, typed content not stored); Dashboard tab 3 Scan History Timeline
  (type/date filter, filtered CSV), live-tab sensor strip (async load + HandleCreated reload).
- **Recording hooks (minimal):** Diagnostics `RunSuite` counts+records on background thread (PanelUi.Ui
  callback can be dropped without a handle - known Dashboard bug class), guided peripheral records, YARA scan
  completion, `AuditReportGenerator` after report file saved (ID/counts only).
- **Self-review (static only, no MSBuild on Mac):** usings per file, brace/paren balance, no unused fields
  found, conservative C# 7.3, WMI objects using-scoped, missing-property access in PresenceRow caught
  (Win32_Printer has no Status), long guidance labels Dock=Fill/AutoSize=false for wrapping, sensor strip
  reload on HandleCreated.
- **Unverified:** CI build, Windows smoke (profiles incl.
- Stress cancel, GPU row on real adapter, tone heard, camera presence, timeline entries appear + CSV, sensor
    strip text fits).
- **Suggested commit:** `Preview_1.0.3_Remaining diagnostics profiles scan timeline` (no commit/push by agent).

## 1v. Remaining-features Batch R2 — Alerts, Audit Chain, License, PDF, Playbooks (2026-12-19, pending CI + Windows smoke test)

- **Verified first:** `NotifyIcon.ShowBalloonTip(timeout,title,text,ToolTipIcon)` .NET Framework 4.8 (Microsoft
  Learn; existing `launcherIcon` tray pattern, balloon needs icon visible, Windows may suppress);
  `SoftwareLicensingProduct` Name/Description/LicenseStatus 0-6/PartialProductKey = last 5 chars, null when no
  key (Microsoft Learn class reference)
- `SoftwareLicensingService.OA3xOriginalProductKey` OEM firmware key when present; Windows Update install
    failure = System log source `Microsoft-Windows-WindowsUpdateClient` Event ID 20 (19 = success); Uninstall
    registry DisplayName/DisplayVersion/Publisher/InstallDate/EstimatedSize/InstallLocation/SystemComponent
    (same contract as report collector)
- `ProtectedData` DPAPI CurrentUser + `HMACSHA256` /`SHA256`/`RNGCryptoServiceProvider` (.NET Framework 4.8,
    same DPAPI pattern as SecretProtectionHelper).
- No DigitalProductId decoding, no UserAssist, no PDF library, no toast/WinRT dependency.
- **Alerts (WAITING_LIST §1.5):** `AlertCenterHelper.cs` + `Controls/NotificationAuditPanel.cs` tabs 1-2.
- Settings `alert-settings.json` master default OFF, per-check toggles/thresholds (disk <10% free, battery wear
    >=30%, temp >=75C, WU failures 14d, interval 60m), balloon separate opt-in.
- Store `alerts.json` cap 500, dedupe key per condition, snooze 24h, dismiss suppresses re-raise 7d, history
    kept.
- Checks: DriveInfo fixed drives; MSFT_PhysicalDisk HealthStatus + MSStorageDriver_FailurePredictStatus;
    battery design/full with root\\WMI fallback; `OverviewHealthHelper.ReadTemperature` honest N/A; System
    EventLog ID20 capped scan 4000; startup baseline `startup-baseline.json` via
    `StartupHelper.GetStartupItems` (first check records, Accept Baseline button).
- MainForm: check on Shown + 15-min tick honoring interval/opt-in mid-session, balloon only for newly raised +
    opt-in + tray visible.
- No background service.
- **Audit chain (§1.7):** `AuditChainHelper.cs` JSONL `audit-chain.jsonl` seq/utc/actor/action/redacted
  detail/prevHash/hash/HMAC; key 32B RNG DPAPI CurrentUser `audit-chain-key.dpapi` ; Verify recomputes
  seq/link/hash/HMAC, Export copy; append refuses to extend unparseable log, never throws into audited action.
- Hooks: `TweakUndoHelper.RecordChange` +`RecordAudit` (tweak undo, CIS apply/restore, global restore, restore
    points, secure erase), `YaraQuarantineHelper.Audit` (file name only),
    `ReportDeliveryService.SendChannelAsync` (channel+outcome, redacted),
    playbooks/alerts/settings/PDF/software-export events.
- Limit printed in UI: tamper-evident, not non-repudiation; same user can delete log+key.
- **License/software (§1.9):** `SoftwareLicenseHelper.cs` + `Controls/SoftwareLicensePanel.cs` (lazy load).
- Inventory HKLM/HKCU 64/32 Uninstall views, search, CSV no keys.
- License: Windows activation/partial, OA3 masked `XXXXX-...-last5` reveal explicit click + copy only after
    reveal, in-memory only, never export/log/audit; Office ClickToRun
    ProductReleaseIds/VersionToReport/Platform, no Office key.
- Unused >180d observation, last-used unknown.
- **PDF (§1.10 decision):** guidance, zero dependency. `PdfExportHelper.cs` + Report & Dispatch **Export PDF
  (print)** button: generate HTML, open browser, EN+VN Microsoft Print to PDF steps (Ctrl+P, background
  graphics on). App does not claim PDF created or automate print dialog.
- **Playbooks (§1.10):** `PlaybookHelper.cs` catalog (disk full, network broken, slow startup, update failed,
  driver error
- EN+VN steps, per-step undo) + `Controls/PlaybooksPanel.cs` : Start creates verified restore point
    (`TweakUndoHelper.CreateRestorePointVerified`) or explicit continue-without, steps link existing tabs via
    MainForm navigation (overview/cleaner/startup/network/diagnostics/drivers/software/alerts),
    done/skip/verify/rollback guidance/finish resolved-or-not, all audit-logged.
- No duplicated remediation code.
- **Wiring:** 3 new tabs (Alerts & Audit / Software & License / Playbooks) + glyphs + Translate fallbacks +
  ModernTabs refresh; 8 new files in csproj. Excluded areas untouched (01_OriginalSourceCode, config.js,
  backups).
- **Self-review (static only):** brace balance all new/edited files (one stray brace in quarantine hook
  caught+fixed before write-back), diffs re-read, API signatures checked against existing usage (PanelUi,
  FluentMessageBox, CreateRestorePointVerified, LiveExtras, SidebarNav glyphs), warning-prone unused
  usings/fields checked.
- **Unverified:** MSBuild/CI (TreatWarningsAsErrors), Windows smoke: alert opt-in/start/periodic/balloon,
    baseline flow, audit verify after tamper, OA3 present/absent, PDF print flow, playbook restore-point +
    navigation.
- No commit/push/build claim.
- Suggested commit: `Preview_1.0.3_Remaining alerts audit license PDF playbooks` .

## 1w. Remaining-features Batch R3 — Drivers, Encrypted Wi-Fi, ICO, Hover, Wiki, Cloud Readiness (2026-12-19, pending CI + Windows smoke test)

- **Verified first:** PnPUtil syntax (`/add-driver [/subdirs] [/install]`,
  `/delete-driver <oem#.inf> [/uninstall]` , `/export-driver` , `/scan-devices` ; Microsoft Learn);
  `netsh wlan export profile [key=clear]` / `add profile filename= user=current` (Microsoft Learn);
  `WinVerifyTrust` + `WINTRUST_ACTION_GENERIC_VERIFY_V2` LONG-0-trusted + VERIFY/CLOSE pairing and
  `X509Certificate.CreateFromSignedFile`
- `Rfc2898DeriveBytes` HashAlgorithmName constructors (.NET Framework 4.7.2+, so present on 4.8) with
    PBKDF2-HMAC-SHA256; official vendor pages (Intel/AMD/NVIDIA/Realtek) + Microsoft Update Catalog hardware-ID
    search.
- No deep per-model links invented; **no drivers bundled** (size/redistribution licence unverified, stated in
    UI/docs).
- **Drivers (§5):** `DriverInstallHelper.cs` (per-device status/provider/version/driver-date/INF/signed join,
  vendor/Catalog links, Authenticode result, install/rollback guidance, quoted pnputil argument builders,
  `/force` never generated) + `DeviceDriverPanel` extension (Catalog/Vendor/Guidance/Rollback/Verify/Run
  buttons
- Run disabled unless WinVerifyTrust trusted, re-verified before run, signature shown, explicit confirm,
    restore-point prompt before install/remove/run; audit entries).
- **Encrypted Wi-Fi (§5):** `WifiEncryptedExportHelper.cs` — opt-in passwords only, `AIOWIFI1` AES-256-CBC
  encrypt-then-MAC HMAC-SHA256, PBKDF2-HMAC-SHA256 600,000 iterations, random salt/IV, fixed-time MAC check,
  generic failure; `AIOWIFID` DPAPI CurrentUser mode (same PC/user, labelled); ZIP payload with secret-free
  manifest
- preview-then-confirm import, WLANProfile root validation, path-traversal guard, temp XML deleted in `finally`
    ; audit counts/flags only.
- Plaintext XML export now warns first.
- Format mirror-tested outside the app (PBKDF2/AES/HMAC round-trip); in-app round-trip still needs Windows
    smoke.
- **ICO:** `Optimizer/optimizer.ico` regenerated from `LogoArt` mask geometry at 16/20/24/32/40/48/64/128/256
  px (DIB ≤64, PNG ≥128), header/sizes verified by re-parsing; reproducible `scripts/generate-optimizer-ico.py`
  ; csproj `ApplicationIcon` already pointed at `optimizer.ico` (unchanged); `LogoArt` comment updated to keep
  drawing/icon in sync.
- **Hover:** detailed What/ON/OFF/Caution complete for **IT/NL/ID** (69 each, same key set/order as EN,
  verified by script) in `TweakDescriptions.cs` + `Apply` mapping.
- Remaining 19 languages (RU/EL/TR/CN/CZ/TW/KO/PL/AR/KU/HU/RO/UA/JA/FA/NE/BG/UR/HR) keep short tips; RTL
    AR/FA/KU/UR explicitly need native review rather than machine text.
- **Wiki:** all 8 `01_Knowledge_Wiki/` entries expanded with EN operational playbooks + extended VN summaries
  to 1,594–1,795 words each (≥1,500 verified by word count); index updated.
- **Cloud readiness (§2, no fake backend):** `CloudReadinessHelper.cs` + `Controls/CloudReadinessPanel.cs` (new
  Cloud Readiness tab, EN/VN labels): disabled-by-default HTTPS endpoint settings saved locally with **no
  network call** and no Send/Connect/Sync code; fleet/alert/audit payload previews; local signed-script
  verifier (manifest SHA-256 + Authenticode trust + admin-pinned signer thumbprint
- manifest `signature` placeholder ignored for trust and labelled; script never executed); `CLOUD_ROADMAP.md` +
    `docs/cloud/*.schema.json` (fleet/alert/audit/script-manifest).
- Server/sync/RBAC/push/forwarding/central-audit remain WAITING.
- **Wiring:** 4 new C# files in csproj (`DriverInstallHelper`, `WifiEncryptedExportHelper` ,
  `CloudReadinessHelper` , `Controls/CloudReadinessPanel` ); MainForm cloud tab + Translate fallback; EN/VN
  `cloudTab` . Excluded areas untouched (`01_OriginalSourceCode/`, `config.js` , backups).
- **Self-review (static only):** brace/paren balance, key-set equality for hover dictionaries, ICO header
  re-parse, crypto format mirror test, JSON schema parse, API signatures checked against existing usage
  (PanelUi/FluentMessageBox/AuditChainHelper/TweakUndoHelper).
- **Not verified:** CI build (TreatWarningsAsErrors), Windows smoke (driver list/date join, Catalog/vendor
    launch, verify+run a real signed installer, restore-point prompt paths, Wi-Fi export/import round-trip
    incl. wrong-passphrase and DPAPI same-user limits, cloud tab rendering, icon in Explorer/taskbar).
- Suggested commit: `Preview_1.0.3_Remaining drivers wifi ico hover wiki cloud readiness` .
- No commit/push/build claim made by the agent.

## 1x. Final Total Review + Aesthetics Polish (2026-12-19, pending CI + Windows screenshot smoke test)

- **Scope audited:** 1.0.3 batches 0-5 + rename + R1-R3 changed/new code per §1n-§1w; deep-read `Palette` ,
  `Typography` , `PanelUi` , `SidebarNav` , `MainForm` (navigation/status bar), `SystemReportHtmlRenderer`
  escaping, EN/VN i18n, `Optimizer.csproj` , `scripts/package-release.ps1` , `.github/workflows/build.yml` +
  `ci.yaml` .
- Excluded areas untouched (`01_OriginalSourceCode/`, `config.js` , backups).
- **Findings fixed:** (1) **Sidebar had no scrolling** — 30+ tabs x 42 px overflow any normal window, lower
  modules unreachable by mouse; added wheel scroll + thumb + keyboard/Tabs_Changed ensure-visible + clip under
  pinned menu (`SidebarNav`).
- (2) Tab order interleaved legacy tweak tabs with security/reporting appended after Options; startup reorder
    by page reference (Overview -> Hardening -> Security -> Monitoring -> Utilities -> Reporting -> Options,
    unknown pages keep relative order).
- (3) Cloud tab had no glyph (default placeholder).
- (4) INFO shared the WARN amber in `PanelUi.StatusColor` ; semantic tokens `Success/Warning/Info` (+ existing
    `Danger` ) in `Palette` , gauge amber on token.
- (5) Body fonts below 10 pt in shared factories (Combo/Check/list-header 9.5 -> 10, gauge detail 9 -> 9.5,
    status bar 8.5 -> 9.5).
- (6) EN/VN missing `alertsAuditTab` /`softwareLicenseTab`/`playbooksTab` (VN fell back to English) + EN
    `lblFontsCount` ; both files now 614 keys, parse-verified.
- **Aesthetics:** `docs/DESIGN_SYSTEM.md` (color/severity/module system, typography scale, iconography,
  micro-animation limits, card radius 12/control 6, empty/loading/N/A, chart styling, light/dark) + safe polish
  only: `ModuleKind` /`Palette.ModuleColor` (contrast-checked) on sidebar selected bar/glyph and
  `PanelUi.Header(..., module)` chip; hover/pressed states already existed and were kept
- no new timers, no P/Invoke rendering hacks, double-buffering unchanged.
- **Verification matrix — static verified:** csproj XML parses, 167 Compile includes, no duplicates; 173 .cs on
  disk = 167 included + 6 legacy forms intentionally excluded (FileUnlockForm/SplashForm/SubForm + designers —
  do not add without a batch); EN/VN JSON parse + key parity 614/614; build.yml/ci.yaml YAML parse, no tabs;
  package-release.ps1 brace/paren balance
- catch-order scan of audited files (no InvalidOperation-before-ObjectDisposed); report HTML escaping via `E()`
    /`WebUtility.HtmlEncode` (168 call sites); brace/paren balance of every edited file; no hard-coded
    user/system paths in audited files.
- **Verification matrix — CI/Windows smoke required (NOT verified):** MSBuild TreatWarningsAsErrors green;
  sidebar scroll/wheel/thumb/keyboard at 100/125/150% DPI, collapsed tooltips; tab reorder with disabled-tool
  options + OS-version tab removals; module colors in light + dark; header chips; status-bar fit; VN tab
  labels; Overview/Dashboard gauges unchanged; screenshot list in final report.
- No commit/push/build claim by the agent.
- Suggested commit: `Preview_1.0.3_Final review UI polish aesthetics` .

## 1y. Utilities Batch — PDF Tools / Screenshot / File Compression (2026-12-19, pending CI + Windows smoke test)

- **Library decision first (evidence):** inspected `Optimizer.csproj` /`packages.config`/CI — CI **does**
  `nuget restore` (build.yml + ci.yaml), Newtonsoft.Json 13.0.4 via packages.config and embedded as a resource;
  release ZIP ships exe+config+YARA+rules only (`scripts/package-release.ps1`).
- PDFsharp licensing: **MIT up to 6.2.4, AGPL-3.0/commercial from 6.5.0** (license call required in code).
- Pinning 6.2.4 (netstandard2.0 core / net462 GDI) into old-style packages.config net48 + embedding/packaging
    DLL+license is unverifiable without CI and carries an AGPL-on-update trap, so **dependency-free honest
    subset** implemented; merge/split/rotate/reorder/password/metadata-edit/PDF-compression = WAITING
    (WAITING_LIST §1.11).
- Consistent with R2 `PdfExportHelper` no-dependency decision.
- **PDF Tools:** `PdfToolsHelper.cs` + `Controls/PdfToolsPanel.cs` — info (header version, `/Type /Page` +
  `/Count` page estimate, `/Encrypt` , literal/hex UTF-16BE metadata, 64 MiB scan cap, object-stream limits
  stated in UI), images-to-PDF (manual ISO 32000 writer: Catalog/Pages/Page, `DCTDecode` image XObject,
  `q w 0 0 h x y cm /ImN Do Q` , classic xref with exact offsets; JPEG lossless, others GDI+ JPEG q90 on white
- A4 fit; never overwrites), extract embedded JPEG streams byte-for-byte (dict `/DCTDecode` + `/Length` +
    SOI/EOI validation; encrypted refused).
- Async/cancellable, audit entries, EN/VN hovers.
- **Screenshot:** `ScreenshotHelper.cs` + `Controls/ScreenshotPanel.cs` — `Graphics.CopyFromScreen` over
  `VirtualScreen` (multi-monitor), foreground-window via `GetForegroundWindow` /`GetWindowRect`, region overlay
  (photo-first dimmed overlay, live dimensions, Esc/Enter, DPI-scaled crop), delay 0/2/5/10 s with host
  hide/restore, canvas annotation pen/arrow/rect/text/highlight/pixelate (mosaic destroys pixels) + 20-step
  undo, clipboard, PNG/JPG save unique-name, local history (app-data `screenshots/` , newest 30, thumbnails,
  click reopen), opt-in hotkey combo (`RegisterHotKey`/`WM_HOTKEY` 0x0312, default OFF, conflict = warning +
  auto-untick, unregister on toggle/dispose/handle-destroy).
- **Compression:** `ImageCompressionHelper.cs` + `Controls/ImageCompressionPanel.cs` — batch queue, thumbnails,
  Light q92/keep-size, Balanced q80/2560 px, Strong q62/1600 px (explained in UI + hover), JPEG via verified
  `ImageCodecInfo` /`Encoder.Quality`, PNG lossless, BMP→JPG, before/after + saved %, output folder, unique
  names, cancellable, audit summary.
- WebP SKIPPED honestly (no System.Drawing codec); PDF compression WAITING with workaround text.
- **Wiring:** 7 new C# files in csproj (3 helpers + Utilities/Pdf/Screenshot/Compression panels); MainForm
  `utilitiesTab` (Puzzle glyph, explicit `ModuleKind.Utilities` amber, reorder into Utilities group before
  Reporting, Translate fallback), ModernTabs language refresh, EN/VN `utilitiesTab` keys.
- Excluded areas untouched (`01_OriginalSourceCode/`, `config.js` , backups).
- **Self-review (static only, no build claim):** brace balance all new files; unused-usings scan (removed
  `System.Drawing.Imaging` from PdfToolsHelper); bitmap/graphics/pen/brush disposal audit (undo stack,
  thumbnails, overlay dimmed bitmap, canvas strokes); cached `Typography.Get` fonts never disposed (overlay);
  duplicate local-variable fix in overlay paint
- API signatures checked against existing usage
    (PanelUi/FluentMessageBox/FolderPicker/AuditChainHelper/SecretProtectionHelper.AppDataFolder) and Microsoft
    Learn (CopyFromScreen, Encoder.Quality, WM_HOTKEY).
- **Mirror test outside Windows:** same PDF writer structure generated in Python and validated with `pdfinfo`
    (2 pages, A4, PDF 1.4, xref offsets asserted); extract/info scan mirror recovered both embedded JPEGs at
    original dimensions.
- This proves the file-format structure, **not** the C# build.
- **NOT verified (CI/Windows smoke required):** MSBuild TreatWarningsAsErrors; tab/sub-tab layout + amber
  accent light/dark at 100/125/150% DPI; region overlay on multi-monitor + negative-origin + DPI scaling;
  hotkey conflict path; foreground-window capture timing; annotation mapping on large captures; history
  thumbnails; compression of real photos/screenshots incl. already-compressed and PNG-with-alpha
- images-to-PDF opened in Edge/Acrobat; extract from real producer PDFs (object streams/encrypted/non-JPEG).
- No commit/push/build claim by the agent.
- Suggested commit: `Preview_1.0.3_Utilities pdf screenshot compression` .

## 1z. Final Checkpoint — v1.0.3 Preview Completed Locally, Pending CI / Smoke / Owner Confirmation (2026-12-19)

> **State:** All planned v1.0.3 work is implemented locally on the Mac and documented. v1.0.3 is **NOT released
> and NOT owner-confirmed**: no commit, push, CI run, or Windows build is claimed by the agent.
>
> Last owner-confirmed baseline remains `1.0.2` .
>
> `version.txt` = `1.0.3` (development).
>
> Release gate, in order: (1) owner commits/pushes, (2) GitHub Actions CI green, (3) Windows 10/11 smoke test
> from the packaged `AIO_Helpdesk_1.0.3.zip` , (4) owner confirms the completed version, (5) only then publish
> the GitHub Release from `RELEASE_NOTES_1.0.3_DRAFT.md` (remove DRAFT banner, fill CI/smoke fields).

### Batches completed locally (all pending CI + Windows smoke test)

| Batch | Scope | Detail | Suggested commit |
|---|---|---|---|
| 0 | Local backup of 1.0.2, roadmap/version bump to 1.0.3 Preview, draft release notes | §1n | `Preview_1.0.3_Batch0 backup roadmap version` |
| 1 | Global Restore Default / undo tweak + restore-point list/create | §1o | `Preview_1.0.3_Global Restore Default undo restore point` |
| 2 | Detailed CIS checklist (19 probed controls, score/level, EN+VN meaning, blind-tick warnings, per-item restore) | §1p | `Preview_1.0.3_Detailed CIS checklist score meaning risk restore` |
| 3 | Browser-extension audit + MFA/account posture (read-only, honest not-assessed states) | §1q | `Preview_1.0.3_Browser extension MFA account posture` |
| 4 | Secure Erase / Media Sanitization, NIST SP 800-88 (Clear implemented; Purge/Destroy guidance-only) | §1r | `Preview_1.0.3_Secure Erase NIST 800-88 wizard certificate` |
| 5 | Modern Overview home dashboard (health score + methodology, severity bars/charts, honest N/A) | §1s | `Preview_1.0.3_Modern Overview health score severity dashboard` |
| Rename | Published names `AIO_Helpdesk_<Version>.exe` / `.exe.config` / `.zip`, SHA256SUMS, tag/version guard | §1t | `Preview_1.0.3_Rename published exe AIO_Helpdesk version` |
| R1 | Diagnostics Quick/Full/Stress profiles, GPU/peripherals, scan-history timeline, sensor strip | §1u | `Preview_1.0.3_Remaining diagnostics profiles scan timeline` |
| R2 | Notification center + opt-in alerts, hash-chained audit log, license/unused-software UI, PDF print guidance, playbooks | §1v | `Preview_1.0.3_Remaining alerts audit license PDF playbooks` |
| R3 | Driver install assistance (Authenticode-verified), encrypted Wi-Fi export/import, mask ICO, hover IT/NL/ID, Wiki ≥1,500 words/entry, cloud readiness (no server) | §1w | `Preview_1.0.3_Remaining drivers wifi ico hover wiki cloud readiness` |
| Final review | Static audit, sidebar scrolling fix, logical tab order, module accents/severity tokens, fonts ≥10 pt, EN/VN keys, `docs/DESIGN_SYSTEM.md` | §1x | `Preview_1.0.3_Final review UI polish aesthetics` |
| Utilities | PDF Tools (dependency-free subset), Screenshot + annotate/pixelate, batch image compression | §1y | `Preview_1.0.3_Utilities pdf screenshot compression` |
| Final docs | This checkpoint, local-only preview backup, next-phase proposal (ROADMAP §7 / WAITING_LIST), updated draft release notes | §1z | `Preview_1.0.3_Final checkpoint proposal release draft` |

### Verification matrix (honest status at final checkpoint)

| Check | Status |
|---|---|
| Static self-review per batch (brace/paren balance, catch ordering, csproj includes, i18n JSON/key parity, YAML/PowerShell balance, HTML escaping, hover key-set equality, ICO re-parse, crypto format mirror tests) | ✅ Done locally, per §1n–§1y; **static only, not a build** |
| MSBuild `TreatWarningsAsErrors` on `windows-latest` (GitHub Actions CI) | ⏳ **Pending** — owner push triggers CI; fix any error, log it in PROJECT_INSTRUCTIONS Build Issues Log, re-push |
| Packaging run producing `AIO_Helpdesk_1.0.3.exe` + `.exe.config` + `AIO_Helpdesk_1.0.3.zip` + `SHA256SUMS.txt`, pinned YARA fetch/hash | ⏳ **Pending CI packaging run** |
| Windows 10/11 smoke test from packaged ZIP (all new tabs, sidebar scroll/DPI 100/125/150%, light+dark, destructive flows only on test data/VM, restore-point throttling, Wi-Fi round-trip, Utilities on real files) | ⏳ **Pending** — screenshot pass included |
| Owner confirmation of completed 1.0.3 + GitHub Release publication | ⏳ **Pending** — draft notes ready, DRAFT banner stays until then |
| Excluded areas (`01_OriginalSourceCode/`, `config.js`, old backups) | ✅ Untouched throughout; backups local-only, `.gitignore` covers `_backup_*/`, `config.js`, `01_OriginalSourceCode/` |

### Local-only backup of completed preview state

- `_backup_v1.0.3_preview_2026-12-19/` created in this final step with the same exclusions as Batch 0 (no
  `01_OriginalSourceCode/` , no `02*` /`00*`, no `config.js` , no old backups, no `.git` , no `bin`
  /`obj`/`package`).
- **Never commit or push it** — `.gitignore` `_backup_*/` confirmed.
- Verify with `git check-ignore -v _backup_v1.0.3_preview_2026-12-19` before committing (expected: matched by
    `_backup_*/` ).

### Next steps (owner-run; agent has no git/shell on the Mac)

1. Review `git status` (below); confirm no backup/`config.js`/`01_OriginalSourceCode/` is staged.
2. Commit per batch where practical (names in the table above; stage each batch's paths from its §1n–§1y
  section), or one consolidated Preview commit if the owner prefers — one logical change per commit is the
  project convention.
3. Push only on owner say-so; watch GitHub Actions CI; log + fix any build error per PROJECT_INSTRUCTIONS, then
  re-push.
4. Download the CI artifact/ZIP, verify `SHA256SUMS.txt` , run the Windows 10/11 smoke test + screenshot/DPI
  pass from the packaged ZIP.
5. Owner confirms 1.0.3 → finalize `RELEASE_NOTES_1.0.3_DRAFT.md` (remove DRAFT banner, fill CI link + smoke
  result) → publish GitHub Release with `AIO_Helpdesk_1.0.3.zip` .
6. Next-phase options are prioritized in ROADMAP §7 (proposal only; nothing starts without an owner-approved
  batch).

### Commit + push command sequence (reference — owner runs these)

```bash
cd ~/NTphuongPro/Knowledge/MyLabs/03_MiniProJect/AIO_Tools_ITHelpdesk
git status --short
git check-ignore -v _backup_v1.0.3_preview_2026-12-19 _backup_v1.0.2_2026-12-19 config.js 01_OriginalSourceCode   # all must be ignored; never git add -f them
git diff --stat
# Per batch (repeat with each batch's paths + name from the table above):
git add <paths for this batch only>
git diff --cached --stat
git commit -m "Preview_1.0.3_<Short change or error name>"
# …or, only if the owner chooses one consolidated Preview commit:
# git add -A && git diff --cached --stat && git commit -m "Preview_1.0.3_Complete preview batches final review utilities"
git log --oneline -15
git push origin main   # only on owner say-so; then watch GitHub Actions CI
```

No commit/push/build claim is made by the agent for this final checkpoint.

## 1aa. Detailed Hover Explanations on All Tabs (2026-12-19, owner request, pending CI + Windows hover smoke)

- **Feasibility verdict:** feasible and low-risk.
- Existing `TipBubble.ShowHover` (450 ms, wrapped, edge-clamped) is reused; attachment is additive
    MouseEnter/MouseLeave only, no handler/logic changes.
- Tweak toggles (General/Windows 11/Advanced) already had detailed hovers via `TweakDescriptions` ; the gap was
    non-tweak feature controls.
- **Backup first:** `_backup_v1.0.3_pre-hover_2026-12-19/` local-only, 471 entries, `version.txt` = 1.0.3
  verified, exclusions honored (no `01_OriginalSourceCode/` , `config.js` , old backups, `.git` ,
  bin/obj/package), `.gitignore` `_backup_*/` confirmed. Never commit.
- **Implementation:** new `Optimizer/FeatureDescriptions.cs` - 190 EN+VN entries / 298 label variants, keyed by
  panel scope + exact label (EN+VN variants, dynamic-count and ellipsis normalized), What it does / What
  happens / If you don't / Caution.
- `FeatureDescriptions.Apply(this)` in `TranslateTips()` after `TweakDescriptions.Apply` ; attach-once via
    ConditionalWeakTable; language chosen at hover time (VN when UI VN, else EN). csproj Compile include added.
- **Coverage:** Dashboard 10, Hardware 2, Diagnostics 21, YARA 19, CIS 10, Execution 7, Browser 1, Secure Erase
  6, Network Monitor 4, Network Toolbox 21, Devices/Drivers 30, Report & Dispatch 9, Asset 1,
  Notification/Audit 5, Playbooks 5, Cloud 2, MainForm designer tabs 37.
- Already EN+VN covered and kept: Overview, Restore & Undo, Utilities (PDF/Screenshot/Compression), Software
    License, most Report/Asset/Notification controls.
- YARA/Network Toolbox/Dashboard EN-only ToolTips routed through catalog (`AttachTip`) for VN + single bubble.
- Obvious Refresh/Close/Cancel/Open folder/Copy skipped by design.
- **Known limits:** list-row/checkbox-column items, dynamically created cards, and text-box contents have no
  hover (no stable label); Secure Erase free-space `Preview (read-only)` shares its label with the
  already-covered file-erase Preview, so it was not double-attached.
- Other UI languages show EN detailed text (tweak hovers keep their per-language catalogs).
- **Verification:** static only - catalog duplicate-key scan clean (0 scope+label duplicates), brace/paren
  balance, csproj include, label spot-checks against panel sources.
- **Not built**: CI MSBuild + Windows hover smoke (EN+VN, several tabs, no double bubbles, edge flip) still
    required.
- Suggested commit: `Preview_1.0.3_Detailed hover explanations all tabs` .

## 1ab. Build-Stamped Artifact Naming Rule (2026-12-19, owner request, pending CI run)

- **Problem:** every CI build download was named identically `AIO_Helpdesk_<Version>.zip` ; successive
  downloads collided/overwrote and builds could not be told apart.
- **Rule (decided + documented):** exe/config inside ZIP always clean `AIO_Helpdesk_<Version>.exe(.config)` ;
  CI/preview ZIP + artifact build-stamped `AIO_Helpdesk_<Version>_b<YYYYMMDD.HHmm>.<run>.zip` (UTC timestamp +
  `github.run_number` , unique per workflow run; example `AIO_Helpdesk_1.0.3_b20261219.0016.42.zip` ); GitHub
  Release asset clean `AIO_Helpdesk_<Version>.zip` (stable download name, no stamp).
- `SHA256SUMS.txt` contents unaffected.
- **Implementation:** `scripts/package-release.ps1` new `-BuildStamp` (validated `YYYYMMDD.HHmm[.run]` ,
  fallback `$env:AIO_BUILD_STAMP` , else generated UTC + `GITHUB_RUN_NUMBER` when present) and `-CleanZipName`
  switch; ZIP-leaf assertion uses the resolved stamped/clean name.
- `.github/workflows/build.yml` generates the stamp once (UTC + `github.run_number` ) and reuses it for ZIP
    path, `-BuildStamp` , and artifact name.
- `.github/workflows/ci.yaml` passes `-CleanZipName` .
- Docs: README Published naming + Automated CI Build, PROJECT_INSTRUCTIONS pre-push checklist item 6 + Build
    Issues Log row, CHANGELOG [1.0.3].
- **Verification:** static only (PowerShell/YAML structure, name-format examples, workflow/script name
  consistency).
- **Not built**: next CI run must show a stamped artifact/ZIP name; release workflow clean name verified only
    on a real release run.
- Suggested commit: `Preview_1.0.3_Build stamped artifact naming rule` .

## App run logs + startup index -1 isolation (2026-12-19)

- Owner trace: Main entered, embedded+DPI 192 ok, admin ok, mutex True, LoadSettings ok, MainForm ctor start,
  ~4.8 s later FATAL `ArgumentOutOfRangeException` index -1 (twice, deterministic), no stack trace in trace.
- Exact culprit line not identifiable from type+message alone; audit of ctor-order panels found no unguarded
    SelectedIndex/IndexOf/EnsureVisible thrower (all guarded), with `ReorderTabsForNavigation` TabPages.Clear()
    leaving SelectedIndex -1 as a contributing hazard (now selection-preserved).
- Fix implemented locally: `AppLog.cs` exe-folder `logs\` (app/startup-trace/crash, AppData fallback, 5 MB×3
  rotation, redaction, full stack traces), `SafeInit` isolation + per-panel trace milestones for all eager
  MainForm/ModernTabs inits, panel-open + major-action logging, Options **Open logs folder** (EN/VN hover),
  docs updated.
- **Verification:** Roslyn csc (net48 refs, /warn:4 /warnaserror) over 176 files exit 0, zero warnings.
- CI MSBuild + Windows launch still required: expect app opens even if a panel fails; check
    `<exe folder>\logs\startup-trace.log` for any `FAILED` line naming the culprit panel, and `crash.log`
    /`app.log` for its stack trace.
- Suggested commit: `Preview_1.0.3_App run logs in exe folder troubleshooting` (explicit paths only, never
  `git add .` ).

## Owner-ordered revert to pre-enhance v1.0.3 (2026-12-19)

- **Reason:** after the P0-P3 enhancement batches (and the later UI-fix batch) the owner reported the menu
  scrambled and ordered a full revert to the state **before enhancements**.
- **Preserved:** the enhanced/scrambled state was snapshotted first to local-only
  `_backup_v1.0.3_enhanced_scrambled_2026-12-19/` (507 visible recursive entries, `version.txt` = 1.0.3; never
  commit/push any backup) for selective re-apply later.
- **Restored:** every file from local-only `_backup_v1.0.3_pre-enhance_2026-12-19/` (473 visible recursive
  entries + `.github/` + `.gitignore` , `version.txt` = 1.0.3) over the project root; enhance-only additions
  removed (`Optimizer.Tests/`, `installer/` , PDFsharp helper/packages, `/selftest` , lazy panels,
  check/verify/pre-push scripts, signing/installer docs + workflow, etc.).
- The post-enhance UI-fix batch (classic menu bar, version label, Overview/Windows Features fixes) also
    reverted, as it post-dates the pre-enhance backup.
- Forbidden zones, `config.js` , `.git` and all existing backups untouched.
- **Verification (local, agent):** restored counts/sizes match the pre-enhance backup (Optimizer 297 entries,
  workflows back to build/ci/signpath); `MainForm.cs` SHA-256 identical to backup copy; csproj 176 Compile
  includes, no missing/duplicate; EN/VN i18n 617/617 keys; Roslyn csc (net48 refs, `/warn:4 /warnaserror` ,
  stubs for System.Management.Automation/Shell32) exit 0, zero warnings.
- MSBuild/CI + Windows smoke still required; nothing released.
- **Suggested commit:** `Preview_1.0.3_Revert enhancements restore pre-enhance menu` (explicit paths only,
  never `git add .` ; expect a large diff — run `git status --short` first).

## Selective re-apply on pre-enhance v1.0.3 (2026-12-19)

- **Owner decision:** re-apply ONLY menu bar + version label + Overview blank fix + Windows Features rename
  from local-only `_backup_v1.0.3_enhanced_scrambled_2026-12-19/` (specific UI-fix files referenced only; whole
  files NOT copied - enhance hunks excluded).
- NO enhancements: no lazy panels, PDFsharp, unit tests, `/selftest` , CIS/GPU/cloud expansion, sidebar groups,
    auto-update rewrite.
- Backups stay local-only, never committed.
- **Menu bar:** File/View/Tools/Help `MenuStrip` above header
  (`InitMenuBar`/`MenuItem`/`RefreshMenuBarLanguage`/`SelectTab` in `Optimizer/Forms/MainForm.cs` ), EN/VN
  labels + beginner hover tips (`ToolTipText`, `ShowItemToolTips` ) switching with UI language, existing
  tabs/handlers only; sidebar visible + expanded at launch (`SetupNavigation`), order untouched.
- **Version:** assembly version (1.0.3) + exe build stamp
  (`Program.GetCurrentVersionTostring`/`GetBuildStampString`, `GetCurrentVersionToFloat` x.y.z-safe);
  `SetVersionLabel()` in ctor/OnShown/`Translate()` end, header under logo + bottom status bar; `{VN}`
  placeholder path removed.
- **Overview blank:** width-0 fallback in `ApplyLayout` , themed background (tab + panel), loading status
  EN/VN, error state + `AppLog` , `OverviewPanel.EnsureReady()` called OnShown/tab selection/language refresh.
- **Windows Features:** Designer text, EN/VN `windows10Tab` = Windows Features / Tính năng Windows, `Translate`
  fallback, menu item, `FeatureDescriptions` hover entry; 9 Win11-only toggles suffixed `(Windows 11)` EN/VN
  incl. new `stickersSw` key; VBS not suffixed; CIS Benchmark Windows 11 untouched.
- **Files changed (11):** `Optimizer/Forms/MainForm.cs` , `Optimizer/Forms/MainForm.Designer.cs` ,
  `Optimizer/Controls/OverviewPanel.cs` , `Optimizer/Program.cs` , `Optimizer/FeatureDescriptions.cs` ,
  `Optimizer/Resources/i18n/EN.json` , `Optimizer/Resources/i18n/VN.json` , `README.md` , `CHANGELOG.md` ,
  `CHECKPOINT.md` , `PROJECT_INSTRUCTIONS.md` .
- **Verification (local, agent):** sidebar/tab order identical to pre-enhance (32-tab
  `ReorderTabsForNavigation` order, 32 `SetGlyph` sequence, 21 `ModuleForTab` cases, 13 Designer tab-adds, 19
  eager `SafeInit` inits - all extracted before/after, diff empty); Roslyn csc (net48 refs,
  `/warn:4 /warnaserror` , SMA/Shell32 stubs) over all 176 csproj Compile files exit 0, zero warnings
- EN/VN i18n 619/619 keys (was 617/617, +`windows10Tab`/`stickersSw`); FeatureDescriptions 192 entries / 302
    labels, duplicate scope+label scan clean; added-line grep: no
    PDFsharp/selftest/LazyPanel/Optimizer.Tests/CatalogValidation/UpdateService introduced.
- MSBuild/CI + Windows smoke still required; nothing released, no version bump.
- **Next:** owner commit/push (one batch), CI green, then Windows smoke: menu bar File/View/Tools/Help + EN/VN
  switch + hovers, sidebar order/expanded at launch, header/status version 1.0.3 + build stamp (no `[VN]` ),
  Overview not blank at DPI 192, Windows Features tab + `(Windows 11)` suffixes.
- Suggested commit: `Preview_1.0.3_Selective menu version overview Windows Features` (explicit paths only,
    never `git add .` ).

## Pre_1.0.3 Checkpoint — Backup + State Freeze (2026-12-19)

> **State:** Pre_1.0.3 = pre-enhance v1.0.3 + selective UI fixes only (menu bar, version/build label, Overview
> blank fix, Windows Features rename). `version.txt` = `1.0.3` . Last owner-confirmed baseline remains `1.0.2`
> ; 1.0.3 is Preview, NOT released/confirmed.
>
> **Backup:** `_backup_Pre_1.0.3_2026-12-19/` local-only (never commit/push; `.gitignore` `_backup_*/` ), 473
> visible recursive entries + `.github/` + `.gitignore` , exclusions verified: no `01_OriginalSourceCode/` ,
> `02_ProjectDocuments/` , `00_Project_MGMT/` , `config.js` , `.git` , other backups, `bin` /`obj`/`package`.
>
> **Enhancements:** P0-P3 enhancements were reverted by owner order (menu scrambled); enhanced state preserved
> in local-only `_backup_v1.0.3_enhanced_scrambled_2026-12-19/` for selective re-apply one batch at a time with
> CI + menu smoke between batches.
>
> Enhance-only leftovers (e.g.
>
> `CatalogValidation.cs` ) must be staged as deletions (`git add -u`) — verify `git ls-files` has no
> enhance-only path before pushing.
>
> **Verification:** Roslyn csc (net48 refs, `/warn:4 /warnaserror` ) 176 csproj Compile files exit 0 zero
> warnings; EN/VN i18n 619/619; hover duplicate scan clean; sidebar/tab order diff-identical to pre-enhance (32
> tabs). Not verified: MSBuild/CI green, Windows 10/11 smoke from packaged ZIP, owner confirmation.
>
> **Pending / next:** (1) owner commit/push pending batches incl. enhance-leftover deletions + selective fixes
> + this checkpoint docs commit; (2) CI green, stamped artifact `AIO_Helpdesk_1.0.3_b<YYYYMMDD.HHmm>.<run>.zip`
> ; (3) Windows smoke (UAC, menu bar EN/VN, version/build, Overview not blank DPI 192, Windows Features
> suffixes, logs folder); (4) owner confirmation; (5) only then GitHub Release (clean `AIO_Helpdesk_1.0.3.zip`
> , Preview changelog finalized).
>
> **Commit names pending:** `Preview_1.0.3_Fix remove enhance leftover CatalogValidation` ,
> `Preview_1.0.3_Selective menu version overview Windows Features` ,
> `Preview_1.0.3_Checkpoint Pre_1.0.3 backup` (docs only; backup never committed).

## Overview realtime widgets polish (2026-12-19, pending CI + Windows smoke)

- **Owner ask:** Overview was not showing info well vs the VN light-theme screenshot (health 92/100,
  deductions, machine strip, live gauges/charts, Quick Cleanup); wants that design realtime + more widgets
  (benchmark score, YARA, ...).
- One batch only on Pre_1.0.3 state; backup `_backup_Pre_1.0.3_2026-12-19/` verified present before edits; NO
    enhancements re-applied (no lazy panels/PDFsharp/tests/selftest/installer/auto-update/CIS expansion/sidebar
    groups).
- **Audit findings:** value text SingleLine+EndEllipsis truncated long machine/disk names; summary CPU from WMI
  (VM 1 core/1 thread) contradicted live bar `Environment.ProcessorCount` (8 threads); GPU `—` /Not exposed
  when Indicium missed VM adapter and detail was EN-only; GiB primary already correct with GB decimal labelled
  once
- light-theme not-counted used TextDisabled (low contrast), deduction lines fixed-height truncated; 1 s timer
    kept ticking while tab hidden (guarded, not stopped).
- **Implemented:** timer stops when hidden/restarts+warm-up when visible; single logical-thread source;
  two-line wrap + font shrink card values, taller balanced rows (wide summary 118/score-health 272/widgets
  158), measured deduction lines, TextSecondary not-counted, GPU `Win32_VideoController` fallback + structured
  EN/VN detail
- widget row Benchmark/Diagnostics (ScanHistoryStore last suite or Not run yet), YARA
    (LocateEngine/GetEngineVersion/ListRules/ReportStore+history), CIS (ProbeAll/ComputeScore), Restore/Undo
    (ListRestorePoints + undoable count), Network (NetworkInterface IPv4/gateway/speed + 800 ms gateway Ping),
    Security Posture (admin/TPM/drivers/CIS/YARA probed summary)
- click card/button navigates via existing NavigateRequested to diagnostics/yara/cis/restore/network/security
    tabs; async CollectWidgets with per-section isolation; EN/VN labels, 6 FeatureDescriptions OverviewPanel
    hover entries.
- **Files changed (8):** `Optimizer/Controls/OverviewPanel.cs` , `Optimizer/OverviewHealthHelper.cs` ,
  `Optimizer/Forms/MainForm.cs` (navigation map only), `Optimizer/FeatureDescriptions.cs` , `README.md` ,
  `CHANGELOG.md` , `CHECKPOINT.md` , `PROJECT_INSTRUCTIONS.md` .
- No new files, csproj unchanged (176 Compile).
- **Verification (local, agent):** Roslyn csc net48 `/warn:4 /warnaserror` all 176 csproj Compile files exit 0
  zero warnings (SMA/Shell32 stubs; baseline also exit 0); nav order 32 tabs + 32 glyphs extracted before/after
  identical; EN/VN i18n 619/619 keys equal; FeatureDescriptions 198 entries/314 labels, duplicate scope+label
  scan clean
- added-line grep: no PDFsharp/selftest/LazyPanel/Optimizer.Tests/CatalogValidation/installer introduced.
- MSBuild/CI + Windows smoke still required; nothing released, no version bump.
- **Next:** owner commit/push, CI green, Windows smoke (Overview VN+EN light/dark, widgets show real/N/A
  honestly, click-through to each tab, hide/show tab timer pause, Parallels VM cores/threads consistent, no
  truncation at DPI 100/150/192, Quick Cleanup).
- Suggested commit: `Preview_1.0.3_Overview realtime widgets benchmark YARA` (explicit paths only, never
    `git add .` ).

## Toggle Catalog live-state batch (2026-12-19)

- Backup first: `_backup_Pre_1.0.3_toggles_2026-12-19/` local-only, 474 entries scanned, version.txt 1.0.3,
  exclusions verified (no OriginalSourceCode/_backup_/config.js inside).
- Audit: 69 existing toggles; owner list 46 items = 7 dedicated / 19 partial / 20 missing (visual+transparency
  split => catalog 47 entries, 40 rendered new, 7 mapped existing not duplicated).
- Implemented: `Optimizer/ToggleCatalog.cs` , `Optimizer/ToggleStateReader.cs` ,
  `Optimizer/Controls/ToggleCatalogPanel.cs` ; MainForm appends sections to General/Windows Features layouts,
  language refresh, catalog undo (`catalog:<id>` via Restore & Undo).
- ON=feature enabled.
- State read live from Windows; Managed/Unsupported/Unknown honest; guidance-only for Defender
    realtime/exclusions, Sandbox/Hyper-V/WSL, metered, Startup Apps.
- **Verification:** (local): Roslyn csc net48 /warn:4 /warnaserror 179 Compile files exit 0; nav order 32 tabs
  identical, 32 glyphs; i18n EN/VN 619/619; catalog ids unique.
- MSBuild/CI + Windows smoke required (toggle each category in VM, Managed/Unsupported display,
    Explorer/restart badges, undo a catalog change).
- Suggested commit: `Preview_1.0.3_General Windows Features toggle catalog states` (explicit paths, never
  `git add .` , backups never committed).

## Full Feature Audit Pre_1.0.3 (2026-12-19, pending CI + Windows smoke + owner confirmation)

Backup first: local-only `_backup_Pre_1.0.3_full-audit_2026-12-19/` (Optimizer + docs + scripts + .github +
version.txt=1.0.3; forbidden zones/config.js/.git/backups excluded; never commit/push backups).

Rule applied: fix what is fixable; where a full fix is infeasible, relabel/disable honestly instead of faking
success.

Verification (agent, VM): Roslyn csc net48 /warn:4 /warnaserror over all 179 csproj Compile files exit 0;
tab-add sequence, 32 glyph assignments and menu items identical to pre-audit; i18n EN/VN 628/628; hover
scope+label duplicates none; TODO/FIXME none (placeholder hits are legitimate UI/code terms).

NOT verified: MSBuild/CI, Windows 10/11 launch/smoke, owner confirmation. 1.0.3 remains Preview; baseline
1.0.2. Six orphan .cs files on the Mac (FileUnlockForm/SplashForm/SubForm + Designers) are not in the csproj
and were not added.

| Tab | Feature | Status | Audit outcome |
|---|---|---|---|
| `overviewTab` | Overview | Fixed | INFO instead of PASS for identity/no-sample/probe-failed; CIS fails count in posture; stale restore/gateway latency warn |
| `dashboardTab` | Dashboard & History | Fixed | Source-aware event classification, dedupe, virtual-adapter exclusion, fastest-link utilization |
| `universalTab` | General | Fixed | Catalog Managed direction/policy-0/edition/Recall/power/firewall honesty; legacy saved-state + obsolete labels |
| `windows10Tab` | Windows Features | Fixed | Same catalog fixes; Win11-only suffixes retained |
| `advancedTab` | Advanced | Partial | Legacy toggles are saved-settings state, not live-probed (labelled); obsolete toggles disabled with reason |
| `executionControlTab` | Execution Control | Fixed | Apply re-probes and reports mismatches; UserChoice override detected; association-only label |
| `cisBenchmarkTab` | CIS Benchmark | Fixed | Defender absent = N/A not PASS; service/registry apply verified |
| `restoreUndoTab` | Restore / Undo | Fixed | Restore-point verify tightened; Global Restore keeps enable-defaults, catalog manual-review list, bundle undo |
| `browserAccountTab` | Browser Account | Fixed | Firefox unknown permissions = REVIEW; Chromium optional sensitive permissions scored |
| `yaraScannerTab` | YARA Scanner | Fixed | Incomplete scan never CLEAN; engine trust note |
| `secureEraseTab` | Secure Erase | Fixed | Partial free-space wipe reported Partial; Certificates renamed Records (self-issued) |
| `alertsAuditTab` | Alerts & Audit | Fixed | Dismiss 7-day suppression from dismissal date; audit chain blank-HMAC/truncation/key-overwrite fixes |
| `networkMonitorTab` | Network Monitor | Fixed | IPv4/IPv6 label+data; LAN cancel partial; toolbox exit codes |
| `pingerTab` | Pinger / DNS | Fixed | DNS via netsh.exe direct, quoted adapter, family-validated addresses, exit codes |
| `diskActivityTab` | Folder Activity | Fixed | Renamed from Disk Activity (folder watcher, not disk I/O) |
| `diagnosticsTab` | Hardware Diagnostics | Fixed | GPU smoke thresholds; presence = Info; sampled RAM test labelled |
| `indiciumTab` | Indicium | Real | No audit fake-success found in this pass |
| `deviceDriverTab` | Device / Driver | Fixed | AV probe error = UNKNOWN warning; shutdown counting source-aware |
| `startupTab` | Startup | Fixed | Restore per-item hive reset, validation, read-back, report; StartupApproved disclosed |
| `appsTab` | Apps Downloader | Fixed | HTTPS only; unsigned installers never auto-run; installer exit codes reported |
| `modernAppsTab` | Uninstall UWP Apps | Fixed | UWP-only label EN/VN; restore async with error report |
| `cleanerTab` | Cleaner | Fixed | Recycle Bin confirmation + HRESULT; remaining-item failures; all browser profiles |
| `fileHandlesTab` | File Handles | Fixed | Kill confirmation with PID/path; name+start-time identity guard |
| `hostsEditorTab` | HOSTS Editor | Fixed | Restore confirm + timestamped backup before overwrite |
| `registryFixerTab` | Registry Fixer | Fixed | Verified-restored count; HKLM policies checked; firewall all profiles |
| `integratorTab` | Integrator | Fixed | PATH DoNotExpand; delete confirmations; quoted commands; ready-menu live re-read |
| `softwareLicenseTab` | Software & License | Real | No audit fake-success found in this pass |
| `playbooksTab` | Playbooks | Fixed | Navigation success verified (target tab selected) before claiming opened |
| `utilitiesTab` | Utilities | Fixed | Screenshot history opt-in + Clear, region hides app; PDF caps; image first-frame note |
| `applicationConfigTab` | Report & Dispatch | Fixed | Teams summary-only label; Slack no duplicate retry; Discord/Telegram caps+ok; cross-process lock/claim; DPAPI/redaction/CSV fixes |
| `cloudTab` | Cloud Readiness | Cloud-wait | Not deployed, no server, no network by default; local previews only |
| `optionsTab` | Options | Fixed | Reset scope explicit; autostart path quoted; File>Exit really exits; update notify-only (ZIP, no hash) |

Cross-cutting: audit-chain head anchor + no blank-HMAC + key never overwritten; ISO policy rows labelled
saved-options (not live) and digest labelled plain hash (not signature); delivery cross-process mutex + retry
claim lease; silent snapshot baseline advances only after successful delivery; CLI multi/invalid args exit 2,
/config path case preserved; packaging delete-guard + FileVersion check

workflows explicit Optimizer.sln, SHA-pinned actions, ZIP smoke step, SignPath
test-certificate/unsigned-release labelling. Update check is notify-only (release asset is a ZIP with no
published hash, so no auto-download/replace claim).
Suggested combined commit: `Preview_1.0.3_Full feature audit no fake features checkpoint` (explicit paths only,
never `git add .` ).

## UI Simplify Pre_1.0.3 backup+state freeze (2026-12-19)

- **Owner screenshot / trigger:** General tab toggle cards are clipped vertically; Overview still blank in the
  owner's run.
- Owner orders a UI simplification batch before any further code edits: simplify the toggle UI, remove
    Managed/Unsupported/Unknown from the toggle UI, show real Windows state, make the HTML report English only,
    and preserve menu/tab order exactly.
- **Backup first (local-only):** `_backup_Pre_1.0.3_ui-simplify_2026-12-19/` created before code edits (never
  commit/push any backup; `.gitignore` covers `_backup_*/` ).
- Copied allowed top items only: root docs/files, `Optimizer/` , `docs/` , `scripts/` , `rules/` , `tools/` ,
    `templates/` , `images/` , `LICENSES/` , `01_Knowledge_Wiki/` , `.github/` , `.gitignore` .
- Excluded: `01_OriginalSourceCode/` , `02_ProjectDocuments/` , `00_Project_MGMT/` , `config.js` , `.git` , all
    existing `_backup_*/` , `bin` /`obj`/`package` (none present under `Optimizer/` ).
- **Backup verification:** `version.txt` in backup = `1.0.3` ; 477 visible recursive entries + `.github/` +
  `.gitignore` (33 visible top-level entries); searches inside backup for `OriginalSourceCode` , `_backup_` ,
  `config.js` all returned 0 matches (`config.example.js` is present and allowed).
- **State frozen:** Preview 1.0.3 in progress, NOT released/confirmed; last owner-confirmed baseline remains
  1.0.2. This section is backup+checkpoint only — no code or other docs edited in this step; parent agent
  performs the simplification edits and final docs.
- **Pending gates:** owner commit/push of prior batches, CI green (MSBuild), Windows 10/11 smoke (UAC first;
  General toggle cards not clipped, Overview not blank, menu/tab order unchanged, real toggle state,
  English-only HTML report; check `<exe folder>\logs\startup-trace.log` for `FAILED` lines), then owner
  confirmation before any 1.0.3 release.

## UI Simplify Pre_1.0.3 — Overview + toggles + English HTML report (2026-12-19)

- **Trigger:** owner screenshot, General catalog cards clipped vertically (titles cut, badge/state lines
  half-hidden); Overview still not displaying.
- Owner direction: simplify, one toggle only, remove Managed/Unsupported/Unknown from toggle UI, real Windows
    state, HTML report English only, menu/tab order preserved.
- **Root causes:** catalog card `Height=86` with fixed label sizes/positions (24/20/26px) does not scale with
  font/DPI; Overview `Dock=Fill` inside AutoScroll TabPage plus panel/root `MinimumSize` ~full content height
  fought host scrolling and could render blank/off-screen; layout early-return on same breakpoint left root
  height/scroll stale.
- **Fix:** `ToggleCatalogPanel.cs` rewritten as TableLayoutPanel auto-height rows (wrapping name, ONE
  MoonToggle, small ON/OFF; Guide button for status-only; disabled switch + hover detail when unchangeable;
  metadata/risk/admin/restart/supported-OS in hover only).
- `ToggleStateReader` unchanged: real Windows read on show/refresh, verify-after-write, never cache.
- Overview: panel `AutoScroll=true` , root `Dock=Top` explicit height, `AutoScrollMinSize` , no MinimumSize,
    height/scroll refreshed every resize, `EnsureReady` scroll-top + root/scroll log; host tab
    `AutoScroll=false` (MainForm one-line hosting change, nav order untouched).
- `SystemReportHtmlRenderer` : Vietnamese summary section + nav removed, `lang=en` , English-only report text
    (data values unchanged; Secure Erase certificate HTML already English).
- **Backup/checkpoint:** `_backup_Pre_1.0.3_ui-simplify_2026-12-19/` local-only (477 entries +
  .github/.gitignore, version 1.0.3, exclusions verified) created before edits; see freeze section above.
- **Verification (local only):** Roslyn csc net48 `/warn:4 /warnaserror` all 179 csproj Compile files exit 0;
  i18n EN/VN 628/628 key sets equal; hover labels 314, duplicates none; nav/menu order unchanged (MainForm diff
  = overview hosting line only); toggle UI strings contain no Managed/Unsupported/Unknown labels (enum names
  only in code).
- NOT verified: MSBuild/CI, Windows runtime/DPI.
- **Smoke next:** CI green, then Windows 100/150/200% DPI light+dark: Overview visible first tab + scrolls,
  General/Windows Features rows not clipped, ON/OFF matches Windows Settings, disabled switches explain in
  hover, Guide items, HTML report English only, `logs/startup-trace.log` no FAILED, app.log
  `overview EnsureReady root=... scrollMin=...` .
- **Commit:** `Preview_1.0.3_Simplify Overview toggles English HTML report` (combined with still-pending prior
  batches sharing files; exact commands in agent report, never `git add .` , backups local-only).

## Combine-rename Pre_1.0.3 backup+state freeze (2026-12-19)

- **Backup first (local-only):** `_backup_Pre_1.0.3_combine-rename_2026-12-19/` created before any edit in this
  batch (never commit/push any backup; `.gitignore` covers `_backup_*/` ).
- Copied allowed top items only: root docs/files, `Optimizer/` , `docs/` , `scripts/` , `rules/` , `tools/` ,
    `templates/` , `images/` , `LICENSES/` , `01_Knowledge_Wiki/` , `.github/` , `.gitignore` .
- **Backup verification:** `version.txt` in backup = `1.0.3` ; 477 visible recursive entries scanned (33
  visible top-level entries); searches inside backup for `OriginalSourceCode` and `_backup_` returned 0
  matches; no `config.js` (only allowed `config.example.js` ); excluded `01_OriginalSourceCode/` ,
  `02_ProjectDocuments/` , `00_Project_MGMT/` , `config.js` , `.git` , all existing `_backup_*/` .
- **State frozen:** Preview 1.0.3 in progress, NOT released/confirmed; last owner-confirmed baseline remains
  1.0.2; 32 tabs before this batch (General + Windows Features separate).

## Combine General + Windows Features + header/menu overlap fix (2026-12-19, pending CI + Windows smoke)

- **Trigger:** owner careful batch part 1: combine General + Windows Features into ONE General tab; Execution
  Control screenshot showed header + File/View/Tools/Help menu overlapping buttons/content clipped.
- **Combine:** `CombineGeneralAndWindowsFeatures()` (MainForm, before navigation setup) moves every Windows
  Features section (System/Privacy/Gaming/Touch/Windows Update/Taskbar/Extras incl.
- Win11 panel, 37 legacy toggles) into the General layout after the existing General sections (28 toggles),
    headers/handlers unchanged; duplicate System/Privacy headers get a classified
    `— Windows Features / — Tính năng Windows` suffix.
- Both toggle catalogs (40 rendered live-state rows, one ON/OFF switch each, state read from real Windows) are
    separate classified sections inside General with `(General)` / `(Windows Features)` headers.
- Empty `windows10Tab` page removed (Designer no longer adds it; definition kept for compile/rollback); sidebar
    glyph, menu View item (now General/Chung), nav order, ModuleForTab, hover entry (General/Chung) and EN/VN
    i18n (`windows10Tab` key removed, 627/627) updated.
- OS gates preserved: Windows Features sections/catalog visible only on Windows 10/11, Win11 panel only on
    Windows 11 (also fixes Win10 `Controls.Remove(panelWin11Tweaks)` no-op).
- Nav evidence: 32 -> 31 tabs, diff = only `windows10Tab` removed, all other relative order identical; glyphs
    32 -> 31 same.
- **Header/menu overlap root cause:** WinForms docks in reverse z-order (last child reserves its edge first).
- Menu bar and bottom status bar called `BringToFront()` after `Controls.Add` , so they docked LAST, after the
    Fill content panel took the whole client area, painting over header/tab content and covering buttons.
- **Fix:** `ArrangeShellDockOrder()` reserves menu Top -> bottom status Bottom -> header Top -> sidebar Left ->
    page title Top -> content Fill; page title AutoEllipsis.
- Panel audit: `PanelUi.Header` auto-height wrapping rows (was fixed 18/30/20) + `PanelUi.Rows(74)` header row
    AutoSize (all PanelUi panels); Execution Control toolbar/action rows AutoSize + wrapping flow rows; CIS
    header grid AutoSize + wrapping methodology label; DeviceDriver driver-button bar AutoSize; NetworkMonitor
    toolbar AutoSize + wrap.
- Overview (ellipsis + ApplyLayout), ApplicationConfig (slack in fixed grid), Designer ColumnsPanel/StackPanel
    sections audited, no change needed.
- Light/dark: no color changes, palette-driven as before; DPI: SI-scaled + font-preferred heights.
- **Files changed:** `Optimizer/Forms/MainForm.cs` , `Optimizer/Forms/MainForm.Designer.cs` ,
  `Optimizer/Controls/ToggleCatalogPanel.cs` , `Optimizer/Controls/PanelUi.cs` ,
  `Optimizer/Controls/ExecutionControlPanel.cs` , `Optimizer/Controls/CisBenchmarkPanel.cs` ,
  `Optimizer/Controls/DeviceDriverPanel.cs` , `Optimizer/Controls/NetworkMonitorPanel.cs` ,
  `Optimizer/FeatureDescriptions.cs` , `Optimizer/Resources/i18n/EN.json` , `Optimizer/Resources/i18n/VN.json`
  , `README.md` , `CHANGELOG.md` , `CHECKPOINT.md` , `PROJECT_INSTRUCTIONS.md` .
- No new files, csproj unchanged (179 Compile).
- **Verification (local only):** Roslyn csc net48 `/warn:4 /warnaserror` all 179 csproj Compile files exit 0
  zero warnings (baseline also exit 0; SMA/Shell32 stubs); nav/glyph diff only windows10Tab removed; i18n EN/VN
  627/627 key sets equal; hover 198 entries/314 labels, duplicates none; catalog 47 definitions (24 General/23
  WindowsFeatures, 40 rendered) ids unique
- section toggle counts preserved (General 28 + Windows Features 29 + Win11 8).
- NOT verified: MSBuild/CI, Windows runtime/DPI/light-dark screenshots.
- **Smoke next:** CI green, then Windows 100/150/200% DPI light+dark: menu bar above header not covering
  content, bottom status bar below content, Execution Control toolbar/buttons fully visible, General tab
  contains all former Windows Features sections + both catalogs with real ON/OFF, sidebar has no Windows
  Features item and other order unchanged, View > General opens it, `logs/startup-trace.log` no FAILED.
- **Commit:** `Preview_1.0.3_Combine General Windows Features fix menu overlap` (explicit paths only, never
  `git add .` , backups local-only). Later parts (rename/README/Uninstall) not done in part 1.

## Part 2 — Optimizer rename audit + Uninstall Software (2026-12-19, pending CI + Windows smoke)

- **Rename audit:** user-facing "Optimizer" removed (dialog/message titles -> AIO Tools IT Helpdesk via
  `Constants.APP_NAME` , FirstRun/dialog titles, EN/VN i18n, YARA/Options/error-log text, hardware export file
  name, SignPath workflow/artifact names).
- Published names reconciled: exe/config inside ZIP always clean `AIO_Helpdesk_Tools_<Version>.exe(.config)` ;
    CI/preview ZIP+artifact build-stamped `AIO_Helpdesk_Tools_<Version>_b<YYYYMMDD.HHmm>.<run>.zip` ; GitHub
    Release ZIP clean `AIO_Helpdesk_Tools_<Version>.zip` (`scripts/package-release.ps1`, `build.yml` ,
    `ci.yaml` , package-dir guard, ZIP smoke).
- Assembly title/product already "AIO Tools IT Helpdesk".
- **Kept deliberately (explicit note):** internal
  namespace/folder/`Optimizer.csproj`/`Optimizer.sln`/AssemblyName/RootNamespace (MSBuild output
  `Optimizer.exe` , embedded resource names `Optimizer.Feed.feed.json`
  /`Optimizer.Newtonsoft.Json.dll`/`Optimizer.Properties.Resources`), `ProgramData\Optimizer` settings folder,
  single-instance mutex, `OptimizerBlocked_` /`Optimizer_OriginalProgId` registry values,
  `%APPDATA%\AIO_Helpdesk\logs` fallback — renaming any of these silently would orphan settings/logs/blocks or
  break resource loading.
- Autostart Run value migrated to `AIO_Helpdesk_Tools` with legacy `Optimizer` value deleted on
    register/unregister.
- `/disable=uninstall` added, `/disable=uwp` kept as legacy alias.
- Upstream `hellzerg/optimizer` attribution + GPL history preserved (README/LICENSE); historical
    changelog/checkpoint entries keep old names.
- **Uninstall Software (ex-UWP tab, same nav position, 31 tabs):** Windows-style Details list (icon, Name,
  Publisher, Installed On, Size, Version, Purpose/Type, Source Desktop/UWP), search, typed column sort,
  select-all, total count/known-size/selected footer, spaced auto-height wrapping toolbar
  (search/Refresh/Uninstall/Restore removed Store apps/Only uninstallable/Select all), docked TableLayoutPanel
  — no fixed heights, no clipping.
- Real data: desktop from registry Uninstall keys HKLM+HKCU x 64/32-bit views
    (DisplayName/Publisher/DisplayVersion/InstallDate parsed/EstimatedSize
    KB/Comments/DisplayIcon/UninstallString; SystemComponent + ParentKeyName updates hidden like Windows;
    dedupe across views), UWP from WinRT PackageManager/Appx fallback (publisher/version/installed
    date/description added; size honest N/A).
- Purpose = Comments/Description or small known-runtime mapping only.
- Async load with stale-load guard.
- Desktop uninstall: confirm with names, parse UninstallString without shell (quoted/unquoted-with-spaces, MSI
    /I->/X), direct Process start (UAC via UseShellExecute, no cmd injection), wait + report failures, refresh.
- Win7 keeps the tab (desktop list works; no UWP there).
- New files `Optimizer/SoftwareInventoryHelper.cs` , `Optimizer/Models/InstalledSoftware.cs` ,
    `Optimizer/Forms/MainForm.UninstallSoftware.cs` (csproj Compile added, 182 files).
- **Verification (local only):** Roslyn csc net48 `/warn:4 /warnaserror` 182 files exit 0; i18n EN/VN 638/638;
  hover 198 entries/314 labels, duplicates none; nav order array identical to Part 1 (31 tabs, modernAppsTab
  same position); csproj Compile includes all exist
- remaining "Optimizer" in src categorized: internal namespace 182, qualified types 440, legacy identifiers 26,
    comments/history 13, internal project 4, embedded-resource prefix 1 — no user-facing remnants.
- NOT verified: MSBuild/CI packaging with new names, Windows runtime (registry list, icons, uninstall UAC, DPI
    100/150/200 light+dark).
- **Commit:** `Preview_1.0.3_Rename AIO_Helpdesk_Tools Uninstall Software list` (explicit paths incl. 3 new
  files, never `git add .` , backups local-only). No commit/push by agent.

## FINAL — Combine-rename-README batch complete (Parts 1–3, 2026-12-19, pending CI + Windows smoke)

All six owner tasks in this batch are implemented locally. Preview 1.0.3 is still **NOT released/confirmed**;
last owner-confirmed baseline remains 1.0.2. Backup `_backup_Pre_1.0.3_combine-rename_2026-12-19/` is
local-only (never commit/push; `.gitignore` covers `_backup_*/` ).

| # | Owner task | Result |
|---|---|---|
| 1 | Backup first | `_backup_Pre_1.0.3_combine-rename_2026-12-19/` (477 entries, version 1.0.3, exclusions verified: no `01_OriginalSourceCode/`, no `config.js`, no nested backups) |
| 2 | Combine General + Windows Features into one General tab | Done (Part 1): all Windows Features sections + both live-state toggle catalogs inside General as classified sections; 32 → **31 tabs**, other order unchanged; OS/Win11 gates preserved |
| 3 | Rename Optimizer remnants to `AIO_Helpdesk_Tools` | Done (Part 2): published `AIO_Helpdesk_Tools_<Version>.exe(.config)` clean in ZIP, CI/preview ZIP build-stamped, Release ZIP clean; user-facing strings renamed; internal namespace/csproj/sln/assembly + legacy settings/mutex/ProgID/log identifiers kept deliberately and documented; `hellzerg/optimizer` attribution + GPL preserved |
| 4 | Redesign README (headings/highlights/tables) | Done (Part 3): banner/title/badges, status + honesty callouts, highlights table, TOC, install/run + ZIP contents + UAC + logs, screenshots section (current UI pending smoke; `images/` are upstream-era, not shown as current), classified feature tree, 31-tab usage table EN/VN, detailed module guide in collapsibles, safety/undo, Report & Dispatch, YARA bundle, CLI, build/CI/packaging naming, commit naming, docs index, roadmap/waiting, troubleshooting, attribution/license, VN summary. Stale claims fixed (English-only HTML report, published exe names, hover languages EN/VN/DE/FR/ES/PT/IT/NL/ID) |
| 5 | Uninstall Software (ex-UWP) Windows-style columns | Done (Part 2): icon/name/publisher/installed date/size/version/purpose-type/source from real registry Uninstall keys (HKLM/HKCU, 64+32-bit) + Store/UWP apps, honest N/A, search/sort/footer totals, confirm + shell-free uninstall; 3 new files (`Optimizer/SoftwareInventoryHelper.cs`, `Optimizer/Models/InstalledSoftware.cs`, `Optimizer/Forms/MainForm.UninstallSoftware.cs`) |
| 6 | Fix clipped menu text + audit panels for covered buttons | Done (Part 1): dock-order root cause fixed (`ArrangeShellDockOrder`: menu Top → status Bottom → header Top → sidebar Left → page title Top → content Fill); `PanelUi.Header`/rows auto-height; Execution Control/CIS/DeviceDriver/NetworkMonitor toolbars auto-height + wrapping; Overview/ApplicationConfig/Designer sections audited |

- **Final verification (local only, Part 3 re-run):** Roslyn csc net48 `/warn:4 /warnaserror` all **182**
  csproj Compile files exit 0, zero warnings, no missing includes; i18n EN/VN **638/638** key sets equal; hover
  catalog **198 entries / 314 labels, duplicates none**; nav order array = **31 tabs**, no `windows10Tab` in
  nav or i18n (internal Designer field kept for compile/rollback, page removed at startup
- section fields reused inside General); remaining "Optimizer" in src categorized (namespace ~181, qualified
    types/resources ~446, legacy identifiers, comments/attribution, legacy autostart-value deletion) — **no
    user-facing remnants**; no "Windows Features tab" / "Uninstall UWP" UI strings (only historical comments +
    honest Store/UWP source labels)
- every relative README link/path verified to exist in the repo root layout; README anchors checked.
- **NOT verified:** MSBuild/CI packaging with new names, Windows runtime (UAC, General combined sections,
  Uninstall list/icons/uninstall, menu/buttons at 100/150/200% DPI light+dark, README rendering on GitHub).
- **Next gates:** owner combined commit/push (exact commands in agent report; explicit paths + `git add -u`
  scopes, never `git add .` , backups never committed) → CI green → Windows 10/11 smoke from packaged ZIP
  (`logs\startup-trace.log` no `FAILED` ) → owner confirmation → only then publish 1.0.3 Release from
  `RELEASE_NOTES_1.0.3_DRAFT.md` (update draft for combine/rename/Uninstall/README first).
- **Suggested combined commit:**
  `Preview_1.0.3_Combine General rename AIO_Helpdesk_Tools Uninstall Software README` (one combined commit
  because Parts 1–3 share files; split names in earlier sections if owner prefers). No commit/push by agent.

## Devices-YARA-Overview Pre_1.0.3 backup+state freeze (2026-12-19)

- **Backup first (local-only):** `_backup_Pre_1.0.3_devices-yara-overview_2026-12-19/` created before any edit
  in this batch (never commit/push any backup; `.gitignore` covers `_backup_*/` ).
- Copied allowed top items only: root docs/files, `Optimizer/` , `docs/` , `scripts/` , `rules/` , `tools/` ,
    `templates/` , `images/` , `LICENSES/` , `01_Knowledge_Wiki/` , `.github/` , `.gitignore` .
- **Backup verification:** `version.txt` in backup = `1.0.3` ; 480 visible recursive entries scanned (33
  visible top-level entries); searches inside backup for `OriginalSourceCode` , `_backup_` , and `config.js`
  returned 0 matches (only allowed `config.example.js` present); excluded `01_OriginalSourceCode/` ,
  `02_ProjectDocuments/` , `00_Project_MGMT/` , `config.js` , `.git` , all existing `_backup_*/` .
- **State frozen:** Preview 1.0.3 in progress, NOT released/confirmed; last owner-confirmed baseline remains
  1.0.2; 31 tabs (General combined).
- Baseline Roslyn csc net48 `/warn:4 /warnaserror` on all 182 csproj Compile files (current Mac files
    re-uploaded to VM) exit 0 before edits.
- This batch: Devices toolbar clipping, YARA status/action columns, Overview blank hardening.
- No commit/push/CI/Windows claim by agent.

## FINAL — Devices-YARA-Overview batch complete (2026-12-19, pending CI + Windows smoke)

Preview 1.0.3 is still **NOT released/confirmed**; last owner-confirmed baseline remains 1.0.2. Backup
`_backup_Pre_1.0.3_devices-yara-overview_2026-12-19/` is local-only (480 entries, version 1.0.3, exclusions
verified; never commit/push any backup).

| # | Owner task | Result |
|---|---|---|
| 0 | Backup + freeze first | Done: backup above + freeze section before edits; final section here after |
| 1 | Devices two-line buttons clipped; audit all panels | Root cause: fixed 44px toolbar row + `WrapContents=false` + fixed button size. Fix: `PanelUi.MeasuredButtonSize` (measured text+padding at current font/DPI, requested width = minimum) in PanelUi/Device/NetworkMonitor/CIS/Execution/ApplicationConfig factories; auto-height wrapping toolbars (`PanelUi.Rows` 28/30 status + 38-46 toolbar rows AutoSize; Device/NetworkMonitor/ApplicationConfig rows AutoSize + wrap). Intended horizontal-scroll thumbnail/channel strips and top-down form flows audited and left unchanged. DPI 100/150/200 EN/VN light/dark by construction (SI + font measurement, palette colours), not screenshot-verified |
| 2 | YARA Status + summary + Recommended Action | Findings + process rows: colour Status (green check No match only after completed scan, red Match - investigate, amber Incomplete/error not safe to conclude, grey Not scanned yet), Recommended Action per finding/process row (quarantine/check signer-path/rescan/monitor), summary status bar, EN/VN legend + beginner hover entry, honest no-match != guaranteed safe. Process status kept per PID across refreshes; folder scans never mark processes scanned |
| 3 | Overview blank | Screenshot build 2026-12-18 20:26 UTC predates UI-simplify/combine batches (noted, not reproduced). Hardened anyway: plain scrollable TableLayoutPanel root, static header/Loading + placeholders in ctor before async, snapshot/widget collect+render isolated per section with placeholders, visible/BringToFront on select (`EnsureReady`), control-count/size/root/scroll logging, realtime widgets kept, no width-0 early return / MinimumSize scroll fight; header titles auto-height, taller header rows for wrapped actions |

- **Files changed (this batch, 15):** `Optimizer/Controls/PanelUi.cs` ,
  `Optimizer/Controls/DeviceDriverPanel.cs` , `Optimizer/Controls/NetworkMonitorPanel.cs` ,
  `Optimizer/Controls/CisBenchmarkPanel.cs` , `Optimizer/Controls/ExecutionControlPanel.cs` ,
  `Optimizer/Controls/ApplicationConfigPanel.cs` , `Optimizer/Controls/YaraScannerPanel.cs` ,
  `Optimizer/Controls/OverviewPanel.cs` , `Optimizer/FeatureDescriptions.cs` ,
  `Optimizer/Resources/i18n/EN.json` , `Optimizer/Resources/i18n/VN.json` , `README.md` , `CHANGELOG.md` ,
  `CHECKPOINT.md` , `PROJECT_INSTRUCTIONS.md` (error-log root causes/prevention for all three).
- No new files, csproj unchanged (182 Compile).
- **Verification (local only):** baseline and final Roslyn csc net48 `/warn:4 /warnaserror` all **182** csproj
  Compile files exit 0, zero warnings (current Mac files re-uploaded to VM first; SMA/Shell32 stubs); i18n
  EN/VN **646/646** key sets equal; hover catalog **199 entries / 316 labels, duplicates none**; nav order
  array identical, **31 tabs** (General combined, order unchanged)
- Mac read-back sizes match VM for all 15 files.
- **NOT verified:** MSBuild/CI, Windows runtime (Devices/YARA/Overview at 100/150/200% DPI EN/VN light+dark,
  real YARA scan verdicts, Overview first-show). No commit/push/CI/Windows claim by agent.
- **Next gates:** owner combined commit/push (exact explicit-path commands in agent report, incl.
  still-uncommitted combine-rename batch paths; never `git add .` , backups never committed, forbidden-staged
  grep must print nothing, verify staged vs unstaged) → CI green → Windows 10/11 smoke from packaged ZIP →
  owner confirmation before any 1.0.3 release.
- **Suggested combined commit:** `Preview_1.0.3_Fix Devices YARA status Overview blank`

## Options-fix Pre_1.0.3 backup+state freeze (2026-12-19)

- **Backup first (local-only):** `_backup_Pre_1.0.3_options-fix_2026-12-19/` created before any edit in this
  batch (never commit/push any backup; `.gitignore` covers `_backup_*/` ).
- Copied allowed top items only: 24 root files, `Optimizer/` , `docs/` , `scripts/` , `rules/` , `tools/` ,
    `templates/` , `images/` , `LICENSES/` , `01_Knowledge_Wiki/` , `.github/` , `.gitignore` .
- **Backup verification:** `version.txt` in backup = `1.0.3` ; 480 visible recursive entries scanned (33
  visible top-level entries); searches inside backup for `OriginalSourceCode` , `_backup_` , and `config.js`
  returned 0 matches (only allowed `config.example.js` present); folder searches for `bin` /`obj` returned 0
- `package` matched only `scripts/package-release.ps1` , `docs/cloud/script-package-manifest.schema.json` ,
    `Optimizer/packages.config` (no package output).
- Excluded `01_OriginalSourceCode/` , `02_ProjectDocuments/` , `00_Project_MGMT/` , `config.js` , `.git` , all
    existing `_backup_*/` .
- **State frozen:** Preview 1.0.3 in progress, NOT released/confirmed; last owner-confirmed baseline remains
  1.0.2; 31 tabs (General combined/separate, Options separate last).
- Owner approved: keep Options separate, fix empty Options, populate with real settings only.
- This batch: diagnose empty Options root cause, robust scrollable auto-height layout, real
    Appearance/Behavior/Troubleshooting/Updates/About sections reusing existing handlers/persistence, EN/VN
    hover, docs.
- No commit/push/CI/Windows claim by agent.

## FINAL — Options-fix batch complete (2026-12-19, pending CI + Windows smoke)

Preview 1.0.3 is still **NOT released/confirmed**; last owner-confirmed baseline remains 1.0.2.

Backup `_backup_Pre_1.0.3_options-fix_2026-12-19/` is local-only (480 visible recursive entries scanned, 33
visible top-level, version 1.0.3, exclusions verified: no `01_OriginalSourceCode/` , `02_ProjectDocuments/` ,
`00_Project_MGMT/` , `config.js` , `.git` , `bin` /`obj`, package output, or nested `_backup_*/` ; never
commit/push any backup).

| # | Owner task | Result |
|---|---|---|
| 0 | Backup + freeze first | Done: backup above + freeze section before edits; final section here after |
| 1 | Diagnose empty Options | Root cause (code evidence; exact runtime trigger needs the Windows `startup-trace.log` FAILED line): absolute-coordinate layout placed controls only from the tab `Layout` event / `RefreshOptionsStrings()`, which had no null guard and was chained after nine other `Refresh*Strings()` in one `SafeInit`, while `InitOptionsUi` was one all-or-nothing init starting with an exe-config read that can throw. Any single failure blanked Options with no show-time recovery |
| 2 | Robust fix, Options separate | Scrollable auto-height `TableLayoutPanel` root, static sections added immediately in init, per-section try/catch with visible placeholder, designer leftovers hidden up front, root `BringToFront`, `EnsureOptionsReady()` on select (visible/BringToFront, real state refresh, fit, AppLog control count/size/scroll), null-guarded refresh, each `Refresh*Strings` isolated. No fixed section heights; measured buttons; DPI/light-dark/EN-VN by construction |
| 3 | Populate real only | Appearance: dark mode + accent color (existing handlers/persistence). Language: existing combo/flag. Behavior: tray icon, start with Windows (state read from HKCU Run registry on open), High-DPI PerMonitorV2 config. Updates: app name, version/build, notify-only check (existing), new Open GitHub Releases (manual download, no fake install), update on launch. Troubleshooting: logs-folder path, view errors, open logs folder, new Copy diagnostics (real version/build/Windows/language/theme/state/log paths, no secrets), configuration folder, Repair, Reinforce. About: app/author/version-build + existing support links. EN/VN beginner hover for new/non-obvious controls |
| 4 | Docs | README (status, feature map, tab 31, troubleshooting), CHANGELOG, PROJECT_INSTRUCTIONS Build Issues Log (root cause + prevention), this CHECKPOINT |

- **Files changed (10):** `Optimizer/Forms/MainForm.Options.cs` (27914 -> 51050 bytes),
  `Optimizer/Forms/MainForm.cs` (307899 -> 307947), `Optimizer/Forms/MainForm.ModernTabs.cs` (7724 -> 8310),
  `Optimizer/FeatureDescriptions.cs` (156894 -> 161389), `Optimizer/Resources/i18n/EN.json` (31863 -> 32989),
  `Optimizer/Resources/i18n/VN.json` (39936 -> 41316), `README.md` (81419 -> 82469), `CHANGELOG.md` (88759 ->
  90182), `PROJECT_INSTRUCTIONS.md` (57313 -> 58541), `CHECKPOINT.md` (freeze + this final section).
- No new files, no csproj change, 31-tab order unchanged (General separate tab 3, Options last).
- **Verification (local only):** baseline and final Roslyn csc net48 `/warn:4 /warnaserror` all **182** csproj
  Compile files exit 0, zero warnings (current Mac key files re-uploaded and byte-compared first; SMA/Shell32
  stubs); i18n EN/VN **660/660** key sets equal; hover catalog **203** entries, scope+label duplicates none;
  nav order array identical to previous batch (31 tabs, optionsTab last).
- **Changed files:** written back to the Mac and read back by size (bytes_written matches VM sizes above).
- **NOT verified:** MSBuild/CI, Windows runtime (Options first-open/sections at 100/150/200% DPI EN/VN
  light+dark, tray/autostart/DPI toggles, Copy diagnostics clipboard, Open GitHub Releases). No
  commit/push/CI/Windows claim by agent.
- **Next gates:** owner combined commit/push (exact explicit-path commands in agent report, incl.
  still-uncommitted earlier 1.0.3 batches sharing files; never `git add .` , backups never committed,
  forbidden-staged grep must print nothing, verify staged vs unstaged) → CI green → Windows 10/11 smoke from
  packaged ZIP (UAC first; Options tab 31 populated
- `logs\startup-trace.log` has no `FAILED` lines) → owner confirmation before any 1.0.3 release.
- **Suggested commit:** `Preview_1.0.3_Fix Options empty populate settings`

## Health-report Pre_1.0.3 backup+state freeze (2026-12-19)

- **Backup first (local-only):** `_backup_Pre_1.0.3_health-report_2026-12-19/` created before any edit in this
  batch (never commit/push any backup; `.gitignore` covers `_backup_*/` ).
- Copied allowed top items only: 24 root files, `Optimizer/` , `docs/` , `scripts/` , `rules/` , `tools/` ,
    `templates/` , `images/` , `LICENSES/` , `01_Knowledge_Wiki/` , `.github/` , `.gitignore` .
- **Backup verification:** `version.txt` in backup = `1.0.3` ; 480 visible recursive entries scanned (33
  visible top-level entries); searches inside backup for `OriginalSourceCode` , `_backup_` , and `config.js`
  returned 0 matches (only allowed `config.example.js` present); folder searches for `bin` /`obj` returned 0.
- Excluded `01_OriginalSourceCode/` , `02_ProjectDocuments/` , `00_Project_MGMT/` , `config.js` , `.git` , all
    existing `_backup_*/` .
- **State frozen:** Preview 1.0.3 in progress, NOT released/confirmed; last owner-confirmed baseline remains
  1.0.2; 31 tabs (General combined, Options separate last); HTML report currently English-only.
- Owner superseded that rule for this batch: report language follows app language (EN/VN full, other app
    languages documented fallback), plus a detailed Computer Health Report section I-X with real collectors
    only, Before (app open) / After (export) snapshot, compact one-page print CSS for that section,
    footer/contact update.
- No commit/push/CI/Windows/print claim by agent.

## Health report + app-language + Overview/Options plain-visible final (2026-12-19)

- Backup: `_backup_Pre_1.0.3_health-report_2026-12-19/` local-only, exclusions verified before edits (480
  visible entries; no `01_OriginalSourceCode/` , `02_ProjectDocuments/` , `00_Project_MGMT/` , `config.js` ,
  `.git` , existing backups, `bin` /`obj`). Never commit/push.
- Narrow exception (owner-authorized 2026-12-19 urgent addition): read-only original Options configuration only
  (`01_OriginalSourceCode/Optimizer/Forms/MainForm.Options.cs`, 27,178 bytes) to restore Options visibility at
  least like original.
- No original code copied or modified; no other original files read.
- Report language follows app language (supersedes English-only): EN/VN full, other app languages documented
  English fallback stated in report; evidence values verbatim.
- Section 11 COMPUTER HEALTH REPORT I-X added (real collectors only, honest N/A/not counted, VM stated, serial
  partial/redacted, masked license/OEM key only, Before app-open in-memory / After export, compact print CSS
  scoped to section 11 trying one printed page, Prepared by + Design by Nguyen The Phuong -
  phuong.nguyenxnk@gmail.com - Whatsapp/Telegram: 0968677889 footer).
- Contact also in Options About + README.
- Overview/Options blank root-cause fix: palette synced before construction; explicit Fore/Back at label
  creation (no white-on-light); plain standard header docked top with explicit colors on both tabs; explicit
  root bounds instead of Dock-in-AutoScroll; Options root height summed from rows (GetPreferredSize collapsed);
  Options tree re-themed on show.
- Logged in PROJECT_INSTRUCTIONS Build Issues Log.
- Verification (static only): Roslyn csc net48 `/warn:4 /warnaserror` , 183 csproj Compile files, exit 0; i18n
  EN/VN 662/662 parity; hover catalog 203 entries / 324 scope+label pairs, duplicates none; nav order 31 tabs
  unchanged (Overview first, Options last).
- NOT verified: MSBuild/CI, Windows runtime/smoke, report generation EN/VN/other language, Before capture
  timing, print one-page fit, DPI/light-dark Overview+Options layout. 1.0.3 remains Preview, baseline 1.0.2.
- Suggested commit: `Preview_1.0.3_Computer health report app language Overview Options contact` (explicit
  paths only, never `git add .` , forbidden-staged grep must print nothing; earlier uncommitted 1.0.3 batches
  share files - verify staged vs unstaged before commit).

## Overview/Options failsafe batch - FREEZE (2026-12-19)

- Backup first: `_backup_Pre_1.0.3_overview-options-failsafe_2026-12-19/` local-only, 481 entries scanned, 33
  top-level items; exclusions verified (no 01_OriginalSourceCode, no nested _backup_, no config.js). Never
  commit/push the backup.
- Owner evidence: Overview/Options still blank on Windows
- app.log/startup-trace.log (build folder b20261219.0420.43) show 8 init failures: InitOverviewTab /
    RefreshExecutionControlStrings x2 / LoadTranslation ArgumentOutOfRange index -1 at
    TabControl.SetTabPage/UpdateTab/TabPage.UpdateParent, InitDiskActivityUi index 12,
    RefreshDiskActivityStrings x2 NRE, InitToggleCatalog NRE in ToggleCatalogSection.OnResize during ctor.
- Overview EnsureReady size=200x100 visible=False staticLoaded=False; Options init ok controls=106.
- Freeze state: 1.0.3 Preview only, last owner-confirmed baseline 1.0.2; no CI/Windows claim for this batch
  until owner push + CI green + Windows smoke with initFailures=0.

## Overview/Options failsafe + light default - FINAL (2026-12-19, local only)

- Root cause: TabPages.Insert(0, overviewTab) pre-handle phantom page; see CHANGELOG top entry +
  PROJECT_INSTRUCTIONS Build Issues Log row. All 8 failures traced to that + ToggleCatalog ctor
  Width-before-header.
- Implemented: append-only tabs, Text-before-Add, SafeSetTabText, Translate isolation, Overview landing
  selected/highlighted (ctor/after removals/Shown), membership logging, Disk/FileHandles append-only, Disk
  refresh guards, ToggleCatalog guards, high-contrast diagnostic headers + error/log-path placeholder on
  Overview/Options, EnsureReady bounds/colors/scroll logging, light modern default + one-time migration (dark
  in Options), Overview updates/devices real-data widget detail.
- **Files changed:** Optimizer/Forms/MainForm.cs, MainForm.ModernTabs.cs, MainForm.DiskActivity.cs,
  MainForm.FileHandles.cs, MainForm.Options.cs, Optimizer/Controls/OverviewPanel.cs, ToggleCatalogPanel.cs,
  Optimizer/OverviewHealthHelper.cs, Optimizer/Models/Options.cs, Optimizer/OptionsHelper.cs,
  Optimizer/Theme/Palette.cs, ThemeManager.cs, README.md, CHANGELOG.md, CHECKPOINT.md, PROJECT_INSTRUCTIONS.md.
- No new files, csproj unchanged (183 Compile).
- Verification (local): Roslyn net48 /warn:4 /warnaserror 183 exit 0; i18n 662/662; hover 203/324 dup none; nav
  31 Overview first Options last.
- NOT verified: CI/MSBuild, Windows runtime.
- **Next:** owner combined push (see report), CI green, download newest build-stamped ZIP, Windows smoke:
    initFailures=0, Overview landing visible+highlighted, Options visible, light default, dark toggle works,
    send app.log/startup-trace.log + screenshot if blank.
- Suggested commit: `Preview_1.0.3_Overview Options failsafe light default landing` .

## YARA status fix - FREEZE (2026-12-19)

- **Backup:** first: `_backup_Pre_1.0.3_yara-general-design_2026-12-19/` local-only, created before any edit in
  this batch; 33 visible top-level entries, 481 visible recursive entries scanned, `version.txt` = `1.0.3` ;
  searches inside backup for `OriginalSourceCode` , `_backup_` , `config.js` returned 0 matches.
- Excluded `01_OriginalSourceCode/` , `02_ProjectDocuments/` , `00_Project_MGMT/` , `config.js` , `.git` , all
    existing `_backup_*/` .
- Never commit/push any backup.
- Freeze state: Preview 1.0.3 in progress, NOT released/confirmed; last owner-confirmed baseline 1.0.2; 31
  tabs, Overview landing, light default.
- Owner reports YARA status does not work.
- This batch: YARA only (no General files) - diagnose status column/bar update paths for
    folder/file/process/quick/scheduled scans; visible transitions grey not-scanned -> amber running -> green
    no-match (completed only) / red match / amber incomplete-error-cancel; log verdict.
- No commit/push/CI/Windows claim by agent.

## YARA status fix - FINAL (2026-12-19, local only, pending CI + Windows smoke)

- Backup `_backup_Pre_1.0.3_yara-general-design_2026-12-19/` local-only (33 visible top-level, 481 scanned,
  version 1.0.3, exclusions 0; never commit/push). Preview 1.0.3 NOT released; baseline 1.0.2.
- Root causes: status bars were uncoloured plain Labels (only list cells coloured); no Running state;
  Downloads/Temp quick buttons never scanned; scheduled latest.json never read back; Export/Copy overwrote
  verdict bar; concurrent scans raced cancel/result; early-error returns logged no verdict; process status
  keyed by PID only; long summary clipped (no wrap); theme switch would reset label colours.
- **Fix:** single `ScanVerdict` model (grey NotScanned / amber Running / green NoMatch completed-only / red
  Match / amber Incomplete cancel-timeout-error) on both bars + findings row + process rows + scheduled bar +
  latest.json verdict + app.log verdict= on every exit; quick targets scan immediately; one-scan guard;
  exception lands amber with buttons restored; process identity PID+name+start-time, finding carries ProcessId
- bars wrap; ApplyTheme re-applies verdict colours; legend EN/VN gains Scanning.
- **Files changed:** (5): `Optimizer/Controls/YaraScannerPanel.cs` (64243 -> 79875),
  `Optimizer/YaraScannerHelper.cs` (29880 -> 33581), `Optimizer/ScheduledYaraScanHelper.cs` (14206 -> 17749),
  `PROJECT_INSTRUCTIONS.md` , `CHECKPOINT.md` .
- No General files, no new files, csproj unchanged.
- README/CHANGELOG left for parent combined update (parallel General batch).
- **Verification:** (local only): baseline + final Roslyn csc net48 /warn:4 /warnaserror all 183 csproj Compile
  files exit 0; static verdict matrix 7/7 (green only completed+0 findings+0 errors); EN/VN status-colour
  tokens 10/10 vs PanelUi.StatusColor ordering; entry-point grep covers folder/file (Scan Selected Target),
  quick Downloads/Temp/Startup, process double-click, scheduled LoadLatest; Mac read-back sizes match VM.
- NOT verified: MSBuild/CI, Windows runtime (real scan verdicts, colours light/dark, DPI wrap, scheduled
    latest.json display).
- Suggested commit: `Preview_1.0.3_Fix YARA status verdict bars running scheduled` (explicit paths only, never
  git add ., backups never committed).

## General redesign - FINAL (2026-12-19, local only, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_yara-general-design_2026-12-19/` local-only, verified present before any
  General edit (33 visible top-level, 481 scanned, version 1.0.3, exclusions 0; never commit/push).
- Preview 1.0.3 NOT released; baseline 1.0.2.
- Sibling YARA batch ran in parallel on its own files; no YARA file was edited by this batch (fresh sibling
    YARA files were only read into the local compile mirror).
- **Owner screenshot:** General dense light rows, toggles clipped right, purple/black inconsistent.
- **Root causes:** 42px rows/4px gaps, no ON/OFF text on legacy ToggleCards, switch docked flush right,
    ColumnsPanel scrollbar width not reserved, ON = user accent purple vs near-black OFF knob, obsolete
    whole-card disable killed hover and Translate overwrote the suffix.
- **Fix:** InitGeneralDesign (28px page padding/gap, 430 min column, 13pt section headers, 60px rows, 10px row
  gap); ToggleCard bordered rounded card (radius 10, stroke, 16px padding, wrapping name, ON/OFF StatePill
  72x30, switch 60x34, manual safe-margin layout, SetObsolete with OBSOLETE/LỖI THỜI pill + suffix + hover
  kept, RefreshLanguage); MoonToggle centred track with inset, ToggleOn blue/neutral slate/muted disabled
- Palette ToggleOn tokens light+dark; ToggleCatalogPanel header/subtitle/category spacing, bordered cards, pill
    beside switch, 42px Refresh/Guide buttons, muted unchangeable rows; ColumnsPanel reserves scrollbar + safe
    margin.
- Real Windows state, one switch, handlers and 31-tab order unchanged.
- **Files changed:** (10): `Optimizer/Forms/MainForm.cs` , `Optimizer/Controls/ToggleCard.cs` ,
  `Optimizer/Controls/MoonToggle.cs` , `Optimizer/Controls/ToggleCatalogPanel.cs` ,
  `Optimizer/Controls/LayoutPanels.cs` , `Optimizer/Theme/Palette.cs` , `README.md` , `CHANGELOG.md` ,
  `CHECKPOINT.md` , `PROJECT_INSTRUCTIONS.md` .
- No new files, csproj unchanged (183 Compile).
- **Verification:** (local only): baseline + final Roslyn csc net48 /warn:4 /warnaserror all 183 csproj Compile
  files exit 0 (final incl. sibling YARA files); i18n EN/VN 662/662; hover catalog 203 entries / 324 labels,
  duplicates none; nav order 31 tabs Overview first Options last; Mac read-back sizes match VM.
- NOT verified: MSBuild/CI, Windows runtime (General light/dark, 100/150/200% DPI, EN/VN pill/obsolete, catalog
    refresh/guide).
- Suggested commit: `Preview_1.0.3_General redesign toggle cards ON OFF pill` (explicit paths only, never git
  add ., backups never committed; combine with sibling YARA paths only as parent directs).

## General standard toggle sizing - FINAL (2026-12-19, local only, pending CI + Windows smoke)

- Backup `_backup_Pre_1.0.3_general-standard_2026-12-19/` local-only (481 entries, version 1.0.3, exclusions
  verified; never commit/push). Preview 1.0.3 NOT released; baseline 1.0.2.
- Owner screenshot: overdone rows, duplicate OFF pill, switch clipped far right/below pill. Root cause DPI
  double-scale: ctor `Draw.SI()` + AutoScaleMode.Dpi; Panel Dock=Fill in scaled Padding offset; setter bounds
  re-scaled.
- Standard logical specs applied: page pad 20, col/section gap 20, min col 400 responsive 2/1, scrollbar
  reserve, row 52, row gap 8, card pad 16/10, label 10.5pt, header 12pt, integrated switch text+52x28 right
  inset 16 same centre, no pill, catalog/obsolete same, light/dark palette unchanged.
- Ctor logical, runtime SI+Arrange, ToggleCard AutoScale None, geometry log assertions.
- Files changed (9): Optimizer/Controls/ToggleCard.cs, MoonToggle.cs, ToggleCatalogPanel.cs, LayoutPanels.cs,
  Optimizer/Forms/MainForm.cs, README.md, CHANGELOG.md, CHECKPOINT.md, PROJECT_INSTRUCTIONS.md. No new
  files/csproj change.
- Verification: Roslyn 183 exit 0; i18n 662/662; hover 203/324 dup none; nav 31 unchanged. NOT CI/Windows/DPI
  verified.
- Commit: `Preview_1.0.3_Redesign General standard toggle sizing` .

## Options original-standard - FREEZE / backup+audit only (2026-12-19)

- **Backup:** first: `_backup_Pre_1.0.3_options-original-standard_2026-12-19/` local-only, created before any
  Options edit; 33 visible top-level entries + `.github/` + `.gitignore` , 481 visible recursive entries
  scanned, `version.txt` = `1.0.3` ; exclusions verified inside backup (0 matches: `01_OriginalSourceCode` ,
  `02_ProjectDocuments` , `00_Project_MGMT` , `config.js` , nested `_backup_` , `.git` , `obj`
- `bin` /`package` matched only legit source files, no bin/obj/package output dirs).
- Never commit/push any backup (`.gitignore` covers `_backup_*/` ).
- Owner evidence: Options screenshot build `b20261219.0538.45` , diagnostic header `3632x1829` , 111 controls,
  sections clipped right/bottom, unusable; make original-like standard. Preview 1.0.3 NOT released; baseline
  1.0.2; Options stays separate tab 31.
- Audit only in this step (no source edits): original Options read-only under the owner-authorized narrow
  exception (structure/settings/controls/dimensions only, nothing modified or copied)
- current `Optimizer/Forms/MainForm.Options.cs` + MoonToggle/LayoutPanels/Palette/MainForm audited for DPI
    double-scale, absolute coords, root width, diagnostic header, and every real
    setting/button/language/theme/about/contact to preserve.
- Implementation plan is in the agent report to the parent; next step implements original-like standard layout
    reusing existing handlers/persistence, then Roslyn/i18n/nav verification.
- No CI/Windows claim.

## Options original-standard - FINAL (2026-12-19, local only, pending CI + Windows smoke)

- Backup `_backup_Pre_1.0.3_options-original-standard_2026-12-19/` local-only (481 entries, exclusions
  verified; never commit/push). Preview 1.0.3 NOT released; baseline 1.0.2; Options separate tab 31.
- Root causes (owner screenshot b20261219.0538.45, diagnostic header 3632x1829, 111 controls, clipped
  right/bottom): single full-width TableLayoutPanel Percent+AutoSize with unwrapped labels; FitOptionsLayout
  stale summed heights; mixed logical/device DPI double-scale; root no scrollbar reserve; diagnostic header;
  toggle rows 48 vs 52.
- **Fix:** (Optimizer/Forms/MainForm.Options.cs only
- LayoutPanels unchanged): ColumnsPanel root padding 20 gap 20 max content 1280 centred, 2 cols wide (min col
    370) / 1 narrow, left Behavior/Appearance/Language right Updates/Troubleshooting/About, section
    StackPanels, cards 16/12, rows 52 gap 8, wrapping labels MaximumSize-constrained to card/section, control
    right (integrated switch inset 16), buttons 36 measured wrap (action rows stack when narrow), combo 220,
    flag 30x20, chips 36, vertical scroll only + explicit scroll extent, diagnostic header removed (log only).
- Runtime device px Draw.SI + LayoutUtil.Arrange (built after AutoScale); ToggleCard AutoScaleMode.None.
- Geometry assertions logged simulated DPI 100/150/200 + actual.
- Preserved: all real settings/language/theme/accent/about/contact/buttons/handlers/persistence/state refresh
  EN/VN hover.
- Files changed (5): Optimizer/Forms/MainForm.Options.cs, README.md, CHANGELOG.md, CHECKPOINT.md,
  PROJECT_INSTRUCTIONS.md. No new files/csproj change.
- Verification: Roslyn net48 /warn:4 /warnaserror 183 exit 0; i18n 662/662; hover 203/324 dup none; nav 31
  Overview first Options last; sizing grep clean. NOT CI/Windows/DPI verified.
- Commit: `Preview_1.0.3_Restore Options original standard layout` (explicit paths only, never git add .,
  forbidden-staged grep must print nothing; earlier uncommitted 1.0.3 batches share docs - verify staged vs
  unstaged).


## General + Options font fix, Startup merge - FINAL (2026-12-19, local only, pending CI + Windows smoke)

- Backup `_backup_Pre_1.0.3_general-font-startup-merge_2026-12-19/` local-only (Optimizer + version.txt;
  never commit). Preview 1.0.3 NOT released; baseline 1.0.2.
- Root cause: AutoScale multiplies explicit child fonts each pass, never restored to standard pt;
  inflated VN General labels/rows, separate TẮT pill, clipped switch; Options same mechanism.
- Fix: ramp 18/13/10/9/10/9, Typography.Pin idempotent re-pin on scale/theme/language/show, rows 52
  gap 8 padding 20, integrated 52x28 switch right inset 16, geometry log pt/bounds/DPI ok/BAD.
- Startup merged: Apps & Startup host, subtabs Installed Apps | Startup Apps, nav 31 -> 30,
  controls/handlers/search/filter/sort/hover/i18n preserved, gates remove only own subtab.
- Verification: Roslyn 184 exit 0; nav 30 no startupTab. NOT CI/Windows/DPI verified.
- Commit: `Preview_1.0.3_Fix General Options font merge Startup`.

## Dashboard network-compact - FINAL (2026-12-19, local only, pending CI + Windows smoke)

- Backup `_backup_Pre_1.0.3_dashboard-network-compact_2026-12-19/` local-only (Optimizer +
  version.txt 1.0.3 + 4 docs changed; exclusions verified; never commit/push). Preview 1.0.3 NOT
  released; baseline 1.0.2; nav 30 unchanged.
- Owner screenshot: Network gauge red X (Paint exception), RAM N/A GlobalMemoryStatusEx error,
  long red hardware text, log/help box dominating the tab.
- Root causes: unguarded MetricGauge.OnPaint + NaN not rejected by Math.Min/Max clamp (non-finite
  network value -> GDI+ throw -> red X); MEMORYSTATUSEX sealed class passed by ref =
  pointer-to-pointer, dwLength check always failed; one long sensor label + multi-line card detail.
- Fix: Paint guard all gauges (log once/gauge + fallback, finite/bounds validation, disposed GDI);
  RAM struct-by-ref dwLength=Marshal.SizeOf + Win32 error + documented fallback
  (Memory\Available MBytes + WMI total) + honest N/A, source/failure logged once; network
  reset/link-speed/rate validation; 4 equal cards title/big value/one subline/sparkline; compact
  GPU/Battery/Temp/Fan chips tooltip-only detail; toolbar Pause/interval/Live-Paused dot/Updated/
  clickable warning count/? How-to-read; collapsible Activity & Warnings (count), default collapsed,
  auto-expand on new warning/error; typography pin 18/13/10/9; light/dark; EN/VN Live strings.
- Files changed (8): Optimizer/Controls/DashboardPanel.cs, Optimizer/Controls/PanelUi.cs,
  Optimizer/SystemDashboardHelper.cs, Optimizer/GpuPeripheralDiagnosticsHelper.cs, README.md,
  CHANGELOG.md, CHECKPOINT.md, PROJECT_INSTRUCTIONS.md. No new files/csproj change.
- Verification: backup entries/version verified; local brace/identifier checks. NOT Roslyn/CI/
  Windows verified in this batch - parent Roslyn + Windows smoke required.
- Commit: `Preview_1.0.3_Fix Dashboard network paint RAM compact` (explicit paths only, never
  git add ., forbidden-staged grep must print nothing; earlier uncommitted 1.0.3 batches share
  docs - verify staged vs unstaged).

## Hardware merge - FINAL (2026-12-19, local only, pending CI + Windows smoke)

- Backup: NO new backup. Same verified `_backup_Pre_1.0.3_dashboard-network-compact_2026-12-19/`
  as the Dashboard batch above covers this addition (taken before Dashboard edits; existence
  re-verified only; never commit/push). Preview 1.0.3 NOT released; baseline 1.0.2.
- Merge: Hardware Diagnostics standalone tab removed, nav 30 -> 29. Hardware host = `indiciumTab`
  (Chip glyph, Monitoring module, Hardware/Phần cứng) with inner MoonTabs subtabs
  **Inventory | Diagnostics** (Kiểm kê | Chẩn đoán). Inventory = existing `HardwarePanel`
  reparented unchanged (7 grouped subtabs, Refresh/Save/Copy, badges, hover/theme/typography;
  hidden designer controls stay behind inner tabs). Diagnostics = former `diagnosticsTab` page
  moved in unchanged (6 sections + results/log/export). New `Forms/MainForm.Hardware.cs`
  host wrapper (Apps & Startup pattern); csproj Compile include added.
- Gates: `DisableIndicium` removes only Inventory subtab + trayHW; Diagnostics has no disable
  gate and stays reachable; host removed only when empty. Failsafe: if either panel init failed,
  host is not built and both tabs stay standalone (logged).
- Deep links: menu Tools, Overview widget, playbook, HardwarePanel Storage buttons ->
  Hardware > Diagnostics; tray Hardware Information -> Hardware > Inventory; alert/playbook/hover
  wording "Hardware > Diagnostics". Translate skips `diagnosticsTab` key;
  `RefreshHardwareLanguage` owns host/subtab titles EN/VN (other languages English fallback).
- Files changed (12): new Optimizer/Forms/MainForm.Hardware.cs; Optimizer/Forms/MainForm.cs,
  Optimizer/Forms/MainForm.ModernTabs.cs, Optimizer/Optimizer.csproj,
  Optimizer/Controls/HardwarePanel.cs, Optimizer/FeatureDescriptions.cs,
  Optimizer/PlaybookHelper.cs, Optimizer/AlertCenterHelper.cs, README.md, CHANGELOG.md,
  CHECKPOINT.md, PROJECT_INSTRUCTIONS.md.
- Verification: nav order array 29 (overview first, options last, no diagnosticsTab), glyphs 29,
  local brace/identifier checks. NOT Roslyn/CI/Windows/DPI verified - parent Roslyn + Windows
  smoke required (29 tabs; Inventory/Diagnostics subtabs; deep links; DisableIndicium gate;
  EN/VN titles; light/dark).
- Commit: `Preview_1.0.3_Merge Hardware Diagnostics into Hardware` (explicit paths only, never
  git add ., forbidden-staged grep must print nothing; Dashboard + earlier uncommitted 1.0.3
  batches share docs - verify staged vs unstaged; combine with Dashboard commit if uncommitted).

## Network merge - FINAL (2026-12-19, local only, pending CI + Windows smoke)

- Backup: one verified `_backup_Pre_1.0.3_network-merge_2026-12-19/` (Optimizer +
  version.txt 1.0.3 + README/CHANGELOG/CHECKPOINT/PROJECT_INSTRUCTIONS; 6 entries;
  exclusions original/docs/owner/config/backups/.git/bin/obj verified; never commit/push).
  Keep-5 note: nothing pruned (needs verified replacement + owner-confirmed list).
  Preview 1.0.3 NOT released; baseline 1.0.2.
- Merge: Network Monitor + Hosts standalone tabs removed, nav 29 -> 27. Network host =
  `pingerTab` (Pulse glyph, Monitoring module, Network/Mạng) with inner MoonTabs subtabs
  **Toolbox | Monitor | Hosts** (Hộp công cụ | Giám sát | Hosts). Toolbox = existing
  `netTools` (DNS | Pinger | Tools) reparented unchanged (Tools: Overview/Traceroute/DNS
  Lookup/Port Checker/Quick Fix/Public IP/Speed Test/Wake-on-LAN/Scan History; inner page
  relabelled Toolbox -> Tools/Công cụ). Monitor = former `networkMonitorTab` page moved in
  unchanged (8 sections, live/history/actions). Hosts = designer `hostsEditorTab` page
  moved in unchanged (editor/actions/backup/lock; LayoutHostsTab on subtab switch). New
  `Forms/MainForm.Network.cs` host wrapper (Hardware/Apps & Startup pattern); csproj
  Compile include added.
- Gates: `DisablePinger` removes only Toolbox + trayPinger; `DisableHostsEditor` removes
  only Hosts + trayHosts; Monitor has no disable gate; host removed only when empty.
  Failsafe: if any page/panel init failed, host is not built and all three tabs stay
  standalone (logged).
- Deep links: menu Tools Network Toolbox/Monitor/Hosts Editor, tray Network/Hosts,
  Overview widget -> Network > Monitor, playbook diagnostics -> Monitor / Quick Fix ->
  Toolbox, Toolbox LAN/Wi-Fi/Connections buttons -> Monitor section
  (`NetworkMonitorPanel.ShowSection`). Translate skips moved-page keys;
  `RefreshNetworkLanguage` owns host/subtab titles EN/VN (i18n 665/665).
- Files changed (15): new Optimizer/Forms/MainForm.Network.cs; Optimizer/Forms/MainForm.cs,
  Optimizer/Forms/MainForm.ModernTabs.cs, Optimizer/Optimizer.csproj,
  Optimizer/Controls/NetworkMonitorPanel.cs, Optimizer/Controls/NetworkToolsPanel.cs,
  Optimizer/Controls/OverviewPanel.cs, Optimizer/FeatureDescriptions.cs,
  Optimizer/PlaybookHelper.cs, Optimizer/Resources/i18n/EN.json,
  Optimizer/Resources/i18n/VN.json, README.md, CHANGELOG.md, CHECKPOINT.md,
  PROJECT_INSTRUCTIONS.md.
- Verification: nav order array 27 (overview first, options last, no
  networkMonitorTab/hostsEditorTab), glyphs 27, i18n EN/VN 665/665 equal, Roslyn net48
  /warnaserror 186 csproj files exit 0 (workspace mirror). NOT CI/Windows/DPI verified -
  Windows smoke required (27 tabs; Toolbox/Monitor/Hosts subtabs; deep links; gates;
  EN/VN titles; light/dark).
- Commit: `Preview_1.0.3_Merge Network Monitor Hosts tabs` (explicit paths only, never
  git add ., forbidden-staged grep must print nothing; earlier uncommitted 1.0.3 batches
  share docs - verify staged vs unstaged).
