# YARA Rule Pack (`rules/`)

Rule files for **YaraScannerPanel** (Security / Threat Triage). The panel scans this
folder recursively for `*.yar` / `*.yara`; subfolders become rule categories
(e.g. `rules/ransomware/`, `rules/webshells/`, `rules/powershell/`,
`rules/persistence/`, `rules/lolbins/`).

## Engine

Download the official `yara64.exe` from
<https://github.com/VirusTotal/yara/releases> and place it next to `Optimizer.exe`
(or in a `tools/` subfolder). The app never downloads the engine automatically —
that is a deliberate supply-chain safety decision. Verify the release hash before use.

## Safety rules for rule packs

- Only import rules from sources you trust; verify hashes. Rule files are
  code-like input to the engine.
- Validate after every import: **Rules & Engine → Validate Selected Rules**
  (the panel compiles the rules against an empty probe file; note that YARA's
  `-C` flag means "compiled rules", it is not a validation flag).
- A match is an indicator for investigation, not proof of compromise. Confirm
  with the SHA-256 shown in Findings before taking action on a machine.
- Keep this folder in version control so rule changes are auditable, but never
  commit malware samples alongside the rules.
