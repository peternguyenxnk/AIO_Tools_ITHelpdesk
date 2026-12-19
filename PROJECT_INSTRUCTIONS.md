# AIO_Tools_ITHelpdesk · Project Instructions

**Applies MyLabs InfraOps Workspace rules to this project.**

---

## 🔒 Strict Exclusions (R20, AGENTS.md)

**Never access, read, or modify:**
- `02_ProjectDocuments/` (anywhere in MyLabs)
- `00_Project_MGMT/OWNER_NOTES.md`
- `00_Project_MGMT/change-history/`
- `config.js` (contains secrets - in .gitignore)
- `01_OriginalSourceCode/` — the original upstream source, kept for reference only. It is **not part of this project**. Never touch it: do not list, read, copy, modify, build from, or commit it.
- `_backup_v1.0.0/` (local rollback backup — local only, never commit or push to GitHub)

**Use explicit paths only.** Skip any tool that cannot enforce these boundaries.

---

## 📋 Project-Specific Rules

### **Version & Baseline**
- **Current:** v1.0.3 Preview **in progress** since 2026-12-19 (Batch 0: backup + roadmap + version bump; scope in ROADMAP §6) — **not released/confirmed** until CI green + Windows 10/11 smoke test + owner confirmation. Last owner-confirmed baseline: v1.0.2 (Network Scanner & Monitoring, confirmed 2026-12-18; see README/CHANGELOG)
- **Previous baseline:** v1.0.0 (tagged `v1.0.0`, commit `6266f3b`)
- **Baseline backups:** `_backup_v1.0.0/` and `_backup_v1.0.2_2026-12-19/` (local only, `.gitignore` covers `_backup_*/` — never commit/push a backup to GitHub)
- **Rollback:** See `_backup_v1.0.0/ROLLBACK_INSTRUCTIONS.md`

### **Tech Stack**
- C# .NET Framework 4.8, WinForms
- Newtonsoft.Json (embedded via EmbeddedAssembly.cs)
- MSBuild / Visual Studio 2019/2022
- Target: Windows 7/8/10/11 + Server 2008-2022 (`/unsafe`)

### **Architecture**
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

## 📦 Backup Policy (R20)

**Only backup after owner verifies major milestone. Backups are local only — never commit or push a backup to GitHub.**
- ✅ v1.0.0 baseline created: `_backup_v1.0.0/` + git tag `v1.0.0`
- ❌ No backup for routine edits, wiki updates, lesson confirmations
- ❌ No backup for plan approvals, passing tests, handoffs

**Rollback options:** See `_backup_v1.0.0/ROLLBACK_INSTRUCTIONS.md`

---

## 🧠 Knowledge-First Rule (KFR-01)

