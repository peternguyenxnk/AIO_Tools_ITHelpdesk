# Version Diff — 1.0.3 (Preview) vs 1.0.2 (owner-confirmed baseline)

> Living document. Update in **every batch** that changes user-visible behaviour,
> packaging, safety, or known limitations. The final GitHub Release changelog is
> generated from this file after CI green + Windows smoke + owner confirmation.
> Status column: `local` = implemented locally only, `pending` = awaiting CI/Windows
> proof, `confirmed` = owner-confirmed. Never mark confirmed without evidence.

Last updated: 2026-12-19 (Reports/Alerts merge + design standard + playbooks; local, pending CI + Windows smoke)

## Added

| Change | Source batch | Status |
|---|---|---|
| Restore & Undo, global Restore Defaults, restore points | 1.0.3 Batch 1 | pending |
| Detailed CIS checklist (19 controls) with Win11/Win10 scoring profiles | Batch 2 + CIS profiles | pending |
| Browser-extension + account/MFA posture audit | Batch 3 | pending |
| Secure Erase NIST 800-88 Clear + certificates | Batch 4 | pending |
| Modern Overview health score, realtime widgets, landing tab | Batch 5 + widgets | pending |
| Diagnostics profiles, GPU/peripherals, scan-history timeline | Batch R1 | pending |
| Alerts, audit chain, license, PDF subset, playbooks | Batch R2 | pending |
| Driver assistance, encrypted Wi-Fi export, cloud readiness (not deployed) | Batch R3 | pending |
| Utilities: screenshot/annotation, image compression, PDF subset | Utilities | pending |
| Detailed hover explanations across tabs EN/VN | Hover | pending |
| Run logs beside exe + startup isolation | Logs | pending |
| Toggle Catalog, real Windows ON/OFF state, one switch | Toggle Catalog | pending |
| Computer Health Report Section 11, app-language HTML | Health report | pending |
| License admin, License Commands copy-only, DPAPI key vault | License batches | pending |
| YARA status/action, rule-pack catalog/import/download safeguards | YARA batches | pending |
| Watermark hide toggle (cosmetic) | License copy batch | pending |
| Restore-point preflight diagnostics, confirmed enable/allocation/retry, new-sequence verification | Restore diagnostics | pending |
| 12 helpdesk playbooks (No Internet, Printer Offline, Outlook Profile, Teams Cache, Slow PC, Disk Full, Windows Update Stuck, Wi-Fi Captive Portal, Domain Trust, BSOD Evidence, Suspected Malware, New Employee Setup) + Driver error kept; read-only checks first, confirm + verified restore point before first change, evidence/report step | Reports/alerts/design/playbooks | pending |
| Owner working-UI design standard codified (docs/DESIGN_SYSTEM.md §11 + PROJECT_INSTRUCTIONS): tokens, 18/13/10/9 type, FluentButton/ToggleCard/SidebarNav/LayoutPanels/MoonToggle/Palette, geometry + screenshot gate | Reports/alerts/design/playbooks | pending |
| YARA async sidecar service (YaraMatch/YaraScanResult/ScanPathAsync), validate-before-spawn, -w -p 2 -a 20 default, UTF-8, baseline windows_baseline.yar | YARA best practice | pending |

## Changed

| Change | Source batch | Status |
|---|---|---|
| Published exe `AIO_Helpdesk_Tools_1.0.3.exe`, stamped CI ZIPs | Packaging/rename | pending |
| Light modern theme default, dark retained in Options | Failsafe | pending |
| General + Windows Features combined; standard toggle sizing/font | Combine/design | pending |
| Uninstall Software Windows-style columns | Rename | pending |
| Options separate, original-like standard layout | Options | pending |
| Startup merged into Apps & Startup | Font/merge | pending |
| Hardware merged Inventory \| Diagnostics | Hardware merge | pending |
| Network merged Toolbox \| Monitor \| Hosts | Network merge | pending |
| Dashboard & History + Restore & Undo merged as History & Recovery | History batch | pending |
| CIS Benchmark Win11 renamed CIS Benchmark with profiles | CIS profiles | pending |
| 27 distinct colored tab icons, then nav 26 after History merge | Icons/History | pending |
| Single-language UI, explanations in hover | License copy | pending |
| YARA Scan Targets section cards, segmented quick targets, accent only on primary Scan | YARA layout | pending |
| License Commands compact cards: one-line muted purpose, collapsible Details, short intro, grouped inputs, counted headers | License clean layout | pending |
| Report & Dispatch + Alerts & Audit merged as Reports, Alerts & Audit (subtabs Reports & Dispatch \| Alerts & Audit), nav 26 -> 25; sidebar groups audited, no orphans: REPORTING & CONFIG = merged + Cloud Readiness, UTILITIES & TOOLS = Utilities + Options last, new APPS & MAINTENANCE group | Reports/alerts/design/playbooks | pending |
| Owner UI redesign (MainForm, sidebar, toggle cards/catalog, FluentButton, LayoutPanels, MoonToggle, Palette) — owner-confirmed working 2026-12-19 17:45 +07; checkpoint backup `_backup_1.0.3_ui-redesigned-owner_2026-12-19/` local-only | Owner UI redesign | pending |
| README/Markdown GitHub presentation, backup keep-5 rule | Docs | local |

