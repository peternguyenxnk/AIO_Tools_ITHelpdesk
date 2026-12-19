# 📜 Changelog

<!-- toc:start -->
## 📑 Versions

- [[1.0.3] - Unreleased / Preview](#103---unreleased--preview-in-progress-since-2026-12-19--not-released)
- [[1.0.2]](#102---2025-12-18)
- [[1.0.1]](#101---2025-12-15)

<!-- toc:end -->

## [1.0.3] - Unreleased / Preview (in progress since 2026-12-19 — NOT released)

> v1.0.3 is a Preview development cycle only.
>
> It is **not released and not owner-confirmed** until GitHub Actions CI is green, the Windows 10/11 smoke test
> passes from the packaged ZIP, and the owner confirms the completed version.
>
> Last owner-confirmed baseline: `1.0.2` (local-only backup `_backup_v1.0.2_2026-12-19/` , never
> committed/pushed; `.gitignore` now covers `_backup_*/` ).

### Sidebar missing tabs after i18n fix (2026-12-19, pending CI + Windows smoke)

- **Backup:** same batch backup `_backup_Pre_1.0.3_readme-banner-logo_2026-12-19/` plus `nav-fix/` copies of `Optimizer/I18n.cs`, `Optimizer/Forms/MainForm.cs`, `Optimizer/Controls/SidebarNav.cs`, `Optimizer/Resources/i18n/CN.json`; local-only, never commit, nothing pruned.
- **Owner defect:** after the full-i18n build the sidebar showed only Overview, General, Network, Folder Activity, Hardware, Apps, Uninstall, Cleaner, File Handles, Registry, Integrator, Options, Startup, Hosts — most of the 25 workspaces missing and Startup/Hosts unmerged.
- **Root cause:** `Optimizer/I18n.cs` declared `static readonly Reverse = BuildReverse()` (line 61) BEFORE `static readonly Table` (line 157). C# static field initializers run in textual order, so `BuildReverse()` iterated a still-null `Table`, threw `NullReferenceException`, and the first touch of `I18n` raised `TypeInitializationException`. Every code-built panel constructor that calls `I18n.T/Pick` then failed inside `SafeInit` and its tab was never added; host merges depending on those panels never ran, leaving only designer tabs. Sidebar classification/language filtering was not the cause — `SidebarNav` mirrors `tabCollection.Controls` and all 25 tabs are classified in `ModuleForTab`.
- **Fix:** `Reverse` is now lazily built on first use (after `Table` exists) with a null guard in `BuildReverse()`; `SidebarNav.ModuleGroupLabel` paint path is guarded with an English fallback so localization can never blank the sidebar; new `VerifyNavigationComplete()` logs `navigation complete: N workspaces` or names every missing tab in `app.log` (advancedTab expected only in UNSAFE_MODE). `CN.json` literal newlines inside strings escaped (83) so it parses as strict JSON (683 keys, 0 empty). Overview untouched.
- **Verification:** Roslyn net48 `/warn:4 /warnaserror` 191 csproj files exit 0; nav order/classification audited 25/25 (Overview first, Options last; groups OVERVIEW / SYSTEM & HARDENING / SECURITY & AUDIT / NETWORK & HARDWARE / APPS & MAINTENANCE / REPORTING & CONFIG / UTILITIES & TOOLS); EN/VN/CN tab titles present. Windows/CI not yet proven — smoke: sidebar shows all 25 (24 without UNSAFE Advanced), Startup inside Apps & Startup, Hosts inside Network, log `navigation complete`, EN/VN/CN group headers.
- **Commit:** included in `Preview_1.0.3_Readme banner logo redesign` batch.

### README banner/logo redesign (2026-12-19, pending GitHub render check)

- **Backup:** `_backup_Pre_1.0.3_readme-banner-logo_2026-12-19/` local-only, verified README/banner/docs/version files; never commit; nothing pruned.
- **Owner defect:** GitHub presentation was poor and the root banner still showed the old upstream **OPTIMIZER** branding after the project rename; README still described 27 tabs and accumulated batch history.
- **Fix:** new programmatic AIO Tools IT Helpdesk banner/logo in `docs/assets/` (`banner.png`/`banner.svg`, `logo.png`/`logo.svg`); README rewritten concise and current — 25 workspaces, Highlights, Install, Safety, Reports/YARA/Automation, Build/Packaging, Known Limitations, Roadmap, Documentation, Vietnamese summary and contact footer. Old Optimizer branding remains only in upstream attribution and deliberate internal-identifier notes. No current-UI screenshot is claimed; historical `images/` are explicitly not presented as current.
- **Governance preserved:** commit naming, backup keep-5, Overview protection, version-diff maintenance and GitHub release-changelog format moved verbatim to `docs/PROJECT_GOVERNANCE.md` and linked from README; no rule deleted. Overview/code untouched.
- **Verification:** local Markdown links/images checked against repository paths; stale 27-tab/Dashboard/CIS-Win11 presentation removed. GitHub render still requires owner check after push.
- **Commit:** `Preview_1.0.3_Readme banner logo redesign`.

### Full i18n EN / VN / Chinese (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_full-i18n_2026-12-19/` local-only, verified (34 visible top entries + `.gitignore`/`.github`, `version.txt` 1.0.3, no `01_OriginalSourceCode`/`02_ProjectDocuments`/`00_Project_MGMT`/`config.js`/existing backups/`.git`); never commit; nothing pruned.
- **Owner defect:** app language Vietnamese but Restore & Undo / Global Restore Defaults / buttons / descriptions showed English.
- **Root causes:** (1) code-built panels chose text once at construction via inline `L(en, vn)` and had no language-refresh, while `MainForm.Translate()` only walks legacy controls by JSON key name — switching language (or constructing before the final language applied) left panels in the old language; (2) `L(en, vn)` returned English for every non-VN language, so Chinese users got mixed CN/EN; (3) many panels/sections were hardcoded English only (Devices/Drivers, Hardware, Network, PDF, Screenshot, Image Compression, Asset Schedule, Execution Control, Application Config, Diagnostics, later YARA sections, much of Secure Erase); (4) the 81 newest JSON keys existed only in EN/VN, so the other 26 language files were missing them.
- **Fix:** new central `Optimizer/I18n.cs` (999-entry EN -> VN/Simplified-Chinese table: 448 existing `L`/hover pairs + 517 hardcoded labels/buttons/tabs/subtabs/columns/combo items/dialogs/status + panel headers/sidebar groups). Panel `L(en, vn)` helpers now delegate to `I18n.Pick` (VN -> VN, CN -> Chinese, otherwise EN); hardcoded literals wrapped in `I18n.T(...)`; `MainForm.Translate()` ends with `I18n.Apply(this)` re-localizing already-built controls by reverse lookup (Overview subtree, ToggleCard, text inputs, combo items and list/tree data rows never touched; buttons grow to measured width, never shrink, so longer VN/CN captions do not clip). Sidebar group headers and feature-hover lookup route through the same table. Single app language only, no EN+VN side text. Overview panel code untouched.
- **Language parity:** the 81 missing keys translated into all 26 other language files. All 28 files now cover all 681 EN keys (0 missing everywhere; small pre-existing extra keys kept: CN +2, NL +7, ID +5, UA +3, RO/JA/KO/KU/UR +1). Priority EN (default) / VN / CN full UI; TW and the other 24 languages use translated JSON for legacy controls and documented English fallback for code-built panel strings — switching to them resets panel text to English instead of leaving VN/CN behind.
- **Known fallback:** detailed hover paragraphs (FeatureDescriptions ~197 entries EN/VN; TweakDescriptions EN/VN/DE/FR/ES/PT/IT/NL/ID) fall back to English/short translated tips in CN and other languages; dynamic concatenated status fragments and log/report-body text are not exact-match translated (HTML report stays EN/VN full, others English fallback); Overview CN text unchanged under the owner-protection rule.
- **Verification:** Roslyn net48 `/warn:4 /warnaserror` 191 csproj files exit 0; JSON parity script 28/28 files, 0 missing keys vs EN 681; hardcoded-string audit: 517 unique hardcoded + 448 pairs before, only brand/acronym identity strings (MS Teams/Discord/Telegram/ARP/DNS/Wi-Fi) remain unwrapped in audited categories; nav order 25; `OverviewPanel.cs` unchanged. Windows/CI not yet proven.
- **Commit:** `Preview_1.0.3_Full i18n EN VN Chinese languages`.

### YARA baseline rule syntax fix (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_yara-baseline-syntax_2026-12-19/` local-only, verified (34 visible top entries + `.gitignore`/`.github`, no `01_OriginalSourceCode`/`02_ProjectDocuments`/`00_Project_MGMT`/`config.js`/existing backups/`.git`); never commit; nothing pruned.
- **Owner defect:** YARA 4.5.5 scan Incomplete — `rules/windows_baseline.yar` line 51, `Baseline_PE_RWX_Section`: `syntax error, unexpected ==, expecting '}'`.
- **Root cause:** C-style grouping `(pe.sections[i].characteristics & 0xE0000000) == 0xE0000000` is not YARA grammar — a parenthesised `(expr & mask)` is a boolean primary, so `==` after it cannot parse. It shipped because packaging probe-compiled only `helpdesk_template.yar` and the baseline was never engine-validated.
- **Fix:** documented PE-module flags inside the loop body — `for any i in (0..pe.number_of_sections - 1) : ( pe.sections[i].characteristics & pe.SECTION_MEM_READ != 0 and ... & pe.SECTION_MEM_WRITE != 0 and ... & pe.SECTION_MEM_EXECUTE != 0 )`, same RWX intent. All 5 baseline rules audited (`import "pe"`, meta, every string referenced, MZ magic + filesize caps, `pe.imports` injection trio, encoded-PowerShell/LOLBin combos): only line 51 was invalid; low-false-positive intent unchanged. Overview and all C# untouched.
- **Static guard:** `scripts/package-release.ps1` now requires `rules/windows_baseline.yar` in the package and compile-probes every packaged `rules/*.yar`/`*.yara` with the bundled engine (syntax error fails CI packaging, no ZIP); `.github/workflows/build.yml` ZIP smoke requires `rules/windows_baseline.yar`. Guard documented in `docs/YARA_BEST_PRACTICE.md` + `PROJECT_INSTRUCTIONS.md` Build Issues Log.
- **Verification:** local libyara (yara-python 4.5.4; no 4.5.5 binary locally) reproduced the exact line-51 error on the old file, compiles the fixed baseline + template, synthetic RWX-section PE matches `Baseline_PE_RWX_Section`, RX-only PE and clean text match nothing, LOLBin/encoded-PowerShell samples match their rules. Roslyn/i18n/nav re-verified (see checkpoint). Windows/CI not yet proven — smoke: Validate loads baseline+template with no syntax error, Temp scan completes (not Incomplete), clean = green, harmless match = red.
- **Commit:** `Preview_1.0.3_Fix YARA baseline rule syntax`.

### YARA scan card controls clipped fix (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_yara-scan-card-controls_2026-12-19/` local-only, verified (34 visible top entries + `.gitignore`/`.github`, `version.txt` 1.0.3, 491 items scanned, no `01_OriginalSourceCode`/`02_ProjectDocuments`/`00_Project_MGMT`/`config.js`/existing backups/`.git`); never commit; nothing pruned.
- **Owner defect:** YARA Scanner > Scan Targets cards `1 · Target path` and `2 · Scan options` showed headings/descriptions but every control inside was missing/clipped; `3 · Running processes` table was visible.
- **Root cause:** section cards and their content containers (`PanelUi.Toolbar()` flow bars, path/status grids, header) were `Dock=Fill` inside AutoSize `TableLayoutPanel` rows. A Dock=Fill child reports ~zero preferred height to an AutoSize row, so cards 1/2 were allocated only title+description+padding and their controls clipped inside; card 3 survived only because its root row is Percent. Same defect class as License Commands rows invisible.
- **Fix (`Optimizer/Controls/YaraScannerPanel.cs` only; YARA logic/verdict/packs/quarantine, nav 25 and Overview untouched):** cards, header, flow bars and status grid are anchored AutoSize (`Dock=None`, GrowAndShrink); `MeasureScanLayout()` allocates explicit measured `MinimumSize` per content row (simulated flow-wrap height at the real card width, grid row, log height) and per card (padding + title + wrapped description + rows + margins), re-measured on resize and on verdict-text change, scrollbar width reserved. Path row is now a wrapping flow row (textbox sized to the wide-card remainder, Browse buttons wrap below at narrow width/DPI). Root scrolls vertically only (`AutoScrollMinSize` = measured total, horizontal scroll disabled) so short windows scroll instead of clipping the process card. Design standard kept: padding 20/16, 18/13/10/9 type, muted descriptions, accent only on primary Scan.
- **Geometry log:** `Yara.ScanTargets` line now reports all 15 named card controls (target path, Browse Folder/File, Downloads/Temp/Startup/Refresh Processes, recursive, timeout, skip-MB, Scan Selected Target, Cancel, status/verdict, log, process list) with visible bounds plus `visible=`/`clipped=` counts.
- **Verification:** Roslyn net48 `/warn:4 /warnaserror` 190 csproj files exit 0; i18n EN/VN 681/681 exact keys; nav 25 classified 25/25; banned-pattern audit: no Dock=Fill content container remains in Scan Targets AutoSize rows (only root in its TabPage and process card in its Percent row); only `YaraScannerPanel.cs` changed under `Optimizer/` vs previous staging, Overview untouched. Windows/CI not yet proven — smoke: cards 1/2 all controls visible, EN/VN x light/dark x DPI 100/150/200 narrow+wide screenshots, `[Geometry]` issues=0, `cardControls=15 visible=15 clipped=0`.
- **Commit:** `Preview_1.0.3_Fix YARA scan card controls clipped`.

### Single-language descriptions cleanup (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_single-language-descriptions_2026-12-19/` local-only, verified (34 visible top entries + `.gitignore`/`.github`, `version.txt` 1.0.3, 491 items scanned, no `01_OriginalSourceCode`/`02_ProjectDocuments`/`00_Project_MGMT`/`config.js`/existing backups/`.git`); never commit; nothing pruned.
- **Owner defect:** EN app still showed Vietnamese in descriptions — CIS detail printed EN+VN meaning/risk/profile side by side, and Restore & Undo history showed stored VN tweak/category names recorded while the app was in VN.
- **CIS single language:** meaning, blind-tick risk, scoring profile/applicability, category, risk level, impact note, control title, expected value, table/hover/inspector and apply/restore/bulk/restore-all dialogs now show the app language only (EN app = EN, VN app = VN; bilingual hover removed). VN title/impact added for all 19 controls; canonical catalog data (RiskLevel/Level/Category/Title/ImpactComment) unchanged, display localized via `CisBenchmarkHelper.*Text(c, vn)` / `CisCheckDetail.Meaning(vn)`/`BreakRisk(vn)`. HTML report CIS title/category/risk/impact/expected follow the report language; fixed report risk comparison that compared canonical `RiskLevel` against a translated string.
- **Undo History re-localization:** stored records/data are never rewritten. Display re-localizes by stable id (`TweakUndoHelper.DisplayName/DisplayCategory/DisplayDetail/DisplayKind/DisplayStatus`): `catalog:` ids via ToggleCatalog EN/VN names, legacy card ids via i18n EN/VN keys, categories via EN/VN tab-name pairs (incl. Global Restore bundle suffix), tweak-change detail regenerated from recorded before/after states, names embedded in audit detail replaced longest-first. Unknown ids fall back to stored text. Undo/Global Restore dialogs and result lines in MainForm use the localized name; Restore & Undo panel labels/buttons/headers/status are app-language only. Restore-point helper diagnostic evidence text stays as returned (technical evidence, not a description).
- **Audit:** app-wide search for bilingual side text (`Bilingual`, `EN + VN`, `(EN)`/`(VN)` description pairs) — remaining hits are comments/docs/report-language rules only; Browser guidance, FeatureDescriptions/TweakDescriptions hovers, Toggle Catalog and License descriptions already select one language. Overview untouched; no logic/behaviour change (probe/apply/restore/undo paths unchanged, string/display only).
- **Geometry:** CIS inspector keeps its scrollable detail box (single-language text is shorter, no clipping); buttons are measured (`PanelUi.MeasuredButtonSize`) so longer VN labels grow instead of clipping; design standard §11 followed.
- **Verification:** Roslyn net48 `/warn:4 /warnaserror` 190 csproj files exit 0; i18n EN/VN 681/681 exact keys; nav order 25, all 25 classified in `ModuleForTab`, no orphans; Overview untouched. Windows/CI not yet proven — smoke: EN app CIS detail/hover/apply/undo shows no VN, VN app shows no EN side text, Undo History recorded in VN displays EN names/categories in EN app (and reverse), EN/VN x light/dark x DPI 100/150/200 screenshots, `[Geometry]` issues=0.
- **Commit:** `Preview_1.0.3_Single language descriptions cleanup`.

### Reports, Alerts & Audit merge + design standard + playbooks (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_reports-alerts-design-playbooks_2026-12-19/` local-only, verified (34 visible top entries + `.gitignore`/`.github`, `version.txt` 1.0.3, 490 items scanned, no `01_OriginalSourceCode`/`02_ProjectDocuments`/`00_Project_MGMT`/`config.js`/existing backups/`.git`); never commit; nothing pruned.
- **Design standard:** owner working UI (confirmed 17:45 +07) codified project-wide in `docs/DESIGN_SYSTEM.md` §11 + `PROJECT_INSTRUCTIONS.md`: Palette tokens/module accents, 18/13/10/9 pinned type, FluentButton (one Primary), ToggleCard/MoonToggle (one switch + ON/OFF, real Windows state), SidebarNav/LayoutPanels metrics, honest status, `PanelUi.AuditGeometry` + EN/VN x light/dark x DPI 100/150/200 screenshot gate before any fixed claim. Overview untouched.
- **Merge:** Report & Dispatch + Alerts & Audit -> **Reports, Alerts & Audit**, nav 26 -> 25, subtabs **Reports & Dispatch | Alerts & Audit** (host wrapper `MainForm.ReportsAlerts.cs`, same pattern as History & Recovery; both panels reparented/moved unchanged, background alert timer unaffected, no disable gate existed). Deep links preserved: Tools menu Reports & Dispatch / Alerts & Audit, playbook `reports`/`alerts` targets, balloon text. Fail-safe: a failed panel init leaves both tabs standalone.
- **Sidebar groups audited, no orphans:** OVERVIEW | SYSTEM & HARDENING | SECURITY & AUDIT | NETWORK & HARDWARE | APPS & MAINTENANCE (new `ModuleKind.Maintenance`, teal; Apps/Apps & Startup/Cleaner/File Handles/Registry/Integrator/Software & License/Playbooks) | **REPORTING & CONFIG = Reports, Alerts & Audit + Cloud Readiness** | **UTILITIES & TOOLS = Utilities + Options last**. Every nav tab classified explicitly in `ModuleForTab`; unknown pages fall back to the last group, never Overview.
- **Playbooks:** 12 requested helpdesk playbooks — No Internet, Printer Offline, Outlook Profile, Teams Cache, Slow PC, Disk Full, Windows Update Stuck, Wi-Fi Captive Portal, Domain Trust, BSOD Evidence, Suspected Malware, New Employee Setup (existing No Internet/Slow PC/Disk Full/Update retitled+expanded, 8 new, Driver error kept = 13). Steps classified READ-ONLY / CHANGE (confirm) / EVIDENCE: read-only checks first, explicit confirmation + verified restore point before the first change step (evidence-only playbooks demand none), one change at a time, per-step undo, evidence/report final step + Evidence / Report button to Reports & Dispatch. No fake actions: playbooks guide/link only, credentials always entered by the user/admin, nothing auto-deleted/quarantined.
- **Verification:** Roslyn net48 `/warn:4 /warnaserror` 190 csproj files exit 0; i18n EN/VN 681/681 exact keys (+3 merged-host keys); nav order 25, all 25 classified, no orphans; playbook catalog 13 with 13 evidence steps; geometry audit wired (`Playbooks` AuditGeometry on resize, toolbar AutoSize wrap). Windows/CI not yet proven — smoke: nav 25 + group headers, merged subtabs + menu/playbook deep links, alert timer/balloon, playbook read-only/confirm/evidence flow, EN/VN x light/dark x DPI 100/150/200 screenshots, `[Geometry]` issues=0, Overview unchanged.
- **Commit:** `Preview_1.0.3_Reports Alerts Audit design playbooks`.

### Owner UI redesign (2026-12-19 17:45 +07, owner-confirmed working; 1.0.3 still Preview)

- Owner redesigned the UI themselves after handoff backup `_backup_Pre_1.0.3_ui-redesign-handoff_2026-12-19/` and confirmed it works well. Checkpoint backup `_backup_1.0.3_ui-redesigned-owner_2026-12-19/` local-only, verified exclusions, never commit; nothing pruned.
- Changed UI files: `MainForm.cs`, `ToggleCatalogPanel.cs`, `FluentButton.cs`, `ToggleCard.cs`, `SidebarNav.cs`, `LayoutPanels.cs`, `MoonToggle.cs`, `Palette.cs`. No code/Overview edits in this checkpoint; CI + Windows smoke + owner version confirmation still pending for 1.0.3 release.

### YARA best-practice sidecar + License Commands clean layout (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_yara-bestpractice-license-clean_2026-12-19/` local-only, verified (11 top entries, `version.txt` 1.0.3, exclusions checked), never commit; nothing pruned (keep-5, no owner prune list).
- **YARA comparison/combine (`docs/YARA_BEST_PRACTICE.md`):** async service models `YaraMatch`/`YaraScanResult`/`YaraScanOptions` + `ScanPathAsync`/`ScanTargetsAsync` (CancellationToken, hard timeout, bounded clean kill); flags `-w -N -p 2 -z`, `-r` recursive directory, `-a 20` single-path default (multi-target keeps operator timeout, min 20, because `-a` aborts the whole directory scan); UTF-8 stdout/stderr; paths-with-spaces parsing kept; engine/rules/target validated before spawn; match never auto-deletes/quarantines. Forge packs, manual quarantine, grey/amber/green/red verdict, scheduled scan and Scan Targets layout preserved.
- **Baseline rules:** `rules/windows_baseline.yar` — 5 low-false-positive rules (PE injection imports, PE RWX section, PE/script encoded PowerShell, LOLBin download combos), `uint16(0) == 0x5A4D` + filesize caps + meta; csproj copies baseline + template to output `rules\` (`PreserveNewest`). Smoke checklist: missing engine / clean folder / harmless match / cancel / timeout.
- **License Commands clean layout:** short intro (detail in hover), grouped "Command values" inputs, section headers with counts, compact cards — title + [Copy] + [Details] + Verified/Conditional + risk badges, one-line muted purpose, selectable read-only command, full Purpose/When/Result/Admin/Risk/Undo collapsible (hidden by default) and on hover. No all-red body text. 24 commands, ProductKey/KMSHost/Port/Last5 substitution, copy-only and invalid-disables-Copy preserved; `PanelUi.AuditGeometry` `License.Commands` logged.
- **Verification:** Roslyn net48 `/warn:4 /warnaserror` 189 files exit 0; i18n EN/VN 678/678 exact keys; nav 26 unchanged; Overview untouched. Windows/CI not yet proven.

### YARA Scan Targets layout (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_yara-scan-targets_2026-12-19/` local-only, verified exclusions (no `01_OriginalSourceCode`, no `config.js`), never commit; nothing pruned.
- **Root cause:** Scan Targets root allocated fixed 80px to the target area and fixed 104px to log/status while wrapping toolbars/verdict text needed more height at DPI, so buttons wrapped under the next row and status clipped; options, Scan and Cancel were crammed in one bar and quick targets were unequal subtle buttons.
- **Fix (layout/highlight only; scan logic/handlers unchanged, Overview untouched):** measured AutoSize section cards — 1 Target path (path + Browse Folder/File, segmented equal-width Downloads/Temp/Startup folders/Refresh Processes), 2 Scan options (recursive/timeout/skip grouped label+input, primary Scan Selected Target + Cancel, Status & verdict row + log), 3 Running processes filling remaining height. Padding 20, title 18 / section 13 / label+button 10 / description 9 muted, accent only on primary Scan, responsive wrap, single-language EN/VN labels with hover explanations, `PanelUi.AuditGeometry` log (`Yara.ScanTargets`, issues count) on resize. Downloads/Temp hover catalog corrected: they scan immediately.
- **Verification:** Roslyn net48 `/warn:4 /warnaserror` 189 files exit 0; i18n EN/VN 675/675 exact keys (recounted; no i18n files changed); nav 26. Windows/CI not yet proven — screenshot-gate EN/VN × light/dark × DPI 100/150/200, check `[Geometry]`/yara geometry log issues=0.

### Restore point creation diagnostics (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_restore-point-diagnostics_2026-12-19/` local-only, verified exclusions, never commit; nothing pruned.
- **Root cause:** creation used WMI `SystemRestore.CreateRestorePoint` but swallowed the real state/result behind a generic System Protection message; no preflight for admin, protection/shadow storage, Group Policy `DisableSR`/`DisableConfig`, VSS/swprv services, free space, or `SystemRestorePointCreationFrequency`.
- **Fix:** new `RestorePointHelper` preflight reads real admin/protection/policy/service/disk/shadow-storage/latest-point state; detailed Win32 return-code/HRESULT reason + next step; creation verified only by a sequence number absent before the call (24-hour skip reported honestly). Restore & Undo tab gains diagnostics, Enable System Protection with confirmation + 5/10/15/20% allocation (increase only, never disable/shrink), retry after enable, and Open System Protection Settings. CIS/Playbook paths reuse the same helper.
- **Verification:** Roslyn net48 `/warn:4 /warnaserror` 189 files exit 0; i18n 678/678; nav 26; Overview untouched. Windows/CI not yet proven.

### License copy button + Fonts preview + layout guard (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_license-copybtn-fonts-layout_2026-12-19/` local-only, verified exclusions, never commit.
- **License Commands:** row-click / "Click to copy" removed. Each command: Title + [Copy] button beside it, Verified/Conditional + risk badges, detailed Purpose/When/Result/Admin/Risk/Undo in app language, selectable read-only command below with live ProductKey/KMSHost/Port/Last5 substitution; invalid/missing input or missing ospp/slmgr disables Copy with reason. Copy-only, key cleared after copy, log ID only.
- **Command verification (Microsoft docs):** 24 rows kept — 8 Verified, 16 Conditional, 0 Deprecated shipped. Office ospp is volume-LTSC only (not Microsoft 365); `/chngpid` absent from current Microsoft ospp table, removed and replaced by documented `/dstatusall`.
- **Integrator Fonts preview:** root cause absolute bounds + fixed 16pt + assumed caption height clipped sample and left huge blank. Now measured AutoSize wrap, bounded font stepping, caption/sample/footer measured, contrast primary, scroll only if needed.
- **Anti-overlap guard:** `PanelUi.AuditGeometry/AssertGeometry/PreferredTextHeight` log-only geometry checks; DESIGN_SYSTEM §10 prevention rules. Overview untouched.
- **Verification:** Roslyn net48 `/warn:4 /warnaserror` 188 files exit 0; i18n 678/678; nav 26. Windows/CI not yet proven.

### License Commands invisible rows fix (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_license-commands-rows_2026-12-19/` local-only, never commit.
- **Root cause:** command row panels used `Dock=Fill` inside AutoSize table rows, collapsing to zero height; heading visible, rows invisible (build `b20261219.0924.52`). Inputs/intro overflowed right.
- **Fix:** explicit 64px command cards, 34px section headers, padding 20, responsive input labels, wrapped muted intro, name/description/command/risk/Click-to-copy visible, vertical scroll only. Copy-only preserved; Overview untouched.
- **Catalog audit:** 24 rows — Windows 13, PowerShell 3, Office 8; Check 9, Manage 10, KMS 5; first `win-dli`, last `office-remhst`; substitution tokens and detected ospp path verified in code; catalog/geometry/visible-row logging added.
- **Verification:** Roslyn net48 `/warn:4 /warnaserror` 188 files exit 0; i18n 678/678; nav 26. Windows/CI not yet proven.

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

### License copy commands + watermark toggle + single-language UI (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_license-copy-watermark_2026-12-19/` local-only
  (Optimizer + `version.txt` 1.0.3 + README/CHANGELOG/CHECKPOINT/
  PROJECT_INSTRUCTIONS; 6 entries, sizes verified — no
  `01_OriginalSourceCode`/`02_ProjectDocuments`/`00_Project_MGMT`/`config.js`/
  other backups; never commit). Keep-5 note: nothing pruned.
- **License Commands copy-only (supersedes copy+run):** left-click copies the
  exact command and **never auto-runs** it — the elevated PowerShell launch
  (`RunInElevatedPowerShell`, `-EncodedCommand`, `-NoExit`) is removed. Owner
  pastes into their own elevated CMD/PowerShell. Toast (teaching tip) + status
  line confirm the copy. Curated grouped **Check/Manage/KMS** (24 rows):
  Windows CMD `slmgr.vbs` /dli /dlv /xpr (Check), /ipk /ato /upk /cpky /rearm
  /rilc (Manage), /skms /ckms (KMS), plus `winver`, `slui 3`; PowerShell Check
  CIM OA3 (`SoftwareLicensingService.OA3xOriginalProductKey`),
  `SoftwareLicensingProduct` partial key, `Get-ComputerInfo`; Office CMD
  `ospp.vbs` detected-path /dstatus (Check), /inpkey /act /unpkey /chngpid
  legacy (Manage), /sethst /setprt /remhst (KMS), honest ospp not-found (no
  fake command copied). Commands are CMD form
  `cscript //nologo "<full script path>" /option`. Top fields Product key /
  KMS host / Port / Office last 5 substitute into the copied command after
  validation; missing/invalid **blocks** the copy (status + focus, no
  placeholder reaches the clipboard). No prompt dialog. Risk badge kept;
  hover is What/Click/Don't/Caution in the app language only. Key field clears
  after a key command is copied; keys never logged (log records command id).
- **Desktop watermark hide toggle:** General catalog gains
  `desktop_watermark_hide` (Explorer category). ON = hide
  (`HKCU\Control Panel\Desktop` `PaintDesktopVersion` DWORD = 0), OFF = show
  (= 1), absent reads ON/hidden (Windows default). Semantics verified in code
  comments (1 = paint edition/build, 0/absent = not painted; Insider/
  evaluation watermarks may be forced by Windows). State read from the real
  registry on every refresh, change recorded for Restore & Undo, Explorer
  restart **prompted, never forced**. Honest cosmetic-only wording: does not
  activate Windows, may not remove the "Activate Windows" notice.
- **Single-language UI:** bilingual EN+VN side text removed app-wide from
  labels/descriptions/hovers/status/detail (License, Overview, Restore &
  Undo, Browser/Account, Alerts & Audit, Playbooks, Secure Erase incl.
  recommendation + class list, Cloud, Utilities, alert details, obsolete-card
  note): app language only (VN app -> VN, otherwise EN fallback), explanations
  in hover. Docs/report bilingual exceptions unchanged. i18n keys preserved;
  `licenseCommandsHint` updated to copy-only, new `licenseCopied`,
  `licenseCopyBlocked`, `desktopWatermarkHide`,
  `desktopWatermarkHideCaution` EN/VN.
- **Files:** `Optimizer/LicenseAdminHelper.cs`, `Optimizer/Controls/SoftwareLicensePanel.cs`, `Optimizer/ToggleCatalog.cs`, `Optimizer/ToggleStateReader.cs`, `Optimizer/Controls/OverviewPanel.cs`, `Optimizer/Controls/RestoreUndoPanel.cs`, `Optimizer/Controls/BrowserAccountSecurityPanel.cs`, `Optimizer/Controls/NotificationAuditPanel.cs`, `Optimizer/Controls/PlaybooksPanel.cs`, `Optimizer/Controls/SecureErasePanel.cs`, `Optimizer/Controls/CloudReadinessPanel.cs`, `Optimizer/Controls/UtilitiesPanel.cs`, `Optimizer/AlertCenterHelper.cs`, `Optimizer/SecureEraseHelper.cs`, `Optimizer/Forms/MainForm.cs`, `Optimizer/Resources/i18n/EN.json`, `Optimizer/Resources/i18n/VN.json`, README/CHANGELOG/CHECKPOINT/PROJECT_INSTRUCTIONS.
- **Verification:** Roslyn net48 `/warn:4 /warnaserror` 187 csproj files exit
  0; i18n 675/675 EN/VN parity; nav order count 27; hover-duplicate scan
  clean; catalog option audit (all requested options present, no
  `RunInElevatedPowerShell`/`EncodedCommand`/`-NoExit` in License files).
  NOT Windows-proven.
- **Commit:** `Preview_1.0.3_License copy commands watermark toggle`.

### License command subtab + PowerShell (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_license-commands_2026-12-19/` local-only (Optimizer +
  `version.txt` 1.0.3 + README/CHANGELOG/CHECKPOINT/PROJECT_INSTRUCTIONS; 6 entries,
  exclusions verified — no `01_OriginalSourceCode`/`02_ProjectDocuments`/`00_Project_MGMT`/
  `config.js`/other backups/`.git`/`bin`/`obj`; never commit). Keep-5 note: nothing pruned.
- **Diagnosis (owner screenshot):** admin buttons ran `cscript` hidden
  (`CreateNoWindow`, redirected output into a small detail box) and the 4 inputs had no
  visible labels (placeholder only in tooltip/AccessibleName, key box masked, fixed-height
  flow row) — commands seemed not to work and inputs were unidentifiable.
- **License Commands subtab:** Software & License gains `3 · License Commands / Lệnh bản
  quyền` (main nav stays 27), grouped Windows `slmgr.vbs`
  (/dli /dlv /xpr /ipk /ato /upk /cpky /rearm /skms /ckms) and Office `ospp.vbs`
  (/dstatus /inpkey /unpkey /act /sethst /remhst). Each row: name + description EN/VN,
  exact monospace command (`& '<System32>\cscript.exe' //nologo '<script>' /option`),
  risk badge LOW/REVIEW/HIGH-ATTENTION, hover EN/VN.
- **Click = copy + run:** left-click copies the exact command and runs it in a visible
  elevated PowerShell `-NoExit` window; script passed as `-EncodedCommand`
  (Base64 UTF-16LE), validated substitutions only (5x5 key `XXXXX-…`, KMS host/port,
  Office last-5), placeholders replaced only after validation, destructive/input
  commands prompt + confirm (default No) before copy/run. UAC decline is reported
  honestly (command stays on clipboard). KMS only owner-typed organization host; no
  public KMS/piracy aids.
- **ospp.vbs:** documented paths checked (root\Office16, Office16, root\Office15,
  Office15, Office14 in both Program Files roots); not-found is shown honestly with the
  checked paths and no fake command is copied/run. Re-check button rebuilds rows.
- **Full key + vault:** EN/VN explanation — OA3 full when present, installed
  Windows/Office partial last-5 only, digital license may have no full key, no
  `DigitalProductId` decoding. Optional owner-entered key vault, DPAPI CurrentUser
  (`%APPDATA%\AIO_Tools_ITHelpdesk\license-key-vault.dpapi`), masked list, explicit
  show/copy, delete with confirm, never logged/exported/reported.
- **Inputs/layout:** every input has a visible EN/VN label; standard 18/13/10/9 type,
  auto-height wrapping rows, no clipping, light/dark row/badge theming.
- **Verification:** Roslyn net48 `/warn:4 /warnaserror` 187 files exit 0; i18n
  671/671 EN/VN; nav 27. NOT Windows-proven.
- **Commit:** `Preview_1.0.3_License command subtab PowerShell`.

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

### Network + Network Monitor + Hosts merged into one Network tab (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_network-merge_2026-12-19/` local-only (Optimizer +
  `version.txt` 1.0.3 + README/CHANGELOG/CHECKPOINT/PROJECT_INSTRUCTIONS; 6 entries,
  exclusions verified — no `01_OriginalSourceCode`/`docs`/owner docs/`config.js`/other
  backups/`.git`/`bin`/`obj`; `.gitignore` covers `_backup_*/`; never commit).
  Keep-5 note: no backup was pruned in this batch (pruning needs a verified replacement
  plus an owner-confirmed list).
- **Merge:** standalone Network Monitor and Hosts tabs removed (nav 29 -> 27); **Network**
  host (`pingerTab`, Pulse glyph, Monitoring) with subtabs **Toolbox | Monitor | Hosts**
  (EN/VN: Toolbox/Hộp công cụ, Monitor/Giám sát, Hosts/Hosts). Toolbox is the existing
  `netTools` (DNS switcher | Pinger | Tools) reparented unchanged — Tools keeps Overview,
  Traceroute, DNS Lookup, Port Checker, Quick Fix, Public IP, Speed Test, Wake-on-LAN and
  Scan History; Monitor is the former `networkMonitorTab` page moved into the host unchanged
  (Adapters + throughput chart, Connections, Listening Ports, Process Sockets, ARP, DNS
  Cache, Wi-Fi Analyzer, LAN Scanner, live 2 s auto-refresh/filter/actions, scan-history
  recording); Hosts is the designer `hostsEditorTab` page moved in unchanged (entries,
  add/remove/block, search, lock/read-only, backup-before-overwrite, restore default).
  Host-wrapper only (`Forms/MainForm.Network.cs`, same pattern as Hardware / Apps &
  Startup) — no panel rewrite. The inner Tools page was relabelled from "Toolbox" to
  "Tools/Công cụ" so it is not confused with the outer Toolbox subtab.
- **Gates/links:** `DisablePinger` removes only the Toolbox subtab (+ tray Network item);
  `DisableHostsEditor` removes only the Hosts subtab (+ tray Hosts item); Monitor has no
  disable gate and stays reachable; host removed only when empty. Failsafe: if any of the
  three pages/panels failed to initialise, nothing is moved and all three tabs stay
  standalone (logged). Menu Tools (Network Toolbox / Network Monitor / Hosts Editor), tray
  Network/Hosts, Overview Network widget, playbook network steps (Monitor for diagnostics,
  Toolbox for Quick Fix) and the Toolbox LAN Scanner/Wi-Fi/Connections buttons open the
  correct subtab (Monitor buttons also select their section via
  `NetworkMonitorPanel.ShowSection`). Hover/playbook wording updated to
  "Network > Toolbox/Monitor/Hosts".
- **i18n:** EN/VN keys `networkToolboxSubTab`/`networkMonitorSubTab`/`hostsEditorSubTab`
  added (665/665, equal); Translate skips the moved-page keys and
  `RefreshNetworkLanguage` owns host + subtab titles (other languages: key when present,
  else English).
- **Files:** new `Optimizer/Forms/MainForm.Network.cs`; `Optimizer/Forms/MainForm.cs`,
  `Optimizer/Forms/MainForm.ModernTabs.cs`, `Optimizer/Optimizer.csproj`,
  `Optimizer/Controls/NetworkMonitorPanel.cs`, `Optimizer/Controls/NetworkToolsPanel.cs`,
  `Optimizer/Controls/OverviewPanel.cs`, `Optimizer/FeatureDescriptions.cs`,
  `Optimizer/PlaybookHelper.cs`, `Optimizer/Resources/i18n/EN.json`,
  `Optimizer/Resources/i18n/VN.json`, README, CHANGELOG, CHECKPOINT,
  PROJECT_INSTRUCTIONS.
- **Verification:** nav order array 27 (no `networkMonitorTab`/`hostsEditorTab`), sidebar
  glyphs 27, i18n EN/VN 665/665, Roslyn net48 `/warnaserror` compile of the 186 csproj
  files exit 0 in the workspace mirror — **not** CI/Windows verified; Windows smoke still
  required (27 tabs, three subtabs, deep links, DisablePinger/DisableHostsEditor gates,
  EN/VN titles, light/dark, DPI).
- **Commit:** `Preview_1.0.3_Merge Network Monitor Hosts tabs` (combined with earlier
  uncommitted 1.0.3 batches if still uncommitted — verify staged vs unstaged, explicit
  paths only).

### Hardware + Hardware Diagnostics merged into one Hardware tab (2026-12-19, pending CI + Windows smoke)

- **Backup:** no new backup — covered by the same verified local backup as the Dashboard batch
  below, `_backup_Pre_1.0.3_dashboard-network-compact_2026-12-19/` (taken before the Dashboard
  edits; existence re-verified before this addition; never commit).
- **Merge:** standalone Hardware Diagnostics tab removed (nav 30 -> 29); **Hardware** host
  (`indiciumTab`, Chip glyph, Monitoring) with subtabs **Inventory | Diagnostics**
  (EN/VN: Inventory/Kiểm kê, Diagnostics/Chẩn đoán). Inventory is the existing `HardwarePanel`
  unchanged (seven grouped subtabs Overview/CPU/RAM/Storage/Graphics & Board/Network & Devices/
  Battery & Power, Refresh/Save Report/Copy All, badges, hover, theme, typography); Diagnostics
  is the former `diagnosticsTab` page moved into the host unchanged (six sections: Profiles,
  CPU & RAM Stress, Disk & SMART, Network & Battery, GPU & 2D Render, Peripherals, plus results
  table/log/cancel/export/clear). Host-wrapper only (`Forms/MainForm.Hardware.cs`, same pattern as
  Apps & Startup) — no panel rewrite.
- **Gates/links:** `DisableIndicium` removes only the Inventory subtab (+ tray Hardware item);
  Diagnostics stays reachable (no Diagnostics disable gate exists). Menu Tools > Hardware
  Diagnostics, Overview Benchmark/Diagnostics widget, playbook step and HardwarePanel Storage
  buttons open Hardware > Diagnostics; tray Hardware Information opens Hardware > Inventory.
  Alert/playbook/hover wording updated to "Hardware > Diagnostics".
- **Files:** new `Optimizer/Forms/MainForm.Hardware.cs`; `Optimizer/Forms/MainForm.cs`,
  `Optimizer/Forms/MainForm.ModernTabs.cs`, `Optimizer/Optimizer.csproj`,
  `Optimizer/Controls/HardwarePanel.cs` (fallback text), `Optimizer/FeatureDescriptions.cs`,
  `Optimizer/PlaybookHelper.cs`, `Optimizer/AlertCenterHelper.cs`, README, CHANGELOG, CHECKPOINT,
  PROJECT_INSTRUCTIONS.
- **Verification:** nav order array 29 (no `diagnosticsTab`), sidebar glyphs 29, local
  brace/identifier checks only in this batch — **not** Roslyn/CI/Windows verified; parent Roslyn
  + Windows smoke still required (29 tabs, both subtabs, deep links, DisableIndicium gate).
- **Commit:** `Preview_1.0.3_Merge Hardware Diagnostics into Hardware` (combined with the Dashboard
  batch if still uncommitted — verify staged vs unstaged, explicit paths only).

### Dashboard Live Monitor compact + Network red-X / RAM N/A fix (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_dashboard-network-compact_2026-12-19/` local-only (Optimizer +
  `version.txt` 1.0.3 + README/CHANGELOG/CHECKPOINT/PROJECT_INSTRUCTIONS; exclusions verified,
  `.gitignore` covers `_backup_*/`; never commit).
