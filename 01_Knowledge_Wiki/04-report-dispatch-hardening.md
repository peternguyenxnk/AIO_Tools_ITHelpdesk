# Report & Dispatch Hardening — Validate, Delivery Log, DPAPI, Redaction

**Status:** Batch B, items 4–7, implemented locally on the v1.0.2 baseline.
Pending: CI green + Windows smoke test with **safe test channels only**.
**Code:** `Optimizer/ChannelValidationHelper.cs`, `Optimizer/DeliveryLogStore.cs`,
`Optimizer/SecretProtectionHelper.cs`, `Optimizer/ReportRedactionHelper.cs`,
`Optimizer/ReportDeliveryService.cs`, `Optimizer/Controls/ApplicationConfigPanel.cs`
(Report & Dispatch UI), `Optimizer/AuditReportGenerator.cs`.

## Beginner layer

### Purpose

Report & Dispatch sends the system report to MS Teams, Slack, Discord,
Telegram or SMTP email. Batch B hardened that path so a helpdesk technician
can answer four questions before trusting it: "Is each channel configured
correctly?" (Validate/Test Send), "Did that report actually get sent, and
what happens if the network was down?" (delivery log + retry), "Where are
the webhook URLs and tokens stored?" (DPAPI), and "What personal data leaves
this PC in the report?" (redaction).

### Validate + Test Send (item 4)

Every channel tab shows a `CONFIGURED` / `INVALID` / `MISSING` badge.
**Validate (no send)** checks URL/token/address shape without sending
anything; secrets stay masked, and a disabled-but-valid channel is explained
as such. **Test Send** sends one clearly labeled `[TEST]` message with **no
audit data** through the existing channel format, and shows the result on
that tab. Always test against a safe test channel first — never learn that a
webhook points at the whole company by sending a real report to it.

### Delivery log + offline retry (item 5)

Every test/report attempt is logged locally in
`%APPDATA%\AIO_Tools_ITHelpdesk\delivery-log.json` (no secrets, no report
body) and survives restart. A failed report send queues with backoff
(1/2/4/8 minutes, max 5 attempts), retries automatically when due while the
panel is open, and can be retried/cleared manually in the Delivery Log &
Retry tab. Retry re-reads the local HTML artifact — if that file was
deleted, the retry fails honestly instead of inventing a report. Test sends
are logged but never queued.

### DPAPI secret protection (item 6)

On Save, webhook URLs, bot tokens and the SMTP password are encrypted with
Windows DPAPI (`ProtectedData`, CurrentUser scope) into
`%APPDATA%\AIO_Tools_ITHelpdesk\protected-secrets.json` and blanked in
`config.js`. A legacy plaintext `config.js` still loads (with a warning) and
migrates on the next Save. **Privacy & Secrets > Restore plaintext to
config.js** is the explicit rollback. Copying `config.js` to another PC or
user does **not** copy secrets — that is the point, and also the thing to
remember when moving machines: re-enter secrets there.

### Redaction (item 7)

Privacy & Secrets toggles mask IP addresses, usernames, Wi-Fi SSID/passwords
and device serials (privacy-first defaults: all masked). Redaction is
applied before the SHA-256 digest, and the redaction state is printed in
the report, so a reader knows what was masked. Choices persist locally as
non-secret settings.

## Technical layer

### How it works

- All dispatch flows through `ReportDeliveryService.SendChannelAsync`, so
  GUI sends, test sends, retries and the silent `/sendreport` share one
  logging/queue path. Telegram chat ID shape (numeric or @channel) is
  validated consistently in the validator and `IsValid`.
- Delivery log: Newtonsoft JSON, atomic write, 200-entry cap, error text
  URL-stripped/truncated. The queue stores metadata + local HTML path only —
  never the report body or webhook URLs (logged design rule: persistent
  queues/logs store references + metadata, never bodies or secrets).
