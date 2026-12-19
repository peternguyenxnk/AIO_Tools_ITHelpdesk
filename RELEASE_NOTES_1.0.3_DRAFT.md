# DRAFT — GitHub Release Notes: AIO Tools IT Helpdesk v1.0.3

> **DRAFT ONLY — DO NOT PUBLISH.** Updated 2026-12-19 at the final v1.0.3 Preview checkpoint: all batches below
> are implemented locally and documented (CHECKPOINT §1n–§1z), but v1.0.3 is **not released and not
> owner-confirmed** until: (1) GitHub Actions CI is green, (2) the Windows 10/11 smoke test passes from the
> packaged ZIP, and (3) the owner confirms the completed version.
>
> Delete this banner and fill in the bracketed fields only at that point; remove or rewrite any item that did
> not ship or was not verified.

---

## AIO Tools IT Helpdesk v1.0.3

All-in-one Windows endpoint hardening, network diagnostics, execution control, and ISO/IEC 27001 audit toolkit
for IT Helpdesk engineers. Standalone `.NET Framework 4.8` WinForms app for Windows 10/11 (Server with
`/unsafe` ), English default with first-run language picker (28 languages), Obsidian dark UI with light theme.

### What's new in v1.0.3

- **Global Restore Default / undo + restore points (Batch 1)** — Restore & Undo tab: recorded tweak toggle
  history with before/after snapshots, Undo Selected / Undo All replaying the existing inverse handlers, Global
  Restore Defaults with preview, two confirmations and per-tweak results, Windows System Restore Point
  list/create with post-create verification and honest 24-hour-throttle / System-Protection-off reporting,
  audit entries for every action.
- **Detailed CIS checklist (Batch 2)** — in-app checklist over the 19 live-probed Windows 11 CIS controls (18
  L1 + 1 L2 subset, not the full CIS Benchmark): category/level, PASS/FAIL/N/A (N/A excluded from the
  denominator), equal-weight score with printed methodology plus L1/L2 sub-scores, expected-vs-actual, EN+VN
  meaning and blind-tick risk warning per item, filters/search, bulk apply limited to the safe L1+Low subset,
  per-item apply with confirmation + restore-point prompt + re-probe verification, per-item restore to Windows
  default.
- **Browser-extension audit + MFA/account posture (Batch 3)** — read-only Chrome/Edge/Firefox extension audit
  (profiles never modified; cookies/passwords/history never read) with LOW/REVIEW/HIGH-ATTENTION review
  prompts, search/filter/CSV; local accounts/admins and password/lockout policy
- honest limits — cloud MFA and Windows Hello/PIN/biometric state are not verifiable locally and are labelled
    as such with EN+VN guidance instead of guessed.
- **Secure Erase / Media Sanitization, NIST SP 800-88 (Batch 4)** — Decide tab classifying Clear/Purge/Destroy
  (EN+VN, Rev.
- 2 supersession stated); implemented **Clear only**: file/folder overwrite with preview, typed confirmation,
    sampled verification, progress/cancel and protected-target refusal, plus bounded free-space wipe on
    non-system drives; **Purge/Destroy are guidance-only** (manufacturer/BIOS Secure Erase, BitLocker
    crypto-erase conditions, certified Destroy) with operator-attested records
- sanitization certificate (JSON+TXT+HTML) with record SHA-256.
- **Modern Overview dashboard (Batch 5)** — new Overview home tab: admin badge, Quick Cleanup,
  Machine/OS/CPU/RAM/Disk/GPU/Battery summary, health score 0–100 with printed deduction methodology and an
  explicit not-counted list, PASS/WARN/CRIT/INFO health cards, 1 s live severity bars with hatched warn/crit
  zones, 60 s dual charts, responsive layout, EN+VN hovers
- fan/GPU-utilization show honest N/A where no documented interface exists.
- **Published naming convention (rename batch)** — release artifacts are now `AIO_Helpdesk_Tools_1.0.3.exe` ,
  `AIO_Helpdesk_Tools_1.0.3.exe.config` and `AIO_Helpdesk_Tools_1.0.3.zip` (CI artifact
  `AIO_Helpdesk_Tools_1.0.3` ), with `SHA256SUMS.txt` listing the published names, `version.txt` as the single
  source of truth, and a tag/version mismatch failing packaging.