- **Owner screenshot:** 4th (Network) gauge showed the WinForms red-X Paint-exception box, RAM was
  N/A with a `GlobalMemoryStatusEx` error, long red hardware text wrapped over the tab, and the
  log/help box took half the height.
- **Root causes:** (1) `MetricGauge.OnPaint` had no guard and `SetValue` clamped with
  `Math.Min/Max`, which do **not** reject NaN - a non-finite network percent/rate reached the arc
  sweep/sparkline and GDI+ threw inside Paint. (2) RAM: `MEMORYSTATUSEX` was declared as a sealed
  **class** and passed by `ref` (pointer-to-pointer), so the native `dwLength` check read pointer
  bytes and `GlobalMemoryStatusEx` always failed. (3) Sensor strip was one long label; detail text
  could stack multiple lines in a card.
- **Fix:** all gauge Paint guarded (try/catch, log once per gauge via `AppLog`, fallback card,
  bounds/NaN/Infinity/negative validation, GDI objects disposed via `using`); RAM struct-by-ref
  with `dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX))`, Win32 error captured, documented
  fallback (`Memory\Available MBytes` + WMI `Win32_ComputerSystem.TotalPhysicalMemory`, then
  `Win32_OperatingSystem.TotalVisibleMemorySize`), source/failure logged once, honest N/A;
  network counter-reset/link-speed/rate validation. Four equal cards (title, 18 pt big value,
  exactly one subline, sparkline; Network down/up + utilization), compact GPU/Battery/Temp/Fan
  chips (short values, tooltip-only explanations), toolbar Pause + refresh interval + Live/Paused
  dot + Updated time + clickable warning count + **?** How-to-read dialog, collapsible
  **Activity & Warnings (count)** collapsed by default and auto-expanding on a new warning/error.
  Typography pinned 18/13/10/9, light/dark via palette, EN/VN Live-tab strings, nav unchanged (30).
