# Release Signing, Installer & Auto-Update — Owner Guide (P1, 2026-12-19)

Status: **readiness only — nothing here is signed, installed or
released yet.** Unsigned CI (`build.yml`) and the release workflow
(`ci.yaml`) do not depend on any of this. Signing and installer
builds are **manual** workflows. No certificate exists until the
owner completes the steps below; never present an unsigned or
test-signed build as a signed release.

## 1. Code signing (SignPath)

Workflow: [`.github/workflows/signpath.yaml`](../.github/workflows/signpath.yaml)
(manual `workflow_dispatch` only). It builds Release, stages the
published name `AIO_Helpdesk_<Version>.exe`, uploads it as a
single-file artifact (`archive: false`), submits it with
`signpath/github-action-submit-signing-request@v3`, verifies the
Authenticode signature, and uploads the signed exe as an artifact.
Verified against SignPath's official GitHub trusted-build-system
documentation (docs.signpath.io, read 2026-12-19): mandatory inputs
are `api-token`, `organization-id`, `project-slug`,
`signing-policy-slug` and `github-artifact-id` from a preceding
`actions/upload-artifact` v4+ step; `archive: false` pairs with
`skip-decompress: true`; workflow permissions `actions: read` +
`contents: read`.

The previous hard-coded self-signed **test** certificate pin
(thumbprint + `CN=Test certificate for 'Optimizer [OSS]'`) was
removed: it would reject any real certificate. The verify step now
reports subject/issuer/thumbprint/validity, requires `Valid` for a
production policy, labels an untrusted-root result as
**TEST CERTIFICATE ONLY**, and can pin the publisher via the
`expected_subject_contains` workflow input (recommended, e.g.
`SignPath Foundation`).

### Owner steps to obtain signing

1. **Choose the certificate route first.**
   - *SignPath Foundation (free for qualifying OSS):* apply at
     <https://signpath.org/apply.html>; conditions are published at
     <https://signpath.org/terms.html> (OSI-approved licence without
     commercial dual-licensing, no proprietary components, actively
     maintained, already released in the form to be signed,
     documented functionality, MFA, a published **Code signing
     policy** section naming team roles, and "Free code signing
     provided by SignPath.io, certificate by SignPath Foundation").
     The certificate is issued to **SignPath Foundation**, so that
     is the publisher Windows shows.
   - **Eligibility warning for this project (owner must disclose,
     not hide):** the Foundation terms exclude "hacking tools"
     (features designed to identify/exploit vulnerabilities or
     circumvent security measures) and proprietary/non-OSS
     components. This app bundles a third-party YARA binary and
     ships security-tweak/execution-control features, so approval
     is **not guaranteed**. Ask SignPath explicitly before relying
     on this route; do not misdescribe the app.
   - *Own certificate:* buy an OV/EV code-signing certificate from
     a CA (identity validation, HSM/token custody) and use it via a
     paid SignPath subscription or another signing service. Budget
     and identity documents are the owner's decision; no price is
     quoted here because it must be checked at purchase time.
2. **Create the SignPath organization** (or accept the Foundation
   invitation), add the predefined **GitHub.com Trusted Build
   System** to the organization, and link it to the project.
3. **Install the SignPath GitHub App** on
   `peternguyenxnk/AIO_Tools_ITHelpdesk` (required for audit-log
   evaluation).
4. **Create the project** (slug, e.g. `AIO_Tools_ITHelpdesk`), a
   **signing policy** (separate test vs release policies are
   recommended; release policy should require manual approval),
   and an **artifact configuration** for a single PE file
   (`AIO_Helpdesk_*.exe`) — or keep the default configuration.
5. **Create a CI/API user** with submitter permission for the
   project/signing policy and generate its **API token**.
6. **Add GitHub repository secrets** (Settings → Secrets and
   variables → Actions). Values are never committed:
   - `SIGNPATH_API_TOKEN` (the API token — the only true secret)
   - `SIGNPATH_ORGANIZATION_ID`
   - `SIGNPATH_PROJECT_SLUG`
   - `SIGNPATH_SIGNING_POLICY_SLUG`
   - `SIGNPATH_ARTIFACT_CONFIGURATION_SLUG` (optional; empty =
     SignPath default artifact configuration)