- Packaging rename only — re-create weekly report/YARA scheduled tasks from the renamed exe after upgrading.
- **Diagnostics profiles, GPU/peripherals, scan timeline (R1)** — Quick/Full/Stress diagnostic profiles (Stress
  thermal warning + cancel), GPU inventory with AdapterRAM caveat and a labelled GDI+ 2D render smoke (not GPU
  stress), peripheral presence checks with guided keyboard/mouse/audio confirmation (camera presence only, no
  capture), unified scan-history timeline with filter + CSV, Dashboard sensor strip with honest N/A reasons.
- **Alerts, audit chain, license, PDF, playbooks (R2)** — opt-in notification center and threshold alerts
  (default off; disk/SMART/battery/temperature/Windows Update/startup baseline, snooze/dismiss/history); JSONL
  SHA-256+HMAC (DPAPI) hash-chained audit log with verify/export (tamper-evident, limit stated)
- Software & License tab (inventory CSV without keys, partial Windows key, masked OA3 with reveal, >180-day
    unused candidates as observations only); Export PDF (print) guidance with no new dependency; 5 guided
    remediation playbooks with restore point first, verify and rollback.
- **Drivers, encrypted Wi-Fi, icon, hover, Wiki, cloud readiness (R3)** — per-device driver
  status/provider/version/date with official vendor/Microsoft Catalog links and Authenticode-verified installer
  runs (signature shown, explicit confirmation, restore-point prompt; no bundled drivers)
- encrypted Wi-Fi profile export/import (opt-in passwords, AES-256+HMAC/PBKDF2 or DPAPI, preview-then-confirm
    import, secret-free audit); regenerated `optimizer.ico` (16–256 px); detailed tweak hovers completed for
    IT/NL/ID (69 each); Knowledge Wiki expanded to ≥1,500 words per entry; Cloud Readiness tab with
    disabled-by-default local settings and payload schemas — **no server, no network sync in this release**.
- **Final review + UI polish** — sidebar scrolling fix (lower modules reachable with 30+ tabs), logical tab
  order Overview → Hardening → Security → Monitoring → Utilities → Reporting → Options, module accent colors
  and semantic severity tokens, body fonts ≥10 pt, EN/VN label parity, `docs/DESIGN_SYSTEM.md` .
- **Utilities: PDF Tools / Screenshot / File Compression** — dependency-free PDF info, images-to-PDF and
  embedded-JPEG extraction (merge/split/rotate/reorder/password/metadata/PDF-compression wait on the pinned
  PDF-library decision — PDFsharp is MIT only to 6.2.4, AGPL/commercial from 6.5.0)
- screenshot full/window/region with delay, annotate (pen/arrow/rect/text/highlight/pixelate) + undo,
    clipboard, PNG/JPG save, history and opt-in hotkey; batch image compression Light/Balanced/Strong with
    before/after savings (WebP unsupported, stated honestly).

### Also included since v1.0.2

- Real-time Dashboard & System History, YARA Scanner (bundled pinned `tools/yara64.exe` + external `rules/` ,
  quarantine, versioned rule-pack update, weekly scheduled scan), Hardware Diagnostics.
- Report & Dispatch hardening (Validate/Test Send, delivery log + retry, DPAPI secret protection, redaction),
  Asset Inventory JSON/CSV + change diff + weekly scheduled sending.
- Comprehensive standards-based HTML system report (ISO/IEC 27001:2022 Annex A assessment, risk register, CIS
  detail, SHA-256 digest, print stylesheet). Mapping/evidence aid only — not ISO certification.
- Network Toolbox additions (opt-in public IP, user-URL speed test, Wake-on-LAN, scan history), Hardware
  inventory rework, Knowledge Wiki, detailed tweak hovers (EN/VN/DE/FR/ES/PT/IT/NL/ID complete; 19 languages
  keep short tips).

### Download & verify

- Asset: `AIO_Helpdesk_Tools_1.0.3.zip` containing `AIO_Helpdesk_Tools_1.0.3.exe` ,
  `AIO_Helpdesk_Tools_1.0.3.exe.config` , `config.example.js` , `tools/yara64.exe` , `tools/yara-release.json`
  , `rules/` , `LICENSES/YARA-COPYING.txt` , `SHA256SUMS.txt` .
- *[Confirm the CI packaging run produced exactly these names before publishing.]*
- Verify the ZIP against `SHA256SUMS.txt` before running. The YARA engine binary is fetched and hash-verified
  in CI from the pinned official release; it is not committed to git.
- Requires Windows 10/11 and .NET Framework 4.8; the app requests administrator rights. Copy
  `config.example.js` to `config.js` for report dispatch channels; secrets are migrated to DPAPI-protected
  local storage on save and must never be committed.