- **Files:** `Optimizer/Controls/DashboardPanel.cs`, `Optimizer/Controls/PanelUi.cs`,
  `Optimizer/SystemDashboardHelper.cs`, `Optimizer/GpuPeripheralDiagnosticsHelper.cs`, README,
  CHANGELOG, CHECKPOINT, PROJECT_INSTRUCTIONS. No new files, no csproj change.
- **Verification:** local syntax/brace and identifier checks only in this batch - **not** CI or
  Windows verified; parent Roslyn + Windows smoke still required (no red X, RAM value or honest
  N/A with logged source, chips one row, Activity collapsed/auto-expand).
- **Commit:** `Preview_1.0.3_Fix Dashboard network paint RAM compact`.

### General + Options font fix, Startup merged into Apps & Startup (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_general-font-startup-merge_2026-12-19/` local-only (Optimizer + version.txt;
  never commit).
- **Owner screenshots:** General VN huge font/rows, TẮT pill separate with switch clipped; Options serious
  display error; Startup sparse.
- **Root cause:** WinForms AutoScale multiplies explicit child fonts on every pass and nothing restored
  standard pt afterwards (theme/language refresh only recolored/retexted), so inflated fonts persisted;
  off-ramp sizes and DPI scale cached from system DC compounded it.
- **Fix:** standard ramp title 18 / section 13 / label 10 / desc 9 / button 10 / switch 9, idempotent
  `Typography.Pin` re-pinned on scale/theme/language/show; rows 52, gap 8, padding 20, one integrated
  52x28 switch + text, right inset 16; geometry logs carry actual pt/bounds/DPI with ok/BAD assertion.
- **Startup merge:** standalone Startup tab removed (nav 31 -> 30); **Apps & Startup** host with subtabs
  **Installed Apps | Startup Apps**, existing controls/handlers/search/filter/sort/hover/i18n preserved;
  disable gates remove only their own subtab.
- **Verification:** Roslyn net48 /warn:4 /warnaserror 184 files exit 0; nav order 30, no `startupTab`.
  NOT CI/Windows/DPI verified.
- **Commit:** `Preview_1.0.3_Fix General Options font merge Startup`.

### Backup retention rule (2026-12-19, docs-only — no backup taken, per the rule itself)

- Global Backup Policy added to README governance + PROJECT_INSTRUCTIONS R20: git is primary history; ONE
  verified local backup before risky code/UI/layout/version/packaging/revert/multi-file batches (not per
  file/agent/retry) and after owner-confirmed milestones; NO backup for routine edits, docs/wiki, lesson
  confirmations, plan approvals, passing tests, handoffs, or small isolated fixes covered by `git diff`
- naming `_backup_Pre_<version>_<batch>_<date>/` with standard exclusions (original source, project documents,
  owner files, `config.js` , existing backups, `.git` , `bin` /`obj`, package output), verified by entry count
  + `version.txt` + exclusions
- **retention: keep only the 5 latest**, prune older only after a newer verified backup + shown list + owner
  confirmation, never prune the last owner-confirmed baseline (1.0.2) until a newer confirmed baseline replaces
  it.
- Audit 2026-12-19: 19 `_backup_*` folders; latest 5 = options-original-standard, general-standard,
  yara-general-design, overview-options-failsafe, health-report; protected baseline
  `_backup_v1.0.2_2026-12-19/` ; 13 prune candidates listed in CHECKPOINT, **none deleted** pending owner
  confirmation.
- **Commit:** `Preview_1.0.3_Backup retention keep five rule` .

### Options original standard layout (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_options-original-standard_2026-12-19/` local-only (481 entries, version 1.0.3,
  exclusions verified; never commit).
- **Owner screenshot:** (build b20261219.0538.45): Options sections clipped right/bottom under a huge
  diagnostic header.
- **Root causes:** single full-width TableLayoutPanel (Percent column + AutoSize rows) with unwrapped AutoSize
  labels pushing controls past the right edge; FitOptionsLayout summing stale row heights (bottom clip); mixed
  logical/device sizing (Draw.SI values re-scaled by form AutoScale, DPI double-scale); root with no reserved
  scrollbar margin; diagnostic header taking page space; 48px toggle rows vs standard 52.
- **Fix:** (MainForm.Options.cs only, original-like): ColumnsPanel root, page padding 20, gap 20, max content
  width 1280 centred, 2 columns wide / 1 narrow (left Behavior/Appearance/Language, right
  Updates/Troubleshooting/About), section StackPanels + cards padding 16/12, rows 52 gap 8, wrapping labels
  constrained to card/section width, label+description left / control right (integrated ON/OFF + 52x28 switch
  inset 16), buttons 36 high measured auto-width in wrapping flows (troubleshooting actions stack button below
  description when narrow), combo 220, flag 30x20, chips 36, vertical scroll only (horizontal disabled,
  scrollbar reserved, explicit scroll extent covering content bottom), diagnostic header removed (log only).
- Options builds on first select after AutoScale, so sizes are runtime device px via Draw.SI +
  LayoutUtil.Arrange; ToggleCard AutoScaleMode.None.
- Geometry assertions logged: simulated 100/150/200% DPI right-edge/inset/no-h-overflow + actual column right
  edge vs client-scrollbar-padding and scroll bottom.
- All real settings/language/theme/accent/about/contact/buttons/handlers/persistence/state refresh/EN-VN hover
  preserved; 31 tabs unchanged.
- **Verification:** Roslyn 183 exit 0 /warnaserror, i18n 662/662, hover 203/324 duplicates none, nav 31
  Overview first Options last, sizing-regime grep clean (only logical MinColumnWidth/Gap).
- NOT Windows-verified.
- **Commit:** `Preview_1.0.3_Restore Options original standard layout` .

### General standard toggle sizing (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_general-standard_2026-12-19/` local-only (481 entries, version 1.0.3,
  exclusions verified; never commit).
- **Owner screenshot:** previous redesign overdone - huge rows, separate OFF pill, actual switch clipped far
  right/below.
- **Root cause:** DPI double-scale - ctor-time `Draw.SI()` sizes/padding/margins (InitGeneralDesign,
  ToggleCatalog, MoonToggle MinimumSize) were scaled again by form AutoScaleMode.Dpi; ToggleCard Panel
  Dock=Fill inside scaled Padding offset children computed from card Width; child bounds set via setters were
  re-scaled by AutoScale.
- **Fix:** to standard logical specs: page padding 20, column/section gap 20, min column 400 (2 cols wide / 1
  col narrow, scrollbar reserved), row 52, row gap 8, card padding 16/10, label 10.5pt, header 12pt, ONE
  integrated MoonToggle (ON/OFF/BẬT/TẮT/OBSOLETE text + 52x28 track, no pill, right inset 16, same centre line)
  for legacy + catalog + obsolete
- ctor values logical px, runtime layout device px via Draw.SI + LayoutUtil.Arrange, ToggleCard
  AutoScaleMode.None; geometry assertions logged (ToggleCard/CatalogCard right inset + centre, ColumnsPanel
  columns/colWidth/gap/padding/scrollReserve).
- Real Windows state/handlers/31 tabs unchanged.
- **Verification:** Roslyn 183 exit 0, i18n 662/662, hover 203/324 duplicates none, nav unchanged (no tab code
  touched).
- NOT Windows-verified.
- **Commit:** `Preview_1.0.3_Redesign General standard toggle sizing` .

### General tab redesign (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_yara-general-design_2026-12-19/` local-only (33 top-level, 481 scanned,
  exclusions verified; never commit/push).
- **Owner screenshot:** dense light rows, toggles clipped at the right edge, purple/black switches
  inconsistent.
- **Root causes:** 42px designer rows with 4px gaps and no ON/OFF text on legacy cards; switch docked flush
  right; `ColumnsPanel` never reserved the vertical scrollbar width, so the right column slid under it; ON
  colour was the user accent (purple) against a near-black OFF knob; obsolete marking disabled the whole card
  (killing hover) and its suffix was overwritten by `Translate()` .
- **Fix:** 60px bordered rounded cards (10px radius, visible stroke, 16px padding, 10px row gap, 28px section
  gap/margins, scrollbar reserve), larger centred switches (60x34, safe inset) and buttons (42px
  Refresh/Guide), visible ON/OFF pill on every legacy + catalog row (BẬT/TẮT VN, follows language refresh), one
  toggle colour language both themes (`Palette.ToggleOn` Fluent blue ON, neutral slate OFF, muted disabled),
  catalog header/subtitle/category spacing, unchangeable catalog rows muted as a whole, obsolete = disabled
  switch + OBSOLETE/LỖI THỜI pill + name suffix with hover kept.
- Real state/one switch/31-tab order/handlers unchanged; no YARA files touched by this batch.
- **Verification:** (local): Roslyn net48 /warn:4 /warnaserror 183 exit 0 (incl. sibling YARA files); i18n
  EN/VN 662/662; hover 203 entries/324 labels duplicates none; nav 31 Overview first Options last.
- NOT verified: CI/MSBuild, Windows runtime/DPI/light-dark screenshot.
- Suggested commit: `Preview_1.0.3_General redesign toggle cards ON OFF pill` .

### Overview/Options failsafe + light default + landing Overview (2026-12-19, pending CI + Windows smoke, initFailures=0 target)

- **Backup:** `_backup_Pre_1.0.3_overview-options-failsafe_2026-12-19/` local-only (481 entries, exclusions
  verified).
- **Root cause:** from owner app.log/startup-trace.log (build folder b20261219.0420.43, 8 init failures):
  `TabPages.Insert(0, overviewTab)` before the TabControl handle exists created a phantom page
  (Parent=tabCollection, absent from Controls/TabPages index), so `overviewTab.Text=` threw ArgumentOutOfRange
  index -1 in TabControl.SetTabPage/UpdateTab/TabPage.UpdateParent (InitOverviewTab,
  RefreshExecutionControlStrings x2, LoadTranslation via Translate loop)
- phantom inflated TabPages.Count vs Controls.Count so Disk Activity tail loop threw index 12, its refresh then
  NRE'd x2; ToggleCatalogSection.OnResize NRE'd in ctor (Width set before _header).
- Overview EnsureReady size=200x100 visible=False staticLoaded=False (never hosted/selected); Options init was
  OK (106 controls) but shared the blank presentation.
- **Fix:** append-only tab creation (no Insert/RemoveAt pre-handle in Overview/Disk/FileHandles
- final order from ReorderTabsForNavigation Clear+Add), tab Text set before Add, SafeSetTabText guard for every
  later tab-text update + Translate loop isolation, sidebar refresh + Overview selected/highlighted after
  SetupNavigation, after OS/disable removals, and on Shown, tab-membership logging
  (tabPages/controls/sidebar/selected/order), Disk refresh null guards, ToggleCatalog Width moved to end of
  ctor + OnResize/RefreshLanguage null guards.
- Failsafe: high-contrast light diagnostic header (dark text, Dock Top, explicit height, always front) on
  Overview + Options showing size/control diagnostic, error + log path on failure; EnsureReady logs
  bounds/parent/root/header/colors/scroll; scroll reset to top on show.
- Light modern theme default: new installs Light, one-time migration for existing settings (ThemeDefaultVersion
  marker, never overrides later choice), dark retained in Options, light palette modernized (soft blue-grey
  window, white cards, slate text).
- Overview landing complete general info retained (machine/OS/CPU/RAM/disk/GPU/battery/system drive, health
  score/cards, benchmark/YARA/CIS/restore/network/security widgets, live CPU/temp/RAM/clock/disk/battery bars +
  charts) plus Windows updates (Win32_QuickFixEngineering count/latest, 60-day stale warning) and devices
  OK/problem in security widget, real data only.
- Build stamp note: header build date is exe file-write time UTC (Program.GetBuildStampString), preserved
  through ZIP/shared-folder extraction, so it can predate the ZIP stamp - verify by ZIP name + logs, not label
  alone.
- **Verification:** Roslyn net48 /warn:4 /warnaserror 183 files exit 0; i18n EN/VN 662/662; hover 203
  entries/324 labels duplicates none; nav 31 unchanged (Overview first, Options last).
- No CI/Windows claim.
- Suggested commit: `Preview_1.0.3_Overview Options failsafe light default landing` .

### Computer health report + report language follows app + Overview/Options plain-visible fix + contact (2026-12-19, pending CI + Windows smoke + print check)

- HTML report language now follows app language (EN/VN full; other app languages documented English fallback
  stated in report; Windows/collector evidence verbatim), superseding English-only.
- New Section 11 COMPUTER HEALTH REPORT I-X (general info, executive summary PASS/attention, health score,
  hardware, battery, storage, 30-day BSOD/sudden shutdown/WHEA/disk/app crash-hang/faulty devices, security &
  Windows incl. masked license/OEM key, Before app-open / After export health score + free system drive +
  startup enabled + saved tweaks applied + RAM %, conclusion/recommendations), real collectors only, honest
  N/A/not counted (VM), serial partial/redacted per redaction, compact print CSS tries one printed page for
  this section only, footer Prepared by app+version+date and Design by Nguyen The Phuong -
  phuong.nguyenxnk@gmail.com - Whatsapp/Telegram: 0968677889 (also Options About + README contact).
