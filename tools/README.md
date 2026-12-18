# Bundled Tools

## YARA Scanner Engine

Release ZIPs bundle the official VirusTotal YARA Windows x64 command-line engine at `tools/yara64.exe`, beside `Optimizer.exe`. The dedicated **YARA Scanner** menu in the app auto-locates this path and shows scan results in the software.

- Pinned release metadata: `tools/yara-release.json`
- Packaging script: `scripts/package-release.ps1`
- License: `LICENSES/YARA-COPYING.txt` (BSD-3-Clause)
- Rules: `rules/` in the release ZIP

The binary is intentionally not committed to this repository. CI downloads the pinned official release asset, verifies its SHA-256 against `tools/yara-release.json`, extracts only `yara64.exe`, validates the bundled template rule, and then creates the release ZIP.

To update YARA, change the version, asset name, URL, and SHA-256 in `tools/yara-release.json` together, then run the CI build and Windows smoke test before publishing.