### Known limitations *(update at release time)*

- [ ] CI run: *[link / commit]* — must be green.
- [ ] Windows 10/11 smoke test from the packaged ZIP: *[date, Windows builds, result]*.
- CIS checklist covers the 19 probed controls, not the full CIS Benchmark; expanding the catalog is future
  work.
- Secure Erase implements Clear only; Purge/Destroy are guidance + attested records, not in-app disk erasure.
- Cloud Readiness is local settings/schemas only — no cloud backend, fleet sync, RBAC or script push in this
  release.
- PDF merge/split/rotate/reorder/password/metadata/compression and WebP wait on the PDF-library decision; speed
  test uses a user-entered URL and ISP is never guessed; sensor tiles show N/A without a documented interface;
  detailed hovers are complete in 9 of 28 UI languages.

### Changelog

Full history: [CHANGELOG.md](CHANGELOG.md) — section `[1.0.3]` .

---

## Tóm tắt tiếng Việt (DRAFT — CHƯA PHÁT HÀNH)

> **BẢN NHÁP — CHƯA PHÁT HÀNH.** Cập nhật 2026-12-19 tại checkpoint cuối của v1.0.3 Preview: mọi batch dưới đây
> đã triển khai cục bộ và có tài liệu (CHECKPOINT §1n–§1z), nhưng v1.0.3 **chưa phát hành và chưa được chủ dự
> án xác nhận** cho đến khi: (1) GitHub Actions CI xanh, (2) smoke test Windows 10/11 từ file ZIP đóng gói đạt,
> và (3) chủ dự án xác nhận phiên bản hoàn chỉnh.
>
> Chỉ xóa banner này và điền các trường trong ngoặc khi đủ ba điều kiện; mục nào chưa ship hoặc chưa kiểm chứng
> phải xóa/viết lại.

### Điểm mới trong v1.0.3

- **Restore Default toàn cục / hoàn tác + Restore Point (Batch 1)** — tab Restore & Undo: lịch sử bật/tắt tweak
  kèm snapshot trước/sau, Undo Selected/Undo All, Global Restore Defaults có xem trước + hai lần xác nhận + kết
  quả từng tweak, danh sách/tạo System Restore Point có kiểm chứng sau khi tạo và báo trung thực giới hạn 24
  giờ/System Protection tắt, ghi audit mọi thao tác.
- **Checklist CIS chi tiết (Batch 2)** — checklist trong app trên 19 control Windows 11 CIS đã probe thật (18
  L1 + 1 L2, chưa phải toàn bộ CIS Benchmark): nhóm/level, PASS/FAIL/N/A (N/A không tính vào mẫu số), điểm
  trọng số bằng nhau kèm phương pháp tính và điểm phụ L1/L2, expected-vs-actual, ý nghĩa EN+VN và cảnh báo
  chống tick mù cho từng mục, lọc/tìm kiếm, bulk apply chỉ cho nhóm an toàn L1+Low, apply từng mục có xác nhận
  + gợi ý restore point + probe lại kiểm chứng, khôi phục từng mục về mặc định Windows.
- **Kiểm toán extension trình duyệt + tư thế MFA/tài khoản (Batch 3)** — kiểm toán extension
  Chrome/Edge/Firefox chỉ đọc (không sửa profile; không đọc cookie/mật khẩu/lịch sử) với mức
  LOW/REVIEW/HIGH-ATTENTION, tìm kiếm/lọc/CSV; tài khoản cục bộ/admin và chính sách mật khẩu/khóa tài khoản
- giới hạn trung thực — MFA cloud và Windows Hello/PIN/sinh trắc không kiểm chứng được cục bộ nên được ghi rõ
    kèm hướng dẫn EN+VN thay vì đoán.
- **Secure Erase / vệ sinh phương tiện, NIST SP 800-88 (Batch 4)** — tab Decide phân loại Clear/Purge/Destroy
  (EN+VN, nêu rõ Rev.
- 2 thay thế); chỉ triển khai **Clear**: ghi đè file/thư mục có xem trước, xác nhận gõ tay, kiểm chứng mẫu,
    tiến trình/hủy và từ chối mục tiêu được bảo vệ, cùng wipe vùng trống có giới hạn trên ổ không phải ổ hệ
    thống; **Purge/Destroy chỉ hướng dẫn** (Secure Erase của hãng/BIOS, điều kiện crypto-erase BitLocker,
    Destroy có chứng nhận) kèm hồ sơ người vận hành xác nhận