- Overview/Options blank deep fix: palette synced before construction, explicit Fore/Back colors at label
  creation (no white-on-light), plain standard header docked top on both tabs, explicit root bounds instead of
  Dock-in-AutoScroll, Options root height summed from rows (GetPreferredSize collapsed), Options tree re-themed
  on show.
- Owner-authorized narrow read-only exception: original Options configuration only, no code copied/modified.
- **Verification:** Roslyn net48 /warn:4 /warnaserror 183 files exit 0; i18n EN/VN 662/662; hover 203
  entries/324 labels duplicates none; nav 31 unchanged.
- No CI/Windows/print claim.
- Suggested commit: `Preview_1.0.3_Computer health report app language Overview Options contact` .

### Options empty fix + populate real settings (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_options-fix_2026-12-19/` local-only (480 entries, exclusions verified).
- **Root cause:** absolute-coordinate layout placed only from the tab Layout event / `RefreshOptionsStrings()`
  , which had no null guard and was chained after nine other refreshes in one `SafeInit` , while
  `InitOptionsUi` was one all-or-nothing init starting with an exe-config read — any single failure blanked
  Options with no show-time recovery.
- **Fix:** scrollable auto-height `TableLayoutPanel` root, static
  Appearance/Language/Behavior/Updates/Troubleshooting/About sections added immediately, per-section try/catch
  placeholders, designer leftovers hidden up front, `EnsureOptionsReady()` on select (visible/BringToFront,
  real state from settings + HKCU Run registry + DPI config, fit, AppLog control count/size), each
  `Refresh*Strings` isolated.
- Real controls only, existing handlers/persistence reused: dark mode, accent color, language, tray icon, start
  with Windows, High-DPI PerMonitorV2, version/build, notify-only update check + new Open GitHub Releases
  (manual download, no fake install), update on launch, view errors, open logs folder, new Copy diagnostics
  (real data, no secrets), configuration folder, Repair, Reinforce, About links.
- EN/VN i18n 660/660, beginner hover entries added.
- No commit/push/CI/Windows claim by agent.

### Devices toolbar + YARA status/action + Overview blank hardening (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_devices-yara-overview_2026-12-19/` local-only (480 entries, exclusions
  verified).
- Devices & Drivers: `Scan Hardware Changes` /`Open Device Manager` two-line clipping fixed by measured button
  sizes (`PanelUi.MeasuredButtonSize`: text + padding at current font/DPI, requested width is a minimum) and
  auto-height wrapping toolbars
- same fixed-height toolbar/button pattern audited and fixed across panels (`PanelUi.Rows` toolbar/status rows
  AutoSize, Network Monitor/Application Config/CIS/Execution Control factories measured, wrap instead of clip;
  intended horizontal-scroll thumbnail/channel strips and top-down form flows left unchanged).
- YARA: Findings + process rows gained colour Status (green check No match only after a completed scan, red
  Match - investigate, amber Incomplete/error not safe to conclude, grey Not scanned yet), Recommended Action
  per finding/process row (quarantine/check signer-path/rescan/monitor), summary status bar and EN/VN legend +
  beginner hover; honest wording that no match is not a guarantee of safety.
- Overview: the blank screenshot build (2026-12-18 20:26 UTC) predates the UI-simplify/combine batches
- still hardened - plain scrollable TableLayoutPanel root, static header/Loading in constructor before async,
  snapshot/widget collect+render isolated per section with placeholders, visible/BringToFront on select
  (`EnsureReady`), control-count/size/root/scroll logging, realtime widgets kept, no width-0 early return /
  MinimumSize scroll fight.
- 31-tab order unchanged.
- Roslyn net48 `/warn:4 /warnaserror` 182 files exit 0 locally; i18n EN/VN 646/646; hover 199 entries/316
  labels, duplicates none.
- No commit/push/CI/Windows claim.

### Part 3 README redesign + final verification (2026-12-19, pending CI + Windows smoke)

- README rewritten: banner/badges/status callouts, highlights, TOC, install/run + ZIP contents/UAC/logs, honest
  screenshots section (current UI pending smoke
- `images/` upstream-era), classified feature tree, 31-tab EN/VN usage table, detailed modules in collapsibles,
  safety/undo, Report & Dispatch, YARA bundle, CLI, build/CI/packaging naming, commit naming, docs index,
  roadmap/waiting, troubleshooting, attribution/license, VN summary; stale claims fixed (English-only HTML
  report, published exe names).
- Final verification: Roslyn 182 exit 0, i18n 638/638, hover 198/314 duplicates none, nav 31, Optimizer
  remnants categorized internal/legacy only, no Windows Features tab / UWP UI remnants, README links verified.
- CHECKPOINT final section covers all 6 batch tasks.
- Suggested combined commit:
  `Preview_1.0.3_Combine General rename AIO_Helpdesk_Tools Uninstall Software README` .

### Part 2 rename + Uninstall Software (2026-12-19, pending CI + Windows smoke)

- Published names now `AIO_Helpdesk_Tools_<Version>.exe(.config)` clean inside ZIP, CI/preview ZIP
  build-stamped `AIO_Helpdesk_Tools_<Version>_b<YYYYMMDD.HHmm>.<run>.zip` , Release ZIP clean
  `AIO_Helpdesk_Tools_<Version>.zip`
- user-facing Optimizer strings renamed to AIO Tools IT Helpdesk (internal namespace/csproj/sln/assembly +
  legacy settings/mutex/ProgID/log identifiers kept deliberately, autostart value migrated, hellzerg/optimizer
  attribution preserved).
- Former UWP tab is now **Uninstall Software / Gỡ cài đặt phần mềm**: Windows-style list of desktop programs
  (registry Uninstall keys HKLM/HKCU 64+32-bit) + Store/UWP apps with icon/name/publisher/installed
  date/size/version/purpose/source, search/sort/footer totals, confirm + shell-free uninstall.
- **Verification:** Roslyn 182 exit 0, i18n 638/638, hover duplicates none, nav 31 unchanged.
- Suggested commit: `Preview_1.0.3_Rename AIO_Helpdesk_Tools Uninstall Software list` .

### Combine General + Windows Features + header/menu overlap fix (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_combine-rename_2026-12-19/` local-only (477 entries, exclusions verified).
- General and Windows Features are now ONE General tab: all Windows Features sections
  (System/Privacy/Gaming/Touch/Windows Update/Taskbar/Extras incl.
- Win11 panel) and both live-state toggle catalogs (one ON/OFF switch, real Windows state) live inside General
  as classified sections; sidebar/menu/hover/i18n updated, other tab order unchanged (32 -> 31, only Windows
  Features removed), OS gates preserved (Win10/11, Win11 panel Win11-only).
- Header/menu overlap root cause: menu bar + bottom status bar `BringToFront()` docked them last, over the Fill
  content, covering buttons; fixed with explicit shell dock order (menu/header/sidebar/title/content/status
  reserve edges, never overlap) plus auto-height wrapping headers/toolbars (PanelUi.Header, Execution Control,
  CIS, DeviceDriver, NetworkMonitor).
- **Verification:** Roslyn 179 files exit 0, i18n 627/627, hover duplicates none.
- Suggested commit: `Preview_1.0.3_Combine General Windows Features fix menu overlap` .

### Full feature audit, no fake features (2026-12-19, pending CI + Windows smoke)

- Every tab audited
- fake-success paths fixed or honestly relabelled: catalog Managed/policy/edition/power/firewall verification,
  legacy saved-state + obsolete toggles, Global Restore/undo honesty, Overview/Dashboard/Hardware/Diagnostics
  verdicts, Execution Control/UserChoice, CIS Defender-absent N/A, YARA incomplete never CLEAN, Secure Erase
  Records/partial, Network IPv6/LAN-cancel/DNS injection, Folder Activity rename, UWP-only label + async
  restore report, Startup restore report, Apps HTTPS/signature/exit codes, Cleaner bin/failures/profiles, File
  Handles kill confirm/start-time, HOSTS backup, Registry verified count/HKLM, Integrator PATH/quotes/confirms,
  Screenshot history opt-in/clear, PDF caps, image first-frame, Options reset scope/autostart quote, File>Exit,
  update notify-only, audit-chain HMAC/truncation/key, ISO saved-options/digest labels, delivery
  caps/lock/claim, DPAPI/redaction/CSV formula escape, silent snapshot-after-delivery, alert dismiss date,
  playbook navigation verify, CLI exit codes, packaging guard/FileVersion, workflow SHA pins/smoke/SignPath
  test-cert labelling.
- Cloud remains not deployed/no network.
- **Verification:** Roslyn 179 files exit 0, nav/glyph/menu identical, i18n 628/628.
- See CHECKPOINT 'Full Feature Audit Pre_1.0.3' table.

### UI simplify: Overview + toggle rows + English HTML report (2026-12-19, pending CI + Windows smoke)

- **Owner screenshot:** General catalog cards clipped vertically at 200% DPI (fixed 86px cards + fixed label
  heights).
- Catalog rewritten as standard TableLayoutPanel auto-height rows: wrapping name, ONE toggle switch, small
  ON/OFF text only; policy/edition/probe detail moved to hover, unchangeable switches disabled with hover
  reason, status-only items one Guide button.
- State still read from real Windows on show/refresh, verify-after-write.
- Overview hosting simplified: panel owns scrolling, root docked Top with explicit height, no MinimumSize fight
  with host tab, layout/scroll refreshed every resize, EnsureReady scrolls top + logs root/scroll sizes.
- HTML system report is English only (Vietnamese summary section + nav removed, lang=en).
- **Backup:** `_backup_Pre_1.0.3_ui-simplify_2026-12-19/` local-only.
- **Verification:** Roslyn 179 files exit 0, nav identical, i18n 628/628, hover duplicates none.
- Suggested commit: `Preview_1.0.3_Simplify Overview toggles English HTML report` .

### General + Windows Features Toggle Catalog, live state (2026-12-19, pending CI + Windows smoke)

- **Backup:** `_backup_Pre_1.0.3_toggles_2026-12-19/` (474 entries, local-only).
- Audit of 69 existing toggles vs owner list (46 items): 7 dedicated exist, 19 partial/bundled, 20 missing.
- New structured catalog (`ToggleCatalog.cs` metadata:
  id/name/category/type/requires_admin/requires_restart/requires_explorer_restart/risk_level/supported_os;
  `ToggleStateReader.cs` reads real Windows registry/policy/WMI/firewall/powercfg state on every refresh, never
  app cache; states ON/OFF/Managed/Unsupported/Unknown
- verify-after-write) rendered as classified cards with state/risk/admin/restart badges + EN/VN beginner hovers
  appended to General (Privacy/Performance/Explorer/System) and Windows Features (Security/Update), tab order
  unchanged.
- 40 new cards; Defender realtime/exclusions, Sandbox/Hyper-V/WSL, metered, Startup Apps are
  status/guidance-only (no force install/disable); risky toggles confirm + restore-point prompt + undo
  recording (`catalog:<id>`).
- **Verification:** Roslyn 179 files exit 0; nav 32 identical; i18n 619/619.
- Suggested commit: `Preview_1.0.3_General Windows Features toggle catalog states` .

### Overview realtime widgets polish (2026-12-19, pending CI + Windows smoke)

- 1 s live timer stops while Overview tab hidden; single logical-thread source (VM WMI 1/1 vs live 8 threads
  contradiction fixed, physical cores honest unknown then); card values wrap two lines + font shrink (no
  truncation), taller balanced rows, measured deduction lines, light-theme-readable not-counted; GPU
  Win32_VideoController fallback + EN/VN detail.
- New widget row with real data only: Benchmark/Diagnostics (last recorded suite or Not run yet, no invented
  score), YARA (engine/version/rules/last matches), CIS Score (existing probe, N/A excluded), Restore/Undo
  (points/latest/undoable), Network (adapter IPv4/gateway/speed/gateway ping), Security Posture (probed
  summary); click opens owning tab, nav order untouched.
- Async collection, EN/VN + beginner hovers.
- **Verification:** Roslyn csc net48 /warn:4 /warnaserror 176 files exit 0; nav 32 identical; i18n 619/619;
  hover duplicates clean.
- Suggested commit: `Preview_1.0.3_Overview realtime widgets benchmark YARA` .

### Selective re-apply on pre-enhance v1.0.3: menu bar + version label + Overview blank fix + Windows Features rename (2026-12-19, pending CI + Windows smoke)

- Owner chose to re-apply ONLY these four UI fixes from the enhanced/scrambled snapshot; no P0-P3 enhancements
  (no lazy panels, PDFsharp, unit tests, `/selftest` , CIS/GPU/cloud expansion, sidebar groups, auto-update
  rewrite).
- **Menu bar:** classic File/View/Tools/Help `MenuStrip` above the header, EN/VN labels + beginner hover tips
  switching with UI language, items reuse existing tabs/handlers only (Open logs folder, Exit;
  Overview/Dashboard & History/Windows Features/expand-collapse sidebar; Cleaner/Hardware Diagnostics/YARA
  Scanner/Report & Dispatch/Options; Check for update, About/version)
- sidebar visible + expanded at launch, sidebar/tab order byte-identical to pre-enhance (32-tab navigation
  order, 32 glyph assignments, Designer tab-add order all diff-verified).
- **Version:** legacy `Program.Major/Minor` = 1.2 and the late `{VN}` placeholder replacement caused the wrong
  version / raw `[VN]` ; version now comes from the assembly (1.0.3) + exe build stamp (`Build yyyy-MM-dd HH:mm
  UTC`), set independent of translation in ctor/OnShown/language change, shown in the header under the logo and
  the bottom status bar; `GetCurrentVersionToFloat` fixed for x.y.z.
- **Overview blank:** `ApplyLayout` returned early at `ClientSize.Width == 0` (DPI 192 first layout) so cards
  were never added; width fallback, themed tab/panel background, `Loading overview…/Đang tải tổng quan…`
  status, error state + `AppLog` , and `EnsureReady()` (theme+layout+data+invalidate+log) on Shown/tab
  selection/language refresh.
- **Windows Features:** former Windows 10/11 tab renamed **Windows Features / Tính năng Windows** (Designer,
  EN/VN `windows10Tab` key, Translate fallback, menu item, hover catalog; CIS Benchmark Windows 11 untouched)
- Win11-only toggles suffixed `(Windows 11)` EN/VN (Disable TPM 2.0 Check, Align Taskbar to Left, Disable
  Widgets, Disable Chat, Disable Stickers - label key was missing, Disable Snap Assist, Enable Classic
  Right-Click Menu, Enable Compact Mode in Explorer, Disable CoPilot AI; VBS not suffixed).
- **Verification:** (local, agent): Roslyn csc net48 `/warn:4 /warnaserror` , 176 csproj Compile files, exit 0
  zero warnings (SMA/Shell32 stubs); EN/VN i18n 619/619 keys; FeatureDescriptions 192 entries, duplicate
  scope+label scan clean; grep confirms no PDFsharp/selftest/LazyPanel/Optimizer.Tests introduced.
- MSBuild/CI + Windows smoke still required; nothing released.

### Owner-ordered revert to pre-enhance v1.0.3 (2026-12-19)

- The P0-P3 enhancement batches (verification gates/`/selftest`, lazy panels, unit tests,
  signing/installer/auto-update readiness, PDFsharp library, CIS/GPU/UX-i18n polish, cloud readiness/repo
  hygiene) and the later UI-fix batch were reverted because the owner reported the menu scrambled after
  enhancements.
- The enhanced state is preserved local-only in `_backup_v1.0.3_enhanced_scrambled_2026-12-19/` (never
  committed) for selective re-apply; the working tree is restored byte-for-byte from
  `_backup_v1.0.3_pre-enhance_2026-12-19/` (`version.txt` = 1.0.3, still Preview/not released).
- Enhance-only files (`Optimizer.Tests/`, `installer/` , PDFsharp helpers/packages, check/verify/pre-push
  scripts, signing/installer docs + workflow) were removed.
- Local verification: counts/sizes match the pre-enhance backup, csproj 176 Compile includes with no
  missing/duplicate, EN/VN 617/617 keys, Roslyn csc net48 `/warn:4 /warnaserror` exit 0.
- Suggested commit: `Preview_1.0.3_Revert enhancements restore pre-enhance menu` .

### App run logs in exe folder + startup index -1 isolation (pending CI + Windows smoke)

