# Dashboard & History — Live Monitor and System History

<!-- toc:start -->
## 📑 Table of Contents

- [Beginner layer](#beginner-layer)
- [Technical layer](#technical-layer)
- [Operational playbook (expanded, R3)](#operational-playbook-expanded-r3)
- [Tóm tắt tiếng Việt](#tóm-tắt-tiếng-việt)

<!-- toc:end -->


**Status:** Implemented on the v1.0.2 baseline (Phase 2); Live Monitor gauge/
sampling fix applied as Batch 0 after owner screenshot review. Pending: CI
green + Windows smoke test (gauge look wide/narrow, light theme, values on
first show, pause/resume/interval).
**Code:** `Optimizer/SystemDashboardHelper.cs` (sampling/history logic),
`Optimizer/Controls/DashboardPanel.cs` (UI), `Optimizer/Controls/PanelUi.cs`
(UI-thread marshaling, gauge geometry).

## Beginner layer

### Purpose

The Dashboard answers two helpdesk questions quickly: "Is this PC busy right
now, and with what?" (Live Monitor) and "Has this PC been crashing, hanging
or shutting down unexpectedly?" (System History). It is an observability
view, not a repair tool: it changes no settings.

### Live Monitor — what you see

Four bounded arc-gauge cards — CPU (violet), RAM (cyan), Disk (amber/orange),
Network (green) — each with title, value, detail line and a 60-sample
sparkline in its own zone so nothing clips. Arcs shift amber at ≥75% and red
at ≥90%. Cards wrap 4-across, or 2×2 on narrow windows. Sampling starts when
the tab is shown; values appear in about half a second thanks to a warm-up
sample. Pause/Resume and the 1/2/5-second refresh interval apply
immediately. No sampling runs while the tab is hidden, so the Dashboard does
not load the PC when you are not looking at it. Every gauge and control has a
beginner hover explanation.

How to read it: a brief CPU spike while opening an app is normal. Sustained
CPU or Disk near 100%, RAM persistently near full, or a flat-zero network
rate during a download are the patterns worth investigating further (then use
Network Monitor / Hardware Diagnostics / Task Manager for the culprit).

### System History — what you see

A reliability timeline merged from `Win32_ReliabilityRecords` and the Event
Log: application crashes/hangs, bugchecks (BSOD), unexpected shutdowns
(Kernel-Power 41 / EventLog 6008) and updates, over 7/30/90-day ranges with a
category filter and CSV export. Use it to correlate "it started crashing
after Tuesday's update" with actual recorded events instead of memory.

## Technical layer

### How it works

- CPU from `GetSystemTimes` (idle/kernel/user deltas), RAM from
`GlobalMemoryStatusEx` , Disk busy % + throughput from `PhysicalDisk`
performance counters, Network utilization + download/upload rates from
per-adapter statistics.
- Delta metrics (CPU/network/disk) need a primed baseline: on tab show the
helper re-baselines (`LiveMonitor.ResetBaselines()`), waits ~450 ms, then
takes the first real sample, so values appear in ~0.5 s instead of after a
full interval. A `WarmingUp` flag and API-failure warnings keep states
honest; errors surface in the status line and log, never as silent "—".
- `PhysicalDisk` counter names are localized on some Windows languages; when
they cannot be read the disk gauge degrades to N/A with a logged warning
rather than showing a wrong number.
- Sampling runs off the UI thread; results are marshaled back with
`PanelUi.Ui` , which **queues** callbacks for `HandleCreated` (exactly-once)
instead of dropping them.

### The Batch 0 lesson (why the gauges once showed "—")

Owner screenshots showed giant empty rings, clipped labels, values stuck on
"—" and status stuck on "Sampling...". Root causes: (1) the panel constructor
sampled before its window handle existed (created inside a not-yet-selected
tab) and `PanelUi.Ui` dropped the completion callback when
`!IsHandleCreated` , so the busy flag never reset and every later sample was
refused; (2) the gauge row was percent-height, so cards stretched full-height
and fixed-offset title/detail/sparkline clipped; (3) first-sample deltas had
no warm-up baseline; (4) sample errors were swallowed. Prevention rules are
logged in `PROJECT_INSTRUCTIONS.md` : never drop a UI-marshal callback that
resets state, never start async work in a constructor before the handle
exists, busy flags reset on every path including errors, custom-drawn cards
get bounded height + zoned geometry, delta metrics need a primed baseline,
failures must be visible.

### Honest limitations

- Gauges are sampled snapshots (1/2/5 s), not a profiler: short spikes
between samples are missed, and per-process attribution lives in other
tools.
- Disk busy % may be N/A on localized Windows (counter-name issue above);
throughput and the other gauges still work.
- History is only as complete as Windows' own reliability/event records:
if event logging was cleared or the Reliability Analysis task never ran,
the timeline has gaps. Absence of records is not proof of stability.

### Troubleshooting

| Symptom | Likely cause | Action |
|---|---|---|
| Values stuck on "—" | Pre-Batch-0 build, or sampling error shown in status line | Update to a build with the Batch 0 fix; read the status/log message |
| Disk gauge N/A | Localized `PhysicalDisk` counter names | Expected degradation; check log warning, use throughput/other gauges |
| History empty | Short range selected, or reliability records absent | Try 90 days; check Event Viewer / Reliability Monitor for the same period |
| Gauges look stretched/clipped | Old percent-height layout | Batch 0 bounded cards (~302 px, 2×2 wrap) fix this; screenshot wide + narrow after updating |

### Verified references

- Microsoft Learn, `GetSystemTimes` function:
https://learn.microsoft.com/sl-si/windows/win32/api/processthreadsapi/nf-processthreadsapi-getsystemtimes
- Microsoft Learn, `GlobalMemoryStatusEx` function:
https://docs.microsoft.com/en-gb/windows/win32/api/sysinfoapi/nf-sysinfoapi-globalmemorystatusex
- Project records: `README.md` §8, `CHECKPOINT.md` §1b/§1f,
`PROJECT_INSTRUCTIONS.md` Build Issues Log (Dashboard entry).

## Operational playbook (expanded, R3)

### What the dashboard is for

The Dashboard & History view exists to answer "is this machine struggling right now, and has it been struggling
over time?" without opening Task Manager, Event Viewer, and three other tools.

Live gauges show current CPU, memory, disk, and network pressure; history and the unified scan timeline (added
in R1) show what the tools themselves have done and found.

The Overview tab is the at-a-glance health summary; this dashboard is where you watch behaviour over minutes
and correlate it with events.

That difference matters when a user says "it is slow sometimes": a single screenshot of a calm machine proves
nothing, while a few minutes of gauges during the reported slowdown, plus the timeline of recent scans, alerts,
and reports, usually shows whether the bottleneck is CPU saturation, memory pressure with paging, a disk at one
hundred percent active time, or network throughput that simply does not match the task.

### Watching with intent

Decide what you expect to see before you watch. If opening a large spreadsheet is slow, disk and CPU should
spike briefly and settle; sustained disk saturation with low throughput suggests a failing drive or an
antivirus scan, while sustained CPU with one process dominating suggests a runaway task.

Use the pause and refresh-interval controls to capture a stable reading instead of chasing flickering numbers,
and note the warm-up behaviour: the first samples after opening can be unrepresentative while counters
initialise, which the panel labels rather than hiding.

Sensor values that the hardware does not expose through a documented interface — fan speed and GPU utilisation
on much hardware — are shown as not available with a reason.

Treat that honesty as a feature: an invented number would be worse than a gap, because decisions (replace a
fan, blame a GPU) would rest on fiction. When a value matters and is unavailable here, use the vendor's own
utility or the BIOS hardware monitor and record that source in the ticket.

### History, timeline, and evidence

History turns anecdotes into evidence.

Before changing anything on a misbehaving machine, glance at the timeline: recent diagnostic runs, YARA scans,
report dispatches, and alert events often explain the present (for example, a scheduled scan running during the
reported slowdown, or repeated disk warnings trending the wrong way).

Export the timeline to CSV when a ticket needs an attachment, and filter by type and date instead of scrolling.
After a fix, run the same check again so the timeline contains the after state; a ticket that shows warning,
action, and clean re-check closes faster and survives audit.

Remember the limits: the local timeline is capped, lives on the machine, and is only as complete as the actions
taken through this app.

It complements, and never replaces, Windows Event Logs, the antivirus console, and the hash-chained audit log
in Alerts & Audit, which is the tamper-evident record of security-relevant actions.

### Common misreadings

High memory use alone is not a fault: Windows caches aggressively, and the question is whether the machine is
paging hard under pressure. One hundred percent disk active time with tiny throughput is more worrying than the
same percentage during a large copy.

Network gauges show this adapter's traffic, not internet health; pair them with the Network tools before
blaming the ISP.

Finally, gauges are samples, not oscilloscopes: brief spikes between samples are missed by design, so for
intermittent faults combine a longer watch with event-log timestamps rather than demanding the gauge catch the
exact millisecond.

## Tóm tắt tiếng Việt

Dashboard gồm Live Monitor (đồng hồ CPU/RAM/Disk/Network kèm biểu đồ
sparkline 60 mẫu, lấy mẫu khi tab được mở, giá trị hiện sau khoảng 0,5 giây
nhờ mẫu khởi động, tạm dừng/tiếp tục và chu kỳ 1/2/5 giây áp dụng ngay) và
System History (dòng thời gian độ tin cậy từ `Win32_ReliabilityRecords` +
Event Log: crash/hang/BSOD/tắt máy bất ngờ, lọc 7/30/90 ngày, xuất CSV).
Đây là công cụ quan sát, không sửa cài đặt. Bài học Batch 0: không bao giờ
làm rơi callback UI dùng để reset trạng thái, không chạy việc bất đồng bộ
trong constructor trước khi có handle, và lỗi phải hiển thị rõ thay vì im
lặng hiện "—". Disk có thể hiện N/A trên Windows bản địa hóa tên counter —
đó là suy giảm trung thực, không phải số sai.

Phần mở rộng R3 giải thích cách dùng Dashboard & History để chẩn đoán máy chậm: quan sát có chủ đích (kỳ vọng
trước, phân biệt CPU/RAM/đĩa/mạng), tôn trọng giá trị N/A trung thực cho cảm biến không lộ qua giao diện tài
liệu, dùng timeline/CSV làm bằng chứng trước–sau khi sửa, và tránh hiểu sai thường gặp (RAM cao chưa chắc lỗi,
đĩa 100% với throughput thấp mới đáng lo, gauge là mẫu lấy theo chu kỳ chứ không phải máy hiện sóng).
