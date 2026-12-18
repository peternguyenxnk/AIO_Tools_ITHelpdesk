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