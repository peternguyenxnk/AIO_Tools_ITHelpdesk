# Network Toolbox: Public IP, Speed Test, Wake-on-LAN & Scan History

<!-- toc:start -->
## 📑 Table of Contents

- [Beginner layer](#beginner-layer)
- [Technical layer](#technical-layer)
- [Operational playbook (expanded, R3)](#operational-playbook-expanded-r3)
- [Tóm tắt tiếng Việt](#tóm-tắt-tiếng-việt)

<!-- toc:end -->


**Status:** Batch E, items 14–16, implemented locally on the v1.0.2 baseline.
Speed test is **partial by design** (see limitations). Pending: CI green +
Windows smoke test, including Wake-on-LAN to a real sleeping wired device.
**Code:** `Optimizer/NetworkExtrasHelper.cs` (logic),
`Optimizer/Controls/NetworkToolsPanel.cs` (Toolbox tabs 6–9),
`Optimizer/Controls/NetworkMonitorPanel.cs` (scan-history hook only).

## Beginner layer

### Public IP (item 14)

"Public IP" is the address the internet sees for your connection — different
from the PC's local `192.168.x.x` address, and shared by everything behind
your router/NAT. The tab is **opt-in button only**: opening the tab never
fetches anything, and a privacy note is shown first, because asking an
external service necessarily reveals your public IP to that service. The
result shows the address, which source answered, and a timestamp. **ISP /
organization is not available** from either source and is never guessed.

### Speed test (item 15) — read the limits

This measures **latency** (ping) and **download timing against a test-file
URL that you enter** (for example a large file on a server you control or a
public test file you trust). Before starting, a confirmation shows the
approximate megabytes that will be downloaded — important on metered
connections. The result is in Mbps with a plain-language explanation and
method notes. **Upload is measured only if you enter an optional POST URL**;
otherwise it is honestly reported as not measured. There is no built-in
"one-click speed test" endpoint, deliberately (technical layer explains why).

### Wake-on-LAN (item 16)

Wake-on-LAN sends a "magic packet" that can power on / wake a wired PC whose
BIOS/UEFI and network adapter have wake enabled. Enter name/MAC/broadcast/
port, or save devices for reuse. Sending is not waking: the UI never claims
the target woke — check the device. Wi-Fi-only devices generally cannot be
woken this way; the target normally needs wired Ethernet, wake enabled in
BIOS/UEFI and in the adapter's Windows settings, and mains power.

### Scan history (item 16)

Finished Network Monitor LAN scans (not cancelled ones) are remembered:
timestamp, subnet, and per-device IP/MAC/hostname/vendor/latency, last 30
scans. The history tab lists scans and devices, exports CSV, and can clear
history with confirmation. Use it to spot "a new device appeared" or "that
printer changed IP" without re-scanning from memory.

## Technical layer

### Public IP mechanics

HTTPS (TLS 1.2+, 10 s timeout, 4 KB streaming cap, redirects off, strict
parsing) to ipify `api.ipify.org` — its official site documents plain-text /
`?format=json` public IP, IP only, no ISP field — with Cloudflare
`cloudflare.com/cdn-cgi/trace` fallback, whose official docs show
`ip=` /`colo=`/`loc=` key=value (shape-validated), also no ISP. Combined
failure produces one graceful message. Cancellable via the shared Toolbox
cancellation token. Constructor/tab-open performs no fetch; only local
WoL/history JSON loads.

### Speed-test mechanics and the endpoint decision

Latency = 4× ICMP ping to the download host (avg/min/max/loss; honest
not-available when ping is blocked). Download = timed streaming GET with
the body discarded, 5/10/25 MB cap, 35 s timeout, progress + cancel, URL
validation (absolute http/https, credentials in URL rejected, URLs never
persisted), data-usage confirmation with approximate MB + hosts. Upload =
optional user POST URL, incompressible random payload, 10 MB cap. Method
limits are printed: single connection, connection setup included, small
files give rough numbers.

Why no hard-coded Cloudflare speed endpoint? `speed.cloudflare.com/__down`
and `__up` are widely used by the browser speed test, but Cloudflare's
Network Quality documentation requires an `Authorization: Bearer` token on
every measurement request (private beta, authorized clients, byte budget).
An endpoint documented for one product is not a documented no-key endpoint
for third-party apps — so this app does not hard-code it (Evidence Rule R18;
verification recorded in `NetworkExtrasHelper.cs` header, README, CHECKPOINT).

### Wake-on-LAN and scan-history mechanics

Magic packet = 102 bytes (6× `0xFF` + target MAC ×16; no RFC — the AMD
Magic Packet format), sent 3× by UDP broadcast, port 9 default
(configurable). MAC validation/normalization accepts colon/hyphen/dot/bare
forms and rejects multicast/broadcast addresses. Subnet broadcast is
pre-filled from the active adapter (IP | ~mask). Saved devices persist
non-secret in `%APPDATA%\AIO_Tools_ITHelpdesk\wol-devices.json` (cap 100,
atomic write, last-sent time). Scan history persists to `scan-history.json`
(last 30, atomic write); recording hooks Network Monitor scan completion and
never throws into the scanner — a save failure is noted in status, the scan
result still stands. CSV export is UTF-8 with BOM for Excel.

### Safety / privacy notes

- Public-IP lookup discloses your public IP to ipify/Cloudflare; that is why
it is opt-in only. On a VPN it shows the VPN exit address.
- Speed test consumes real data (confirmation shows approximate MB) and
contacts the host you entered; only use URLs you trust.
- WoL broadcasts on the local subnet only; saved-device names/MACs are
local non-secret data, but MACs identify hardware — review CSV exports
before sharing.
- Scan history is a local inventory of your LAN; clear it before handing
the PC to someone else if that matters.

### Troubleshooting

| Symptom | Likely cause | Action |
|---|---|---|
| Public IP fails both sources | Offline, captive portal, TLS-intercepting proxy | Check normal browsing; read the combined failure message |
| ISP shown as not available | Documented responses contain no ISP field | Correct by design; do not infer ISP from IP ranges in-app |
| Latency not available, download works | ICMP ping blocked by host/firewall | Expected honest state; download result still valid |
| Speed far below ISP plan | Single connection, small test file, distant/slow host, Wi-Fi | Larger cap, wired connection, closer trusted host; method notes explain bounds |
| WoL sent but device stays asleep | BIOS/adapter wake disabled, Wi-Fi only, wrong broadcast/MAC, no mains | Enable wake in BIOS + adapter, use wired LAN, verify MAC/broadcast |
| Scan missing from history | Scan was cancelled, or save failed (status noted) | Only finished scans record; check status message |

### Verified references

- Endpoint verification recorded in project: ipify official site
(`api.ipify.org` plain-text/JSON public IP), Cloudflare official docs
(`cloudflare.com/cdn-cgi/trace` key=value; Network Quality token
requirement for speed endpoints) — see `CHECKPOINT.md` §1k and
`NetworkExtrasHelper.cs` header.
- Project records: `README.md` §3, `CHECKPOINT.md` §1k,
`PROJECT_INSTRUCTIONS.md` Build Issues Log (Batch E design risk).

## Operational playbook (expanded, R3)

### Separating the layers of "the network is broken"

Network complaints collapse several layers into one sentence, and the tools here exist to separate them.

Public IP answers "how does the internet see this connection" and is the first thing an external service or
firewall administrator will ask for; it does not prove the local network is healthy, and on many connections it
changes over time or is shared behind carrier-grade NAT, so record it with a timestamp and do not build
allow-lists on a dynamic address without understanding that.

Local addressing, gateway reachability, DNS resolution, and application behaviour are different questions with
different fixes. Work from the machine outward: link and adapter state, local IP configuration, gateway, DNS,
then the specific service.

Skipping layers produces the classic wasted afternoon in which a DNS problem is "fixed" by replacing cables and
a captive portal is debugged as a driver fault.

### Speed tests without self-deception

A speed test measures the path to one test endpoint at one moment, under current contention, Wi-Fi conditions,
and device load. That is useful evidence and a poor oracle.

Prefer wired tests when judging the line itself, repeat at different times before escalating to an ISP, and
compare against the contracted service with realistic expectations about overhead and shared media.

The tool's requirement for a user-supplied test-file URL is deliberate honesty: rather than embedding a
third-party endpoint with unknown terms, the operator chooses a known file on a known server, which also means
results are only comparable when the same endpoint is reused.

Record endpoint, time, wired/wireless, and result together; a naked number in a ticket cannot be reproduced or
disputed. If throughput is fine but applications feel slow, investigate latency, DNS, Wi-Fi retransmissions,
and the application itself instead of demanding more bandwidth.

### Wake-on-LAN in practice

Wake-on-LAN sends a magic packet to a sleeping machine's network adapter; success depends on firmware settings,
adapter power management, wired versus wireless support, and whether the packet can reach the right broadcast
domain.

Configure and test it while the machine is in front of you, from the same network segment you will use later,
and document the MAC address and any BIOS/UEFI and driver settings you changed.

Expect routed networks, VLANs, and some docks to block or swallow the packet, and treat Wake-on-LAN as a
convenience for maintenance windows, not as a guaranteed power control for critical recovery.

Security cuts both ways: a machine that can be woken remotely should still require authentication when it
wakes, and wake capability should be disabled where policy says machines must stay off.

### History as the memory of the network

Scan and network history convert "it was slow last week too" into dated observations: which hosts were seen,
which checks ran, what public IP and throughput were recorded, and when things changed.

Review history before escalating, export it when a ticket or ISP case needs evidence, and annotate major
changes (new router, ISP plan change, office move) so future readers can interpret discontinuities.

Protect history like other operational data: hostnames, addresses, and usage patterns describe the
organisation's network. Used consistently, these small records are what let a helpdesk prove whether a fault is
new, recurring, local, or upstream — which is usually the whole argument.

## Tóm tắt tiếng Việt

Batch E (mục 14–16), tab Toolbox 6–9: **Public IP** chỉ chạy khi bấm nút
(không tự gọi khi mở tab, có ghi chú riêng tư), HTTPS tới ipify với dự phòng
Cloudflare trace, hiển thị nguồn + thời gian; **ISP không có trong dữ liệu
trả về nên ghi rõ không khả dụng, không đoán**. **Speed test** đo độ trễ ping
và tốc độ tải từ URL file kiểm tra do người dùng nhập (giới hạn 5/10/25 MB,
xác nhận dung lượng trước, hủy được); upload chỉ đo khi có URL POST do người
dùng nhập — không tích hợp endpoint Cloudflare vì tài liệu chính thức yêu
cầu token ủy quyền. **Wake-on-LAN** gửi magic packet 102 byte qua UDP
broadcast cổng 9, lưu thiết bị cục bộ, gửi đi không có nghĩa máy đã thức.
**Scan history** lưu 30 lần quét LAN hoàn thành (không lưu lần bị hủy), xem/
xuất CSV/xóa có xác nhận.

Phần mở rộng R3 hướng dẫn tách lớp sự cố mạng (public IP không chứng minh mạng nội bộ khỏe, địa chỉ động/CGNAT,
đi từ máy ra ngoài), đo tốc độ không tự lừa (cùng endpoint mới so sánh được, ghi thời gian/có dây–không dây,
băng thông tốt mà ứng dụng chậm thì xét độ trễ/DNS/Wi-Fi), Wake-on-LAN thực tế (firmware, VLAN/broadcast, vẫn
cần xác thực khi máy thức), và dùng lịch sử mạng làm bằng chứng có ngày tháng.