- chứng nhận vệ sinh (JSON+TXT+HTML) kèm SHA-256 của hồ sơ.
- **Dashboard Overview hiện đại (Batch 5)** — tab Overview trang chủ mới: huy hiệu admin, Quick Cleanup, tóm
  tắt máy/OS/CPU/RAM/ổ đĩa/GPU/pin, điểm sức khỏe 0–100 kèm phương pháp trừ điểm và danh sách không tính điểm
  rõ ràng, thẻ PASS/WARN/CRIT/INFO, thanh mức độ trực tiếp 1 giây với vùng cảnh báo/nguy hiểm gạch chéo, biểu
  đồ kép 60 giây, bố cục responsive, hover EN+VN
- quạt/GPU-utilization hiển thị N/A trung thực khi không có giao diện được tài liệu hóa.
- **Quy ước tên bản phát hành (batch rename)** — artifact nay là `AIO_Helpdesk_Tools_1.0.3.exe` ,
  `AIO_Helpdesk_Tools_1.0.3.exe.config` và `AIO_Helpdesk_Tools_1.0.3.zip` (CI artifact
  `AIO_Helpdesk_Tools_1.0.3` ), kèm `SHA256SUMS.txt` , `version.txt` là nguồn sự thật duy nhất, tag lệch
  version sẽ làm packaging thất bại.
- Chỉ đổi tên đóng gói — sau khi nâng cấp hãy tạo lại tác vụ hẹn giờ báo cáo/YARA từ exe mới.
- **Hồ sơ chẩn đoán, GPU/thiết bị ngoại vi, dòng thời gian quét (R1)** — hồ sơ Quick/Full/Stress (Stress có
  cảnh báo nhiệt + hủy), kiểm kê GPU kèm lưu ý AdapterRAM và smoke vẽ 2D GDI+ ghi rõ không phải GPU stress,
  kiểm tra hiện diện thiết bị ngoại vi kèm xác nhận hướng dẫn bàn phím/chuột/âm thanh (camera chỉ hiện diện,
  không chụp), dòng thời gian lịch sử quét hợp nhất có lọc + CSV, dải cảm biến Dashboard với lý do N/A trung
  thực.
- **Cảnh báo, chuỗi audit, license, PDF, playbook (R2)** — trung tâm thông báo và cảnh báo ngưỡng tùy chọn (mặc
  định tắt; đĩa/SMART/pin/nhiệt độ/Windows Update/baseline khởi động, snooze/dismiss/lịch sử); nhật ký audit
  JSONL chuỗi hash SHA-256+HMAC (DPAPI) có verify/export (chống sửa lén, nêu rõ giới hạn)
- tab Software & License (CSV kiểm kê không chứa key, key Windows một phần, OA3 che + hiện khi cần, gợi ý phần
    mềm >180 ngày chỉ là quan sát); hướng dẫn Export PDF (in) không thêm thư viện; 5 playbook khắc phục có
    restore point trước, kiểm chứng và rollback.
- **Driver, Wi-Fi mã hóa, icon, hover, Wiki, sẵn sàng cloud (R3)** — trạng thái/nhà cung cấp/version/ngày
  driver từng thiết bị kèm liên kết chính thức hãng/Microsoft Catalog và chạy installer đã xác minh
  Authenticode (hiển thị chữ ký, xác nhận rõ ràng, gợi ý restore point; không đóng gói driver)
- xuất/nhập profile Wi-Fi mã hóa (mật khẩu tùy chọn, AES-256+HMAC/PBKDF2 hoặc DPAPI, xem trước rồi xác nhận
    nhập, audit không chứa bí mật); tạo lại `optimizer.ico` (16–256 px); hover chi tiết hoàn chỉnh IT/NL/ID (69
    mục mỗi ngôn ngữ); Knowledge Wiki mở rộng ≥1.500 từ/mục; tab Cloud Readiness với cài đặt cục bộ mặc định
    tắt và schema payload — **không có server, không đồng bộ cloud trong bản này**.
- **Rà soát cuối + polish UI** — sửa cuộn sidebar (đến được mọi module với 30+ tab), thứ tự tab logic Overview
  → Hardening → Security → Monitoring → Utilities → Reporting → Options, màu nhấn theo module và token mức độ
  ngữ nghĩa, font nội dung ≥10 pt, parity nhãn EN/VN, `docs/DESIGN_SYSTEM.md` .