**Before any new feature/module:** Ask owner if related knowledge should go to `01_Knowledge_Wiki/`. If yes, create knowledge file first.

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
- **Clearly separated code + clearly classified UI** for every new feature (helper = data/tests/process logic, panel = UI only), so troubleshooting stays easy
- **Conservative C#** for .NET Framework 4.8 / older MSBuild: no records, switch expressions, target-typed `new`, or nullable reference types unless the toolchain is verified to support them
- **Detailed tweak explanations:** every new tweak toggle gets a beginner hover entry in `Optimizer/TweakDescriptions.cs` (What it does / When ON / When OFF, plus Caution for security-relevant toggles — state what protection is lost, never encourage disabling protections). One-line tips alone are not enough for beginners.
- **Detailed feature explanations:** every new non-obvious feature control (button/checkbox/combo whose label does not fully explain its consequence) gets a beginner EN+VN hover entry in `Optimizer/FeatureDescriptions.cs` (What it does / What happens / If you don't, plus Caution for destructive/security actions stating consequence + reversibility), keyed by panel scope + exact label. Obvious controls (plain Refresh/Close/Cancel/Open folder/Copy) are skipped. Hover attachment is additive only — never change a handler to add a hover.
- **Signing / installer / auto-update rules (P1, 2026-12-19):** signing (`signpath.yaml`) and installer (`installer.yaml` + `installer/AIO_Helpdesk.iss`) workflows are **manual-only** and must never become required steps in unsigned CI/release; never hard-code a certificate thumbprint/subject or ship a self-signed/test-signed build as signed (label TEST CERTIFICATE ONLY); secrets live only in GitHub Actions secrets (`SIGNPATH_*`), never in repo/docs/logs. Auto-update is **opt-in** (Options toggle off by default), reads the GitHub Releases API without any embedded token, downloads only after an explicit user Yes click, SHA-256 verifies against the release `SHA256SUMS.txt` when published (mismatch = delete + fail, missing = labelled unverified), and **never** extracts/runs/installs/self-replaces silently. Version comparison uses assembly `X.Y.Z` (= `version.txt`), never the legacy `Program.GetCurrentVersionTostring()` `1.2` display value. Installer must preserve `{app}\logs` and user `config.js` on uninstall (no `[UninstallDelete]` for them) and keep its AppId GUID stable. Owner guide: `docs/RELEASE_SIGNING_INSTALLER.md`.

---


### Logging Standard (AppLog)

- All runtime logging goes through `Optimizer/AppLog.cs` (`Info`/`Warn`/`Error`/`Trace`/`Crash`); legacy `Logger.LogError` mirrors into `app.log` automatically.
- Primary log folder is `<exe folder>\logs\` (`app.log`, `startup-trace.log`, `crash.log`); fallback `%APPDATA%\AIO_Helpdesk\logs` when the exe folder is not writable. Logging must never throw or block startup.
- Log startup milestones, panel opens, and major actions (dispatch, YARA, diagnostics, utilities) with counts/outcomes only. **Never** log secrets, tokens, webhook URLs, passwords, config values, or report bodies; AppLog also redacts secret-looking `key=value` pairs and URL query strings as a second line of defense.
- Fatal/unhandled errors must log the **full stack trace** (`ex.ToString()`), never type+message alone.
- Rotation cap 5 MB × 3 archives; thread-safe; UTC ISO timestamps with pid/level/category.
- Every eager MainForm panel/phase init runs through `SafeInit(name, init)` so one failure cannot kill startup and the trace names the culprit. Deferred panels (`Forms/MainForm.LazyPanels.cs` factory registry, Overview eager only) get the same isolation on first open: bilingual placeholder + Retry instead of a blank tab, full stack in AppLog, and ctor/Overview/first-open durations traced — never claim a startup millisecond figure without reading `startup-trace.log` on Windows.

## 🐞 Build Issues Log & Prevention Rules

**Rule: every build/CI/runtime error encountered gets logged here with root cause + fix + prevention, so no agent repeats it. Read this section before writing code.**

| Date | Issue | Root cause | Fix | Prevention |
|------|-------|-----------|-----|------------|
| 2026-12-19 | Owner Windows feedback: menu bar missing, version under logo showed placeholder/wrong version, Overview tab blank white, Windows 11 tab name too narrow | No top MenuStrip existed (only sidebar + tray/context menus); `Program.Major/Minor` were legacy 1.2 while product is 1.0.3 and the `{VN}` placeholder was only replaced at the end of `Translate()`; Overview `ApplyLayout()` returned early when `ClientSize.Width==0` at first handle creation (DPI 192) leaving all cards un-added, with no forced layout/theme/data on Shown/selection | Restored classic File/View/Tools/Help MenuStrip (EN/VN, existing tabs/handlers) + sidebar forced visible/expanded at launch; version now from assembly version (1.0.3) + exe build stamp, set independently of translation in ctor/OnShown/Translate; Overview layout width fallback, loading status, themed background, `EnsureReady()` on Shown/selection/language with AppLog; tab renamed Windows Features / Tính năng Windows, Win11-only toggles suffixed `(Windows 11)` EN/VN | Displayed version must come from assembly/`version.txt` only, never legacy Major/Minor or translation placeholders; responsive panels must populate cards even at width 0 and expose an EnsureReady/loading/error path; rename a tab in Designer + i18n + fallback + hover catalog together and suffix platform-only toggles |
| 2026-12-19 | CI warning (not a failure): Node.js 20 deprecated, `actions/checkout@v4`, `actions/upload-artifact@v4`, `microsoft/setup-msbuild@v2`, `NuGet/setup-nuget@v2` forced onto Node 24 | Those majors declare the Node 20 action runtime; GitHub removed Node 20 from hosted runners and force-runs them on Node 24 | Updated all four workflows to the latest verified Node 24 majors: `actions/checkout@v7`, `actions/upload-artifact@v7`, `microsoft/setup-msbuild@v3`, `NuGet/setup-nuget@v4`. Breaking-change check: no workflow uses `pull_request_target`/`workflow_run` (checkout v7 fork-PR refusal) or git push with persisted credentials (v6 token moved out of `.git/config`); upload-artifact default archiving/name behaviour unchanged (`archive: false` in signpath.yaml is a v7 feature and now actually supported); setup-msbuild v3 / setup-nuget v4 are runtime-only bumps. Build-stamp, verify-package and `/selftest` steps untouched | **When adding/updating a GitHub Action, verify its latest major + `runs.using` runtime from the official repo releases; treat Node-runtime deprecation warnings as fix-now, and re-check breaking changes (triggers, credentials, artifact naming) before bumping majors** |
| 2026-12-19 | CI packaged `/selftest` FAIL `hover catalog duplicates`: duplicate MainForm label 'Check for update' / 'Kiểm tra cập nhật' (all other gates PASS: verify-package, version, logs, tools/rules, i18n 617, PDFsharp 6.2.4) | The P1 auto-update batch added a new detailed `FeatureDescriptions.cs` entry for the Options update button without removing the older short entry for the same scope+labels, so the catalog had two entries keyed `MainForm` + `Check for update`/`Kiểm tra cập nhật` | Removed the older short entry, kept the detailed auto-update EN/VN text (GitHub Releases API, Yes=download ZIP+SHA-256 verify, No=release page, never auto-install); scanned the whole catalog: 305 labels -> 303 unique, no other duplicate scope+label | **Before committing any hover-catalog change, run a duplicate scope+label scan of `FeatureDescriptions.cs` (and `TweakDescriptions.cs`) — the `/selftest` hover-duplicates check is a CI gate, not a substitute for the local check.** When adding an entry for an existing control, search the catalog for its EN+VN labels first and merge/replace instead of appending |
| 2026-12-19 | CI MSBuild `MSB4226` in `Optimizer.Tests.csproj(97,11)`: imported `Microsoft.CSharp.targets` not found under `...\MSBuild\Current\` (VS18/MSBuild 18 on windows-latest); main app built fine (`Optimizer -> bin\release\Optimizer.exe`) | Hand-written test project used `$(MSBuildExtensionsPath)\$(MSBuildToolsVersion)\Microsoft.CSharp.targets`, which resolves to `MSBuild\Current\` on VS18 — the targets file lives in `MSBuild\Current\Bin\`. The main `Optimizer.csproj` already used the canonical `$(MSBuildToolsPath)\Microsoft.CSharp.targets` (Microsoft Learn, MSBuild Toolset) | Changed test project import to `$(MSBuildToolsPath)\Microsoft.CSharp.targets`, matching `Optimizer.csproj`; scanned all live csproj (only these two outside backups/original source) — no other occurrence | **Old-style net48 csproj: always `$(MSBuildToolsPath)\Microsoft.CSharp.targets`; never compose targets paths from `MSBuildExtensionsPath`+`MSBuildToolsVersion`** (that pattern is only for the conditioned `Microsoft.Common.props` import at the top). When hand-writing a csproj, copy the import lines from the existing working project instead of writing them from memory; Roslyn-only verification cannot catch MSBuild import errors — first CI run of a new project file is the real test |
| 2026-12-19 | PDF library licensing trap (prevented, no build error): PDFsharp 6.5.0+ is dual AGPL-3.0/commercial with a mandatory license call, while 6.2.4 is the last MIT release | A routine "update packages" would silently cross the app into AGPL terms and break the build (license call missing) | Pinned PDFsharp-GDI 6.2.4 exactly in `packages.config` + explicit csproj references for the 11-DLL MIT closure; shipped `LICENSES/PDFSHARP-MIT.txt`; unit-test AGPL guard asserts the pin; packaging/verify-package/`/selftest` assert the DLLs beside the exe; decision recorded in `docs/PDF_LIBRARY_DECISION.md` | **Never update PDFsharp past 6.2.4 without owner legal review.** Verify any new dependency's exact-version license from its nuspec/package (not marketing pages) before adding it, and pin it with a test guard when a future version changes license |
| 2026-12-19 | App showed fatal dialog `ArgumentOutOfRangeException: Value of -1 is not valid for index` ~4.8 s into MainForm ctor (deterministic, DPI 192); earlier builds failed silently | Eager panel construction in the MainForm constructor had no isolation: one index -1 failure anywhere in ~30 panel/phase inits killed the whole startup, and the trace logged only exception type+message (no stack), so the culprit line was unidentifiable | `SafeInit` isolation + trace milestone before/after every panel/phase (incl. ModernTabs sub-inits), full stack trace in crash/app/startup-trace logs, selection preserved across `ReorderTabsForNavigation` TabPages.Clear() (Clear leaves SelectedIndex -1), SelectedIndex guards use Items.Count, exe-folder `logs\` via AppLog with AppData fallback | Never construct panels eagerly without isolation; never log an exception without its stack trace; treat every `IndexOf`/`SelectedIndex`/`Count-1` result as possibly -1 and guard before indexing; a silent failure is a bug — log it where the user can find it (exe folder) |
| 2026-12-18 | CI MSBuild `CS0160` in `Optimizer/Controls/PanelUi.cs`: previous catch already catches `InvalidOperationException` | `catch (InvalidOperationException)` was placed before `catch (ObjectDisposedException)`, but `ObjectDisposedException` **derives from** `InvalidOperationException`, making the second clause unreachable | Reordered: specific `ObjectDisposedException` first, then base `InvalidOperationException`, with an explanatory comment | **Catch clauses always go specific → base.** Know the hierarchy before writing multi-catch blocks (e.g. `ObjectDisposedException : InvalidOperationException`). After fixing one occurrence, scan all new files for the same pattern |
| 2026-12-18 | Missing `using System.Drawing;` in new panels (caught in static review, would fail CI) | New panel files used `Color`/`Font` without the import | Added the using to `YaraScannerPanel.cs` and `DiagnosticsPanel.cs` | For every new file, check: namespace, all usings for types used, and the `Optimizer.csproj` `<Compile Include>` entry |
| 2026-12-18 | Roadmap claimed YARA rules validate with `yara64.exe -C` | Assumed flag meaning instead of checking docs; `-C` actually means **compiled rules**, not validation | Validate by scanning an empty probe file; corrected ROADMAP/docs | **Never assume CLI flags/APIs.** Verify every external flag, WMI class/property, and API against primary documentation before coding (Evidence Rule R18) |
| 2026-12-18 | `rules/` folder was not in CI artifact or GitHub Release | Workflows uploaded only `Optimizer.exe` (+config); csproj had no `rules/` copy rule | `scripts/package-release.ps1` stages `tools/yara64.exe` + `rules/` + license into the release ZIP; csproj copies starter rules to local output | **Build success ≠ package correctness.** Verify artifact/ZIP contents against runtime-relative paths the app expects (`tools\yara64.exe`, `rules\*.yar`) |
| 2026-12-18 | CI packaging failed validating `rules/helpdesk_template.yar`: `unreferenced string "$placeholder"` | Template declared `$placeholder` but `condition: false` never referenced it; YARA treats unreferenced strings as a compile error | Changed condition to `$placeholder and false` (referenced, still never matches) | **Every declared YARA string must be referenced in the condition.** Keep the CI probe validation; it caught this before release. Rules stay external in `rules/` (not embedded in the exe) so IOC updates never require rebuilding/re-releasing the app |
| 2026-12-18 | Owner screenshots: tab titles truncated (`Scan Targe...`, `Device Healt...`), small left-hugging text, white strip right of YARA process list, Hardware single long column | `MoonTabs` used `TabSizeMode.Fixed` with zero padding; owner-drawn lists had fixed column sums narrower than wide windows (header area beyond columns is not owner-drawn); form grids used `Dock=Top+AutoSize` so percent columns shrank; Hardware was one designer tree | `MoonTabs` Normal mode + header padding + accent selected fill; last list column stretches on resize; form grids `Dock=Fill`; larger shared fonts; Hardware grouped tabs (`HardwarePanel`); Application Config renamed Report & Dispatch with channel icon tabs | **Layout must fill the window at wide sizes:** tab headers auto-size to full text, lists stretch last column, percent columns only work in Fill-docked grids, body font >=10pt. Screenshot-check wide + narrow before calling UI done |
| 2026-12-18 | Owner screenshots: abbreviated menu name (UWP Apps), Cleaner left cramped/right empty with Clean button cut, purple tick logo, Network tab only DNS+Ping | Labels used jargon abbreviations; Cleaner category column capped 38%/440px and summary had no pre-Analyze content; logo was recolored checkmark resource; network tools were scattered | Renamed to Uninstall Software (subtitle explains Store/UWP); Cleaner 44% column + guidance/selected-count summary; logo drawn in code (original mask vector, LogoArt); Network Toolbox classified tab (Overview/Traceroute/DNS/Port/Quick Fix) reusing helper/UI separation, shortcuts instead of duplicating Network Monitor | **Menu names must say what the feature does in plain words (no abbreviations); every two-pane layout needs useful content on both sides before any action runs; new tools get classified tabs + beginner hover + cancellable async** |

| 2026-12-18 | Owner screenshot: Hardware/Storage partitions listed twice identically, generic "Partition" names, 274.87 GB vs 256.0 GB confusion, "harddisk SSD / IDE / bus 11", alarming SMART INFO text, no badges | `IndiciumHelper.GetVolumes()` (and adapter/peripheral collectors) appended to static lists without clearing, so each refresh duplicated rows; decimal GB mixed with binary values; raw BusType/interface codes shown; not-exposed states worded as failures | Clear static lists per query + dedupe by identity (volume DeviceID, CPU name, NIC MAC) in panel and export; partition cards with label + Used/Free bars + low-space colors; GiB everywhere (decimal GB once in summary); BusType mapped to NVMe/SATA/USB/virtual; friendly "not exposed by this disk/bus" wording; PASS/INFO/WARN/FAIL badge chips (INFO amber) | **Collectors that fill static lists must clear them first, and UI/export dedupe by stable identity; one unit system per screen (GiB) with conversions stated once; never show raw enum codes to beginners; "not exposed" is INFO with a reason, never failure wording** |

| 2026-12-18 | Owner screenshot: Dashboard Live Monitor giant empty rings filling cards, labels clipped at top, values stuck "—", status stuck "Sampling..." | Constructor sampled before the panel handle existed (created in a not-yet-selected tab) and `PanelUi.Ui` **dropped** the completion callback when `!IsHandleCreated`, so `_sampling` never reset and every later sample was refused; gauge row was percent-height so cards stretched full-height and fixed-offset title/detail/sparkline clipped; delta metrics had no warm-up baseline; sample errors were swallowed | `PanelUi.Ui` queues callbacks for `HandleCreated` (exactly-once); sampling starts on handle/visibility/tab-show, ticks re-check visibility without latching busy flags; warm-up re-baseline + 450 ms second sample; bounded gauge row (~302 px, 2×2 wrap narrow) with zoned gauge geometry; errors surfaced in status/log | **Never drop a UI-marshal callback that resets state — queue it for HandleCreated or reset state outside it; never start async work in a constructor before the handle exists; busy flags must reset on every path incl. errors. Custom-drawn cards get bounded height + zoned geometry (diameter from min(zone w,h) with stroke inset), never percent-height stretch. Delta/rate metrics need a primed baseline + warm-up sample, and failures must be visible, not silent N/A** |

| 2026-12-18 | Batch B design risk: DPAPI migration could lose secrets if `config.js` were blanked before protection succeeded, or resurrect removed tokens from a stale protected store | Blanking config on save is destructive if encryption/IO fails; protected store outlives editor deletions | Protect first, blank only on success, plaintext fallback + status on failure; Save with zero secrets clears the protected store; explicit Restore-plaintext rollback; protected values win on load, plaintext still loads with warning | **Secret migration must be fail-safe: encrypt-then-blank, never blank-then-encrypt; define stale-store and rollback semantics up front; never log values, only counts/field names** |
| 2026-12-18 | Batch B design risk: delivery retry queue storing the report body or webhook URLs would leak audit data/secrets to disk; username redaction regex could mangle relative paths (`tools\yara64.exe`) | Queue needs enough state to retry; `DOMAIN\user` pattern also matches path segments | Queue stores metadata + local HTML path only (retry re-reads the artifact, fails honestly if missing), error text URL-stripped/truncated; DOMAIN\user pattern requires no path separator before/after and no dot in the user part | **Persistent queues/logs store references + metadata, never bodies or secrets; redaction patterns must be tested against paths/registry strings, not only the target format** |

| 2026-12-19 | Batch C design risk: weekly task with `/rl LIMITED` (schtasks default) would never send silently | App manifest is `requireAdministrator`, so a LIMITED task launch stops at a UAC prompt / fails; also a task created without `/it` and without `/rp` can prompt for a password at sign-in | Create with `/it` (logged-on only, no password stored) + `/rl HIGHEST` (same user, elevated, no prompt), strong UI confirmation explaining both; flags verified on Microsoft Learn schtasks create/query/delete before coding | **Check the app manifest/elevation model before choosing a scheduled-task run level; never store a task password to work around it - document the logged-on-only limitation instead** |
| 2026-12-19 | Batch C design risk: `/tr` argument quoting (exe path with spaces + switch) and PATH-resolved `schtasks.exe` | `/tr` value itself contains a quoted path, so naive quoting breaks the registered command; resolving schtasks via PATH could execute a planted binary beside the app | Per-argument Windows quoting (inner quotes backslash-escaped), absolute System32 `schtasks.exe`, no shell, timeout, async stdout+stderr (pipe-deadlock safe), exact command shown in confirmation | **Nested-quoted child-process arguments need the standard quoting rule, not string concatenation; system tools are invoked by absolute System32 path** |
| 2026-12-19 | Batch C design risk: asset snapshot/diff leaking or inventing data | Storing the raw serial in the snapshot duplicates a sensitive identifier; placeholder firmware serials (`To be filled by O.E.M.`) would fake a stable ID; free-space in the diff makes every compare noisy; assigned-user names differ from `Environment.UserName` so the generic redaction sweep misses them in diff exports | Snapshot stores serial as hash-only marker, placeholders rejected with hostname-only basis labelled, volatile values excluded from diff, assigned-user diff line explicitly masked on export | **Diff baselines store hashes/references, not raw identifiers; reject placeholder firmware values explicitly; redaction must cover values that differ from the current user, not only `Environment.UserName`** |

| 2026-12-19 | CI MSBuild `CS0219` in `Optimizer/HardwareDiagnosticsHelper.cs(202,18)`: variable `storageFound` assigned but never used (pushed commit #24) | Hardware-rework refactor left a tracking flag whose read was removed; `TreatWarningsAsErrors` turns the warning into a build failure | Use the flag meaningfully: it now gates an Info "not exposed" row when `MSFT_PhysicalDisk` returns no disks. No pragma/discard hacks | **Warnings are errors: after any refactor, scan touched files for assigned-but-never-read variables/fields (CS0219/CS0414/CS0649) before pushing; a leftover flag usually means a missing honest-state branch, not dead code to silence** |
| 2026-12-19 | Batch G design risks: report collectors leaking secrets or inventing assessment grades | Wi-Fi helper reads keys with `key=clear`; process publisher text is not a verified signer; Annex A controls without probed evidence could be fake-Passed; CVSS numbers without a CVE feed would be invented | Report collects Wi-Fi profile names only (never `key=clear`); publisher labelled unverified, signer not claimed; unprobed controls are Not Assessed; severity is qualitative likelihood x impact (ISO/IEC 27005 style), no CVSS claim; disclaimer printed in report | **Dispatched reports must never collect secrets even when an interactive tool may; label unverified identity as unverified; assessment grades require probed evidence, and severity scores require their methodology's inputs** |

| 2026-12-19 | Batch D design risks: quarantine moving system/locked files, rule-pack ZIP traversal/tampering, scheduled scan dispatch spam | A YARA match is only an indicator; ZIP entries can contain `../`/absolute paths and non-rule payloads; `ZipFile`/`ExtractToFile` need the `System.IO.Compression.FileSystem` assembly which is NOT referenced in the csproj (only `System.IO.Compression` is) | Quarantine refuses Windows/Program Files/running exe, copy+hash-verify+metadata before deleting the original, locked files roll back (no force-kill), restore never overwrites; rule packs are staged, traversal/payload/size-checked, manifest hashes + probe-compile verified before `rules\` is touched, previous rules backed up under `%APPDATA%` with rollback; ZIP read via `ZipArchive`+`entry.Open()` (Microsoft Learn verified) so no new reference is needed; scheduled scan dispatches only on matches/errors | **Destructive/security actions verify before mutating and keep a rollback: hash before+after, refuse protected paths, never overwrite, stage+validate untrusted archives (traversal, payload allowlist, size caps, manifest hashes, compile) before install, and check which assembly an API actually lives in before using it** |

| 2026-12-19 | Batch E design risk: hard-coding Cloudflare `speed.cloudflare.com/__down`/`__up` as a free speed-test API, or claiming ISP from ipify/Cloudflare trace | The endpoints are widely used by the browser speed test / `@cloudflare/speedtest` JS defaults, but Cloudflare's current Network Quality documentation requires an `Authorization: Bearer` token on every measurement request (private beta, authorized clients, byte budget, 401/403/429 cases); ipify and `/cdn-cgi/trace` documented responses contain IP (plus colo/loc) only, no ISP/organization | Speed test runs only against a user-entered test-file URL (download timing + ping latency; upload only to a user-entered POST URL, else honestly not measured); public IP shows source + timestamp and states ISP not available from that source; verification evidence cited in `NetworkExtrasHelper.cs` header, README and CHECKPOINT | **An endpoint being reachable/documented for one product (browser app, authorized API) does not make it a documented no-key endpoint for third-party apps - check the authorization section of the official docs, and only display fields the documented response actually contains** |

| 2026-12-19 | Batch 1 (v1.0.3) design risks: undo recorder recording cancelled changes, and restore-point creation reporting false success | Some tweak handlers ask first and revert the switch on No (System Restore, Uninstall OneDrive), so a recorder subscribed before the handler (or inferring old = not-new) would log changes that never applied; separately, since Windows 8 `CreateRestorePoint`/`SRSetRestorePoint` may skip creating a point inside the 24-hour window while still reporting success, and there is no `GetRestorePoints` WMI method (listing enumerates `SystemRestore` instances in `root\default`) | Recorder subscribes after each tweak handler and compares against last-known state (cancelled = back to last known = no record); undo/global sets suppress recording and write audit entries instead, then verify the switch actually moved; restore-point create reuses the CIS helper (`MODIFY_SETTINGS`=12, `BEGIN_SYSTEM_CHANGE`=100, Microsoft Learn verified) and is verified against the enumerated list, with skipped/System-Protection-off reported honestly | **Record state changes after the applying handler, against last-known state, never by inference; a success return code is not proof of creation — verify against the authoritative list and report throttled/skipped work as skipped. Check that a remembered API name (e.g. GetRestorePoints) actually exists in primary docs before coding against it** |

| 2026-12-19 | Batch 2 (v1.0.3) design risks: inventing CIS scored status/weights, and N/A semantics silently changing report scores | Existing 19-control data records level/risk/expected values but **no scored/not-scored flag and no pinned CIS Benchmark version**; separately, service-not-installed previously counted as PASS (`IsCompliant=true`), so reclassifying it N/A without updating report consumers would flip it to FAIL in report §3/risks | Score = PASS/applicable with **equal per-item weight** and methodology printed in-panel; scored status labelled "not recorded"; level definitions verified on cisecurity.org Benchmarks FAQ (L1 base/prompt, L2 defense-in-depth/can adversely affect, test first); `IsNotApplicable` added and **all consumers updated together** (panel score/filters, `SystemReportAssessment` denominator + risk skip, `SystemReportHtmlRenderer` N/A badge + helper expected text) | **Never invent benchmark metadata (IDs, scored status, weights, version) the data does not record - label it not-recorded and state the substitute methodology; when a status semantics change lands, grep every consumer of the old flag and update them in the same batch** |

| 2026-12-19 | Batch 3 (v1.0.3) design risks: over-claiming MFA/Windows Hello/account-type posture, and extension audit mutating or over-reading browser profiles | Documented Hello probe (`KeyCredentialManager.IsSupportedAsync`, `UserConsentVerifier.CheckAvailabilityAsync`) is WinRT/UWP and unavailable to .NET Framework 4.8 WinForms; cloud MFA lives on the IdP; `Win32_UserAccount.LocalAccount=True` covers both pure-local and Microsoft-linked profiles; Chromium enabled state lives in preference stores and Firefox granted permissions are not in the verified `extensions.json` fields relied on; profile files may be locked/corrupt and old version folders linger beside the installed copy | Label Hello/PIN/biometric + cloud MFA + Microsoft-vs-local **not verifiable** with EN+VN guidance (no registry guesses); audit is strictly read-only shared-read of manifest/`extensions.json` metadata only (never cookies/passwords/history, never modify profiles), newest version folder per ID, caps + corrupt/locked notes, Firefox permissions/Chromium enabled state stated not assessed; policy via `NetUserModalsGet` instead of locale-dependent `net accounts` parsing; badges are review prompts with legitimate-use wording | **Posture UI must distinguish probed facts from guidance: if the documented probe belongs to another runtime (WinRT) or the IdP, say not-verifiable instead of inventing a registry heuristic; read-only audits of other apps' data stores read only verified metadata fields, tolerate locked/corrupt files, and never touch secrets/history** |

| 2026-12-19 | Batch 4 (v1.0.3) design risks: Secure Erase over-claiming NIST assurance, wrong-target erasure, free-space fill starving the running system, filler cleanup failure | File overwrite is Clear-level only (metadata/journals/ADS/shadow copies/flash over-provisioned cells untouched) and multi-pass adds no NIST assurance; a preview can go stale (file replaced by a link, path moved into a protected tree); filling the system drive can break running Windows/apps; cancelled/failed filler writes can strand gigabytes | Label implemented vs guidance-only per tab (Purge/Destroy never execute in-app, no disk/partition erase code); 1-pass default with honest 3-pass wording; protected/link/UNC/drive-root refusal at preview AND re-checked per file at erase time, incomplete preview blocks erase, verification failure keeps the file, locked files reported never force-closed, typed confirmation + acknowledgement + double confirm; free-space wipe non-system drive only with ≥1 GiB/5% reserve rechecked per chunk and cleanup in `finally` with leftover-path reporting; certificate states verification limits + serial N/A honestly; NIST Rev. 1 definitions + Rev. 2 supersession verified on csrc.nist.gov before coding | **Destructive features: re-validate the target at execution time, not only at preview; state the exact assurance level the method guarantees (Clear != Purge) in UI and on the certificate; any fill/overwrite loop needs a reserve margin, cancel, and cleanup-in-finally with leftover reporting; guidance-only must be labelled where the button would be, never implied executed** |

| 2026-12-19 | Batch 5 (v1.0.3) design risks: health score inventing sensor coverage, ACPI zone sold as CPU temperature, reported clock sold as boost, GiB/GB capacity confusion, driver count flagging disabled devices | No documented fan/GPU-utilization interface exists for .NET Framework 4.8 WinForms; `MSAcpi_ThermalZoneTemperature` is a firmware thermal zone in tenths of kelvin, not a CPU-core sensor; `Win32_Processor.CurrentClockSpeed` often reports fixed base clock; decimal GB vs GiB made the same SSD look like two capacities (owner screenshot); PnP error 22/45 are normal disabled/not-connected states | Score deducts only probed evidence and prints a not-counted list (temperature/TPM/SMART/battery/fan/GPU-utilization when not exposed); temperature prefers disk reliability counter, ACPI zone labelled as zone with kelvin conversion + plausibility range; clock labelled "reported"; GiB primary everywhere with decimal GB stated once as same disk; driver problems exclude 22/45 and count them separately as normal; all WMI properties verified on Microsoft Learn before coding | **A score/dashboard must state what it does not cover beside the number; label every sensor with its real source and unit conversion; never present reported/base values as live boost or zone values as core values; one unit system per screen; normal device states are not errors** |

| 2026-12-19 | Packaging rename risk: published exe renamed to `AIO_Helpdesk_<Version>.exe` but config left as `Optimizer.exe.config`, or tag/version drift publishing a misnamed ZIP | .NET Framework loads the application configuration file named `<executable name>.exe.config` from the exe's folder (Microsoft Learn, "Configuring Apps by using Configuration Files"), so a mismatched config name fails silently (no error, settings just do not load); separately, `ci.yaml` accepted `X.X` tags unrelated to `version.txt`, so asset names could disagree with the app version | `scripts/package-release.ps1` stages exe+config under the published names together, asserts both and that no `Optimizer.exe` ships, enforces ZIP leaf `AIO_Helpdesk_<Version>.zip`, validates version `X.Y.Z` (leading tag `v` stripped) and fails on tag vs `version.txt` mismatch (`version.txt` = single source of truth); workflows resolve/pass the same version; the one hard-coded `Optimizer.exe` runtime fallback (scheduled-task exe path) now uses the running exe's actual name | **Renaming a published exe is a set, never a single file: exe + `.exe.config` + ZIP/artifact + SHA256SUMS + scheduled-task paths move together, and runtime code must resolve its own path (MainModule/base directory/FriendlyName), never a hard-coded build-output name. One version source of truth (`version.txt`); tags are validated against it and fail loudly on mismatch instead of publishing misnamed assets** |
| 2026-12-19 | Batch R1 design risks: GDI+ render sold as GPU stress, AdapterRAM sold as exact VRAM, camera presence becoming capture, timeline recording lost with dropped UI callback or leaking secrets | `System.Drawing` GDI+ may execute on CPU or GPU by driver/OS and generates no DirectX compute load; `Win32_VideoController.AdapterRAM` is uint32 and under-reports/wraps above ~4 GiB; camera/mic functional tests touch privacy-sensitive media; `PanelUi.Ui` drops callbacks when the panel has no handle (Dashboard stuck-sampling bug class), and event details could embed webhook URLs | Render check labelled "2D render smoke (GDI+, not GPU stress)" in UI/results/docs, no DXGI P/Invoke shipped unverified; AdapterRAM row prints the uint32/shared-memory caveat and points to Task Manager/dxdiag; camera is PnP presence only (no capture API called), audio is a tone + operator confirmation, typed test-box content is counted, never stored; diagnostic timeline recording counts+records on the background thread before marshaling, store fields are URL-redacted/length-capped/counts-only and Record never throws into the scan/report path | **Name a test after what it actually loads (2D pipeline != GPU); print known WMI field limits beside the value; presence checks must not become capture; best-effort recording belongs on the producing thread, not in a droppable UI callback, and persisted event text is redacted/capped like delivery logs** |

| 2026-12-19 | Final review: sidebar overflow with 30+ tabs, INFO/WARN color conflation, missing i18n tab keys | Navigation control had no scrolling (item list taller than window = unreachable modules, invisible in code review because each batch only added one tab); INFO reused warning amber so informational rows read as problems; new tabs relied on English fallback strings so VN labels silently stayed English | Wheel+thumb+keyboard ensure-visible scrolling with clip under pinned menu; semantic severity tokens in Palette (Success/Warning/Danger/Info) as the only mapping; EN/VN key-parity check (614/614) added to review | **When a list/nav grows by accretion, check total height vs window at final review, not per batch; severity colors are semantic tokens, never per-panel literals, and INFO must not share WARN; every new tab/panel ships EN+VN keys in the same batch and parity is verified by script** |

| 2026-12-19 | CI MSBuild failed (owner pasted only the PowerShell wrapper exception `MSBuild failed.`, CSxxxx lines pending) after 1.0.3 + hover-expansion commits. Local reproduction: Roslyn csc (Microsoft.Net.Compilers.Toolset 4.11) against .NET Framework 4.8 reference assemblies, all 175 csproj Compile includes, `/warn:4 /warnaserror` (SMA + Shell32 COM stubbed locally only; both are real references in csproj) found 9 diagnostics: `CS0051` x3 RestoreUndoPanel public ctor with internal delegate parameter types; `CS0407` PreviewGlobal (returns List<string>) passed where PanelUi.Button expects Action; `CS0165` x2 unassigned `message` after short-circuit `&&` with `out`; `CS1501` x2 ScreenshotHelper calling own 1-arg `UnregisterHotkey` instead of P/Invoke `UnregisterHotKey(handle,id)` (case-sensitive); `CS0104` ambiguous `Formatting` (System.Xml vs Newtonsoft.Json) in WifiEncryptedExportHelper; `CS1690` warning-as-error accessing field of marshal-by-reference overlay form | Batches were static-reviewed only (no compiler available on the Mac/VM at authoring time), so accessibility, delegate-return, definite-assignment, case-sensitive P/Invoke naming, ambiguous-using and CS1690 classes of error were invisible to grep-style review | Ctor `public`->`internal` (delegates/entry type are internal by design; MainForm is same assembly); button handler wrapped `delegate { PreviewGlobal(); }`; `message` initialized to handler-unavailable text at both sites; P/Invoke calls corrected to `UnregisterHotKey`; `Newtonsoft.Json.Formatting.Indented` fully qualified; overlay result/region copied to locals before member access. After fixes the same local Roslyn compile exits 0 with zero warnings; CI rerun still required to confirm MSBuild/packaging | **Static review cannot see compiler-only error classes. Before pushing a multi-batch change, compile the full csproj file set with Roslyn against net48 reference assemblies (warnaserror) when MSBuild is unavailable, or push one batch at a time so CI pinpoints the batch. Checklist additions: public members must not expose internal types (CS0051); method-group conversions must match return type (CS0407); `out` vars after short-circuit `&&` need initialization (CS0165); P/Invoke names are case-sensitive and must not shadow-collide with managed wrappers (CS1501); qualify enum names shared by two imported namespaces (CS0104); copy marshal-by-reference fields to locals (CS1690). Paste the first CSxxxx lines, not only the wrapper exception, when reporting CI failure** |
| 2026-12-19 | CI MSBuild failed again after the 9-error Roslyn fix (owner pasted wrapper only, then exact errors): `CS2001` source file not found x13 — Controls/BrowserAccountSecurityPanel.cs, BrowserAccountPostureHelper.cs, Controls/SecureErasePanel.cs, SecureEraseHelper.cs, Controls/OverviewPanel.cs, OverviewHealthHelper.cs, GpuPeripheralDiagnosticsHelper.cs, ScanHistoryStore.cs, AuditChainHelper.cs, AlertCenterHelper.cs, SoftwareLicenseHelper.cs, PlaybookHelper.cs, DriverInstallHelper.cs. All 13 verified present on the Mac disk and present as csproj Compile includes (175 total) | Commit-scope gap: per-batch `git add` scopes given to the owner were not all run/committed, so csproj (committed) referenced files absent from the GitHub checkout. Local Roslyn compile cannot see this — it compiles the local disk, not the git index. Sibling files from the same batches that ARE tracked prove partial scope execution | No code change: catch-all explicit `git add` of the 13 files plus same-batch siblings/docs/scripts (tracked files are no-ops), then verify with `git status` + `git ls-files` cross-check of every csproj Compile/Content/EmbeddedResource include before push. Residual risks audited: TreatWarningsAsErrors, Resources.resx 78 file-refs, Newtonsoft.Json.dll/feed.json/rules embedded+content — all present locally, fail only if uncommitted | **Before every push: (1) `git status --short` and account for every untracked/modified file under Optimizer/; (2) verify every csproj include is tracked (`git ls-files` vs csproj Compile/Content/EmbeddedResource list — script it, do not eyeball); (3) never assume a batch git-add scope was run — a committed csproj referencing uncommitted files is CS2001 on CI while local compile stays green. One catch-all commit beats thirteen missing files** |

| 2026-12-19 | Build OK on CI but clicking the exe on Windows showed NOTHING (silent, no dialog) | Compound: (1) `app.manifest` (requireAdministrator) existed but csproj had NO `ApplicationManifest` element, so it was never embedded; elevation depended on self-relaunch. (2) Mutex was acquired BEFORE the admin check: non-elevated parent held it while spawning the elevated child, which could see already-running and exit; medium-integrity opening a high-integrity mutex can throw UnauthorizedAccessException with no try/catch. (3) Every pre-MainForm failure was silent: LoadSettings catch = Environment.Exit(0), UnhandledException handler log-only, unknown single argument fell through to silent return, DPI registry Convert.ToInt32 unguarded, MainForm ctor (18 eager panels) unprotected. (4) MainForm launch cloak/Opacity=0 reveal had no failsafe if Shown/reveal was missed | Embedded manifest via csproj `ApplicationManifest`; elevation before mutex, mutex WaitOne(3s) + Abandoned/Unauthorized handling + already-running dialog with tray/Task-Manager guidance, exit 10; relaunch quoted args + UseShellExecute + catch => admin message exit 11; startup trace log `%APPDATA%\AIO_Helpdesk\startup-trace.log` (milestones, never throws) + crash.log + fatal MessageBox with log path, LoadSettings fatal exit 12, Main wrap exit 13, ThreadException handler; unknown argument => message + open GUI; DPI TryParse; MainForm reveal failsafe timer 3s forces uncloak/Opacity=1. Roslyn compile all 175 files warnaserror exit 0 after fixes; CI + Windows launch smoke still required | **A manifest file in the repo is not an embedded manifest — verify ApplicationManifest in csproj and assert requireAdministrator in CI. Order startup: elevation, then single-instance. No silent exits: every error path shows a dialog (or is a documented silent switch), writes a trace/crash log, and exits non-zero. Cloaked/transparent launch windows need a timed reveal failsafe. First diagnostic for silent launch: Task Manager process alive? + startup-trace.log tail** |

| 2026-12-19 | Every CI build download had the identical name `AIO_Helpdesk_<Version>.zip`, so successive downloads collided/overwrote each other and builds could not be told apart (owner report) | Published-name convention stamped only the version, which does not change between Preview builds of the same version | Build-stamp rule: CI/preview ZIP + artifact `AIO_Helpdesk_<Version>_b<YYYYMMDD.HHmm>.<run>.zip` (UTC timestamp + `github.run_number`, unique per workflow run, generated once in `build.yml` and passed to `scripts/package-release.ps1 -BuildStamp` so artifact name and ZIP name match); exe/config inside ZIP stay clean; GitHub Release asset stays clean `AIO_Helpdesk_<Version>.zip` via `-CleanZipName` in `ci.yaml` for stable release URLs; script validates stamp format and ZIP leaf name, defaults to generating a UTC stamp locally | **Preview/CI artifacts need a per-build unique name (UTC timestamp + CI run number), release assets need a stable clean name, and the exe inside keeps the clean published name. Generate the stamp once and pass it through — never compute it independently in workflow and script, or artifact and ZIP names drift apart** |

| 2026-12-19 | P0 gate design risks: `/selftest` exit code lost in PowerShell/CI, and 'headless, no admin' overclaim | The exe is GUI-subsystem (WinExe): PowerShell does not wait for it and `$LASTEXITCODE` is unreliable, so a naive `& $exe /selftest` gate can pass on a failing selftest; separately the embedded `requireAdministrator` manifest UAC-prompts ANY launch, so /selftest cannot honestly be called admin-free | CI + docs use `Start-Process -Wait -PassThru` and check `ExitCode`; /selftest is routed before mutex/elevation/GUI/settings and documented as no-GUI/no-privilege-needed but UAC-prompted; CS2001 recurrence is gated by `scripts/check-tracked-includes.ps1`/`.sh` in CI and pre-push | **For a WinExe, never read `$LASTEXITCODE` after a direct call — use Start-Process -Wait -PassThru; never claim a manifest-elevated exe runs without UAC; run the tracked-include gate before every push** |

| 2026-12-19 | P0 lazy-panel design risks: deferred panel breaking navigation/theme/language/hover, blank tab on factory failure, background behavior silently changing | Panel fields/timers/config were assumed eager; a non-selected TabPage has no handle, so HandleCreated/visibility-driven panel work already started at first selection, but theme/hover attachment and tab-label refresh happened once at startup for eager panels | Factory registry in `Forms/MainForm.LazyPanels.cs` (placeholder TabPages keep order/labels/glyphs/sidebar; construction on first `SelectedIndexChanged`, placeholder painted first, failure keeps bilingual placeholder + Retry with hover entry, stack logged like SafeInit); after construction re-apply `ThemeManager.Apply` + `TweakDescriptions`/`FeatureDescriptions`; placeholders + the 4 previously unrefreshed tab labels follow language switches; audited that Report config/CIS restore/YARA ReportStore/scheduled CLI/alert checks live in helpers/`Program.cs`, not panels | Any new panel tab registers a lazy factory (Overview-style eager only with a recorded reason); new placeholder/loading controls get EN+VN beginner hover; verify every tab opens once EN+VN on Windows and read first-open durations from `startup-trace.log` instead of inventing ms |

| 2026-12-19 | P1 unit-test design risks: linked test includes repeating CS2001, gate false-flagging legacy forms, tests touching real user logs | A test project linking Optimizer sources adds a second csproj whose includes the P0 tracked-include gate did not check (same untracked-include trap); the P0 reverse check also flags the 6 intentionally excluded legacy forms on the real tree; AppLog rotation tests seeding a fallback `%APPDATA%` log folder would touch real user logs | Gate extended to `Optimizer.Tests.csproj` (linked includes + reverse check) in both `.ps1`/`.sh`, with an exact 6-file legacy allowlist (`FileUnlockForm`/`SplashForm`/`SubForm` + designers); harness refuses to seed/clean logs unless the log folder is under the test exe folder; plain console asserts + exit code instead of unverified MSTest NuGet restore; pure logic extracted verbatim with delegation instead of referencing the WinExe or copying logic into tests | Every new project/csproj must be added to the tracked-include gate in the same batch; intentional csproj exclusions must be named in the gate allowlist with a comment, never silently ignored; tests must be deterministic, offline, secret-free and write only to their own temp/exe folders; run `Optimizer.Tests` (CI does, before packaging) after touching any pure helper |

| 2026-12-19 | P2 design risks: invented CIS IDs for Microsoft settings, DXGI COM interop errors, restore re-enabling RDP, sidebar header repetition, DPI-192 truncation | CIS Benchmark IDs are licensed/pinned data the app does not record, so new Microsoft settings cannot honestly carry CIS numbers; DXGI vtable/GUID mistakes fail only at runtime on Windows; a generic "restore default" for RDP-disabled would re-open the listener; headers derived from module runs repeat if a module reappears (Options=Utilities after Reporting); fixed-width buttons/labels truncate long VN captions at 200 % DPI | New checks labelled app-local `MS-BL-01`…`MS-BL-10`, Level `MS`, source printed per item/report/asset, `DisplayId` never prefixes MS-BL with "CIS"; DXGI via documented `CreateDXGIFactory1`/`EnumAdapters1`/`GetDesc1` only, placeholder vtable slots in `dxgi.h` order, software/remote labelled, shared RAM never called VRAM, temp/fan/util stay N/A, failure = INFO row; `RestoreSupported=false` for MS-BL-09, Restore All/Global Restore skip + count it; pure `NavGroupLayout` from contiguous runs + Options as own `System` group; button auto-widen to measured caption, header ellipsis, sidebar truncation tooltip, scaled toggle minimum | Never invent CIS IDs/scored flags — label Microsoft baseline settings honestly; verify COM GUIDs/vtable/struct layout from primary headers and smoke on real GPU hardware before claiming; restore only where safe and count skips; keep tab order module-contiguous when adding tabs; measure text instead of trusting fixed widths at high DPI |

| 2026-12-19 | P3 design risks: readiness tab drifting into a fake backend (invented default endpoint, example-domain placeholder, dormant invalid settings activating later, manifest self-claims treated as trust, endpoint/secrets leaking into logs), and .gitignore giving false safety for already-tracked forbidden paths | No default endpoint anywhere (panel placeholder included); pure `CloudReadinessCore` validation rejects http/credentials/query/fragment/placeholder/loopback, enabling requires a valid endpoint, invalid stored settings fail closed on load, payload schema versions are const-v1 with unknown-version rejection, script trust requires hash+WinVerifyTrust+pinned signer with manifest claims ignored, AppLog records decisions only. `.gitignore` cannot untrack files, so `scripts/pre-push-check.*` fails on forbidden **staged** paths and warns on forbidden **tracked** paths (owner `git rm --cached`); explicit-path staging only, never `git add .`. Server stays design-only (`docs/cloud/README.md`) until owner-approved Phase 0. |

### Pre-push checklist (all agents)

1. Re-read `README.md`, this file, `CHECKPOINT.md`, `ROADMAP.md`, top of `CHANGELOG.md` — multiple agents work here, state changes between sessions.
2. Catch order specific → base; no unreachable clauses (`CS0160`). Remember `TreatWarningsAsErrors` is on: warnings fail the build.
3. New files: namespace + usings + csproj include; conservative C# syntax only.
3b. P0 gates: run `scripts/check-tracked-includes.sh` (or `.ps1`) — every csproj include tracked, every `Optimizer/*.cs` included; after packaging, `scripts/verify-package.ps1` + packaged `/selftest` must pass (docs/SMOKE_TEST.md).
3c. PDF library pin: PDFsharp-GDI must stay **6.2.4** (last MIT; 6.5.0+ is AGPL/commercial). Never run a blanket NuGet update; `Optimizer.Tests` fails CI if the pin changes. See `docs/PDF_LIBRARY_DECISION.md`.
3d. P1 unit tests: after touching a pure helper (`ByteSize`, `AppLog`, `AssetIdHelper`, `CisScoreHelper`, `ImageCompressionLevels`, `ReportRedactionText`, `CatalogValidation`, `BuildStampNaming`, `DxgiAdapterHelper` pure formatting, `NavGroupLayout`), build the solution and run `Optimizer.Tests\bin\Release\Optimizer.Tests.exe .` — exit 0 required; CI runs it before packaging. New pure logic gets a check in `Optimizer.Tests/Program.cs` in the same batch; never copy product logic into the tests (link or extract instead).
3e. P3 repo hygiene: run `scripts/pre-push-check.sh` (or `.ps1`) before pushing — forbidden staged paths (`01_OriginalSourceCode/`, `02_ProjectDocuments/`, `00_Project_MGMT/`, `_backup_*/`/`backups/`, `config.js`, `bin/`/`obj/`/`package/`, `*.zip`/`*.pfx`/`*.key`) fail, forbidden tracked paths warn (owner `git rm --cached`), version.txt/AssemblyInfo/CHANGELOG must agree. Cloud: never add a default/invented endpoint, never log endpoint/group/thumbprints, unknown payload schema versions are rejected (docs/cloud/README.md). Dead-code removal is owner-approved batches only (docs/REPO_HYGIENE.md list).
4. WinForms: marshal to UI thread, guard `IsHandleCreated`/`IsDisposed`, dispose timers/handles, keep sampling off the UI thread.
5. External tools/APIs: flags and properties verified from primary docs; child processes without shell, quoted arguments, timeout + cancellation, no orphan processes.
6. Packaging: confirm ZIP/artifact contains everything the app loads at runtime; pinned third-party binaries are hash-verified and never committed. Naming rule: exe/config inside ZIP always clean `AIO_Helpdesk_<Version>.exe(.config)`; CI/preview ZIP + artifact build-stamped `AIO_Helpdesk_<Version>_b<YYYYMMDD.HHmm>.<run>.zip` (UTC + `github.run_number`, generated once in build.yml and passed as `-BuildStamp` so artifact name = ZIP name); GitHub Release asset clean `AIO_Helpdesk_<Version>.zip` (`ci.yaml` passes `-CleanZipName`). Never reintroduce identical download names for successive builds.
7. Honest status: code is **not built** until GitHub Actions MSBuild is green, and **not verified** until Windows smoke test passes. Paste the first full CI error when reporting a failure.
8. **Commit naming:** after each change, before pushing, give the owner a ready-to-copy commit name `Preview_<Version>_<Short change or error name>` (e.g. `Preview_1.0.2_Fix YARA template unreferenced string`). `<Version>` is the current confirmed baseline until the owner confirms a new version. See README "Commit Naming Convention". 

---

## 🚫 Forbidden Actions

- Access `02_ProjectDocuments/` or copies
- Modify `OWNER_NOTES.md` or `change-history/`
- Commit secrets, real credentials, real infrastructure data
- Deploy without evidence review + risk assessment
- Create backups outside R20 milestones
- Touch `01_OriginalSourceCode/` in any way (it is the original upstream source, unrelated to this project)
- Commit or push any backup (e.g. `_backup_v1.0.0/`) to GitHub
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
4. **Follow R20** - No backup until next major milestone verified by owner

---

*This file applies MyLabs rules to AIO_Tools_ITHelpdesk. See `../../../AGENTS.md` for full workspace policy.*
| 2026-12-19 | R2 design risks: audit-log overclaim, license-key leakage, alert nagging, PDF dependency | Calling a local HMAC chain 'signed' implies non-repudiation; revealing/exporting keys leaks secrets; default-on alerts nag; a PDF library adds license/size/rendering risk | Wording = tamper-evident with limits in UI/docs; keys masked, reveal explicit, in-memory only, excluded from CSV/audit/report, redaction strips key-shaped strings; alerts master default OFF + dedupe/snooze/dismiss-suppression; PDF = print guidance, zero dependency | **Local-key integrity is tamper-evidence only - never market it as a signature; secrets are reveal-on-click and never exported; alerts are opt-in with anti-nag dedupe; prefer OS print-to-PDF over a new dependency until owner approves one** |
