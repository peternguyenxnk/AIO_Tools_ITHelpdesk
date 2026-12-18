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
- **Current:** v1.0.2 (Network Scanner & Monitoring — confirmed by owner 2026-12-18 as the current baseline; see README/CHANGELOG)
- **Previous baseline:** v1.0.0 (tagged `v1.0.0`, commit `6266f3b`)
- **Baseline backup:** `_backup_v1.0.0/` (local only, in .gitignore — never push to GitHub)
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

---

## 🐞 Build Issues Log & Prevention Rules

**Rule: every build/CI/runtime error encountered gets logged here with root cause + fix + prevention, so no agent repeats it. Read this section before writing code.**

| Date | Issue | Root cause | Fix | Prevention |
|------|-------|-----------|-----|------------|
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

### Pre-push checklist (all agents)

1. Re-read `README.md`, this file, `CHECKPOINT.md`, `ROADMAP.md`, top of `CHANGELOG.md` — multiple agents work here, state changes between sessions.
2. Catch order specific → base; no unreachable clauses (`CS0160`). Remember `TreatWarningsAsErrors` is on: warnings fail the build.
3. New files: namespace + usings + csproj include; conservative C# syntax only.
4. WinForms: marshal to UI thread, guard `IsHandleCreated`/`IsDisposed`, dispose timers/handles, keep sampling off the UI thread.
5. External tools/APIs: flags and properties verified from primary docs; child processes without shell, quoted arguments, timeout + cancellation, no orphan processes.
6. Packaging: confirm ZIP/artifact contains everything the app loads at runtime; pinned third-party binaries are hash-verified and never committed.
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