## Removed

| Change | Source batch | Status |
|---|---|---|
| Real-time System Dashboard UI (duplicate of Overview; shared helpers kept if Overview depends) | History batch | pending |
| Standalone Startup, Hardware Diagnostics, Network Monitor, Hosts, Dashboard, Restore, Report & Dispatch, Alerts & Audit tabs (merged, features preserved as subtabs) | Merge batches | pending |
| Bilingual side text beside controls | License copy | pending |
| P0–P3 enhancements (owner-ordered revert, not in 1.0.3) | Revert | local |

## Fixed

| Change | Source batch | Status |
|---|---|---|
| Startup manifest/UAC/mutex/silent failures | Startup | pending |
| Phantom TabPage blank Overview/Options, 8 init failures | Failsafe | pending |
| General/Options DPI double-scale font/layout clipping | Font | pending |
| Dashboard Network red X, RAM N/A | Dashboard | pending |
| YARA status never coloured, quick targets not scanning | YARA design | pending |
| License selection recursion crash | License | pending |
| License Commands rows invisible/clipped, inputs overflow | License rows | pending |
| License Commands Title+[Copy], selectable command, detailed Purpose/When/Result/Admin/Risk/Undo, Verified/Conditional badges; `/chngpid` replaced by `/dstatusall` | License copybtn | pending |
| Integrator Fonts preview clipped/huge blank; PanelUi geometry guard + anti-overlap rule | Fonts/layout | pending |
| CI compile/packaging errors logged with prevention | CI batches | pending |
| Restore Point generic failure; swallowed WMI state/result | Restore diagnostics | pending |
| YARA Scan Targets buttons messy/clipped by fixed 80px/104px rows; verdict status clipped | YARA layout | pending |

## Security

| Change | Source batch | Status |
|---|---|---|
| Undo/restore point, blind-tick warnings, destructive confirmations | Batch 1/CIS | pending |
| DPAPI dispatch/key vault, secret redaction, keys never logged/exported | Dispatch/License | pending |
| YARA bundled hash-verified engine, safe rule-pack staging/rollback | YARA | pending |
| YARA match never auto-deletes/quarantines; manual quarantine only | YARA best practice | pending |
| No fake features audit; cloud honestly not deployed | Full audit | pending |
| Overview protected rule: no Overview-affecting code without owner confirmation | History batch | local |

## Known partials

| Area | Limit |
|---|---|
| Release gate | Preview until CI + Windows smoke + owner confirmation |
| CIS | 19-control subset, not full benchmark; profile differences honest/not-counted |
| Secure Erase | Clear only |
| PDF | Dependency-free subset |
| GPU/sensors | Honest N/A where undocumented |
| Cloud | No server/fleet/RBAC/script push |
| License keys | OA3 full only; installed last-5; digital may have no full key |
| YARA packs | Only verified sources; otherwise import/catalog, no fake download |
| Languages | EN/VN full report; others English fallback |

## Pending proof

- CI green on pushed commit.
- Fresh stamped ZIP Windows smoke: nav 25, Reports, Alerts & Audit subtabs +
  deep links, sidebar groups (Reporting = merged + Cloud, Utilities + Options
  last, no orphan headers), playbooks read-only/confirm/evidence flow,
  History & Recovery, CIS profiles, YARA packs, Overview unchanged,
  General/Options, License Commands; EN/VN x light/dark x DPI 100/150/200
  screenshots, [Geometry] issues=0.
- Owner confirmation before 1.0.3 release and final changelog generation.