- DPAPI: `SecretProtectionHelper` uses `ProtectedData` with CurrentUser
  scope + app entropy (verified against Microsoft Learn, .NET Framework
  4.8; `System.Security` reference added). Migration is fail-safe:
  **protect first, blank `config.js` only on success**; DPAPI failure falls
  back to plaintext with a status message (no secret loss); protected values
  win on load; removing all secrets + Save clears the protected store so
  stale tokens cannot resurrect; explicit Restore-plaintext clears the store.
  Never log values, only counts/field names.
- Redaction: applied to operator/NIC/HOSTS inputs, the canonical text before
  SHA-256, the summary, and a final HTML sweep (which also covers YARA
  paths). The username pattern deliberately avoids mangling relative paths
  such as `tools\yara64.exe` (a `DOMAIN\user` pattern also matches path
  segments — redaction patterns must be tested against paths/registry
  strings, not only the target format).

### Safety / privacy notes

- DPAPI CurrentUser binds secrets to this Windows user on this machine.
  Anyone signed in as that user can use them through the app; DPAPI is
  protection at rest against copying files, not against a compromised
  session.
- Redaction masks the listed categories; it is not a guarantee that a report
  contains no sensitive information (hostnames, software lists, paths may
  still identify a machine). Review before dispatching externally.
- The delivery log proves an attempt and its result; "sent" means the
  channel endpoint accepted it, not that a human read it.

### Troubleshooting

| Symptom | Likely cause | Action |
|---|---|---|
| Badge INVALID | URL/token/address shape wrong (e.g. Telegram chat ID) | Fix format; Validate again — no send needed |
| Test Send fails, Validate passes | Network, revoked webhook, wrong channel | Read the logged error (URLs stripped); test with a safe channel |
| Report queued, never sends | Panel closed (auto-retry runs while panel open) or artifact deleted | Open Report & Dispatch; check Delivery Log tab; regenerate if artifact gone |
| Secrets empty after moving PC | DPAPI store does not travel with `config.js` | Expected: re-enter secrets on the new PC/user |
| Plaintext warning on load | Legacy `config.js` not yet migrated | Save once to migrate; or use Restore-plaintext deliberately |

### Verified references

- Microsoft Learn, *ProtectedData Class* (DPAPI, CurrentUser scope):
  https://learn.microsoft.com/he-il/dotnet/api/system.security.cryptography.protecteddata?view=net-9.0
- Microsoft Learn, *How to use data protection*:
  https://learn.microsoft.com/nb-no/dotnet/standard/security/how-to-use-data-protection
- Project records: `README.md` §6, `SECURITY.md`, `config.example.js`,
  `CHECKPOINT.md` §1g, `PROJECT_INSTRUCTIONS.md` Build Issues Log (Batch B).

## Tóm tắt tiếng Việt

Batch B (mục 4–7) làm cứng đường gửi báo cáo: mỗi kênh (Teams/Slack/
Discord/Telegram/Email) có nhãn CONFIGURED/INVALID/MISSING, nút Validate
(không gửi) và Test Send (gửi một tin [TEST] không chứa dữ liệu kiểm toán);
mọi lần gửi được ghi vào `delivery-log.json` (không chứa bí mật/nội dung
báo cáo), gửi thất bại sẽ xếp hàng thử lại với backoff 1/2/4/8 phút, tối đa
5 lần; bí mật được mã hóa DPAPI (CurrentUser) vào `protected-secrets.json`
và xóa trắng trong `config.js` — sao chép `config.js` sang máy khác không
mang theo bí mật; redaction che IP/tên người dùng/Wi-Fi/serial (mặc định che
tất cả) trước khi tính SHA-256 và trạng thái che được in trong báo cáo.
Nguyên tắc đã ghi: mã hóa trước, xóa trắng sau; hàng đợi chỉ lưu metadata +
đường dẫn file, không lưu nội dung hay bí mật.
