# Cloud / Fleet Server Design — AIO Tools IT Helpdesk

> **Status: design only (P3, 2026-12-19). No server exists, no endpoint
> is contacted, and nothing in the standalone `.exe` sends data
> anywhere for cloud purposes.** This document is the server-side
> design that must be owner-approved — architecture, threat model,
> and privacy review — before any code transmits data. The standalone
> app keeps working fully offline forever; cloud is an optional
> future companion, never a requirement, and never a fake backend
> bolted onto a readiness tab. Roadmap summary:
> [CLOUD_ROADMAP.md](../../CLOUD_ROADMAP.md); queue:
> [WAITING_LIST.md](../../WAITING_LIST.md) §2.

## What exists in the client today (readiness, hardened in P3)

| Piece | Where | Behaviour |
|---|---|---|
| Opt-in flag + endpoint settings | Cloud Readiness tab; `Optimizer/CloudReadinessHelper.cs` (IO/audit/AppLog) + `Optimizer/CloudReadinessCore.cs` (pure rules, unit-tested) | **Disabled by default, endpoint empty by default — no invented/default server URL.** HTTPS-only syntax validation: rejects http, embedded credentials, `?query` (no tokens in stored URLs), `#fragment`, placeholder example domains, and loopback hosts; private/LAN hosts allowed for a future self-hosted server. Saving/validating makes **no network call**; there is no Send/Connect/Sync button. A stored settings file that fails validation is **fail-closed** on load (flag forced OFF, invalid endpoint cleared). AppLog category `cloud` records decisions only (enabled / endpoint-configured / verdict code), never the endpoint value, group label, paths, or thumbprints. |
| Payload contracts | `fleet-inventory.schema.json`, `alert.schema.json`, `audit.schema.json` (this folder) | Versioned JSON Schema (draft 2020-12), `schemaVersion` const **1**. Local previews only, never transmitted. Unknown schema/version must be rejected, never guessed (enforced in `CloudReadinessCore.ValidatePayloadEnvelope`). |
| Signed-script verifier | Cloud Readiness tab + `script-package-manifest.schema.json` | Local, read-only. PASS requires **all three**: SHA-256 match, Windows-trusted Authenticode (`WinVerifyTrust`), signer thumbprint pinned **out-of-band** by an admin. Manifest fields (`signerThumbprint`, `signature` placeholder) are never trust inputs. **Verified scripts are never executed by this build.** |
| Audit hooks | `AuditChainHelper` (hash-chained local log) | Settings saves and script verifications append entries without endpoint credentials or script contents. |

## Phased server plan (dependency order, each phase owner-approved)

Remote code execution is the highest-risk feature a helpdesk tool
can have, so the order is deliberate: **read-only first, act last.**

### Phase 0 — Decisions before code (gate for everything)

- Owner approves: hosting model (self-hosted intranet vs cloud),
  data-residency/retention, who the operators are, and the
  field-level privacy allow-list (below). No phase starts on
  readiness-tab momentum.
- Threat model + privacy review signed off (starting point below).
- Separate repository/service for the server; the standalone `.exe`
  stays a client that works with the server absent, unreachable, or
  switched off.

### Phase 1 — Fleet read-only MVP (first buildable slice)

Scope: authenticated ingestion of the v1 fleet-inventory payload +
read-only fleet view. **No commands flow back to devices.**

- **Identity & enrolment:** per-device key pair generated on-device;
  enrolment via a one-time, short-lived token issued by an admin
  (shown once, stored hashed server-side); device can be revoked;
  re-enrolment is explicit. No shared fleet-wide secret.
- **Transport:** HTTPS only (TLS 1.2+), HSTS on the server; client
  validates the endpoint exactly as `CloudReadinessCore` does today
  and additionally pins/validates server identity per the Phase 0
  decision (public CA vs internal CA bundle). No plaintext fallback,
  ever; sync failure = stay offline, retry with backoff + jitter.
- **Auth:** device requests signed with the device key (or mTLS);
  admin UI behind the organisation's IdP (OIDC) with MFA — no
  home-grown admin passwords. Server stores no device private keys.
- **Ingestion rules:** schema + `schemaVersion` checked against the
  contracts in this folder; unknown version rejected with a clear
  error; payload size caps; rate limits per device; idempotency key
  per submission; `generatedUtc` sanity window (clock-skew tolerant,
  not silently rewritten).
- **Storage:** inventory is a targeting map — encrypt at rest,
  least-privilege DB access, retention limit with automatic purge,
  reads audit-logged. Backups encrypted, restore tested.
- **Client behaviour:** opt-in per device (default OFF, as today),
  visible "what would be sent" preview before first sync (the
  readiness previews are the seed of that UI), local queue with
  caps, never blocks the GUI, AppLog records sync outcomes without
  payload contents.

### Phase 2 — Device grouping + RBAC + central audit + alert forwarding

- **Grouping:** devices belong to groups (the client's device-group
  label is only a hint; server-side assignment is authoritative).
- **RBAC:** roles such as Viewer (read own groups), Operator
  (acknowledge alerts), Admin (enrol/revoke, manage groups/roles).
  Least privilege by default; deny-by-default checks on every
  endpoint; authorization tests are part of the definition of done.
  A role mistake must not expose the whole fleet.
- **Central audit log:** append-only ingestion of the local
  hash-chained audit payload (`aio.audit`), preserving `seq`/`hash`/
  `prevHash` so gaps or tampering are detectable server-side;
  detail text stays local unless a redaction decision says
  otherwise. Admin actions (enrol, revoke, role change, data
  export) are audit-logged server-side with actor + timestamp.
