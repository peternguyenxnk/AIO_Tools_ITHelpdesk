# YARA Best-Practice Sidecar — Comparison & Combined Design

> Batch 2026-12-19 (Preview 1.0.3, pending CI + Windows smoke).
> Reference: official YARA command-line documentation
> (<https://yara.readthedocs.io/en/latest/commandline.html>) and the
> generic best-practice sidecar pattern (async service, bounded
> threads/timeout, validate-before-spawn, never auto-delete).

## Comparison: before this batch vs best practice

| Area | Before | Best practice | Combined result |
|---|---|---|---|
| API shape | Synchronous `Scan()` wrapped in `Task.Run` by the panel; `Finding`/`ScanResult` only | Async service with match/result models | `YaraMatch`, `YaraScanResult`, `YaraScanOptions`, `ScanPathAsync`, `ScanTargetsAsync` added; legacy models kept as lossless adapters for quarantine/report/scheduled scan |
| Cancellation | `CancellationToken` polled, child killed | Token + hard timeout + clean kill | Kept, plus bounded 5 s clean-exit wait and async-reader cancel so a stuck pipe cannot hang a scan |
| Flags | `-N -a <user> -z -p <up to 4> -r?` | `-w -p 2 -a 20 -r` for a directory | `-w -N -p 2 -z` always; `-r` for recursive directories; `-a 20` is the `ScanPathAsync` default. The helpdesk multi-target scan keeps the operator timeout (default 300 s, minimum 20 s) as `-a`, because `-a` aborts the **whole** directory scan — a fixed 20 s would make Downloads/Startup scans permanently Incomplete on slow PCs |
| Encoding | Default (ANSI code page) stdout/stderr | UTF-8 | `StandardOutputEncoding`/`StandardErrorEncoding` = UTF-8 (no BOM) |
| Parsing | First token = rule, rest = target (spaces OK) | Same, paths with spaces preserved | Kept, tab separator also accepted; arguments quoted per CommandLineToArgvW, no shell |
| Validation | Engine exists, rule count > 0, target count > 0 | Validate engine/rules/target before spawn | `ValidateScanInputs`: engine file, every rule exists + `.yar`/`.yara` + non-empty, every file/folder target exists, process PID > 0 — all before spawning; shared by scan and rule validation |
| Match action | Manual quarantine only | Never auto-delete/quarantine on match | Unchanged and documented in code: a match is an indicator; quarantine stays manual + confirmed + restorable |
| Baseline rules | Never-matching template only | Low-false-positive baseline with meta | `rules/windows_baseline.yar` (5 rules, see below) |
| Packaging | Release ZIP bundles `tools/` + `rules/`; dev build had no rules copy | Rules copied to output | csproj `Content` + `Link` + `CopyToOutputDirectory=PreserveNewest` for baseline + template. The engine binary stays out of git: CI bundles the pinned, hash-verified `tools/yara64.exe` |
| Verdict | Grey/amber/green/red, green only after completed no-match | Same honesty | Preserved exactly; `YaraScanResult.Completed`/`Verdict` encode it |
| Extras kept | YARA Forge packs (digest/confirm/compile-validate/enable-disable/rollback), scheduled scan, Scan Targets layout, process scan, SHA-256 findings, ISO report section | — | All preserved, untouched except the panel now awaits `ScanTargetsAsync` |

## Baseline rules (`rules/windows_baseline.yar`)

Low false-positive triage only; severity capped at `medium`, every
rule carries `description`/`author`/`severity`/`false_positive`/`date`
meta, PE rules require `uint16(0) == 0x5A4D` plus a `filesize` cap,
and every declared string is referenced in its condition:

1. `Baseline_PE_Process_Injection_Imports` — PE imports
   VirtualAllocEx + WriteProcessMemory + CreateRemoteThread.
2. `Baseline_PE_RWX_Section` — a PE section is read+write+execute.
3. `Baseline_PE_Encoded_PowerShell` — PE with PowerShell +
   encoded-command/Base64 indicators.
4. `Baseline_Encoded_PowerShell_Script` — script combining
   PowerShell + `-encodedcommand` + IEX/download/Base64.
5. `Baseline_LOLBin_Download_Indicators` — certutil `-urlcache`,
   bitsadmin `/transfer`, mshta+http, or regsvr32 `/i:http`
   combinations.

## Rule syntax guard (2026-12-19 owner error, YARA 4.5.5)

Owner scan ended Incomplete: `rules/windows_baseline.yar` line 51,
`Baseline_PE_RWX_Section`, `syntax error, unexpected ==, expecting '}'`.
Root cause: in YARA grammar a parenthesised `(expr & mask)` is a
boolean primary, so `(pe.sections[i].characteristics & 0xE0000000)
== 0xE0000000` does not parse (C-style grouping is not YARA grouping),
and the `for` body parentheses were consumed by that group. Fix: test
each documented PE-module flag inside the loop body —
`for any i in (0..pe.number_of_sections - 1) : (
pe.sections[i].characteristics & pe.SECTION_MEM_READ != 0 and
... & pe.SECTION_MEM_WRITE != 0 and ... & pe.SECTION_MEM_EXECUTE
!= 0 )` — same RWX intent, named constants instead of a raw mask.
All 5 baseline rules audited (`import "pe"`, meta, strings all
referenced, MZ + filesize caps, `pe.imports(...)` trio): only line 51
was invalid. Local proof: libyara via yara-python 4.5.4 reproduced
the exact error on the old file, compiles the fixed file, a synthetic
RWX-section PE matches `Baseline_PE_RWX_Section`, an RX-only PE and
clean text match nothing, LOLBin/encoded-PowerShell samples match
their rules. That is grammar evidence, not a Windows claim — the
bundled 4.5.5 engine on Windows is still the proof (smoke below).

Prevention (static guard): `scripts/package-release.ps1` used to
probe-compile only `helpdesk_template.yar`, so the broken baseline
shipped. It now requires `rules/windows_baseline.yar` in the package
and compile-probes **every** packaged `rules/*.yar`/`*.yara` with the
bundled engine — any syntax error fails CI packaging before a ZIP
exists. `build.yml` ZIP smoke also requires
`rules/windows_baseline.yar`. Never add a rule file without this
probe covering it; never write `(expr & mask) == mask` in YARA.

## Smoke checklist (Windows, fresh stamped ZIP)

- [ ] **Missing engine:** rename `tools\yara64.exe` away, scan a
      folder → amber Incomplete "yara64.exe was not found", no green,
      no crash; restore the file.
- [ ] **Validate rules:** Validate with `windows_baseline.yar` +
      template ticked → both load, no syntax error (regression:
      line 51 `unexpected ==`).
- [ ] **Clean folder / Temp scan:** empty/new folder (and Temp quick
      target) with only `windows_baseline.yar` ticked → completes
      (not Incomplete), green No match ("not a guarantee of safety"
      wording visible) or red Match with rule names — never a
      syntax-error Incomplete.
- [ ] **Harmless match:** text file containing the two lines
      `certutil -urlcache` and `bitsadmin /transfer` in a folder
      whose path contains spaces → red Match,
      `Baseline_LOLBin_Download_Indicators`, SHA-256 shown, file
      **not** deleted/quarantined automatically.
- [ ] **Cancel:** scan a large folder, press Cancel → amber
      Incomplete (cancelled), buttons restored, no orphan
      `yara64.exe` in Task Manager.
- [ ] **Timeout:** set Timeout to 20 on a large folder → Incomplete
      (timed out/partial), never green.
- [ ] **Missing rule/target:** untick all rules → scan does not run;
      type a non-existent path → Incomplete with "target not found".
- [ ] **Regression:** Forge pack enable/disable, manual quarantine +
      restore, scheduled scan, process double-click scan, Scan
      Targets layout EN/VN × light/dark × DPI 100/150/200,
      `[Geometry]` log issues=0.