- New `Optimizer/AppLog.cs` : primary `<exe folder>\logs\` (`app.log` runtime events, `startup-trace.log`
  milestones, `crash.log` fatal + full stack), automatic `%APPDATA%\AIO_Helpdesk\logs` fallback when the exe
  folder is not writable, 5 MB × 3 rotation, thread-safe, secret redaction, never blocks startup.
- Session header (version/exe/mode/elevation/OS/arch), panel-open log, major-action logs (dispatch test/send,
  YARA scan counts, diagnostics suites, screenshot/compression), legacy `Logger.LogError` mirrored, silent
  report moved from cwd into logs folder.
- Options → Troubleshooting → **Open logs folder** button (EN/VN + detailed hover).
- **Startup fix:** owner build died deterministically ~4.8 s into the MainForm ctor with
  `ArgumentOutOfRangeException` index -1 and no stack in the trace
- every eager panel/phase init now runs isolated via `SafeInit` with before/after trace milestones, full stack
  traces everywhere, tab selection preserved across reorder Clear(), Items.Count guards — one broken panel can
  no longer kill startup and the log names the culprit.
- README Troubleshooting section + PROJECT_INSTRUCTIONS Logging Standard/Build Issues Log updated.
- Suggested commit: `Preview_1.0.3_App run logs in exe folder troubleshooting` .

### Build-stamped CI artifact naming (pending CI run)

- **Owner rule:** 2026-12-19: repeated CI downloads collided under the identical name
  `AIO_Helpdesk_<Version>.zip` .
- CI/preview ZIP + artifact are now uniquely named `AIO_Helpdesk_<Version>_b<YYYYMMDD.HHmm>.<run>.zip` (UTC
  build timestamp + GitHub Actions run number, e.g.
- `AIO_Helpdesk_1.0.3_b20261219.0016.42.zip` ); the exe/config inside the ZIP keep the clean published names
  and the GitHub Release asset stays clean `AIO_Helpdesk_<Version>.zip` for stable download URLs.
- Implemented in `scripts/package-release.ps1` (`-BuildStamp`/`-CleanZipName`, UTC default generation, format +
  ZIP-leaf validation), `.github/workflows/build.yml` (stamp generated once, artifact name = ZIP name),
  `.github/workflows/ci.yaml` (`-CleanZipName`); rule documented in README Build & Packaging +
  PROJECT_INSTRUCTIONS checklist/Build Issues Log.
- Suggested commit: `Preview_1.0.3_Build stamped artifact naming rule` .

### Detailed hover explanations on all tabs (pending CI + Windows hover smoke test)

- **Owner request:** 2026-12-19: detailed hovers existed on tweak toggles (General/Windows 11/Advanced) but not
  on most feature buttons.
- New central catalog `Optimizer/FeatureDescriptions.cs` (190 EN+VN entries, 298 label variants, keyed by panel
  scope + exact label, What it does / What happens / If you don't / Caution, beginner wording,
  destructive/security consequence + reversibility) attached additively in `TranslateTips()` after
  `TweakDescriptions.Apply` - no handler/logic changes.
- Coverage: Dashboard/Hardware/Diagnostics/YARA/CIS, Execution Control/Browser/Secure Erase/Network
  Monitor/Network Toolbox/Devices-Drivers, Report & Dispatch/Asset/Notification/Playbooks/Cloud, and MainForm
  designer tabs (Cleaner/Apps/DNS/HOSTS/Integrator/File Handles/Pinger/Disk
  Activity/Registry/Options/Uninstall/Startup).
- Panels already EN+VN covered (Overview, Restore & Undo, Utilities, License, most of
  Report/Asset/Notification) keep their hovers; YARA/Network Toolbox/Dashboard EN-only tooltips routed through
  the catalog for VN (single bubble).
- Obvious Refresh/Close/Cancel/Open folder/Copy controls intentionally skipped.
- Pre-change local-only backup `_backup_v1.0.3_pre-hover_2026-12-19/` (471 entries, version.txt 1.0.3, never
  commit).
- Suggested commit: `Preview_1.0.3_Detailed hover explanations all tabs` .

### Utilities batch — PDF Tools / Screenshot / File Compression (pending CI + Windows smoke test)

- New **Utilities** tab (amber accent) with three sub-tabs.
- PDF Tools dependency-free subset: PDF info (version/page estimate/encryption/metadata with
  compressed-object-stream limits stated), images-to-PDF (JPEG embedded losslessly as DCTDecode; other formats
  JPEG q90 on white; one image per A4 page), extract embedded JPEG images byte-for-byte
- merge/split/rotate/reorder/password/metadata-edit/PDF-compression WAITING on the pinned PDF-library decision
  (PDFsharp MIT only to 6.2.4, AGPL/commercial from 6.5.0; CI nuget restore exists but DLL embedding/packaging
  unverified — WAITING_LIST 1.11).
- Screenshot: full/window/region capture (CopyFromScreen, dimmed overlay + dimensions), delay,
  pen/arrow/rect/text/highlight/pixelate annotation + undo, clipboard, PNG/JPG save (no overwrite), local
  history thumbnails, opt-in global hotkey (default OFF, conflict reported).
- Compression: batch queue + thumbnails, Light/Balanced/Strong explained levels, before/after + saved %, output
  folder, no overwrite; WebP unsupported honestly (no System.Drawing codec).
- Suggested commit: `Preview_1.0.3_Utilities pdf screenshot compression` .

### Final total review + aesthetics polish (pending CI + Windows screenshot smoke test)

- Static audit of 1.0.3 changed/new code (167 csproj Compile includes vs 173 .cs on disk = 6 legacy forms
  intentionally excluded; catch-order, HTML-escaping `E()` ×168, EN/VN JSON parse, YAML parse, PowerShell
  balance verified statically; no build claim).
- Fixed: sidebar had no scrolling so lower modules were unreachable with 30+ tabs (wheel + thumb + keyboard
  ensure-visible + clip under pinned menu); logical tab order Overview → Hardening → Security → Monitoring →
  Utilities → Reporting → Options; Cloud tab glyph; semantic severity tokens `Success/Warning/Info` in
  `Palette` (INFO no longer shares warning amber) + `ModuleKind` module accents on sidebar/header chips
- body fonts ≥10 pt in shared `PanelUi` factories, status bar 8.5→9.5 pt; EN/VN keys for
  alertsAuditTab/softwareLicenseTab/playbooksTab (+EN lblFontsCount).
- New `docs/DESIGN_SYSTEM.md` .
- Suggested commit: `Preview_1.0.3_Final review UI polish aesthetics` .

### Remaining-features Batch R3 — drivers, encrypted Wi-Fi, ICO, hover, Wiki, cloud readiness (pending CI + Windows smoke test)

- Devices & Drivers: per-device status/provider/version/driver-date/INF/signed, official
  Intel/AMD/NVIDIA/Realtek + Microsoft Update Catalog hardware-ID search, install/rollback guidance,
  Authenticode verification (`WinVerifyTrust` + signer + SHA-256) with installer run only when trusted after
  re-verification, signature display, explicit confirmation and restore-point prompt; quoted `pnputil` OEM
  removal, never `/force`
- no bundled drivers (licence/size unverified).
- Encrypted Wi-Fi export/import: opt-in passwords only, AES-256-CBC + HMAC-SHA256 / PBKDF2-HMAC-SHA256 600k
  (`AIOWIFI1`) or DPAPI CurrentUser, preview-then-confirm `netsh ... user=current` import, secret-free audit;
  plaintext XML behind explicit warning.
- `optimizer.ico` regenerated 16–256 px from LogoArt mask (`scripts/generate-optimizer-ico.py`).
- Detailed hovers complete IT/NL/ID (69 each; 19 languages remain short-tip).
- Knowledge Wiki 8 entries ≥1,500 words.
- Cloud Readiness tab + `CLOUD_ROADMAP.md` + `docs/cloud/` schemas: disabled-by-default HTTPS settings (local
  only, no network), payload previews, local signed-script verifier (never executes; manifest signature
  placeholder honest); server WAITING.
- Suggested commit: `Preview_1.0.3_Remaining drivers wifi ico hover wiki cloud readiness` .

### Remaining-features Batch R2 — alerts, audit chain, license, PDF, playbooks (pending CI + Windows smoke test)

- New **Alerts & Audit** tab: opt-in threshold alerts (master switch default OFF; disk free %, SMART/disk
  health, battery wear, temperature when exposed, Windows Update Event 20 failures, new startup item vs
  approved baseline; check on start + manual + periodic while running, no background service
- in-app center with unread/snooze 24 h/dismiss/history, tray balloon separate opt-in via existing
  `launcherIcon.ShowBalloonTip` ) and hash-chained append-only audit log (`audit-chain.jsonl`, SHA-256 chain +
  HMAC-SHA256 with DPAPI-protected local key, redacted details, Verify Chain + Export; hooks: tweak
  change/undo, CIS apply/restore, quarantine, secure erase, report dispatch, restore points, playbooks
- tamper-evident, not non-repudiation).
- New **Software & License** tab: Uninstall-registry inventory (version/publisher/install date/EstimatedSize,
  search, CSV without keys), Windows activation + partial key (`SoftwareLicensingProduct`), OA3 OEM firmware
  key masked with explicit reveal (in-memory only, never exported), Office Click-to-Run info (no Office key
  read), unused candidates installed >180 days ago as observation only (last-used honestly unknown, no
  UserAssist).
- **Export PDF (print)** in Report & Dispatch: guidance decision, no PDF library - opens print-ready HTML +
  Microsoft Print to PDF steps.
- New **Playbooks** tab: disk full, network broken, slow startup, update failed, driver error - restore point
  first (verified, explicit continue-without), steps link existing tool tabs, mark done/skip, verify, rollback
  guidance, audit-logged.
- Logic separated in `AlertCenterHelper`
  /`AuditChainHelper`/`SoftwareLicenseHelper`/`PlaybookHelper`/`PdfExportHelper`; UI in
  `NotificationAuditPanel` /`SoftwareLicensePanel`/`PlaybooksPanel`.
- Suggested commit: `Preview_1.0.3_Remaining alerts audit license PDF playbooks` .

### Remaining-features Batch R1 — Diagnostics profiles, GPU/peripherals, scan-history timeline, sensor strip (pending CI + Windows smoke test)

- Diagnostics tab 1 becomes **Profiles: Quick / Full / Stress** (Full adds GPU inventory + GDI+ 2D render smoke
  + peripheral presence; Stress = 60 s CPU + 2 GiB RAM x3 + 512 MiB disk behind a thermal warning, cancellable,
  classified results); new tabs **5 GPU & 2D Render** (`Win32_VideoController` name/driver/reported AdapterRAM
  with uint32 under-report warning
- offscreen GDI+ smoke explicitly NOT GPU stress) and **6 Peripherals** (WMI/PnP presence for
  keyboard/mouse/audio/printer/camera with no media capture, guided keyboard/mouse click test area, 880 Hz
  `Console.Beep` tone with operator Heard/Not Heard record).
- Logic separated in new `GpuPeripheralDiagnosticsHelper.cs` .
- New unified **scan-history timeline** (`ScanHistoryStore.cs`,
  `%APPDATA%\AIO_Tools_ITHelpdesk\scan-history.json` , cap 1000, titles/counts only, URL-redacted, best-effort
  recording) hooked into diagnostic suites, YARA scan completion, and ISO report generation; Dashboard &
  History tab 3 shows it with type/date filters + CSV export.
- Dashboard live tab gains an honest **sensor strip**: GPU + battery probed, temperature via Overview
  (disk/ACPI when exposed else N/A), fan/GPU-utilization/GPU-temperature N/A with reasons, never estimated.
- Suggested commit: `Preview_1.0.3_Remaining diagnostics profiles scan timeline` .

### v1.0.3 Packaging — published exe rename `AIO_Helpdesk_<Version>.exe` (owner convention, pending CI packaging run + Windows smoke test)

- Packaging only: csproj/assembly/project unchanged, MSBuild still produces `Optimizer.exe` .
- `scripts/package-release.ps1` now stages `AIO_Helpdesk_1.0.3.exe` + `AIO_Helpdesk_1.0.3.exe.config` (config
  renamed to follow the exe, as .NET Framework loads `<executable name>.exe.config` beside the exe — Microsoft
  Learn verified) into `AIO_Helpdesk_1.0.3.zip` ; `SHA256SUMS.txt` lists the published names; YARA `tools/` +
  `rules/` + template validation unchanged.
- Version is validated `X.Y.Z` with `version.txt` as the single source of truth: CI `-Version` /release tag
  (leading `v` stripped for file names, e.g.
- `v1.0.3` -> `AIO_Helpdesk_1.0.3.zip` ) must match `version.txt` or packaging fails; ZIP leaf name is
  enforced.
- `build.yml` artifact is now `AIO_Helpdesk_<Version>` containing `AIO_Helpdesk_<Version>.zip` ; `ci.yaml`
  release asset is `AIO_Helpdesk_<Version>.zip` (was `Optimizer-Release.zip` / `AIO-Tools-ITHelpdesk-<tag>.zip`
  , tag format was `X.X` ).
- Runtime audit: scheduled tasks, YARA engine/rules lookup, `config.js` , single-instance mutex, elevation
  relaunch and quarantine/secure-erase self-paths already resolve from the running process/app base directory;
  the one hard-coded fallback (`ScheduledReportHelper.CurrentExePath` -> `Optimizer.exe` , used by both weekly
  tasks) now falls back to `AppDomain.CurrentDomain.FriendlyName` .
- Backward note: older ZIPs contained `Optimizer.exe` ; re-create weekly tasks from the renamed exe after
  upgrading.
- Unverified: CI packaging run, renamed exe launch + config load, scheduled-task create/run from the renamed
  exe.
- No commit/push/build claim by the agent; suggested commit name
  `Preview_1.0.3_Rename published exe AIO_Helpdesk version` .

### v1.0.3 Batch 5 — Modern Overview dashboard, health score + severity live view (ROADMAP §6 item 5, pending CI + Windows smoke test)

- New **Overview / Tổng quan** home tab inserted first and selected at launch (`Controls/OverviewPanel.cs`,
  logic/scoring in `OverviewHealthHelper.cs` , EN/VN sidebar labels; Dashboard & History unchanged): admin
  badge (WindowsPrincipal), Quick Cleanup navigating to Cleaner, Refresh, Pause/Resume, last-read/live
  timestamps
- summary strip Machine/OS/CPU/RAM/Disk/GPU/Battery/System-drive (physical cores vs logical threads, RAM sticks
  + GiB, disk model/interface/GiB-primary with decimal GB stated once, GPU name/driver, battery
  %/wear/charging, C: free/total)
- health score 0-100 with grade, printed deductions (shutdowns 30 d, C: free <15/<10%, SMART/disk health,
  battery wear, driver problems excl. disabled/not-connected, RAM pressure, exposed temperature, disabled TPM)
  and explicit not-counted list (temperature/TPM/SMART/battery/fan/GPU-utilization when not exposed - no
  invented sensors)
- PASS/WARN/CRIT/INFO health cards (CPU/RAM/Disk/C:/Battery/Drivers); 1 s live bars CPU %/temperature/RAM
  %/reported clock/disk MB/s+busy/battery with hatched warn/crit zones and green-cyan vs amber-red gradients;
  60-sample dual charts (CPU+clock; temperature+RAM+disk) with legends and gaps for missing sensors.
- Reuses Dashboard `LiveMonitor` , deduplicated Indicium collectors, Diagnostics SMART/battery sources,
  DeviceDriver health; temperature disk-sensor (`MSFT_StorageReliabilityCounter`) then ACPI thermal zone
  (labelled not CPU-core) else honest "—"; Obsidian dark + light-theme Palette respect, responsive
  wide/medium/narrow wrap, ellipsis+tooltips, EN+VN beginner hovers.
- No commit/push/build claim by the agent; suggested commit name
  `Preview_1.0.3_Modern Overview health score severity dashboard` .

### v1.0.3 Batch 4 — Secure Erase / Media Sanitization, NIST SP 800-88 (ROADMAP §6 item 4, pending CI + Windows smoke test)

- New **Secure Erase** tab (`Controls/SecureErasePanel.cs`, logic in `SecureEraseHelper.cs` , EN/VN sidebar
  labels).
- Categories verified against the NIST primary source (SP 800-88 Rev.
- 1 Clear/Purge/Destroy + verification/documentation; Rev.
- 1 withdrawn 2025-09-26, superseded by Rev.
- 2, categories carry over - stated in-panel).
- **Decide tab:** EN+VN classification, HDD/SSD/NVMe/USB media advice, decision helper, beginner warnings
  (backup, recovery impossible, legal hold, SSD wear).
- **Implemented Clear only, never one-click:** file/folder overwrite (preview count/size, incomplete preview
  blocks erase, 1 NIST pass or optional 3, zero/random pattern, `Flush(true)` , sampled read-back verification
  with failure keeping the file, rename+truncate+delete, progress/cancel, locked files reported) with
  Windows/Program Files/app/records/drive-root/profile-root/link/UNC refusal at preview and per file
- bounded free-space wipe on a non-system drive only (system drive refused, ≥1 GiB/5% reserve rechecked,
  cleanup in `finally` ).
- **Guidance only, labelled:** SSD/NVMe Purge via manufacturer/BIOS Secure Erase/Sanitize, BitLocker
  crypto-erase conditions, Destroy via certified service; no disk/partition erase code exists.
- **Certificate:** JSON+TXT+HTML sanitization record in `%APPDATA%\AIO_Tools_ITHelpdesk\secure-erase\`
  (target/media, serial or honest N/A, class/method/passes/pattern/verification/operator/timestamp, record
  SHA-256) + Certificates tab export + Batch 1 audit entry; operator-attested records for external
  Purge/Destroy marked not app-executed/verified.
- Typed confirmation + acknowledgement + double confirm precede every erase.
- Test only with dummy files in a VM.
- No commit/push/build claim by the agent; suggested commit name
  `Preview_1.0.3_Secure Erase NIST 800-88 wizard certificate` .

### v1.0.3 Batch 3 — Browser-extension audit + MFA/account posture (ROADMAP §6 item 3, pending CI + Windows smoke test)

- New **Browser & Account Security** tab (`Controls/BrowserAccountSecurityPanel.cs`, logic in
  `BrowserAccountPostureHelper.cs` , EN/VN sidebar labels).
- **Browsers & Extensions (strictly read-only; profiles never modified, cookies/passwords/history never
  read):** Chrome/Edge via App Paths + `%LOCALAPPDATA%\…\User Data\*\Extensions\*\*\manifest.json` (newest
  version folder per ID, localized `__MSG_` names resolved), Firefox via
  `%APPDATA%\Mozilla\Firefox\Profiles\*\extensions.json` incl.
- MSIX location (fields verified against Chrome/Edge/Mozilla primary docs; Firefox granted permissions and
  Chromium enabled state honestly not assessed).
- **LOW / REVIEW / HIGH-ATTENTION** badges are EN+VN review prompts from observed flags (broad host access,
  sensitive permissions, no `update_url` , Manifest V2, 2+ years stale, Firefox non-AMO/unknown source), never
  malware verdicts; caps + locked/corrupt tolerance, search/badge filter, async refresh, CSV export.
- **Accounts & Sign-in:** `Win32_UserAccount` local users (RID 500/501 kind, disabled/lockout/password flags),
  Administrators via `Win32_GroupUser` + SID `S-1-5-32-544` , password/lockout policy via `NetUserModalsGet`
  0/3 (no shell/locale parsing).
- **Honest limits:** Microsoft-account vs pure-local not reliably distinguishable (`LocalAccount=True` covers
  both), cloud MFA not verifiable locally, Windows Hello/PIN/biometric **not verifiable from this app**
  (documented probe is WinRT/UWP, unavailable to .NET 4.8 WinForms; no registry guesses) — EN+VN Guidance tab
  covers MFA/Hello/separate-admin/extension hygiene.
- No commit/push/build claim by the agent; suggested commit name
  `Preview_1.0.3_Browser extension MFA account posture` .

### v1.0.3 Batch 2 — Detailed CIS checklist (ROADMAP §6 item 2, pending CI + Windows smoke test)

- Extends the existing 19-control engine (`CisBenchmarkHelper`/`CisBenchmarkPanel`, no duplicate engine, no new
  files/csproj change): per-item name/category/level-profile/**PASS-FAIL-N/A** badge (N/A = service not
  installed or probe error, excluded from the denominator, never PASS — report §3/assessment updated to the
  same semantics), risk, **expected vs actual**, score weight, and a separated `CisCheckDetail` metadata
  catalog keyed by the existing check IDs (19/19) with plain-language **meaning + blind-tick risk (what may
  break: Spooler/printing, SMBv1/NTLMv1 legacy devices, Remote Assistance vs RDP/Quick Assist,
  telemetry/Insider, screen-lock/kiosk) in EN + VN**
- unknown items fall back to an honest generic warning.
- **Score methodology printed in-panel:** PASS / applicable × 100 with Level 1 (18 items) and Level 2 (1 item)
  sub-scores and **equal per-item weight**, because the app data records no CIS scored/not-scored flag or
  pinned Benchmark version (verified CIS profile definitions: Level 1 = base/prompt, Level 2 =
  defense-in-depth/can adversely affect — cisecurity.org Benchmarks FAQ
- no CIS IDs/scores invented, 19-control subset not the full Benchmark).
- Filters by status/level/category + search (checked state survives filtering), **bulk apply limited to the
  safe Level 1 + Low-risk subset** (checked Medium/High/L2 items are skipped and reported, never blind-ticked),
  **per-item apply** with explanation confirmation for risky items, restore-point prompt (verified create /
  continue without / cancel via Batch 1 `TweakUndoHelper` ), post-apply re-probe verification, **per-item
  restore** to the recorded Windows default (honest limit: not an exact before-value snapshot), audit entries
  for apply/restore.
- No commit/push/build claim by the agent; suggested commit name
  `Preview_1.0.3_Detailed CIS checklist score meaning risk restore` .

### v1.0.3 Batch 1 — Global Restore Default / undo + restore point (ROADMAP §6 item 1, pending CI + Windows smoke test)

- New **Restore & Undo** tab (`Controls/RestoreUndoPanel.cs`, logic in `TweakUndoHelper.cs` , toggle
  application stays in `MainForm` ).
- **Undo history:** a recorder subscribed after each of the 69 tweak toggle handlers (last-known-state
  comparison, so confirmation-cancelled switches like System Restore / Uninstall OneDrive record no false
  change) stores timestamp/tweak/category/OFF-ON before->after in
  `%APPDATA%\AIO_Tools_ITHelpdesk\tweak-undo-history.json` (atomic write, 500 cap, no secrets)
- Undo Selected / Undo All replay the existing inverse handler, verify the switch actually moved, mark entries
  undone, and report partial failures honestly (entries stay recorded).
- Honest limit: only toggle state is snapshotted — the toggle mechanism exposes no raw registry/service
  before-values; pre-feature, silent-template and external changes have no entry.
- **Global Restore Defaults:** preview of every ON tweak, two confirmations, turn all OFF with per-tweak
  results, optional CIS defaults via existing `CisBenchmarkHelper.RestoreControlDefault` ; does not uninstall
  apps/delete files/undo Execution Control.
- **System Restore Points:** list by enumerating `SystemRestore` instances in `root\default`
  (CreationTime/Description/SequenceNumber/EventType/RestorePointType — the `Get-ComputerRestorePoint` objects;
  no `GetRestorePoints` method exists), create via the existing CIS `CreateRestorePoint` (`MODIFY_SETTINGS`=12,
  `BEGIN_SYSTEM_CHANGE` =100, Microsoft Learn verified incl.
- Checkpoint-Computer/Get-ComputerRestorePoint/RESTOREPOINTINFO/SRSetRestorePoint throttle) and verify against
  the list, so the Windows 8+ 24-hour skip and System-Protection-off failures are reported honestly instead of
  as success.
- Audit entries for every undo/global-restore/restore-point action (incl. from the CIS tab), beginner
  explanations + EN/VN hovers, `restoreUndoTab` label in EN/VN + Translate fallback, csproj includes.
- No commit/push/build claim by the agent; suggested commit name
  `Preview_1.0.3_Global Restore Default undo restore point` .

### v1.0.3 Batch 0 (docs/version only, 2026-12-19)

- Local backup of the 1.0.2 baseline created before any edit; `version.txt` bumped `1.0.2` -> `1.0.3` ,
  `Optimizer/Properties/AssemblyInfo.cs` Assembly/File version `1.0.0.0` -> `1.0.3.0` and
  `Optimizer/Optimizer.csproj` ApplicationVersion `1.0.0.*` -> `1.0.3.*` (both were stale at 1.0.0, now
  consistent with `version.txt` ).
- ROADMAP §6 records the owner-selected v1.0.3 scope, in-progress: (1) Global Restore Default / undo + restore
  point, (2) Detailed CIS checklist, (3) Browser-extension audit + MFA/account posture, (4) Secure Erase /
  Media Sanitization (NIST SP 800-88, design-first, high risk, never one-click), (5) Modern Overview dashboard
  (incl.
- GPU/temperature/fan/battery tiles, honest N/A).
- WAITING_LIST §1.4/§1.6/§1.8/§3/§4 marked MOVED TO v1.0.3 — IN PROGRESS; all other items stay WAITING.
- GitHub Release notes draft prepared at `RELEASE_NOTES_1.0.3_DRAFT.md` (DRAFT only).
- No feature code in this batch; no commit/push by the agent.

### Waiting List (docs only, owner-filtered 2026-12-19)

- New `WAITING_LIST.md` (linked from README Documentation Index
- `ROADMAP.md` §5 points to it and supersedes the older screened list in ROADMAP §4 where they overlap):
  remainders only, integrated work marked DONE (hardware inventory rework, pending CI) / PARTIAL (diagnostics,
  dashboard, history, CIS, ISO report, cleaner, quick-fix, drivers) with only the missing remainder queued,
  each item with priority suggestion + risk/effort note + dependency. §1 local core remainders (GPU/peripherals
  test + Quick/Full/Stress profiles, browser inventory/extensions + local-account policy UI, restore-point
  list/create + scan-history timeline, Dashboard GPU/temperature/fan/battery tiles with honest N/A,
  notification center + opt-in threshold alerts, extension audit + MFA/account posture, signed append-only
  local audit log, Secure Erase/Media Sanitization per NIST SP 800-88 design-first/high-risk/never one-click,
  license-key where legally/technically readable + unused-software hints + UI tab, PDF export
  guidance-or-library decision, guided remediation playbooks with rollback); §2 future cloud plan only (Fleet
  Inventory Sync, signed/admin-approved/audited Remote Policy/Script Push, Alert Forwarding, Device Grouping +
  basic RBAC, Central Audit Log); §3 CIS Win11 remainder (full checklist, score/level, plain-language meaning
  per item, blind-tick warning, expected vs actual, safe-apply, per-item restore); §4 Restore Defaults
  remainder (global tweak undo, snapshot before change, one-click rollback, restore-point integration); §5
  Drivers remainder (per-device versioned backup/restore polish, encrypted Wi-Fi export/restore, basic
  audio/Wi-Fi/LAN/display install with license/size-gated bundling or official links, install/remove buttons,
  signature verification).
- EN primary + VN summary.
- Nothing implemented by this entry; no version bump

### Knowledge Wiki + detailed hover text in DE/FR/ES/PT (Batch F items 17-18, pending CI + Windows language-switch smoke test)

- **Item 17 (KFR-01 owner-approved):** new `01_Knowledge_Wiki/` inside the repo (index `README.md` + 8 entries:
  YARA Scanner, Dashboard & History, Hardware Diagnostics, Report & Dispatch hardening/DPAPI/delivery, Asset
  inventory/diff/schedule, ISO comprehensive report standards mapping, YARA quarantine/rule-pack/scheduled
  scan, Network public IP/speed/WoL/history), each with purpose, how it works, safety/privacy, troubleshooting,
  verified references (Microsoft Learn/YARA docs
- ISO/CIS/NIST labelled as in Batch G), beginner + technical layers, EN primary + VN summary, honest
  limitations (speed test user-URL, ISP unavailable, posture score internal methodology).
- Entries are ~950-1,170 words, below the KFR-02 1,500-word floor - expansion still owed, no padding added.
- `PROJECT_INSTRUCTIONS.md` historically pointed to `../../../01_Knowledge_Wiki/` (did not exist when checked);
  owner to confirm in-repo location.
- `01_OriginalSourceCode/` untouched.
- **Item 18:** `Optimizer/TweakDescriptions.cs` gains complete detailed What/ON/OFF/Caution catalogs for
  German, French, Spanish and Portuguese (69 entries each, caution set identical to EN; now 6 languages x 69 =
  414) and `Apply` maps DE/FR/ES/PT language codes to them
- the other 22 UI languages keep their existing short translated tip (fallback intact, `catalog == null`
  returns) pending quality/native-reviewed catalogs - completeness per language over partial coverage.
- No i18n JSON changed (existing files use literal newlines in strings, Newtonsoft-lenient, pre-existing;
  strict-JSON validity not claimed).
- No new files in csproj (existing include), no version bump.

### Network public IP, speed test, Wake-on-LAN & scan history (Batch E items 14-16, pending CI + Windows smoke test incl. WoL to a real device)

- New Toolbox tabs 6-9, logic separated in `NetworkExtrasHelper.cs` , beginner hover text, async/cancellable.
- **Item 14 Public IP:** opt-in button only (never auto on tab open) with privacy note; HTTPS (TLS 1.2+, 10 s
  timeout, 4 KB cap, no redirects, strict parse) to ipify `api.ipify.org` (official site documents
  plain-text/`?format=json` public IP) with Cloudflare `cloudflare.com/cdn-cgi/trace` fallback (official docs
  show `ip=` /`colo=`/`loc=` key=value); source + timestamp shown, graceful combined failure message
- ISP/organization is not in either documented response, so it is stated as not available, never guessed.
- **Item 15 Speed test (partial by design):** latency (4x ICMP ping to the download host, honest not-available
  when ping is blocked) + download timing against a user-entered test-file URL (https preferred, no credentials
  in URL, 5/10/25 MB cap, 35 s timeout, progress + cancel, data-usage confirmation showing approximate MB, Mbps
  + plain-language meaning + method notes)
- upload only against an optional user-entered POST URL (incompressible random payload, 10 MB cap, progress),
  otherwise reported not measured.
- Cloudflare `speed.cloudflare.com/__down` /`__up` are deliberately not hard-coded: Cloudflare Network Quality
  docs require an `Authorization: Bearer` token on every request (private beta/authorized clients), so no
  verified no-key speed endpoint exists to bundle.
- **Item 16 Wake-on-LAN + scan history:** 102-byte magic packet (6x 0xFF + MAC x16) via UDP broadcast port 9
  (configurable), MAC validation/normalization (colon/hyphen/dot/bare, multicast/broadcast rejected), subnet
  broadcast pre-filled from the active adapter, saved devices add/remove/send persisted non-secret in
  `%APPDATA%\AIO_Tools_ITHelpdesk\wol-devices.json` (cap 100, atomic write, last-sent time), beginner
  BIOS/adapter/wired-LAN guidance, sent != woke wording.
- Finished Network Monitor LAN scans (not cancelled) persist timestamp/subnet/IP/MAC/hostname/vendor/latency to
  `%APPDATA%\AIO_Tools_ITHelpdesk\scan-history.json` (last 30 scans, atomic write, save failure never breaks
  the scanner) with Toolbox history view (scan list + device list), CSV export and clear

### YARA quarantine, rule-pack update & scheduled scan (Batch D items 11-13, pending CI + Windows smoke test)

- **Quarantine:** Findings gains Quarantine Selected File (strong confirmation, match = indicator not proof)
  moving the file to `%APPDATA%\AIO_Tools_ITHelpdesk\quarantine` with `.quarantine` suffix + JSON metadata
  (original path/SHA-256/rule/time/size), hash verified before/after, never overwrites, locked files roll back
  honestly (no force-kill), Windows/Program Files/running-exe paths refused, local `quarantine-audit.json`
- new Quarantine tab with hash-verified Restore (never overwrites) and double-confirmed permanent delete.
- **Rule-pack update:** import ZIP/folder with `manifest.json` (name/version/SHA-256 per file) - hashes
  verified, manifest must list exactly the rules present, rules must compile (probe validation) before
  installing into `rules\` , path-traversal/non-rule-payload/size-cap rejection (ZIP 50 MB, rule 10 MB, 500
  entries, 100 MB total
- `ZipArchive` from the already-referenced `System.IO.Compression` , no `ZipFile` /`FileSystem` assembly),
  previous rules backed up under `%APPDATA%` (local only) with Rollback, optional user-entered HTTPS URL +
  expected ZIP SHA-256 (no built-in URL, no auto-download).
- **Scheduled scan:** weekly Task Scheduler task (schtasks pattern/flags reused from Batch C, Microsoft Learn
  verified, `/it` logged-on only, no password stored) running new silent `Optimizer.exe /yarascan` (before
  single-instance mutex; Downloads + Startup recursive, all `rules\` + bundled `tools\yara64.exe` ; JSON+HTML
  results in `%APPDATA%\AIO_Tools_ITHelpdesk\yara-scans`
- summary dispatched via Batch B delivery log/retry only on matches/errors; exit codes 0 clean / 4 matches / 3
  dispatch failed-queued / 1 could not run).
- Logic separated in `YaraQuarantineHelper.cs` / `YaraRulePackHelper.cs` / `ScheduledYaraScanHelper.cs` ,
  classified tabs + beginner hover text in `YaraScannerPanel`

### Comprehensive ISO system report (Batch G, pending CI + Windows smoke test + browser/print render)

- HTML export rebuilt as a standards-based system report with ISO sections first: cover/executive summary
  (Batch C asset ID, collector version, timestamp+timezone, posture score with methodology, top
  risks/recommendations, redaction state, SHA-256 over the canonical payload of all sections with redaction
  applied before digest) + Vietnamese summary
- ISO/IEC 27001:2022 Annex A assessment table (Pass/Partial/Fail/Not Assessed, never fake Pass, disclaimer:
  mapping aid not certification); ISO/IEC 27005-style risk register
  (asset/threat/vulnerability/likelihood/impact) derived only from real findings; CIS Benchmark per-check
  expected-vs-actual detail
- asset inventory with NEW installed-software collector (registry uninstall keys HKLM/HKCU 64/32-bit views,
  deduped, capped with total), Win32_QuickFixEngineering hotfixes and drivers; processes (publisher text
  unverified, signer not claimed)/services/startup/scheduled tasks (schtasks CSV names/status); network
  adapters/listening ports with owning PID/firewall/Wi-Fi profile names only (passwords never collected)
- security posture (Defender MSFT_MpComputerStatus, AV, BitLocker, Secure Boot/TPM, UAC, local accounts/admins,
  execution control, YARA renumbered to §7.4, standalone YARA export unchanged); reliability/health (history,
  SMART/battery diagnostics, no stress test); prioritized recommendations roadmap; Batch C change diff
- methodology/limitations appendix with standards mapping (27001/27002/27005/20000-1, NIST CSF 2.0/SP 800-53
  and CIS v8 labelled frameworks, no CVSS claim).
- UX: sticky TOC, print CSS with page breaks and auto-expanded details, collapsible tables, status badges,
  inline SVG/CSS charts, table filter, plain-language section intros, fully self-contained offline (no external
  JS/CDN).
- Separated layers `SystemReportCollectors.cs` / `SystemReportAssessment.cs` / `SystemReportHtmlRenderer.cs` ,
  `AuditReportGenerator` orchestrates; async generation with progress in Report & Dispatch, per-collector
  timeouts with honest not-collected notes; dispatch, delivery log/retry, DPAPI, redaction and silent
  `/sendreport` unchanged

### Fix CS0219 unused `storageFound` variable (CI failure on pushed commit #24)

- `HardwareDiagnosticsHelper.DiskSmart()` assigned `storageFound` but never read it, failing MSBuild under
  TreatWarningsAsErrors; the flag now gates an honest Info "not exposed" row when `MSFT_PhysicalDisk` returns
  no disks

### Asset management (Batch C items 8-10, pending CI + Windows smoke test incl. real schtasks create/query/delete)

- New **Asset & Schedule** tab in Report & Dispatch with classified sub-tabs: **Asset Inventory** (stable asset
  ID = SHA-256 of hostname+serial from `Win32_BIOS.SerialNumber`
  /`Win32_ComputerSystemProduct.IdentifyingNumber`, short form shown, hostname-only honestly labelled when
  firmware serial is a placeholder/missing
- editable assigned-user/department persisted as non-secret `%APPDATA%\AIO_Tools_ITHelpdesk\asset-profile.json`
  ; collector version, timestamp+timezone, hardware/software/security summary reusing deduplicated
  Indicium/CIS/health collectors; async collect with progress; companion **JSON/CSV export** respecting Batch B
  redaction for serials/usernames/IPs, MACs included
- installed-software list explicitly not collected yet - Batch G); **Change Diff** vs stored snapshot
  (`asset-snapshot.json`, raw serial never stored) across Identity/Hardware/Software/Security/Network with
  first-run baseline message, volatile free-space excluded, redaction-aware diff text export (HTML
  report/digest unchanged; weekly silent report notes only the change count)
- **Weekly Schedule** via `schtasks.exe` child process (no shell, individually quoted args, System32 absolute
  path, 30 s timeout; flags verified on Microsoft Learn: `/create /sc WEEKLY /d /st /it /rl HIGHEST /f` ,
  `/query /fo LIST /v` , `/delete /f` ) running new silent `Optimizer.exe /sendreport` switch (handled before
  single-instance mutex/UI
- generates + dispatches to enabled+valid channels via Batch B delivery log/retry queue, retries due
  deliveries, refreshes asset baseline; exit codes 0/3/2/1 documented).
- No password stored (`/it` logged-on only, skipped weeks documented), `/rl HIGHEST` required by the
  `requireAdministrator` manifest, strong confirmation with exact command for create/remove, task status query
  in UI.
- Logic separated in `AssetInventoryHelper.cs` + `ScheduledReportHelper.cs` , UI in
  `Controls/AssetSchedulePanel.cs` with beginner hover text

### Report & Dispatch hardening (Batch B items 4-7, pending CI + Windows smoke test with safe test channels)

- Per-channel **Validate (no send)** + **Test Send** with `CONFIGURED` /`INVALID`/`MISSING` badges and per-tab
  result (test = one labeled `[TEST]` message, no audit data, secrets masked; Telegram chat ID shape tightened
  to numeric/@channel); **delivery log + offline retry queue** persisted in
  `%APPDATA%\AIO_Tools_ITHelpdesk\delivery-log.json` (channel/time/status/sanitized error only, no secrets, no
  report body
- failed report sends queue with 1/2/4/8-min backoff capped at 5 attempts, auto-retry when due while the panel
  is open, manual retry/clear in the new Delivery Log tab, survives restart, retry re-reads the local HTML
  artifact; test sends are logged, never queued)
- **DPAPI secret protection** (`ProtectedData` CurrentUser, new `System.Security` reference) - Save encrypts
  webhook URLs/bot tokens/SMTP password to `%APPDATA%\AIO_Tools_ITHelpdesk\protected-secrets.json` and blanks
  them in `config.js` , legacy plaintext `config.js` still loads with a warning and migrates on Save, explicit
  "Restore plaintext" rollback, DPAPI failure falls back to plaintext so no secret is lost
- **report redaction** toggles (mask IPs/usernames/Wi-Fi SSID+passwords/serials, privacy-first defaults all
  masked, persisted locally) applied before the SHA-256 digest with the redaction state printed in the report.
- Logic separated in `ChannelValidationHelper.cs` , `DeliveryLogStore.cs` , `SecretProtectionHelper.cs` ,
  `ReportRedactionHelper.cs` ; UI classified into channel tabs + Delivery Log + Privacy & Secrets with beginner
  hover text

### Dashboard Live Monitor fix (owner screenshot: giant empty rings, clipped labels, values stuck on "—" / "Sampling...")

- **Root cause:** the constructor sampled before the panel handle existed and `PanelUi.Ui` dropped the
  completion callback, so `_sampling` never reset and every later sample was refused; the gauge row was also a
  percent row, stretching cards to full window height.
- Fixed: `PanelUi.Ui` queues callbacks for `HandleCreated` instead of dropping them; sampling starts on
  handle/visibility/tab-show, ticks re-check visibility, warm-up re-baselines deltas (CPU/network/disk) with a
  quick second sample so values appear in ~0.5 s, Pause/Resume and 1/2/5 s interval apply immediately, and
  sampling errors surface in status + log.
- Gauge cards are now bounded (~302 px, 2×2 wrap under ~860 px) with zoned title/arc/value/detail/sparkline
  geometry, per-metric accents (CPU violet, RAM cyan, Disk amber/orange, Network green), gradient arcs shifting
  amber ≥75% / red ≥90%, colored sparklines with fill, accent card border/tint, and beginner hover
  explanations.
- System History range now auto-refreshes when changed; filter/CSV unchanged

### Hardware tab rework (owner Storage review)

- Fixed duplicate partitions (static volume/adapter/peripheral lists now cleared per query + dedupe by volume
  DeviceID; identical CPUs grouped, NICs/peripherals deduped; Save/Copy duplicate-free); partition cards with
  drive letter + volume label + filesystem and Used/Free % bars (amber <15% free, red <10%); consistent GiB
  units (decimal GB shown once in disk summary)
- real disk model/interface (NVMe/SATA/USB/virtual from MSFT_PhysicalDisk BusType) + firmware/serial; friendly
  SMART "not exposed by this disk/bus" wording; colored PASS/INFO/WARN/FAIL badge chips; SSD
  temperature/wear/power-on hours/uncorrected errors via MSFT_StorageReliabilityCounter when exposed
- per-tab summaries (Overview/CPU/RAM/Graphics/Network/Battery), RAM slot/part details, GPU driver
  version/date, NIC link speed; Measure speed / Quick SMART buttons jump to Hardware Diagnostics

### Network Toolbox (new Toolbox tab beside Ping/DNS)

- Classified beginner tools with detailed hover explanations, async + cancellable: Overview
  (adapters/IP/gateway/DNS + shortcuts to Network Monitor LAN/Wi-Fi/Connections), Traceroute (TTL hop list with
  latency), DNS Lookup (A/AAAA/CNAME via System.Net.Dns
- MX/TXT/NS via nslookup child process, no shell, quoted args, timeout), Port Checker (TCP connect with
  timeout), Quick Fix (Flush DNS, DHCP renew, Winsock/TCP-IP reset behind confirmation + restart warning).
- Logic separated in `NetworkToolsHelper.cs` , UI in `Controls/NetworkToolsPanel.cs`

### UI Pass 2 (owner screenshot feedback)

- **UWP Apps renamed to Uninstall Software** (subtitle: Remove Microsoft Store (UWP) apps you do not need;
  internal names unchanged); Apps tab larger fonts (search/category/app cards); app logo redrawn in code as an
  original white mask with red accents on a dark rounded square (`Theme/LogoArt.cs`, no downloaded artwork;
  exe/taskbar `optimizer.ico` unchanged, follow-up)
- Cleaner rebalanced (category column 44%, larger category/checkbox fonts, right summary shows guidance +
  selected count before Analyze); detailed tweak hovers now **69 EN + 69 VN** (Windows 11/Advanced VN
  completed)

### DashboardPanel (Monitoring / Observability)

- Real-time CPU/RAM/Disk/Network arc gauges with sparklines (locale-independent Win32 sampling, disk counters
  degrade to N/A) + system history timeline from `Win32_ReliabilityRecords` and Event Log (app crashes/hangs,
  BSOD, unexpected shutdowns 41/6008, updates) with category filter and CSV export

### YaraScannerPanel (Security / Threat Triage)

- Dedicated YARA Scanner menu with safe `yara64.exe` CLI integration (`-N`/`-a`/`-z`, capped threads, quoted
  arguments, timeout + cancellation), `rules/*.yar` rule-pack management with import and syntax validation,
  folder/Downloads/Temp/Startup/process-memory scans, SHA-256 findings, standalone HTML export, and automatic
  attachment as Section 7 of the ISO/IEC 27001 audit report

- **Release ZIP Packaging** - CI now packages `Optimizer.exe` with bundled `tools/yara64.exe` , `rules/` ,
  `LICENSES/YARA-COPYING.txt` , `tools/yara-release.json` , and `SHA256SUMS.txt` ; the pinned official YARA
  4.5.5 win64 asset is SHA-256 verified in CI and the binary is not committed to git

### DiagnosticsPanel (Hardware / Core Diagnostics)

- Quick Test sweep plus classified CPU/RAM stress (verified workloads), disk SMART/health (`MSFT_PhysicalDisk`,
  `MSStorageDriver_FailurePredictStatus` ) and sequential speed test, network latency/DNS timing, and battery
  wear %; shared classified results table with CSV export

- **Architecture** - Phase 2 code is separated per module (helper = data/tests, panel = UI only, shared
  `PanelUi` factory/gauge) so each feature can be troubleshot independently

### UI Layout Polish (owner screenshot feedback)

- Tab headers auto-size to full titles with accent selected highlight (`MoonTabs` Normal mode + padding,
  `PivotStrip` ); larger body/list/tab fonts; list last column stretches full width (no unthemed white strip);
  **Application Config renamed to Report & Dispatch** with per-channel icon tabs
  (Teams/Slack/Discord/Telegram/Email) and full-width form layout
- **Hardware** reworked from one long tree into grouped tabs (Overview/CPU/RAM/Storage health/Graphics &
  Board/Network & Devices/Battery & Power, boot time + uptime, Save/Copy)

### Detailed Tweak Hover Explanations

- Hovering a tweak toggle (450 ms) shows a structured beginner tip (What it does / When ON / When OFF /
  Caution, accent section headers, 460px, screen-edge clamped; click pins it) from central catalog
  `Optimizer/TweakDescriptions.cs` : 69 tweaks in EN (General + Windows 11 + Advanced/Privacy), 16 General
  tweaks in VN, other languages keep short translated tips; security toggles warn what protection is lost

### Status

- Implemented on top of the v1.0.2 baseline; owner confirmed the feature set temporarily stable on 2026-12-18
  (CI errors CS0160 and YARA template validation fixed and logged in PROJECT_INSTRUCTIONS.md); pending Windows
  10/11 smoke test from the packaged ZIP before any version is confirmed

## [1.0.2] - 2025-12-18

- **Network Scanner & Monitoring** - Local IP range scan, device discovery, ARP table monitoring, DNS cache
  viewer/flusher, port scanner per device, service detection, vulnerability hints, network topology map
- **Network Monitoring & Visibility** - Real-time network adapter monitor, active connections viewer
  (netstat-like), listening ports scanner, ARP table monitor, DNS cache viewer/flusher, bandwidth usage per
  process, wireless signal/channel analyzer
- **Local Network Scanner** - Advanced network scan similar to Advanced IP Scanner: device identification (MAC
  OUI lookup, NetBIOS, mDNS, SNMP), online duration tracking, device details panel (IP, MAC, hostname, vendor,
  OS, open ports), network topology map, new device alerts, offline device detection
- **Admin Device Information** - Device name/hostname, manufacturer/vendor (MAC OUI lookup), MAC address, IP
  address (IPv4/IPv6), OS fingerprinting, open ports & services, uptime/online since, last seen, RTT, WiFi
  signal strength, channel/frequency, SSID/BSSID, DHCP lease info
- **Language Support** - English default, Vietnamese (Tiếng Việt) switchable in Options
- **Personalized Branding** - AIO Tools IT Helpdesk branding, custom logo placeholder, contact info (Nguyen The
  Phuong, phuong.nguyenxnk@gmail.com, WhatsApp: 0968677889), crypto donation section
- **Antivirus False Positive Solutions** - Added comprehensive free solutions section to README
- **Network Scanner Documentation** - Added detailed documentation for v1.0.2 network features

## [1.0.1] - 2025-12-15

- **Baseline release** - AIO_Tools_ITHelpdesk rebranded from Optimizer
- **Execution Control** - Block extensions (.ps1, .vbs, .js, .bat, .cmd...), interpreters (powershell, cmd,
  wscript, cscript, mshta), LOLBins (certutil, bitsadmin, msbuild, installutil, regsvr32, rundll32)
- **Multi-channel Report Delivery** - Teams, Slack, Discord, Telegram, Email (SMTP) with capability-gated UI
- **ISO 27001:2022 Audit Report** - HTML generator with SHA-256 digest, policy compliance tracking
- **Application Config Panel** - 5-tab UI (Teams, Slack, Discord, Telegram, Email) with real-time validation
- **config.js** - External configuration file (gitignored) for channel credentials
- **Silent Mode** - JSON template-driven automation (ProcessControl, Cleaner, Pinger, Hosts, RegistryFix,
  Integrator, Tweaks)
- **CI/CD Workflows** - Build (build.yml), Release (ci.yaml), SignPath signing (signpath.yaml) with dynamic
  solution discovery
- **ExecutionControlPanel** - User-customizable lists with Add Custom, Live Preview, HKCU Test Mode,
  Import/Export JSON
- **ReportDeliveryService** - Fixed CS0165 build error (unassigned 'reason' variable in 5 methods)
- **GitHub Actions** - Fixed hardcoded solution paths with dynamic recursive discovery
- **v1.0.0 tagged** - Git tag v1.0.0, baseline backup at _backup_v1.0.0/

+- **PROJECT_INSTRUCTIONS.md** - Applied MyLabs InfraOps Workspace rules to this project (KFR-01, KFR-02,
KFR-03, KFR-04, R18, R20, Plan→Act→Test→Review)

## [17.5] - 2026-12-14

- Fixed: Minor issue with the updater
- Improved: Performance upgrades

## [17.4] - 2026-12-13

- Fixed: TLS incompatibility now is skipped (Issue #644)

## [17.3] - 2026-12-12

- Improved: UI polishing and fixing performance issues
- Fixed: Issue #643 has been addressed

## [17.2] - 2026-11-29

- Improved: Use modern folder pickup dialog
- Improved: Bugs in Apps downloader tool

## [17.1] - 2026-11-24

- Improved: Various bug fixes and reliability improvements
- Removed: Completely removed the ability to disable Defender and Security on all Windows versions

## [17.0] - 2026-11-12

- New: Complete visual redesign with a modern Fluent look
- New: Theme engine with dark and light modes and accent color support
- New: Modern typography
- New: Startup items redesigned as cards with search, filtering
- New: Startup items now show and toggle their Task Manager enabled/disabled state
- New: Modern Apps are now listed and removed via the WinRT PackageManager API
- New: Disk Activity tool
- Improved: Apps feed links updated, discontinued apps removed
- Improved: Newtonsoft.Json updated to 13.0.4
- Removed: Safe-mode Defender disable/enable scripts (`/disabledefender`, `/restart=disabledefender` ,
  `/restart=enabledefender` , "Restart & Disable Defender" button and `DisableDefender` /`EnableDefender`
  template restart types), because they caused issues with Windows Security

## [16.7] - 2024-08-18

- New: Disable Edge and Chrome telemetry options now extends Manifest v2 support
- New: Enable Registry Periodic Backups
- Hotfix: Various UI bugs

## [16.6] - 2024-07-06

- New: System Variables editor in Integrator
- New: Disable Copilot + Recall feature
- New: Disable Phone Link suggestions
- New: Disable Microsoft Services ads showing as suggestions
- New: Indonesian and Croatian language added
- Hotfix: Malware Tool Removal excluded completely, because of false positives
- Improved: Localization updates
- Improved: Visual changes

## [16.5] - 2024-05-03

- New: Enable UTC time globally on Windows
- New: Disable Modern Standby feature on Windows 10/11
- New: Hide Search & Weather icons from taskbar
- New: Disable News & Interests
- New: Show all notification icons on taskbar
- New: Remove menus delay
- New: Vietnamese and Urdu languages
- New: Disable CoPilot AI now applies to Edge as well
- Improved: Localization updates
- Improved: Many quality-of-life changes
- Hotfix: Sorting deleting bug in Startup items (#489)

## [16.4] - 2023-12-29

- New: FAQ section link in Options
- New: Various performance improvements from code refactoring
- Hotfix: Rare bug when checking for update (#444)
- Hotfix: SmartScreen resets properly now (#453)
- Hotfix: Apps download folder is now by default empty to avoid issues
- Hotfix: Rare bug when fetching app feeds (#450)

## [16.3] - 2023-12-22

- New: Check for updates on launch option (#441, #423)
- New: Options for hiding Weather and Search in Restore Classic Windows Explorer (#447)
- Hotfix: Web search disable for all users (#427)
- Hotfix: Tweak options are now dynamically disabled properly (#431)
- Hotfix: Disable Automatic Updates does not break Store app install/update
- Hotfix: DPI scaling count fallback added

## [16.2] - 2023-10-28

- Regression: 'Remove Microsoft Edge' removed as an option due to too many false positives in VirusTotal

## [16.1] - 2023-10-21

- Hotfix: 'Reinforce policies' issues resolved (#401, #402)
- New: Completely 'Remove Microsoft Edge' option in Advanced Tweaks (cannot be reverted!)
- New: Selective tweaks for "Optimize Performance" and "Enhance Privacy" (#393, #374)

## [16.0] - 2023-10-14

- Hotfix: 'Reinforce policies' crash resolved (#400)

## [15.9] - 2023-10-14

- New: Disable CoPilot AI (in Windows 11)
- New: Fully translated into Bulgarian
- New: 'Reinforce policies' in Options re-applies your current enabled tweaks (#389)
- Hotfix: Crash on localized versions of Windows (#383)
- Hotfix: Various UI bugs
- Improved: Optimized images and assets
- Improved: Startup items detection

## [15.8] - 2023-08-26

- New: Fully translated into Nepali (thanks to chapagetti)
- New: You can now set custom DNS in Pinger, as well as from template
- New: Internal settings for controlling which tools to load
- Hotfix: Various UI glitches and localization updates

## [15.7] - 2023-08-19

- New: Change Windows default font in Integrator (#358)
- New: Template engine now runs on Windows Server 2008 or newer
- Hotfix: Rare crash bug in UWP apps loading
- Improved: Tab glitching resolved (#376)
- Improved: Disable Start Menu ads and Disable Store Updates
- Improved: Template engine changes regarding Hosts editing and logging

## [15.6] - 2023-07-22

- Hotfix: Crash on UWP load apps (#369 #370)

## [15.5] - 2023-07-22

- New: Fully translated into Persian/Farsi (thanks to https://github.com/MjavadH - MjavadH)
- New: RustDesk in Apps > Internet section
- New: Confirmation before restarting (#343)
- New: Include WWW CNAME prefix in Hosts
- Improved: Various localization updates
- Improved: Error logger now supports unhandled exceptions
- Improved: UI on low resolution displays
- Improved: Default app downloads folder set to user's downloads folder

## [15.4] - 2023-06-14

- New: Restore Classic Photo Viewer in Windows 10/11 (#342)
- Hotfix: Addressed various UI glitches

## [15.3] - 2023-05-18

- New: Automation engine by using reusable templates
  (https://github.com/nguyenthephuong/AIO_Tools_ITHelpdesk/blob/master/AUTOMATION.md)
- Hotfix: Various localization updates
- Hotfix: Rare bug in Cleaner, when choosing Mozilla Firefox
- Hotfix: Improvements on UI scaling

## [15.2] - 2023-05-11

- New: Disable or Reset svchost process splitting mechanism
- Hotfix: Rare crash when loading UWP apps
- Hotfix: Properly loading UWP apps in Windows 8/8.1 now
- Hotfix: Various localization updates

## [15.1] - 2023-04-23

- Hotfix: Disable Edge Discover now works properly
- Improve: Disable SmartScreen and Visual Studio Telemetry

## [15.0] - 2023-04-16

- New: Advanced Tab with extra tweaks. Use /unsafe to use this tab
- New: Disable HPET in Advanced
- New: Enable Verbose Login in Advanced
- New: Disable Edge Telemetry
- New: Disable Edge Discover bar
- New: Minor visual changes
- Hotfix: Hosts tab not loading in some occasions
- Hotfix: Various localization updates
- Removed: Classic Ribbon for Windows 11 because Microsoft dropped it
- Removed: Taskbar Size for Windows 11 because Microsoft dropped it
- Removed: Optimizer Insights telemetry service

## [14.9] - 2023-02-18

- New: Uninstall OneDrive is ONLY visible in UNSAFE MODE, for apparent reasons...
- New: Optimizer Insights collects - with great respect to privacy - every error the app produces for further
  investigation
- New: Of course, you can disable Optimizer Insights in Options
- New: Fully translated into Japanese (thanks to Yamada Hayao - https://github.com/Hayao0819 for Japanese
  translation) (#286)
- Improved: Minor code refactoring

## [14.8] - 2023-01-07

- New: Updated to .NET Framework 4.8 for better performance and support
- New: Added Restore all UWP apps
- Improved: Refactored command-line processor
- Hotfix: UWP uninstall confirmation message fixed (#281)

## [14.7] - 2022-12-24

- Hotfix: Theme color bug causing crash on launch

## [14.6] - 2022-12-17

- New: Disable Microsoft Store Updates
- Hotfix: Automatic/manual updates working again
- Hotfix: Disable NTFS Timestamp now retained after restart
- Removed: Disable Feature Updates

## [14.5] - 2022-11-26

- New: Fully translated into Ukrainian (thanks to Kirill Ermakov - https://github.com/kirill0ermakov) (#261)
- New: Disable Search service in General (#257)
- Hotfix: Weather not being enabled after resetting Classic File Explorer (#263)
- Hotfix: Domain will not be prefixed with www in Hosts Editor anymore (#259)
- Improved: Assets cleanup, reduced file size (#260)

## [14.4] - 2022-11-05

- Hotfix: Disabling Game Bar does not turn off Game Mode too
- Hotfix: Resetting Classic Ribbon for Explorer is working properly (Windows 11)

## [14.3] - 2022-10-26

- New: Disable Virtualization-based security (for Windows 11)
- New: Concise categorization for every toggle
- New: Grayscale app icon for neutrality
- Hotfix: Tab headers scaling problem

## [14.2] - 2022-10-21

- Hotfix: Proper DPI scaling for main tabs (#236)
- Hotfix: Not saving and loading Dutch language
- Improved: Chrome Telemetry, Enhance Privacy and Optimize Performance
- Removed: Network monitoring in tray menu

## [14.1] - 2022-10-18

- New: Theme engine supporting whole color spectrum (thanks to cat - https://github.com/vadiscode)
- New: Disable NVIDIA Telemetry in Universal
- New: Start Optimizer with Windows in Options (works with proper permissions)
- Hotfix: App crashes when no internet connection available
- Hotfix: Translation issues
- Improved: Enhance Privacy and Superfetch options

## [14.0] - 2022-09-24

- New: Fully translated into Dutch (thanks to svanlaere - https://github.com/svanlaere)
- Hotfix: Snap Assist not working
- Hotfix: Restart button crash
- Hotfix: UWP app image crash
- Hotfix: Chinese translation
- Improved: Reset Configuration renamed to Repair, because it is an auto-repair mechanism, NOT a Reset

## [13.9] - 2022-08-21

- Hotfix: Help messages for each toggle now appears on a panel
- Hotfix: Restarting from inside the app does not save settings

## [13.8] - 2022-08-20

- New: Disable Hibernate in Universal
- New: Disable NTFS timestamp in Universal
- New: Disable SMBv1 & SMBv2 protocols in Universal
- New: Display icons in UWP Apps list (#213)
- New: Display Restart prompt when necessary
- New: Enable Performance Tweaks renamed to: Optimize Performance
- New: Splash art updated
- Improved: Reduced memory dump size tweak in Optimize Performance
- Hotfix: Disable Telemetry Services no longer stops WdiSystemHost service, which is responsible for battery
  statistics (#214)

## [13.7] - 2022-08-05

- New: Disable/Enable HPET using `` `/disablehpet` `` & `` `/enablehpet` `` switches
- New: Allow Optimizer to run on startup using `` `/addstartup` `` (#206)
- Hotfix: Disable Telemetry Services no longer disables Diagnostics Policy service (DPS), which is responsible
  for network app usage (#212)
- Hotfix: Proper DPI scaling for software list in Apps (#193)
- Improved: Enhance Privacy now disables Phone Link

## [13.6] - 2022-06-12

- New: Fully translated into Romanian (thanks to BeamingNG - https://github.com/BeamingNG)
- New: DPI awareness support
- Improved: Proper reset for Enhance Privacy tweak

## [13.5] - 2022-06-05

- New: Fully translated into Hungarian (thanks to Zan)
- Hotfix: Disable TPM Check not working
- Hotfix: Proper reset for Cloud Clipboard

## [13.4] - 2022-05-14

- Hotfix: Crashes on loading if network is offline

## [13.3] - 2022-05-10

- New: Fully translated into Kurdish (thanks to Parwar Andam)

## [13.2] - 2022-05-08

- New: Brave browser support in Cleaner (#176)
- New: Find file lock handles and free it by killing the processes
- Hotfix: Uninstalled UWP apps no longer remain in the list (#129)
- Hotfix: 'Enable Compact Mode in Files' not reflecting current state

## [13.1] - 2022-05-07

- New: Change DNS servers rapidly using Pinger (Cloudflare, OpenDNS, Quad9, Google, Alternate, Adguard,
  Cleanbrowsing)
- Hotfix: Rare issue with Cleaner not emptying subfolders
- Hotfix: Not responding when Enhance Privacy toggle is pressed
- Hotfix: FPS drops when moving the entire window (#175)

## [13.0] - 2022-05-04

- New: Enable Compact mode in Files for Windows 11 (removes extra space between files)
- New: Cleaner now estimates size based on your preferences
- New: Shiny new update window
- Hotfix: Using `` `/disablehibernate & /enablehibernate` `` switches throws config not found error

## [12.9] - 2022-05-03

- New: Enable Defender automatically (```/restart=enabledefender``` switch)
- New: Enable/Disable hibernation from command-line (```/disablehibernate & /enablehibernate```)
- New: Added accessibility support for toggles (#150)
- Hotfix: Warning if choosing to Disable System Restore

## [12.8] - 2022-05-02

- New: Enable Gaming Mode (plus hardware-accelerated GPU scheduling)
- New: Added Brave browser in Common Apps
- New: Disable Defender automatically (```/restart=disabledefender``` switch)
- Hotfix: Warning if choosing to Uninstall OneDrive
- Hotfix: Performance Tweaks do not disable tray grouping (arrow icon)
- Hotfix: Translation fixes in almost all languages
- Improved: Slightly faster loading time
- Removed: Disable Notification/Action Center

## [12.7] - 2022-04-3

- New: Fully translated into Arabic (thanks to https://github.com/MesterPerfect - MesterPerfect)

## [12.6] - 2022-04-03

- New: Redesigned Cleaner tool
- Hotfix: Enable Classic Ribbon registry key fixed
- Hotfix: Translation issues

## [12.5] - 2022-04-02

- New: Fully translated into Polish (thanks to https://github.com/factuall - Adrian Nieściur)

## [12.4] - 2022-03-29

- New: Fully translated into Korean (thanks to https://github.com/VenusGirl - VenusGirl)
- New: Updated Newtonsoft.Json from version 12.0.2 to 13.0.1
- Hotfix: Translation additions and fixes in all supported languages
- Improved: Performance Tweaks

## [12.3] - 2022-03-27

- Hotfix: Italian translation
- Hotfix: Flush DNS cache now requires confirmation
- Hotfix: Chinese instead of Taiwanese flag
- Removed: Pre-made AdBlock lists in Hosts due to several bugs

## [12.2] - 2022-03-26

- Hotfix: Crash when loading German language

## [12.1] - 2022-03-26

- New: Fully translated into Taiwanese (thanks to https://github.com/H3XDaemon - H3XDaemon)
- New: Added ShareX in Common Apps feed
- Improved: Fixed translation issues on German and Italian languages
- Removed: Hardware-accelerated GPU scheduling from Xbox Live toggle

## [12.0] - 2022-03-06

- New: Fully translated into Czech (thanks to https://github.com/tomlonghorn - Tom Longhorn)

## [11.9] - 2022-02-23

- Hotfix: Permissions issue on Windows 11 (#97)

## [11.8] - 2022-02-21

- New: Restart in normal and minimal safe-mode from command-line
- Hotfix: Faster network monitoring initialization
- Hotfix: Resize main window based on each language for maximum visibility
- Minor visual changes

## [11.7] - 2022-02-10

- Hotfix: Hangs on loading in case network monitoring is not supported (#93, #95)

## [11.6] - 2022-02-08

- New: Disable Google Chrome telemetry and software reporting tool
- New: Disable Mozilla Firefox telemetry and data collection service
- New: Disable Visual Studio telemetry, feedback and collector service
- Improved: Office telemetry tweaks

## [11.5] - 2022-01-31

- Hotfix: Crashing when detecting CPU on Windows 7 (#90)

## [11.4] - 2022-01-30

- New: Hardware specifications inspection tool
- New: Network speed monitoring in Quick Access Menu (if enabled)

## [11.3] - 2022-01-29

- Quality improvements in many aspects (Telemetry services, Enhanced privacy, etc.)
- Visual changes

## [11.2] - 2022-01-28

- New: Interface has been slightly reworked to be easy on eyes
- Couple of bug fixes

## [11.1] - 2022-01-23

- New: Major browsers support in Cleaner (clear cache, cookies, history, session, passwords)

## [11.0] - 2022-01-15

- Improved: Translation fixes in all supported languages

## [10.9] - 2021-12-12

- New: Fully translated into Chinese (thanks to https://github.com/btwise - btwise)

## [10.8] - 2021-12-05

- New: Add/Delete 'Open with CMD' option in Integrator (#73)
- Hotfix: Disable Meet icon properly

## [10.7] - 2021-11-23

- New: Disable Meet Now icon (in Restore Classic File Explorer)
- New: Disable lockscreen suggestions (in Disable Start Menu Ads)
- Hotfix: Portuguese translation corrected
- Minor bug fixes

## [10.6] - 2021-11-16

- New: Fully translated into Italian (thanks to https://github.com/Ziocash - Ziocash)
- New: Disable File History (in Restore Classic File Explorer)
- New: Loading animation for smoother opening

## [10.5] - 2021-11-14

- New: Open Command Prompt here (in Performance Tweaks)
- New: Disable News and Weather in taskbar (in Restore Classic File Explorer)

## [10.4] - 2021-10-29

- Hotfix: Crash when Spanish language is selected

## [10.3] - 2021-10-10

- Improved: Disable TPM Check (both 2.0, 1.2 and RAM check)

## [10.2] - 2021-10-07

- New: Optimizer now runs in single-instance mode
- Improved: Preview and select files before cleaning
- Improved: French translation

## [10.1] - 2021-10-06

- New: Fully compatible with Windows 11 (with silent configuration support)
- New: Align taskbar to te left
- New: Disable Snap Assist, Widgets and Chat
- New: Smaller taskbar size
- New: Restore Classic Ribbon in File Explorer
- New: Restore Classic Right-Click Menu (no Show More Options)
- New: Disable TPM 2.0 checks, allowing the upgrading to Windows 11
- New: Single-instance support
- Improved: Exclude Drivers from Windows Update

## [10.0] - 2021-09-14

- Code cleanup
- Minor UI changes

## [9.9] - 2021-08-23

- New: Fully translated into French (thanks to https://github.com/RAFF47 - RAFF)

## [9.8] - 2021-08-04

- New: Disable Windows Defender completely in SAFE MODE - run Optimizer.exe /disabledefender (for Windows 10
  1903 and later:
  https://docs.microsoft.com/en-us/windows-hardware/customize/desktop/unattend/security-malware-windows-defender-disableantispyware)
- New: Cloudflare DNS helper in Pinger
- New: System details in error logging

## [9.7] - 2021-08-02

- New: Fully translated into Portuguese (thanks to https://github.com/cassiompf - Cassio)

## [9.6] - 2021-07-24

- New: Fully translated into Spanish (thanks to https://github.com/danielcshn - danielcshn)

## [9.5] - 2021-07-15

- Hotfix: Crash when running with no internet connection
- Improved: Startup items can now be checked

## [9.4] - 2021-07-14

- New: App now opens slightly faster
- New: Enhance Privacy now attempts to enable Group Policy Editor on Windows 10 Home (gpedit.msc)
- Improved: Flush DNS cache
- Improved: Privacy tweaks (now disables Cloud Search, Find my Device, Timeline)
- Improved: Defender & Xbox tweaks

## [9.3] - 2021-06-29

- New: Fully translated into German (thanks to https://github.com/theflamehd - theflamehd)

## [9.2] - 2021-06-28

- Hotfix: Disable Spell Checking does not disable pen support (Disable Windows Ink now does this)
- Hotfix: Feed error label misplaced

## [9.1] - 2021-06-26

- Significantly reduced file size (~1.4 MB)
- Improvements in memory management (~60MB instead of ~110MB on load)
- Re-designed Common Apps: Categories and full-dynamic app loading
- Minor bug fixes

## [9.0] - 2021-06-24

- New apps added:
.NET Framework 4.8,
Java 8 JDK,
Python 3 & 2,
K-Lite Codec Pack Mega,
VS Codium,
Balena Etcher
- Minor bug fixes

## [8.9] - 2021-06-17

- New: Now detects .NET Framework installed version
- New: Fully translated into Turkish (thanks to https://github.com/Kheasyque - Kheasyque) (#47)
- Hotfix: Pinger not working when returning IPv6, now pings IPv4 only

## [8.8] - 2021-06-07

- Choose language if running first time

## [8.7] - 2021-06-06

- Hotfix: Crash when applying "Enhance Privacy"

## [8.6] - 2021-06-06

- Plenty of improvements in Performance, Privacy & Telemetry

## [8.5] - 2021-06-05

- New: Fully translated into Hellenic (thanks to aplenaki)
- Corrections to Russian localization

## [8.4] - 2021-06-02

- New: Fully translated into Russian (thanks to https://github.com/mrkaban - mrkaban) (#5)
- Hotfix: Sometimes settings not saving (#38, #36)
- Hotfix: Improved resetting of Disable Automatic Updates & Defender (#42)
- Removed: Change Edge download folder (deprecated)

## [8.3] - 2021-05-31

- Hotfix: Not exiting when updating with Quick Access menu enabled

## [8.2] - 2021-05-31

- New: Added "/reset" switch for troubleshooting
- Improved: Enabling Automatic Updates and Defender is better now

## [8.1] - 2021-05-31

- Hotfix: Pinger sometimes not working

## [8.0] - 2021-05-30

- New: Backup & restore Startup items
- Improved: Performance tweaks
- Improved: Better cconfiguration management
- Hotfix: Detect missing apps download path

## [7.9] - 2021-05-27

- Hotfix: Issue #37, crashing when registry key permission is denied

## [7.8] - 2021-04-17

- Hotfix: Crash when Startup folders are missing
- Startup can now detect batch files

## [7.7] - 2021-04-15

- Hotfix: Crashes due to localization

## [7.6] - 2021-04-12

- New: Show or hide help tips option
- UI polishing

## [7.5] - 2021-04-12

- New: Hover on each switch to read the explanation
- Improved: Disable Feature Updates

## [7.4] - 2021-04-11

- Improved: Disable SmartScreen
- Improved: Better UI scaling in Common Apps

## [7.3] - 2021-04-11

- New: Flush DNS cache (Pinger)
- Hotfix: Some tabs not working when offline
- Several improvements on Windows 10 privacy
- Removed unnecessary timers

## [7.2] - 2021-04-10

- LICENSES are now visible in Options
- Check for update on launch

## [7.1] - 2021-04-10

- New: Pinger allows quick pinging and SHODAN.io search
- New: Quick Access menu - enable it in Options
- Hotfix: SystemResponsiveness now defaults to 14
- Hotfix: Error handling when HOSTS file is unreadable - again

## [7.0] - 2021-04-08

- New: Check space to be freed before cleaning
- Hotfix: Error handling when HOSTS file is unreadable

## [6.9] - 2021-04-03

- New: Added MEGAsync in Common Apps
- Moved: Disable Silent App Install to Disable Automatic Updates
- Improved: Disable Privacy Options is now smoother

## [6.8] - 2021-03-12

- New: Visual C++ AiO, .NET Frameworks & ViPER4Windows in Common Apps
- New: Error logging
- Improved: Updates to Common Apps versions
- Improved: UI polishing

## [6.7] - 2021-02-25

- Hotfix: Search not working (Reset Superfetch, disable it again and restart Windows to fix)

## [6.6] - 2021-02-24

- Hotfix: Crash when disabling Superfetch service

## [6.5] - 2021-02-23

- Fix: Some options not being saved when running silently
- New: Added option to Disable Notification Center (for Windows 10)
- New: Show file extensions & hidden files (Enable Performance Tweaks)
- Improved: Disable Telemetry Tasks & Services
- Improved: Disable Superfetch
- Improved: Disable Game Bar (more services)
- Improved: Disable Automatic Updates
- Minor UI polishing

## [6.4] - 2021-02-22

- Hotfix: Windows 7 crashing now resolved
- Hotfix: Changed SystemResponsiveness from 0 to 1 (0 is counting as 10)

## [6.3] - 2021-02-15

- New: Common Apps is getting the links online, no need to update the app to get new links
- Improved: Tons of bug fixes to UI and beyond

## [6.2] - 2021-02-14

- New: Nice styling to checkboxes & radios

## [6.1] - 2021-02-14

- Improved: Disable Windows Defender
- Improved: Uninstall OneDrive and removing all leftovers
- Improved: Hide non-uninstallables UWP Apps option
- Updated Chromium links
- Minor UI fixes

## [6.0] - 2021-01-20

- Smaller window size, scrollable app list in Common Apps

## [5.9] - 2021-01-19

- Hotfix: Crash when opening folder in Common Apps

## [5.8] - 2020-12-22

- Added: Rufus and Universal USB Installer in Common Apps

## [5.7] - 2020-12-20

- Added: F.lux in Common Apps

## [5.6] - 2020-12-20

- Hotfix: Disable Telemetry Services

## [5.5] - 2020-12-19

- Added: More apps supported in Common Apps
- Improved: Disable Windows Defender

## [5.4] - 2020-12-17

- Added: Run & install apps after downloading option
- Critical bug fixes regarding app downloader
- Properly save MSI packages

## [5.3] - 2020-12-17

- Added: Icons in Common Apps
- Added: Additional apps for downloading
- Several bug fixes
- UI polishing

## [5.2] - 2020-12-17

- Added: Common Apps: Download useful apps quickly at once
- Improved: Disable Telemetry Services

## [5.1] - 2020-12-11

- Some UI warnings

## [5.0] - 2020-12-10

- Added: Remove Cast to Device option
- Added: Pre-made adblock in HOSTS editor
- Added: Allow Optimizer on Windows Server using "/unsafe" switch
- Improved: Faster HOSTS file reading
- Improved: Disable Network Throttling
- Removed: Block Skype ads (useless)

## [4.9] - 2019-11-07

- Added: Run Optimizer silently, using configuration file
- Added: Disable Windows Store automatic updates (Disable Silent App Install)

## [4.8] - 2019-05-12

- Added: Disable Sticky Keys (for current user)
- Added: Enable Long Paths (removes 260 character path limit, for Windows 10)

## [4.7] - 2019-02-03

- Added: Disable Cloud Clipboard experience (for Windows 10 1809)

## [4.6] - 2019-01-30

- Changed blocked IP from 127.0.0.1 to 0.0.0.0 in HOSTS editor
- Changed 'Restart' button to 'Apply & Restart'

## [4.5] - 2018-10-08

- Improved: You can now update the app automatically by clicking Check for update in Options

## [4.4] - 2018-09-21

- Improved: Disable Automatic Updates (Windows 10)
- Added: Make HOSTS file read-only

## [4.3] - 2018-09-17

- Added: Disable SmartScreen

## [4.2] - 2018-09-12

- Improved: Disable Silent App Install (Cloud Content)
- Improved: Disable Cortana & web search

## [4.1] - 2018-03-09

- Added: Disable forced feature updates on Windows 10

## [4.0] - 2018-02-21

- Added: Disable Fax service
- Added: Disable Windows Insider service

## [3.9] - 2018-01-05

- Added: Disable Program Compatibility Assistant Service
- Added: Check for new versions in Options
- Added: View changes in Options

## [3.8] - 2017-12-31

- Windows 7 crashing fixed

## [3.7] - 2017-12-22

- Every option can now be reverted back (toggles, finally)
- Apply All button removed in favor of toggles
- Added Enable Dark Theme toggle for Windows 10
- Disable Diagnostics Tracking, WAP Push & Data Telemetry into one toggle: Disable Telemetry Services
- Remove Get Windows 10 button removed as it is no longer needed
- Various improvements
- Added Reset Configuration button in Options

## [3.6] - 2017-12-11

- Added Select All in UWP uninstaller
- Improved Disable Telemetry Tasks
- Changes to Disable Automatic Updates

## [3.5] - 2017-11-24

- Added back UWP app uninstaller
- Disable Windows Defender also removes tray icon now
- Disable Start Menu ads & Silent App Install improved
- Added option to restore Taskbar color
- Minor visual changes
- Hide Sync Provider ads renamed to Disable Quick Access History (disables used files and folders, File
  Explorer opens 'This PC' by default now, hides Sync Provider ads)

## [3.4] - 2017-10-25

- Performance improvements
- Startup crash on x86 systems fixed

## [3.3] - 2017-10-21

- Improved Disable Privacy Options
- Added option to disable Windows Ink & suggestions
- Added options to disable Spelling & Typing features

## [3.2] - 2017-10-18

- Compatible with Windows 10 Fall Creators Update
- Improved Disable Xbox Live & Disable Cortana options
- Added option to remove My People from taskbar
- Added option to exclude drivers from Windows Update

## [3.1] - 2017-09-26

- Disable Start Menu ads on Windows 10
- Prevent reinstalling Modern Apps on Windows 10

## [3.0] - 2017-06-28

- Added option to disable Media Player sharing service
- Various privacy optimizations for Windows 10

## [2.9] - 2017-05-17

- Added ability to remove custom commands for Run Dialog

## [2.8] - 2017-05-16

- Further improved Disable Telemetry tasks

## [2.7] - 2017-04-04

- Compatible with Windows 10 Creators Update
- Added option to enable/disable Sensor Services
- Added option to block domain in HOSTS editor

## [2.6] - 2017-03-14

- Minor visual fixes

## [2.5] - 2017-02-18

- Removed ability to uninstall Modern Apps due to several bugs

## [2.4] - 2017-02-17

- Registry fixer improvements

## [2.3] - 2017-02-15

- Improved Disable Telemetry tasks
- Added new performance tweaks

## [2.2] - 2016-12-14

- Minor bug fixes

## [2.1] - 2016-12-05

- Added Take Ownership option in Integrator ready menus
- General improvements

## [2.0] - 2016-11-24

- Minor bug fixes
- Cosmetic changes

## [1.9] - 2016-11-14

- Further improved Disable Office Telemetry

## [1.8] - 2016-10-27

- More bug fixes

## [1.7] - 2016-10-23

- Minor bug fixes

## [1.6] - 2016-10-20

- Added option to disable Game Bar on Windows 10

## [1.5] - 2016-09-14

- Major bug fixes

## [1.4] - 2016-09-12

- Added HOSTS editor
- Added Integrator tool
- Added theme option
- Performance improvements
- Cosmetic changes

## [1.3] - 2016-09-09

- Improved Startup Items detection

## [1.2] - 2016-09-08

- Compatible with Windows 10 Anniversary Update
- Minor visual fixes

## [1.1] - 2016-08-05

- Added option to enable/disable Print Service
- Improved Disable Office Telemetry option
- Major bug fixes

## [1.0] - 2016-07-26

- Initial release