- **Utilities: PDF Tools / Screenshot / nén file** — thông tin PDF, ảnh-thành-PDF và trích JPEG nhúng không cần
  thư viện (merge/split/rotate/reorder/mật khẩu/metadata/nén PDF chờ quyết định thư viện PDF — PDFsharp chỉ MIT
  đến 6.2.4, từ 6.5.0 là AGPL/thương mại)
- chụp màn hình toàn bộ/cửa sổ/vùng có độ trễ, chú thích (bút/mũi tên/hình chữ nhật/chữ/highlight/pixelate) +
    undo, clipboard, lưu PNG/JPG, lịch sử và hotkey tùy chọn; nén ảnh hàng loạt Light/Balanced/Strong kèm mức
    tiết kiệm trước/sau (WebP chưa hỗ trợ, nêu trung thực).

### Đã gồm từ v1.0.2

- Dashboard thời gian thực & lịch sử hệ thống, YARA Scanner (đóng gói `tools/yara64.exe` đã pin + `rules/` bên
  ngoài, quarantine, cập nhật rule-pack theo version, quét hẹn giờ hàng tuần), chẩn đoán phần cứng.
- Tăng cứng Report & Dispatch (Validate/Test Send, nhật ký gửi + thử lại, bảo vệ bí mật DPAPI, redaction), kiểm
  kê tài sản JSON/CSV + diff thay đổi + gửi hẹn giờ hàng tuần.
- Báo cáo hệ thống HTML theo chuẩn (đánh giá ISO/IEC 27001:2022 Annex A, sổ rủi ro, chi tiết CIS, SHA-256,
  stylesheet in). Chỉ là công cụ ánh xạ/bằng chứng — không phải chứng nhận ISO.
- Bổ sung Network Toolbox (IP công cộng tùy chọn, speed test bằng URL người dùng nhập, Wake-on-LAN, lịch sử
  quét), làm lại kiểm kê phần cứng, Knowledge Wiki, hover tweak chi tiết (hoàn chỉnh
  EN/VN/DE/FR/ES/PT/IT/NL/ID; 19 ngôn ngữ giữ tip ngắn).

### Tải xuống & kiểm chứng

- Asset: `AIO_Helpdesk_Tools_1.0.3.zip` chứa `AIO_Helpdesk_Tools_1.0.3.exe` ,
  `AIO_Helpdesk_Tools_1.0.3.exe.config` , `config.example.js` , `tools/yara64.exe` , `tools/yara-release.json`
  , `rules/` , `LICENSES/YARA-COPYING.txt` , `SHA256SUMS.txt` .
- *[Xác nhận lần chạy packaging CI tạo đúng các tên này trước khi phát hành.]*
- Kiểm chứng ZIP bằng `SHA256SUMS.txt` trước khi chạy. Binary YARA được CI tải và kiểm chứng hash từ bản phát
  hành chính thức đã pin; không commit vào git.
- Yêu cầu Windows 10/11 và .NET Framework 4.8; app yêu cầu quyền administrator. Sao chép `config.example.js`
  thành `config.js` cho kênh gửi báo cáo; bí mật được chuyển sang lưu trữ cục bộ bảo vệ DPAPI khi lưu và không
  bao giờ được commit.

### Giới hạn đã biết *(cập nhật khi phát hành)*

- [ ] Lần chạy CI: *[liên kết / commit]* — phải xanh.
- [ ] Smoke test Windows 10/11 từ ZIP đóng gói: *[ngày, bản Windows, kết quả]*.
- Checklist CIS gồm 19 control đã probe, chưa phải toàn bộ CIS Benchmark; mở rộng catalog là việc tương lai.
- Secure Erase chỉ triển khai Clear; Purge/Destroy là hướng dẫn + hồ sơ xác nhận, không phải xóa đĩa trong app.
- Cloud Readiness chỉ là cài đặt/schema cục bộ — không backend cloud, đồng bộ fleet, RBAC hay đẩy script trong
  bản này.
- Merge/split/rotate/reorder/mật khẩu/metadata/nén PDF và WebP chờ quyết định thư viện PDF; speed test dùng URL
  người dùng nhập và không bao giờ đoán ISP; ô cảm biến hiển thị N/A khi không có giao diện được tài liệu hóa;
  hover chi tiết hoàn chỉnh 9/28 ngôn ngữ UI.

### Changelog

Lịch sử đầy đủ: [CHANGELOG.md](CHANGELOG.md) — mục `[1.0.3]` .
