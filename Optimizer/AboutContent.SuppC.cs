namespace Optimizer {
    /// <summary>About sections for supplementary batch C. These are
    /// appended to the existing workspace About content by
    /// AboutContent.For (modernAppsTab -> Apps & Startup, pingerTab -> Network
    /// host, cleanerTab -> Utilities &amp; Files host), so each
    /// workspace still has exactly one global About tab.</summary>
    internal static partial class AboutContent {
        internal static AboutSection[] SuppCSectionsFor(string workspaceName)
        {
            if (workspaceName == "modernAppsTab") return new[] {
                S("Autoruns-lite (Apps & Startup)",
                  "Tự khởi động — Autoruns-lite (Ứng dụng & Khởi động)",
                  "自启动项 Autoruns-lite（应用与启动）",
                  "What it shows: every common place Windows starts something by itself - Run/RunOnce registry keys (per-user, machine-wide and 32-bit), the Startup folders, the Winlogon Shell/Userinit values, automatic services, scheduled tasks that trigger at logon or boot, boot/system/auto drivers, and browser extensions (Chrome, Edge, Firefox).\n\n" +
                  "What you can change: entries that are not protected can be disabled and re-enabled here. Nothing is deleted: Run keys and Startup-folder items use the same StartupApproved switch as Windows Settings, services switch between Automatic and Manual, and tasks use the official enable/disable switch. A backup line (time, entry, previous state) is written to autoruns-backup.log before every change.\n\n" +
                  "Safety gates: system, security, driver and browser-managed entries are read-only here, because disabling them can break sign-in, networking or protection. Machine-wide changes may need administrator rights; the page says so instead of failing silently. Each source is read separately with its own timeout, so one slow query never blocks the rest.\n\n" +
                  "Theory: these locations are called autostart extensibility points. The same list is what support checks first for slow sign-in and for suspicious persistence, which is why an unknown, unsigned entry deserves a closer look before it is disabled. Disabling autostart is not uninstalling: the program stays installed and can still be opened manually.",
                  "Hiển thị gì: mọi vị trí phổ biến Windows tự chạy chương trình - khóa registry Run/RunOnce (người dùng, toàn máy và 32-bit), thư mục Startup, giá trị Winlogon Shell/Userinit, dịch vụ tự động, tác vụ hẹn giờ chạy khi đăng nhập/khởi động, driver boot/system/auto, và tiện ích trình duyệt (Chrome, Edge, Firefox).\n\n" +
                  "Đổi được gì: mục không được bảo vệ có thể tắt và bật lại tại đây. Không xóa gì cả: khóa Run và mục thư mục Startup dùng cùng công tắc StartupApproved như Windows Settings, dịch vụ chuyển Tự động <-> Thủ công, tác vụ dùng công tắc bật/tắt chính thức. Trước mỗi thay đổi, một dòng sao lưu (thời gian, mục, trạng thái cũ) được ghi vào autoruns-backup.log.\n\n" +
                  "Cổng an toàn: mục hệ thống, bảo mật, driver và mục do trình duyệt quản lý chỉ đọc ở đây, vì tắt chúng có thể hỏng đăng nhập, mạng hoặc bảo vệ. Thay đổi toàn máy có thể cần quyền quản trị; trang sẽ báo rõ thay vì lỗi im lặng. Mỗi nguồn đọc riêng với thời gian chờ riêng, một truy vấn chậm không chặn các nguồn khác.\n\n" +
                  "Lý thuyết: các vị trí này gọi là điểm mở rộng tự khởi động (autostart extensibility points). Đây là danh sách hỗ trợ kiểm tra đầu tiên khi đăng nhập chậm và khi nghi ngờ phần mềm bám trụ, nên mục lạ không chữ ký cần xem kỹ trước khi tắt. Tắt tự khởi động khác gỡ cài đặt: chương trình vẫn còn và mở tay được.",
                  "显示什么：Windows 自动启动程序的所有常见位置 - Run/RunOnce 注册表项（当前用户、全机和 32 位）、启动文件夹、Winlogon Shell/Userinit 值、自动服务、登录/启动时触发的计划任务、boot/system/auto 驱动，以及浏览器扩展（Chrome、Edge、Firefox）。\n\n" +
                  "可更改什么：未受保护的条目可在此禁用并重新启用。不会删除任何内容：Run 项和启动文件夹条目使用与 Windows 设置相同的 StartupApproved 开关，服务在“自动/手动”间切换，任务使用官方启用/禁用开关。每次更改前都会向 autoruns-backup.log 写入备份记录（时间、条目、原状态）。\n\n" +
                  "安全门：系统、安全、驱动和浏览器管理的条目在此为只读，因为禁用它们可能破坏登录、网络或防护。全机更改可能需要管理员权限；页面会明确提示而非静默失败。每个来源单独读取并有各自超时，一个慢查询不会阻塞其余来源。\n\n" +
                  "原理：这些位置称为自启动扩展点。支持人员排查登录缓慢和可疑驻留时首先检查此列表，因此未知、无签名的条目应在禁用前仔细核查。禁用自启动不等于卸载：程序仍保留，可手动打开。")
            };
            if (workspaceName == "pingerTab") return new[] {
                S("Wi-Fi analyzer (Network)",
                  "Phân tích Wi-Fi xung quanh (Mạng)",
                  "Wi-Fi 分析（网络）",
                  "What it shows: surrounding Wi-Fi networks (IEEE 802.11) with SSID, signal strength, channel, band/radio type, security (WPA2/WPA3 and friends) and how many access points share the name. Weak security (open, WEP, original WPA) is flagged.\n\n" +
                  "Channel advice: on 2.4 GHz only channels 1, 6 and 11 do not overlap, so the score counts nearby channels too, weighted by signal strength. On 5 GHz channels do not overlap, so only same-channel networks count. The least congested channel is suggested; you set it on your own router or access point - this page never changes anything and stores no history.\n\n" +
                  "Limits: results depend on the Wi-Fi adapter and driver; a virtual machine without Wi-Fi honestly shows no networks. Signal percent is the driver's estimate, not a calibrated RSSI in dBm. Hidden networks may appear without a name. Detailed BSSID data stays in Network > Monitor.",
                  "Hiển thị gì: các mạng Wi-Fi xung quanh (IEEE 802.11) với SSID, cường độ sóng, kênh, băng tần/chuẩn radio, bảo mật (WPA2/WPA3...) và số điểm phát trùng tên. Bảo mật yếu (mở, WEP, WPA đời đầu) được đánh dấu cảnh báo.\n\n" +
                  "Gợi ý kênh: ở 2.4 GHz chỉ kênh 1, 6, 11 không chồng nhau, nên điểm nghẽn tính cả kênh lân cận, trọng số theo cường độ sóng. Ở 5 GHz kênh không chồng, chỉ tính mạng cùng kênh. Trang gợi ý kênh ít trùng nhất; bạn tự đặt trên router/điểm phát của mình - trang này không thay đổi gì và không lưu lịch sử.\n\n" +
                  "Giới hạn: kết quả phụ thuộc card Wi-Fi và driver; máy ảo không có Wi-Fi sẽ hiện không có mạng, đúng thực tế. Phần trăm sóng là ước lượng của driver, không phải RSSI chuẩn dBm. Mạng ẩn có thể hiện không tên. Chi tiết BSSID ở Mạng > Giám sát.",
                  "显示什么：周边 Wi-Fi 网络（IEEE 802.11）的 SSID、信号强度、信道、频段/无线标准、安全性（WPA2/WPA3 等）以及同名接入点数量。弱安全性（开放、WEP、初代 WPA）会被标记。\n\n" +
                  "信道建议：2.4 GHz 只有 1、6、11 信道互不重叠，因此评分也计入相邻信道并按信号强度加权。5 GHz 信道不重叠，只计同信道网络。页面建议最不拥堵的信道；请在自己的路由器/接入点上设置 - 本页不更改任何设置，也不保存历史。\n\n" +
                  "限制：结果取决于 Wi-Fi 网卡和驱动；没有 Wi-Fi 的虚拟机如实显示无网络。信号百分比是驱动的估计值，并非校准的 dBm RSSI。隐藏网络可能无名称。BSSID 详情见“网络 > 监控”。")
            };
            if (workspaceName == "cleanerTab") return new[] {
                S("Fast file search (Utilities & Files)",
                  "Tìm file nhanh (Tiện ích & Tệp)",
                  "快速文件搜索（实用工具与文件）",
                  "What it does: searches file names inside a folder you choose. Matching ignores accents and case, so 'bao cao' finds 'Báo cáo'. Filters: extension, size range and modified date. Double-click a result (or Open location) to show it in Explorer; Copy path puts the full path on the clipboard.\n\n" +
                  "Honest limits: this is a limited live scan, not an index. No background indexing service is installed, searching a whole drive can take a while, results stop at 500 (narrow the filters), folders without permission are skipped and counted, and links/junctions are never followed so the scan cannot loop. Cancel works at any time. Content inside files is not searched - only names and metadata.\n\n" +
                  "Theory: an indexed search (like Windows Search) pre-builds a catalog and answers instantly but costs disk, CPU and freshness; a direct scan is always current and needs no service, at the price of walking the folder tree each time. For helpdesk work - find that log, installer or document - the direct scan is the safer trade-off.",
                  "Làm gì: tìm tên file trong thư mục bạn chọn. So khớp bỏ qua dấu và hoa/thường, nên 'bao cao' tìm thấy 'Báo cáo'. Lọc theo phần mở rộng, khoảng dung lượng và ngày sửa. Nhấp đúp kết quả (hoặc Mở vị trí) để hiện trong Explorer; Sao chép đường dẫn đưa đường dẫn đầy đủ vào clipboard.\n\n" +
                  "Giới hạn trung thực: đây là quét trực tiếp có giới hạn, không phải chỉ mục. Không cài dịch vụ lập chỉ mục nền, tìm cả ổ có thể lâu, kết quả dừng ở 500 (hãy lọc hẹp hơn), thư mục không có quyền bị bỏ qua và được đếm, liên kết/junction không bao giờ bị đi theo nên không lặp vòng. Hủy được bất cứ lúc nào. Không tìm nội dung trong file - chỉ tên và siêu dữ liệu.\n\n" +
                  "Lý thuyết: tìm kiếm có chỉ mục (như Windows Search) dựng sẵn danh mục và trả lời tức thì nhưng tốn đĩa, CPU và độ tươi dữ liệu; quét trực tiếp luôn mới nhất và không cần dịch vụ, đổi lại phải đi qua cây thư mục mỗi lần. Với việc helpdesk - tìm file log, bộ cài hay tài liệu - quét trực tiếp là lựa chọn an toàn hơn.",
                  "功能：在所选文件夹中搜索文件名。匹配忽略声调和大小写，因此“bao cao”可找到“Báo cáo”。可按扩展名、大小范围和修改日期过滤。双击结果（或“打开位置”）在资源管理器中显示；“复制路径”将完整路径放入剪贴板。\n\n" +
                  "诚实限制：这是有限的实时扫描，不是索引。不安装后台索引服务，搜索整个驱动器可能较慢，结果上限 500 条（请缩小过滤条件），无权限文件夹会被跳过并计数，永不跟随链接/联接点因此不会循环。随时可取消。不搜索文件内容 - 仅名称和元数据。\n\n" +
                  "原理：索引搜索（如 Windows 搜索）预先建立目录、响应即时，但消耗磁盘、CPU 且数据可能过期；直接扫描始终最新且无需服务，代价是每次遍历文件夹树。对于 helpdesk 工作 - 找日志、安装包或文档 - 直接扫描是更安全的取舍。")
            };
            return null;
        }
    }
}