- **Alert forwarding:** opt-in per device, deduplication + rate
  limits, acknowledgement flow back is a *status*, not a command.
- **Data export/deletion:** per-device export and erasure procedure
  (privacy rights + decommissioning), tested, not promised ad hoc.

### Phase 3 — Signed script / policy push (last to build, first to design)

Only after Phases 1–2 run safely. Design requirements, all mandatory:

- **Signing ceremony:** packages signed with a key kept offline or
  in an HSM/KMS; the server stores and distributes packages but
  **cannot sign** — a compromised server must not become fleet-wide
  code execution. Devices verify locally with the same three-part
  rule as today's verifier (hash + Authenticode/detached signature
  + pinned signer) before anything runs; pinned-key rotation and
  revocation procedures documented and rehearsed.
- **Approval workflow:** author ≠ approver; target groups, schedule,
  and expiry on every push; staged rollout (pilot group first);
  instant kill switch + rollback plan per package; dry-run/report
  mode before enforcement.
- **Execution guardrails on device:** explicit local policy (which
  groups/scripts may run, maintenance windows), timeout, captured
  output caps, no interactive prompts, full local audit entry with
  package name/version/hash/verdict, result reported back.
- **Policy push** (settings rather than scripts) follows the same
  signing/approval/audit path; unsigned policy is never applied.

## Data minimization (field-level, decided in Phase 0)

- Default: send **nothing**. Each inventory field (hardware model,
  OS build, software list, posture results, account names, file
  paths, IP addresses) needs explicit justification, a retention
  period, and redaction defaults before it may leave a PC.
- User names, file paths, and full software lists are the most
  sensitive fields: justify per field or omit. Serial numbers are
  identifiers — hash or omit unless asset tracking truly needs them.
- The v1 preview payload deliberately carries only machine name /
  OS / group / agent version plus a placeholder note; expanding it
  is a schema change under the versioning rule, not a quiet edit.
- Logs (client AppLog, server logs) never contain payload bodies,
  credentials, tokens, or script contents.

## Payload versioning rule

Additive optional fields may extend v1. Removing or redefining a
field requires `schemaVersion: 2` and a dual-read period on the
server; clients reject unknown versions rather than guessing
(`CloudReadinessCore.IsSupportedPayloadVersion`). Contract files in
this folder and the C# constants are tied together by
`Optimizer.Tests` so they cannot drift silently.

## Threat model (starting point for the Phase 0 review)

| Threat | Mitigation in this design |
|---|---|
| Rogue/fake server tricking clients | HTTPS-only + endpoint validation (no loopback/placeholder), server-identity validation/pinning decision in Phase 0, no server-supplied code execution outside the signed-package flow |
| Compromised server → fleet code execution | Signing keys offline/HSM, server cannot sign, devices verify signatures locally, staged rollout + kill switch |
| Stolen device key / cloned device | Per-device keys, revocation, enrolment tokens one-time + hashed, anomaly/rate limits |
| Insider overreach | RBAC least-privilege, group scoping, audit of reads and admin actions, author ≠ approver for pushes |
| Inventory/audit data leak (targeting map) | Field allow-list + minimization, encryption in transit/at rest, retention + purge, export/erasure procedure |
| Malicious/compromised client flooding or poisoning data | Auth per device, schema/size/rate validation, idempotency, server never trusts client-supplied group/role claims |
| Supply-chain package tampering | Hash + Authenticode + pinned signer (today's verifier rule), manifest self-claims ignored, key rotation/revocation |
| Privacy harm from over-collection | Opt-in default OFF, what-would-be-sent preview, per-field justification, redaction defaults |

## Non-goals

Mandatory cloud account, telemetry by default, replacing
Intune/RMM products, weakening the offline standalone `.exe`, or
shipping a server inside this repository without its own approved
design. If a phase cannot meet its gates, it stays WAITING — that
is a valid outcome, not a failure.

## Tóm tắt tiếng Việt

Đây là **thiết kế** server cloud/fleet, không phải server thật:
chưa có server, ứng dụng không liên hệ endpoint nào, mặc định TẮT
và chạy offline độc lập như cũ. Phần client đã cứng hoá ở P3:
endpoint trống mặc định (không bịa URL), chỉ HTTPS (chặn http,
thông tin đăng nhập nhúng, query/fragment, domain ví dụ, localhost),
cài đặt hỏng thì tự tắt (fail-closed), payload có phiên bản schema
v1 rõ ràng, bộ kiểm tra script ký số yêu cầu đủ hash + Authenticode
+ thumbprint ghim ngoài băng và không bao giờ chạy script. Kế hoạch
server theo giai đoạn: (0) quyết định + mô hình đe dọa + rà soát
riêng tư được chủ dự án duyệt; (1) MVP fleet **chỉ đọc** (đăng ký
thiết bị bằng khoá riêng, HTTPS, xem inventory); (2) nhóm thiết bị
+ RBAC + audit tập trung + chuyển cảnh báo; (3) đẩy script/policy
có ký làm **cuối cùng** (khoá ký offline/HSM, server không tự ký
được, duyệt hai người, triển khai theo đợt, nút dừng khẩn cấp).
Nguyên tắc xuyên suốt: thu thập tối thiểu theo từng trường, opt-in,
mọi hành động đều có audit, và giai đoạn nào không đạt cổng kiểm
tra thì tiếp tục ở trạng thái WAITING.
