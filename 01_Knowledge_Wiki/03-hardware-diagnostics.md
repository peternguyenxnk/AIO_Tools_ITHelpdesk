# Hardware Diagnostics — Core Hardware Tests

<!-- toc:start -->
## 📑 Table of Contents

- [Beginner layer](#beginner-layer)
- [Technical layer](#technical-layer)
- [Operational playbook (expanded, R3)](#operational-playbook-expanded-r3)
- [Tóm tắt tiếng Việt](#tóm-tắt-tiếng-việt)

<!-- toc:end -->


**Status:** Implemented on the v1.0.2 baseline (Phase 2); CS0219 CI fix
applied (see below). Pending: CI green + Windows smoke test on real hardware
and VM.
**Code:** `Optimizer/HardwareDiagnosticsHelper.cs` (tests),
`Optimizer/Controls/DiagnosticsPanel.cs` (UI). Related inventory view:
Hardware tabs (`HardwarePanel`, deduplicated Indicium collectors).

## Beginner layer

### Purpose

Hardware Diagnostics runs bounded, cancellable checks that answer "is this
component basically healthy?" before you blame software: a Quick Test sweep
across CPU, RAM, disk, network and battery, plus deeper CPU/RAM stress,
disk SMART/health and speed, network latency/DNS timing, and battery wear.
All results land in one classified table (Category / Test / Status / Metric /
Detail) with CSV export, using PASS / INFO / WARN / FAIL badges. INFO means
"not exposed / not applicable, with a reason" — it is not a failure.

### What each test does

- **Quick Test:** one sweep across CPU, RAM, disk, network and battery —
start here.
- **CPU stress:** verified SHA-256 compute load on all threads for
30/60/120 s. "Verified" means the result is checked, not just busywork.
- **RAM test:** pattern-verified allocation test — writes known patterns and
reads them back.
- **Disk & SMART:** `MSFT_PhysicalDisk` health,
`MSStorageDriver_FailurePredictStatus` SMART prediction, drive inventory,
and a sequential write/read speed test on a single verified temp file that
is always deleted afterwards.
- **Network:** gateway/internet ICMP latency + jitter and DNS resolution
timing.
- **Battery:** wear % from design vs full-charge capacity (`root\WMI`
battery classes + `Win32_Battery` , cycle count when exposed).

### Safety notes

- Stress tests deliberately load the PC: fans will spin up, laptops should
be on mains power, and you should not run them during a user's deadline.
They are bounded (fixed durations) and cancellable.
- The disk speed test writes one temp file and always deletes it; it does
not benchmark by filling the disk.
- A PASS here is a smoke-level health signal, not a vendor certification.
Intermittent faults (heat, marginal RAM, failing cable) can pass a short
test and fail in daily use — repeat under the failing conditions and check
System History (entry 02).

## Technical layer

### How it works

- Helper/UI separation: `HardwareDiagnosticsHelper` owns collectors and
tests; `DiagnosticsPanel` only renders rows and progress. New features in
this project follow the same rule (helper = data/tests/process logic,
panel = UI only) so troubleshooting stays easy.
- Storage health via `MSFT_PhysicalDisk` ; when it returns zero disks the
helper now emits an Info "not exposed" row instead of silence. SSD
temperature/wear/power-on hours/uncorrected errors come from
`MSFT_StorageReliabilityCounter` when the bus exposes them; otherwise the
UI says "not exposed by this disk/bus" (INFO), never failure wording.
- Units: GiB everywhere on screen, decimal GB stated once in summaries —
mixing them caused the "274.87 GB vs 256.0 GB" confusion in owner review.
Bus types are mapped to NVMe/SATA/USB/virtual; raw enum codes are never
shown to beginners.
- Collectors that fill static lists clear them first and UI/export dedupe by
stable identity (volume DeviceID, CPU name, NIC MAC): the duplicate-
partition bug came from appending without clearing.

### The CS0219 lesson

GitHub Actions MSBuild failed with `CS0219: variable 'storageFound' assigned
but never used` because `TreatWarningsAsErrors` turns warnings into build
failures. The fix uses the flag meaningfully (the Info "not exposed" row
above) — no pragma/discard hacks. Prevention, logged in
`PROJECT_INSTRUCTIONS.md` : after any refactor, scan touched files for
assigned-but-never-read variables/fields (CS0219/CS0414/CS0649); a leftover
flag usually means a missing honest-state branch, not dead code to silence.

### Honest limitations

- SMART prediction is the drive's own failure-prediction flag; many failing
drives never set it, and USB enclosures often expose nothing. "Not
exposed" must be read as "unknown", not "healthy".
- RAM pattern test inside Windows cannot test memory the OS/kernel holds;
for suspected RAM faults, a boot-time memory test is still the reference.
- Battery wear depends on firmware reporting design/full-charge capacity;
VMs and some desktops expose no battery at all (INFO, correctly).
- Network latency/DNS timing measure this PC's path at this moment; they do
not prove ISP quality (see entry 08 for the speed-test limits).

### Troubleshooting

| Symptom | Likely cause | Action |
|---|---|---|
| SMART rows say "not exposed" | USB enclosure / virtual disk / bus does not expose counters | INFO is correct; test the bare drive or vendor tool if suspicion remains |
| Duplicate partitions/devices | Pre-rework build (static lists not cleared) | Update; dedupe by DeviceID is in the Hardware rework |
| Stress test cancelled / PC very slow during test | Expected load; or thermal throttling | Run on mains, close user work, compare temperatures; repeat shorter |
| Battery section empty on desktop/VM | No battery exposed | Correct INFO state, not a bug |
| CI CS0219 after refactor | Assigned-but-unused variable under TreatWarningsAsErrors | Use the flag for an honest-state branch or remove the dead assignment properly |

### Verified references

- Project records: `README.md` §10 + Hardware inventory notes,
`CHECKPOINT.md` §1b/§1e/§1i (CS0219), `PROJECT_INSTRUCTIONS.md` Build
Issues Log (Hardware + CS0219 entries).
- WMI/CIM class names above are the ones the implemented collectors query
(`MSFT_PhysicalDisk`, `MSStorageDriver_FailurePredictStatus` ,
`MSFT_StorageReliabilityCounter` , `Win32_Battery` ); verify properties
against Microsoft Learn before extending them (Evidence Rule R18).

## Operational playbook (expanded, R3)

### Choosing the right test depth

Diagnostics are organised so a quick sanity check does not cost an hour and a deep check is a deliberate
decision.

The Quick profile answers "is anything obviously broken" in minutes; Full adds GPU inventory, the bounded 2D
render smoke, and peripheral presence; Stress deliberately loads CPU, memory, and disk and therefore carries a
thermal warning and a cancel path.

Match depth to the complaint: a machine that blue-screens under load justifies Stress with the user warned and
work saved; a machine that merely feels slow usually needs Quick plus the dashboard, not a stress run that
heats a marginal laptop and creates a new incident.

Always ask what changed recently — new RAM, a dropped laptop, a driver update, a spill — because history
localises faults faster than any test. Record the profile, duration, and result classification in the ticket so
the next technician does not repeat the same run blindly.

### Interpreting component results

Treat each result as evidence with a confidence level, not as a verdict stamped by the machine.

A memory allocation test that passes does not prove every cell is healthy at every temperature; it proves the
tested pattern survived the tested window, which is why intermittent faults may need repeated or longer runs
and, ultimately, swapping known-good parts.

Disk health combines SMART/reliability counters with read/write behaviour: a drive reporting warnings deserves
backup first and replacement planning even if benchmarks look fine today, because the cost asymmetry is extreme
— a planned replacement is an inconvenience, an unplanned failure is data loss.

Battery wear is a ratio of full-charge to design capacity; high wear explains short runtime but does not by
itself prove a safety problem, while swelling, heat, or sudden shutdowns at moderate charge are
stop-and-escalate signs regardless of percentages.

GPU inventory reports what Windows reports, including the documented AdapterRAM under-reporting on large cards,
and the GDI+ render smoke only proves the 2D path draws correctly; neither is a GPU stress test, and the panel
says so rather than dressing up a smoke test as validation.

### Peripherals and guided checks

Peripheral presence checks confirm Windows can see a keyboard, pointing device, audio endpoint, printer, or
camera; they deliberately do not capture camera images or microphone audio, because presence plus a guided
human confirmation (type in the test area, move and click, listen for the tone and answer heard/not heard)
gives the helpdesk answer without creating privacy incidents.

When presence fails, work the physical layer first — cable, port, hub, dock, Bluetooth pairing, and a different
machine if available — before reinstalling drivers, and use Devices & Drivers to check error codes and driver
dates.

When presence succeeds but function fails, the fault is usually configuration: default device selection, muted
endpoints, printer queues, or application permissions. Document which layer failed; "printer broken" tickets
that actually mean "wrong default printer" waste everyone's time.

### Safety and escalation

Stress tests raise temperature and power draw: never run them unattended on a machine with a swollen battery, a
blocked fan, or unsaved user work, and stop if the chassis becomes unusually hot or the machine throttles hard.
Back up before disk tests on any drive already warning.

Escalate with data: attach the classified results, note what was not tested and why, and state the next
physical step you recommend (reseat, swap, vendor warranty) instead of repeating software tests that cannot
distinguish the remaining hypotheses.

## Tóm tắt tiếng Việt

Hardware Diagnostics chạy các kiểm tra có giới hạn và hủy được: Quick Test
tổng thể, stress CPU (SHA-256 có kiểm chứng, 30/60/120 giây), test RAM ghi/
đọc mẫu, sức khỏe đĩa/SMART (`MSFT_PhysicalDisk`,
`MSStorageDriver_FailurePredictStatus` ) kèm đo tốc độ bằng một file tạm luôn
được xóa, độ trễ mạng/DNS và độ chai pin. Kết quả vào một bảng phân loại với
nhãn PASS/INFO/WARN/FAIL — INFO nghĩa là "không được lộ ra/không áp dụng,
kèm lý do", không phải lỗi. Bài học CS0219: dự án bật TreatWarningsAsErrors
nên biến gán mà không đọc sẽ làm CI thất bại; cách sửa đúng là dùng cờ đó
cho nhánh trạng thái trung thực, không dùng pragma che giấu. PASS ở đây là
tín hiệu sức khỏe cơ bản, không phải chứng nhận của hãng.

Phần mở rộng R3 hướng dẫn chọn độ sâu kiểm tra (Quick/Full/Stress) theo triệu chứng, cách đọc kết quả từng linh
kiện với mức tin cậy trung thực (RAM pass chưa phải bảo đảm tuyệt đối, SMART cảnh báo thì sao lưu trước, pin
phồng là dừng và leo thang, GPU smoke không phải stress test), kiểm tra ngoại vi không xâm phạm riêng tư, và an
toàn nhiệt/nguồn khi stress.
