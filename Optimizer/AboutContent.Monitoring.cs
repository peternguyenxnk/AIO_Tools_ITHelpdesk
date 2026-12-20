using System.Collections.Generic;

namespace Optimizer {
    internal static partial class AboutContent {
        static void AddMonitoring(Dictionary<string, AboutSection[]> map) {
            map["overviewTab"] = new[] {
                S("About Overview", "Giới thiệu Tổng quan", "关于总览",
@"Overview is the home screen: machine health at a glance. It answers three questions quickly: what machine is this, is anything measurably wrong right now, and where should I go next? It does not fix things by itself; cards and buttons take you to the workspace that does the work.

Start here when a user says the PC is slow or strange. Read the health score and its deductions first, then the live bars, then open the suggested workspace. If everything probed passes, the problem may be intermittent, application-specific, or outside what Windows exposes to this app.",
@"Tổng quan là màn hình chính: sức khỏe máy trong một màn hình. Nó trả lời nhanh ba câu hỏi: đây là máy gì, hiện có gì đo được là đang sai không, và nên đi tiếp tới đâu? Nó không tự sửa; các thẻ và nút sẽ đưa bạn tới workspace làm việc đó.

Hãy bắt đầu ở đây khi người dùng nói máy chậm hoặc lạ. Đọc điểm sức khỏe và các khoản trừ trước, rồi các thanh trực tiếp, rồi mở workspace được gợi ý. Nếu mọi kiểm tra đo được đều đạt, vấn đề có thể chỉ xảy ra từng lúc, nằm trong một ứng dụng cụ thể, hoặc ngoài những gì Windows cho ứng dụng này thấy.",
@"总览是主屏幕：一眼看清机器健康状况。它快速回答三个问题：这是什么机器、现在有没有可测量的异常、下一步该去哪里？它本身不修复问题；卡片和按钮会带你到真正处理问题的工作区。

当用户说电脑慢或异常时，先从这里开始。先看健康分数及其扣分项，再看实时条，然后打开建议的工作区。如果所有可探测的检查都通过，问题可能只是偶发、只与某个应用有关，或超出了 Windows 向本应用公开的范围。"),
                S("Machine summary cards", "Thẻ tóm tắt máy", "机器摘要卡片",
@"Eight cards identify the machine: model and computer name, operating system, CPU with physical cores and logical threads, RAM total and module count, disk model and media type, GPU and driver, battery, and free space on the system drive.

How to read them:
• Cores are physical processing units; logical threads include simultaneous multithreading, so 8 cores / 16 threads is normal, not a duplicate.
• Sizes use GiB (1 GiB = 2^30 bytes, the IEC binary unit). A disk sold as 512 GB therefore shows about 476 GiB. That is unit conversion, not missing space.
• Not exposed means firmware, a virtual machine, or the bus did not report the value. The app shows that honestly instead of inventing a number; it is not by itself a fault.",
@"Tám thẻ nhận diện máy: model và tên máy, hệ điều hành, CPU với lõi vật lý và luồng logic, tổng RAM và số thanh, model và loại ổ đĩa, GPU và driver, pin, và dung lượng trống ổ hệ thống.

Cách đọc:
• Lõi là đơn vị xử lý vật lý; luồng logic gồm đa luồng đồng thời, nên 8 lõi / 16 luồng là bình thường, không phải trùng lặp.
• Dung lượng dùng GiB (1 GiB = 2^30 byte, đơn vị nhị phân IEC). Ổ bán là 512 GB sẽ hiện khoảng 476 GiB. Đó là đổi đơn vị, không phải mất dung lượng.
• Không đọc được nghĩa là firmware, máy ảo hoặc bus không báo giá trị. Ứng dụng hiện đúng như vậy thay vì bịa số; riêng điều này không phải lỗi.",
@"八张卡片标识机器：型号与计算机名、操作系统、CPU 物理核心与逻辑线程、内存总量与条数、磁盘型号与介质类型、GPU 与驱动、电池，以及系统盘可用空间。

如何解读：
• 核心是物理处理单元；逻辑线程包含同步多线程，所以 8 核 / 16 线程是正常的，不是重复。
• 容量使用 GiB（1 GiB = 2^30 字节，IEC 二进制单位）。标称 512 GB 的磁盘显示约 476 GiB。这是单位换算，不是空间丢失。
• 未公开表示固件、虚拟机或总线没有报告该值。应用如实显示而不是编造数字；这本身不算故障。"),
                S("Health score and health cards", "Điểm sức khỏe và thẻ sức khỏe", "健康分数与健康卡片",
@"The score starts at 100 and subtracts only for problems actually probed. Every deduction is printed, and anything that could not be counted (for example battery wear on a desktop or VM, or SMART data a USB/VM disk does not expose) is listed as not counted rather than silently treated as good or bad.

Six cards show CPU, RAM, disk health, system-drive free space, battery, and drivers with PASS / WARN / CRIT style badges:
• System drive below 15 percent free warns; below 10 percent is critical, because Windows Update, temp files and paging need headroom.
• Battery health compares full-charge capacity with design capacity; below about 80 percent usually means plan replacement.
• Driver problems count real error devices; disabled or not-connected devices are normal and excluded.
• Disk health uses SMART prediction and Windows Storage health where exposed. SMART is a self-monitoring standard for drives; a warning means back up first, then diagnose, not keep stress-testing.",
@"Điểm bắt đầu từ 100 và chỉ trừ cho vấn đề thực sự đo được. Mọi khoản trừ đều được in ra, và thứ không tính được (ví dụ độ chai pin trên máy bàn/VM, hoặc dữ liệu SMART mà ổ USB/VM không lộ) được liệt kê là không tính, thay vì âm thầm coi là tốt hay xấu.

Sáu thẻ hiện CPU, RAM, sức khỏe ổ đĩa, dung lượng trống ổ hệ thống, pin và driver với nhãn kiểu PASS / WARN / CRIT:
• Ổ hệ thống còn dưới 15 phần trăm trống sẽ cảnh báo; dưới 10 phần trăm là nghiêm trọng, vì Windows Update, file tạm và paging cần khoảng trống.
• Sức khỏe pin so dung lượng sạc đầy với dung lượng thiết kế; dưới khoảng 80 phần trăm thường nghĩa là nên lên kế hoạch thay.
• Lỗi driver chỉ tính thiết bị lỗi thật; thiết bị bị tắt/không kết nối là bình thường và bị loại trừ.
• Sức khỏe ổ dùng dự báo SMART và Windows Storage health nếu đọc được. SMART là chuẩn tự giám sát của ổ đĩa; có cảnh báo thì sao lưu trước, rồi mới chẩn đoán, đừng tiếp tục stress-test.",
@"分数从 100 开始，只对实际探测到的问题扣分。每一项扣分都会列出；无法计入的项目（例如台式机/虚拟机的电池损耗，或 USB/虚拟机磁盘未公开的 SMART 数据）会标为未计入，而不是悄悄当作好或坏。

六张卡片显示 CPU、内存、磁盘健康、系统盘可用空间、电池和驱动，带 PASS / WARN / CRIT 类徽章：
• 系统盘可用低于 15% 会警告；低于 10% 为严重，因为 Windows Update、临时文件和分页需要余量。
• 电池健康是满充容量与设计容量之比；低于约 80% 通常意味着应计划更换。
• 驱动问题只统计真正报错的设备；已禁用或未连接的设备是正常的，会被排除。
• 磁盘健康使用 SMART 预测和 Windows Storage 健康状态（如可读取）。SMART 是驱动器的自我监测标准；出现警告时先备份再诊断，不要继续压力测试。"),
                S("Shortcut widgets", "Widget lối tắt", "快捷小部件",
@"Six widgets summarise other workspaces and act as shortcuts: Benchmark / Diagnostics (last recorded suite and pass rate, not an invented score), YARA scanner (engine and rule presence, last scan), CIS Score (passed/failed applicable controls from the CIS Benchmarks hardening checklists), Restore / Undo (restore points), Network (adapter, address and gateway state), and Security Posture.

Not run yet, not scanned yet, or N/A are honest states, not failures. Click through to run the real check in its own workspace; Overview only reports what was recorded. This separation matters: a summary must never pretend a test ran when it did not.",
@"Sáu widget tóm tắt các workspace khác và làm lối tắt: Benchmark / Chẩn đoán (bộ test ghi nhận gần nhất và tỉ lệ đạt, không bịa điểm), máy quét YARA (engine và rule, lần quét cuối), Điểm CIS (số kiểm soát đạt/không đạt áp dụng được từ checklist tăng cứng CIS Benchmarks), Khôi phục / Hoàn tác (điểm khôi phục), Mạng (adapter, địa chỉ và gateway), và Tư thế bảo mật.

Chưa chạy, chưa quét hoặc N/A là trạng thái trung thực, không phải lỗi. Bấm vào để chạy kiểm tra thật trong workspace của nó; Tổng quan chỉ báo những gì đã ghi nhận. Sự tách bạch này quan trọng: bản tóm tắt không bao giờ được giả vờ một bài test đã chạy khi nó chưa chạy.",
@"六个小部件汇总其他工作区并充当快捷入口：基准/诊断（最近记录的测试套件与通过率，不编造分数）、YARA 扫描器（引擎与规则、最近扫描）、CIS 分数（CIS Benchmarks 加固清单中适用控制项的通过/失败数）、恢复/撤销（还原点）、网络（适配器、地址与网关状态）和安全态势。

未运行、未扫描或 N/A 是如实状态，不是失败。点击进入其工作区运行真正的检查；总览只报告已记录的内容。这种分离很重要：摘要绝不能假装未运行的测试已经运行。"),
                S("Live bars", "Thanh trực tiếp", "实时条",
@"Six live bars sample about once per second while Overview is visible: CPU, temperature, RAM, CPU clock, disk I/O, and battery. Hatched zones mark warning and critical ranges.

How to read them:
• A brief CPU or disk spike when opening an app is normal. Sustained near-100 percent with a slow machine is the signal.
• RAM near full plus heavy disk I/O often means paging: Windows is using disk as overflow memory, which is far slower.
• Temperature and clock are only as good as the sensors firmware exposes; a VM may report neither. High temperature with falling clock suggests thermal throttling, the CPU slowing itself to stay safe.
• Sampling stops when the tab is hidden, so a background Overview costs no wake-ups.",
@"Sáu thanh trực tiếp lấy mẫu khoảng mỗi giây khi Tổng quan đang hiện: CPU, nhiệt độ, RAM, xung nhịp CPU, đọc/ghi ổ đĩa và pin. Vùng gạch chéo đánh dấu khoảng cảnh báo và nghiêm trọng.

Cách đọc:
• CPU hoặc ổ đĩa vọt lên ngắn khi mở ứng dụng là bình thường. Duy trì gần 100 phần trăm kèm máy chậm mới là tín hiệu.
• RAM gần đầy cộng đọc/ghi ổ nhiều thường nghĩa là paging: Windows dùng ổ đĩa làm bộ nhớ tràn, chậm hơn rất nhiều.
• Nhiệt độ và xung nhịp chỉ tốt bằng cảm biến firmware lộ ra; VM có thể không báo cả hai. Nhiệt cao kèm xung nhịp giảm gợi ý thermal throttling, CPU tự chậm lại để an toàn.
• Lấy mẫu dừng khi tab bị ẩn, nên Tổng quan ở nền không tốn wake-up.",
@"六条实时条在总览可见时约每秒采样一次：CPU、温度、内存、CPU 时钟、磁盘 I/O 和电池。斜纹区表示警告和严重范围。

如何解读：
• 打开应用时 CPU 或磁盘短暂冲高是正常的。持续接近 100% 且机器变慢才是信号。
• 内存接近满且磁盘 I/O 很高通常意味着分页：Windows 把磁盘当溢出内存，慢得多。
• 温度和时钟取决于固件公开的传感器；虚拟机可能两者都不报告。高温伴随时钟下降提示热节流，即 CPU 主动降速以保持安全。
• 标签页隐藏时采样停止，后台总览不会消耗唤醒。"),
                S("60-second charts, Refresh, Pause, Quick Cleanup", "Biểu đồ 60 giây, Làm mới, Tạm dừng, Dọn dẹp nhanh", "60 秒图表、刷新、暂停、快速清理",
@"Two charts keep the last 60 seconds: CPU load with reported clock, and temperature with RAM and disk throughput. Use them to see pattern, not just instant value: repeated spikes every few seconds suggest a scheduled task or sync client; a flat high line suggests one hungry process; load that follows your clicks is usually normal.

Refresh re-reads the static summary and score. Pause freezes live bars and charts so you can read or screenshot them; press Resume to sample again. Quick Cleanup jumps to the Cleaner workspace; it does not delete anything from Overview itself. The Administrator / Standard user badge matters because some probes and fixes need elevation; a standard-user reading may legitimately show less.",
@"Hai biểu đồ giữ 60 giây gần nhất: tải CPU kèm xung nhịp báo cáo, và nhiệt độ kèm RAM và thông lượng ổ đĩa. Dùng chúng để thấy mẫu hình, không chỉ giá trị tức thời: vọt lên lặp lại mỗi vài giây gợi ý tác vụ theo lịch hoặc ứng dụng đồng bộ; đường cao phẳng gợi ý một tiến trình ngốn tài nguyên; tải đi theo cú bấm của bạn thường là bình thường.

Làm mới đọc lại tóm tắt tĩnh và điểm. Tạm dừng đóng băng thanh và biểu đồ trực tiếp để bạn đọc hoặc chụp màn hình; bấm Tiếp tục để lấy mẫu lại. Dọn dẹp nhanh nhảy tới workspace Cleaner; nó không xóa gì từ chính Tổng quan. Nhãn Quản trị viên / Người dùng thường quan trọng vì vài kiểm tra và sửa chữa cần quyền nâng cao; người dùng thường có thể thấy ít hơn một cách hợp lệ.",
@"两张图表保留最近 60 秒：CPU 负载与报告时钟，以及温度与内存、磁盘吞吐。用它们看模式而非瞬时值：每隔几秒重复冲高提示计划任务或同步客户端；平直的高线提示某个进程很耗资源；随点击变化的负载通常正常。

刷新会重读静态摘要和分数。暂停冻结实时条和图表，方便阅读或截图；点继续恢复采样。快速清理跳转到 Cleaner 工作区；它不会在总览本身删除任何东西。管理员/标准用户徽章很重要，因为某些探测和修复需要提权；标准用户看到的信息较少是合理的。"),
                S("Top risks, recent changes, shortcuts", "Rủi ro hàng đầu, thay đổi gần đây, lối tắt", "主要风险、最近更改、快捷方式",
@"The subtitle under the health score counts probed deductions; click the score card for the full deduction list with reasons. No probed issues means the checks that could run found nothing - not a guarantee the machine is healthy, because unprobed items are listed as not counted. The Restore / Undo widget also shows the most recent recorded activity from scan/change history, so you can see what was done last before changing more. Ctrl+K opens the command palette from anywhere; Useful Commands is one click from Overview and from Hardware & Diagnostics. Theory: triage order matters - evidence first (score, deductions, recent changes), then the least invasive fix, then verify. This follows ISO/IEC 27001:2022 Annex A 8.16 (monitoring activities) and 8.9 (configuration management) in spirit: observe, record, change deliberately.",
@"Dòng phụ dưới điểm sức khỏe đếm số khoản trừ đã đo; bấm thẻ điểm để xem danh sách trừ đầy đủ kèm lý do. Không có vấn đề đo được nghĩa là các kiểm tra chạy được không tìm thấy gì - không đảm bảo máy khỏe, vì mục chưa đo được liệt kê là không tính. Widget Khôi phục / Hoàn tác cũng hiện hoạt động ghi nhận gần nhất từ lịch sử quét/thay đổi, để bạn thấy việc cuối cùng đã làm trước khi đổi thêm. Ctrl+K mở bảng lệnh từ mọi nơi; Lệnh hữu ích cách Tổng quan một cú bấm và cũng ở Phần cứng & Chẩn đoán. Lý thuyết: thứ tự phân loại quan trọng - bằng chứng trước (điểm, khoản trừ, thay đổi gần đây), rồi sửa nhẹ nhất, rồi kiểm chứng. Điều này theo tinh thần ISO/IEC 27001:2022 Phụ lục A 8.16 (hoạt động giám sát) và 8.9 (quản lý cấu hình): quan sát, ghi nhận, thay đổi có chủ ý.",
@"健康分数下的副标题统计已探测的扣分项；点击分数卡查看带原因的完整扣分列表。无已探测问题表示能运行的检查未发现问题——不保证机器健康，因为未探测项列为未计入。恢复/撤销小部件还显示扫描/更改历史中最近记录的活动，让你在进一步更改前看到上次做了什么。Ctrl+K 可在任何位置打开命令面板；实用命令距总览一次点击，也在硬件与诊断中。原理：分诊顺序很重要——先证据（分数、扣分、最近更改），再最轻修复，然后验证。这遵循 ISO/IEC 27001:2022 附录 A 8.16（监控活动）和 8.9（配置管理）的精神：观察、记录、审慎更改。"),
            };
            map["pingerTab"] = new[] {
                S("About Network: the map", "Giới thiệu Mạng: bản đồ", "关于网络：全景图",
@"Network has three sub-tabs. Toolbox holds DNS (choose DNS servers), Pinger, and Tools (Overview, Traceroute, DNS Lookup, Port Checker, Quick Fix, Public IP, Speed Test, Wake-on-LAN, Scan History). Monitor shows live state: Adapters, Connections, Ports, Processes, ARP, DNS cache, Wi-Fi, and LAN Scan. Hosts edits the local hosts file.

A good troubleshooting order is: 1) Adapters - do I have a valid address and gateway? 2) Ping the gateway, then a public IP, then a name. That separates local link, internet routing, and DNS. 3) Traceroute or Port Checker for where it stops. 4) Quick Fix from least to most invasive. Change one thing at a time and retest, or you will not know what fixed it.",
@"Mạng có ba sub-tab. Hộp công cụ gồm DNS (chọn máy chủ DNS), Pinger, và Công cụ (Tổng quan, Traceroute, Tra cứu DNS, Kiểm tra cổng, Sửa nhanh, IP công cộng, Kiểm tra tốc độ, Wake-on-LAN, Lịch sử quét). Giám sát hiện trạng thái trực tiếp: Adapter, Kết nối, Cổng, Tiến trình, ARP, cache DNS, Wi-Fi và Quét LAN. Hosts sửa file hosts cục bộ.

Thứ tự xử lý sự cố tốt là: 1) Adapter - tôi có địa chỉ và gateway hợp lệ không? 2) Ping gateway, rồi một IP công cộng, rồi một tên miền. Cách này tách liên kết cục bộ, định tuyến internet và DNS. 3) Traceroute hoặc Kiểm tra cổng để xem nó dừng ở đâu. 4) Sửa nhanh từ nhẹ tới nặng. Mỗi lần đổi một thứ rồi test lại, nếu không bạn sẽ không biết cái gì đã sửa được.",
@"网络有三个子标签。工具箱包含 DNS（选择 DNS 服务器）、Pinger 和工具（总览、路由追踪、DNS 查询、端口检查、快速修复、公网 IP、测速、网络唤醒、扫描历史）。监控显示实时状态：适配器、连接、端口、进程、ARP、DNS 缓存、Wi-Fi 和局域网扫描。Hosts 编辑本地 hosts 文件。

好的排障顺序是：1）适配器——我有有效的地址和网关吗？2）先 ping 网关，再 ping 公网 IP，最后 ping 域名。这样可区分本地链路、互联网路由和 DNS。3）用路由追踪或端口检查看停在哪里。4）快速修复从轻到重。一次只改一件事并复测，否则你不知道是什么修好的。"),
                S("IP addresses, subnet/CIDR, gateway, DHCP, NAT", "Địa chỉ IP, subnet/CIDR, gateway, DHCP, NAT", "IP 地址、子网/CIDR、网关、DHCP、NAT",
@"An IPv4 address such as 192.168.1.50 identifies a device on a network; the subnet mask or CIDR suffix says which part is the network. /24 (255.255.255.0) means the first 24 bits are the network, leaving 254 usable host addresses. Devices in the same subnet talk directly; anything else goes to the default gateway, normally your router, which forwards it onward. No gateway, or a gateway outside your subnet, means no internet even with a perfect cable.

DHCP (RFC 2131) is how most PCs get address, mask, gateway and DNS automatically: Discover, Offer, Request, Acknowledge - the DORA exchange. An address starting 169.254.x.x is link-local self-assignment: DHCP failed, so the PC invented an address that cannot reach the router. That is a diagnosis, not a valid setup.

NAT on the router lets many private 192.168/10/172.16 addresses share one public address by rewriting ports. It is why your PC address and your Public IP differ, why inbound connections need port forwarding, and why two PCs can both use the same private range at home. IPv6 addresses are 128-bit and normally globally routable without NAT; a PC usually has both IPv4 and IPv6 at once.",
@"Địa chỉ IPv4 như 192.168.1.50 nhận diện thiết bị trên mạng; subnet mask hoặc hậu tố CIDR cho biết phần nào là mạng. /24 (255.255.255.0) nghĩa là 24 bit đầu là mạng, còn 254 địa chỉ host dùng được. Thiết bị cùng subnet nói trực tiếp; còn lại đi tới default gateway, thường là router, để chuyển tiếp. Không có gateway, hoặc gateway ngoài subnet, nghĩa là không có internet dù cáp hoàn hảo.

DHCP (RFC 2131) là cách hầu hết PC nhận địa chỉ, mask, gateway và DNS tự động: Discover, Offer, Request, Acknowledge - chuỗi DORA. Địa chỉ bắt đầu 169.254.x.x là tự gán link-local: DHCP thất bại nên PC tự bịa địa chỉ không tới được router. Đó là một chẩn đoán, không phải cấu hình hợp lệ.

NAT trên router cho nhiều địa chỉ riêng 192.168/10/172.16 dùng chung một địa chỉ công cộng bằng cách viết lại cổng. Đó là lý do địa chỉ PC và IP công cộng khác nhau, vì sao kết nối vào cần port forwarding, và vì sao hai PC ở nhà cùng dùng một dải riêng được. Địa chỉ IPv6 dài 128 bit và thường định tuyến toàn cầu không cần NAT; PC thường có cả IPv4 và IPv6 cùng lúc.",
@"IPv4 地址如 192.168.1.50 标识网络中的设备；子网掩码或 CIDR 后缀说明哪部分是网络。/24（255.255.255.0）表示前 24 位是网络，留下 254 个可用主机地址。同一子网的设备直接通信；其他流量交给默认网关（通常是路由器）转发。没有网关，或网关不在你的子网内，即使线缆完好也没有互联网。

DHCP（RFC 2131）是大多数 PC 自动获得地址、掩码、网关和 DNS 的方式：Discover、Offer、Request、Acknowledge，即 DORA 交换。以 169.254.x.x 开头的地址是链路本地自分配：DHCP 失败，PC 自行编了一个到不了路由器的地址。这是诊断线索，不是有效配置。

路由器上的 NAT 通过改写端口，让许多 192.168/10/172.16 私有地址共享一个公网地址。这就是 PC 地址与公网 IP 不同的原因、入站连接需要端口转发的原因，也是家里两台 PC 可用同一私有网段的原因。IPv6 地址为 128 位，通常可全球路由且无需 NAT；PC 通常同时有 IPv4 和 IPv6。"),
                S("Toolbox Overview and DNS server switcher", "Tổng quan Hộp công cụ và bộ đổi máy chủ DNS", "工具箱总览与 DNS 服务器切换",
@"Tools > Overview refreshes a plain summary of adapters, IP address, gateway and DNS servers - the first facts support will ask for. Buttons jump to LAN Scanner, Wi-Fi Analyzer and Connections in Monitor.

The DNS page chooses, per adapter, automatic DNS from DHCP or a provider/custom preferred and alternate server for IPv4 and IPv6. Preferred is asked first; alternate is fallback. Changing DNS can fix slow or wrong resolution, add filtering, or break internal company names that only the company DNS knows. On a managed work PC, do not change DNS without IT approval: intranet, VPN split-DNS and security filtering often depend on it. Note the old values before changing, and flush the DNS cache afterwards so old answers do not linger.",
@"Công cụ > Tổng quan làm mới bản tóm tắt dễ hiểu về adapter, địa chỉ IP, gateway và máy chủ DNS - những thông tin đầu tiên bộ phận hỗ trợ sẽ hỏi. Các nút nhảy tới Quét LAN, Phân tích Wi-Fi và Kết nối trong Giám sát.

Trang DNS chọn, theo từng adapter, DNS tự động từ DHCP hoặc nhà cung cấp/tùy chỉnh máy chủ ưu tiên và dự phòng cho IPv4 và IPv6. Ưu tiên được hỏi trước; dự phòng là phương án thay thế. Đổi DNS có thể sửa phân giải chậm/sai, thêm lọc, hoặc làm hỏng tên nội bộ công ty mà chỉ DNS công ty biết. Trên PC công việc được quản lý, đừng đổi DNS khi chưa được IT duyệt: intranet, split-DNS của VPN và lọc bảo mật thường phụ thuộc vào nó. Ghi lại giá trị cũ trước khi đổi, và xóa cache DNS sau đó để đáp án cũ không còn sót.",
@"工具 > 总览刷新适配器、IP 地址、网关和 DNS 服务器的简明摘要——这是支持人员最先要问的信息。按钮可跳转到监控中的局域网扫描、Wi-Fi 分析和连接。

DNS 页面按适配器选择：DHCP 自动 DNS，或提供商/自定义的 IPv4 与 IPv6 首选和备用服务器。首选先被查询，备用是后备。更换 DNS 可修复解析慢或错误、增加过滤，也可能破坏只有公司 DNS 才知道的内部名称。在受管理的办公 PC 上，未经 IT 批准不要改 DNS：内网、VPN 分流 DNS 和安全过滤常依赖它。更改前记下旧值，更改后刷新 DNS 缓存，以免旧答案残留。"),
                S("DNS theory: records, cache, DoH", "Lý thuyết DNS: bản ghi, cache, DoH", "DNS 理论：记录、缓存、DoH",
@"DNS (RFC 1034 and RFC 1035) is the distributed phone book that turns names into addresses and other data. Your PC asks a recursive resolver (usually router or ISP); it walks root, top-level domain and authoritative servers, then caches the answer for its TTL (time to live, in seconds). Caching makes browsing fast but means a changed record can look stale until TTL expires or you flush the cache.

Record types you will meet here:
• A = IPv4 address. AAAA = IPv6 address.
• CNAME = alias to another name, which is then resolved.
• MX = mail servers for the domain, with priority.
• TXT = text, used for SPF/DKIM mail authentication and site verification.
• NS = authoritative name servers for the domain.
• PTR = reverse lookup, address to name; often absent on home networks.

Classic DNS is plaintext UDP/TCP port 53, visible to the network. DNS over HTTPS (DoH, RFC 8484) and DNS over TLS (DoT) encrypt the query to the resolver; they hide the question from the local network but the resolver still sees it, and enterprise filtering may require approved resolvers. Encrypted DNS fixes privacy on the wire, not a wrong record.",
@"DNS (RFC 1034 và RFC 1035) là danh bạ phân tán biến tên thành địa chỉ và dữ liệu khác. PC của bạn hỏi một recursive resolver (thường là router hoặc ISP); nó đi qua root, tên miền cấp cao nhất và máy chủ authoritative, rồi cache đáp án theo TTL (thời gian sống, tính bằng giây). Cache làm duyệt web nhanh nhưng bản ghi đã đổi có thể trông cũ cho tới khi TTL hết hoặc bạn xóa cache.

Các loại bản ghi bạn sẽ gặp ở đây:
• A = địa chỉ IPv4. AAAA = địa chỉ IPv6.
• CNAME = bí danh trỏ tới tên khác, rồi tên đó được phân giải.
• MX = máy chủ thư của tên miền, kèm độ ưu tiên.
• TXT = văn bản, dùng cho xác thực thư SPF/DKIM và xác minh trang web.
• NS = máy chủ tên authoritative của tên miền.
• PTR = tra ngược, địa chỉ thành tên; thường không có trên mạng nhà.

DNS cổ điển là UDP/TCP cổng 53 dạng rõ, mạng nhìn thấy được. DNS over HTTPS (DoH, RFC 8484) và DNS over TLS (DoT) mã hóa truy vấn tới resolver; chúng giấu câu hỏi khỏi mạng cục bộ nhưng resolver vẫn thấy, và lọc doanh nghiệp có thể yêu cầu resolver được duyệt. DNS mã hóa sửa quyền riêng tư trên đường truyền, không sửa bản ghi sai.",
@"DNS（RFC 1034 和 RFC 1035）是分布式电话簿，把名称变成地址和其他数据。你的 PC 向递归解析器（通常是路由器或 ISP）提问；它依次查询根、顶级域和权威服务器，然后按 TTL（生存时间，秒）缓存答案。缓存让浏览更快，但记录变更后可能看起来过期，直到 TTL 到期或你刷新缓存。

你会在这里遇到的记录类型：
• A = IPv4 地址。AAAA = IPv6 地址。
• CNAME = 指向另一个名称的别名，再解析那个名称。
• MX = 域名的邮件服务器，带优先级。
• TXT = 文本，用于 SPF/DKIM 邮件认证和站点验证。
• NS = 域名的权威名称服务器。
• PTR = 反向查询，地址到名称；家庭网络常没有。

经典 DNS 是明文 UDP/TCP 53 端口，网络可见。DNS over HTTPS（DoH，RFC 8484）和 DNS over TLS（DoT）加密到解析器的查询；它们对本地网络隐藏问题，但解析器仍能看到，企业过滤可能要求使用批准的解析器。加密 DNS 解决传输隐私，不解决记录错误。"),
                S("Pinger: ICMP, TTL, latency vs bandwidth", "Pinger: ICMP, TTL, độ trễ và băng thông", "Pinger：ICMP、TTL、延迟与带宽",
@"Ping sends ICMP Echo Requests (ICMP is defined in RFC 792) and times the Echo Replies. Enter an IP or domain, choose how many pings, and read each reply plus Min / Average / Max and packet loss. Copy buttons copy what you typed or the resolved IP.

How to read it:
• Latency (ms) is round-trip time. Under ~5 ms on LAN, tens of ms to a nearby internet server, and 100+ ms across continents can all be normal. Jitter, the variation between replies, hurts calls and games more than a steady higher latency.
• Packet loss above 0 percent sustained is a real fault: Wi-Fi interference, congestion, or a failing link. One lost packet is noise.
• TTL in the reply is the remaining hop limit the reply started with minus hops travelled; it hints at the remote OS family and path length, it is not a quality score.
• No reply does not prove the host is down. Many servers and firewalls drop ICMP while the actual service works. Ping tests reachability of ICMP, not of the website or app.
• Latency is not bandwidth. A satellite link can move many megabits per second (bandwidth) with 600 ms delay (latency): a wide but long road. Speed Test measures throughput; Ping measures delay.",
@"Ping gửi ICMP Echo Request (ICMP được định nghĩa trong RFC 792) và đo thời gian Echo Reply. Nhập IP hoặc tên miền, chọn số lần ping, và đọc từng phản hồi cùng Min / Trung bình / Max và mất gói. Nút sao chép sao chép thứ bạn gõ hoặc IP đã phân giải.

Cách đọc:
• Độ trễ (ms) là thời gian khứ hồi. Dưới ~5 ms trong LAN, vài chục ms tới máy chủ internet gần, và 100+ ms xuyên lục địa đều có thể bình thường. Jitter, sự dao động giữa các phản hồi, hại cuộc gọi và game hơn độ trễ cao nhưng ổn định.
• Mất gói trên 0 phần trăm kéo dài là lỗi thật: nhiễu Wi-Fi, tắc nghẽn, hoặc liên kết hỏng. Một gói mất là nhiễu.
• TTL trong phản hồi là giới hạn hop còn lại trừ số hop đã đi; nó gợi ý họ hệ điều hành phía xa và độ dài đường đi, không phải điểm chất lượng.
• Không có phản hồi không chứng minh host đã sập. Nhiều máy chủ và tường lửa chặn ICMP trong khi dịch vụ thật vẫn chạy. Ping kiểm tra khả năng tới được của ICMP, không phải của trang web hay ứng dụng.
• Độ trễ không phải băng thông. Liên kết vệ tinh có thể chuyển nhiều megabit mỗi giây (băng thông) với độ trễ 600 ms: đường rộng nhưng dài. Kiểm tra tốc độ đo thông lượng; Ping đo độ trễ.",
@"Ping 发送 ICMP Echo 请求（ICMP 定义于 RFC 792）并计时 Echo 回复。输入 IP 或域名，选择 ping 次数，读取每个回复以及最小/平均/最大和丢包率。复制按钮可复制你输入的内容或解析出的 IP。

如何解读：
• 延迟（ms）是往返时间。局域网内低于约 5 ms、到附近互联网服务器几十 ms、跨洲 100+ ms 都可能正常。抖动即回复间的变化，比稳定但较高的延迟更伤害通话和游戏。
• 持续高于 0% 的丢包是真故障：Wi-Fi 干扰、拥塞或链路损坏。丢一个包只是噪声。
• 回复中的 TTL 是起始跳数限制减去已走跳数；它提示远端操作系统家族和路径长度，不是质量分数。
• 无回复不证明主机宕机。许多服务器和防火墙丢弃 ICMP，而实际服务正常。Ping 测的是 ICMP 可达性，不是网站或应用。
• 延迟不是带宽。卫星链路可以每秒传很多兆比特（带宽）却有 600 ms 延迟：路很宽但很长。测速测吞吐量；Ping 测延迟。"),
                S("Traceroute", "Traceroute (truy vết tuyến)", "路由追踪",
@"Traceroute reveals the path: it sends probes with increasing TTL (1, 2, 3...). Each router that lets a probe expire replies with ICMP Time Exceeded, identifying that hop and its delay, until the target answers.

Read it as a story: hops inside your home/office are first, then ISP, then backbone, then destination network. Rising delay at one hop that stays high afterwards points to congestion or distance from there on. A single slow hop with fast hops after it is usually that router deprioritising ICMP replies, not real delay. Stars (*) mean no reply from that hop - common and often harmless if later hops answer. If every hop after a point is stars and the target never answers, traffic is being dropped or filtered around there; compare with Ping and Port Checker before concluding.",
@"Traceroute hé lộ đường đi: nó gửi đầu dò với TTL tăng dần (1, 2, 3...). Mỗi router để đầu dò hết hạn sẽ trả ICMP Time Exceeded, nhận diện hop đó và độ trễ của nó, cho tới khi đích trả lời.

Đọc như một câu chuyện: hop trong nhà/văn phòng trước, rồi ISP, rồi trục chính, rồi mạng đích. Độ trễ tăng ở một hop và giữ cao về sau chỉ tắc nghẽn hoặc khoảng cách từ đó trở đi. Một hop chậm đơn lẻ với hop sau nhanh thường là router đó hạ ưu tiên trả lời ICMP, không phải trễ thật. Dấu sao (*) nghĩa là hop đó không trả lời - phổ biến và thường vô hại nếu hop sau trả lời. Nếu mọi hop sau một điểm đều là sao và đích không bao giờ trả lời, lưu lượng đang bị rớt hoặc lọc quanh đó; so với Ping và Kiểm tra cổng trước khi kết luận.",
@"路由追踪揭示路径：它发送 TTL 递增（1、2、3……）的探针。每个让探针过期的路由器回复 ICMP 超时，标识该跳及其延迟，直到目标应答。

把它当故事读：先是家里/办公室内的跳，然后 ISP、骨干网、目标网络。某一跳延迟升高且之后保持高位，指向从那里起的拥塞或距离。单个慢跳而后续跳很快，通常是该路由器降低 ICMP 回复优先级，不是真延迟。星号 (*) 表示该跳无回复——很常见，若后续跳有回复通常无害。若某点之后全是星号且目标从不应答，流量在那里附近被丢弃或过滤；下结论前与 Ping 和端口检查对比。"),
                S("DNS Lookup and DNS cache (Monitor)", "Tra cứu DNS và cache DNS (Giám sát)", "DNS 查询与 DNS 缓存（监控）",
@"DNS Lookup asks DNS directly for one record type - A, AAAA, CNAME, MX, TXT or NS - and shows the raw answer. Use it when a site or mail fails: no A/AAAA means the name does not resolve to an address; a wrong address means record or cache trouble; missing MX explains mail delivery failure while the website works.

Monitor > DNS shows what Windows has cached: record name, type, TTL remaining and target/data. If a site moved and you still get the old address, compare Lookup (fresh answer) with cache (remembered answer). Flush DNS Cache forgets remembered answers so the next lookup asks again. Flushing is safe; the only cost is the first lookup afterwards is slightly slower. Note the hosts file and browser secure-DNS can override what you see here, so a correct cache does not guarantee the browser used it.",
@"Tra cứu DNS hỏi trực tiếp DNS một loại bản ghi - A, AAAA, CNAME, MX, TXT hoặc NS - và hiện đáp án thô. Dùng khi trang web hoặc thư hỏng: không có A/AAAA nghĩa là tên không phân giải thành địa chỉ; địa chỉ sai nghĩa là rắc rối bản ghi hoặc cache; thiếu MX giải thích thư không gửi được trong khi web vẫn chạy.

Giám sát > DNS hiện những gì Windows đã cache: tên bản ghi, loại, TTL còn lại và đích/dữ liệu. Nếu trang đã chuyển mà bạn vẫn nhận địa chỉ cũ, so Tra cứu (đáp án mới) với cache (đáp án đã nhớ). Xóa cache DNS quên đáp án đã nhớ để lần tra sau hỏi lại. Xóa là an toàn; chi phí duy nhất là lần tra đầu tiên sau đó chậm hơn chút. Lưu ý file hosts và DNS bảo mật của trình duyệt có thể ghi đè thứ bạn thấy ở đây, nên cache đúng không đảm bảo trình duyệt đã dùng nó.",
@"DNS 查询直接向 DNS 询问一种记录类型——A、AAAA、CNAME、MX、TXT 或 NS——并显示原始答案。当网站或邮件出问题时用它：没有 A/AAAA 表示名称解析不到地址；地址错误表示记录或缓存问题；缺少 MX 可解释网站正常但邮件投递失败。

监控 > DNS 显示 Windows 已缓存的内容：记录名、类型、剩余 TTL 和目标/数据。如果站点已迁移而你仍得到旧地址，对比查询（新答案）与缓存（记住的答案）。刷新 DNS 缓存会忘记记住的答案，下次查询重新询问。刷新是安全的；唯一代价是之后第一次查询稍慢。注意 hosts 文件和浏览器安全 DNS 可能覆盖这里看到的结果，所以缓存正确不保证浏览器用了它。"),
                S("Ports, TCP/UDP, Port Checker", "Cổng, TCP/UDP, Kiểm tra cổng", "端口、TCP/UDP、端口检查",
@"An IP address finds the machine; a port (0-65535) finds the program on it, like an apartment number. TCP (RFC 9293) is connection-oriented: handshake, ordered reliable delivery, retransmission - web, mail, file sharing. UDP (RFC 768) is fire-and-forget datagrams: no handshake or retry, lower delay - DNS, DHCP, voice, games, which handle loss themselves.

Well-known ports: 53 DNS, 67/68 DHCP, 80 HTTP, 443 HTTPS, 22 SSH, 25/587 mail submission, 3389 Remote Desktop, 445 SMB file sharing. Ports below 1024 are system/well-known; high ephemeral ports are temporary client ends of connections.

Port Checker attempts a TCP connection to host:port. OPEN means something accepted - the service is reachable. Closed/refused means the host answered but nothing listens there. Timeout/no answer usually means a firewall silently drops it, the host is off, or routing fails; it cannot by itself tell which. It checks TCP only, so a working UDP service can still look closed. Only scan hosts you own or are authorised to test; port scanning others can violate policy or law.",
@"Địa chỉ IP tìm máy; cổng (0-65535) tìm chương trình trên máy, như số căn hộ. TCP (RFC 9293) hướng kết nối: bắt tay, giao có thứ tự đáng tin cậy, gửi lại - web, thư, chia sẻ file. UDP (RFC 768) là datagram gửi-rồi-quên: không bắt tay hay thử lại, độ trễ thấp - DNS, DHCP, thoại, game, những thứ tự xử lý mất gói.

Cổng quen thuộc: 53 DNS, 67/68 DHCP, 80 HTTP, 443 HTTPS, 22 SSH, 25/587 gửi thư, 3389 Remote Desktop, 445 chia sẻ file SMB. Cổng dưới 1024 là hệ thống/quen thuộc; cổng ephemeral cao là đầu tạm phía client của kết nối.

Kiểm tra cổng thử kết nối TCP tới host:port. OPEN nghĩa là có thứ chấp nhận - dịch vụ tới được. Đóng/bị từ chối nghĩa là host trả lời nhưng không gì lắng nghe ở đó. Hết thời gian/không trả lời thường nghĩa là tường lửa âm thầm rớt, host tắt, hoặc định tuyến hỏng; riêng nó không phân biệt được. Nó chỉ kiểm tra TCP, nên dịch vụ UDP đang chạy vẫn có thể trông đóng. Chỉ quét host bạn sở hữu hoặc được phép test; quét cổng người khác có thể vi phạm chính sách hoặc luật.",
@"IP 地址找到机器；端口（0-65535）找到机器上的程序，像门牌号。TCP（RFC 9293）面向连接：握手、有序可靠交付、重传——网页、邮件、文件共享。UDP（RFC 768）是发后不管的数据报：无握手无重试、延迟低——DNS、DHCP、语音、游戏，它们自己处理丢失。

常用端口：53 DNS、67/68 DHCP、80 HTTP、443 HTTPS、22 SSH、25/587 邮件提交、3389 远程桌面、445 SMB 文件共享。1024 以下为系统/知名端口；高位临时端口是连接的客户端临时端。

端口检查尝试 TCP 连接到 host:port。OPEN 表示有东西接受——服务可达。关闭/拒绝表示主机应答但那里没有监听。超时/无应答通常表示防火墙静默丢弃、主机关闭或路由失败；它本身无法区分。它只查 TCP，所以正常工作的 UDP 服务也可能看起来关闭。只扫描你拥有或获授权测试的主机；扫描他人端口可能违反政策或法律。"),
                S("Quick Fix: flush, renew, Winsock, TCP/IP reset", "Sửa nhanh: xóa cache, gia hạn, reset Winsock, TCP/IP", "快速修复：刷新、续租、Winsock、TCP/IP 重置",
@"Quick Fix is ordered least to most invasive. Stop as soon as the problem clears and retest between steps:
• Flush DNS cache - forgets remembered name answers. Safe, no disconnect. First choice for one site wrong while others work.
• Renew IP address - releases the DHCP lease and asks again (DORA). Network drops for seconds; calls and downloads disconnect. Use for 169.254.x.x or after moving networks.
• Reset Winsock - rebuilds the Windows socket catalog that programs use to reach the network. Use when Wi-Fi looks connected but programs cannot connect, often after malware or broken VPN/antivirus filters. Restart required; some VPN/antivirus network filters may need reinstalling.
• Reset TCP/IP - returns the TCP/IP stack to defaults. Last resort. Static IP/DNS settings are lost and a restart is required, so record your settings first and expect to rejoin or reconfigure.

None of these fix a dead router, wrong Wi-Fi password, ISP outage, or a server that is down. If pinging the gateway fails, fix the local link before resetting stacks.",
@"Sửa nhanh xếp từ nhẹ tới nặng. Dừng ngay khi vấn đề hết và test lại giữa các bước:
• Xóa cache DNS - quên đáp án tên đã nhớ. An toàn, không ngắt kết nối. Lựa chọn đầu cho một trang sai trong khi trang khác chạy.
• Gia hạn địa chỉ IP - thả thuê DHCP và hỏi lại (DORA). Mạng rớt vài giây; cuộc gọi và tải xuống ngắt. Dùng cho 169.254.x.x hoặc sau khi chuyển mạng.
• Reset Winsock - dựng lại danh mục socket Windows mà chương trình dùng để ra mạng. Dùng khi Wi-Fi trông đã kết nối nhưng chương trình không kết nối được, thường sau mã độc hoặc bộ lọc VPN/antivirus hỏng. Cần khởi động lại; vài bộ lọc mạng VPN/antivirus có thể cần cài lại.
• Reset TCP/IP - đưa ngăn xếp TCP/IP về mặc định. Phương án cuối. Cài đặt IP/DNS tĩnh bị mất và cần khởi động lại, nên ghi lại cài đặt trước và chuẩn bị kết nối/cấu hình lại.

Không bước nào sửa được router chết, sai mật khẩu Wi-Fi, ISP mất mạng, hay máy chủ sập. Nếu ping gateway thất bại, sửa liên kết cục bộ trước khi reset ngăn xếp.",
@"快速修复按从轻到重排列。问题一消失就停，步骤之间复测：
• 刷新 DNS 缓存——忘记记住的名称答案。安全，不掉线。只有一个站点错误而其他正常时的首选。
• 续租 IP 地址——释放 DHCP 租约并重新请求（DORA）。网络中断几秒；通话和下载会断。用于 169.254.x.x 或换网络之后。
• 重置 Winsock——重建程序访问网络所用的 Windows 套接字目录。当 Wi-Fi 看似已连接但程序连不上时使用，常见于恶意软件或 VPN/杀毒过滤损坏之后。需要重启；某些 VPN/杀毒网络过滤可能需要重装。
• 重置 TCP/IP——把 TCP/IP 协议栈恢复默认。最后手段。静态 IP/DNS 设置会丢失且需要重启，所以先记录设置，并准备重新加入或重新配置。

这些都修不了路由器损坏、Wi-Fi 密码错误、ISP 故障或服务器宕机。如果 ping 网关失败，先修本地链路再重置协议栈。"),
                S("Public IP and Speed Test", "IP công cộng và Kiểm tra tốc độ", "公网 IP 与测速",
@"Public IP asks an external service (ipify over HTTPS, Cloudflare trace as fallback) what address your connection appears from. Nothing is sent until you click; the service necessarily sees your public IP to answer. Use it when support asks for your WAN address or to confirm a VPN is really carrying traffic - compare with VPN off and on. If the address is in carrier-grade NAT space, inbound port forwarding at home may never work without ISP help.

Speed Test measures practical throughput using a test-file URL you supply and trust, because public speed endpoints require authorisation this app does not have. It pings the host, downloads up to the chosen size (5/10/25 MB), and uploads random data only if you give an upload URL; otherwise upload is reported not measured, never guessed. It uses real data - avoid metered/mobile links - and single-connection results include setup time, so treat them as a practical estimate. Test wired before blaming the ISP for Wi-Fi limits.",
@"IP công cộng hỏi một dịch vụ bên ngoài (ipify qua HTTPS, Cloudflare trace dự phòng) kết nối của bạn xuất hiện từ địa chỉ nào. Không gì được gửi cho tới khi bạn bấm; dịch vụ tất yếu thấy IP công cộng của bạn để trả lời. Dùng khi hỗ trợ hỏi địa chỉ WAN hoặc để xác nhận VPN thật sự mang lưu lượng - so sánh tắt và bật VPN. Nếu địa chỉ nằm trong không gian carrier-grade NAT, port forwarding vào nhà có thể không bao giờ chạy nếu ISP không giúp.

Kiểm tra tốc độ đo thông lượng thực tế bằng URL file test bạn cung cấp và tin cậy, vì endpoint tốc độ công cộng yêu cầu ủy quyền ứng dụng này không có. Nó ping host, tải xuống tới kích thước chọn (5/10/25 MB), và chỉ tải lên dữ liệu ngẫu nhiên nếu bạn cho URL tải lên; nếu không, tải lên được báo chưa đo, không bao giờ đoán. Nó dùng dữ liệu thật - tránh liên kết tính cước/di động - và kết quả một kết nối gồm thời gian thiết lập, nên coi là ước lượng thực tế. Test bằng dây trước khi trách ISP vì giới hạn Wi-Fi.",
@"公网 IP 向外部服务（通过 HTTPS 的 ipify，Cloudflare trace 为后备）询问你的连接看起来来自哪个地址。你点击前什么都不发送；服务必然看到你的公网 IP 才能回答。当支持人员问 WAN 地址，或确认 VPN 是否真的在承载流量时使用——对比 VPN 关与开。如果地址在运营商级 NAT 空间内，没有 ISP 帮助，家庭入站端口转发可能永远无法工作。

测速使用你提供并信任的测试文件 URL 测量实际吞吐量，因为公共测速端点需要本应用没有的授权。它 ping 主机，下载至所选大小（5/10/25 MB），仅当你提供上传 URL 时才上传随机数据；否则上传报告为未测量，绝不猜测。它使用真实数据——避开计费/移动连接——且单连接结果包含建立时间，应视为实际估计。责怪 ISP 前先用有线测试，排除 Wi-Fi 限制。"),
                S("Wake-on-LAN and Scan History", "Wake-on-LAN và Lịch sử quét", "网络唤醒与扫描历史",
@"Wake-on-LAN sends a magic packet - a broadcast frame containing the target MAC address repeated - to wake a sleeping or powered-off PC whose network adapter stays listening. Enter MAC, broadcast address (usually your subnet broadcast, e.g. 192.168.1.255) and port (normally UDP 9), or save devices by name for reuse.

Configuration steps: 1) On the target PC, enable Wake on LAN / Power On by PCI-E in BIOS/UEFI. 2) In Windows Device Manager, open the wired adapter Properties: Power Management - allow this device to wake the computer and only allow a magic packet; Advanced - Wake on Magic Packet = Enabled. 3) Turn off Fast Startup if wake from shutdown fails. 4) Note the wired adapter MAC address (ipconfig /all) and keep standby power connected. 5) From this app on the same LAN, enter that MAC, the subnet broadcast address and UDP port 9, send, then ping to confirm.

Requirements and limits: WoL must be enabled in BIOS/UEFI and in the adapter driver, the PC usually needs wired Ethernet and standby power, and broadcast normally does not cross routers, so waking over the internet needs VPN or router support. Sending the packet proves nothing; confirm by pinging afterwards. A MAC address is a hardware identifier, not a secret, but saved device lists still reveal your network layout - export with care.

Scan History stores past LAN scans (time, subnet, hosts found, address, hostname, vendor, latency) for comparison and CSV export. Clear history deletes those records; it does not affect the network.",
@"Wake-on-LAN gửi magic packet - khung broadcast chứa địa chỉ MAC đích lặp lại - để đánh thức PC đang ngủ hoặc tắt mà adapter mạng vẫn lắng nghe. Nhập MAC, địa chỉ broadcast (thường là broadcast subnet của bạn, ví dụ 192.168.1.255) và cổng (thường UDP 9), hoặc lưu thiết bị theo tên để dùng lại.

Các bước cấu hình: 1) Trên PC đích, bật Wake on LAN / Power On by PCI-E trong BIOS/UEFI. 2) Trong Device Manager của Windows, mở Properties của adapter có dây: Power Management - cho phép thiết bị này đánh thức máy và chỉ cho phép magic packet; Advanced - Wake on Magic Packet = Enabled. 3) Tắt Fast Startup nếu đánh thức từ tắt máy không chạy. 4) Ghi địa chỉ MAC của adapter có dây (ipconfig /all) và giữ nguồn chờ. 5) Từ ứng dụng này trong cùng LAN, nhập MAC đó, địa chỉ broadcast của subnet và cổng UDP 9, gửi, rồi ping để xác nhận.

Yêu cầu và giới hạn: WoL phải bật trong BIOS/UEFI và driver adapter, PC thường cần Ethernet có dây và nguồn chờ, và broadcast thường không qua router, nên đánh thức qua internet cần VPN hoặc router hỗ trợ. Gửi gói không chứng minh gì; xác nhận bằng ping sau đó. Địa chỉ MAC là định danh phần cứng, không phải bí mật, nhưng danh sách thiết bị đã lưu vẫn lộ bố cục mạng của bạn - xuất cẩn thận.

Lịch sử quét lưu các lần quét LAN trước (thời gian, subnet, host tìm thấy, địa chỉ, hostname, hãng, độ trễ) để so sánh và xuất CSV. Xóa lịch sử xóa các bản ghi đó; nó không ảnh hưởng mạng.",
@"网络唤醒发送魔术包——包含目标 MAC 地址重复内容的广播帧——唤醒睡眠或关机但网卡仍在监听的 PC。输入 MAC、广播地址（通常是子网广播，如 192.168.1.255）和端口（通常 UDP 9），或按名称保存设备以便复用。

配置步骤：1) 在目标 PC 的 BIOS/UEFI 中启用 Wake on LAN / Power On by PCI-E。2) 在 Windows 设备管理器中打开有线网卡属性：电源管理 - 允许此设备唤醒计算机且只允许魔术包；高级 - Wake on Magic Packet = 已启用。3) 若关机唤醒失败，关闭快速启动。4) 记录有线网卡 MAC 地址（ipconfig /all）并保持待机电源。5) 在同一局域网的本应用中输入该 MAC、子网广播地址和 UDP 9 端口，发送后 ping 确认。