7. **Run the manual workflow** (Actions → "Build and sign
   (SignPath, manual)" → Run workflow), optionally with
   `expected_subject_contains`. Approve the signing request in
   SignPath if the policy requires it. Download the signed-exe
   artifact and check the verify step output (`Valid`, expected
   subject) before using it in a release ZIP/installer staging.
8. **Publish the Code signing policy** in README/release pages if
   the Foundation route is approved (required by their terms).

Until step 7 succeeds with a production policy, releases remain
**unsigned** and SmartScreen may warn — that is honest current
state, not a bug to hide with a self-signed certificate.

## 2. Installer (Inno Setup)

Script: [`installer/AIO_Helpdesk.iss`](../installer/AIO_Helpdesk.iss).
Workflow: [`.github/workflows/installer.yaml`](../.github/workflows/installer.yaml)
(manual only). GitHub's `windows-latest` runner image lists
InnoSetup 6.7.x in its installed software (actions/runner-images,
checked 2026-12-19); the workflow locates `ISCC.exe` (PATH, then
`Program Files (x86)\Inno Setup 6`, then Inno Setup 7) and fails
clearly if absent. First real CI run is still **Wait CI** — the
script has not been compiled by ISCC yet.

The installer consumes the **same staging tree** as the release ZIP
(`scripts/package-release.ps1` output), so ZIP and installer cannot
drift: published exe + `.exe.config`, `tools\` (YARA + manifest),
`rules\`, `LICENSES\`, `SHA256SUMS.txt`, `config.example.js`.

Behavior (Inno Setup 6.7+/7.x documented directives):

- `PrivilegesRequired=admin`, installs to
  `{autopf}\AIO Tools IT Helpdesk` (Program Files, all users) —
  matching the app's `requireAdministrator` manifest.
- `ArchitecturesAllowed=x64compatible` +
  `ArchitecturesInstallIn64BitMode=x64compatible` (win64 YARA;
  Arm64 Windows 11 allowed via x64 emulation).
- Start-menu shortcuts (app + open logs folder), optional desktop
  icon (unchecked), optional post-install launch (UAC prompt from
  the exe itself is expected).
- `{app}\logs` is created with `users-modify` permission and
  `uninsneveruninstall`: **logs are preserved on uninstall**. There
  is deliberately no `[UninstallDelete]`; a leftover `{app}` folder
  containing `logs\` (and any user `config.js`) after uninstall is
  intentional. The user's real `config.js` is never installed,
  overwritten or deleted (only `config.example.js` ships).
- Stable `AppId` GUID in the script: never change it between
  releases (upgrades/uninstall identity).
- Output: `package\AIO_Helpdesk_<Version>_Setup.exe`, SHA-256
  printed by the workflow. The installer is **unsigned** unless the
  exe was signed before staging and/or Setup is signed afterwards.

Local build (Windows with Inno Setup installed):

```powershell
ISCC.exe /DAppVersion=1.0.3 /DSourceDir=C:\path\to\package\AIO_Helpdesk_1.0.3 installer\AIO_Helpdesk.iss
```

Smoke test still required on Windows 10/11: install → launch (UAC)
→ YARA tools/rules found → uninstall → `logs\` still present →
reinstall/upgrade keeps logs.

## 3. Auto-update check (opt-in, never silent install)

Code: `Optimizer/UpdateService.cs` (network/download) +
`Optimizer/UpdateCheckHelper.cs` (pure version/asset/SHA256SUMS
logic, unit-tested in `Optimizer.Tests`).

- **Endpoint:** `GET https://api.github.com/repos/peternguyenxnk/AIO_Tools_ITHelpdesk/releases/latest`
  (GitHub REST "Get the latest release": most recent non-prerelease,
  non-draft release; assets expose `name` + `browser_download_url`).
  No token is sent — published releases are public and the app must
  never embed a credential. `Accept: application/vnd.github+json`
  and a `User-Agent` header are sent as GitHub requires.
- **Opt-in:** Options → **Update on launch** (off until the user
  turns it on) only shows an update-available indicator at startup.
  Options → **Check for update** runs the same check manually.
  Beginner hover text EN/VN explains both controls.
- **Compare:** release tag (`vX.Y.Z`/`X.Y.Z`) vs the assembly
  version `X.Y.Z` (matching `version.txt`/published exe name — not
  the legacy `1.2` display value). Unparseable tags are reported,
  never guessed.
- **Download only on click:** when a newer release exists, the
  dialog shows release notes + link; **Yes** downloads
  `AIO_Helpdesk_<Version>.zip` to the user's **Downloads** folder,
  **No** opens the GitHub release page, **Cancel** does nothing.
- **Verify:** `ci.yaml` now publishes `SHA256SUMS.txt` beside the
  release ZIP; a downloaded ZIP is SHA-256 verified against it.
  Mismatch deletes the download and fails. If a release has no sums
  asset/entry, the result is labelled **unverified** — never
  silently trusted.
- **Never silent install:** the app never extracts, runs, replaces
  itself or restarts. The user extracts the ZIP to a new folder and
  runs the new exe; the old folder and its `logs\` stay untouched.
  The old flow (raw `version.txt` + download an exe + replace the
  running binary with no hash) was removed.
- **Logging:** check/download/verify outcomes go to AppLog
  (`logs\app.log`, category `update`) with no secrets/tokens.

## Tóm tắt (VN)

- **Ký số:** workflow SignPath chỉ chạy thủ công, không làm hỏng CI
  chưa ký. Chủ dự án cần tự đăng ký SignPath Foundation (miễn phí
  cho OSS đủ điều kiện — lưu ý điều khoản loại trừ "hacking tools"
  và thành phần proprietary, app này đóng gói YARA của bên thứ ba
  nên phải khai báo rõ, không đảm bảo được duyệt) hoặc mua chứng
  chỉ OV/EV riêng; tạo organization/project/signing policy/API
  token rồi thêm 5 secret vào GitHub. Chưa có chứng chỉ thật thì
  bản phát hành vẫn **chưa ký** — không dùng chứng chỉ tự ký để
  giả vờ đã ký.
- **Installer:** script Inno Setup `installer/AIO_Helpdesk.iss` +
  workflow thủ công dùng đúng cây staging của ZIP (exe/config/
  tools/rules/LICENSES/SHA256SUMS), cài admin vào Program Files,
  shortcut Start menu, gỡ cài đặt vẫn **giữ thư mục logs**. Chưa
  biên dịch ISCC thật — chờ CI + smoke Windows.
- **Auto-update:** chỉ khi người dùng bật "Update on launch" hoặc
  bấm "Check for update" mới hỏi GitHub Releases API; chỉ tải ZIP
  về Downloads khi bấm Yes, kiểm tra SHA-256 với `SHA256SUMS.txt`
  của bản phát hành nếu có, **không bao giờ tự cài đặt**.
