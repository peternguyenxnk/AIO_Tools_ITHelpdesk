# AIO_Tools_ITHelpdesk · Project Instructions

<!-- toc:start -->
## 📑 Table of Contents

- [🔒 Strict Exclusions (R20, AGENTS.md)](#-strict-exclusions-r20-agentsmd)
- [📋 Project-Specific Rules](#-project-specific-rules)
- [🔄 Workflow: Plan → Act → Test → Review](#-workflow-plan--act--test--review)
- [📦 Backup Policy (R20 — global rule, owner-approved 2026-12-19)](#-backup-policy-r20--global-rule-owner-approved-2026-12-19)
- [🧠 Knowledge-First Rule (KFR-01)](#-knowledge-first-rule-kfr-01)
- [📏 Knowledge Quality (KFR-02, KFR-03, KFR-04)](#-knowledge-quality-kfr-02-kfr-03-kfr-04)
- [🛡️ Evidence Rule (R18)](#-evidence-rule-r18)
- [🌐 Network & System Admin Features - Target Roadmap](#-network--system-admin-features---target-roadmap)
- [📝 Coding Standards](#-coding-standards)
- [🐞 Build Issues Log & Prevention Rules](#-build-issues-log--prevention-rules)
- [🚫 Forbidden Actions](#-forbidden-actions)
- [📋 Current State (v1.0.2 baseline)](#-current-state-v102-baseline)
- [📁 Key Files Reference](#-key-files-reference)
- [🎯 Next Actions](#-next-actions)

<!-- toc:end -->


**Applies MyLabs InfraOps Workspace rules to this project.**

---

## 🔒 Strict Exclusions (R20, AGENTS.md)

**Never access, read, or modify:**
- `02_ProjectDocuments/` (anywhere in MyLabs)
- `00_Project_MGMT/OWNER_NOTES.md`
- `00_Project_MGMT/change-history/`
- `config.js` (contains secrets - in .gitignore)
- `01_OriginalSourceCode/` — the original upstream source, kept for reference only. It is **not part of this
  project**. Never touch it: do not list, read, copy, modify, build from, or commit it.
- `_backup_v1.0.0/` (local rollback backup — local only, never commit or push to GitHub)

**Use explicit paths only.** Skip any tool that cannot enforce these boundaries.

---

## 📋 Project-Specific Rules

### Anti-overlap / anti-clip layout rule (owner, 2026-12-19)

- Text containers use measured AutoSize rows with wrap (`MaximumSize` width cap); never fixed text height, never `Dock=Fill` inside AutoSize rows, never absolute bounds for wrapping text, never assumed caption heights.
- Body text dark/muted; accent/risk colors only on headings/badges. Right inset inside padding; vertical scroll only.
- Changed panels call `PanelUi.AuditGeometry` (log-only) and are screenshot-gated EN/VN × light/dark × DPI 100/150/200 before any "fixed" claim. See `docs/DESIGN_SYSTEM.md` §10.
- YARA Scan Targets (2026-12-19): never allocate fixed-height rows to wrapping toolbars/status (old 80px target / 104px log-status rows clipped buttons and verdict); use measured AutoSize section cards, segmented equal-width quick targets, grouped label+input options, accent only on the primary action, and `PanelUi.AuditGeometry(root, "Yara.ScanTargets", …)` logging on resize.
- Overview is protected: no Overview-affecting code without explicit owner confirmation.
- YARA sidecar (2026-12-19): async `ScanPathAsync`/`ScanTargetsAsync` with `YaraMatch`/`YaraScanResult`; validate engine/rules/target before spawn; flags `-w -N -p 2 -z`, `-r` directory, `-a 20` single-path default (operator timeout min 20 for multi-target — `-a` aborts the whole directory scan); UTF-8 stdout/stderr; hard timeout + bounded clean kill; a match never auto-deletes/quarantines (manual quarantine only). Baseline `rules/windows_baseline.yar` stays low-false-positive (MZ magic + filesize caps + meta). See `docs/YARA_BEST_PRACTICE.md`.
- License Commands cards (2026-12-19): compact card = title + [Copy] + [Details] + Verified/Conditional/risk badges + one-line muted purpose + selectable command; full Purpose/When/Result/Admin/Risk/Undo collapsible/hover only, never all-red body text; short intro, grouped inputs, counted section headers, `PanelUi.AuditGeometry` `License.Commands`.

### Owner working-UI design standard (owner-confirmed working 2026-12-19 17:45 +07)

- **Single reference: `docs/DESIGN_SYSTEM.md` §11.** The owner's own UI redesign (`FluentButton`/`ToggleCard`/`SidebarNav`/`LayoutPanels`/`MoonToggle`/`Palette`/`ToggleCatalogPanel`/MainForm shell) is the project-wide standard for every new/changed panel; deviations need an owner-approved batch. Overview stays protected — this standard never authorizes Overview edits.
- Palette semantic tokens only; module accents via `Palette.ModuleColor` (Overview accent, Hardening sky, Security violet, Monitoring emerald, Maintenance teal, Reporting pink, Utilities amber) on headings/badges/glyphs/primary action only, body text primary/muted. Type pinned 18/13/10/9 pt (`Typography.Pin`, never DPI-multiplied), single app language, explanation in hover.
- Reuse components, never re-invent: `FluentButton` (one Primary per view, Standard/Subtle, never clipped/covered/overlapped), `MoonToggle`+`ToggleCard` (one switch + ON/OFF, state from real Windows, disabled+hover reason when unchangeable), `LayoutPanels` (CardPanel radius 12 padding 20/16, measured AutoSize wrap, ColumnsPanel 380 min), `SidebarNav` (240/56, item 36+2, group header 26, glyph 16).
- Sidebar groups in order, every tab classified explicitly, no orphan/default group: OVERVIEW | SYSTEM & HARDENING | SECURITY & AUDIT | NETWORK & HARDWARE | APPS & MAINTENANCE | REPORTING & CONFIG (Reports, Alerts & Audit + Cloud Readiness) | UTILITIES & TOOLS (Utilities + Options last). Merged features are `MoonTabs` subtabs of one host entry, never a second sidebar entry.
- Honest status only: green after a completed check, amber incomplete/running, red confirmed problem, grey not run; no fake/placeholder features (cloud labeled not deployed); N/A with reason.
- **Geometry + screenshot gate:** changed panels call `PanelUi.AuditGeometry(root, "Panel.Name")` on resize/layout, `[Geometry]` issues=0 in the Windows smoke log; no UI batch is "fixed" on compile evidence alone — screenshot gate EN+VN x light+dark x DPI 100/150/200 from the packaged ZIP on Windows before any fixed/done claim. Until then: local-only, pending CI + Windows smoke + owner confirmation.

### Version & Baseline

- **Current:** v1.0.3 Preview **in progress** since 2026-12-19 (Batch 0: backup + roadmap + version bump; scope
  in ROADMAP §6) — **not released/confirmed** until CI green + Windows 10/11 smoke test + owner confirmation.
- Last owner-confirmed baseline: v1.0.2 (Network Scanner & Monitoring, confirmed 2026-12-18; see
    README/CHANGELOG)
- **Previous baseline:** v1.0.0 (tagged `v1.0.0` , commit `6266f3b` )
- **Baseline backups:** `_backup_v1.0.0/` and `_backup_v1.0.2_2026-12-19/` (local only, `.gitignore` covers
  `_backup_*/` — never commit/push a backup to GitHub)
- **Rollback:** See `_backup_v1.0.0/ROLLBACK_INSTRUCTIONS.md`

### Tech Stack

- C# .NET Framework 4.8, WinForms
- Newtonsoft.Json (embedded via EmbeddedAssembly.cs)
- MSBuild / Visual Studio 2019/2022
- Target: Windows 7/8/10/11 + Server 2008-2022 (`/unsafe`)

### Architecture

```
Optimizer/
├── Controls/           # Moon*, Fluent*, SidebarNav, ExecutionControlPanel
├── Models/             # SilentConfig, Options, ReportAppConfig
├── Forms/              # MainForm (partial), ApplicationConfigPanel
├── Theme/              # Palette, ThemeManager, WindowChrome
├── Properties/         # Resources, Settings, i18n (24 languages)
├── Program.cs          # Entry, CLI switches, single-instance
├── SilentOps.cs        # Template engine (ProcessAllActions)
├── OptimizeHelper.cs   # All tweaks implementation
├── Utilities.cs        # Registry, Services, IFEO, GPEdit
├── ReportDeliveryService.cs  # Teams, Slack, Discord, Telegram, Email
├── AuditReportGenerator.cs   # ISO 27001 HTML report
└── ApplicationConfigPanel.cs # 5-tab config UI (Teams/Slack/Discord/Telegram/Email)
```

---

## 🔄 Workflow: Plan → Act → Test → Review

**For every change:**
1. **Plan** - State goal, allowed paths, proposed change, recovery steps, checks
2. **Act** - Apply approved change only
3. **Test** - Run positive/negative checks, record results
4. **Review** - Fresh read-only compare diff vs plan, repeat if needed

**Current PRE01 workflow:** Cline (local Qwen in LM Studio) proposes, owner applies in VS Code.

---

## 📦 Backup Policy (R20 — global rule, owner-approved 2026-12-19)

**Git is the primary history.** Local `_backup_*/` folders are a short-term safety net for
risky batches only — never commit or push a backup to GitHub (`.gitignore` covers
`_backup_*/` ).

- ✅ **Backup BEFORE a risky batch:** code/UI/layout redesign, version bump,
packaging/release changes, revert/restore, or multi-file changes hard to undo from
`git diff` alone. **One backup per batch** — not per file, per agent, or per retry.
- ✅ **Milestone backup** after the owner confirms a completed version
(e.g. `_backup_v1.0.0/` , `_backup_v1.0.2_2026-12-19/` ).
- ❌ No backup for routine edits, documentation/wiki updates, lesson confirmations
- ❌ No backup for plan approvals, passing tests, handoffs
- ❌ No backup for a small isolated fix fully covered by `git diff`
- **Naming:** `_backup_Pre_<version>_<batch>_<YYYY-MM-DD>/` ; milestones
`_backup_v<version>_<YYYY-MM-DD>/` .
- **Exclude:** `01_OriginalSourceCode/` , `02_ProjectDocuments/` , `00_Project_MGMT/` ,
`config.js` secrets, existing backups, `.git/` , `bin/` , `obj/` , package output.
- **Verify before starting:** entry count, `version.txt` , and exclusions. An unverified
backup does not count.
- **Retention: keep only the 5 latest backups.** Prune older ones only after a newer
verified backup exists, the exact prune list is shown to the owner, and the owner
confirms. Never prune the last owner-confirmed baseline backup until a newer
owner-confirmed baseline replaces it (temporarily 5 + 1 protected baseline). Never
delete backups silently or as a side effect of another task.

**Rollback options:** See `_backup_v1.0.0/ROLLBACK_INSTRUCTIONS.md`

---

## 🔒 Overview Protected Rule (owner-approved 2026-12-19)

Overview is complete. **No code affecting Overview may be changed without explicit owner
confirmation** — `OverviewPanel`, Overview helpers, navigation/deep links, shared helpers
it depends on, and layout/theme changes altering its rendering. Stop and ask first; when
removing duplicate UI elsewhere, keep any shared helper Overview depends on.

---

## 📋 Version Diff Maintenance — Global Rule (owner-approved 2026-12-19)

Maintain `VERSION_DIFF_1.0.3_vs_1.0.2.md` in **every batch** that changes user-visible
behaviour, packaging, safety, or known limitations: Added / Changed / Removed / Fixed /
Security / Known partials, with source batch and proof status. The final GitHub Release
changelog is generated from this diff after CI green + Windows smoke + owner confirmation;
never mark an item confirmed without evidence.

## 🧠 Knowledge-First Rule (KFR-01)

**Before any new feature/module:** Ask owner if related knowledge should go to `01_Knowledge_Wiki/` . If yes,
create knowledge file first.

**Wiki location:** `../../../01_Knowledge_Wiki/` (relative to this project)

---

## 📏 Knowledge Quality (KFR-02, KFR-03, KFR-04)

- **Minimum 1,500 words** substantive content per lesson (anti-stub floor)
- **No padding** - quality over length
- **Continuous update** - refresh when new info/tools/methods found
- **Additive only** - never remove unless duplicated or owner-approved obsolete
- **CHANGELOG.md** + `PROJECT_STATE.md` updated on every knowledge change

---

## 🛡️ Evidence Rule (R18)

**Never invent:** syntax, parameters, endpoints, versions, test results, citations.
- Only present code/config that follows documented best practice OR has reproducible evidence
- Cite primary documentation
- Record exact test scope
- Local success ≠ deployment approval

**For deployment proposals:** Need both authoritative guidance AND independent practitioner corroboration.

---

## 🌐 Network & System Admin Features - Target Roadmap

Based on MyLabs monitoring requirements, prioritize:

### **Phase 1: Network Visibility** (Critical)

- [ ] Real-time Network Adapter Monitor (bandwidth/utilization per NIC)
- [ ] Active Connections Viewer (netstat-like: TCP/UDP, PID, process, remote IP:port)
- [ ] Listening Ports Scanner (detect unauthorized services)
- [ ] DNS Cache Viewer/Flusher
- [ ] ARP Table Monitor (ARP poisoning detection)

### **Phase 2: Security & Threat Detection** (Critical)

- [ ] Windows Event Log Analyzer (Security 4624/4625, filter, alert, export)
- [ ] Failed Login Detector (4625, 4740, 4771)
- [ ] Process Tree Visualizer (parent-child, suspicious spawns)
- [ ] Scheduled Tasks Auditor (persistence detection)
- [ ] Service Auditor (non-Microsoft, unusual startup)

### **Phase 3: System Health** (High Value)

- [ ] Real-time Resource Monitor (CPU/RAM/Disk/Net per process, graphs)
- [ ] Disk Health (SMART - temperature, reallocated sectors)
- [ ] Boot Performance Analyzer (ETW events)
- [ ] Thermal/Throttling Monitor

### **Phase 4: Compliance** (High Value)

- [ ] CIS Benchmark Scanner (automated checklist, export)
- [ ] Firewall Rule Auditor (INetFwPolicy2)
- [ ] Certificate Store Auditor (X509Store)
- [ ] BitLocker Status (Win32_EncryptableVolume)

---

## 📝 Coding Standards

- **Language:** English (code, comments, commits) - R01
- **Bilingual owner communication:** English first, then Vietnamese block
- **No secrets** in code/config - use config.js pattern
- **Evidence-based** - cite docs, record test scope
- **Single responsibility** per method/class
- **Clearly separated code + clearly classified UI** for every new feature (helper = data/tests/process logic,
  panel = UI only), so troubleshooting stays easy
- **Conservative C#** for .NET Framework 4.8 / older MSBuild: no records, switch expressions, target-typed
  `new` , or nullable reference types unless the toolchain is verified to support them
- **Detailed tweak explanations:** every new tweak toggle gets a beginner hover entry in
  `Optimizer/TweakDescriptions.cs` (What it does / When ON / When OFF, plus Caution for security-relevant
  toggles — state what protection is lost, never encourage disabling protections).
- One-line tips alone are not enough for beginners.
- **Detailed feature explanations:** every new non-obvious feature control (button/checkbox/combo whose label
  does not fully explain its consequence) gets a beginner EN+VN hover entry in
  `Optimizer/FeatureDescriptions.cs` (What it does / What happens / If you don't, plus Caution for
  destructive/security actions stating consequence + reversibility), keyed by panel scope + exact label.
- Obvious controls (plain Refresh/Close/Cancel/Open folder/Copy) are skipped.
- Hover attachment is additive only — never change a handler to add a hover.

---

### Logging Standard (AppLog)

- All runtime logging goes through `Optimizer/AppLog.cs` (`Info`/`Warn`/`Error`/`Trace`/`Crash`); legacy
  `Logger.LogError` mirrors into `app.log` automatically.
- Primary log folder is `<exe folder>\logs\` (`app.log`, `startup-trace.log` , `crash.log` ); fallback
  `%APPDATA%\AIO_Helpdesk\logs` when the exe folder is not writable. Logging must never throw or block startup.
- Log startup milestones, panel opens, and major actions (dispatch, YARA, diagnostics, utilities) with
  counts/outcomes only.
- **Never** log secrets, tokens, webhook URLs, passwords, config values, or report bodies; AppLog also redacts
    secret-looking `key=value` pairs and URL query strings as a second line of defense.
- Fatal/unhandled errors must log the **full stack trace** (`ex.ToString()`), never type+message alone.
- Rotation cap 5 MB × 3 archives; thread-safe; UTC ISO timestamps with pid/level/category.
- Every eager MainForm panel/phase init runs through `SafeInit(name, init)` so one failure cannot kill startup
  and the trace names the culprit.

## 🐞 Build Issues Log & Prevention Rules

**Rule: every build/CI/runtime error encountered gets logged here with root cause + fix + prevention, so no
agent repeats it. Read this section before writing code.**

<details>
<summary><strong>2026-12-19 - Restore Point generic failure message</strong></summary>

- **Root cause:** WMI CreateRestorePoint result/state was swallowed behind a generic System Protection message; admin, shadow-storage protection state, DisableSR/DisableConfig policy, VSS/swprv, disk space and creation frequency were not checked.
- **Fix:** RestorePointHelper preflight + detailed Win32/HRESULT + next step; success only on a new sequence number; confirmed enable with allocation increase-only and retry; open System Protection settings.
- **Prevention:** never report restore-point success from return code 0 alone (24-hour skip), never disable protection, shrink shadow storage, change creation frequency, or override Group Policy silently.

</details>

<details>
<summary><strong>2026-12-19 - License Commands rows invisible (Dock Fill in AutoSize row)</strong></summary>

- **Root cause:** Dock=Fill row panels inside AutoSize TableLayout rows collapsed to zero height; catalog was configured (24 rows) but not visible.
- **Fix:** explicit 64px command cards / 34px headers, padding 20, wrapped intro/inputs, vertical scroll, catalog + geometry + visible-row logging.
- **Prevention:** never put Dock=Fill content panels in AutoSize rows without explicit height/minimum; log row count and first-row bounds for generated lists.

</details>

<details>
<summary><strong>2026-12-19 - License Commands copy-only + watermark semantics + single-language UI rule</strong></summary>

- **Rule change (owner):** License Commands rows are **copy-only, never
  auto-run**. Do not re-add a PowerShell/CMD launch, `-EncodedCommand`, or
  `-NoExit` window for license commands. Click copies the exact command
  (top-field Product key/KMS host/Port/Office last-5 validated + substituted;
  missing/invalid blocks the copy) with toast/status confirmation; the owner
  pastes into their own elevated CMD/PowerShell. Catalog stays curated
  Check/Manage/KMS (slmgr/winver/slui 3, PowerShell CIM checks, ospp detected
  path with honest not-found). Risk badge + What/Click/Don't/Caution hover.
- **Watermark semantics:** `HKCU\Control Panel\Desktop`
  `PaintDesktopVersion` DWORD 1 = paint edition/build text, 0/absent = not
  painted (Insider/evaluation may force its own). Toggle ON = hide (0),
  OFF = show (1); read real registry every refresh, record undo, prompt
  Explorer restart (never force). Cosmetic only — never claim it activates
  Windows or removes the "Activate Windows" notice.
- **Single-language UI rule:** labels/descriptions/hovers/status/detail show
  the app language only (VN app -> VN, otherwise EN fallback), never EN+VN
  side by side. Explanations belong in hover. Bilingual exceptions: project
  docs and the HTML report language rules. Keep i18n EN/VN parity when adding
  keys.

</details>

<details>
<summary><strong>2026-12-19 - License admin buttons "seem not to work": hidden cscript + unlabeled inputs</strong></summary>

- **Root cause:** License admin actions ran `cscript.exe` hidden (`CreateNoWindow`,
  redirected stdout into a small detail box) so the owner saw no window and no obvious
  output; the four inputs (key/KMS host/port/Office last-5) had no visible labels —
  placeholder text lived only in the hover tooltip/`AccessibleName`, the key box was
  masked, and all 16 buttons + inputs shared one fixed-height wrapping flow row.
- **Fix:** Converted to a License Commands subtab of exact-command rows (name/description
  EN/VN, monospace `cscript //nologo` full-path command, risk badge). Left-click copies
  the exact command and runs it in a visible elevated PowerShell `-NoExit` window via
  `-EncodedCommand` (Base64 UTF-16LE — never interpolated shell text; substitutions are
  regex-validated key/host/port/last-5 only). Input/destructive commands prompt +
  confirm (default No) before copy/run. Every input has a visible EN/VN label.
- **Prevention:** **Admin/system commands the owner triggers must be visible: show the
  exact command before running, run it in a visible window that stays open, and label
  every input visibly (tooltip-only placeholders are unlabeled inputs). Never build a
  shell/PowerShell string from unvalidated input — validate, then EncodedCommand.
  Destructive actions confirm with default No before any side effect (including
  clipboard). KMS hosts are owner-typed organization servers only; never suggest or
  bundle a public KMS. Full installed Windows/Office keys are not documented-readable
  (partial last-5 only; OA3 is the full-key exception; digital license may have none) —
  never decode DigitalProductId; owner-entered keys go in the DPAPI vault only and are
  never logged/exported/reported.**

</details>

<details>
<summary><strong>2026-12-19 - Tab merges (Apps & Startup 31->30, Hardware 30->29, Network 29->27): host-wrapper prevention</strong></summary>

- **Risk:** Merging two standalone tabs by rewriting panels or moving controls one-by-one breaks
  handlers, hover, i18n names, theme walks and disable gates; selecting the moved page via
  `tabCollection.SelectedTab` silently does nothing once it is a subtab; the generic Translate
  loop overwrites subtab titles with the old standalone names (and SafeSetTabText warns/skips
  because the subtab parent is the inner MoonTabs, not tabCollection).
- **Fix pattern (all merges; Network 29->27 merged TWO pages - Monitor + Hosts - into the
  pingerTab host as Toolbox | Monitor | Hosts, with the existing netTools reparented into
  the new Toolbox subtab):** Keep one existing page as host (internal name, glyph, module,
  nav slot unchanged), reparent the existing panel/root into a new subtab page, move the other
  standalone TabPage itself into an inner MoonTabs (Remove + Add only, Text set while parentless),
  put inner tabs in the host before the move so a failure never orphans content, and leave both
  tabs standalone (logged) if either panel init failed. No panel rewrite.
- **Prevention:** **Every tab merge must update ALL of: nav order array (count proof), sidebar
  glyphs, ModuleForTab, disable/OS gates (remove only the gated subtab, host only when empty),
  tray/menu/Overview/playbook/alert/panel deep links (open host + correct subtab via a Show*
  helper with standalone fallback), Translate skip-list + Refresh*Language for host/subtab titles
  EN/VN, Main_Load FixTabHeaderWidth for the inner tabs, csproj Compile include for any new
  partial file, and README tab table/feature map + CHANGELOG/CHECKPOINT. Grep proof before
  handoff: order-array count, glyph count, moved page name absent from order/glyph/module.
  Never TabPages.Insert/RemoveAt pre-handle (phantom-page rule below).**

</details>

<details>
<summary><strong>2026-12-19 - Owner screenshot: Dashboard Network gauge red X, RAM N/A (GlobalMemoryStatusEx error), long hardware text, huge log box</strong></summary>

- **Root cause:** (1) `MetricGauge.OnPaint` unguarded and `SetValue` clamped percent with
  `Math.Min/Max`, which do not reject NaN/Infinity; a non-finite network percent/rate reached the
  arc sweep/sparkline, GDI+ threw inside Paint, WinForms drew the red-X box. (2) `MEMORYSTATUSEX`
  was a sealed **class** passed by `ref` - a pointer-to-pointer - so the native `dwLength` check
  read pointer bytes and `GlobalMemoryStatusEx` always failed (RAM always N/A). (3) Sensor strip
  was one long wrapping label and card detail could stack lines (adapter list).
- **Fix:** Guard every gauge Paint (try/catch, log once per gauge, fallback card, validate
  bounds/NaN/Infinity/negative, dispose GDI via `using`); reject non-finite values in `SetValue`,
  sampling and formatting; RAM as struct-by-ref with
  `dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX))`, capture Win32 error, documented
  fallback (`Memory\Available MBytes` + WMI total), honest N/A, log source/failure once; compact
  equal cards (one subline), hardware chips with tooltip-only detail, collapsible Activity log.
- **Prevention:** **Never let a Paint handler throw - guard custom Paint and draw a fallback;
  `Math.Min/Max` is not finite-validation (check `IsNaN/IsInfinity` at sampling, setter and paint);
  P/Invoke structs are `struct` + `ref` with `dwLength = Marshal.SizeOf` (a class is already a
  pointer - never add `ref`); long technical text belongs in tooltips/Activity, cards/chips show
  short values only**

</details>

<details>
<summary><strong>2026-12-19 — Owner screenshot: Options clipped right/bottom, diagnostic header 3632x1829, 111 controls (build b20261219.0538.45)</strong></summary>

- **Root cause:** Single full-width TableLayoutPanel (Percent+AutoSize) with unwrapped AutoSize labels
  (preferred width = whole sentence) pushed controls past right edge; FitOptionsLayout summed stale row heights
  (bottom clip); mixed logical/device sizing re-scaled by AutoScale (DPI double-scale); root reserved no
  scrollbar margin; diagnostic header took page space; toggle rows 48 vs standard 52
- **Fix:** Original-standard rebuild in MainForm.Options.cs only: ColumnsPanel root (pad20 gap20 max-width 1280
  centred, 2 cols wide/1 narrow, scrollbar reserved, vertical scroll only, explicit scroll extent), left
  Behavior/Appearance/Language right Updates/Troubleshooting/About, section StackPanels + cards 16/12, rows 52
  gap 8, labels MaximumSize-constrained to wrap, control right inset 16, buttons 36 measured wrap, combo 220
  flag 30x20 chips 36, diagnostic header removed (log only), geometry assertions simulated 100/150/200% DPI +
  actual
- Roslyn 183 exit 0
- **Prevention:** **A Percent-column table is only safe when every label inside is width-constrained
  (MaximumSize) so preferred size wraps; never sum stale child heights for scroll extent - derive card height
  from GetPreferredSize at real width and set scroll extent from laid-out columns; pages built after AutoScale
  (first select) use runtime device px Draw.SI + LayoutUtil.Arrange, ctor/designer values stay logical
- reserve scrollbar width in every scrolling root; diagnostics go to log, not a page header; standard specs
    pad20/gap20/row52/gap8/inset16 everywhere**

</details>

<details>
<summary><strong>2026-12-19 — Owner screenshot: General redesign overdone - huge rows, duplicate OFF pill, actual switch clipped far right/below</strong></summary>

- **Root cause:** DPI double-scale: ctor-time `Draw.SI()` sizes/padding/margins scaled again by
  AutoScaleMode.Dpi; ToggleCard Panel Dock=Fill inside scaled Padding offset children laid out from card Width;
  setter-set child bounds re-scaled by AutoScale
- **Fix:** Standard logical specs (pad20 gap20 row52 gap8 card16/10 label10.5 integrated text+52x28 switch
  right-inset16, no pill); ctor values logical px, runtime device px Draw.SI + LayoutUtil.Arrange, ToggleCard
  AutoScaleMode.None, geometry log assertions; Roslyn 183 exit 0
- **Prevention:** **Ctor/designer sizes are LOGICAL px - never Draw.SI in a ctor when AutoScaleMode.Dpi will
  scale them; Draw.SI only in runtime layout/paint from actual device bounds; manual child bounds via
  LayoutUtil.Arrange; one integrated switch+state text, no duplicate pill; log geometry (right
  inset/centre/columns) instead of guessing from screenshots**

</details>

<details>
<summary><strong>2026-12-19 — Owner screenshot: General tab dense light rows, toggles clipped right, purple/black switches inconsistent, obsolete unclear</strong></summary>

- **Root cause:** 42px designer rows/4px gaps, no ON/OFF text on legacy cards, switch docked flush right,
  `ColumnsPanel` did not reserve vertical scrollbar width (right column under scrollbar), ON = user accent
  (purple) vs near-black OFF knob, obsolete disabled whole card (hover dead) and suffix overwritten by
  Translate
- **Fix:** 60px bordered rounded cards + safe padding/margins + scrollbar reserve, larger centred switch with
  inset, ON/OFF pill every row (VN BẬT/TẮT, language-refresh safe), `Palette.ToggleOn` blue ON / neutral slate
  OFF both themes, muted disabled rows, obsolete = disabled switch + OBSOLETE pill + suffix + hover kept;
  Roslyn 183 exit 0
- **Prevention:** **Toggle rows: one switch + visible ON/OFF text, switch fully inside viewport (reserve
  scrollbar, safe right margin, centred track inset) at 100/150/200% DPI; toggle colours come from palette
  tokens, never user accent/black; disabled/obsolete must stay readable with hover reason, and state text must
  survive translation/theme walks (role + refresh)**

</details>

<details>
<summary><strong>2026-12-19 — 8 init failures + Overview/Options blank (owner app.log b20261219.0420.43): InitOverviewTab/RefreshExecutionControlStrings/LoadTranslation index -1, InitDiskActivityUi index 12, RefreshDiskActivityStrings NRE, InitToggleCatalog NRE</strong></summary>

- **Root cause:** `TabPages.Insert(0, overviewTab)` before handle exists = phantom page (Parent set, not in
  Controls); TabPage.Text setter -> UpdateParent -> SetTabPage(-1).
- Phantom inflated TabPages.Count vs Controls.Count -> Disk tail `TabPages[i]` index 12.
- ToggleCatalog ctor set Width before _header -> OnResize NRE.
- Build label old date = exe file-write time preserved by ZIP/shared folder, not build identity
- **Fix:** Append-only tab creation, Text before Add, SafeSetTabText guard + Translate isolation, Reorder
  Clear+Add final order, sidebar refresh + Overview selected after navigation/removals/Shown, membership
  logging, Disk refresh guards, ToggleCatalog Width last + null guards, high-contrast diagnostic headers,
  light-default migration.
- Roslyn 183 exit 0
- **Prevention:** **NEVER TabPages.Insert/RemoveAt before handle exists; append with Add, set Text before
  adding, guard every later TabPage.Text update by membership (Parent+Contains+IndexOf); one detached page must
  never abort a refresh; ctor must not set Width/Height before fields OnResize uses; verify build by ZIP stamp
  + initFailures in logs, not exe timestamp label**

</details>

<details>
<summary><strong>2026-12-19 — Owner report: Options tab empty (tab 31)</strong></summary>

- **Root cause:** Absolute-coordinate layout placed controls only from the tab `Layout` event /
  `RefreshOptionsStrings()` ; that refresh had no null guard and was chained after nine other
  `Refresh*Strings()` calls inside one `SafeInit` , and `InitOptionsUi` was one all-or-nothing init whose first
  step read the exe config file (`IsPerMonitorV2DpiEnabled` can throw on a malformed config).
- Any single failure left designer leftovers hidden or new cards unplaced behind them, with no show-time
    recovery, no BringToFront and no logging
- **Fix:** Scrollable auto-height `TableLayoutPanel` root with static sections added immediately, per-section
  try/catch + visible placeholder, designer leftovers hidden up front, `EnsureOptionsReady()` on tab select
  (visible/BringToFront, real state refresh, fit, AppLog control count/size), null-guarded
  `RefreshOptionsStrings` , each `Refresh*Strings` isolated in its own `SafeInit`
- **Prevention:** Never chain tab refreshes in one all-or-nothing init; every tab gets static content in init +
  per-section isolation + a show-time EnsureReady (visible/BringToFront/fit/log) like Overview/Options;
  config/registry reads that can throw must be isolated so they cannot blank a tab

</details>

<details>
<summary><strong>2026-12-19 — Overview + Options still blank/no content (owner urgent report, light background suspected) + local Roslyn errors CS1026/CS1002/CS0103 during health-report batch</strong></summary>

- **Root cause:** (1) Labels created without explicit ForeColor inherited designer white text; Overview/Options
  built before palette sync (default dark) and depended on a later ThemeManager tree walk, so white-on-light
  was possible.
- (2) Roots used Dock=Top inside AutoScroll containers; Options root height from
    TableLayoutPanel.GetPreferredSize collapsed with Dock=Fill cards in AutoSize rows, squeezing sections
    invisible.
- (3) Scripted text replacement dropped a parenthesis and localized the RiskItem.Band comparison key ("Medium")
    where no T() exists
- **Fix:** SyncPalette before building Overview/Options; explicit Fore/Back at FluentLabel/PanelUi.Label
  creation; plain standard header docked top with explicit colors on Overview + Options; explicit root bounds
  (Location/Width/Height) instead of Dock-in-AutoScroll; Options root height = summed row heights; Options tree
  re-themed on show; Band stays English key, display localized in renderer; parenthesis fixed; Roslyn 183 exit
  0
- **Prevention:** **Every label gets explicit Fore/Back colors at creation in both themes; sync palette before
  constructing themed panels; never Dock a root inside an AutoScroll container or trust GetPreferredSize for
  TableLayoutPanel with Fill children - set explicit bounds and sum row heights; comparison keys stay
  unlocalized, localize display only; compile after scripted edits before continuing.
- Owner-authorized narrow exception 2026-12-19: read-only original Options configuration in
    01_OriginalSourceCode to restore Options visibility; no original code copied/modified, no other original
    files read**

</details>

<details>
<summary><strong>2026-12-19 — Owner screenshot: Devices & Drivers `Scan Hardware Changes` / `Open Device Manager` buttons two-line clipped in toolbar</strong></summary>

- **Root cause:** Fixed 44px absolute toolbar row + `WrapContents=false` + fixed button width/height;
  FluentButton WordBreak wrapped the label inside a one-line button at high DPI
- **Fix:** Measured button size (`PanelUi.MeasuredButtonSize`: measured text + padding at current font/DPI,
  requested width = minimum) in PanelUi/Device/NetworkMonitor/CIS/Execution/ApplicationConfig factories;
  auto-height wrapping toolbars (`PanelUi.Rows` 28/30 status + 38-46 toolbar rows AutoSize,
  Device/NetworkMonitor/ApplicationConfig rows AutoSize + WrapContents=true)
- **Prevention:** Never put buttons in a fixed-height row or a non-wrapping flow; button width/height must be
  measured from text+font, and toolbars wrap to the next row instead of clipping (100/150/200% DPI, EN/VN,
  light/dark by construction)

</details>

<details>
<summary><strong>2026-12-19 — YARA Findings had only MATCH/CLEAN/INCOMPLETE text, no per-row guidance; beginner could read no-match as guaranteed safe</strong></summary>

- **Root cause:** Status semantics existed in RenderFindings but no colour legend, no Recommended Action,
  process rows had no status at all
- **Fix:** Colour Status column + summary bar (green check No match only after completed scan, red Match -
  investigate, amber Incomplete/error, grey Not scanned yet), Recommended Action per finding/process row, EN/VN
  legend + hover, honest no-match wording
- **Prevention:** Every scan verdict must distinguish completed-no-match from incomplete/not-scanned, and every
  finding row must say the next action; never label incomplete as clean

</details>

<details>
<summary><strong>2026-12-19 — Owner screenshot: Overview blank (build 2026-12-18 20:26 UTC, predates UI-simplify/combine batches)</strong></summary>

- **Root cause:** Earlier Dock/MinimumSize scroll fight and width-0 layout left cards unpopulated; one
  collect/render failure could also lose the whole tab content
- **Fix:** Plain scrollable TableLayoutPanel root, static header/Loading + placeholders in ctor before async,
  snapshot/widget collect+render isolated per section, EnsureReady visible/BringToFront +
  control-count/size/root/scroll log, no width-0 early return, no MinimumSize on panel/root
- **Prevention:** Overview sections must fail independently with placeholders; static content exists before any
  async work; log layout evidence on show instead of guessing from screenshots

</details>

<details>
<summary><strong>2026-12-19 — Overview screenshot (Parallels VM, VN light): CPU card 1 core/1 thread vs live bar 8 logical threads; machine name truncated `Parallels Internationa...`; GPU not exposed; not-counted text faint on light theme</strong></summary>

- **Root cause:** Two thread sources (WMI Indicium vs Environment.ProcessorCount) with VM WMI under-reporting;
  card value SingleLine+EndEllipsis; Indicium missed VM adapter; TextDisabled for body text
- **Fix:** Single logical-thread source (ProcessorCount wins, physical cores unknown when WMI under-reports);
  value wraps 2 lines + font shrink + taller rows; Win32_VideoController GPU fallback; TextSecondary
  not-counted; timer stops when tab hidden
- **Prevention:** **One source per displayed quantity across summary/health/live; never SingleLine-ellipsis
  identity names (wrap + tooltip); body text never TextDisabled; background tabs must stop timers, not just
  guard ticks**

</details>

<details>
<summary><strong>2026-12-19 — CI MSBuild `CS0649` x3 in `Optimizer/CatalogValidation.cs` (fields Labels/English/Vietnamese never assigned, TreatWarningsAsErrors) after revert + selective re-apply</strong></summary>

- **Root cause:** Enhance-only file + its csproj Compile include were removed from the Mac disk by the revert,
  but the revert commit pushed to GitHub did not stage the deletions (and/or the reverted csproj), so CI still
  checked out the tracked enhance file and compiled it; its only callers (selftest/tests) were gone, leaving
  unassigned fields.
- Mac disk verified clean: no CatalogValidation.cs, csproj 176 includes, no enhance refs
- **Fix:** No code change needed on disk; owner stages the deletions explicitly (`git add -u` on the
  enhance-only paths / `git rm --cached` if a file reappears) plus the reverted csproj/sln/workflows, commits
  `Preview_1.0.3_Fix remove enhance leftover CatalogValidation` , pushes; Roslyn 176 files exit 0 locally
- **Prevention:** **Deleting a file from disk does not delete it from git.
- After any revert/removal batch, `git status --short` must show ` D` deletions and they must be staged (`git
    add -u <paths>`) in the same commit; verify with `git ls-files` that no enhance-only path remains tracked
    before pushing.
- CI compiles the tracked tree, not the Mac disk**

</details>

<details>
<summary><strong>2026-12-19 — Selective re-apply after menu-scrambled revert: menu bar + version label + Overview blank + Windows Features rename re-applied on pre-enhance v1.0.3, enhancements NOT re-applied</strong></summary>

- **Root cause:** Root causes were in the pre-enhance code itself: (1) no classic menu bar / sidebar could
  start collapsed; (2) legacy `Program.Major/Minor` =1.2 displayed instead of assembly 1.0.3 and `{VN}`
  placeholder replaced late in `Translate()` so a translation throw left raw `[VN]` ; (3)
  `OverviewPanel.ApplyLayout` returned early at `ClientSize.Width==0` (DPI 192 first layout) so cards were
  never added = blank tab; (4) tab hard-coded "Windows 11" (Designer "Windows 10"), Win11-only toggles
  unmarked, `stickersSw` i18n key missing.
- The enhanced snapshot mixed these fixes with P0-P3 enhance hunks (lazy panels, `/selftest` , auto-update,
    CIS/GPU) in the same files
- **Fix:** Extracted ONLY the four fixes hunk-by-hunk (never whole-file copy): MenuStrip File/View/Tools/Help
  EN/VN + hover tips reusing existing tabs/handlers, sidebar expanded at launch; assembly version + build stamp
  via `SetVersionLabel()` independent of translation; Overview width fallback + themed bg + loading/error state
  + `EnsureReady()` ; Windows Features/Tính năng Windows rename + `(Windows 11)` suffixes EN/VN.
- **Verified:** order-identical nav (32 tabs), Roslyn 176 files exit 0, i18n 619/619, hover duplicate scan
    clean, no enhance symbols introduced
- **Prevention:** **Re-apply selectively ONE batch at a time, each with CI green + Windows menu/navigation
  smoke before the next; extract fixes hunk-by-hunk from a mixed snapshot, never copy whole files; prove
  sidebar/tab order unchanged by extracting the nav order before/after and diffing; display version from the
  assembly, never legacy constants or translation placeholders**

</details>

<details>
<summary><strong>2026-12-19 — Owner reported menu scrambled after P0-P3 enhancement batches (+ later UI-fix batch); ordered full revert to pre-enhance v1.0.3</strong></summary>

- **Root cause:** Large multi-batch enhancement series changed navigation/startup/UI behaviour without a
  Windows smoke test between batches, so the regression was only seen after everything landed
- **Fix:** Snapshot enhanced state to local-only `_backup_v1.0.3_enhanced_scrambled_2026-12-19/` , then restore
  every file from `_backup_v1.0.3_pre-enhance_2026-12-19/` and remove proven enhance-only files; verify
  counts/hashes/csproj/i18n + Roslyn compile
- **Prevention:** Re-apply enhancements selectively, one batch at a time, each with CI green + Windows
  menu/navigation smoke before the next; keep the pre-enhance and scrambled backups local-only, never committed

</details>

<details>
<summary><strong>2026-12-19 — App showed fatal dialog `ArgumentOutOfRangeException: Value of -1 is not valid for index` ~4.8 s into MainForm ctor (deterministic, DPI 192); earlier builds failed silently</strong></summary>

- **Root cause:** Eager panel construction in the MainForm constructor had no isolation: one index -1 failure
  anywhere in ~30 panel/phase inits killed the whole startup, and the trace logged only exception type+message
  (no stack), so the culprit line was unidentifiable
- **Fix:** `SafeInit` isolation + trace milestone before/after every panel/phase (incl.
- ModernTabs sub-inits), full stack trace in crash/app/startup-trace logs, selection preserved across
    `ReorderTabsForNavigation` TabPages.Clear() (Clear leaves SelectedIndex -1), SelectedIndex guards use
    Items.Count, exe-folder `logs\` via AppLog with AppData fallback
- **Prevention:** Never construct panels eagerly without isolation; never log an exception without its stack
  trace; treat every `IndexOf` /`SelectedIndex`/`Count-1` result as possibly -1 and guard before indexing; a
  silent failure is a bug — log it where the user can find it (exe folder)

</details>

<details>
<summary><strong>2026-12-18 — CI MSBuild `CS0160` in `Optimizer/Controls/PanelUi.cs`: previous catch already catches `InvalidOperationException`</strong></summary>

- **Root cause:** `catch (InvalidOperationException)` was placed before `catch (ObjectDisposedException)` , but
  `ObjectDisposedException` **derives from** `InvalidOperationException` , making the second clause unreachable
- **Fix:** Reordered: specific `ObjectDisposedException` first, then base `InvalidOperationException` , with an
  explanatory comment
- **Prevention:** **Catch clauses always go specific → base.** Know the hierarchy before writing multi-catch
  blocks (e.g.
- `ObjectDisposedException : InvalidOperationException` ).
- After fixing one occurrence, scan all new files for the same pattern

</details>

<details>
<summary><strong>2026-12-18 — Missing `using System.Drawing;` in new panels (caught in static review, would fail CI)</strong></summary>

- **Root cause:** New panel files used `Color` /`Font` without the import
- **Fix:** Added the using to `YaraScannerPanel.cs` and `DiagnosticsPanel.cs`
- **Prevention:** For every new file, check: namespace, all usings for types used, and the `Optimizer.csproj`
  `<Compile Include>` entry

</details>

<details>
<summary><strong>2026-12-18 — Roadmap claimed YARA rules validate with `yara64.exe -C`</strong></summary>

- **Root cause:** Assumed flag meaning instead of checking docs; `-C` actually means **compiled rules**, not
  validation
- **Fix:** Validate by scanning an empty probe file; corrected ROADMAP/docs
- **Prevention:** **Never assume CLI flags/APIs.** Verify every external flag, WMI class/property, and API
  against primary documentation before coding (Evidence Rule R18)

</details>

<details>
<summary><strong>2026-12-18 — `rules/` folder was not in CI artifact or GitHub Release</strong></summary>

- **Root cause:** Workflows uploaded only `Optimizer.exe` (+config); csproj had no `rules/` copy rule
- **Fix:** `scripts/package-release.ps1` stages `tools/yara64.exe` + `rules/` + license into the release ZIP;
  csproj copies starter rules to local output
- **Prevention:** **Build success ≠ package correctness.** Verify artifact/ZIP contents against
  runtime-relative paths the app expects (`tools\yara64.exe`, `rules\*.yar` )

</details>

<details>
<summary><strong>2026-12-18 — CI packaging failed validating `rules/helpdesk_template.yar`: `unreferenced string "$placeholder"`</strong></summary>

- **Root cause:** Template declared `$placeholder` but `condition: false` never referenced it; YARA treats
  unreferenced strings as a compile error
- **Fix:** Changed condition to `$placeholder and false` (referenced, still never matches)
- **Prevention:** **Every declared YARA string must be referenced in the condition.** Keep the CI probe
  validation; it caught this before release.
- Rules stay external in `rules/` (not embedded in the exe) so IOC updates never require
    rebuilding/re-releasing the app

</details>

<details>
<summary><strong>2026-12-18 — Owner screenshots: tab titles truncated (`Scan Targe...`, `Device Healt...`), small left-hugging text, white strip right of YARA process list, Hardware single long column</strong></summary>

- **Root cause:** `MoonTabs` used `TabSizeMode.Fixed` with zero padding; owner-drawn lists had fixed column
  sums narrower than wide windows (header area beyond columns is not owner-drawn); form grids used
  `Dock=Top+AutoSize` so percent columns shrank; Hardware was one designer tree
- **Fix:** `MoonTabs` Normal mode + header padding + accent selected fill; last list column stretches on
  resize; form grids `Dock=Fill` ; larger shared fonts; Hardware grouped tabs (`HardwarePanel`); Application
  Config renamed Report & Dispatch with channel icon tabs
- **Prevention:** **Layout must fill the window at wide sizes:** tab headers auto-size to full text, lists
  stretch last column, percent columns only work in Fill-docked grids, body font >=10pt.
- Screenshot-check wide + narrow before calling UI done

</details>

<details>
<summary><strong>2026-12-18 — Owner screenshots: abbreviated menu name (UWP Apps), Cleaner left cramped/right empty with Clean button cut, purple tick logo, Network tab only DNS+Ping</strong></summary>

- **Root cause:** Labels used jargon abbreviations; Cleaner category column capped 38%/440px and summary had no
  pre-Analyze content; logo was recolored checkmark resource; network tools were scattered
- **Fix:** Renamed to Uninstall Software (subtitle explains Store/UWP); Cleaner 44% column +
  guidance/selected-count summary; logo drawn in code (original mask vector, LogoArt); Network Toolbox
  classified tab (Overview/Traceroute/DNS/Port/Quick Fix) reusing helper/UI separation, shortcuts instead of
  duplicating Network Monitor
- **Prevention:** **Menu names must say what the feature does in plain words (no abbreviations); every two-pane
  layout needs useful content on both sides before any action runs; new tools get classified tabs + beginner
  hover + cancellable async**

</details>

<details>
<summary><strong>2026-12-18 — Owner screenshot: Hardware/Storage partitions listed twice identically, generic "Partition" names, 274.87 GB vs 256.0 GB confusion, "harddisk SSD / IDE / bus 11", alarming SMART INFO text, no badges</strong></summary>

- **Root cause:** `IndiciumHelper.GetVolumes()` (and adapter/peripheral collectors) appended to static lists
  without clearing, so each refresh duplicated rows; decimal GB mixed with binary values; raw BusType/interface
  codes shown; not-exposed states worded as failures
- **Fix:** Clear static lists per query + dedupe by identity (volume DeviceID, CPU name, NIC MAC) in panel and
  export; partition cards with label + Used/Free bars + low-space colors; GiB everywhere (decimal GB once in
  summary); BusType mapped to NVMe/SATA/USB/virtual; friendly "not exposed by this disk/bus" wording;
  PASS/INFO/WARN/FAIL badge chips (INFO amber)
- **Prevention:** **Collectors that fill static lists must clear them first, and UI/export dedupe by stable
  identity; one unit system per screen (GiB) with conversions stated once; never show raw enum codes to
  beginners; "not exposed" is INFO with a reason, never failure wording**

</details>

<details>
<summary><strong>2026-12-18 — Owner screenshot: Dashboard Live Monitor giant empty rings filling cards, labels clipped at top, values stuck "—", status stuck "Sampling..."</strong></summary>

- **Root cause:** Constructor sampled before the panel handle existed (created in a not-yet-selected tab) and
  `PanelUi.Ui` **dropped** the completion callback when `!IsHandleCreated` , so `_sampling` never reset and
  every later sample was refused; gauge row was percent-height so cards stretched full-height and fixed-offset
  title/detail/sparkline clipped; delta metrics had no warm-up baseline; sample errors were swallowed
- **Fix:** `PanelUi.Ui` queues callbacks for `HandleCreated` (exactly-once); sampling starts on
  handle/visibility/tab-show, ticks re-check visibility without latching busy flags; warm-up re-baseline + 450
  ms second sample; bounded gauge row (~302 px, 2×2 wrap narrow) with zoned gauge geometry; errors surfaced in
  status/log
- **Prevention:** **Never drop a UI-marshal callback that resets state — queue it for HandleCreated or reset
  state outside it; never start async work in a constructor before the handle exists; busy flags must reset on
  every path incl. errors.
- Custom-drawn cards get bounded height + zoned geometry (diameter from min(zone w,h) with stroke inset), never
    percent-height stretch.
- Delta/rate metrics need a primed baseline + warm-up sample, and failures must be visible, not silent N/A**

</details>

<details>
<summary><strong>2026-12-18 — Batch B design risk: DPAPI migration could lose secrets if `config.js` were blanked before protection succeeded, or resurrect removed tokens from a stale protected store</strong></summary>

- **Root cause:** Blanking config on save is destructive if encryption/IO fails; protected store outlives
  editor deletions
- **Fix:** Protect first, blank only on success, plaintext fallback + status on failure; Save with zero secrets
  clears the protected store; explicit Restore-plaintext rollback; protected values win on load, plaintext
  still loads with warning
- **Prevention:** **Secret migration must be fail-safe: encrypt-then-blank, never blank-then-encrypt; define
  stale-store and rollback semantics up front; never log values, only counts/field names**

</details>

<details>
<summary><strong>2026-12-18 — Batch B design risk: delivery retry queue storing the report body or webhook URLs would leak audit data/secrets to disk; username redaction regex could mangle relative paths (`tools\yara64.exe`)</strong></summary>

- **Root cause:** Queue needs enough state to retry; `DOMAIN\user` pattern also matches path segments
- **Fix:** Queue stores metadata + local HTML path only (retry re-reads the artifact, fails honestly if
  missing), error text URL-stripped/truncated; DOMAIN\user pattern requires no path separator before/after and
  no dot in the user part
- **Prevention:** **Persistent queues/logs store references + metadata, never bodies or secrets; redaction
  patterns must be tested against paths/registry strings, not only the target format**

</details>

<details>
<summary><strong>2026-12-19 — Batch C design risk: weekly task with `/rl LIMITED` (schtasks default) would never send silently</strong></summary>

- **Root cause:** App manifest is `requireAdministrator` , so a LIMITED task launch stops at a UAC prompt /
  fails; also a task created without `/it` and without `/rp` can prompt for a password at sign-in
- **Fix:** Create with `/it` (logged-on only, no password stored) + `/rl HIGHEST` (same user, elevated, no
  prompt), strong UI confirmation explaining both; flags verified on Microsoft Learn schtasks
  create/query/delete before coding
- **Prevention:** **Check the app manifest/elevation model before choosing a scheduled-task run level; never
  store a task password to work around it - document the logged-on-only limitation instead**

</details>

<details>
<summary><strong>2026-12-19 — Batch C design risk: `/tr` argument quoting (exe path with spaces + switch) and PATH-resolved `schtasks.exe`</strong></summary>

- **Root cause:** `/tr` value itself contains a quoted path, so naive quoting breaks the registered command;
  resolving schtasks via PATH could execute a planted binary beside the app
- **Fix:** Per-argument Windows quoting (inner quotes backslash-escaped), absolute System32 `schtasks.exe` , no
  shell, timeout, async stdout+stderr (pipe-deadlock safe), exact command shown in confirmation
- **Prevention:** **Nested-quoted child-process arguments need the standard quoting rule, not string
  concatenation; system tools are invoked by absolute System32 path**

</details>

<details>
<summary><strong>2026-12-19 — Batch C design risk: asset snapshot/diff leaking or inventing data</strong></summary>

- **Root cause:** Storing the raw serial in the snapshot duplicates a sensitive identifier; placeholder
  firmware serials (`To be filled by O.E.M.`) would fake a stable ID; free-space in the diff makes every
  compare noisy; assigned-user names differ from `Environment.UserName` so the generic redaction sweep misses
  them in diff exports
- **Fix:** Snapshot stores serial as hash-only marker, placeholders rejected with hostname-only basis labelled,
  volatile values excluded from diff, assigned-user diff line explicitly masked on export
- **Prevention:** **Diff baselines store hashes/references, not raw identifiers; reject placeholder firmware
  values explicitly; redaction must cover values that differ from the current user, not only
  `Environment.UserName` **

</details>

<details>
<summary><strong>2026-12-19 — CI MSBuild `CS0219` in `Optimizer/HardwareDiagnosticsHelper.cs(202,18)`: variable `storageFound` assigned but never used (pushed commit #24)</strong></summary>

- **Root cause:** Hardware-rework refactor left a tracking flag whose read was removed; `TreatWarningsAsErrors`
  turns the warning into a build failure
- **Fix:** Use the flag meaningfully: it now gates an Info "not exposed" row when `MSFT_PhysicalDisk` returns
  no disks.
- No pragma/discard hacks
- **Prevention:** **Warnings are errors: after any refactor, scan touched files for assigned-but-never-read
  variables/fields (CS0219/CS0414/CS0649) before pushing; a leftover flag usually means a missing honest-state
  branch, not dead code to silence**

</details>

<details>
<summary><strong>2026-12-19 — Batch G design risks: report collectors leaking secrets or inventing assessment grades</strong></summary>

- **Root cause:** Wi-Fi helper reads keys with `key=clear` ; process publisher text is not a verified signer;
  Annex A controls without probed evidence could be fake-Passed; CVSS numbers without a CVE feed would be
  invented
- **Fix:** Report collects Wi-Fi profile names only (never `key=clear` ); publisher labelled unverified, signer
  not claimed; unprobed controls are Not Assessed; severity is qualitative likelihood x impact (ISO/IEC 27005
  style), no CVSS claim; disclaimer printed in report
- **Prevention:** **Dispatched reports must never collect secrets even when an interactive tool may; label
  unverified identity as unverified; assessment grades require probed evidence, and severity scores require
  their methodology's inputs**

</details>

<details>
<summary><strong>2026-12-19 — Batch D design risks: quarantine moving system/locked files, rule-pack ZIP traversal/tampering, scheduled scan dispatch spam</strong></summary>

- **Root cause:** A YARA match is only an indicator; ZIP entries can contain `../` /absolute paths and non-rule
  payloads; `ZipFile` /`ExtractToFile` need the `System.IO.Compression.FileSystem` assembly which is NOT
  referenced in the csproj (only `System.IO.Compression` is)
- **Fix:** Quarantine refuses Windows/Program Files/running exe, copy+hash-verify+metadata before deleting the
  original, locked files roll back (no force-kill), restore never overwrites; rule packs are staged,
  traversal/payload/size-checked, manifest hashes + probe-compile verified before `rules\` is touched, previous
  rules backed up under `%APPDATA%` with rollback
- ZIP read via `ZipArchive` +`entry.Open()` (Microsoft Learn verified) so no new reference is needed; scheduled
    scan dispatches only on matches/errors
- **Prevention:** **Destructive/security actions verify before mutating and keep a rollback: hash before+after,
  refuse protected paths, never overwrite, stage+validate untrusted archives (traversal, payload allowlist,
  size caps, manifest hashes, compile) before install, and check which assembly an API actually lives in before
  using it**

</details>

<details>
<summary><strong>2026-12-19 — Batch E design risk: hard-coding Cloudflare `speed.cloudflare.com/__down`/`__up` as a free speed-test API, or claiming ISP from ipify/Cloudflare trace</strong></summary>

- **Root cause:** The endpoints are widely used by the browser speed test / `@cloudflare/speedtest` JS
  defaults, but Cloudflare's current Network Quality documentation requires an `Authorization: Bearer` token on
  every measurement request (private beta, authorized clients, byte budget, 401/403/429 cases); ipify and
  `/cdn-cgi/trace` documented responses contain IP (plus colo/loc) only, no ISP/organization
- **Fix:** Speed test runs only against a user-entered test-file URL (download timing + ping latency; upload
  only to a user-entered POST URL, else honestly not measured); public IP shows source + timestamp and states
  ISP not available from that source; verification evidence cited in `NetworkExtrasHelper.cs` header, README
  and CHECKPOINT
- **Prevention:** **An endpoint being reachable/documented for one product (browser app, authorized API) does
  not make it a documented no-key endpoint for third-party apps - check the authorization section of the
  official docs, and only display fields the documented response actually contains**

</details>

<details>
<summary><strong>2026-12-19 — Batch 1 (v1.0.3) design risks: undo recorder recording cancelled changes, and restore-point creation reporting false success</strong></summary>

- **Root cause:** Some tweak handlers ask first and revert the switch on No (System Restore, Uninstall
  OneDrive), so a recorder subscribed before the handler (or inferring old = not-new) would log changes that
  never applied
- separately, since Windows 8 `CreateRestorePoint` /`SRSetRestorePoint` may skip creating a point inside the
    24-hour window while still reporting success, and there is no `GetRestorePoints` WMI method (listing
    enumerates `SystemRestore` instances in `root\default` )
- **Fix:** Recorder subscribes after each tweak handler and compares against last-known state (cancelled = back
  to last known = no record); undo/global sets suppress recording and write audit entries instead, then verify
  the switch actually moved
- restore-point create reuses the CIS helper (`MODIFY_SETTINGS`=12, `BEGIN_SYSTEM_CHANGE` =100, Microsoft Learn
    verified) and is verified against the enumerated list, with skipped/System-Protection-off reported honestly
- **Prevention:** **Record state changes after the applying handler, against last-known state, never by
  inference; a success return code is not proof of creation — verify against the authoritative list and report
  throttled/skipped work as skipped.
- Check that a remembered API name (e.g.
- GetRestorePoints) actually exists in primary docs before coding against it**

</details>

<details>
<summary><strong>2026-12-19 — Batch 2 (v1.0.3) design risks: inventing CIS scored status/weights, and N/A semantics silently changing report scores</strong></summary>

- **Root cause:** Existing 19-control data records level/risk/expected values but **no scored/not-scored flag
  and no pinned CIS Benchmark version**; separately, service-not-installed previously counted as PASS
  (`IsCompliant=true`), so reclassifying it N/A without updating report consumers would flip it to FAIL in
  report §3/risks
- **Fix:** Score = PASS/applicable with **equal per-item weight** and methodology printed in-panel; scored
  status labelled "not recorded"; level definitions verified on cisecurity.org Benchmarks FAQ (L1 base/prompt,
  L2 defense-in-depth/can adversely affect, test first)
- `IsNotApplicable` added and **all consumers updated together** (panel score/filters, `SystemReportAssessment`
    denominator + risk skip, `SystemReportHtmlRenderer` N/A badge + helper expected text)
- **Prevention:** **Never invent benchmark metadata (IDs, scored status, weights, version) the data does not
  record - label it not-recorded and state the substitute methodology; when a status semantics change lands,
  grep every consumer of the old flag and update them in the same batch**

</details>

<details>
<summary><strong>2026-12-19 — Batch 3 (v1.0.3) design risks: over-claiming MFA/Windows Hello/account-type posture, and extension audit mutating or over-reading browser profiles</strong></summary>

- **Root cause:** Documented Hello probe (`KeyCredentialManager.IsSupportedAsync`,
  `UserConsentVerifier.CheckAvailabilityAsync` ) is WinRT/UWP and unavailable to .NET Framework 4.8 WinForms;
  cloud MFA lives on the IdP; `Win32_UserAccount.LocalAccount=True` covers both pure-local and Microsoft-linked
  profiles
- Chromium enabled state lives in preference stores and Firefox granted permissions are not in the verified
    `extensions.json` fields relied on; profile files may be locked/corrupt and old version folders linger
    beside the installed copy
- **Fix:** Label Hello/PIN/biometric + cloud MFA + Microsoft-vs-local **not verifiable** with EN+VN guidance
  (no registry guesses); audit is strictly read-only shared-read of manifest/`extensions.json` metadata only
  (never cookies/passwords/history, never modify profiles), newest version folder per ID, caps + corrupt/locked
  notes, Firefox permissions/Chromium enabled state stated not assessed
- policy via `NetUserModalsGet` instead of locale-dependent `net accounts` parsing; badges are review prompts
    with legitimate-use wording
- **Prevention:** **Posture UI must distinguish probed facts from guidance: if the documented probe belongs to
  another runtime (WinRT) or the IdP, say not-verifiable instead of inventing a registry heuristic; read-only
  audits of other apps' data stores read only verified metadata fields, tolerate locked/corrupt files, and
  never touch secrets/history**

</details>

<details>
<summary><strong>2026-12-19 — Batch 4 (v1.0.3) design risks: Secure Erase over-claiming NIST assurance, wrong-target erasure, free-space fill starving the running system, filler cleanup failure</strong></summary>

- **Root cause:** File overwrite is Clear-level only (metadata/journals/ADS/shadow copies/flash
  over-provisioned cells untouched) and multi-pass adds no NIST assurance; a preview can go stale (file
  replaced by a link, path moved into a protected tree); filling the system drive can break running
  Windows/apps; cancelled/failed filler writes can strand gigabytes
- **Fix:** Label implemented vs guidance-only per tab (Purge/Destroy never execute in-app, no disk/partition
  erase code); 1-pass default with honest 3-pass wording; protected/link/UNC/drive-root refusal at preview AND
  re-checked per file at erase time, incomplete preview blocks erase, verification failure keeps the file,
  locked files reported never force-closed, typed confirmation + acknowledgement + double confirm
- free-space wipe non-system drive only with ≥1 GiB/5% reserve rechecked per chunk and cleanup in `finally`
    with leftover-path reporting; certificate states verification limits + serial N/A honestly; NIST Rev.
- 1 definitions + Rev.
- 2 supersession verified on csrc.nist.gov before coding
- **Prevention:** **Destructive features: re-validate the target at execution time, not only at preview; state
  the exact assurance level the method guarantees (Clear != Purge) in UI and on the certificate; any
  fill/overwrite loop needs a reserve margin, cancel, and cleanup-in-finally with leftover reporting;
  guidance-only must be labelled where the button would be, never implied executed**

</details>

<details>
<summary><strong>2026-12-19 — Batch 5 (v1.0.3) design risks: health score inventing sensor coverage, ACPI zone sold as CPU temperature, reported clock sold as boost, GiB/GB capacity confusion, driver count flagging disabled devices</strong></summary>

- **Root cause:** No documented fan/GPU-utilization interface exists for .NET Framework 4.8 WinForms;
  `MSAcpi_ThermalZoneTemperature` is a firmware thermal zone in tenths of kelvin, not a CPU-core sensor;
  `Win32_Processor.CurrentClockSpeed` often reports fixed base clock; decimal GB vs GiB made the same SSD look
  like two capacities (owner screenshot); PnP error 22/45 are normal disabled/not-connected states
- **Fix:** Score deducts only probed evidence and prints a not-counted list
  (temperature/TPM/SMART/battery/fan/GPU-utilization when not exposed); temperature prefers disk reliability
  counter, ACPI zone labelled as zone with kelvin conversion + plausibility range; clock labelled "reported";
  GiB primary everywhere with decimal GB stated once as same disk; driver problems exclude 22/45 and count them
  separately as normal
- all WMI properties verified on Microsoft Learn before coding
- **Prevention:** **A score/dashboard must state what it does not cover beside the number; label every sensor
  with its real source and unit conversion; never present reported/base values as live boost or zone values as
  core values; one unit system per screen; normal device states are not errors**

</details>

<details>
<summary><strong>2026-12-19 — Packaging rename risk: published exe renamed to `AIO_Helpdesk_<Version>.exe` but config left as `Optimizer.exe.config`, or tag/version drift publishing a misnamed ZIP</strong></summary>

- **Root cause:** .NET Framework loads the application configuration file named `<executable name>.exe.config`
  from the exe's folder (Microsoft Learn, "Configuring Apps by using Configuration Files"), so a mismatched
  config name fails silently (no error, settings just do not load); separately, `ci.yaml` accepted `X.X` tags
  unrelated to `version.txt` , so asset names could disagree with the app version
- **Fix:** `scripts/package-release.ps1` stages exe+config under the published names together, asserts both and
  that no `Optimizer.exe` ships, enforces ZIP leaf `AIO_Helpdesk_<Version>.zip` , validates version `X.Y.Z`
  (leading tag `v` stripped) and fails on tag vs `version.txt` mismatch (`version.txt` = single source of
  truth); workflows resolve/pass the same version
- the one hard-coded `Optimizer.exe` runtime fallback (scheduled-task exe path) now uses the running exe's
    actual name
- **Prevention:** **Renaming a published exe is a set, never a single file: exe + `.exe.config` + ZIP/artifact
  + SHA256SUMS + scheduled-task paths move together, and runtime code must resolve its own path
  (MainModule/base directory/FriendlyName), never a hard-coded build-output name.
- One version source of truth (`version.txt`); tags are validated against it and fail loudly on mismatch
    instead of publishing misnamed assets**

</details>

<details>
<summary><strong>2026-12-19 — Batch R1 design risks: GDI+ render sold as GPU stress, AdapterRAM sold as exact VRAM, camera presence becoming capture, timeline recording lost with dropped UI callback or leaking secrets</strong></summary>

- **Root cause:** `System.Drawing` GDI+ may execute on CPU or GPU by driver/OS and generates no DirectX compute
  load; `Win32_VideoController.AdapterRAM` is uint32 and under-reports/wraps above ~4 GiB; camera/mic
  functional tests touch privacy-sensitive media; `PanelUi.Ui` drops callbacks when the panel has no handle
  (Dashboard stuck-sampling bug class), and event details could embed webhook URLs
- **Fix:** Render check labelled "2D render smoke (GDI+, not GPU stress)" in UI/results/docs, no DXGI P/Invoke
  shipped unverified; AdapterRAM row prints the uint32/shared-memory caveat and points to Task Manager/dxdiag;
  camera is PnP presence only (no capture API called), audio is a tone + operator confirmation, typed test-box
  content is counted, never stored
- diagnostic timeline recording counts+records on the background thread before marshaling, store fields are
    URL-redacted/length-capped/counts-only and Record never throws into the scan/report path
- **Prevention:** **Name a test after what it actually loads (2D pipeline != GPU); print known WMI field limits
  beside the value; presence checks must not become capture; best-effort recording belongs on the producing
  thread, not in a droppable UI callback, and persisted event text is redacted/capped like delivery logs**

</details>

<details>
<summary><strong>2026-12-19 — Final review: sidebar overflow with 30+ tabs, INFO/WARN color conflation, missing i18n tab keys</strong></summary>

- **Root cause:** Navigation control had no scrolling (item list taller than window = unreachable modules,
  invisible in code review because each batch only added one tab); INFO reused warning amber so informational
  rows read as problems; new tabs relied on English fallback strings so VN labels silently stayed English
- **Fix:** Wheel+thumb+keyboard ensure-visible scrolling with clip under pinned menu; semantic severity tokens
  in Palette (Success/Warning/Danger/Info) as the only mapping; EN/VN key-parity check (614/614) added to
  review
- **Prevention:** **When a list/nav grows by accretion, check total height vs window at final review, not per
  batch; severity colors are semantic tokens, never per-panel literals, and INFO must not share WARN; every new
  tab/panel ships EN+VN keys in the same batch and parity is verified by script**

</details>

<details>
<summary><strong>2026-12-19 — CI MSBuild failed (owner pasted only the PowerShell wrapper exception `MSBuild failed.`, CSxxxx lines pending) after 1.0.3 + hover-expansion commits. Local reproduction: Roslyn csc (Microsoft.Net.Compilers.Toolset 4.11) against .NET Framework 4.8 reference assemblies, all 175 csproj Compile includes, `/warn:4 /warnaserror` (SMA + Shell32 COM stubbed locally only; both are real references in csproj) found 9 diagnostics: `CS0051` x3 RestoreUndoPanel public ctor with internal delegate parameter types; `CS0407` PreviewGlobal (returns List<string>) passed where PanelUi.Button expects Action; `CS0165` x2 unassigned `message` after short-circuit `&&` with `out`; `CS1501` x2 ScreenshotHelper calling own 1-arg `UnregisterHotkey` instead of P/Invoke `UnregisterHotKey(handle,id)` (case-sensitive); `CS0104` ambiguous `Formatting` (System.Xml vs Newtonsoft.Json) in WifiEncryptedExportHelper; `CS1690` warning-as-error accessing field of marshal-by-reference overlay form</strong></summary>

- **Root cause:** Batches were static-reviewed only (no compiler available on the Mac/VM at authoring time), so
  accessibility, delegate-return, definite-assignment, case-sensitive P/Invoke naming, ambiguous-using and
  CS1690 classes of error were invisible to grep-style review
- **Fix:** Ctor `public` ->`internal` (delegates/entry type are internal by design; MainForm is same assembly);
  button handler wrapped `delegate { PreviewGlobal(); }` ; `message` initialized to handler-unavailable text at
  both sites; P/Invoke calls corrected to `UnregisterHotKey` ; `Newtonsoft.Json.Formatting.Indented` fully
  qualified; overlay result/region copied to locals before member access.
- After fixes the same local Roslyn compile exits 0 with zero warnings; CI rerun still required to confirm
    MSBuild/packaging
- **Prevention:** **Static review cannot see compiler-only error classes.
- Before pushing a multi-batch change, compile the full csproj file set with Roslyn against net48 reference
    assemblies (warnaserror) when MSBuild is unavailable, or push one batch at a time so CI pinpoints the
    batch.
- Checklist additions: public members must not expose internal types (CS0051); method-group conversions must
    match return type (CS0407); `out` vars after short-circuit `&&` need initialization (CS0165); P/Invoke
    names are case-sensitive and must not shadow-collide with managed wrappers (CS1501); qualify enum names
    shared by two imported namespaces (CS0104); copy marshal-by-reference fields to locals (CS1690).
- Paste the first CSxxxx lines, not only the wrapper exception, when reporting CI failure**

</details>

<details>
<summary><strong>2026-12-19 — CI MSBuild failed again after the 9-error Roslyn fix (owner pasted wrapper only, then exact errors): `CS2001` source file not found x13 — Controls/BrowserAccountSecurityPanel.cs, BrowserAccountPostureHelper.cs, Controls/SecureErasePanel.cs, SecureEraseHelper.cs, Controls/OverviewPanel.cs, OverviewHealthHelper.cs, GpuPeripheralDiagnosticsHelper.cs, ScanHistoryStore.cs, AuditChainHelper.cs, AlertCenterHelper.cs, SoftwareLicenseHelper.cs, PlaybookHelper.cs, DriverInstallHelper.cs. All 13 verified present on the Mac disk and present as csproj Compile includes (175 total)</strong></summary>

- **Root cause:** Commit-scope gap: per-batch `git add` scopes given to the owner were not all run/committed,
  so csproj (committed) referenced files absent from the GitHub checkout.
- Local Roslyn compile cannot see this — it compiles the local disk, not the git index.
- Sibling files from the same batches that ARE tracked prove partial scope execution
- **Fix:** No code change: catch-all explicit `git add` of the 13 files plus same-batch siblings/docs/scripts
  (tracked files are no-ops), then verify with `git status` + `git ls-files` cross-check of every csproj
  Compile/Content/EmbeddedResource include before push.
- Residual risks audited: TreatWarningsAsErrors, Resources.resx 78 file-refs,
    Newtonsoft.Json.dll/feed.json/rules embedded+content — all present locally, fail only if uncommitted
- **Prevention:** **Before every push: (1) `git status --short` and account for every untracked/modified file
  under Optimizer/; (2) verify every csproj include is tracked (`git ls-files` vs csproj
  Compile/Content/EmbeddedResource list — script it, do not eyeball); (3) never assume a batch git-add scope
  was run — a committed csproj referencing uncommitted files is CS2001 on CI while local compile stays green.
- One catch-all commit beats thirteen missing files**

</details>

<details>
<summary><strong>2026-12-19 — Build OK on CI but clicking the exe on Windows showed NOTHING (silent, no dialog)</strong></summary>

- **Root cause:** Compound: (1) `app.manifest` (requireAdministrator) existed but csproj had NO
  `ApplicationManifest` element, so it was never embedded; elevation depended on self-relaunch.
- (2) Mutex was acquired BEFORE the admin check: non-elevated parent held it while spawning the elevated child,
    which could see already-running and exit; medium-integrity opening a high-integrity mutex can throw
    UnauthorizedAccessException with no try/catch.
- (3) Every pre-MainForm failure was silent: LoadSettings catch = Environment.Exit(0), UnhandledException
    handler log-only, unknown single argument fell through to silent return, DPI registry Convert.ToInt32
    unguarded, MainForm ctor (18 eager panels) unprotected.
- (4) MainForm launch cloak/Opacity=0 reveal had no failsafe if Shown/reveal was missed
- **Fix:** Embedded manifest via csproj `ApplicationManifest` ; elevation before mutex, mutex WaitOne(3s) +
  Abandoned/Unauthorized handling + already-running dialog with tray/Task-Manager guidance, exit 10; relaunch
  quoted args + UseShellExecute + catch => admin message exit 11
- startup trace log `%APPDATA%\AIO_Helpdesk\startup-trace.log` (milestones, never throws) + crash.log + fatal
    MessageBox with log path, LoadSettings fatal exit 12, Main wrap exit 13, ThreadException handler; unknown
    argument => message + open GUI; DPI TryParse; MainForm reveal failsafe timer 3s forces uncloak/Opacity=1.
- Roslyn compile all 175 files warnaserror exit 0 after fixes; CI + Windows launch smoke still required
- **Prevention:** **A manifest file in the repo is not an embedded manifest — verify ApplicationManifest in
  csproj and assert requireAdministrator in CI.
- Order startup: elevation, then single-instance.
- No silent exits: every error path shows a dialog (or is a documented silent switch), writes a trace/crash
    log, and exits non-zero.
- Cloaked/transparent launch windows need a timed reveal failsafe.
- First diagnostic for silent launch: Task Manager process alive? + startup-trace.log tail**

</details>

<details>
<summary><strong>2026-12-19 — Every CI build download had the identical name `AIO_Helpdesk_<Version>.zip`, so successive downloads collided/overwrote each other and builds could not be told apart (owner report)</strong></summary>

- **Root cause:** Published-name convention stamped only the version, which does not change between Preview
  builds of the same version
- **Fix:** Build-stamp rule: CI/preview ZIP + artifact `AIO_Helpdesk_<Version>_b<YYYYMMDD.HHmm>.<run>.zip` (UTC
  timestamp + `github.run_number` , unique per workflow run, generated once in `build.yml` and passed to
  `scripts/package-release.ps1 -BuildStamp` so artifact name and ZIP name match); exe/config inside ZIP stay
  clean
- GitHub Release asset stays clean `AIO_Helpdesk_<Version>.zip` via `-CleanZipName` in `ci.yaml` for stable
    release URLs; script validates stamp format and ZIP leaf name, defaults to generating a UTC stamp locally
- **Prevention:** **Preview/CI artifacts need a per-build unique name (UTC timestamp + CI run number), release
  assets need a stable clean name, and the exe inside keeps the clean published name.
- Generate the stamp once and pass it through — never compute it independently in workflow and script, or
    artifact and ZIP names drift apart**

</details>


### Pre-push checklist (all agents)

1. Re-read `README.md` , this file, `CHECKPOINT.md` , `ROADMAP.md` , top of `CHANGELOG.md` — multiple agents
  work here, state changes between sessions.
2. Catch order specific → base; no unreachable clauses (`CS0160`). Remember `TreatWarningsAsErrors` is on:
  warnings fail the build.
3. New files: namespace + usings + csproj include; conservative C# syntax only.
4. WinForms: marshal to UI thread, guard `IsHandleCreated` /`IsDisposed`, dispose timers/handles, keep sampling
  off the UI thread.
5. External tools/APIs: flags and properties verified from primary docs; child processes without shell, quoted
  arguments, timeout + cancellation, no orphan processes.
6. Packaging: confirm ZIP/artifact contains everything the app loads at runtime; pinned third-party binaries
  are hash-verified and never committed.
- Naming rule: exe/config inside ZIP always clean `AIO_Helpdesk_Tools_<Version>.exe(.config)` ; CI/preview ZIP
    + artifact build-stamped `AIO_Helpdesk_Tools_<Version>_b<YYYYMMDD.HHmm>.<run>.zip` (UTC +
    `github.run_number` , generated once in build.yml and passed as `-BuildStamp` so artifact name = ZIP name);
    GitHub Release asset clean `AIO_Helpdesk_Tools_<Version>.zip` (`ci.yaml` passes `-CleanZipName` ).
- Never reintroduce identical download names for successive builds.
7. Honest status: code is **not built** until GitHub Actions MSBuild is green, and **not verified** until
  Windows smoke test passes. Paste the first full CI error when reporting a failure.
8. **Commit naming:** after each change, before pushing, give the owner a ready-to-copy commit name
  `Preview_<Version>_<Short change or error name>` (e.g.
- `Preview_1.0.2_Fix YARA template unreferenced string` ).
- `<Version>` is the current confirmed baseline until the owner confirms a new version.
- See README "Commit Naming Convention".

---

## 🚫 Forbidden Actions

- Access `02_ProjectDocuments/` or copies
- Modify `OWNER_NOTES.md` or `change-history/`
- Commit secrets, real credentials, real infrastructure data
- Deploy without evidence review + risk assessment
- Create backups outside the R20 risky-batch/milestone rule, or prune backups without a shown list + owner
  confirmation
- Touch `01_OriginalSourceCode/` in any way (it is the original upstream source, unrelated to this project)
- Commit or push any backup (e.g. `_backup_v1.0.0/` ) to GitHub
- Skip evidence checks for deployment proposals

---

## 📋 Current State (v1.0.2 baseline)

**Completed Features:**
- System hardening (privacy, telemetry, services, startup, registry)
- Execution Control (extensions, interpreters, LOLBins)
- Network tools (ping, DNS, flush DNS, SHODAN)
- Hardware audit (CPU, RAM, disk, GPU, network, peripherals)
- Cleanup (temp, browser cache, recycle bin, BSOD dumps)
- UWP management (list/uninstall/restore)
- Report delivery (Teams, Slack, Discord, Telegram, Email)
- ISO 27001 audit report generator with SHA-256
- Silent mode with JSON templates
- CI/CD workflows (build, release, signpath)

**Ready for next phase:** Network Monitoring & Security features.

---

## 📁 Key Files Reference

| File | Purpose |
|------|---------|
| `Optimizer.sln` | VS Solution |
| `Optimizer.csproj` | Project file (SDK-style) |
| `Program.cs` | Entry point, CLI switches |
| `SilentOps.cs` | Template engine |
| `OptimizeHelper.cs` | All tweaks implementation |
| `Utilities.cs` | Registry, Services, IFEO helpers |
| `ReportDeliveryService.cs` | Multi-channel delivery |
| `AuditReportGenerator.cs` | ISO 27001 HTML report |
| `ApplicationConfigPanel.cs` | 5-tab config UI |
| `ExecutionControlPanel.cs` | Extension/Interpreter/LOLBin blocking |
| `Models/SilentConfig.cs` | Template schema |
| `.github/workflows/*.yml` | CI/CD pipelines |

---

## 🎯 Next Actions

1. **Push v1.0.0 to origin** (already tagged)
2. **Start Phase 1** - Network Adapter Monitor
3. **Follow KFR-01** - Ask before adding wiki knowledge
4. **Follow R20** - One verified backup before a risky batch (or after an owner-confirmed milestone); none for
  routine/docs/plan/test/handoff work; keep only the 5 latest

---

*This file applies MyLabs rules to AIO_Tools_ITHelpdesk. See `../../../AGENTS.md` for full workspace policy.*
<details>
<summary><strong>2026-12-19 — R2 design risks: audit-log overclaim, license-key leakage, alert nagging, PDF dependency</strong></summary>

- **Root cause:** Calling a local HMAC chain 'signed' implies non-repudiation; revealing/exporting keys leaks
  secrets; default-on alerts nag; a PDF library adds license/size/rendering risk
- **Fix:** Wording = tamper-evident with limits in UI/docs; keys masked, reveal explicit, in-memory only,
  excluded from CSV/audit/report, redaction strips key-shaped strings; alerts master default OFF +
  dedupe/snooze/dismiss-suppression; PDF = print guidance, zero dependency
- **Prevention:** **Local-key integrity is tamper-evidence only - never market it as a signature; secrets are
  reveal-on-click and never exported; alerts are opt-in with anti-nag dedupe; prefer OS print-to-PDF over a new
  dependency until owner approves one**

</details>


<details>
<summary><strong>2026-12-19 — General catalog cards clipped/overlapped vertically in owner screenshot; Overview still blank</strong></summary>

- **Root cause:** Fixed card height (86px) + fixed label heights/positions do not scale with font/DPI; Overview
  Dock=Fill inside AutoScroll tab + huge MinimumSize fought host scrolling
- **Fix:** Catalog = TableLayoutPanel auto-height rows, wrapping AutoSize labels, one switch + ON/OFF, detail
  in hover; Overview panel owns AutoScroll, root Dock=Top explicit height, no MinimumSize, layout refresh every
  resize
- **Prevention:** **Never fixed-height text cards or absolute label positions in scrollable feature lists; row
  height must come from layout preferred size at current font/DPI.
- One control owns scrolling per surface - never Dock=Fill + AutoScroll parent + MinimumSize together**

</details>


- **2026-12-19 Shell dock-order rule:** WinForms docks in reverse z-order (last child reserves its edge first).
- Never `BringToFront()` a docked shell bar (menu/status/header) after `Controls.Add` - it docks last, over the
    Fill content, covering buttons (owner Execution Control screenshot).
- Shell edges are reserved only via `ArrangeShellDockOrder()` (menu Top -> bottom status Bottom -> header Top
    -> sidebar Left -> page title Top -> content Fill).
- Panel headers/toolbars must be auto-height/wrapping (`PanelUi.Header`, AutoSize rows), never fixed-height
    rows that clip wrapped VN text at 150-200% DPI.
- General + Windows Features are ONE General tab; do not re-add a Windows Features tab/sidebar item - its
    sections/catalog stay classified inside General with OS gates (Win10/11, Win11 panel Win11-only).
- **2026-12-19 Toggle Catalog rule:** new toggles must be catalog entries with structured metadata and
  live-state reading from Windows (never Options cache); internal states ON/OFF/Managed/Unsupported/Unknown but
  UI shows only actual ON/OFF (detail in hover, disabled switch when unchangeable); verify-after-write; risky
  toggles confirm + restore-point prompt + undo record
- Defender/optional-feature/metered items guidance-only unless a documented safe reversible mechanism is
    verified.
- CS0509 lesson: StackPanel/ColumnsPanel are sealed - compose, do not inherit.

### Full-audit prevention rules (2026-12-19)

- Never report success from a switch position, selected count, or handler return alone: re-probe live state or
  label the result saved-state/unverified.
- Managed/policy states must carry direction; blank HMACs, incomplete scans, partial wipes/cleans and
  summary-only deliveries must never read as clean/complete.
- Destructive actions (kill, delete, empty bin, restore hosts, PATH/menu deletion) confirm first and report
  failures; backups precede overwrites.
- Downloads: HTTPS only, signature gate before auto-run, exit codes reported. Update claims require a matching
  asset + published hash, otherwise notify-only.
- Cross-process shared files (delivery log, audit chain) need a named mutex/claim lease and
  truncation/key-overwrite protection.
- Packaging deletes only a dedicated `AIO_Helpdesk_Tools_<Version>` folder and verifies exe FileVersion;
  workflow actions are SHA-pinned with version comments.

### Report language + computer health rules (2026-12-19, supersedes English-only)

- HTML report language follows the app language: English and Vietnamese fully localized; other app languages
  use documented English fallback stated in the report. Windows/collector evidence values stay verbatim. Never
  reintroduce an English-only report claim in code, hover text, README or docs.
- Section 11 COMPUTER HEALTH REPORT (I-X) uses real collectors only (OverviewHealthHelper,
  SystemDashboardHelper 30-day history, System Event Log WHEA/disk scan, SoftwareLicenseHelper masked key only,
  Win32_VideoController/OperatingSystem).
- Unknown/not-exposed = N/A or not counted, never PASS, never estimated; VM limits stated.
- Serial partial (last 4) or redacted per redaction settings; full OEM/license key never enters report data.
- Before snapshot is captured in memory at app open (background, never blocks startup); After at export.
- Metrics: health score, free system drive, startup enabled count, saved app-option tweaks applied count
    (labelled saved-state, not live probe), RAM %.
- Silent/scheduled reports honestly state Before unavailable.
- Health print CSS is scoped to section 11 only (page-break before/after, small fonts/tables, two-column) and
  tries to fit one printed page; content is never hidden to force fit, and print fit is unverified until owner
  prints on Windows.
- Contact everywhere appropriate (report footer, Options About, README): Design by Nguyen The Phuong -
  phuong.nguyenxnk@gmail.com - Whatsapp/Telegram: 0968677889. Footer also: Prepared by app name + version +
  actual date.

### YARA status verdict rule (2026-12-19, owner: status does not work)

- **Root causes:** findings/scan status bars were plain Labels that never got a verdict colour (only
  owner-drawn list cells were coloured via PanelUi.StatusColor); there was no Running state (stale green/red or
  grey stayed during a scan); Downloads/Temp quick buttons only filled the path box and never scanned;
  scheduled latest.json was written but never read back; Export/Copy overwrote the verdict bar
- concurrent scans raced _scanCancellation/_lastResult; early-error scan returns logged no verdict; per-process
    status was keyed by PID only (recycled PID could inherit a verdict).
- **Fix:** one verdict model `YaraScannerHelper.ScanVerdict` (NotScanned grey / Running amber / NoMatch green
  completed-only / Match red / Incomplete amber for cancel/timeout/error) drives both bars, findings row,
  process rows, scheduled bar, latest.json `verdict` field and app.log `verdict=` token on every exit path.
- Quick targets scan immediately.
- One scan at a time.
- Process identity = PID+name+start-time.
- ApplyTheme re-applies verdict colours after PanelUi.ApplyTheme resets labels.
- Prevention: **a status surface is not done when the text is set - every surface (column, bar, summary,
  scheduled) must show the same verdict colour, including Running and error/cancel paths, in EN and VN, light
  and dark; secondary feedback (export/copy) must never overwrite the verdict.**


<details>
<summary><strong>2026-12-19 — General/Options huge fonts (AutoScale font multiplication)</strong></summary>

- **Root cause:** WinForms AutoScale multiplies explicit child fonts on every pass; theme/language
  refresh never restored standard pt, so inflated fonts persisted (huge labels/rows, clipped switch).
- **Fix:** standard ramp 18/13/10/9/10/9 with idempotent `Typography.Pin`, re-pinned on
  scale/theme/language/show; geometry logs assert actual pt/bounds/DPI.
- **Prevention:** never multiply font pt by Draw.SI/DpiScale; geometry in device px, fonts in pt;
  any explicit-font control must re-pin after AutoScale; log pt in geometry assertions.

</details>


## License crash prevention (2026-12-19)

- ListView `SelectedIndexChanged` handlers must not re-render/re-select the same list without a reentrancy guard (stack-overflow crash).
- License keys: auto-show only documented own-machine exposure (OA3 full, installed partial last-5); never log/export/report keys or command lines containing keys; redact admin output.