要求与限制：WoL 必须在 BIOS/UEFI 和网卡驱动中启用，PC 通常需要有线以太网和待机电源，广播通常不跨路由器，所以经互联网唤醒需要 VPN 或路由器支持。发送包本身证明不了什么；之后 ping 确认。MAC 地址是硬件标识不是秘密，但保存的设备列表仍会暴露你的网络布局——导出时小心。

扫描历史保存过去的局域网扫描（时间、子网、发现主机、地址、主机名、厂商、延迟）以便对比和导出 CSV。清除历史删除这些记录；不影响网络。"),
                S("Monitor: Adapters and throughput", "Giám sát: Adapter và thông lượng", "监控：适配器与吞吐量",
@"Adapters lists every network interface: status, IPv4/IPv6 addresses, gateway, live down/up rates, total received/transmitted, link speed and MAC, with a throughput chart. Live Auto-Refresh (2s) and the filter apply across Monitor; turn auto-refresh off when reading carefully or on a weak machine.

Read it for: the active adapter actually carrying traffic (rates moving), a valid address plus gateway, link speed matching expectations (100 Mbps on a gigabit switch suggests cable or negotiation trouble), and virtual adapters from VPN/VM software which are normal. Down/up rates are throughput now, not the plan speed you bought; totals are counters since the adapter started, useful for spotting unexpected large transfers. A disconnected adapter with no address is not a fault if another adapter is active.",
@"Adapter liệt kê mọi giao diện mạng: trạng thái, địa chỉ IPv4/IPv6, gateway, tốc độ xuống/lên trực tiếp, tổng đã nhận/gửi, tốc độ liên kết và MAC, kèm biểu đồ thông lượng. Tự làm mới trực tiếp (2 giây) và bộ lọc áp dụng khắp Giám sát; tắt tự làm mới khi đọc kỹ hoặc trên máy yếu.

Đọc để tìm: adapter đang thật sự mang lưu lượng (tốc độ đang chạy), địa chỉ và gateway hợp lệ, tốc độ liên kết khớp kỳ vọng (100 Mbps trên switch gigabit gợi ý rắc rối cáp hoặc đàm phán), và adapter ảo từ phần mềm VPN/VM là bình thường. Tốc độ xuống/lên là thông lượng hiện tại, không phải tốc độ gói bạn mua; tổng là bộ đếm từ khi adapter khởi động, hữu ích để phát hiện truyền lớn bất thường. Adapter ngắt kết nối không địa chỉ không phải lỗi nếu adapter khác đang hoạt động.",
@"适配器列出每个网络接口：状态、IPv4/IPv6 地址、网关、实时下行/上行速率、总接收/发送、链路速度和 MAC，并带吞吐图表。实时自动刷新（2 秒）和过滤器适用于整个监控；仔细阅读或机器较弱时关掉自动刷新。

看这些：真正承载流量的活动适配器（速率在动）、有效地址加网关、链路速度是否符合预期（千兆交换机上只有 100 Mbps 提示线缆或协商问题），以及 VPN/虚拟机软件的虚拟适配器是正常的。下行/上行速率是当前吞吐量，不是你购买的套餐速度；总量是适配器启动以来的计数器，可发现意外的大传输。若另一个适配器活动，某个断开且无地址的适配器不是故障。"),
                S("Monitor: Connections, Ports, Processes", "Giám sát: Kết nối, Cổng, Tiến trình", "监控：连接、端口、进程",
@"These three tabs are one fact viewed three ways: which programs hold which sockets.
• Connections: protocol, local endpoint, remote endpoint, state, PID and process name.
• Ports: listening endpoints - port, protocol, bind address, state, PID, process.
• Processes: per-program counts of established TCP, listening TCP, UDP endpoints, total sockets and RAM.

States that matter: LISTENING means waiting for inbound connections; ESTABLISHED is a live conversation; TIME_WAIT is a recently closed TCP connection being held briefly by design, and many of them after heavy browsing is normal; SYN_SENT stuck means trying and not being answered. Bind address 0.0.0.0 or :: listens on all interfaces (reachable from LAN), 127.0.0.1 only on this PC. An unknown process listening on all interfaces deserves investigation; a known app with many established connections to its own cloud usually does not. PID ties a socket to the exact process instance; process names can be imitated by malware, so check the path in Task Manager before trusting a familiar name.",
@"Ba tab này là một sự thật nhìn ba cách: chương trình nào giữ socket nào.
• Kết nối: giao thức, đầu cục bộ, đầu xa, trạng thái, PID và tên tiến trình.
• Cổng: đầu đang lắng nghe - cổng, giao thức, địa chỉ bind, trạng thái, PID, tiến trình.
• Tiến trình: số đếm theo chương trình của TCP đã thiết lập, TCP đang lắng nghe, đầu UDP, tổng socket và RAM.

Trạng thái quan trọng: LISTENING nghĩa là chờ kết nối vào; ESTABLISHED là cuộc trò chuyện đang sống; TIME_WAIT là kết nối TCP vừa đóng được giữ ngắn theo thiết kế, nhiều cái sau khi duyệt web nặng là bình thường; SYN_SENT kẹt nghĩa là đang thử mà không được trả lời. Địa chỉ bind 0.0.0.0 hoặc :: lắng nghe mọi giao diện (tới được từ LAN), 127.0.0.1 chỉ trên PC này. Tiến trình lạ lắng nghe mọi giao diện đáng điều tra; ứng dụng quen với nhiều kết nối đã thiết lập tới cloud của nó thường không. PID gắn socket với đúng thể hiện tiến trình; tên tiến trình có thể bị mã độc giả mạo, nên kiểm tra đường dẫn trong Task Manager trước khi tin tên quen.",
@"这三个标签是同一事实的三种看法：哪些程序持有哪些套接字。
• 连接：协议、本地端点、远程端点、状态、PID 和进程名。
• 端口：监听端点——端口、协议、绑定地址、状态、PID、进程。
• 进程：每个程序的已建立 TCP、监听 TCP、UDP 端点、总套接字和内存计数。

重要状态：LISTENING 表示等待入站连接；ESTABLISHED 是活跃会话；TIME_WAIT 是刚关闭的 TCP 连接按设计短暂保留，大量浏览后很多是正常的；SYN_SENT 卡住表示在尝试但无人应答。绑定地址 0.0.0.0 或 :: 监听所有接口（局域网可达），127.0.0.1 只在本机。未知进程监听所有接口值得调查；已知应用与自家云有许多已建立连接通常不用。PID 把套接字绑定到确切进程实例；进程名可被恶意软件仿冒，信任熟悉名字前先在任务管理器查路径。"),
                S("ARP: IP-to-MAC mapping and spoofing", "ARP: ánh xạ IP-thành-MAC và giả mạo", "ARP：IP 到 MAC 映射与欺骗",
@"On a local IPv4 network, frames are delivered to MAC addresses, so ARP (RFC 826) maps an IP address to the MAC that owns it: broadcast who-has, unicast reply, then cache. Monitor > ARP shows IPv4, MAC, vendor from the MAC OUI prefix, type and interface.

Use it to confirm the gateway MAC, find a device MAC for Wake-on-LAN or reservations, and spot conflicts: the same IP claiming two MACs alternately suggests duplicate IP or ARP spoofing, where an attacker answers ARP falsely to intercept traffic. ARP has no authentication by design, which is why managed switches use Dynamic ARP Inspection and why public Wi-Fi isolation matters. A missing entry usually just means no recent traffic to that host. IPv6 does not use ARP; it uses Neighbor Discovery (ICMPv6).",
@"Trên mạng IPv4 cục bộ, khung được giao tới địa chỉ MAC, nên ARP (RFC 826) ánh xạ địa chỉ IP tới MAC sở hữu nó: broadcast hỏi ai-có, trả lời unicast, rồi cache. Giám sát > ARP hiện IPv4, MAC, hãng từ tiền tố OUI của MAC, loại và giao diện.

Dùng để xác nhận MAC gateway, tìm MAC thiết bị cho Wake-on-LAN hoặc đặt chỗ, và phát hiện xung đột: cùng IP tuyên bố hai MAC luân phiên gợi ý trùng IP hoặc giả mạo ARP, nơi kẻ tấn công trả lời ARP sai để chặn lưu lượng. ARP theo thiết kế không xác thực, đó là lý do switch quản lý dùng Dynamic ARP Inspection và cách ly Wi-Fi công cộng quan trọng. Thiếu mục thường chỉ nghĩa là gần đây không có lưu lượng tới host đó. IPv6 không dùng ARP; nó dùng Neighbor Discovery (ICMPv6).",
@"在本地 IPv4 网络中，帧按 MAC 地址交付，所以 ARP（RFC 826）把 IP 地址映射到拥有它的 MAC：广播询问谁有、单播回复、然后缓存。监控 > ARP 显示 IPv4、MAC、由 MAC OUI 前缀得出的厂商、类型和接口。

用它确认网关 MAC、为网络唤醒或保留地址找设备 MAC，并发现冲突：同一 IP 交替宣称两个 MAC，提示 IP 重复或 ARP 欺骗，即攻击者虚假应答 ARP 以拦截流量。ARP 设计上无认证，这就是管理型交换机使用动态 ARP 检测、公共 Wi-Fi 隔离重要的原因。缺少条目通常只是最近没有到该主机的流量。IPv6 不用 ARP；它用邻居发现（ICMPv6）。"),
                S("Wi-Fi analyzer (IEEE 802.11)", "Phân tích Wi-Fi (IEEE 802.11)", "Wi-Fi 分析（IEEE 802.11）",
@"Wi-Fi scans nearby networks: SSID, signal, channel, radio type, authentication, primary BSSID and how many access points share the name. Wi-Fi is the IEEE 802.11 family; newer generations (Wi-Fi 5/6/6E/7) add speed and efficiency, but both ends and the environment decide real performance.

How to read it:
• Signal: about -30 to -50 dBm is excellent, -60s usable, -70s weak, -80s likely drops. It is logarithmic, so small dB changes matter.
• Channel overlap causes interference: in 2.4 GHz only channels 1, 6 and 11 are non-overlapping; 5/6 GHz offer more, wider channels but shorter range.
• Authentication: WPA2/WPA3 are expected; open or WEP networks are unsafe. Same SSID from many BSSIDs is normal roaming infrastructure; a sudden new BSSID with weak security can be an evil-twin.
• Slow Wi-Fi with strong signal often means congestion or a slow wired path behind the access point, not radio trouble. Compare wired speed before changing channels.",
@"Wi-Fi quét mạng lân cận: SSID, tín hiệu, kênh, loại radio, xác thực, BSSID chính và bao nhiêu điểm truy cập dùng chung tên. Wi-Fi là họ IEEE 802.11; thế hệ mới hơn (Wi-Fi 5/6/6E/7) thêm tốc độ và hiệu quả, nhưng cả hai đầu và môi trường quyết định hiệu năng thật.

Cách đọc:
• Tín hiệu: khoảng -30 tới -50 dBm là tuyệt vời, -60 mấy dùng được, -70 mấy yếu, -80 mấy dễ rớt. Nó là logarit, nên thay đổi dB nhỏ cũng quan trọng.
• Kênh chồng lấp gây nhiễu: ở 2.4 GHz chỉ kênh 1, 6 và 11 không chồng lấp; 5/6 GHz có nhiều kênh rộng hơn nhưng tầm ngắn hơn.
• Xác thực: WPA2/WPA3 là kỳ vọng; mạng mở hoặc WEP không an toàn. Cùng SSID từ nhiều BSSID là hạ tầng roaming bình thường; BSSID mới đột ngột với bảo mật yếu có thể là evil-twin.
• Wi-Fi chậm với tín hiệu mạnh thường nghĩa là tắc nghẽn hoặc đường dây chậm sau điểm truy cập, không phải rắc rối radio. So tốc độ có dây trước khi đổi kênh.",
@"Wi-Fi 扫描附近网络：SSID、信号、信道、无线电类型、认证、主 BSSID 以及多少接入点共用该名称。Wi-Fi 是 IEEE 802.11 家族；新一代（Wi-Fi 5/6/6E/7）增加速度和效率，但两端和环境决定真实性能。

如何解读：
• 信号：约 -30 到 -50 dBm 极好，-60 多可用，-70 多较弱，-80 多容易掉线。它是对数的，小 dB 变化也重要。
• 信道重叠造成干扰：2.4 GHz 只有 1、6、11 信道不重叠；5/6 GHz 信道更多更宽但范围更短。
• 认证：应为 WPA2/WPA3；开放或 WEP 网络不安全。多个 BSSID 共用同一 SSID 是正常漫游基础设施；突然出现安全弱的新 BSSID 可能是邪恶双胞胎。
• 信号强但 Wi-Fi 慢通常意味着拥塞或接入点后的有线路径慢，不是无线问题。改信道前先对比有线速度。"),
                S("LAN Scan and its limits", "Quét LAN và giới hạn của nó", "局域网扫描及其限制",
@"LAN Scan probes a /24 subnet (addresses 1-254 of the prefix you enter) with ICMP plus ARP plus reverse DNS, listing IPv4, latency, MAC, vendor and hostname. Use it to inventory your own network, find a printer/NAS address, or check whether a device is present.

Limits, honestly: a device that drops ICMP and has no fresh ARP entry can be missed; sleeping phones vanish; client isolation on guest Wi-Fi hides peers by design; routed or VLAN-separated networks are not scanned because broadcast/ARP do not cross routers. Cancelled scans report partial results - unscanned hosts are unknown, not offline. Hostname and vendor are hints, not identity proof. Only scan networks you own or are authorised to inventory; on a company network, ask IT first.",
@"Quét LAN dò một subnet /24 (địa chỉ 1-254 của tiền tố bạn nhập) bằng ICMP cộng ARP cộng DNS ngược, liệt kê IPv4, độ trễ, MAC, hãng và hostname. Dùng để kiểm kê mạng của bạn, tìm địa chỉ máy in/NAS, hoặc kiểm tra thiết bị có mặt không.

Giới hạn, nói thật: thiết bị chặn ICMP và không có mục ARP mới có thể bị bỏ sót; điện thoại ngủ biến mất; cách ly client trên Wi-Fi khách giấu các máy ngang hàng theo thiết kế; mạng định tuyến hoặc tách VLAN không quét được vì broadcast/ARP không qua router. Quét bị hủy báo kết quả một phần - host chưa quét là chưa biết, không phải ngoại tuyến. Hostname và hãng là gợi ý, không phải bằng chứng danh tính. Chỉ quét mạng bạn sở hữu hoặc được phép kiểm kê; trên mạng công ty, hỏi IT trước.",
@"局域网扫描用 ICMP 加 ARP 加反向 DNS 探测一个 /24 子网（你输入前缀的 1-254 地址），列出 IPv4、延迟、MAC、厂商和主机名。用它盘点自己的网络、找打印机/NAS 地址，或确认设备是否存在。

如实说明限制：丢弃 ICMP 且无新鲜 ARP 条目的设备可能漏掉；睡眠的手机会消失；访客 Wi-Fi 的客户端隔离按设计隐藏同伴；路由或 VLAN 分隔的网络扫不到，因为广播/ARP 不跨路由器。取消的扫描报告部分结果——未扫描主机是未知，不是离线。主机名和厂商是提示，不是身份证明。只扫描你拥有或获授权盘点的网络；在公司网络先问 IT。"),
                S("Hosts file editor", "Trình sửa file hosts", "Hosts 文件编辑器",
@"The hosts file is a local name-to-address list Windows checks before DNS. Entries here override DNS for this PC only: map a name to an internal server, test a new website before DNS changes, or block a domain by pointing it to 0.0.0.0 so it cannot be reached. The editor lists entries with search, add, delete selected, block and loopback helpers, and a protection lock that makes the file read-only so other programs cannot quietly change it. A backup is taken before overwriting and restore-default is available.

Risks: a stale entry silently breaks one site while DNS looks perfect - when one name fails only on this PC, check hosts early. Blocking via hosts is per-PC and easily bypassed by browser secure-DNS or direct IP, so it is a convenience, not a security boundary. Editing needs administrator rights; keep the lock on when you are not editing.",
@"File hosts là danh sách tên-thành-địa chỉ cục bộ Windows kiểm tra trước DNS. Mục ở đây ghi đè DNS chỉ cho PC này: ánh xạ tên tới máy chủ nội bộ, test trang web mới trước khi DNS đổi, hoặc chặn tên miền bằng cách trỏ tới 0.0.0.0 để không tới được. Trình sửa liệt kê mục với tìm kiếm, thêm, xóa mục chọn, trợ giúp chặn và loopback, và khóa bảo vệ làm file chỉ đọc để chương trình khác không âm thầm đổi nó. Bản sao lưu được lấy trước khi ghi đè và có khôi phục mặc định.

Rủi ro: mục cũ âm thầm làm hỏng một trang trong khi DNS trông hoàn hảo - khi một tên chỉ hỏng trên PC này, kiểm tra hosts sớm. Chặn bằng hosts chỉ theo PC và dễ bị vượt qua bởi DNS bảo mật trình duyệt hoặc IP trực tiếp, nên nó là tiện ích, không phải ranh giới bảo mật. Sửa cần quyền quản trị; giữ khóa bật khi không sửa.",
@"hosts 文件是 Windows 在 DNS 之前检查的本地名称到地址列表。这里的条目仅对本机覆盖 DNS：把名称映射到内部服务器、在 DNS 变更前测试新网站，或把域名指向 0.0.0.0 使其无法到达使其被阻断。编辑器列出条目，带搜索、添加、删除所选、阻断和回环助手，以及保护锁，使文件只读，其他程序不能悄悄更改。覆盖前会备份，并可恢复默认。

风险：过期条目会悄悄弄坏一个站点而 DNS 看起来完美——当某个名称只在本机失败时，尽早查 hosts。用 hosts 阻断是按 PC 的，且容易被浏览器安全 DNS 或直接 IP 绕过，所以它是便利工具，不是安全边界。编辑需要管理员权限；不编辑时保持锁定。"),
                S("MTU, proxy and VPN basics", "Cơ bản MTU, proxy và VPN", "MTU、代理与 VPN 基础",
@"MTU is the largest packet a link carries without fragmentation. Ethernet default is 1500 bytes; tunnels (VPN, PPPoE) add overhead, so the usable MTU shrinks. Wrong MTU gives a classic symptom: small things work (ping, login page) but large transfers or some sites hang. IPv4 routers may fragment; IPv6 routers do not, relying on path MTU discovery - blocked ICMP can break it, causing black-hole hangs. Do not tune MTU by guesswork; it is a targeted fix with testing.

This workspace has no dedicated proxy or VPN manager; those live in Windows Settings and your VPN client. Know the difference when diagnosing: a proxy forwards specific app traffic (often browser/system HTTP) and can break one app while others work; a VPN tunnels most or all traffic, changes your public IP and DNS, and adds its own adapter in Monitor. If problems start exactly when VPN connects, suspect split-tunnel routes, VPN DNS, or MTU before resetting the whole stack.",
@"MTU là gói lớn nhất liên kết mang không phân mảnh. Mặc định Ethernet là 1500 byte; đường hầm (VPN, PPPoE) thêm overhead, nên MTU dùng được co lại. MTU sai cho triệu chứng cổ điển: thứ nhỏ chạy (ping, trang đăng nhập) nhưng truyền lớn hoặc vài trang treo. Router IPv4 có thể phân mảnh; router IPv6 không, dựa vào khám phá MTU đường đi - ICMP bị chặn có thể phá nó, gây treo lỗ đen. Đừng chỉnh MTU bằng đoán; nó là sửa chữa có mục tiêu kèm test.

Workspace này không có trình quản lý proxy hoặc VPN riêng; chúng nằm trong Windows Settings và client VPN của bạn. Biết khác biệt khi chẩn đoán: proxy chuyển tiếp lưu lượng ứng dụng cụ thể (thường HTTP trình duyệt/hệ thống) và có thể làm hỏng một ứng dụng trong khi ứng dụng khác chạy; VPN đào hầm hầu hết hoặc mọi lưu lượng, đổi IP công cộng và DNS của bạn, và thêm adapter riêng trong Giám sát. Nếu vấn đề bắt đầu đúng khi VPN kết nối, nghi tuyến split-tunnel, DNS VPN, hoặc MTU trước khi reset toàn bộ ngăn xếp.",
@"MTU 是链路无需分片能承载的最大包。以太网默认 1500 字节；隧道（VPN、PPPoE）增加开销，可用 MTU 变小。MTU 错误的经典症状：小事正常（ping、登录页）但大传输或某些站点挂起。IPv4 路由器可分片；IPv6 路由器不分片，依赖路径 MTU 发现——ICMP 被阻断可破坏它，造成黑洞挂起。不要凭猜测调 MTU；它是有针对性且需测试的修复。

本工作区没有专门的代理或 VPN 管理器；它们在 Windows 设置和你的 VPN 客户端里。诊断时要分清：代理转发特定应用流量（常为浏览器/系统 HTTP），可弄坏一个应用而其他正常；VPN 隧道承载大部分或全部流量，改变你的公网 IP 和 DNS，并在监控中增加自己的适配器。如果问题恰在 VPN 连接时开始，先怀疑分流隧道路由、VPN DNS 或 MTU，再考虑重置整个协议栈。"),
            };
            map["diskActivityTab"] = new[] {
                S("About Folder Activity", "Giới thiệu Hoạt động thư mục", "关于文件夹活动",
@"Folder Activity watches one folder (or a whole drive) and logs what changes there: files created, modified, deleted and renamed, with counts and last-seen times. It answers what is writing to this folder, when did it last change, and is something churning files unexpectedly? Typical uses: finding which app keeps rewriting a config, confirming a backup or sync really touched files, watching a download or log folder, and investigating mystery disk activity.

It is an observer log, not a backup and not an undo tool. Watching changes nothing in the folder; deleting the log does not delete files.",
@"Hoạt động thư mục theo dõi một thư mục (hoặc cả ổ đĩa) và ghi lại thứ thay đổi ở đó: file được tạo, sửa, xóa và đổi tên, kèm số lần và thời gian thấy cuối. Nó trả lời cái gì đang ghi vào thư mục này, lần cuối nó đổi khi nào, và có thứ gì đang xáo trộn file bất ngờ không? Dùng điển hình: tìm ứng dụng nào cứ viết lại config, xác nhận sao lưu hoặc đồng bộ thật sự chạm file, theo dõi thư mục tải xuống hoặc log, và điều tra hoạt động ổ đĩa bí ẩn.

Nó là log quan sát, không phải sao lưu và không phải công cụ hoàn tác. Theo dõi không đổi gì trong thư mục; xóa log không xóa file.",
@"文件夹活动监视一个文件夹（或整个驱动器）并记录其中的变化：文件创建、修改、删除和重命名，带次数和最后出现时间。它回答：什么在写这个文件夹、上次何时变化、是否有东西在意外地频繁改动文件？典型用途：找出哪个应用不断重写配置、确认备份或同步真的触及了文件、监视下载或日志文件夹、调查神秘的磁盘活动。

它是观察日志，不是备份，也不是撤销工具。监视不改变文件夹中的任何东西；删除日志不删除文件。"),
                S("Watch a folder or whole drive", "Theo dõi thư mục hoặc cả ổ đĩa", "监视文件夹或整个驱动器",
@"Type or paste a path, Browse to pick a folder, drag and drop a folder onto the tab, or choose Whole drive, then Start. Status shows what is being watched and the event count; Stop ends watching. Pressing Enter in the path box starts watching.

Start narrow. Watching a whole system drive generates enormous noise from Windows, browsers and antivirus, and heavy activity can overflow the event buffer so some events are missed - the app warns you when that happens. A single project, download or app-data folder gives a readable signal. Watching stops with a warning if the folder becomes unavailable, for example a removed USB drive or dropped network share.",
@"Gõ hoặc dán đường dẫn, Duyệt để chọn thư mục, kéo thả thư mục vào tab, hoặc chọn Cả ổ đĩa, rồi Bắt đầu. Trạng thái hiện đang theo dõi gì và số sự kiện; Dừng kết thúc theo dõi. Nhấn Enter trong ô đường dẫn bắt đầu theo dõi.

Bắt đầu hẹp. Theo dõi cả ổ hệ thống tạo nhiễu khổng lồ từ Windows, trình duyệt và antivirus, và hoạt động nặng có thể tràn bộ đệm sự kiện nên vài sự kiện bị mất - ứng dụng cảnh báo bạn khi điều đó xảy ra. Một thư mục dự án, tải xuống hoặc app-data cho tín hiệu đọc được. Theo dõi dừng kèm cảnh báo nếu thư mục không còn khả dụng, ví dụ ổ USB bị rút hoặc chia sẻ mạng rớt.",
@"输入或粘贴路径、浏览选择文件夹、把文件夹拖放到标签页，或选择整个驱动器，然后开始。状态显示正在监视什么和事件数；停止结束监视。在路径框按 Enter 开始监视。

从小范围开始。监视整个系统盘会产生来自 Windows、浏览器和杀毒软件的巨大噪声，繁重活动可能溢出事件缓冲区而丢失一些事件——发生时应用会警告。单个项目、下载或应用数据文件夹能给出可读信号。如果文件夹变得不可用，例如 USB 驱动器被拔或网络共享掉线，监视会停止并警告。"),
                S("Event types: created, modified, deleted, renamed", "Loại sự kiện: tạo, sửa, xóa, đổi tên", "事件类型：创建、修改、删除、重命名",
@"Tick which change types to record:
• Created - a new file or folder appeared, including copies and downloads finishing.
• Modified - content or attributes changed. Editors and sync tools often write temp files then replace, so one save can appear as several events; that is normal application behaviour, not corruption.
• Deleted - removed from this folder. It does not say whether it went to Recycle Bin or was permanently deleted, and it cannot recover it.
• Renamed - old and new path are shown, useful for spotting temp-to-final save patterns and bulk renames.

Counts aggregate repeated touches of the same object, and Last seen shows the most recent time. A log file modified every second by its own app is expected; a document modified at 3 a.m. when nobody worked is worth investigating.",
@"Đánh dấu loại thay đổi cần ghi:
• Đã tạo - file hoặc thư mục mới xuất hiện, gồm sao chép và tải xuống hoàn tất.
• Đã sửa - nội dung hoặc thuộc tính thay đổi. Trình sửa và công cụ đồng bộ thường ghi file tạm rồi thay thế, nên một lần lưu có thể hiện thành vài sự kiện; đó là hành vi ứng dụng bình thường, không phải hỏng.
• Đã xóa - bị loại khỏi thư mục này. Nó không nói vào Thùng rác hay xóa vĩnh viễn, và không khôi phục được.
• Đã đổi tên - đường dẫn cũ và mới được hiện, hữu ích để thấy mẫu lưu tạm-thành-chính và đổi tên hàng loạt.

Số lần gộp các lần chạm lặp lại cùng đối tượng, và Thấy cuối hiện thời gian gần nhất. File log bị ứng dụng của nó sửa mỗi giây là kỳ vọng; tài liệu bị sửa lúc 3 giờ sáng khi không ai làm việc đáng điều tra.",
@"勾选要记录的变化类型：
• 已创建——新文件或文件夹出现，包括复制和下载完成。
• 已修改——内容或属性变化。编辑器和同步工具常先写临时文件再替换，所以一次保存可能出现为多个事件；这是正常应用行为，不是损坏。
• 已删除——从此文件夹移除。它不说明是进了回收站还是永久删除，也无法恢复。
• 已重命名——显示旧路径和新路径，有助于发现临时到正式的保存模式和批量重命名。

次数聚合对同一对象的重复触及，最后出现显示最近时间。日志文件被其应用每秒修改是预期的；无人工作时凌晨 3 点被修改的文档值得调查。"),
                S("Exclusions and filter", "Loại trừ và bộ lọc", "排除与过滤",
@"Exclusions ignore folders whose path contains text you list - for example cache, temp, node_modules or .git internals - so real changes are not buried. Add an exclusion, remove one, clear all, or right-click a row and choose Exclude this folder. The enable tick switches the whole exclusion list on or off without deleting it.

The filter box narrows the visible list by path or type while watching continues. Excluding too broadly is the main risk: excluding temp also hides a real folder named template-backup. Prefer specific path fragments, and remember excluded activity is not recorded, so it cannot be recovered from the log later.",
@"Loại trừ bỏ qua thư mục có đường dẫn chứa văn bản bạn liệt kê - ví dụ cache, temp, node_modules hoặc nội bộ .git - để thay đổi thật không bị chôn vùi. Thêm loại trừ, xóa một, xóa tất cả, hoặc chuột phải một hàng và chọn Loại trừ thư mục này. Dấu bật tắt toàn bộ danh sách loại trừ mà không xóa nó.

Ô bộ lọc thu hẹp danh sách hiện theo đường dẫn hoặc loại trong khi theo dõi tiếp tục. Loại trừ quá rộng là rủi ro chính: loại trừ temp cũng giấu thư mục thật tên template-backup. Ưu tiên đoạn đường dẫn cụ thể, và nhớ hoạt động bị loại trừ không được ghi, nên không khôi phục từ log sau được.",
@"排除会忽略路径包含你所列文本的文件夹——例如 cache、temp、node_modules 或 .git 内部——使真实变化不被淹没。添加排除、删除一个、全部清除，或右键一行选择排除此文件夹。启用勾选可开关整个排除列表而不删除它。

过滤框在监视继续时按路径或类型缩小可见列表。排除过宽是主要风险：排除 temp 也会隐藏名为 template-backup 的真实文件夹。优先用具体的路径片段，并记住被排除的活动不会记录，之后无法从日志恢复。"),
                S("Activity list, row actions and export", "Danh sách hoạt động, thao tác hàng và xuất", "活动列表、行操作与导出",
@"Each row is one object with its type, access count and last-seen time; selecting it shows detail. Double-click or Show in Explorer reveals the file (if it still exists), Copy path copies the full path for a ticket or chat, and Exclude this folder adds its folder to exclusions. Clear empties the current log; Export saves a CSV observer log (path, old path, type, count, last seen) for evidence or comparison.

Exported paths can reveal usernames, project names and folder structure. Treat the CSV as internal information: share it with support, not publicly. A deleted file row is evidence it existed and changed; it is not the file content.",
@"Mỗi hàng là một đối tượng với loại, số lần truy cập và thời gian thấy cuối; chọn nó hiện chi tiết. Nhấp đúp hoặc Hiện trong Explorer mở file (nếu còn tồn tại), Sao chép đường dẫn sao chép đường dẫn đầy đủ cho ticket hoặc chat, và Loại trừ thư mục này thêm thư mục của nó vào loại trừ. Xóa làm trống log hiện tại; Xuất lưu CSV log quan sát (đường dẫn, đường dẫn cũ, loại, số lần, thấy cuối) làm bằng chứng hoặc so sánh.

Đường dẫn đã xuất có thể lộ tên người dùng, tên dự án và cấu trúc thư mục. Coi CSV là thông tin nội bộ: chia sẻ với hỗ trợ, không công khai. Hàng file đã xóa là bằng chứng nó từng tồn tại và thay đổi; nó không phải nội dung file.",
@"每行是一个对象，带类型、访问次数和最后出现时间；选中显示详情。双击或在资源管理器中显示可定位文件（如仍存在），复制路径复制完整路径用于工单或聊天，排除此文件夹把其文件夹加入排除。清除清空当前日志；导出保存 CSV 观察日志（路径、旧路径、类型、次数、最后出现）用作证据或对比。

导出的路径可能暴露用户名、项目名和文件夹结构。把 CSV 当内部信息：与支持人员分享，不要公开。已删除文件行是它曾存在并变化的证据；它不是文件内容。"),
                S("How it works and honest limits", "Cách nó hoạt động và giới hạn trung thực", "工作原理与如实限制",
@"Windows notifies applications about directory changes, and this tab records those notifications. That design is light-weight but has limits you should know:
• It reports that something changed, not which process or user did it. To identify the writer, correlate time with Task Manager / Resource Monitor, or use auditing tools.
• Very heavy activity can overflow the notification buffer; missed events are warned about, not silently hidden. Narrow the folder or add exclusions.
• Changes made while not watching are not recorded; this is not the NTFS change journal and not a forensic timeline.
• Network shares and some filesystems deliver notifications unreliably or not at all.
• Timestamps are this PC clock; if the clock is wrong, the log is wrong.

Used within those limits, it is a fast, safe first look before heavier monitoring.",
@"Windows thông báo cho ứng dụng về thay đổi thư mục, và tab này ghi các thông báo đó. Thiết kế đó nhẹ nhưng có giới hạn bạn nên biết:
• Nó báo có thứ thay đổi, không báo tiến trình hay người dùng nào làm. Để nhận diện người ghi, đối chiếu thời gian với Task Manager / Resource Monitor, hoặc dùng công cụ kiểm toán.
• Hoạt động rất nặng có thể tràn bộ đệm thông báo; sự kiện mất được cảnh báo, không giấu âm thầm. Thu hẹp thư mục hoặc thêm loại trừ.
• Thay đổi khi không theo dõi không được ghi; đây không phải nhật ký thay đổi NTFS và không phải dòng thời gian pháp chứng.
• Chia sẻ mạng và vài hệ file giao thông báo không đáng tin hoặc không giao.
• Dấu thời gian là đồng hồ PC này; đồng hồ sai thì log sai.

Dùng trong các giới hạn đó, nó là cái nhìn đầu nhanh, an toàn trước giám sát nặng hơn.",
@"Windows 把目录变化通知应用，本标签记录这些通知。该设计轻量，但有你应知道的限制：
• 它报告有东西变化，不报告是哪个进程或用户做的。要识别写入者，把时间与任务管理器/资源监视器对照，或用审计工具。
• 非常繁重的活动可能溢出通知缓冲区；丢失事件会警告，不会悄悄隐藏。缩小文件夹或添加排除。
• 未监视时的变化不会记录；这不是 NTFS 变更日志，也不是取证时间线。
• 网络共享和某些文件系统通知不可靠或根本不通知。
• 时间戳是本机时钟；时钟错，日志就错。

在这些限制内使用，它是更重监控之前快速、安全的初查。"),
            };
            map["indiciumTab"] = new[] {
                S("About Hardware: Inventory and Diagnostics", "Giới thiệu Phần cứng: Kiểm kê và Chẩn đoán", "关于硬件：清单与诊断",
@"Hardware has two sub-tabs. Inventory lists what the machine is - grouped, deduplicated, with PASS/INFO/WARN/FAIL badges, Refresh, Save Report and Copy All. Diagnostics actively tests whether parts work - profiles and individual tests with a results table you can export as CSV.

Use Inventory first to identify model, firmware, capacity and health state; use Diagnostics when something is suspected faulty. Inventory reading is safe. Diagnostics stress tests deliberately load CPU, RAM, disk and GPU, so read their warnings first. Values firmware does not expose are shown as Not exposed, never invented - common in VMs and with USB devices.",
@"Phần cứng có hai sub-tab. Kiểm kê liệt kê máy là gì - theo nhóm, khử trùng lặp, với nhãn PASS/INFO/WARN/FAIL, Làm mới, Lưu báo cáo và Sao chép tất cả. Chẩn đoán chủ động test bộ phận có chạy không - hồ sơ và bài test riêng với bảng kết quả xuất CSV được.

Dùng Kiểm kê trước để nhận diện model, firmware, dung lượng và trạng thái sức khỏe; dùng Chẩn đoán khi nghi bộ phận hỏng. Đọc Kiểm kê là an toàn. Bài stress Chẩn đoán cố ý tải CPU, RAM, ổ đĩa và GPU, nên đọc cảnh báo trước. Giá trị firmware không lộ hiện là Không đọc được, không bao giờ bịa - phổ biến trong VM và thiết bị USB.",
@"硬件有两个子标签。清单列出机器是什么——分组、去重、带 PASS/INFO/WARN/FAIL 徽章，可刷新、保存报告和全部复制。诊断主动测试部件是否工作——配置文件和单项测试，带可导出 CSV 的结果表。

先用清单识别型号、固件、容量和健康状态；怀疑部件故障时用诊断。读取清单是安全的。诊断压力测试故意加载 CPU、内存、磁盘和 GPU，所以先读警告。固件未公开的值显示为未公开，绝不编造——在虚拟机和 USB 设备中常见。"),
                S("Inventory: Overview, CPU and RAM", "Kiểm kê: Tổng quan, CPU và RAM", "清单：总览、CPU 与内存",
@"Overview shows computer name, signed-in user, OS edition/version/build, form factor, last boot and uptime. Long uptime explains pending-update weirdness; it is not a fault by itself.

CPU groups identical processors into one entry with cores/threads, virtualisation firmware state, DEP support, L2/L3 cache and stepping. Virtualisation off in firmware blocks Hyper-V/VMware even though Windows is fine. Cache is small fast memory on the CPU; bigger helps, but core count alone does not rank real performance.

RAM lists each slot/module and total installed, plus commit charge. Commit is RAM plus pagefile promised to programs, not physical RAM alone - high commit with free RAM can be normal, while high physical use plus disk paging is the slow case. Mixed module sizes/speeds run at the slowest common setting.",
@"Tổng quan hiện tên máy, người dùng đã đăng nhập, phiên bản/build hệ điều hành, dạng máy, lần khởi động cuối và thời gian hoạt động. Thời gian hoạt động dài giải thích lạ lùng chờ cập nhật; riêng nó không phải lỗi.

CPU gộp bộ xử lý giống nhau thành một mục với lõi/luồng, trạng thái ảo hóa firmware, hỗ trợ DEP, cache L2/L3 và stepping. Ảo hóa tắt trong firmware chặn Hyper-V/VMware dù Windows ổn. Cache là bộ nhớ nhỏ nhanh trên CPU; lớn hơn giúp ích, nhưng số lõi đơn thuần không xếp hạng hiệu năng thật.

RAM liệt kê từng khe/thanh và tổng đã lắp, cộng commit charge. Commit là RAM cộng pagefile đã hứa cho chương trình, không phải RAM vật lý đơn thuần - commit cao với RAM trống có thể bình thường, trong khi dùng vật lý cao cộng paging ổ đĩa là trường hợp chậm. Thanh khác kích thước/tốc độ chạy ở cài đặt chung chậm nhất.",
@"总览显示计算机名、登录用户、操作系统版本/build、外形、上次启动和运行时间。运行时间长可解释待更新的异常；本身不是故障。

CPU 把相同处理器合并为一项，带核心/线程、固件虚拟化状态、DEP 支持、L2/L3 缓存和步进。固件中虚拟化关闭会阻挡 Hyper-V/VMware，即使 Windows 正常。缓存是 CPU 上的小而快内存；越大越好，但核心数本身不代表真实性能排名。

内存列出每个插槽/条和总安装量，以及提交量。提交是承诺给程序的内存加页面文件，不是物理内存本身——提交高而内存空闲可能正常，物理使用高加磁盘分页才是慢的情况。不同大小/速度的内存条按最慢共同设置运行。"),
                S("Inventory: Storage, SMART and partitions", "Kiểm kê: Lưu trữ, SMART và phân vùng", "清单：存储、SMART 与分区",
@"Storage shows each physical disk model, interface/bus, capacity, firmware, serial, health, plus partition cards with used/free bars (amber under 15 percent free, red under 10 percent). Buttons jump to Diagnostics disk speed and SMART tests.

Health data comes from Windows Storage and reliability counters where exposed: temperature and its maximum, wear percentage for SSDs, power-on hours, and uncorrected read/write errors. SMART (Self-Monitoring, Analysis and Reporting Technology) lets drives report predicted failure; NVMe drives report a health log including percentage used. Read wear as consumed rated life: high wear means plan replacement and keep backups current, not panic today. Any uncorrected errors or a failure prediction means back up first, then replace - do not run stress tests on a dying disk. Serial numbers identify the exact drive for warranty; treat reports containing them as internal.",
@"Lưu trữ hiện model từng ổ vật lý, giao diện/bus, dung lượng, firmware, serial, sức khỏe, cộng thẻ phân vùng với thanh đã dùng/trống (vàng dưới 15 phần trăm trống, đỏ dưới 10 phần trăm). Nút nhảy tới test tốc độ ổ và SMART của Chẩn đoán.

Dữ liệu sức khỏe đến từ Windows Storage và bộ đếm độ tin cậy nếu đọc được: nhiệt độ và tối đa của nó, phần trăm mài mòn cho SSD, giờ bật nguồn, và lỗi đọc/ghi không sửa được. SMART (Self-Monitoring, Analysis and Reporting Technology) cho ổ báo dự đoán hỏng; ổ NVMe báo log sức khỏe gồm phần trăm đã dùng. Đọc mài mòn là tuổi thọ định mức đã tiêu: mài mòn cao nghĩa là lên kế hoạch thay và giữ sao lưu cập nhật, không hoảng hôm nay. Bất kỳ lỗi không sửa được hoặc dự đoán hỏng nào nghĩa là sao lưu trước, rồi thay - đừng stress-test ổ sắp chết. Số serial nhận diện đúng ổ cho bảo hành; coi báo cáo chứa chúng là nội bộ.",
@"存储显示每块物理磁盘的型号、接口/总线、容量、固件、序列号、健康，以及带已用/可用条的分区卡（可用低于 15% 黄色，低于 10% 红色）。按钮跳转到诊断的磁盘速度和 SMART 测试。

健康数据来自 Windows Storage 和可靠性计数器（如可读取）：温度及其最大值、SSD 磨损百分比、通电小时、未纠正读写错误。SMART（自我监测、分析与报告技术）让驱动器报告预测故障；NVMe 驱动器报告包含已用百分比的健康日志。磨损应理解为已消耗的额定寿命：磨损高意味着计划更换并保持备份最新，不是今天恐慌。任何未纠正错误或故障预测都意味着先备份再更换——不要对濒死磁盘做压力测试。序列号标识确切驱动器用于保修；含序列号的报告应视为内部信息。"),
                S("Inventory: Graphics and Board, Network and Devices, Battery", "Kiểm kê: Đồ họa và Bo mạch, Mạng và Thiết bị, Pin", "清单：图形与主板、网络与设备、电池",
@"Graphics and Board shows GPU, video memory (shared on integrated graphics, so the number is not dedicated VRAM), display mode, GPU driver, system model, motherboard, board version/chipset and BIOS/UEFI version. BIOS/UEFI is firmware that starts the machine before Windows; record its version before any update discussion, and only update firmware from the vendor with power connected.

Network and Devices lists adapters (virtual ones flagged), audio, keyboard and pointing devices - a quick presence check before deeper Network or Devices work.

Battery and Power reports charge, design vs full-charge capacity and wear guidance. Wear is lost capacity over life; health below about 80 percent usually means plan replacement. Desktops and VMs have no battery to judge, and that is not counted against the machine.",
@"Đồ họa và Bo mạch hiện GPU, bộ nhớ video (chia sẻ trên đồ họa tích hợp, nên con số không phải VRAM riêng), chế độ hiển thị, driver GPU, model hệ thống, bo mạch chủ, phiên bản bo/chipset và phiên bản BIOS/UEFI. BIOS/UEFI là firmware khởi động máy trước Windows; ghi phiên bản trước mọi thảo luận cập nhật, và chỉ cập nhật firmware từ hãng khi có nguồn điện.

Mạng và Thiết bị liệt kê adapter (ảo được đánh dấu), âm thanh, bàn phím và thiết bị trỏ - kiểm tra hiện diện nhanh trước công việc Mạng hoặc Thiết bị sâu hơn.

Pin và Nguồn báo mức sạc, dung lượng thiết kế so sạc đầy và hướng dẫn mài mòn. Mài mòn là dung lượng mất theo tuổi thọ; sức khỏe dưới khoảng 80 phần trăm thường nghĩa là lên kế hoạch thay. Máy bàn và VM không có pin để phán xét, và điều đó không tính chống lại máy.",
@"图形与主板显示 GPU、显存（集成显卡为共享，所以数字不是专用 VRAM）、显示模式、GPU 驱动、系统型号、主板、主板版本/芯片组和 BIOS/UEFI 版本。BIOS/UEFI 是 Windows 之前启动机器的固件；讨论更新前记录版本，只在接通电源时从厂商更新固件。

网络与设备列出适配器（虚拟的会标记）、音频、键盘和指针设备——在更深入的网络或设备工作前快速确认存在。

电池与电源报告电量、设计容量与满充容量及损耗指导。损耗是寿命中失去的容量；健康低于约 80% 通常意味着计划更换。台式机和虚拟机没有电池可评判，这不会对机器不利。"),
                S("Diagnostics profiles: Quick, Full, Stress", "Hồ sơ Chẩn đoán: Nhanh, Đầy đủ, Stress", "诊断配置文件：快速、完整、压力",
@"Profiles run bundles so you do not pick tests one by one. Quick is the first look for a general complaint. Full covers more ground for intermittent or pre-handover checks. Stress deliberately loads the machine to expose heat, power and stability faults that idle tests miss.

Before Stress: save work, plug in power, ensure ventilation, and warn the user the PC will be slow, hot and loud. Do not stress a machine with a failing disk, swollen battery, or known overheating shutdowns - diagnose those directly. Cancel Running Test stops the current test; results already recorded stay in the table. A profile pass means no fault found under those conditions, not a guarantee the intermittent fault is gone.",
@"Hồ sơ chạy gói để bạn không chọn test từng cái. Nhanh là cái nhìn đầu cho phàn nàn chung. Đầy đủ bao phủ nhiều hơn cho kiểm tra từng lúc hoặc trước bàn giao. Stress cố ý tải máy để lộ lỗi nhiệt, nguồn và ổn định mà test nhàn rỗi bỏ sót.

Trước Stress: lưu việc, cắm nguồn, đảm bảo thông gió, và cảnh báo người dùng PC sẽ chậm, nóng và ồn. Đừng stress máy có ổ hỏng, pin phồng, hoặc tắt máy quá nhiệt đã biết - chẩn đoán trực tiếp những thứ đó. Hủy bài test đang chạy dừng bài hiện tại; kết quả đã ghi ở lại bảng. Hồ sơ đạt nghĩa là không thấy lỗi trong điều kiện đó, không đảm bảo lỗi từng lúc đã hết.",
@"配置文件运行组合测试，你不必逐个挑选。快速是一般投诉的初查。完整覆盖更广，用于偶发或交付前检查。压力故意加载机器，暴露空闲测试漏掉的热量、电源和稳定性故障。

压力测试前：保存工作、插上电源、确保通风，并警告用户 PC 会慢、热、吵。不要对磁盘故障、电池鼓包或已知过热关机的机器做压力测试——直接诊断那些问题。取消正在运行的测试会停止当前测试；已记录结果保留在表中。配置文件通过表示在那些条件下未发现故障，不保证偶发故障消失。"),
                S("CPU and RAM stress", "Stress CPU và RAM", "CPU 与内存压力",
@"CPU stress loads all cores for 30, 60 or 120 seconds. Watch for completion without errors, throttling, or shutdown. A shutdown under load points to heat or power delivery; errors point to CPU, RAM, or unstable overclock/undervolt. Return overclocks to stock before condemning hardware.

RAM test allocates the chosen megabytes and checks patterns in that block. It is a smoke test, not a full memory certification: it cannot test memory Windows and apps are using, and intermittent faults may need overnight dedicated tools. Errors here are still serious - back up, reseat or swap modules one at a time, and retest. Close heavy apps first so the test can allocate, and expect the PC to feel sluggish during it.",
@"Stress CPU tải mọi lõi trong 30, 60 hoặc 120 giây. Theo dõi hoàn tất không lỗi, throttling, hoặc tắt máy. Tắt máy dưới tải chỉ nhiệt hoặc cấp nguồn; lỗi chỉ CPU, RAM, hoặc ép xung/hạ áp không ổn định. Đưa ép xung về mặc định trước khi kết tội phần cứng.

Test RAM cấp phát số megabyte chọn và kiểm tra mẫu trong khối đó. Nó là smoke test, không phải chứng nhận bộ nhớ đầy đủ: nó không test được bộ nhớ Windows và ứng dụng đang dùng, và lỗi từng lúc có thể cần công cụ riêng qua đêm. Lỗi ở đây vẫn nghiêm trọng - sao lưu, cắm lại hoặc đổi thanh từng cái, và test lại. Đóng ứng dụng nặng trước để test cấp phát được, và chuẩn bị PC ì trong lúc test.",
@"CPU 压力加载所有核心 30、60 或 120 秒。观察是否无错误完成、是否节流或关机。负载下关机指向热量或供电；错误指向 CPU、内存或不稳定的超频/降压。在判定硬件前先把超频恢复默认。

内存测试分配所选兆字节并检查该块中的模式。它是冒烟测试，不是完整内存认证：它测不了 Windows 和应用正在使用的内存，偶发故障可能需要通宵专用工具。这里的错误仍然严重——备份、逐条重新插拔或更换内存条，并复测。先关闭重型应用以便测试分配，并预期测试期间 PC 会卡顿。"),
                S("Disk and SMART diagnostics", "Chẩn đoán ổ đĩa và SMART", "磁盘与 SMART 诊断",
@"Check SMART / Health reads drive self-report and Windows health without loading the disk - always run this before any speed test. If it warns, back up first.

Speed test writes and reads a test file of the chosen size in the chosen folder, reporting throughput. Results depend on free space, cache, encryption, antivirus and whether the folder is on the system drive; compare like with like, and do not benchmark during updates or backups. It uses disk space temporarily and adds write wear - trivial once, pointless in a loop. A slow result with healthy SMART suggests interface, nearly-full SSD, or background load; a fast result does not clear a SMART warning.",
@"Kiểm tra SMART / Sức khỏe đọc tự báo cáo của ổ và sức khỏe Windows mà không tải ổ - luôn chạy cái này trước mọi test tốc độ. Nếu nó cảnh báo, sao lưu trước.

Test tốc độ ghi và đọc file test kích thước chọn trong thư mục chọn, báo thông lượng. Kết quả phụ thuộc dung lượng trống, cache, mã hóa, antivirus và thư mục có trên ổ hệ thống không; so sánh cùng điều kiện, và đừng benchmark trong lúc cập nhật hoặc sao lưu. Nó dùng dung lượng ổ tạm thời và thêm mài mòn ghi - không đáng kể một lần, vô ích nếu lặp vòng. Kết quả chậm với SMART khỏe gợi ý giao diện, SSD gần đầy, hoặc tải nền; kết quả nhanh không xóa cảnh báo SMART.",
@"检查 SMART/健康读取驱动器自报和 Windows 健康，不加载磁盘——任何速度测试前先运行它。如果警告，先备份。

速度测试在所选文件夹写入并读取所选大小的测试文件，报告吞吐量。结果取决于可用空间、缓存、加密、杀毒软件以及文件夹是否在系统盘；要同条件对比，不要在更新或备份期间基准测试。它临时占用磁盘空间并增加写入磨损——一次无妨，循环无意义。SMART 健康但速度慢提示接口、SSD 接近满或后台负载；速度快不能消除 SMART 警告。"),
                S("Network latency, battery wear, GPU, peripherals", "Độ trễ mạng, chai pin, GPU, ngoại vi", "网络延迟、电池损耗、GPU、外设",
@"Network latency test gives a quick reachability and delay reading from Diagnostics; for real network faults use the Network workspace, which separates gateway, internet and DNS. Battery wear check reports design vs full-charge capacity as in Inventory.

GPU inventory/driver check confirms the adapter and driver Windows sees; 2D render smoke runs five seconds of drawing to catch gross driver/render failures. It is not a gaming benchmark and will not prove 3D stability.

Peripherals check presence of keyboard, mouse and audio; play the speaker tones (left 440 Hz, right 1 kHz, or both) and record heard/not heard honestly, click the mouse area and type in the box to count inputs. These guided results record what you observed - marking pass without hearing the tone only hides the fault from the next technician.",
@"Test độ trễ mạng cho đọc khả năng tới và độ trễ nhanh từ Chẩn đoán; cho lỗi mạng thật dùng workspace Mạng, nơi tách gateway, internet và DNS. Kiểm tra chai pin báo dung lượng thiết kế so sạc đầy như Kiểm kê.

Kiểm tra kiểm kê/driver GPU xác nhận adapter và driver Windows thấy; smoke render 2D chạy năm giây vẽ để bắt lỗi driver/render thô. Nó không phải benchmark game và không chứng minh ổn định 3D.

Ngoại vi kiểm tra hiện diện bàn phím, chuột và âm thanh; phát âm loa (trái 440 Hz, phải 1 kHz, hoặc cả hai) và ghi nghe/không nghe trung thực, bấm vùng chuột và gõ vào ô để đếm đầu vào. Kết quả hướng dẫn này ghi thứ bạn quan sát - đánh dấu đạt mà không nghe âm chỉ giấu lỗi khỏi kỹ thuật viên tiếp theo.",
@"网络延迟测试在诊断中快速给出可达性和延迟读数；真正的网络故障用网络工作区，它区分网关、互联网和 DNS。电池损耗检查报告设计容量与满充容量，如清单中一样。

GPU 清单/驱动检查确认 Windows 看到的适配器和驱动；2D 渲染冒烟运行五秒绘图，捕捉粗大的驱动/渲染故障。它不是游戏基准，也不能证明 3D 稳定性。

外设检查键盘、鼠标和音频的存在；播放扬声器音调（左 440 Hz、右 1 kHz 或两者）并如实记录听到/没听到，点击鼠标区域并在框中打字以计数输入。这些引导结果记录你的观察——没听到音调却标通过，只会把故障藏给下一位技术员。"),
                S("Results table, export and clear", "Bảng kết quả, xuất và xóa", "结果表、导出与清除",
@"Every test appends a row: category, test, status, metric and detail. Read status with detail together - a WARN with a clear reason (for example wear high but working) needs a plan, while FAIL needs action before returning the machine. Export Results CSV saves evidence for the ticket; it may contain serials and machine names, so handle as internal. Clear Results empties the table for a fresh run; export first if the run matters. Overview widget later shows the last recorded suite pass rate from these results.",
@"Mọi bài test thêm một hàng: hạng mục, bài test, trạng thái, chỉ số và chi tiết. Đọc trạng thái cùng chi tiết - WARN với lý do rõ (ví dụ mài mòn cao nhưng còn chạy) cần kế hoạch, trong khi FAIL cần hành động trước khi trả máy. Xuất kết quả CSV lưu bằng chứng cho ticket; nó có thể chứa serial và tên máy, nên xử lý như nội bộ. Xóa kết quả làm trống bảng cho lần chạy mới; xuất trước nếu lần chạy quan trọng. Widget Tổng quan sau hiện tỉ lệ đạt bộ test ghi nhận cuối từ các kết quả này.",
@"每个测试追加一行：类别、测试、状态、指标和详情。状态与详情一起读——原因明确的 WARN（例如磨损高但还能工作）需要计划，FAIL 则需要在归还机器前行动。导出结果 CSV 保存工单证据；它可能包含序列号和机器名，应按内部信息处理。清除结果清空表格以便新运行；如果本次运行重要，先导出。总览小部件之后会显示这些结果中最近记录套件的通过率。"),
                S("Disk Health: wear and SMART/NVMe", "Sức khỏe ổ cứng: hao mòn và SMART/NVMe", "磁盘健康：磨损与 SMART/NVMe",
@"Disk Health is read-only: capacity, interface, temperature, power-on hours/cycles, host reads/writes, NVMe Percentage Used and Available Spare, SATA SMART attributes such as reallocated/pending sectors and CRC cable errors, with Good/Watch/Warning/Critical status and reasons. TBW remaining is an estimate only when the model rating is known; USB enclosures may hide health data and then show honest N/A. It never promises a failure date - keep backups (ISO/IEC 27001 A.8.13).",
@"Sức khỏe ổ cứng chỉ đọc: dung lượng, giao tiếp, nhiệt độ, giờ bật nguồn, tổng đọc/ghi, NVMe Percentage Used và Available Spare, thuộc tính SMART SATA như sector hỏng và lỗi cáp CRC, kèm trạng thái Tốt/Theo dõi/Cảnh báo/Nguy hiểm và lý do. Tuổi thọ ghi còn lại chỉ là ước tính khi biết định mức model; hộp USB có thể che dữ liệu và hiện N/A trung thực. Không hứa ngày hỏng - hãy sao lưu (ISO/IEC 27001 A.8.13).",
@"磁盘健康为只读：容量、接口、温度、通电小时/次数、主机读写量、NVMe 已用百分比与可用备件、SATA SMART 属性（如重映射/待处理扇区和 CRC 线缆错误），并给出良好/关注/警告/危险状态及原因。剩余 TBW 仅在已知型号额定值时估算；USB 硬盘盒可能隐藏健康数据，此时诚实显示 N/A。绝不承诺故障日期——请保持备份（ISO/IEC 27001 A.8.13）。"),
                S("Hardware Test and battery health", "Kiểm tra phần cứng và sức khỏe pin", "硬件测试与电池健康",
@"Hardware Test checks keyboard (each key lights up, left/right modifiers, stuck keys), display solid colors for dead pixels, speaker left/right/both, microphone level and record/playback, webcam preview, and mouse/touchpad buttons and scroll, ending in a pass/fail/untested summary. Battery health compares design vs full-charge capacity and cycle count; desktops and VMs without a battery show honest N/A.",
@"Kiểm tra phần cứng gồm bàn phím (bấm phím nào sáng phím đó, phân biệt trái/phải, phím kẹt), màn hình màu đơn sắc tìm điểm chết, loa trái/phải/cả hai, micro đo mức âm ghi/phát lại, webcam xem trước, chuột/touchpad nút bấm và cuộn, kết thúc bằng tổng kết đạt/không đạt/chưa test. Sức khỏe pin so dung lượng thiết kế với dung lượng sạc đầy và chu kỳ sạc; máy bàn/VM không pin hiện N/A trung thực.",
@"硬件测试检查键盘（按键亮起、区分左右修饰键、卡键）、显示纯色找坏点、扬声器左/右/双声道、麦克风电平与录放、摄像头预览、鼠标/触控板按键与滚动，最后给出通过/失败/未测试汇总。电池健康比较设计容量与满充容量及循环次数；无电池的台式机/虚拟机诚实显示 N/A。"),
                S("Disk Health: Performance benchmark and Partitions", "Sức khỏe ổ cứng: đo hiệu năng và Phân vùng", "磁盘健康：性能基准与分区",
@"Hardware > Disk Health has Performance and Partitions tabs beside health. Performance measures sequential and random 4K speed: default read-only (largest existing file, nothing written); the optional write test is capped at 1 GiB, warns about SSD wear (TBW), checks free-space headroom, can be cancelled and deletes its temp file. Cache, antivirus, USB bridges and VM disks distort results, so compare like-for-like only. Partitions is a read-only GPT/MBR viewer (EFI/MSR/Recovery, file system, free space, BitLocker state): it never creates, deletes, formats or resizes - changes belong in Windows Disk Management after a verified backup.",
@"Phần cứng > Sức khỏe ổ cứng có tab Hiệu năng và Phân vùng bên cạnh sức khỏe. Hiệu năng đo tốc độ tuần tự và ngẫu nhiên 4K: mặc định chỉ đọc (file có sẵn lớn nhất, không ghi gì); test ghi tùy chọn tối đa 1 GiB, cảnh báo hao mòn SSD (TBW), kiểm tra dung lượng trống dự phòng, hủy được và xóa file thử. Cache, diệt virus, bridge USB và ổ VM làm sai lệch kết quả, chỉ so sánh tương đương. Phân vùng là trình xem GPT/MBR chỉ đọc (EFI/MSR/Recovery, hệ thống file, dung lượng trống, trạng thái BitLocker): không bao giờ tạo, xóa, format hay đổi kích thước - thay đổi thuộc về Disk Management của Windows sau sao lưu đã kiểm chứng.",
@"硬件 > 磁盘健康在健康旁有性能和分区选项卡。性能测量顺序和随机 4K 速度：默认只读（最大的现有文件，不写入）；可选写入测试上限 1 GiB，警告 SSD 磨损 (TBW)，检查可用空间余量，可取消并删除临时文件。缓存、杀毒、USB 桥接和 VM 磁盘会扭曲结果，仅比较同等条件。分区是只读 GPT/MBR 查看器（EFI/MSR/Recovery、文件系统、可用空间、BitLocker 状态）：永不创建、删除、格式化或调整大小 - 更改应在验证备份后在 Windows 磁盘管理中进行。"),
                S("Diagnostics: RAM test guidance", "Chẩn đoán: hướng dẫn test RAM", "诊断：内存测试指南",
@"Hardware > Diagnostics > RAM Test Guidance explains when memory is suspect (random blue screens, crashing apps, corrupt archives, faults after adding sticks) and the trustworthy checks: Windows Memory Diagnostic (built in, schedules a restart - save work first) and MemTest86/MemTest86+ bootable USB from the official pages only. The in-Windows RAM stress is a smoke test; Windows cannot test the memory it stands on. Zero errors lowers suspicion without proving perfection; any error is conclusive - test one stick at a time, try another slot, disable overclock/XMP while diagnosing.",
@"Phần cứng > Chẩn đoán > Hướng dẫn test RAM giải thích khi nào nghi ngờ bộ nhớ (màn hình xanh ngẫu nhiên, ứng dụng sập, file nén hỏng, lỗi sau khi gắn thêm thanh) và cách kiểm tra đáng tin: Windows Memory Diagnostic (có sẵn, hẹn khởi động lại - lưu việc trước) và USB khởi động MemTest86/MemTest86+ chỉ từ trang chính thức. Test RAM trong Windows chỉ là kiểm tra nhanh; Windows không test được phần bộ nhớ nó đang đứng. Không lỗi làm giảm nghi ngờ chứ không chứng minh hoàn hảo; có lỗi là kết luận chắc chắn - test từng thanh một, thử khe khác, tắt ép xung/XMP khi chẩn đoán.",
@"硬件 > 诊断 > 内存测试指南说明何时怀疑内存（随机蓝屏、应用崩溃、压缩包损坏、加条后故障）以及可信检查：Windows 内存诊断（内置，安排重启 - 先保存工作）和仅从官方页面制作的 MemTest86/MemTest86+ 可启动 USB。Windows 内内存压力只是冒烟测试；Windows 无法测试它所站的内存。零错误降低嫌疑但不证明完美；任何错误都是确凿结论 - 逐条测试，换插槽，诊断时关闭超频/XMP。"),
            };
            map["deviceDriverTab"] = new[] {
                S("About Devices and Drivers", "Giới thiệu Thiết bị và Driver", "关于设备与驱动",
@"This workspace has five sub-tabs: Device Health (PnP), Driver Backup and Install, Wi-Fi Passwords and Backup, System Health and Admin Tools, and Printer & Print Spooler. A driver is the translator between Windows and a piece of hardware; Plug and Play (PnP) is the Windows system that detects devices, matches them to drivers by hardware IDs, and reports problem codes when that fails.

Golden rules: back up drivers before changing them, prefer the PC vendor then the chip vendor then Microsoft Catalog, verify installer signatures, create a restore point before install/remove, and change one driver at a time with a retest. Newest is not always best on older hardware; the driver that works and is supported beats a newer one that breaks sleep or Wi-Fi.",
@"Workspace này có năm sub-tab: Sức khỏe thiết bị (PnP), Sao lưu và Cài driver, Mật khẩu Wi-Fi và Sao lưu, Sức khỏe hệ thống và Công cụ quản trị, và Máy in & Print Spooler. Driver là người dịch giữa Windows và phần cứng; Plug and Play (PnP) là hệ thống Windows phát hiện thiết bị, khớp chúng với driver bằng hardware ID, và báo mã vấn đề khi việc đó thất bại.

Quy tắc vàng: sao lưu driver trước khi đổi, ưu tiên hãng PC rồi hãng chip rồi Microsoft Catalog, xác minh chữ ký trình cài, tạo điểm khôi phục trước cài/gỡ, và đổi một driver mỗi lần kèm test lại. Mới nhất không luôn tốt nhất trên phần cứng cũ; driver chạy được và được hỗ trợ thắng driver mới hơn làm hỏng ngủ hoặc Wi-Fi.",
@"本工作区有五个子标签：设备健康（PnP）、驱动备份与安装、Wi-Fi 密码与备份、系统健康与管理工具、打印机与打印后台处理程序。驱动是 Windows 与硬件之间的翻译；即插即用（PnP）是 Windows 检测设备、按硬件 ID 匹配驱动、失败时报告问题代码的系统。

黄金规则：更改前备份驱动，优先 PC 厂商、其次芯片厂商、再其次 Microsoft 目录，验证安装程序签名，安装/移除前创建还原点，一次改一个驱动并复测。最新不总对旧硬件最好；能工作且受支持的驱动胜过弄坏睡眠或 Wi-Fi 的新驱动。"),
                S("Device Health (PnP)", "Sức khỏe thiết bị (PnP)", "设备健康（PnP）",
@"Lists devices with their status; tick Show Errors / Warnings Only to cut noise. Refresh Devices re-reads state. Scan Hardware Changes asks Windows to re-detect devices - use after plugging hardware that did not appear. Open Device Manager jumps to the full Windows tool for properties, events and rollback.

How to read it: a problem device usually shows an error code; code 10 means cannot start, 28 means no driver installed, 43 means Windows stopped it after it reported problems - the exact text matters, so record it in the ticket. Disabled or not-connected devices are normal (docked vs undocked, old peripherals) and are not errors. Unknown device with a hardware ID is still identifiable: the VEN/DEV codes name vendor and device for finding the right driver.",
@"Liệt kê thiết bị với trạng thái; đánh dấu Chỉ hiện lỗi / cảnh báo để cắt nhiễu. Làm mới thiết bị đọc lại trạng thái. Quét thay đổi phần cứng yêu cầu Windows phát hiện lại thiết bị - dùng sau khi cắm phần cứng không xuất hiện. Mở Device Manager nhảy tới công cụ Windows đầy đủ cho thuộc tính, sự kiện và rollback.

Cách đọc: thiết bị có vấn đề thường hiện mã lỗi; mã 10 nghĩa là không khởi động được, 28 nghĩa là chưa cài driver, 43 nghĩa là Windows dừng nó sau khi nó báo vấn đề - văn bản chính xác quan trọng, nên ghi vào ticket. Thiết bị bị tắt hoặc không kết nối là bình thường (gắn dock hay không, ngoại vi cũ) và không phải lỗi. Thiết bị lạ với hardware ID vẫn nhận diện được: mã VEN/DEV nêu hãng và thiết bị để tìm driver đúng.",
@"列出设备及其状态；勾选仅显示错误/警告以减少噪声。刷新设备重读状态。扫描硬件更改让 Windows 重新检测设备——插入硬件未出现时使用。打开设备管理器跳转到完整的 Windows 工具，查看属性、事件和回滚。

如何解读：问题设备通常显示错误代码；代码 10 表示无法启动，28 表示未安装驱动，43 表示 Windows 在其报告问题后停止了它——确切文本重要，记录到工单。已禁用或未连接的设备是正常的（插坞与否、旧外设），不是错误。带硬件 ID 的未知设备仍可识别：VEN/DEV 代码指出厂商和设备，便于找对驱动。"),
                S("Driver Backup and Install (.inf, driver store)", "Sao lưu và Cài driver (.inf, kho driver)", "驱动备份与安装（.inf、驱动存储）",
@"Refresh Drivers lists installed driver packages. Backup All Drivers exports them (via pnputil) to a folder - do this before reinstalling Windows or major driver surgery, and keep the backup off the machine being rebuilt. Install from Folder installs .inf packages from a folder you choose; an .inf is the text setup file that tells Windows which files and registry settings a driver needs, and signed packages carry a catalog signature Windows verifies. Remove Selected OEM removes a third-party package from the driver store, the Windows repository of staged drivers.

Risks: installing the wrong or unsigned driver can break the device or, for storage/display, Windows startup. Removing a package still in use can leave a device driverless on next plug-in. A restore-point prompt appears before install/remove - accept it. Only install packages from sources you trust, and match architecture and Windows version.",
@"Làm mới driver liệt kê gói driver đã cài. Sao lưu mọi driver xuất chúng (qua pnputil) ra thư mục - làm điều này trước cài lại Windows hoặc phẫu thuật driver lớn, và giữ bản sao lưu ngoài máy đang dựng lại. Cài từ thư mục cài gói .inf từ thư mục bạn chọn; .inf là file thiết lập văn bản bảo Windows driver cần file và cài đặt registry nào, và gói đã ký mang chữ ký catalog Windows xác minh. Gỡ OEM đã chọn loại gói bên thứ ba khỏi kho driver, kho Windows của driver đã dàn dựng.

Rủi ro: cài driver sai hoặc không ký có thể làm hỏng thiết bị hoặc, với lưu trữ/hiển thị, khởi động Windows. Gỡ gói đang dùng có thể để thiết bị không driver lần cắm sau. Lời nhắc điểm khôi phục xuất hiện trước cài/gỡ - chấp nhận nó. Chỉ cài gói từ nguồn bạn tin, và khớp kiến trúc và phiên bản Windows.",
@"刷新驱动列出已安装的驱动包。备份所有驱动将其（通过 pnputil）导出到文件夹——重装 Windows 或大修驱动前做这件事，并把备份放在被重建机器之外。从文件夹安装会安装你所选文件夹中的 .inf 包；.inf 是文本安装文件，告诉 Windows 驱动需要哪些文件和注册表设置，已签名包带 Windows 验证的目录签名。移除所选 OEM 从驱动存储（Windows 暂存驱动的仓库）中删除第三方包。

风险：安装错误或未签名驱动可能弄坏设备，或对存储/显示而言弄坏 Windows 启动。移除仍在使用的包可能让设备下次插入时无驱动。安装/移除前会出现还原点提示——接受它。只安装你信任来源的包，并匹配架构和 Windows 版本。"),
                S("Driver backup & restore preview (pnputil)", "Xem trước sao lưu & khôi phục driver (pnputil)", "驱动备份与还原预览（pnputil）",
@"Backup All Drivers asks for confirmation, then exports every third-party package with the standard Windows tool pnputil /export-driver * into a dated folder and writes DriverBackupManifest.txt there (package, provider, class, DriverVer, catalog presence, file count and size) so the backup can be audited later. Install from Folder first scans and previews every .inf package it found - nothing is installed during the preview - then asks you to confirm that exact list, then offers a restore point, and only then runs pnputil /add-driver /subdirs /install. An empty folder stops with an honest message.

Theory: an INF is the text setup file naming the driver files, registry settings and hardware IDs; the signed catalog (.cat) lets Windows verify the package was not altered. The Driver Store is where Windows stages packages before binding them to devices. No third-party driver packs are downloaded or bundled here: restore only backups you made or trust, matching Windows version and architecture, because an old storage/display driver can prevent Windows from starting.",
@"Sao lưu mọi driver hỏi xác nhận, rồi xuất mọi gói bên thứ ba bằng công cụ chuẩn của Windows pnputil /export-driver * vào thư mục có ngày giờ và ghi DriverBackupManifest.txt tại đó (gói, nhà cung cấp, lớp, DriverVer, có catalog hay không, số file và dung lượng) để sau này kiểm tra bản sao lưu. Cài từ thư mục trước hết quét và xem trước mọi gói .inf tìm thấy - không cài gì trong lúc xem trước - rồi yêu cầu bạn xác nhận đúng danh sách đó, rồi đề nghị tạo điểm khôi phục, và chỉ sau đó mới chạy pnputil /add-driver /subdirs /install. Thư mục trống sẽ dừng với thông báo trung thực.

Lý thuyết: INF là file thiết lập văn bản nêu file driver, cài đặt registry và hardware ID; catalog đã ký (.cat) giúp Windows xác minh gói chưa bị sửa. Driver Store là nơi Windows dàn dựng gói trước khi gắn vào thiết bị. Không bộ driver bên thứ ba nào được tải hay đóng gói tại đây: chỉ khôi phục bản sao lưu bạn tự tạo hoặc tin cậy, khớp phiên bản Windows và kiến trúc, vì driver lưu trữ/hiển thị cũ có thể ngăn Windows khởi động.",
@"“备份所有驱动”先要求确认，然后用 Windows 标准工具 pnputil /export-driver * 将每个第三方包导出到带日期的文件夹，并在其中写入 DriverBackupManifest.txt（包、提供商、类、DriverVer、目录是否存在、文件数和大小），以便日后审计备份。“从文件夹安装”先扫描并预览找到的每个 .inf 包——预览期间不安装任何内容——然后要求你确认该确切列表，再提供创建还原点，之后才运行 pnputil /add-driver /subdirs /install。空文件夹会以如实消息停止。

理论：INF 是文本安装文件，列明驱动文件、注册表设置和硬件 ID；已签名目录（.cat）让 Windows 验证包未被篡改。驱动存储是 Windows 在将包绑定到设备前暂存包的地方。这里不下载或捆绑任何第三方驱动包：只还原你自己制作或信任的备份，并匹配 Windows 版本和架构，因为旧的存储/显示驱动可能阻止 Windows 启动。"),
                S("Finding drivers safely: Catalog, vendor, verify, run", "Tìm driver an toàn: Catalog, hãng, xác minh, chạy", "安全查找驱动：目录、厂商、验证、运行",
@"No drivers are bundled in this app, by design. Microsoft Catalog Search opens the official catalog search for the selected device; Official Vendor Page opens the vendor page. Install Guidance and Rollback Guidance explain the steps, including using Device Manager rollback when a new driver misbehaves and the previous one is still stored.

Verify Downloaded Installer checks the digital signature of a downloaded installer before you run it; Run Verified Installer runs only that verified file. Signature verification proves who published the file and that it was not altered since signing - it does not prove the driver suits your model, so still match model and version. Never download drivers from random driver-updater sites; they are a common malware and bundleware source. If a vendor installer offers extra software, decline the extras.",
@"Không driver nào đóng gói trong ứng dụng này, theo thiết kế. Tìm kiếm Microsoft Catalog mở tìm kiếm catalog chính thức cho thiết bị chọn; Trang hãng chính thức mở trang hãng. Hướng dẫn cài và Hướng dẫn rollback giải thích các bước, gồm dùng rollback Device Manager khi driver mới hư và driver trước còn lưu.

Xác minh trình cài đã tải kiểm tra chữ ký số của trình cài đã tải trước khi bạn chạy; Chạy trình cài đã xác minh chỉ chạy file đã xác minh đó. Xác minh chữ ký chứng minh ai xuất bản file và nó không bị đổi từ khi ký - nó không chứng minh driver hợp model của bạn, nên vẫn khớp model và phiên bản. Đừng bao giờ tải driver từ trang cập nhật driver ngẫu nhiên; chúng là nguồn mã độc và phần mềm kèm phổ biến. Nếu trình cài hãng mời phần mềm thêm, từ chối phần thêm.",
@"本应用按设计不捆绑任何驱动。Microsoft 目录搜索打开所选设备的官方目录搜索；官方厂商页面打开厂商页面。安装指导和回滚指导解释步骤，包括新驱动异常且旧驱动仍保存时使用设备管理器回滚。

验证已下载安装程序在运行前检查其数字签名；运行已验证安装程序只运行那个已验证文件。签名验证证明谁发布了文件且签署后未被篡改——它不证明驱动适合你的型号，所以仍要匹配型号和版本。永远不要从随机驱动更新站点下载驱动；它们是常见恶意软件和捆绑软件来源。如果厂商安装程序提供额外软件，拒绝附加项。"),
                S("Wi-Fi passwords and profile backup", "Mật khẩu Wi-Fi và sao lưu hồ sơ", "Wi-Fi 密码与配置文件备份",
@"Lists saved Wi-Fi profiles with authentication; Reveal Saved Wi-Fi Passwords shows stored passwords on screen. Use it to reconnect your own devices or document a network you manage. Anyone who can see the screen or the export learns the password, so reveal only when needed, never screenshot for public posts, and remember a shared password grants network access to whoever holds it.

Backup options, safest first:
• Export Encrypted Wi-Fi - encrypted export; tick Include passwords only if you intend to restore with passwords, and choose passphrase or DPAPI. DPAPI ties decryption to this PC and user account, convenient but useless after reinstall; a passphrase works anywhere if you remember it.
• Backup Plaintext XML (legacy) - profile XML that can contain the password in readable form. Treat the file as the password itself.
Restore Wi-Fi XML / Import Encrypted Wi-Fi brings profiles back, useful after reinstall. Importing a profile from someone else joins their network settings, including security type - only import trusted files.",
@"Liệt kê hồ sơ Wi-Fi đã lưu với xác thực; Hiện mật khẩu Wi-Fi đã lưu hiện mật khẩu đã lưu trên màn hình. Dùng để kết nối lại thiết bị của bạn hoặc ghi lại mạng bạn quản lý. Bất kỳ ai thấy màn hình hoặc bản xuất đều biết mật khẩu, nên chỉ hiện khi cần, không bao giờ chụp màn hình đăng công khai, và nhớ mật khẩu đã chia sẻ cấp quyền truy cập mạng cho người giữ nó.

Lựa chọn sao lưu, an toàn nhất trước:
• Xuất Wi-Fi mã hóa - xuất mã hóa; chỉ đánh dấu Gồm mật khẩu nếu bạn định khôi phục kèm mật khẩu, và chọn passphrase hoặc DPAPI. DPAPI gắn giải mã với PC và tài khoản người dùng này, tiện nhưng vô ích sau cài lại; passphrase chạy mọi nơi nếu bạn nhớ.
• Sao lưu XML dạng rõ (cũ) - XML hồ sơ có thể chứa mật khẩu dạng đọc được. Coi file như chính mật khẩu.
Khôi phục XML Wi-Fi / Nhập Wi-Fi mã hóa mang hồ sơ trở lại, hữu ích sau cài lại. Nhập hồ sơ từ người khác tham gia cài đặt mạng của họ, gồm loại bảo mật - chỉ nhập file tin cậy.",
@"列出已保存的 Wi-Fi 配置文件及认证；显示已保存 Wi-Fi 密码在屏幕上显示存储的密码。用它重新连接自己的设备或记录你管理的网络。任何能看到屏幕或导出的人都会知道密码，所以只在需要时显示，永远不要截图公开发布，并记住共享密码会给持有者网络访问权。

备份选项，最安全优先：
• 导出加密 Wi-Fi——加密导出；仅当打算带密码恢复时勾选包含密码，并选择口令或 DPAPI。DPAPI 把解密绑定到本机和用户账户，方便但重装后无用；口令只要记得，哪里都能用。
• 备份明文 XML（旧版）——配置文件 XML 可能以可读形式包含密码。把文件当作密码本身对待。
恢复 Wi-Fi XML / 导入加密 Wi-Fi 把配置文件带回，重装后有用。导入他人的配置文件会加入其网络设置，包括安全类型——只导入可信文件。"),
                S("System Health and Admin Tools", "Sức khỏe hệ thống và Công cụ quản trị", "系统健康与管理工具",
@"Run Health Check summarises component areas with status, summary and details. Below are shortcuts to Windows admin tools: Device Manager, Services, Event Viewer, Resource Monitor, System Info, DirectX Diag, Network Adapters, Programs and Features, and Group Policy. These open the real Windows tools; changes there are real system changes, so note what you alter.

Three repair shortcuts need care:
• SFC /scannow checks protected system files against known-good copies and repairs them. Safe first repair; it can take a while.
• DISM RestoreHealth repairs the Windows component store that SFC relies on, possibly downloading from Windows Update. Run DISM then SFC again if SFC reported unrepairable files.
• Reset Winsock and IP resets network catalogs and TCP/IP settings - restart required, static settings lost, VPN/antivirus filters may need reinstalling. Last resort, as in Network Quick Fix.
Group Policy exists only on Pro/Enterprise editions; its absence on Home is normal.",
@"Chạy kiểm tra sức khỏe tóm tắt khu vực thành phần với trạng thái, tóm tắt và chi tiết. Dưới là lối tắt tới công cụ quản trị Windows: Device Manager, Services, Event Viewer, Resource Monitor, System Info, DirectX Diag, Network Adapters, Programs and Features, và Group Policy. Chúng mở công cụ Windows thật; thay đổi ở đó là thay đổi hệ thống thật, nên ghi lại thứ bạn sửa.

Ba lối tắt sửa chữa cần cẩn thận:
• SFC /scannow kiểm tra file hệ thống được bảo vệ với bản tốt đã biết và sửa chúng. Sửa chữa đầu an toàn; có thể mất một lúc.
• DISM RestoreHealth sửa kho thành phần Windows mà SFC dựa vào, có thể tải từ Windows Update. Chạy DISM rồi SFC lại nếu SFC báo file không sửa được.
• Reset Winsock và IP reset danh mục mạng và cài đặt TCP/IP - cần khởi động lại, cài đặt tĩnh mất, bộ lọc VPN/antivirus có thể cần cài lại. Phương án cuối, như Sửa nhanh Mạng.
Group Policy chỉ có trên bản Pro/Enterprise; vắng mặt trên Home là bình thường.",
@"运行健康检查汇总组件区域的状态、摘要和详情。下方是 Windows 管理工具快捷方式：设备管理器、服务、事件查看器、资源监视器、系统信息、DirectX 诊断、网络适配器、程序和功能、组策略。它们打开真正的 Windows 工具；那里的更改是真实系统更改，所以记录你改了什么。

三个修复快捷方式需小心：
• SFC /scannow 把受保护系统文件与已知完好副本对比并修复。安全的首选修复；可能需要一段时间。
• DISM RestoreHealth 修复 SFC 依赖的 Windows 组件存储，可能从 Windows Update 下载。如果 SFC 报告无法修复的文件，先运行 DISM 再运行 SFC。
• 重置 Winsock 和 IP 重置网络目录和 TCP/IP 设置——需要重启，静态设置丢失，VPN/杀毒过滤可能需要重装。最后手段，如网络快速修复中所述。
组策略仅在 Pro/Enterprise 版存在；家庭版没有是正常的。"),
            };
        }
    }
}
