# Cloud Roadmap — AIO Tools IT Helpdesk

> Status: **readiness only (Remaining Batch R3, hardened in Enhance P3, 2026-12-19). No server
> exists, no endpoint is contacted, and nothing in the standalone `.exe`
> sends data anywhere for cloud purposes.** Server components remain
> **WAITING** in [WAITING_LIST.md](WAITING_LIST.md) §2 and need their own
> owner-approved architecture, threat model, and privacy review before
> any code transmits data. The standalone app must keep working fully
> offline forever; cloud is an optional future companion, never a
> requirement.

## What exists now (local readiness)

| Piece | Where | Behaviour |
|---|---|---|
| Endpoint settings | Cloud Readiness tab (`Controls/CloudReadinessPanel.cs`, `CloudReadinessHelper.cs`) | Disabled by default; HTTPS-only syntax validation (no embedded credentials, no fragment); saved to `%APPDATA%\AIO_Tools_ITHelpdesk\cloud-readiness.json`; **saving/validating makes no network call** and there is no Send/Connect/Sync button. |
| Payload contracts | `docs/cloud/fleet-inventory.schema.json`, `alert.schema.json`, `audit.schema.json` | Versioned JSON Schema (draft 2020-12) shapes with local preview generation in the panel. Previews are generated on-device and never transmitted. |
| Signed-script verifier | Cloud Readiness tab + `docs/cloud/script-package-manifest.schema.json` | Local, read-only verification of a script package manifest against the script file. **Verified scripts are never executed by this build.** |
| Audit hooks | `AuditChainHelper` | Settings saves and script verifications append hash-chained entries (no endpoint credentials, no script contents). |

## Payload contracts (v1)

All payloads share an envelope: `schema`, `schemaVersion: 1`,
`generatedUtc` (ISO 8601 UTC), and a minimal `device` object
(`machineName`, plus `os`/`group`/`agentVersion` for inventory).

- **Fleet inventory** (`aio.fleet-inventory`): the `inventory` object is
  deliberately a placeholder note in previews. Which collector fields
  (hardware, software, posture, accounts) may ever leave a PC is a
  privacy decision for the future design, field by field, with
  redaction defaults — not something to smuggle in through a schema.
- **Alert** (`aio.alert`): `kind`, `severity`
  (`info|warning|critical`), `summary`, `acknowledged` — mirroring the
  local opt-in threshold alerts from Alerts & Audit.
- **Audit** (`aio.audit`): `seq`, `utc`, `action`, `hash`, `prevHash`
  from the local hash-chained log. Detail text stays local by default;
  forwarding needs a redaction decision first.

Schema evolution rule: additive optional fields may extend v1; removing
or redefining a field requires `schemaVersion: 2` and a dual-read period
on any future server.

## Signed-script verification design

Trust requires **all three**, checked locally today:

1. **Integrity** — the script file's SHA-256 equals the manifest
   `sha256`.
2. **Authenticode trust** — `WinVerifyTrust`
   (`WINTRUST_ACTION_GENERIC_VERIFY_V2`, cache-only revocation
   retrieval, so verification itself makes no network call) returns 0
   for the script file.
3. **Pinned signer** — the Authenticode signer thumbprint equals a
   value an admin pinned **out-of-band**. A thumbprint claimed inside
   the package (`signerThumbprint`) proves nothing and is treated as a
   hint only.

The manifest `signature` field is a **documented placeholder** for a
future detached-signature design (for example an offline signing key
with a published public key and key-rotation procedure). Until that
design is approved, the verifier ignores the field for trust decisions
and says so in its verdict. Execution policy — who may approve a
verified script, on which device groups, with what rollback and audit —
is future server/RBAC scope; this build never runs the script.

## P3 hardening (2026-12-19)

Pure rules extracted to `Optimizer/CloudReadinessCore.cs` and
unit-tested via `Optimizer.Tests` (endpoint/settings validation,
payload-envelope versioning, manifest validation, trust decision);
`CloudReadinessHelper` delegates and logs decisions to AppLog
category `cloud` (never endpoint/group/paths/thumbprints).
Endpoint validation now also rejects `?query`, placeholder example
domains, and loopback hosts; enabling requires a valid endpoint;
invalid stored settings fail closed (flag forced OFF). The panel no
longer suggests an example-domain endpoint. Full server design —
phases, auth, RBAC, audit, data minimization, threat model — is in
[docs/cloud/README.md](docs/cloud/README.md).

## Future server components (all WAITING)

In dependency order, each needing owner approval before implementation:

1. **Identity & enrolment** — how a device proves who it is (per-device
   key pair, enrolment token, revocation), and how admins authenticate.
2. **Fleet inventory sync** — authenticated HTTPS ingestion of the v1
   payload, storage, retention, and a read UI; field-level privacy
   allow-list decided first.
3. **Device grouping + basic RBAC** — who may see/act on which groups;
   least privilege by default; audit of admin actions.
4. **Alert forwarding** — opt-in per device, deduplication, rate
   limits, acknowledgement flow back to the device.
5. **Central audit log** — append-only ingestion preserving the local
   hash chain so gaps/tampering are detectable server-side.
6. **Signed script/policy push** — last to build, first to design:
   signing ceremony, pinned keys, staged rollout, approval workflow,
   kill switch, rollback, and full audit. Remote code execution is the
   highest-risk feature a helpdesk tool can have; it does not get built
   on a readiness tab's momentum.

Non-goals: mandatory cloud account, telemetry by default, replacing
Intune/RMM products, or weakening the offline standalone `.exe`.

## Threat notes for the future design

- The endpoint is attacker-controlled input until authenticated:
  validate, pin, and never execute server-supplied content without the
  signed-script flow above.
- Inventory/audit data is a targeting map; encrypt in transit and at
  rest, minimise fields, set retention, and log reads.
- A compromised server must not become fleet-wide code execution:
  signing keys stay offline/HSM-backed, devices verify signatures
  locally, and rollout is staged with a kill switch.
- Privacy: user names, file paths, and software lists need explicit
  justification per field, visible opt-in, and a local "what would be
  sent" preview (the readiness previews are the seed of that UI).

## Tóm tắt tiếng Việt

Đây là tài liệu **sẵn sàng cloud**, không phải cloud thật: chưa có
server, ứng dụng không liên hệ endpoint nào, tính năng mặc định TẮT và
chạy offline độc lập như cũ. Phần đã làm cục bộ gồm: cài đặt endpoint
HTTPS (chỉ lưu/kiểm tra cú pháp, không gọi mạng), hợp đồng payload JSON
(fleet inventory/alert/audit trong `docs/cloud/`), và bộ kiểm tra gói
script ký số chạy cục bộ (hash + Authenticode + thumbprint ghim ngoài
băng; trường `signature` chỉ là placeholder trung thực, script không
bao giờ được chạy trong bản này). Toàn bộ thành phần server (đồng bộ
fleet, RBAC/nhóm thiết bị, chuyển cảnh báo, audit tập trung, đẩy script
có ký) vẫn ở trạng thái **WAITING**, cần thiết kế + mô hình đe dọa +
rà soát riêng tư được chủ dự án duyệt trước khi viết bất kỳ mã gửi dữ
liệu nào.
