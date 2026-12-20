using System.Collections.Generic;

namespace Optimizer {
    internal static partial class AboutContent {
        static void AddHardening(Dictionary<string, AboutSection[]> map) {
            map["universalTab"] = new[] {
                S("About General tweaks", "Giới thiệu Tinh chỉnh chung", "关于通用调整",
@"This workspace collects everyday Windows settings as switches: privacy, performance and gaming, File Explorer and interface, security and Defender related features, Windows Update and maintenance, and system options. It is meant for quick, reversible helpdesk adjustments on one PC, not for enforcing company policy on many PCs (that is what Group Policy or MDM such as Intune is for).

How to read a switch:
• ON means the feature is enabled in Windows right now; OFF means it is disabled. The catalog reads the real Windows state each time, it does not trust a value saved by this app.
• Managed means Group Policy or MDM controls the setting, so changing it here will not stick. Unsupported means this Windows edition or build does not have it. Unknown means the state could not be determined.
• Each item shows a risk level (Low, Medium, High), whether administrator rights are needed, and whether a restart of Windows or Explorer is needed. Hover an item to read what it does and its caution before you switch it.

Safety rule: change one thing at a time, note what you changed, and test the user's real work afterwards. If something breaks, switch it back or use History & Recovery (Restore & Undo).",
@"Khu vực này tập hợp các cài đặt Windows hằng ngày thành công tắc: riêng tư, hiệu năng và gaming, File Explorer và giao diện, bảo mật và Defender, Windows Update và bảo trì, cùng các tùy chọn hệ thống. Mục đích là chỉnh nhanh, có thể quay lui trên một máy, không phải ép chính sách công ty lên nhiều máy (việc đó thuộc về Group Policy hoặc MDM như Intune).

Cách đọc một công tắc:
• BẬT nghĩa là tính năng đang bật thật trong Windows; TẮT nghĩa là đang tắt. Danh mục đọc trạng thái Windows thực tế mỗi lần, không tin giá trị ứng dụng đã lưu.
• Managed nghĩa là Group Policy hoặc MDM đang quản lý, đổi tại đây sẽ không giữ được. Unsupported nghĩa là bản Windows này không có tính năng đó. Unknown nghĩa là chưa xác định được trạng thái.
• Mỗi mục có mức rủi ro (Thấp, Trung bình, Cao), có cần quyền quản trị hay không, và có cần khởi động lại Windows hay Explorer hay không. Di chuột lên mục để đọc giải thích và lưu ý trước khi gạt.

Quy tắc an toàn: mỗi lần chỉ đổi một thứ, ghi lại đã đổi gì, rồi kiểm tra công việc thật của người dùng. Nếu hỏng, gạt lại hoặc dùng Lịch sử & Khôi phục (Restore & Undo).",
@"此工作区将日常 Windows 设置汇集为开关：隐私、性能与游戏、文件资源管理器与界面、安全与 Defender 相关功能、Windows Update 与维护，以及系统选项。它用于在一台电脑上快速、可撤销的服务台调整，而不是向多台电脑强制执行公司策略（那是组策略或 Intune 等 MDM 的工作）。

如何读懂开关：
• 开表示该功能此刻在 Windows 中已启用；关表示已禁用。目录每次都读取真实的 Windows 状态，不依赖本应用保存的值。
• Managed 表示由组策略或 MDM 控制，在此更改不会生效。Unsupported 表示此 Windows 版本或内部版本没有该功能。Unknown 表示无法确定状态。
• 每项都显示风险等级（低、中、高）、是否需要管理员权限、是否需要重启 Windows 或资源管理器。切换前先将鼠标悬停在项目上，阅读其作用和注意事项。

安全规则：一次只改一项，记下改了什么，然后测试用户的实际工作。如出现问题，改回原状或使用“历史与恢复”（Restore & Undo）。"),
                S("Privacy & Telemetry", "Riêng tư & Telemetry", "隐私与遥测",
@"These switches reduce data Windows and apps send or show: Advertising ID, Consumer Features (suggested apps), Windows Recall snapshots (Windows 11 24H2+ Copilot+ PCs), Copilot, Search Highlights, web search in taskbar Search, Start menu suggestions, Widgets / News, Windows Tips, suggested content in Settings, and notifications (toasts).

What it means in practice:
• Turning these OFF usually improves privacy and reduces distractions, with low risk. It does not stop all telemetry: Windows still sends required diagnostic data depending on edition and policy, and turning off a suggestion is not the same as removing the underlying service.
• Recall is different: it periodically snapshots the screen so you can search your past activity. That is convenient but sensitive on a work PC with customer data, so many organizations disable it by policy.
• Notifications OFF can hide meeting reminders, security alerts and update prompts. Prefer fixing one noisy app instead of silencing everything.

Standards view: this supports ISO/IEC 27001:2022 Annex A control 8.10 (information deletion is not this), more directly 5.34 privacy and protection of personally identifiable information and 8.9 configuration management. It is a local configuration choice, not proof of compliance.",
@"Các công tắc này giảm dữ liệu Windows và ứng dụng gửi đi hoặc hiển thị: ID quảng cáo, Consumer Features (ứng dụng gợi ý), ảnh chụp Windows Recall (máy Copilot+ Windows 11 24H2+), Copilot, Search Highlights, tìm kiếm web trong Search taskbar, gợi ý Start menu, Widgets / Tin tức, Windows Tips, nội dung gợi ý trong Settings, và thông báo (toast).

Ý nghĩa thực tế:
• TẮT các mục này thường tăng riêng tư và giảm phiền nhiễu, rủi ro thấp. Nó không tắt toàn bộ telemetry: Windows vẫn gửi dữ liệu chẩn đoán bắt buộc tùy bản Windows và chính sách, và tắt gợi ý không giống gỡ bỏ dịch vụ bên dưới.
• Recall khác biệt: nó chụp màn hình định kỳ để bạn tìm lại hoạt động cũ. Tiện nhưng nhạy cảm trên máy công việc chứa dữ liệu khách hàng, nên nhiều tổ chức tắt bằng chính sách.
• TẮT thông báo có thể ẩn nhắc họp, cảnh báo bảo mật và nhắc cập nhật. Nên sửa một ứng dụng gây ồn thay vì tắt tất cả.

Góc nhìn chuẩn: việc này hỗ trợ ISO/IEC 27001:2022 Phụ lục A kiểm soát 5.34 (riêng tư và bảo vệ thông tin định danh cá nhân) và 8.9 (quản lý cấu hình). Đây là lựa chọn cấu hình cục bộ, không phải bằng chứng tuân thủ.",
@"这些开关减少 Windows 和应用发送或显示的数据：广告 ID、Consumer Features（建议的应用）、Windows Recall 快照（Windows 11 24H2+ Copilot+ 电脑）、Copilot、Search Highlights、任务栏搜索中的网络搜索、开始菜单建议、小组件/新闻、Windows 提示、设置中的建议内容，以及通知（toast）。

实际含义：
• 关闭这些通常能提升隐私、减少干扰，风险较低。但它不会停止全部遥测：Windows 仍会根据版本和策略发送必需的诊断数据，关闭建议也不等于移除底层服务。
• Recall 不同：它定期截取屏幕，以便搜索过去的活动。这很方便，但在含客户数据的工作电脑上很敏感，因此许多组织用策略将其禁用。
• 关闭通知可能隐藏会议提醒、安全警报和更新提示。最好只处理那个吵闹的应用，而不是全部静音。

标准视角：这支持 ISO/IEC 27001:2022 附录 A 控制 5.34（隐私与个人可识别信息保护）和 8.9（配置管理）。这是本地配置选择，不是合规证明。"),
                S("Performance & Gaming", "Hiệu năng & Gaming", "性能与游戏",
@"Items here include Startup apps (guidance only), transparency effects, visual effects preset, Hardware-accelerated GPU scheduling (HAGS), High Performance and Ultimate Performance power plans, background apps, Game Mode, Xbox Game Bar, Game DVR / background recording, and Fast Startup.

How to use them well:
• Measure first. A slow PC is more often a full disk, failing drive, too little RAM, or one heavy startup app than a visual effect. Turning off transparency rarely fixes a real performance complaint.
• HAGS and power plans can help some games and hurt others, and High/Ultimate Performance uses more power and heat, which shortens laptop battery life. HAGS needs a supported GPU and driver and a restart.
• Game DVR background recording continuously uses disk and GPU; turning it OFF is a common, safe gaming tweak. Game Mode and Game Bar are usually harmless to leave ON.
• Fast Startup is a hybrid shutdown that can cause odd driver, update and dual-boot problems, and can confuse disk checks. Turning it OFF makes shutdown slower but cleaner, which helpdesks often prefer.

Risk is mostly Medium: expect side effects (battery, heat, missing overlay or recording), not data loss. Change, restart if asked, then re-test the same workload.",
@"Các mục gồm Ứng dụng khởi động (chỉ hướng dẫn), hiệu ứng trong suốt, preset hiệu ứng hình ảnh, Lập lịch GPU phần cứng (HAGS), kế hoạch nguồn High Performance và Ultimate Performance, ứng dụng chạy nền, Game Mode, Xbox Game Bar, Game DVR / ghi hình nền, và Khởi động nhanh (Fast Startup).

Dùng cho đúng:
• Đo trước đã. Máy chậm thường do ổ đĩa đầy, ổ sắp hỏng, thiếu RAM, hoặc một ứng dụng khởi động nặng, hơn là do hiệu ứng hình ảnh. Tắt trong suốt hiếm khi sửa được phàn nàn hiệu năng thật.
• HAGS và kế hoạch nguồn có thể giúp game này nhưng hại game khác, và High/Ultimate Performance tốn điện, nóng hơn, giảm pin laptop. HAGS cần GPU và driver hỗ trợ, và cần khởi động lại.
• Game DVR ghi hình nền liên tục dùng đĩa và GPU; TẮT nó là tinh chỉnh gaming phổ biến, an toàn. Game Mode và Game Bar thường để BẬT cũng không sao.
• Fast Startup là tắt máy lai, có thể gây lỗi driver, cập nhật, dual-boot và làm khó kiểm tra đĩa. TẮT nó thì tắt máy chậm hơn nhưng sạch hơn, helpdesk thường thích vậy.

Rủi ro chủ yếu Trung bình: hãy chờ tác dụng phụ (pin, nóng, mất overlay hoặc ghi hình), không phải mất dữ liệu. Đổi xong, khởi động lại nếu được yêu cầu, rồi kiểm tra lại cùng tác vụ.",
@"这里包括启动应用（仅指导）、透明效果、视觉效果预设、硬件加速 GPU 调度（HAGS）、高性能与卓越性能电源计划、后台应用、游戏模式、Xbox Game Bar、Game DVR/后台录制，以及快速启动。

正确用法：
• 先测量。电脑慢更常见的原因是磁盘已满、硬盘故障、内存不足，或某个启动应用太重，而不是视觉效果。关闭透明效果很少能解决真正的性能问题。
• HAGS 和电源计划可能帮助某些游戏、损害另一些游戏；高性能/卓越性能更耗电、更热，会缩短笔记本续航。HAGS 需要受支持的 GPU 和驱动，并需重启。
• Game DVR 后台录制持续占用磁盘和 GPU；关闭它是很常见、安全的游戏调整。游戏模式和 Game Bar 通常保持开启也无妨。
• 快速启动是混合关机，可能引起驱动、更新和双系统问题，也会干扰磁盘检查。关闭后关机更慢但更干净，服务台通常更喜欢这样。

风险多为中等：要预期副作用（续航、发热、失去叠加层或录制），而不是数据丢失。更改后如提示则重启，再用同一工作负载复测。"),
                S("File Explorer & UI", "File Explorer & Giao diện", "文件资源管理器与界面",
@"These switches change what Explorer shows: file extensions, hidden files, classic context menu (Windows 11), thumbnails, recent files in Explorer/Start, and the desktop version watermark.

Why helpdesks care:
• Show file extensions is a security habit, not just cosmetics. With extensions visible, invoice.pdf.exe is obviously a program, not a PDF. Many phishing and malware lures rely on the extension being hidden. Consider leaving this ON for everyone.
• Show hidden files helps troubleshooting, but also exposes system folders a beginner can delete by accident. Turn it ON for the task, then consider turning it back OFF for a non-technical user.
• Recent files OFF improves privacy on a shared PC, at the cost of convenience. Thumbnails OFF can speed up folders with many images or a slow network drive, but makes photo work harder.
• Classic context menu restores the full Windows 10 style right-click menu on Windows 11. It needs an Explorer restart and may change again after a Windows feature update.

Most of these need Explorer to restart before you see the effect; that is normal and does not close your documents, but open Explorer windows will refresh.",
@"Các công tắc này đổi thứ Explorer hiển thị: phần mở rộng file, file ẩn, menu chuột phải cổ điển (Windows 11), ảnh thu nhỏ, file gần đây trong Explorer/Start, và watermark phiên bản trên desktop.

Vì sao helpdesk quan tâm:
• Hiện phần mở rộng file là thói quen bảo mật, không chỉ thẩm mỹ. Khi thấy phần mở rộng, invoice.pdf.exe rõ ràng là chương trình, không phải PDF. Nhiều mồi phishing và mã độc dựa vào việc ẩn phần mở rộng. Hãy cân nhắc để BẬT cho mọi người.
• Hiện file ẩn giúp sửa lỗi, nhưng cũng lộ thư mục hệ thống mà người mới có thể xóa nhầm. BẬT cho công việc, rồi cân nhắc TẮT lại cho người dùng không rành kỹ thuật.
• TẮT file gần đây tăng riêng tư trên máy dùng chung, đổi lại kém tiện. TẮT ảnh thu nhỏ có thể nhanh hơn với thư mục nhiều ảnh hoặc ổ mạng chậm, nhưng làm việc với ảnh khó hơn.
• Menu cổ điển khôi phục menu chuột phải đầy đủ kiểu Windows 10 trên Windows 11. Cần khởi động lại Explorer và có thể đổi lại sau bản cập nhật tính năng của Windows.

Hầu hết cần khởi động lại Explorer mới thấy hiệu quả; đó là bình thường, không đóng tài liệu của bạn, nhưng cửa sổ Explorer đang mở sẽ làm mới.",
@"这些开关改变资源管理器显示的内容：文件扩展名、隐藏文件、经典右键菜单（Windows 11）、缩略图、资源管理器/开始中的最近文件，以及桌面版本水印。

服务台为何关心：
• 显示文件扩展名是安全习惯，不只是外观。显示扩展名后，invoice.pdf.exe 明显是程序而非 PDF。许多钓鱼和恶意软件诱饵依赖隐藏扩展名。建议对所有人保持开启。
• 显示隐藏文件有助于排障，但也会暴露新手可能误删的系统文件夹。为任务开启后，对不熟悉技术的用户可考虑再关闭。
• 关闭最近文件可提升共享电脑的隐私，代价是便利性。关闭缩略图可加快图片很多的文件夹或慢速网络驱动器，但让照片工作更难。
• 经典右键菜单在 Windows 11 上恢复完整的 Windows 10 风格菜单。需要重启资源管理器，Windows 功能更新后也可能再次变化。

多数需要重启资源管理器才能看到效果；这很正常，不会关闭你的文档，但打开的资源管理器窗口会刷新。"),
                S("Security, Defender, Update & maintenance", "Bảo mật, Defender, Cập nhật & bảo trì", "安全、Defender、更新与维护",
@"This group is the sensitive part of General: Defender real-time protection and exclusions (status/guidance), Remote Desktop host, Remote Assistance, Network Discovery, File and Printer Sharing, Windows Sandbox, Hyper-V, WSL, Developer Mode, USB storage access, plus Pause Windows Update (7 days), metered connection, auto-restart after update, driver updates via Windows Update, proxy auto-detection (WPAD), and Storage Sense.

Read these as attack-surface switches. Attack surface means everything an attacker can reach: a listening Remote Desktop, a shared folder, a USB stick, an unpatched Windows.
• Never turn OFF Defender real-time protection to make an install succeed. If a file is blocked, verify its source and hash, and use a narrow, temporary exclusion only with a recorded reason. Exclusions are a favourite malware hiding place.
• Remote Desktop, Remote Assistance, sharing and Network Discovery should be OFF unless there is a named business need, a strong password or MFA, and ideally a VPN or firewall restriction. Turning them ON 'just in case' is how ransomware spreads between PCs.
• USB storage OFF can stop data theft and USB malware, but will also block legitimate work; agree it with the user first.
• Pausing updates or marking a connection metered delays security patches. That maps to ISO/IEC 27001:2022 Annex A 8.8 (technical vulnerabilities) and 8.13 (backup) thinking: a short, dated pause for a known bad update is reasonable; an indefinite pause is an unmanaged risk. Storage Sense can delete old Downloads if configured that way, so check its schedule.

High-risk items here need administrator rights and a second thought. Prefer the CIS Benchmark workspace for measured hardening, and this group for a single, understood change.",
@"Nhóm này là phần nhạy cảm của Chung: bảo vệ thời gian thực và loại trừ của Defender (trạng thái/hướng dẫn), Remote Desktop máy chủ, Remote Assistance, Network Discovery, Chia sẻ File và Máy in, Windows Sandbox, Hyper-V, WSL, Developer Mode, truy cập lưu trữ USB, cùng Tạm dừng Windows Update (7 ngày), kết nối metered, tự khởi động lại sau cập nhật, cập nhật driver qua Windows Update, tự phát hiện proxy (WPAD), và Storage Sense.

Hãy đọc chúng như công tắc bề mặt tấn công. Bề mặt tấn công là mọi thứ kẻ tấn công chạm tới được: Remote Desktop đang lắng nghe, thư mục chia sẻ, USB, Windows chưa vá.
• Không bao giờ TẮT bảo vệ thời gian thực Defender để cài đặt thành công. Nếu file bị chặn, kiểm tra nguồn và mã băm, và chỉ dùng loại trừ hẹp, tạm thời kèm lý do ghi lại. Loại trừ là nơi mã độc thích ẩn.
• Remote Desktop, Remote Assistance, chia sẻ và Network Discovery nên TẮT trừ khi có nhu cầu công việc nêu rõ, mật khẩu mạnh hoặc MFA, và lý tưởng là giới hạn bằng VPN hoặc tường lửa. BẬT 'phòng khi cần' là cách ransomware lan giữa các máy.
• TẮT lưu trữ USB có thể chặn trộm dữ liệu và mã độc USB, nhưng cũng chặn công việc hợp lệ; hãy thỏa thuận với người dùng trước.
• Tạm dừng cập nhật hoặc đặt metered làm chậm bản vá bảo mật. Điều này liên quan ISO/IEC 27001:2022 Phụ lục A 8.8 (lỗ hổng kỹ thuật): tạm dừng ngắn, có ngày, vì bản cập nhật lỗi đã biết là hợp lý; tạm dừng vô hạn là rủi ro không quản lý. Storage Sense có thể xóa Downloads cũ nếu cấu hình vậy, hãy kiểm tra lịch của nó.

Mục rủi ro Cao ở đây cần quyền quản trị và suy nghĩ lần hai. Ưu tiên khu vực CIS Benchmark cho tăng cường bảo mật có đo lường, và nhóm này cho một thay đổi đơn lẻ, đã hiểu rõ.",
@"这一组是“通用”中敏感的部分：Defender 实时保护与排除项（状态/指导）、远程桌面主机、远程协助、网络发现、文件和打印机共享、Windows 沙盒、Hyper-V、WSL、开发人员模式、USB 存储访问，以及暂停 Windows Update（7 天）、按流量计费连接、更新后自动重启、通过 Windows Update 更新驱动、代理自动检测（WPAD）和存储感知。

把它们看作攻击面开关。攻击面是攻击者能触及的一切：正在监听的远程桌面、共享文件夹、U 盘、未打补丁的 Windows。
• 切勿为了安装成功而关闭 Defender 实时保护。若文件被拦截，核实其来源和哈希，仅在记录理由后使用狭窄、临时的排除。排除项是恶意软件最喜欢的藏身处。
• 远程桌面、远程协助、共享和网络发现应保持关闭，除非有明确的业务需求、强密码或 MFA，理想情况下还有 VPN 或防火墙限制。“以防万一”开启正是勒索软件在电脑间传播的方式。
• 关闭 USB 存储可阻止数据窃取和 USB 恶意软件，但也会阻碍正当工作；先与用户达成一致。
• 暂停更新或设为按流量计费会延迟安全补丁。这对应 ISO/IEC 27001:2022 附录 A 8.8（技术漏洞）：因已知问题更新而短期、有日期地暂停是合理的；无限期暂停是未管理的风险。存储感知若如此配置可删除旧的下载文件，请检查其计划。

这里的高风险项需要管理员权限和三思。优先用 CIS Benchmark 工作区做可测量的加固，用这一组做单个、已理解的更改。"),
                S("System & power-user options", "Hệ thống & tùy chọn power user", "系统与高级用户选项",
@"System items include Clipboard History (Win+V), Long Paths (Win32), and OneDrive auto-start.

• Clipboard History is convenient, but copied passwords and one-time codes stay in history until cleared. On a shared or sensitive PC, consider turning it OFF, and teach users to clear it (Win+V, then clear all) after copying a secret. This is a small example of ISO/IEC 27001:2022 Annex A 8.24 (cryptography) and 5.17 (authentication information) hygiene: secrets should live as briefly as possible.
• Long Paths removes the old 260-character path limit for apps that support it. It helps developers and deep folder structures, needs administrator rights and a restart, and does not fix apps that still use the old limit.
• OneDrive auto-start OFF only stops it starting at sign-in; files stop syncing until OneDrive is opened again. Warn the user, or they may think files are backed up when they are not. That is an 8.13 backup risk created by a 'performance' tweak.

General lesson: a tweak is never only cosmetic. Ask what data, security control, or user expectation it touches before switching.",
@"Mục hệ thống gồm Lịch sử Clipboard (Win+V), Long Paths (Win32), và OneDrive tự khởi động.

• Lịch sử Clipboard tiện, nhưng mật khẩu và mã một lần đã copy còn ở đó đến khi xóa. Trên máy dùng chung hoặc nhạy cảm, cân nhắc TẮT, và dạy người dùng xóa (Win+V, rồi xóa tất cả) sau khi copy bí mật. Đây là ví dụ nhỏ về vệ sinh ISO/IEC 27001:2022 Phụ lục A 8.24 (mật mã) và 5.17 (thông tin xác thực): bí mật nên tồn tại càng ngắn càng tốt.
• Long Paths bỏ giới hạn đường dẫn 260 ký tự cũ cho ứng dụng hỗ trợ. Nó giúp lập trình viên và thư mục sâu, cần quyền quản trị và khởi động lại, và không sửa ứng dụng vẫn dùng giới hạn cũ.
• TẮT OneDrive tự khởi động chỉ dừng nó chạy khi đăng nhập; file ngừng đồng bộ đến khi mở OneDrive lại. Hãy cảnh báo người dùng, kẻo họ tưởng file đã sao lưu trong khi chưa. Đó là rủi ro sao lưu 8.13 do một tinh chỉnh 'hiệu năng' tạo ra.

Bài học chung: tinh chỉnh không bao giờ chỉ là thẩm mỹ. Hãy hỏi nó chạm tới dữ liệu, kiểm soát bảo mật, hay kỳ vọng người dùng nào trước khi gạt.",
@"系统项包括剪贴板历史（Win+V）、长路径（Win32）和 OneDrive 自动启动。

• 剪贴板历史很方便，但复制的密码和一次性代码会留在历史中直到清除。在共享或敏感电脑上，考虑关闭它，并教用户复制秘密后清除（Win+V，然后全部清除）。这是 ISO/IEC 27001:2022 附录 A 8.24（密码学）和 5.17（身份验证信息）卫生的小例子：秘密应尽可能短暂存在。
• 长路径为支持它的应用移除旧的 260 字符路径限制。它帮助开发人员和深层文件夹结构，需要管理员权限和重启，但不能修复仍用旧限制的应用。
• 关闭 OneDrive 自动启动只是阻止它在登录时启动；文件会停止同步，直到再次打开 OneDrive。要提醒用户，否则他们可能以为文件已备份其实没有。这是由“性能”调整造成的 8.13 备份风险。

普遍教训：调整从来不只是外观。切换前先问它触及什么数据、安全控制或用户期望。"),
                S("Reading state, risk and rollback", "Đọc trạng thái, rủi ro và quay lui", "读取状态、风险与回滚",
@"Before changing anything here, use this checklist:
• Refresh live state, then read the item hover: what it does, caution, supported Windows, admin/restart/Explorer needs, and risk level.
• If the switch is disabled and muted, it cannot be changed here (managed by policy, unsupported edition, or status-only with a Guide button). Do not fight policy with registry edits on a managed PC; escalate to whoever owns the policy.
• For Medium or High risk, create a restore point first when offered, and write down the old state. A restore point is not a backup of user files.
• After switching, the app re-reads Windows to verify. If the state snaps back, Group Policy, MDM, or another tool is overriding you.
• Restart or sign out if the item says so; many tweaks only apply then, so 'it did nothing' often means 'not yet'.

Rollback paths, safest first: switch the same item back; use Undo History in History & Recovery for recorded changes; use Global Restore Defaults for a broad reset of legacy tweaks; use a System Restore Point for system-wide damage. None of these replaces a real backup of documents (ISO/IEC 27001:2022 Annex A 8.13).",
@"Trước khi đổi bất cứ thứ gì ở đây, dùng danh sách này:
• Làm mới trạng thái thực tế, rồi đọc hover của mục: nó làm gì, lưu ý, Windows hỗ trợ, nhu cầu admin/khởi động lại/Explorer, và mức rủi ro.
• Nếu công tắc bị vô hiệu và mờ, nó không đổi được tại đây (chính sách quản lý, bản Windows không hỗ trợ, hoặc chỉ xem trạng thái với nút Hướng dẫn). Đừng chống chính sách bằng sửa registry trên máy được quản lý; hãy chuyển cho người sở hữu chính sách.
• Với rủi ro Trung bình hoặc Cao, tạo điểm khôi phục trước khi được đề nghị, và ghi lại trạng thái cũ. Điểm khôi phục không phải bản sao lưu file người dùng.
• Sau khi gạt, ứng dụng đọc lại Windows để xác minh. Nếu trạng thái bật lại, Group Policy, MDM hoặc công cụ khác đang ghi đè bạn.
• Khởi động lại hoặc đăng xuất nếu mục yêu cầu; nhiều tinh chỉnh chỉ áp dụng khi đó, nên 'không có tác dụng' thường nghĩa là 'chưa'.

Đường quay lui, an toàn nhất trước: gạt lại chính mục đó; dùng Lịch sử hoàn tác trong Lịch sử & Khôi phục cho thay đổi đã ghi; dùng Khôi phục mặc định toàn cục cho reset rộng các tweak cũ; dùng Điểm khôi phục hệ thống cho hư hại toàn hệ thống. Không cách nào thay bản sao lưu thật của tài liệu (ISO/IEC 27001:2022 Phụ lục A 8.13).",
@"在此更改任何内容前，使用此清单：
• 刷新实时状态，然后阅读项目悬停说明：作用、注意事项、支持的 Windows、管理员/重启/资源管理器需求和风险等级。
• 若开关被禁用且变灰，则无法在此更改（受策略管理、版本不支持，或仅状态并带“指南”按钮）。不要在受管电脑上用注册表编辑对抗策略；上报给策略所有者。
• 对于中或高风险，在提示时先创建还原点，并记下旧状态。还原点不是用户文件的备份。
• 切换后，应用会重新读取 Windows 以验证。若状态弹回，说明组策略、MDM 或其他工具正在覆盖你。
• 若项目要求，重启或注销；许多调整只在那时生效，所以“没效果”通常意味着“尚未生效”。

回滚路径，从最安全开始：将同一项改回；在“历史与恢复”中使用撤销历史处理已记录更改；用全局恢复默认对旧调整做广泛重置；用系统还原点处理全系统损坏。这些都不能替代文档的真正备份（ISO/IEC 27001:2022 附录 A 8.13）。"),
            };
            map["advancedTab"] = new[] {
                S("About Advanced (unsafe)", "Giới thiệu Nâng cao (không an toàn)", "关于高级（不安全）",
@"WARNING: this workspace is deliberately separated from General because its changes can break Windows features, security controls, updates, or line-of-business apps. The word unsafe does not mean every item is malicious; it means the trade-off is sharp enough that a beginner should not apply it by habit, and a helpdesk should only apply it for a named reason, on a named PC, with a rollback plan.

Use General first. Come here only when:
• A documented problem needs a deeper change than General offers, and you can explain in one sentence what will improve and what may break.
• You have administrator rights, the user's agreement, a current backup or restore point, and time to test afterwards.
• The PC is not governed by a policy that forbids the change. On a managed company PC, the correct route is usually a policy change request, not a local unsafe tweak.

If you cannot explain the item to the user in plain language, do not apply it. Curiosity is not a change reason on a production PC.",
@"CẢNH BÁO: khu vực này cố ý tách khỏi Chung vì các thay đổi của nó có thể làm hỏng tính năng Windows, kiểm soát bảo mật, cập nhật, hoặc ứng dụng nghiệp vụ. Từ không an toàn không nghĩa mọi mục đều độc hại; nó nghĩa đánh đổi đủ sắc để người mới không nên áp dụng theo thói quen, và helpdesk chỉ nên áp dụng vì lý do nêu rõ, trên máy nêu rõ, kèm kế hoạch quay lui.

Dùng Chung trước. Chỉ vào đây khi:
• Một vấn đề đã ghi nhận cần thay đổi sâu hơn Chung cung cấp, và bạn giải thích được trong một câu điều gì sẽ tốt hơn và điều gì có thể hỏng.
• Bạn có quyền quản trị, sự đồng ý của người dùng, bản sao lưu hoặc điểm khôi phục hiện tại, và thời gian kiểm tra sau đó.
• Máy không bị chính sách cấm thay đổi. Trên máy công ty được quản lý, đường đúng thường là yêu cầu đổi chính sách, không phải tweak không an toàn cục bộ.

Nếu bạn không giải thích được mục cho người dùng bằng ngôn ngữ dễ hiểu, đừng áp dụng. Tò mò không phải lý do thay đổi trên máy đang sản xuất.",
@"警告：此工作区特意与“通用”分开，因为其更改可能破坏 Windows 功能、安全控制、更新或业务应用。“不安全”并不意味着每项都是恶意的；它意味着权衡足够尖锐，新手不应习惯性应用，服务台也只应出于明确理由、在明确的电脑上、带回滚计划时应用。

先用“通用”。仅在以下情况来这里：
• 已记录的问题需要比“通用”更深的更改，且你能用一句话说明什么会改善、什么可能损坏。
• 你有管理员权限、用户同意、当前备份或还原点，以及事后测试的时间。
• 该电脑不受禁止此更改的策略约束。在受管公司电脑上，正确途径通常是策略变更申请，而不是本地不安全调整。

若你无法用通俗语言向用户解释该项，就不要应用。好奇心不是生产电脑上的变更理由。"),
                S("How to read an advanced item", "Cách đọc một mục nâng cao", "如何读懂高级项目",
@"Read every advanced item the same way, in this order:
• What exactly changes: a service, a registry value, a policy, a scheduled task, a feature, or a security control? 'Optimizes Windows' is not an answer.
• Scope: current user only, or all users and the whole machine? Machine-wide changes affect the next person who signs in, including IT.
• Reversibility: is there a switch back, an Undo History entry, or only a restore point / reinstall? If rollback is 'reinstall Windows', treat it as a last resort.
• Dependencies: what else uses this? Disabling a service can break printing, VPN, sign-in, updates, or the app the user actually needs, days later and hard to trace.
• Evidence: is the benefit measured on this PC, or copied from a forum list? Long 'debloat' lists copied between Windows versions are a common cause of unexplainable breakage.

Apply one item, restart if required, test the user's real applications, and record the change in the ticket. Batch-applying advanced items makes it impossible to know which one caused a failure.",
@"Đọc mọi mục nâng cao theo cùng thứ tự:
• Chính xác điều gì thay đổi: một dịch vụ, giá trị registry, chính sách, tác vụ theo lịch, tính năng, hay kiểm soát bảo mật? 'Tối ưu Windows' không phải câu trả lời.
• Phạm vi: chỉ người dùng hiện tại, hay mọi người dùng và toàn máy? Thay đổi toàn máy ảnh hưởng người đăng nhập tiếp theo, kể cả IT.
• Khả năng quay lui: có công tắc bật lại, mục Lịch sử hoàn tác, hay chỉ điểm khôi phục / cài lại? Nếu quay lui là 'cài lại Windows', hãy coi là biện pháp cuối.
• Phụ thuộc: còn gì dùng thứ này? Tắt một dịch vụ có thể hỏng in ấn, VPN, đăng nhập, cập nhật, hoặc ứng dụng người dùng thật sự cần, vài ngày sau và khó truy vết.
• Bằng chứng: lợi ích đo trên máy này, hay sao chép từ danh sách diễn đàn? Danh sách 'debloat' dài sao chép giữa các bản Windows là nguyên nhân phổ biến của hỏng hóc không giải thích được.

Áp dụng một mục, khởi động lại nếu cần, kiểm tra ứng dụng thật của người dùng, và ghi thay đổi vào ticket. Áp dụng hàng loạt mục nâng cao khiến không biết mục nào gây lỗi.",
@"按相同顺序读每个高级项目：
• 到底改变什么：服务、注册表值、策略、计划任务、功能，还是安全控制？“优化 Windows”不是答案。
• 范围：仅当前用户，还是所有用户和整台机器？全机更改会影响下一个登录的人，包括 IT。
• 可逆性：有改回的开关、撤销历史条目，还是只有还原点/重装？若回滚是“重装 Windows”，将其视为最后手段。
• 依赖关系：还有什么使用它？禁用服务可能在几天后破坏打印、VPN、登录、更新或用户真正需要的应用，且难以追踪。
• 证据：收益是在这台电脑上测量的，还是从论坛列表抄来的？在 Windows 版本间抄来抄去的长“debloat”列表是无法解释的故障的常见原因。

应用一项，如需则重启，测试用户的真实应用，并将更改记录在工单中。批量应用高级项目会使人无法知道哪一项导致了故障。"),
                S("Security controls you must not weaken casually", "Kiểm soát bảo mật không được làm yếu tùy tiện", "不得随意削弱的安全控制",
@"Some advanced changes trade security for convenience or compatibility: weakening Defender, firewall, SmartScreen, User Account Control (UAC), driver signature enforcement, Windows Update, or credential protections. Each exists because a real attack used its absence.

• UAC prompts are not a bug. Turning UAC off means any program the user runs can silently gain administrator power. If one old app needs elevation, fix that app's shortcut or permissions instead.
• Disabling updates or Defender 'temporarily' tends to become permanent. If you must pause a control for a test, set a calendar reminder and a ticket task to re-enable it the same day, and verify it is back on.
• Exclusions, allow-listing and 'run anyway' decisions must name the exact file, its source and its SHA-256 hash. A broad exclusion for a whole folder or drive is a standing invitation to malware.
• Never enter administrator credentials into an unknown installer to 'make it work'. Verify the publisher signature first.

Standards view: ISO/IEC 27001:2022 Annex A 8.7 (protection against malware), 8.8 (technical vulnerabilities), 8.9 (configuration management) and 5.15 (access control) all assume these controls stay on unless a risk assessment says otherwise, in writing.",
@"Một số thay đổi nâng cao đánh đổi bảo mật lấy tiện lợi hoặc tương thích: làm yếu Defender, tường lửa, SmartScreen, User Account Control (UAC), ép chữ ký driver, Windows Update, hoặc bảo vệ thông tin xác thực. Mỗi thứ tồn tại vì một cuộc tấn công thật đã dùng sự vắng mặt của nó.

• Hộp nhắc UAC không phải lỗi. Tắt UAC nghĩa bất kỳ chương trình nào người dùng chạy cũng lặng lẽ có quyền quản trị. Nếu một ứng dụng cũ cần nâng quyền, hãy sửa shortcut hoặc quyền của ứng dụng đó.
• Tắt cập nhật hoặc Defender 'tạm thời' thường thành vĩnh viễn. Nếu phải tạm dừng kiểm soát để kiểm tra, đặt nhắc lịch và việc ticket để bật lại cùng ngày, và xác minh đã bật.
• Loại trừ, cho phép và quyết định 'vẫn chạy' phải nêu đúng file, nguồn và mã băm SHA-256. Loại trừ rộng cho cả thư mục hoặc ổ đĩa là lời mời thường trực cho mã độc.
• Không bao giờ nhập thông tin quản trị vào trình cài đặt lạ để 'cho nó chạy'. Kiểm tra chữ ký nhà phát hành trước.

Góc nhìn chuẩn: ISO/IEC 27001:2022 Phụ lục A 8.7 (chống mã độc), 8.8 (lỗ hổng kỹ thuật), 8.9 (quản lý cấu hình) và 5.15 (kiểm soát truy cập) đều giả định các kiểm soát này bật, trừ khi đánh giá rủi ro nói khác, bằng văn bản.",
@"一些高级更改以安全换便利或兼容性：削弱 Defender、防火墙、SmartScreen、用户帐户控制（UAC）、驱动签名强制、Windows Update 或凭据保护。每一个的存在都是因为真实攻击利用了它的缺失。

• UAC 提示不是故障。关闭 UAC 意味着用户运行的任何程序都能悄悄获得管理员权限。若某个旧应用需要提权，应修复该应用的快捷方式或权限。
• “临时”禁用更新或 Defender 往往变成永久。若必须为测试暂停某控制，设置日历提醒和工单任务在同一天重新启用，并验证已恢复。
• 排除、允许列表和“仍要运行”的决定必须指明确切文件、来源和 SHA-256 哈希。对整个文件夹或驱动器的宽泛排除是对恶意软件的长期邀请。
• 切勿向未知安装程序输入管理员凭据以“让它能用”。先验证发布者签名。

标准视角：ISO/IEC 27001:2022 附录 A 8.7（防恶意软件）、8.8（技术漏洞）、8.9（配置管理）和 5.15（访问控制）都假定这些控制保持开启，除非风险评估以书面形式另有说明。"),
                S("Before, during and after an advanced change", "Trước, trong và sau thay đổi nâng cao", "高级更改之前、期间和之后",
@"Before:
• Back up user documents, or confirm a recent backup exists. Create a System Restore Point and verify it appears in the list; remember Windows may throttle restore points to one per 24 hours.
• Note the current state (screenshot or ticket note), the reason, and who approved it.
• Close user apps and agree a restart window.

During:
• One change at a time. Do not combine an advanced tweak with driver installs, updates, or other troubleshooting, or you will not know what fixed or broke it.
• Watch for prompts asking for administrator rights, a restart, or to disable a protection. Stop and re-read if a prompt differs from what you expected.

After:
• Restart, sign in as the user (not only as admin), and test their real work: sign-in, network, printing, VPN, the named app, and Windows Update check.
• Record result and rollback steps in the ticket. Tell the user what to report if something odd appears in the next days.
• If it broke: switch back, Undo History, Global Restore Defaults, then System Restore Point, in that order. Escalate before reinstalling anything.",
@"Trước:
• Sao lưu tài liệu người dùng, hoặc xác nhận bản sao lưu gần đây tồn tại. Tạo Điểm khôi phục hệ thống và xác minh nó xuất hiện trong danh sách; nhớ Windows có thể giới hạn điểm khôi phục một lần mỗi 24 giờ.
• Ghi trạng thái hiện tại (ảnh chụp hoặc ghi chú ticket), lý do, và người phê duyệt.
• Đóng ứng dụng người dùng và thỏa thuận thời gian khởi động lại.

Trong:
• Mỗi lần một thay đổi. Không kết hợp tweak nâng cao với cài driver, cập nhật, hay sửa lỗi khác, kẻo không biết điều gì đã sửa hoặc làm hỏng.
• Chú ý hộp nhắc xin quyền quản trị, khởi động lại, hoặc tắt bảo vệ. Dừng và đọc lại nếu hộp nhắc khác điều bạn chờ.

Sau:
• Khởi động lại, đăng nhập như người dùng (không chỉ admin), và kiểm tra công việc thật: đăng nhập, mạng, in ấn, VPN, ứng dụng nêu tên, và kiểm tra Windows Update.
• Ghi kết quả và bước quay lui vào ticket. Dặn người dùng báo gì nếu điều lạ xuất hiện vài ngày tới.
• Nếu hỏng: gạt lại, Lịch sử hoàn tác, Khôi phục mặc định toàn cục, rồi Điểm khôi phục hệ thống, theo thứ tự đó. Chuyển cấp trên trước khi cài lại bất cứ thứ gì.",
@"之前：
• 备份用户文档，或确认近期备份存在。创建系统还原点并验证它出现在列表中；记住 Windows 可能将还原点限制为每 24 小时一个。
• 记录当前状态（截图或工单备注）、理由和批准人。
• 关闭用户应用并商定重启窗口。

期间：
• 一次一个更改。不要将高级调整与驱动安装、更新或其他排障结合，否则你不知道是什么修复或破坏了它。
• 留意要求管理员权限、重启或禁用保护的提示。若提示与预期不同，停下来重读。

之后：
• 重启，以用户身份登录（不只是管理员），测试其真实工作：登录、网络、打印、VPN、指定应用和 Windows Update 检查。
• 在工单中记录结果和回滚步骤。告诉用户未来几天出现异常时报告什么。
• 若损坏：依次改回、撤销历史、全局恢复默认、系统还原点。在重装任何东西之前先上报。"),
                S("Theory: least privilege and change control", "Lý thuyết: đặc quyền tối thiểu và kiểm soát thay đổi", "理论：最小权限与变更控制",
@"Two ideas explain why this workspace exists and why it is fenced off.

Least privilege: every user, app and service should have only the rights it needs, only when it needs them. Advanced tweaks often grant broad rights (run as admin, disable a check, open a service) to solve a narrow problem. The secure fix is usually narrower: one folder permission, one firewall rule for one app, one scheduled task with a defined account.

Change control: in ISO/IEC 27001:2022 Annex A 8.32 (change management) and 8.9 (configuration management), changes to production systems are planned, tested, approved, recorded and reversible. A helpdesk tweak on one PC is a small change, but the same discipline scales down: reason, approval, backup, one change, test, record, rollback path.

That is also why 'it worked on my PC' is weak evidence. Windows edition, build, drivers, policy and installed apps differ, so an unsafe tweak is a hypothesis to test on this PC, not a recipe to apply everywhere. Fleet-wide hardening belongs in policy and the CIS Benchmark workspace, where results can be measured.",
@"Hai ý tưởng giải thích vì sao khu vực này tồn tại và vì sao nó bị rào riêng.

Đặc quyền tối thiểu: mọi người dùng, ứng dụng và dịch vụ chỉ nên có quyền nó cần, chỉ khi nó cần. Tweak nâng cao thường cấp quyền rộng (chạy admin, tắt kiểm tra, mở dịch vụ) để giải quyết vấn đề hẹp. Cách sửa an toàn thường hẹp hơn: một quyền thư mục, một quy tắc tường lửa cho một ứng dụng, một tác vụ theo lịch với tài khoản xác định.

Kiểm soát thay đổi: trong ISO/IEC 27001:2022 Phụ lục A 8.32 (quản lý thay đổi) và 8.9 (quản lý cấu hình), thay đổi hệ thống sản xuất được lên kế hoạch, kiểm tra, phê duyệt, ghi lại và quay lui được. Tweak helpdesk trên một máy là thay đổi nhỏ, nhưng cùng kỷ luật thu nhỏ được: lý do, phê duyệt, sao lưu, một thay đổi, kiểm tra, ghi lại, đường quay lui.

Đó cũng là vì sao 'máy tôi chạy được' là bằng chứng yếu. Bản Windows, build, driver, chính sách và ứng dụng đã cài khác nhau, nên tweak không an toàn là giả thuyết kiểm tra trên máy này, không phải công thức áp dụng khắp nơi. Tăng cường toàn đội thuộc về chính sách và khu vực CIS Benchmark, nơi kết quả đo được.",
@"两个理念解释了此工作区为何存在、为何被围起来。

最小权限：每个用户、应用和服务应仅拥有其需要的权限，且仅在需要时。高级调整常授予宽泛权限（以管理员运行、禁用检查、开放服务）来解决狭窄问题。安全的修复通常更窄：一个文件夹权限、一条针对一个应用的防火墙规则、一个使用指定帐户的计划任务。

变更控制：在 ISO/IEC 27001:2022 附录 A 8.32（变更管理）和 8.9（配置管理）中，生产系统变更要计划、测试、批准、记录且可逆。一台电脑上的服务台调整是小变更，但同样的纪律可缩小适用：理由、批准、备份、一个更改、测试、记录、回滚路径。

这也是“在我电脑上能用”是弱证据的原因。Windows 版本、内部版本、驱动、策略和已装应用各不相同，因此不安全调整是需在此电脑上测试的假设，而不是到处套用的配方。全队加固属于策略和 CIS Benchmark 工作区，那里结果可测量。"),
            };
            map["executionControlTab"] = new[] {
                S("About Execution Control", "Giới thiệu Kiểm soát thực thi", "关于执行控制",
@"Execution Control decides which programs and scripts are allowed to run on this PC. Attackers love built-in Windows tools and script files because they look legitimate: a user double-clicks an attachment, or a macro downloads a script, and Windows itself does the damage. This workspace lets a helpdesk block the usual launch paths in three groups: file extensions, script interpreters, and LOLBins, plus an App Install Control sub-tab for install policy.

How it works here:
• Tick what should be blocked, review the pending count, then Apply. Nothing changes until you apply; the summary shows Live Blocked versus Pending.
• Refresh Live Status re-reads the real registry state, so you see what Windows actually enforces, not what you intended.
• Reset & Unblock All removes these blocks. Import/Export JSON moves a block list between PCs; treat an imported list as untrusted until you have read every entry.
• Administrator rights are normally required for machine-wide blocks. Rows still showing PENDING after Apply are not enforced.

Start narrow: block what the user does not need, test their real apps and scripts, and widen only with evidence. Blocking PowerShell on a PC whose logon script or management agent needs it will break IT's own tooling.",
@"Kiểm soát thực thi quyết định chương trình và script nào được chạy trên máy này. Kẻ tấn công thích công cụ Windows tích hợp và file script vì chúng trông hợp lệ: người dùng nhấp đúp đính kèm, hoặc macro tải script, và chính Windows gây hại. Khu vực này cho helpdesk chặn các đường khởi chạy thường gặp theo ba nhóm: phần mở rộng file, trình thông dịch script, và LOLBins, cộng sub-tab Kiểm soát cài ứng dụng cho policy cài đặt.

Cách hoạt động tại đây:
• Tick thứ cần chặn, xem số đang chờ, rồi Áp dụng. Không gì thay đổi đến khi bạn áp dụng; tóm tắt hiện Đang chặn thật so với Đang chờ.
• Làm mới trạng thái thật đọc lại trạng thái registry thực, để bạn thấy Windows thật sự ép gì, không phải điều bạn định.
• Đặt lại & Bỏ chặn tất cả gỡ các chặn này. Nhập/Xuất JSON chuyển danh sách chặn giữa các máy; coi danh sách nhập là không đáng tin đến khi bạn đọc mọi mục.
• Chặn toàn máy thường cần quyền quản trị. Hàng vẫn hiện ĐANG CHỜ sau Áp dụng là chưa được ép.

Bắt đầu hẹp: chặn thứ người dùng không cần, kiểm tra ứng dụng và script thật của họ, và chỉ mở rộng khi có bằng chứng. Chặn PowerShell trên máy mà script đăng nhập hoặc agent quản lý cần nó sẽ hỏng chính công cụ của IT.",
@"执行控制决定哪些程序和脚本可以在这台电脑上运行。攻击者喜欢内置 Windows 工具和脚本文件，因为它们看起来合法：用户双击附件，或宏下载脚本，Windows 本身造成损害。此工作区让服务台按三组阻断常见启动路径：文件扩展名、脚本解释器和 LOLBins，另有应用安装控制子标签用于安装策略。

这里的工作方式：
• 勾选要阻断的内容，查看待处理数量，然后应用。在应用前什么都不会改变；摘要显示实际已阻断与待处理。
• 刷新实时状态会重新读取真实注册表状态，让你看到 Windows 实际执行什么，而不是你的意图。
• 重置并解除全部阻断会移除这些阻断。导入/导出 JSON 在电脑间移动阻断列表；导入的列表在读完每一项前都应视为不可信。
• 全机阻断通常需要管理员权限。应用后仍显示待处理的行并未生效。

从窄开始：阻断用户不需要的，测试其真实应用和脚本，仅凭证据扩大。在登录脚本或管理代理需要 PowerShell 的电脑上阻断它，会破坏 IT 自己的工具。"),
                S("File Extensions (.ps1, .vbs, .bat)", "Phần mở rộng file (.ps1, .vbs, .bat)", "文件扩展名（.ps1、.vbs、.bat）",
@"This tab lists script and risky file types: .ps1, .psm1, .psd1 (PowerShell), .vbs, .vbe (VBScript), .js, .jse (JScript), .bat, .cmd (batch), .wsf, .wsh (Windows Script Host), .hta (HTML Application), .scr (screen saver executable), .reg (registry registration) and .inf (setup information). You can add a custom extension such as .py or .ahk.

Blocking an extension changes its file association: double-clicking the file opens it in Notepad (or the chosen Extension Block Action) instead of running it. That stops the classic 'user double-clicked the attachment' path and lets the user or helpdesk read the script safely.

Limits you must understand:
• Association blocking is double-click protection only. It does not stop a program, macro or command line from running the same script through its interpreter. That is why the interpreter tab exists and is the stronger control.
• Test Mode (HKCU only) applies the association for the current user only, which is safer for testing before a machine-wide change. HKCU is the current-user registry hive; machine-wide settings live elsewhere and need admin.
• Legitimate installers and IT scripts use .bat, .reg and .inf. Blocking them will break real work, so agree the list with the user and document exceptions.

Tip: keep 'show file extensions' ON in General, so users can see what they are about to open.",
@"Tab này liệt kê loại file script và rủi ro: .ps1, .psm1, .psd1 (PowerShell), .vbs, .vbe (VBScript), .js, .jse (JScript), .bat, .cmd (batch), .wsf, .wsh (Windows Script Host), .hta (HTML Application), .scr (chương trình bảo vệ màn hình), .reg (đăng ký registry) và .inf (thông tin cài đặt). Bạn có thể thêm phần mở rộng tùy chỉnh như .py hoặc .ahk.

Chặn một phần mở rộng đổi liên kết file của nó: nhấp đúp mở bằng Notepad (hoặc Hành động chặn phần mở rộng đã chọn) thay vì chạy nó. Điều đó chặn đường cổ điển 'người dùng nhấp đúp đính kèm' và cho người dùng hoặc helpdesk đọc script an toàn.

Giới hạn phải hiểu:
• Chặn liên kết chỉ là bảo vệ nhấp đúp. Nó không ngăn chương trình, macro hay dòng lệnh chạy cùng script qua trình thông dịch. Đó là vì sao tab trình thông dịch tồn tại và là kiểm soát mạnh hơn.
• Chế độ kiểm tra (chỉ HKCU) áp dụng liên kết chỉ cho người dùng hiện tại, an toàn hơn để thử trước thay đổi toàn máy. HKCU là nhánh registry người dùng hiện tại; cài đặt toàn máy nằm nơi khác và cần admin.
• Trình cài đặt và script IT hợp lệ dùng .bat, .reg và .inf. Chặn chúng sẽ hỏng công việc thật, hãy thỏa thuận danh sách với người dùng và ghi ngoại lệ.

Mẹo: để 'hiện phần mở rộng file' BẬT trong Chung, để người dùng thấy thứ họ sắp mở.",
@"此选项卡列出脚本和风险文件类型：.ps1、.psm1、.psd1（PowerShell）、.vbs、.vbe（VBScript）、.js、.jse（JScript）、.bat、.cmd（批处理）、.wsf、.wsh（Windows 脚本宿主）、.hta（HTML 应用程序）、.scr（屏幕保护程序可执行文件）、.reg（注册表注册）和 .inf（安装信息）。你可以添加 .py 或 .ahk 等自定义扩展名。

阻断扩展名会改变其文件关联：双击文件时用记事本（或所选的扩展名阻断操作）打开，而不是运行它。这阻断了经典的“用户双击附件”路径，并让用户或服务台安全阅读脚本。

必须理解的限制：
• 关联阻断只是双击保护。它不能阻止程序、宏或命令行通过解释器运行同一脚本。这就是解释器选项卡存在的原因，它是更强的控制。
• 测试模式（仅 HKCU）仅对当前用户应用关联，在全机更改前测试更安全。HKCU 是当前用户注册表配置单元；全机设置在别处，需要管理员。
• 正当安装程序和 IT 脚本使用 .bat、.reg 和 .inf。阻断它们会破坏真实工作，应与用户商定列表并记录例外。

提示：在“通用”中保持“显示文件扩展名”开启，让用户看到即将打开什么。"),
                S("Script Interpreters (PowerShell, CMD, WSH)", "Trình thông dịch script (PowerShell, CMD, WSH)", "脚本解释器（PowerShell、CMD、WSH）",
@"An interpreter is the program that runs a script: powershell.exe (Windows PowerShell 5.1), pwsh.exe (PowerShell 7+), cmd.exe (Command Processor), wscript.exe and cscript.exe (Windows Script Host), mshta.exe (HTML App Host), rundll32.exe (DLL host launcher) and regsvr32.exe (COM registration). Blocking the interpreter blocks every script that needs it, however it was launched.

Here, interpreter blocks use IFEO (Image File Execution Options), a Windows registry mechanism that can redirect a program's launch to a debugger. This app points the Debugger value at taskkill.exe, so the interpreter is terminated as soon as it starts. The inspector shows the exact IFEO key and Debugger value so you can verify, not guess.

Risks and limits:
• This is powerful and blunt. Blocking cmd.exe or PowerShell breaks installers, logon scripts, management agents, backup jobs and helpdesk's own diagnostics. Test on one PC, with the user's real workload, before wider use.
• IFEO is also abused by malware to hijack programs. If you see an unexpected Debugger value you did not set, treat it as a finding to investigate, not something to overwrite silently.
• A determined attacker with admin rights can remove IFEO blocks. Execution control raises the bar for commodity malware and accidental runs; it is not a boundary against an administrator.

Prefer the narrowest block that solves the problem: often extensions plus WSH/mshta, leaving PowerShell for IT, is the right balance for office PCs.",
@"Trình thông dịch là chương trình chạy script: powershell.exe (Windows PowerShell 5.1), pwsh.exe (PowerShell 7+), cmd.exe (Command Processor), wscript.exe và cscript.exe (Windows Script Host), mshta.exe (HTML App Host), rundll32.exe (trình chạy DLL) và regsvr32.exe (đăng ký COM). Chặn trình thông dịch chặn mọi script cần nó, bất kể khởi chạy cách nào.

Tại đây, chặn trình thông dịch dùng IFEO (Image File Execution Options), cơ chế registry Windows có thể chuyển hướng khởi chạy chương trình tới trình gỡ lỗi. Ứng dụng này trỏ giá trị Debugger tới taskkill.exe, nên trình thông dịch bị kết thúc ngay khi bắt đầu. Trình kiểm tra hiện đúng khóa IFEO và giá trị Debugger để bạn xác minh, không đoán.

Rủi ro và giới hạn:
• Cách này mạnh và thô. Chặn cmd.exe hoặc PowerShell hỏng trình cài đặt, script đăng nhập, agent quản lý, tác vụ sao lưu và chẩn đoán của chính helpdesk. Kiểm tra trên một máy, với tác vụ thật của người dùng, trước khi dùng rộng.
• IFEO cũng bị mã độc lạm dụng để chiếm chương trình. Nếu thấy giá trị Debugger lạ bạn không đặt, coi là phát hiện cần điều tra, không ghi đè lặng lẽ.
• Kẻ tấn công quyết tâm có quyền admin có thể gỡ chặn IFEO. Kiểm soát thực thi nâng rào cho mã độc phổ thông và chạy nhầm; nó không phải ranh giới chống quản trị viên.

Ưu tiên chặn hẹp nhất giải quyết vấn đề: thường phần mở rộng cộng WSH/mshta, để PowerShell cho IT, là cân bằng đúng cho máy văn phòng.",
@"解释器是运行脚本的程序：powershell.exe（Windows PowerShell 5.1）、pwsh.exe（PowerShell 7+）、cmd.exe（命令处理器）、wscript.exe 和 cscript.exe（Windows 脚本宿主）、mshta.exe（HTML 应用宿主）、rundll32.exe（DLL 宿主启动器）和 regsvr32.exe（COM 注册）。阻断解释器会阻断每个需要它的脚本，无论如何启动。

在这里，解释器阻断使用 IFEO（映像文件执行选项），一种可将程序启动重定向到调试器的 Windows 注册表机制。本应用将 Debugger 值指向 taskkill.exe，因此解释器一启动就被终止。检查器显示确切的 IFEO 键和 Debugger 值，让你验证而非猜测。

风险与限制：
• 这很强大但粗暴。阻断 cmd.exe 或 PowerShell 会破坏安装程序、登录脚本、管理代理、备份任务和服务台自己的诊断。在更广泛使用前，先在一台电脑上用用户的真实工作负载测试。
• IFEO 也被恶意软件滥用来劫持程序。若看到你未设置的意外 Debugger 值，将其视为需调查的发现，而不是悄悄覆盖。
• 有管理员权限的坚定攻击者可移除 IFEO 阻断。执行控制提高了对普通恶意软件和误运行的门槛；它不是对抗管理员的边界。

优先选择解决问题的最窄阻断：通常扩展名加 WSH/mshta、把 PowerShell 留给 IT，是办公电脑的正确平衡。"),
                S("LOLBins (CertUtil, BitsAdmin, MSBuild)", "LOLBins (CertUtil, BitsAdmin, MSBuild)", "LOLBins（CertUtil、BitsAdmin、MSBuild）",
@"LOLBin means 'living off the land binary': a legitimate, Microsoft-signed Windows tool that attackers abuse because allow-lists trust it. This tab covers certutil.exe (certificate tool abused to download and decode files), bitsadmin.exe (BITS transfer abused to download), msbuild.exe and installutil.exe (.NET tools abused to run code inside a trusted process), reg.exe (registry tool), schtasks.exe (scheduled tasks, abused for persistence) and wmic.exe (WMI command line).

Persistence means surviving a reboot or sign-out, for example through a scheduled task. Download cradles and persistence are two steps almost every intrusion needs, which is why these tools matter even though each has a legitimate job.

How to decide:
• Office users rarely need certutil, bitsadmin, msbuild or installutil directly. Blocking them is usually low-impact and removes common malware download and bypass paths.
• Developers, IT admins and some installers do need them. On those PCs, prefer monitoring and application control policy over a hard block, or block only for standard users by policy.
• reg.exe and schtasks.exe are used by legitimate scripts and installers more often. Test carefully.

A block here is IFEO-based like the interpreter tab, with the same strengths and the same admin-can-remove limit. Record why each LOLBin is blocked so a future technician does not unblock blindly to fix an installer.",
@"LOLBin nghĩa 'living off the land binary': công cụ Windows hợp lệ, ký bởi Microsoft, mà kẻ tấn công lạm dụng vì danh sách cho phép tin nó. Tab này gồm certutil.exe (công cụ chứng chỉ bị lạm dụng tải và giải mã file), bitsadmin.exe (chuyển BITS bị lạm dụng tải xuống), msbuild.exe và installutil.exe (công cụ .NET bị lạm dụng chạy mã trong tiến trình đáng tin), reg.exe (công cụ registry), schtasks.exe (tác vụ theo lịch, bị lạm dụng duy trì), và wmic.exe (dòng lệnh WMI).

Duy trì (persistence) nghĩa sống sót qua khởi động lại hoặc đăng xuất, ví dụ qua tác vụ theo lịch. Tải mã và duy trì là hai bước gần như mọi xâm nhập cần, đó là vì sao các công cụ này quan trọng dù mỗi cái có việc hợp lệ.

Cách quyết định:
• Người dùng văn phòng hiếm khi cần trực tiếp certutil, bitsadmin, msbuild hay installutil. Chặn chúng thường ít ảnh hưởng và gỡ đường tải mã độc, vượt kiểm soát phổ biến.
• Lập trình viên, quản trị IT và một số trình cài đặt thật sự cần chúng. Trên máy đó, ưu tiên giám sát và chính sách kiểm soát ứng dụng hơn chặn cứng, hoặc chỉ chặn người dùng thường bằng chính sách.
• reg.exe và schtasks.exe được script và trình cài đặt hợp lệ dùng thường xuyên hơn. Kiểm tra cẩn thận.

Chặn tại đây dựa IFEO như tab trình thông dịch, cùng điểm mạnh và cùng giới hạn admin gỡ được. Ghi lý do chặn từng LOLBin để kỹ thuật viên sau không bỏ chặn mù để sửa trình cài đặt.",
@"LOLBin 意为“靠山吃山二进制文件”：合法的、微软签名的 Windows 工具，攻击者滥用它是因为允许列表信任它。此选项卡涵盖 certutil.exe（被滥用下载和解码文件的证书工具）、bitsadmin.exe（被滥用下载的 BITS 传输）、msbuild.exe 和 installutil.exe（被滥用在可信进程内运行代码的 .NET 工具）、reg.exe（注册表工具）、schtasks.exe（计划任务，被滥用实现持久化）和 wmic.exe（WMI 命令行）。

持久化意味着在重启或注销后存活，例如通过计划任务。下载载荷和持久化是几乎每次入侵都需要的两步，这就是这些工具重要的原因，尽管每个都有正当用途。

如何决定：
• 办公用户很少直接需要 certutil、bitsadmin、msbuild 或 installutil。阻断它们通常影响小，并移除常见的恶意软件下载和绕过路径。
• 开发人员、IT 管理员和一些安装程序确实需要它们。在那些电脑上，优先监控和应用控制策略而非硬阻断，或仅通过策略阻断标准用户。
• reg.exe 和 schtasks.exe 更常被正当脚本和安装程序使用。仔细测试。

这里的阻断与解释器选项卡一样基于 IFEO，具有相同优点和管理员可移除的相同限制。记录每个 LOLBin 被阻断的原因，以免未来技术人员为修复安装程序而盲目解除。"),
                S("Inspector, Apply, import/export and reset", "Trình kiểm tra, Áp dụng, nhập/xuất và đặt lại", "检查器、应用、导入/导出与重置",
@"The Live Registry & IFEO Policy Inspector shows, for the selected row, the exact registry key, the backup ProgID for an extension, and the IFEO Debugger status. ProgID is the registered name Windows uses to decide which program opens a file type. Read the inspector before Apply: it is the difference between 'I ticked a box' and 'I know what will change'.

Workflow that keeps you safe:
• Filter to find the item, tick only what you intend, check Live Blocked versus Pending, read the inspector for each pending row, then Apply.
• After Apply, Refresh Live Status. Green means not blocked, red means blocked, amber means pending or not enforced. Investigate amber: missing admin rights and policy overrides are the usual causes.
• Add Custom Target lets you block another extension or executable by name. Double-check spelling: blocking the wrong executable name can break a business app, and a typo gives false confidence.
• Export JSON before a big change so you can re-import the previous list. Import only lists from a source you trust, and review them entry by entry; an imported list can unblock tools or block critical ones.
• Reset & Unblock All is the emergency rollback for this workspace. Use it if a block breaks the user's work, then re-apply a narrower list and record what happened.

Document the final block list in the ticket. The next technician should not have to guess why PowerShell will not start.",
@"Trình kiểm tra Registry & IFEO trực tiếp hiện, cho hàng đã chọn, đúng khóa registry, ProgID sao lưu cho phần mở rộng, và trạng thái Debugger IFEO. ProgID là tên đã đăng ký Windows dùng quyết định chương trình nào mở loại file. Đọc trình kiểm tra trước Áp dụng: đó là khác biệt giữa 'tôi tick một ô' và 'tôi biết điều gì sẽ đổi'.

Quy trình giữ an toàn:
• Lọc để tìm mục, chỉ tick điều bạn định, kiểm tra Đang chặn thật so với Đang chờ, đọc trình kiểm tra cho từng hàng chờ, rồi Áp dụng.
• Sau Áp dụng, Làm mới trạng thái thật. Xanh nghĩa không chặn, đỏ nghĩa đã chặn, vàng nghĩa đang chờ hoặc chưa ép. Điều tra màu vàng: thiếu quyền admin và chính sách ghi đè là nguyên nhân thường.
• Thêm mục tiêu tùy chỉnh cho phép chặn phần mở rộng hoặc chương trình khác theo tên. Kiểm tra chính tả: chặn nhầm tên chương trình có thể hỏng ứng dụng nghiệp vụ, và lỗi gõ cho tự tin giả.
• Xuất JSON trước thay đổi lớn để nhập lại danh sách trước. Chỉ nhập danh sách từ nguồn tin cậy, và xem từng mục; danh sách nhập có thể bỏ chặn công cụ hoặc chặn công cụ trọng yếu.
• Đặt lại & Bỏ chặn tất cả là quay lui khẩn cấp cho khu vực này. Dùng nó nếu chặn hỏng công việc người dùng, rồi áp dụng lại danh sách hẹp hơn và ghi điều đã xảy ra.

Ghi danh sách chặn cuối vào ticket. Kỹ thuật viên sau không nên đoán vì sao PowerShell không chạy.",
@"实时注册表与 IFEO 策略检查器为所选行显示确切的注册表键、扩展名的备份 ProgID 和 IFEO Debugger 状态。ProgID 是 Windows 用来决定哪个程序打开某文件类型的注册名称。应用前阅读检查器：这是“我勾了一个框”和“我知道什么会改变”的区别。

保持安全的流程：
• 筛选找到项目，仅勾选你打算的，检查实际已阻断与待处理，阅读每个待处理行的检查器，然后应用。
• 应用后，刷新实时状态。绿色表示未阻断，红色表示已阻断，黄色表示待处理或未生效。调查黄色：缺少管理员权限和策略覆盖是常见原因。
• 添加自定义目标可按名称阻断另一个扩展名或可执行文件。仔细检查拼写：阻断错误的可执行文件名可能破坏业务应用，拼写错误会给虚假信心。
• 大更改前导出 JSON，以便重新导入先前列表。仅导入可信来源的列表，并逐项审查；导入列表可能解除工具阻断或阻断关键工具。
• 重置并解除全部阻断是此工作区的紧急回滚。若阻断破坏用户工作，使用它，然后重新应用更窄列表并记录发生的事。

在工单中记录最终阻断列表。下一位技术人员不应猜测 PowerShell 为何无法启动。"),
                S("Theory: allow-listing, AppLocker and WDAC", "Lý thuyết: danh sách cho phép, AppLocker và WDAC", "理论：允许列表、AppLocker 与 WDAC",
@"There are two opposite philosophies. Block-listing (this workspace) names known-bad launch paths and blocks them; everything else runs. Allow-listing names what may run and blocks everything else. Allow-listing is stronger, because a new malware tool is blocked by default, but it needs maintenance every time software changes.

Windows provides allow-listing through AppLocker (rule-based, by publisher, path or hash, available on higher editions and managed by Group Policy) and WDAC / Windows Defender Application Control (code-integrity policy, stronger, can be enforced even for administrators, typically managed centrally). A mature organization uses WDAC or AppLocker by policy, with audit mode first to see what would break, then enforce mode.

This workspace is a pragmatic middle step for a single PC or small site without central policy: it closes the most abused script and LOLBin paths quickly and reversibly. Its limits follow from block-listing: a renamed copy of a tool, a different interpreter, or an attacker with admin rights can bypass it. Do not present it as equivalent to AppLocker/WDAC in an audit.

Standards mapping: ISO/IEC 27001:2022 Annex A 8.7 (malware protection), 8.9 (configuration management), 8.19 (software installation) and 5.15 (access control). CIS Benchmarks also recommend restricting script hosts and PowerShell for standard users where feasible.",
@"Có hai triết lý đối ngược. Danh sách chặn (khu vực này) nêu đường khởi chạy xấu đã biết và chặn chúng; mọi thứ khác chạy. Danh sách cho phép nêu thứ được chạy và chặn mọi thứ khác. Danh sách cho phép mạnh hơn, vì công cụ mã độc mới mặc định bị chặn, nhưng cần bảo trì mỗi khi phần mềm đổi.

Windows cung cấp danh sách cho phép qua AppLocker (theo quy tắc nhà phát hành, đường dẫn hoặc mã băm, có trên bản cao hơn và quản lý bằng Group Policy) và WDAC / Windows Defender Application Control (chính sách toàn vẹn mã, mạnh hơn, ép được cả với quản trị viên, thường quản lý tập trung). Tổ chức trưởng thành dùng WDAC hoặc AppLocker bằng chính sách, với chế độ kiểm tra trước để xem điều gì hỏng, rồi chế độ ép.

Khu vực này là bước trung gian thực dụng cho một máy hoặc site nhỏ không có chính sách tập trung: nó đóng nhanh, quay lui được các đường script và LOLBin bị lạm dụng nhất. Giới hạn của nó từ danh sách chặn: bản sao đổi tên của công cụ, trình thông dịch khác, hoặc kẻ tấn công có quyền admin có thể vượt qua. Đừng trình bày nó tương đương AppLocker/WDAC trong kiểm toán.

Ánh xạ chuẩn: ISO/IEC 27001:2022 Phụ lục A 8.7 (chống mã độc), 8.9 (quản lý cấu hình), 8.31 (cài đặt phần mềm) và 5.15 (kiểm soát truy cập). CIS Benchmarks cũng khuyên hạn chế script host và PowerShell cho người dùng thường khi khả thi.",
@"有两种相反的理念。阻断列表（此工作区）列出已知不良启动路径并阻断它们；其他一切都运行。允许列表列出可运行的并阻断其他一切。允许列表更强，因为新恶意工具默认被阻断，但每次软件变化都需要维护。

Windows 通过 AppLocker（基于规则，按发布者、路径或哈希，在较高版本可用并由组策略管理）和 WDAC/Windows Defender 应用程序控制（代码完整性策略，更强，甚至可对管理员强制，通常集中管理）提供允许列表。成熟组织通过策略使用 WDAC 或 AppLocker，先用审计模式看什么会损坏，再用强制模式。

此工作区是单台电脑或无中央策略的小站点的务实中间步骤：它快速、可逆地关闭最常被滥用的脚本和 LOLBin 路径。其限制源于阻断列表：工具的改名副本、不同的解释器，或有管理员权限的攻击者可绕过它。不要在审计中将其说成等同于 AppLocker/WDAC。

标准映射：ISO/IEC 27001:2022 附录 A 8.7（恶意软件防护）、8.9（配置管理）、8.31（软件安装）和 5.15（访问控制）。CIS Benchmarks 也建议在可行时限制标准用户的脚本宿主和 PowerShell。"),
            };
            map["cisBenchmarkTab"] = new[] {
                S("About CIS Benchmark checklist", "Giới thiệu Danh sách CIS Benchmark", "关于 CIS Benchmark 清单",
@"The CIS Benchmarks, published by the Center for Internet Security, are consensus hardening guides: for each Windows version they list hundreds of settings (password policy, audit logging, services, firewall, user rights) with a recommended value and a rationale. This workspace probes a 31-control subset of that idea on this PC and shows, per control, the expected value, the actual value, and PASS, FAIL or N/A.

Important honesty limits:
• This is a 31-control subset, not the full CIS Benchmark for any Windows version. A high score here does not mean 'CIS compliant', and must not be reported that way in an audit.
• Scored versus not-scored status from the official Benchmark is not recorded in the app data and is labelled as such instead of being invented.
• CIS IDs are shown as recorded in the app data; numbering in the official Windows 10 Benchmark may differ from Windows 11.

Use this workspace to find and fix the most valuable misconfigurations on one PC, in a measured order, with per-item explanation. Fleet-wide CIS hardening belongs in Group Policy or MDM, where one change reaches every PC and drift can be reported centrally.",
@"CIS Benchmarks, do Center for Internet Security xuất bản, là hướng dẫn tăng cường bảo mật đồng thuận: cho mỗi bản Windows chúng liệt kê hàng trăm cài đặt (chính sách mật khẩu, ghi nhật ký kiểm toán, dịch vụ, tường lửa, quyền người dùng) kèm giá trị khuyên dùng và lý do. Khu vực này kiểm tra tập con 31 kiểm soát của ý tưởng đó trên máy này và hiện, cho từng kiểm soát, giá trị kỳ vọng, giá trị thực tế, và ĐẠT, KHÔNG ĐẠT hoặc N/A.

Giới hạn trung thực quan trọng:
• Đây là tập con 31 kiểm soát, không phải toàn bộ CIS Benchmark cho bất kỳ bản Windows nào. Điểm cao tại đây không nghĩa 'tuân thủ CIS', và không được báo cáo như vậy trong kiểm toán.
• Trạng thái tính điểm hay không tính điểm từ Benchmark chính thức không ghi trong dữ liệu ứng dụng và được ghi nhãn như vậy thay vì bịa ra.
• Mã CIS hiện như dữ liệu ứng dụng đã ghi; cách đánh số trong Benchmark Windows 10 chính thức có thể khác Windows 11.

Dùng khu vực này để tìm và sửa cấu hình sai giá trị nhất trên một máy, theo thứ tự có đo lường, kèm giải thích từng mục. Tăng cường CIS toàn đội thuộc về Group Policy hoặc MDM, nơi một thay đổi tới mọi máy và độ lệch báo cáo tập trung được.",
@"CIS Benchmarks 由互联网安全中心发布，是共识加固指南：对每个 Windows 版本列出数百项设置（密码策略、审计日志、服务、防火墙、用户权限），附推荐值和理由。此工作区在此电脑上探测其中 31 项控制的子集，并为每项显示期望值、实际值和通过、未通过或不适用。

重要的诚实限制：
• 这是 31 项控制的子集，不是任何 Windows 版本的完整 CIS Benchmark。这里的高分不意味着“CIS 合规”，审计中不得如此报告。
• 官方 Benchmark 的计分与不计分状态未记录在应用数据中，并如此标注，而不是编造。
• CIS 编号按应用数据记录显示；官方 Windows 10 Benchmark 的编号可能与 Windows 11 不同。

用此工作区以可测量的顺序、带逐项解释地查找并修复一台电脑上最有价值的错误配置。全队 CIS 加固属于组策略或 MDM，那里一个更改可到达每台电脑，偏差可集中报告。"),
                S("Scoring profile and score", "Hồ sơ chấm điểm và điểm số", "评分配置文件与分数",
@"Choose the scoring profile first: Windows 11 (default) counts all 31 probed controls; Windows 10 counts 18 and shows the Windows Copilot control as N/A, excluded from the score and never counted as PASS. The profile is saved for the next launch. Pick the profile matching the PC in front of you, or the score will mislead.

The score is transparent and equal-weight: each applicable control is worth the same percentage, shown as passed over counted, with Level 1 and Level 2 subtotals. N/A items are excluded, not rewarded.

How to read it:
• The score is a progress meter for this subset, not a security grade. One FAIL on a critical control (for example a weak password or audit policy) can matter more than five PASSes on minor ones. Read the FAIL list, not only the percentage.
• A score can drop after a Windows update or policy change without anyone touching this app. Re-scan and compare expected versus actual before blaming a user.
• Do not chase 100% blindly. Some controls are Level 2 or Medium/High risk precisely because they can break legacy apps, printers or sharing. A documented exception is better than a broken business process.

Report the score with its profile and subset size, for example '15 of 31 counted controls PASS (Windows 11 profile, app subset)'.",
@"Chọn hồ sơ chấm điểm trước: Windows 11 (mặc định) tính cả 31 kiểm soát được kiểm tra; Windows 10 tính 18 và hiện kiểm soát Windows Copilot là N/A, loại khỏi điểm và không bao giờ tính ĐẠT. Hồ sơ được lưu cho lần mở sau. Chọn hồ sơ khớp máy trước mặt, kẻo điểm gây hiểu lầm.

Điểm minh bạch và trọng số bằng nhau: mỗi kiểm soát áp dụng được đáng cùng phần trăm, hiện dạng đạt trên tổng tính, kèm tổng phụ Cấp 1 và Cấp 2. Mục N/A bị loại, không được thưởng.

Cách đọc:
• Điểm là thước tiến độ cho tập con này, không phải hạng bảo mật. Một KHÔNG ĐẠT ở kiểm soát trọng yếu (ví dụ mật khẩu yếu hoặc chính sách kiểm toán) có thể quan trọng hơn năm ĐẠT ở mục nhỏ. Đọc danh sách KHÔNG ĐẠT, không chỉ phần trăm.
• Điểm có thể giảm sau cập nhật Windows hoặc đổi chính sách mà không ai đụng ứng dụng này. Quét lại và so kỳ vọng với thực tế trước khi trách người dùng.
• Đừng đuổi 100% mù quáng. Một số kiểm soát là Cấp 2 hoặc rủi ro Trung bình/Cao chính vì chúng có thể hỏng ứng dụng cũ, máy in hoặc chia sẻ. Ngoại lệ có ghi chép tốt hơn quy trình nghiệp vụ hỏng.

Báo cáo điểm kèm hồ sơ và kích thước tập con, ví dụ '15 trên 31 kiểm soát được tính ĐẠT (hồ sơ Windows 11, tập con ứng dụng)'.",
@"先选择评分配置文件：Windows 11（默认）计全部 31 项探测控制；Windows 10 计 18 项，并将 Windows Copilot 控制显示为不适用，排除在分数外且永不计为通过。配置文件会保存供下次启动。选择与面前电脑匹配的配置文件，否则分数会误导。

分数透明且等权重：每项适用控制价值相同百分比，以通过数/计数数显示，并有 1 级和 2 级小计。不适用项被排除，不给予奖励。

如何读：
• 分数是此子集的进度表，不是安全等级。一项关键控制未通过（例如弱密码或审计策略）可能比五项次要通过更重要。读未通过列表，不只是百分比。
• Windows 更新或策略更改后分数可能下降，而无人动过此应用。责备用户前重新扫描并比较期望与实际。
• 不要盲目追求 100%。一些控制是 2 级或中/高风险，正因为它们可能破坏旧应用、打印机或共享。有记录的例外优于损坏的业务流程。

报告分数时附配置文件和子集大小，例如“31 项计数控制中 15 项通过（Windows 11 配置文件，应用子集）”。"),
                S("Reading PASS, FAIL and N/A; filters", "Đọc ĐẠT, KHÔNG ĐẠT và N/A; bộ lọc", "读懂通过、未通过与不适用；筛选",
@"Each row is one control with category, level, risk, expected value and actual value. Select a row to read its plain-language meaning, blind-tick risk (what may break), impact note, and the registry or service behind it, in the app language only.

• PASS: actual matches the recommended value now. It can still be overridden tomorrow by policy or an update, so PASS is a snapshot, not a promise.
• FAIL: actual differs from expected. FAIL does not automatically mean 'apply it now'; read the blind-tick risk first, especially for authentication, network sharing, and legacy protocol controls.
• N/A: not applicable or not counted in this profile. N/A is excluded from the score and is never a PASS.

Use the status, level and category filters plus search to work a theme at a time, for example all FAIL Level 1 items, or one category before a change window. The list shows how many items match and how many are checked; if nothing matches, clear the search or choose All in the filters.

Level 1 means CIS considers it a practical baseline for most systems, with limited breakage risk. Level 2 is deeper hardening for higher-security environments, with more breakage risk. Level is about applicability and impact, not about how 'good' a setting is.",
@"Mỗi hàng là một kiểm soát với danh mục, cấp, rủi ro, giá trị kỳ vọng và giá trị thực tế. Chọn hàng để đọc ý nghĩa dễ hiểu, rủi ro tick mù (có thể hỏng gì), ghi chú tác động, và registry hoặc dịch vụ đằng sau, chỉ bằng ngôn ngữ ứng dụng.

• ĐẠT: thực tế khớp giá trị khuyên dùng hiện tại. Nó vẫn có thể bị chính sách hoặc cập nhật ghi đè ngày mai, nên ĐẠT là ảnh chụp, không phải lời hứa.
• KHÔNG ĐẠT: thực tế khác kỳ vọng. KHÔNG ĐẠT không tự động nghĩa 'áp dụng ngay'; đọc rủi ro tick mù trước, nhất là kiểm soát xác thực, chia sẻ mạng, và giao thức cũ.
• N/A: không áp dụng hoặc không tính trong hồ sơ này. N/A loại khỏi điểm và không bao giờ là ĐẠT.

Dùng bộ lọc trạng thái, cấp, danh mục cùng tìm kiếm để làm một chủ đề mỗi lần, ví dụ mọi mục KHÔNG ĐẠT Cấp 1, hoặc một danh mục trước cửa sổ thay đổi. Danh sách hiện bao nhiêu mục khớp và bao nhiêu đã chọn; nếu không khớp, xóa tìm kiếm hoặc chọn Tất cả trong bộ lọc.

Cấp 1 nghĩa CIS coi nó là nền tảng thực dụng cho hầu hết hệ thống, rủi ro hỏng hạn chế. Cấp 2 là tăng cường sâu hơn cho môi trường bảo mật cao, rủi ro hỏng nhiều hơn. Cấp là về khả năng áp dụng và tác động, không phải cài đặt 'tốt' đến đâu.",
@"每行是一项控制，含类别、级别、风险、期望值和实际值。选择一行可阅读其通俗含义、盲勾风险（什么可能损坏）、影响说明及其背后的注册表或服务，仅用应用语言。

• 通过：实际值现在与推荐值匹配。它明天仍可能被策略或更新覆盖，所以通过是快照，不是承诺。
• 未通过：实际与期望不同。未通过并不自动意味着“立即应用”；先读盲勾风险，尤其是身份验证、网络共享和旧协议控制。
• 不适用：不适用或在此配置文件中不计数。不适用排除在分数外，永不是通过。

使用状态、级别和类别筛选加搜索，一次处理一个主题，例如所有未通过的 1 级项，或变更窗口前的一个类别。列表显示多少项匹配、多少已勾选；若无匹配，清除搜索或在筛选器中选全部。

1 级意味着 CIS 认为它是大多数系统的实用基线，损坏风险有限。2 级是为更高安全环境的更深加固，损坏风险更大。级别关乎适用性和影响，而不是设置有多“好”。"),
                S("Applying: safe bulk versus risky individual", "Áp dụng: hàng loạt an toàn so với rủi ro riêng lẻ", "应用：安全批量与风险单独",
@"There are two apply paths, deliberately unequal.

Bulk apply ('Select Safe L1', then Apply Checked Safe) only applies the safe subset: Level 1 plus Low risk. Risky checked items are skipped and reported, never silently applied. This is the beginner-safe path and the right default for a first hardening pass.

Individual apply ('Apply Item') is for Medium/High-risk or Level 2 items, one at a time, with a confirmation that shows the blind-tick warning: what may break, expected versus actual, and how to undo. Read that dialog; it exists because these items can break legacy applications, printers, file sharing, remote access, or sign-in methods.

Safe procedure:
• Re-scan first so you apply against current state, not a stale list.
• Accept the restore-point prompt before hardening changes. If Windows skips creating a new point (24-hour throttle), decide consciously whether to continue without a verified restore point.
• Apply safe bulk, re-scan, then handle risky items individually with the user's real apps tested after each.
• If an item still shows FAIL after applying, a reboot may be needed or Group Policy is overriding it. Do not keep re-applying; find the policy owner.
• Every apply writes an audit entry in Restore & Undo history.

Administrator rights are required for most controls. On a policy-managed PC, local applies may be reverted at next policy refresh; that is correct behaviour, not an app bug.",
@"Có hai đường áp dụng, cố ý không bằng nhau.

Áp dụng hàng loạt ('Chọn L1 an toàn', rồi Áp dụng mục an toàn đã chọn) chỉ áp dụng tập con an toàn: Cấp 1 cộng rủi ro Thấp. Mục rủi ro đã chọn bị bỏ qua và báo cáo, không bao giờ áp dụng lặng lẽ. Đây là đường an toàn cho người mới và mặc định đúng cho lần tăng cường đầu.

Áp dụng riêng lẻ ('Áp dụng mục') dành cho mục rủi ro Trung bình/Cao hoặc Cấp 2, từng mục một, kèm xác nhận hiện cảnh báo tick mù: có thể hỏng gì, kỳ vọng so thực tế, và cách hoàn tác. Đọc hộp thoại đó; nó tồn tại vì các mục này có thể hỏng ứng dụng cũ, máy in, chia sẻ file, truy cập từ xa, hoặc cách đăng nhập.

Quy trình an toàn:
• Quét lại trước để áp dụng theo trạng thái hiện tại, không phải danh sách cũ.
• Chấp nhận nhắc điểm khôi phục trước thay đổi tăng cường. Nếu Windows bỏ qua tạo điểm mới (giới hạn 24 giờ), quyết định có ý thức việc tiếp tục không có điểm khôi phục đã xác minh.
• Áp dụng hàng loạt an toàn, quét lại, rồi xử lý mục rủi ro riêng lẻ với ứng dụng thật của người dùng kiểm tra sau mỗi mục.
• Nếu mục vẫn KHÔNG ĐẠT sau áp dụng, có thể cần khởi động lại hoặc Group Policy ghi đè. Đừng áp dụng lại mãi; tìm người sở hữu chính sách.
• Mọi áp dụng ghi mục kiểm toán trong lịch sử Khôi phục & Hoàn tác.

Hầu hết kiểm soát cần quyền quản trị. Trên máy quản lý bằng chính sách, áp dụng cục bộ có thể bị hoàn lại ở lần làm mới chính sách sau; đó là hành vi đúng, không phải lỗi ứng dụng.",
@"有两条应用路径，特意不相等。

批量应用（“选择安全 L1”，然后应用已勾选的安全项）仅应用安全子集：1 级加低风险。已勾选的风险项会被跳过并报告，永不悄悄应用。这是新手安全路径，也是首次加固的正确默认。

单独应用（“应用项目”）用于中/高风险或 2 级项，一次一项，带显示盲勾警告的确认：什么可能损坏、期望与实际、如何撤销。读那个对话框；它存在是因为这些项可能破坏旧应用、打印机、文件共享、远程访问或登录方式。

安全流程：
• 先重新扫描，以便根据当前状态应用，而不是过时列表。
• 在加固更改前接受还原点提示。若 Windows 跳过创建新点（24 小时限制），有意识地决定是否在无已验证还原点时继续。
• 应用安全批量，重新扫描，然后单独处理风险项，每项后测试用户的真实应用。
• 若应用后项目仍未通过，可能需要重启或组策略正在覆盖。不要反复应用；找到策略所有者。
• 每次应用都在恢复与撤销历史中写入审计条目。

大多数控制需要管理员权限。在策略管理的电脑上，本地应用可能在下次策略刷新时被还原；这是正确行为，不是应用故障。"),
                S("Restoring CIS defaults", "Khôi phục mặc định CIS", "恢复 CIS 默认值",
@"'Restore Item' returns one control to the Windows default recorded in the app. 'Restore All' returns every counted control in the current profile to its recorded Windows default, after confirmation. A reboot is recommended afterwards, and the result is re-probed so you see the new PASS/FAIL state.

Honest limit: this restores the Windows default recorded in the app, not a snapshot of what this PC had before you applied anything. If the PC had a deliberate custom value, restore-to-default will not bring it back. That is why the restore point and your ticket notes matter.

When to restore:
• A hardening item broke a named business app, printer or share, and no narrower exception exists. Restore that one item, re-test, and document the exception and its compensating control (for example network segmentation or a planned app upgrade).
• Before handing a PC to a different role, or when troubleshooting whether hardening caused a fault. Restore, test, then re-apply selectively; do not leave the PC at defaults by forgetfulness.

Restoring defaults lowers the score on purpose. A lower score with a documented reason is better security management than a high score nobody can explain. Global Restore Defaults in History & Recovery can also restore CIS defaults together with legacy tweaks, with two confirmations.",
@"'Khôi phục mục' đưa một kiểm soát về mặc định Windows đã ghi trong ứng dụng. 'Khôi phục tất cả' đưa mọi kiểm soát được tính trong hồ sơ hiện tại về mặc định Windows đã ghi, sau xác nhận. Khuyên khởi động lại sau đó, và kết quả được kiểm tra lại để bạn thấy trạng thái ĐẠT/KHÔNG ĐẠT mới.

Giới hạn trung thực: thao tác này khôi phục mặc định Windows đã ghi trong ứng dụng, không phải bản chụp máy này có trước khi bạn áp dụng bất cứ thứ gì. Nếu máy có giá trị tùy chỉnh cố ý, khôi phục mặc định sẽ không mang nó lại. Đó là vì sao điểm khôi phục và ghi chú ticket quan trọng.

Khi nào khôi phục:
• Mục tăng cường hỏng ứng dụng nghiệp vụ, máy in hoặc chia sẻ nêu tên, và không có ngoại lệ hẹp hơn. Khôi phục mục đó, kiểm tra lại, và ghi ngoại lệ cùng kiểm soát bù (ví dụ phân đoạn mạng hoặc nâng cấp ứng dụng kế hoạch).
• Trước khi bàn giao máy cho vai trò khác, hoặc khi sửa lỗi xem tăng cường có gây lỗi không. Khôi phục, kiểm tra, rồi áp dụng lại chọn lọc; đừng để máy ở mặc định vì quên.

Khôi phục mặc định hạ điểm có chủ đích. Điểm thấp hơn với lý do ghi chép là quản lý bảo mật tốt hơn điểm cao không ai giải thích được. Khôi phục mặc định toàn cục trong Lịch sử & Khôi phục cũng khôi phục mặc định CIS cùng tweak cũ, với hai lần xác nhận.",
@"“恢复项目”将一项控制返回应用记录的 Windows 默认值。“全部恢复”在确认后将当前配置文件中每项计数控制返回其记录的 Windows 默认值。之后建议重启，并重新探测结果，让你看到新的通过/未通过状态。

诚实限制：这恢复的是应用记录的 Windows 默认值，而不是这台电脑在你应用任何内容前的快照。若电脑有刻意的自定义值，恢复默认不会把它带回。这就是还原点和工单备注重要的原因。

何时恢复：
• 加固项破坏了指定的业务应用、打印机或共享，且不存在更窄例外。恢复那一项，复测，并记录例外及其补偿控制（例如网络分段或计划的应用升级）。
• 将电脑交给不同角色之前，或排查加固是否导致故障时。恢复、测试，然后选择性重新应用；不要因忘记而让电脑停留在默认状态。

恢复默认会有意降低分数。有记录理由的较低分数是比无人能解释的高分更好的安全管理。“历史与恢复”中的全局恢复默认也可将 CIS 默认与旧调整一起恢复，需两次确认。"),
                S("Theory: CIS, ISO/IEC 27001 and hardening", "Lý thuyết: CIS, ISO/IEC 27001 và tăng cường bảo mật", "理论：CIS、ISO/IEC 27001 与加固",
@"Hardening means reducing a system's attack surface and tightening its configuration beyond factory defaults, because defaults favour compatibility and convenience over security. CIS Benchmarks operationalize that idea: each recommendation has a rationale, an audit procedure (how to check) and a remediation procedure (how to fix), which is exactly the expected-versus-actual and apply/restore pattern in this workspace.

Relationship to standards:
• ISO/IEC 27001:2022 Annex A 8.9 (configuration management) requires secure configurations to be established, documented and monitored. A CIS profile is a common way to define that secure configuration for Windows.
• Annex A 8.8 (technical vulnerabilities), 8.7 (malware), 8.2/8.3 (privileged access and access restriction), 8.15 (logging) and 5.17 (authentication information) are the control families most CIS Windows settings implement in practice.
• CIS Controls (a different CIS publication from the Benchmarks) control 3 (data protection), 4 (secure configuration) and 5/6 (account and access management) point at the same work from a programme level.

Hardening is not one-time. Updates, new software and policy drift move a PC away from the baseline, so re-scan periodically and after major changes. Treat exceptions as risk decisions with an owner and a review date, not as permanent silence.",
@"Tăng cường bảo mật nghĩa giảm bề mặt tấn công của hệ thống và siết cấu hình vượt mặc định nhà máy, vì mặc định ưu tiên tương thích và tiện lợi hơn bảo mật. CIS Benchmarks vận hành hóa ý tưởng đó: mỗi khuyến nghị có lý do, thủ tục kiểm toán (cách kiểm tra) và thủ tục khắc phục (cách sửa), đúng mẫu kỳ vọng-so-thực tế và áp dụng/khôi phục trong khu vực này.

Quan hệ với chuẩn:
• ISO/IEC 27001:2022 Phụ lục A 8.9 (quản lý cấu hình) yêu cầu cấu hình an toàn được thiết lập, ghi chép và giám sát. Hồ sơ CIS là cách phổ biến định nghĩa cấu hình an toàn đó cho Windows.
• Phụ lục A 8.8 (lỗ hổng kỹ thuật), 8.7 (mã độc), 8.2/8.3 (truy cập đặc quyền và hạn chế truy cập), 8.15 (ghi nhật ký) và 5.17 (thông tin xác thực) là họ kiểm soát hầu hết cài đặt CIS Windows thực thi trong thực tế.
• CIS Controls (ấn phẩm CIS khác Benchmarks) kiểm soát 3 (bảo vệ dữ liệu), 4 (cấu hình an toàn) và 5/6 (quản lý tài khoản và truy cập) chỉ cùng công việc từ cấp chương trình.

Tăng cường không phải một lần. Cập nhật, phần mềm mới và lệch chính sách đưa máy xa nền tảng, nên quét lại định kỳ và sau thay đổi lớn. Coi ngoại lệ là quyết định rủi ro có người sở hữu và ngày xem lại, không phải im lặng vĩnh viễn.",
@"加固意味着减少系统攻击面并将配置收紧到出厂默认之外，因为默认偏重兼容性和便利而非安全。CIS Benchmarks 将这一理念操作化：每项建议都有理由、审计程序（如何检查）和修复程序（如何修复），这正是此工作区期望与实际、应用/恢复的模式。

与标准的关系：
• ISO/IEC 27001:2022 附录 A 8.9（配置管理）要求建立、记录和监控安全配置。CIS 配置文件是为 Windows 定义该安全配置的常见方式。
• 附录 A 8.8（技术漏洞）、8.7（恶意软件）、8.2/8.3（特权访问和访问限制）、8.15（日志）和 5.17（身份验证信息）是大多数 CIS Windows 设置在实践中实现控制族。
• CIS Controls（与 Benchmarks 不同的 CIS 出版物）控制 3（数据保护）、4（安全配置）和 5/6（帐户与访问管理）从计划层面指向同一工作。

加固不是一次性的。更新、新软件和策略漂移使电脑偏离基线，因此定期和重大更改后重新扫描。将例外视为有所有者和审查日期的风险决定，而不是永久沉默。"),
            };
            map["restoreUndoTab"] = new[] {
                S("About History & Recovery", "Giới thiệu Lịch sử & Khôi phục", "关于历史与恢复",
@"This workspace is the safety net for changes made with this app. It has three tabs: Undo History (recorded tweak changes you can reverse), Global Restore Defaults (turn legacy tweak switches back off in bulk), and System Restore Points (Windows' own system snapshots).

The three mechanisms differ in size and power, smallest first:
• Undo one recorded change: precise, reverses exactly that switch.
• Global Restore Defaults: broader, resets many legacy tweaks at once, after preview and two confirmations.
• System Restore Point: biggest, rolls back system files, registry, drivers and settings to an earlier moment. It does not restore deleted personal files.

Nothing here is a backup. Backups protect documents against disk failure, ransomware and deletion; recovery here protects configuration against a bad change. You need both, which is ISO/IEC 27001:2022 Annex A 8.13 (information backup) plus 8.9/8.32 (configuration and change management) in practice.

Habit to build: before a batch of changes, create a restore point; after changes, check Undo History shows what you did; record both in the ticket.",
@"Khu vực này là lưới an toàn cho thay đổi bằng ứng dụng này. Nó có ba tab: Lịch sử hoàn tác (thay đổi tweak đã ghi bạn đảo ngược được), Khôi phục mặc định toàn cục (tắt hàng loạt công tắc tweak cũ), và Điểm khôi phục hệ thống (bản chụp hệ thống của chính Windows).

Ba cơ chế khác nhau kích thước và sức mạnh, nhỏ nhất trước:
• Hoàn tác một thay đổi đã ghi: chính xác, đảo ngược đúng công tắc đó.
• Khôi phục mặc định toàn cục: rộng hơn, đặt lại nhiều tweak cũ cùng lúc, sau xem trước và hai lần xác nhận.
• Điểm khôi phục hệ thống: lớn nhất, quay lui file hệ thống, registry, driver và cài đặt về thời điểm trước. Nó không khôi phục file cá nhân đã xóa.

Không thứ gì ở đây là bản sao lưu. Sao lưu bảo vệ tài liệu chống hỏng đĩa, ransomware và xóa nhầm; khôi phục tại đây bảo vệ cấu hình chống thay đổi xấu. Bạn cần cả hai, đó là ISO/IEC 27001:2022 Phụ lục A 8.13 (sao lưu thông tin) cộng 8.9/8.32 (quản lý cấu hình và thay đổi) trong thực tế.

Thói quen cần xây: trước loạt thay đổi, tạo điểm khôi phục; sau thay đổi, kiểm tra Lịch sử hoàn tác hiện điều bạn đã làm; ghi cả hai vào ticket.",
@"此工作区是使用本应用所做更改的安全网。它有三个选项卡：撤销历史（可逆转的已记录调整更改）、全局恢复默认（批量关闭旧调整开关）和系统还原点（Windows 自己的系统快照）。

三种机制大小和威力不同，从最小开始：
• 撤销一项已记录更改：精确，恰好逆转那个开关。
• 全局恢复默认：更广泛，在预览和两次确认后一次重置许多旧调整。
• 系统还原点：最大，将系统文件、注册表、驱动和设置回滚到 earlier 时刻。它不恢复已删除的个人文件。

这里的任何东西都不是备份。备份保护文档免受磁盘故障、勒索软件和删除；这里的恢复保护配置免受不良更改。你两者都需要，这在实践中是 ISO/IEC 27001:2022 附录 A 8.13（信息备份）加 8.9/8.32（配置与变更管理）。

要养成的习惯：批量更改前创建还原点；更改后检查撤销历史显示你做了什么；将两者记录在工单中。"),
                S("1 · Undo History", "1 · Lịch sử hoàn tác", "1 · 撤销历史",
@"Every tweak switch you change from now on is recorded here: what changed, when (local time), category, and the direction, OFF to ON or ON to OFF. Rows marked Recorded can be undone; Undo, Global Restore and Restore Point rows are the audit trail of actions taken in this workspace.

• Undo Selected Change flips that one switch back to its previous state, using the original switch's own code, so there is no second, diverging copy of tweak logic.
• Undo All Recorded Changes reverses everything recorded, newest first, after confirmation. If the same tweak was changed several times, it ends at its earliest recorded state. A restart is recommended afterwards.
• Select a row to see its detail before undoing. Check the time and direction: undoing a change someone else made deliberately can reintroduce the problem they fixed.

Limits: changes made before this feature existed, changes made in Windows Settings, Group Policy, other tools, or by an update are not recorded here and cannot be undone here. Catalog toggles are listed for manual review and are never auto-flipped by Global Restore, because automatically re-enabling things like Remote Desktop or sharing would be unsafe. For unrecorded damage, use a System Restore Point or fix the setting directly.",
@"Mọi công tắc tweak bạn thay đổi từ nay được ghi tại đây: cái gì đổi, khi nào (giờ cục bộ), danh mục, và hướng, TẮT sang BẬT hoặc BẬT sang TẮT. Hàng ghi Đã ghi hoàn tác được; hàng Hoàn tác, Khôi phục toàn cục và Điểm khôi phục là dấu vết kiểm toán của hành động trong khu vực này.

• Hoàn tác thay đổi đã chọn lật công tắc đó về trạng thái trước, dùng chính mã của công tắc gốc, nên không có bản sao logic tweak thứ hai lệch nhau.
• Hoàn tác mọi thay đổi đã ghi đảo ngược mọi thứ đã ghi, mới nhất trước, sau xác nhận. Nếu cùng tweak đổi nhiều lần, nó kết thúc ở trạng thái đã ghi sớm nhất. Khuyên khởi động lại sau đó.
• Chọn hàng xem chi tiết trước hoàn tác. Kiểm tra thời gian và hướng: hoàn tác thay đổi người khác cố ý làm có thể mang lại vấn đề họ đã sửa.

Giới hạn: thay đổi trước tính năng này, thay đổi trong Windows Settings, Group Policy, công cụ khác, hoặc bởi cập nhật không ghi tại đây và không hoàn tác tại đây được. Toggle catalog chỉ liệt kê xem thủ công và không bao giờ tự lật bởi Khôi phục toàn cục, vì tự bật lại Remote Desktop hay chia sẻ sẽ không an toàn. Với hư hại không ghi, dùng Điểm khôi phục hệ thống hoặc sửa cài đặt trực tiếp.",
@"你从现在起更改的每个调整开关都记录在这里：改了什么、何时（本地时间）、类别和方向，关到开或开到关。标为已记录的行可撤销；撤销、全局恢复和还原点行是此工作区所采取行动的审计轨迹。

• 撤销所选更改将那个开关翻回先前状态，使用原开关自己的代码，因此没有第二份发散的调整逻辑副本。
• 撤销所有已记录更改在确认后逆转所有记录，最新优先。若同一调整改了多次，它最终回到最早记录状态。之后建议重启。
• 撤销前选择一行查看详情。检查时间和方向：撤销他人刻意做的更改可能重新引入他们修复的问题。

限制：此功能存在前的更改、在 Windows 设置、组策略、其他工具中或由更新做的更改未记录在此，无法在此撤销。目录开关仅列出供手动审查，永不被全局恢复自动翻转，因为自动重新启用远程桌面或共享不安全。对于未记录的损坏，使用系统还原点或直接修复设置。"),
                S("System Restore Points: one-click safety net", "Điểm khôi phục hệ thống: lưới an toàn một cú bấm", "系统还原点：一键安全网",
@"Create Restore Point is one click: preflight first reads whether System Protection is on for the system drive, Group Policy (DisableSR/DisableConfig), the VSS and shadow-copy provider services, free disk space, shadow-storage used/allocated/max, and the creation-frequency window. The point is named for you with date and time (edit the name if you like), and success is verified by a new sequence number appearing - if Windows skips creation inside its frequency window or policy blocks it, that failure is reported honestly, never as success. If protection is off, you are offered Enable System Protection with an allocation choice; this app never disables protection and refuses to shrink an existing allocation because shrinking can delete points. The same workspace is one click away from Devices & Driver > System Health & Admin Tools (first admin button) and from Ctrl+K.

Theory: System Restore uses Volume Shadow Copy (VSS) snapshots of system files, registry and drivers. It does not back up documents and is not a substitute for a data backup; shadow storage is capped by its allocation, so old points disappear as new ones arrive.",
@"Tạo điểm khôi phục chỉ một cú bấm: kiểm tra trước đọc System Protection có bật cho ổ hệ thống không, Group Policy (DisableSR/DisableConfig), dịch vụ VSS và nhà cung cấp shadow copy, dung lượng đĩa trống, shadow storage đã dùng/đã cấp/tối đa, và cửa sổ tần suất tạo điểm. Điểm được đặt tên sẵn kèm ngày giờ (bạn sửa tên nếu muốn), và thành công được xác minh bằng sequence number mới xuất hiện - nếu Windows bỏ qua việc tạo trong cửa sổ tần suất hoặc policy chặn, thất bại đó được báo trung thực, không bao giờ báo là thành công. Nếu protection đang tắt, bạn được đề nghị Bật System Protection với lựa chọn dung lượng cấp; ứng dụng này không bao giờ tắt protection và từ chối giảm dung lượng hiện có vì giảm có thể xóa điểm. Cùng khu vực này cách một cú bấm từ Thiết bị & Driver > Sức khỏe hệ thống & Công cụ quản trị (nút quản trị đầu tiên) và từ Ctrl+K.

Lý thuyết: System Restore dùng ảnh chụp Volume Shadow Copy (VSS) của file hệ thống, registry và driver. Nó không sao lưu tài liệu và không thay thế sao lưu dữ liệu; shadow storage bị giới hạn bởi dung lượng cấp, nên điểm cũ biến mất khi điểm mới tới.",
@"创建还原点只需一键：预检先读取系统驱动器的系统保护是否开启、组策略（DisableSR/DisableConfig）、VSS 与卷影副本提供程序服务、磁盘可用空间、卷影存储已用/已分配/上限，以及创建频率窗口。还原点会预先以日期和时间命名（可自行修改），成功以出现新的序列号验证——如果 Windows 在频率窗口内跳过创建或策略阻止，会如实报告失败，绝不报为成功。如果保护已关闭，会提供启用系统保护并选择分配大小；本应用永不禁用保护，并拒绝缩小现有分配，因为缩小可能删除还原点。同一工作区可从“设备与驱动 > 系统健康与管理工具”（第一个管理按钮）和 Ctrl+K 一键到达。

理论：系统还原使用系统文件、注册表和驱动的卷影复制（VSS）快照。它不备份文档，也不能替代数据备份；卷影存储受分配上限限制，因此新还原点到来时旧的会消失。"),
                S("2 · Global Restore Defaults", "2 · Khôi phục mặc định toàn cục", "2 · 全局恢复默认",
@"Global Restore Defaults turns disable-style legacy tweak switches that are currently ON back OFF, in bulk. Preview first: the preview list is exactly what will change, and nothing changes during preview. Then two confirmations, because this is a broad reset. Optionally it also restores the 19 CIS Benchmark settings to Windows defaults, the same action as Restore Defaults in the CIS tab.

Subtlety that matters: OFF is not the Windows default for enable-style switches (for example Game Mode, Long Paths, UTC time), so those are kept and listed instead of being blindly turned off. Legacy switch state comes from saved settings, not live Windows probing; the Toggle Catalog is the live view. If preview and catalog disagree, believe the catalog and investigate.

What it does not do: it does not uninstall apps, delete files, remove user accounts, or undo catalog toggles, execution-control blocks, quarantine, or secure-erase actions. Services and protections return toward Windows defaults, which can re-enable things a previous technician disabled for a reason.

Use it when a PC has accumulated unknown tweaks, before handing it to a new user or role, or to test whether tweaks cause a fault. Tip from the app: create a System Restore Point (tab 3) before a large restore, and restart afterwards.",
@"Khôi phục mặc định toàn cục đưa các công tắc tweak cũ kiểu tắt đang BẬT về TẮT, hàng loạt. Xem trước trước: danh sách xem trước là đúng những gì sẽ đổi, và không gì đổi khi xem trước. Rồi hai lần xác nhận, vì đây là reset rộng. Tùy chọn nó cũng khôi phục 19 cài đặt CIS Benchmark về mặc định Windows, cùng hành động Khôi phục mặc định trong tab CIS.

Điểm tinh tế quan trọng: TẮT không phải mặc định Windows cho công tắc kiểu bật (ví dụ Game Mode, Long Paths, giờ UTC), nên chúng được giữ và liệt kê thay vì tắt mù. Trạng thái công tắc cũ lấy từ cài đặt đã lưu, không dò Windows trực tiếp; Danh mục Toggle là góc nhìn trực tiếp. Nếu xem trước và danh mục khác nhau, tin danh mục và điều tra.

Điều nó không làm: không gỡ ứng dụng, không xóa file, không xóa tài khoản người dùng, và không hoàn tác toggle catalog, chặn kiểm soát thực thi, cách ly, hay xóa an toàn. Dịch vụ và bảo vệ trở về hướng mặc định Windows, có thể bật lại thứ kỹ thuật viên trước tắt có lý do.

Dùng nó khi máy tích lũy tweak không rõ, trước bàn giao người dùng hoặc vai trò mới, hoặc kiểm tra tweak có gây lỗi không. Mẹo từ ứng dụng: tạo Điểm khôi phục hệ thống (tab 3) trước khôi phục lớn, và khởi động lại sau.",
@"全局恢复默认批量将当前开启的禁用型旧调整开关关回。先预览：预览列表正是将要改变的，预览期间什么都不变。然后两次确认，因为这是广泛重置。可选地，它还将 19 项 CIS Benchmark 设置恢复为 Windows 默认，与 CIS 选项卡中的恢复默认相同。

重要的微妙之处：关不是启用型开关（例如游戏模式、长路径、UTC 时间）的 Windows 默认，因此那些被保留并列出，而不是盲目关闭。旧开关状态来自保存的设置，不是实时 Windows 探测；开关目录是实时视图。若预览与目录不一致，相信目录并调查。

它不做的事：不卸载应用、不删除文件、不删除用户帐户，也不撤销目录开关、执行控制阻断、隔离或安全擦除操作。服务和保护返回 Windows 默认方向，这可能重新启用先前技术人员有理由禁用的东西。

当电脑积累了未知调整、交给新用户或角色之前，或测试调整是否导致故障时使用它。应用提示：大恢复前创建系统还原点（选项卡 3），之后重启。"),
                S("3 · System Restore Points", "3 · Điểm khôi phục hệ thống", "3 · 系统还原点",
@"A System Restore Point is Windows' own snapshot of system files, registry, drivers and settings at a moment in time. Restoring one rolls the system back to that moment. It is bigger than this app's undo and is the right tool when a driver, update or batch of changes broke Windows itself.

This tab lists existing restore points and creates a new one, verified against the list afterwards. Refresh + Preflight reads the real System Protection state, policy, VSS service, disk space and related diagnostics before you rely on it. VSS (Volume Shadow Copy Service) is the Windows service that takes these snapshots; if it is disabled or the disk is full, restore points silently do not exist.

Things beginners get wrong:
• A restore point is not a file backup. Documents, photos and downloads are not restored; deleted personal files stay deleted. Programs installed after the point may be removed or broken by a restore.
• Windows throttles restore points, typically one per 24 hours, and deletes old ones when the allocated shadow-storage space fills. 'I created one last month' does not guarantee it still exists; check the list.
• System Protection must be ON for the system drive, with enough allocation (the app can enable it and set 5-20% allocation, without disabling protection or shrinking an existing allocation). Enabling it now does not create points in the past.
• Malware can delete restore points, and restoring an infected point can bring malware back. For a compromised PC, follow incident procedure, not just restore.

Create a point before CIS hardening, advanced tweaks, driver work and major updates, and verify it in the list.",
@"Điểm khôi phục hệ thống là bản chụp của chính Windows về file hệ thống, registry, driver và cài đặt tại một thời điểm. Khôi phục một điểm quay lui hệ thống về thời điểm đó. Nó lớn hơn hoàn tác của ứng dụng này và là công cụ đúng khi driver, cập nhật hoặc loạt thay đổi hỏng chính Windows.

Tab này liệt kê điểm khôi phục hiện có và tạo điểm mới, xác minh với danh sách sau đó. Làm mới + kiểm tra trước đọc trạng thái System Protection thật, chính sách, dịch vụ VSS, dung lượng đĩa và chẩn đoán liên quan trước khi bạn dựa vào nó. VSS (Volume Shadow Copy Service) là dịch vụ Windows chụp các bản này; nếu nó tắt hoặc đĩa đầy, điểm khôi phục lặng lẽ không tồn tại.

Điều người mới hay sai:
• Điểm khôi phục không phải sao lưu file. Tài liệu, ảnh và tải xuống không được khôi phục; file cá nhân đã xóa vẫn mất. Chương trình cài sau điểm có thể bị gỡ hoặc hỏng bởi khôi phục.
• Windows giới hạn điểm khôi phục, thường một lần mỗi 24 giờ, và xóa điểm cũ khi dung lượng shadow storage cấp phát đầy. 'Tháng trước tôi tạo một điểm' không đảm bảo nó còn; kiểm tra danh sách.
• System Protection phải BẬT cho ổ hệ thống, với dung lượng đủ (ứng dụng bật được và đặt cấp 5-20%, không tắt bảo vệ hay giảm cấp phát hiện có). Bật bây giờ không tạo điểm trong quá khứ.
• Mã độc có thể xóa điểm khôi phục, và khôi phục điểm nhiễm có thể mang mã độc lại. Với máy bị xâm nhập, theo quy trình sự cố, không chỉ khôi phục.

Tạo điểm trước tăng cường CIS, tweak nâng cao, việc driver và cập nhật lớn, và xác minh trong danh sách.",
@"系统还原点是 Windows 自己在某一时刻对系统文件、注册表、驱动和设置的快照。恢复一个会将系统回滚到那一时刻。它比本应用的撤销更大，当驱动、更新或一批更改破坏 Windows 本身时是正确工具。

此选项卡列出现有还原点并创建新点，之后与列表核对验证。刷新+预检在你依赖它之前读取真实的系统保护状态、策略、VSS 服务、磁盘空间和相关诊断。VSS（卷影复制服务）是拍摄这些快照的 Windows 服务；若它被禁用或磁盘已满，还原点会悄悄不存在。

新手常错之处：
• 还原点不是文件备份。文档、照片和下载不会被恢复；已删除的个人文件仍删除。在该点之后安装的程序可能被恢复移除或破坏。
• Windows 限制还原点，通常每 24 小时一个，并在分配的影子存储空间填满时删除旧点。“我上个月创建了一个”不保证它仍存在；检查列表。
• 系统保护必须对系统驱动器开启，并有足够分配（应用可启用它并设置 5-20% 分配，不禁用保护或缩小现有分配）。现在启用不会在过去创建点。
• 恶意软件可删除还原点，恢复受感染的点可能带回恶意软件。对于被入侵的电脑，遵循事件程序，而不只是恢复。

在 CIS 加固、高级调整、驱动工作和重大更新前创建点，并在列表中验证。"),
                S("Theory: undo, snapshots, backup and recovery", "Lý thuyết: hoàn tác, bản chụp, sao lưu và khôi phục", "理论：撤销、快照、备份与恢复",
@"Four different safety ideas are often confused.

Undo reverses a known change by applying its inverse. It needs a record of what changed, which is why Undo History only covers recorded changes. Snapshot (restore point, shadow copy) captures system state so you can return to a moment, including changes you did not record, at the cost of disk space and coarse granularity. Backup copies data to separate media or cloud so it survives disk failure, theft, ransomware and deletion; a backup that has never been test-restored is a hope, not a control. Recovery is the whole process of returning to working state, which may combine all three plus reinstalling apps and rejoining a domain.

Standards view: ISO/IEC 27001:2022 Annex A 8.13 (information backup: copies, frequency, testing), 8.14 (redundancy), 5.30 (ICT readiness for business continuity) and 8.32 (change management: reversible changes). CIS Controls 3.10/11 style safeguards similarly require recovery capability, not just backup jobs.

Practical order when something breaks: undo the last recorded change; if unknown or system-wide, restore point; if data is lost or the disk failed, backup; if the PC is compromised, incident response first, because restoring can restore the attacker too.",
@"Bốn ý tưởng an toàn khác nhau thường bị nhầm.

Hoàn tác đảo ngược thay đổi đã biết bằng áp dụng nghịch đảo của nó. Nó cần ghi chép điều đã đổi, đó là vì sao Lịch sử hoàn tác chỉ gồm thay đổi đã ghi. Bản chụp (điểm khôi phục, shadow copy) ghi trạng thái hệ thống để bạn về một thời điểm, gồm thay đổi bạn không ghi, đổi lại dung lượng đĩa và độ thô. Sao lưu sao chép dữ liệu sang phương tiện riêng hoặc đám mây để sống sót hỏng đĩa, trộm cắp, ransomware và xóa; bản sao lưu chưa từng kiểm tra khôi phục là hy vọng, không phải kiểm soát. Khôi phục là toàn quy trình về trạng thái làm việc, có thể kết hợp cả ba cộng cài lại ứng dụng và gia nhập lại miền.

Góc nhìn chuẩn: ISO/IEC 27001:2022 Phụ lục A 8.13 (sao lưu thông tin: bản sao, tần suất, kiểm tra), 8.14 (dự phòng), 5.30 (sẵn sàng ICT cho liên tục kinh doanh) và 8.32 (quản lý thay đổi: thay đổi quay lui được). Biện pháp kiểu CIS Controls 3.10/11 cũng yêu cầu khả năng khôi phục, không chỉ tác vụ sao lưu.

Thứ tự thực tế khi hỏng: hoàn tác thay đổi đã ghi cuối; nếu không rõ hoặc toàn hệ thống, điểm khôi phục; nếu mất dữ liệu hoặc hỏng đĩa, sao lưu; nếu máy bị xâm nhập, ứng phó sự cố trước, vì khôi phục có thể khôi phục cả kẻ tấn công.",
@"四个不同的安全理念常被混淆。

撤销通过应用逆操作逆转已知更改。它需要更改记录，这就是撤销历史仅涵盖已记录更改的原因。快照（还原点、卷影副本）捕获系统状态以便返回某一时刻，包括你未记录的更改，代价是磁盘空间和粗粒度。备份将数据复制到单独介质或云，以便在磁盘故障、盗窃、勒索软件和删除后存活；从未测试恢复的备份是希望，不是控制。恢复是返回工作状态的整个过程，可能结合三者加重新安装应用和重新加入域。

标准视角：ISO/IEC 27001:2022 附录 A 8.13（信息备份：副本、频率、测试）、8.14（冗余）、5.30（业务连续性的 ICT 就绪）和 8.32（变更管理：可逆更改）。CIS Controls 3.10/11 风格的保障同样要求恢复能力，而不只是备份任务。

出问题时的实际顺序：撤销最后记录的更改；若未知或全系统，用还原点；若数据丢失或磁盘故障，用备份；若电脑被入侵，先事件响应，因为恢复也可能恢复攻击者。"),
            };
            map["browserAccountTab"] = new[] {
                S("About Browser & Account Security", "Giới thiệu Bảo mật Trình duyệt & Tài khoản", "关于浏览器与帐户安全",
@"This workspace is a posture check in six tabs: Browsers & Extensions, Accounts & Sign-in, Guidance, BitLocker, Certificates and Quick Inspection. Saved passwords are never extracted or restored, and cookie values/session tokens are never read; Quick Inspection uses cookie metadata counts only. Badges are review prompts, not accusations and never malware verdicts.

Why browsers and accounts together: most account takeovers today do not break encryption; they steal a session cookie, trick a user with a malicious extension, reuse a leaked password, or bypass a missing second factor. The browser is where work happens, and the account is the key to it, so a helpdesk checks both.

How to use it:
• Open the tab or Refresh to collect. Collection is read-only; administrator rights give a fuller view, and a partial view is labelled as such.
• Work the HIGH-ATTENTION and REVIEW items first, export CSV for the ticket or audit note, and record decisions (kept, removed, escalated).
• Anything the app cannot verify locally is labelled not verifiable, never guessed. Cloud MFA status is the main example.

This supports ISO/IEC 27001:2022 Annex A 5.15/5.17 (access control and authentication information), 8.7 (malware), 8.9 (configuration) and 8.13/8.24 where BitLocker recovery keys are concerned.",
@"Khu vực này là kiểm tra tư thế trong sáu tab: Trình duyệt & Extension, Tài khoản & Đăng nhập, Hướng dẫn, BitLocker, Chứng chỉ và Kiểm tra nhanh. Không bao giờ trích xuất hay khôi phục mật khẩu đã lưu, và không bao giờ đọc giá trị cookie/token phiên; Kiểm tra nhanh chỉ dùng đếm metadata cookie. Huy hiệu là nhắc xem xét, không phải cáo buộc và không bao giờ là phán quyết mã độc.

Vì sao trình duyệt và tài khoản cùng nhau: hầu hết chiếm tài khoản ngày nay không phá mã hóa; chúng trộm cookie phiên, lừa người dùng bằng extension độc, dùng lại mật khẩu rò rỉ, hoặc vượt qua yếu tố thứ hai còn thiếu. Trình duyệt là nơi công việc diễn ra, và tài khoản là chìa khóa, nên helpdesk kiểm tra cả hai.

Cách dùng:
• Mở tab hoặc Làm mới để thu thập. Thu thập chỉ đọc; quyền quản trị cho góc nhìn đầy đủ hơn, và góc nhìn một phần được ghi nhãn như vậy.
• Xử lý mục HIGH-ATTENTION và REVIEW trước, xuất CSV cho ticket hoặc biên bản kiểm toán, và ghi quyết định (giữ, gỡ, chuyển cấp).
• Mọi thứ ứng dụng không xác minh cục bộ được ghi không xác minh được, không bao giờ đoán. Trạng thái MFA đám mây là ví dụ chính.

Việc này hỗ trợ ISO/IEC 27001:2022 Phụ lục A 5.15/5.17 (kiểm soát truy cập và thông tin xác thực), 8.7 (mã độc), 8.9 (cấu hình) và 8.13/8.24 nơi liên quan recovery key BitLocker.",
@"此工作区是六个选项卡的态势检查：浏览器与扩展、帐户与登录、指导、BitLocker、证书和快速检查。永不提取或恢复已保存密码，永不读取 cookie 值/会话令牌；快速检查仅使用 cookie 元数据计数。徽章是审查提示，不是控诉，也永不是恶意软件判定。

为何浏览器和帐户在一起：今天大多数帐户接管不破解加密；它们窃取会话 cookie、用恶意扩展欺骗用户、重用泄露密码，或绕过缺失的第二因素。浏览器是工作发生的地方，帐户是其钥匙，因此服务台两者都查。

如何使用：
• 打开选项卡或刷新以收集。收集是只读的；管理员权限提供更完整视图，部分视图会如此标注。
• 先处理 HIGH-ATTENTION 和 REVIEW 项，导出 CSV 用于工单或审计备注，并记录决定（保留、移除、上报）。
• 应用无法本地验证的任何内容都标注为不可验证，永不猜测。云 MFA 状态是主要例子。

这支持 ISO/IEC 27001:2022 附录 A 5.15/5.17（访问控制与身份验证信息）、8.7（恶意软件）、8.9（配置）以及涉及 BitLocker 恢复密钥时的 8.13/8.24。"),
                S("1 · Browsers & Extensions", "1 · Trình duyệt & Extension", "1 · 浏览器与扩展",
@"This tab inventories installed browsers, their versions, profiles and extensions. Chrome/Edge extensions are read from each profile's Extensions folder manifest.json; Firefox from extensions.json. Select an extension to see its permissions, host access and explanation. Search and filter by badge: LOW, REVIEW, HIGH-ATTENTION.

How to read a badge:
• LOW: nothing unusual observed. Still remove extensions nobody uses; unused code is still attack surface.
• REVIEW: permissions or behaviour worth a human look, for example broad host access (can read/change data on many sites), sideloaded or unknown source, or a category that legitimately needs power such as ad-blocking or password managers. Legitimate tools get REVIEW too; the badge asks a question, it does not answer it.
• HIGH-ATTENTION: combinations a helpdesk should resolve promptly, such as very broad access plus unknown publisher, or an extension the user does not recognize. Unrecognized is the key signal: ask the user, and if nobody can explain it, remove it in the browser and note it in the ticket.

Extensions run inside the browser with the user's session, so a malicious one can read pages, inject content, steal cookies and bypass MFA after sign-in. Prefer store installs (they update and are reviewed), re-check after installing new software that may bundle extensions, and keep the browser itself updated; version is shown here for that reason. Removal is done in the browser, not by deleting profile folders by hand.",
@"Tab này kiểm kê trình duyệt đã cài, phiên bản, profile và extension. Extension Chrome/Edge đọc từ manifest.json trong thư mục Extensions của từng profile; Firefox từ extensions.json. Chọn extension xem quyền, truy cập host và giải thích. Tìm kiếm và lọc theo huy hiệu: LOW, REVIEW, HIGH-ATTENTION.

Cách đọc huy hiệu:
• LOW: không thấy điều lạ. Vẫn gỡ extension không ai dùng; mã không dùng vẫn là bề mặt tấn công.
• REVIEW: quyền hoặc hành vi đáng người xem, ví dụ truy cập host rộng (đọc/sửa dữ liệu trên nhiều trang), cài ngoài hoặc nguồn lạ, hoặc loại hợp lệ cần quyền mạnh như chặn quảng cáo hay quản lý mật khẩu. Công cụ hợp lệ cũng bị REVIEW; huy hiệu đặt câu hỏi, không trả lời nó.
• HIGH-ATTENTION: kết hợp helpdesk nên xử lý nhanh, như truy cập rất rộng cộng nhà phát hành lạ, hoặc extension người dùng không nhận ra. Không nhận ra là tín hiệu chính: hỏi người dùng, và nếu không ai giải thích được, gỡ trong trình duyệt và ghi ticket.

Extension chạy trong trình duyệt với phiên người dùng, nên extension độc có thể đọc trang, chèn nội dung, trộm cookie và vượt MFA sau đăng nhập. Ưu tiên cài từ store (chúng cập nhật và được xét duyệt), kiểm tra lại sau cài phần mềm mới có thể kèm extension, và giữ trình duyệt cập nhật; phiên bản hiện tại đây vì lý do đó. Gỡ thực hiện trong trình duyệt, không xóa thư mục profile bằng tay.",
@"此选项卡清点已安装浏览器、版本、配置文件和扩展。Chrome/Edge 扩展从每个配置文件的 Extensions 文件夹 manifest.json 读取；Firefox 从 extensions.json 读取。选择扩展查看其权限、主机访问和解释。按徽章搜索和筛选：LOW、REVIEW、HIGH-ATTENTION。

如何读徽章：
• LOW：未观察到异常。仍移除无人使用的扩展；未用代码仍是攻击面。
• REVIEW：权限或行为值得人工查看，例如广泛主机访问（可读取/更改许多站点数据）、侧载或未知来源，或合法需要强大权限的类别如广告拦截或密码管理器。合法工具也会 REVIEW；徽章提出问题，不回答问题。
• HIGH-ATTENTION：服务台应迅速解决的组合，如非常广泛的访问加未知发布者，或用户不认识的扩展。不认识是关键信号：询问用户，若无人能解释，在浏览器中移除并记入工单。

扩展在浏览器内以用户会话运行，因此恶意扩展可读取页面、注入内容、窃取 cookie 并在登录后绕过 MFA。优先商店安装（它们更新且经审查），安装可能捆绑扩展的新软件后重新检查，并保持浏览器本身更新；版本在此显示正是为此。移除在浏览器中进行，不要手动删除配置文件文件夹。"),
                S("2 · Accounts & Sign-in", "2 · Tài khoản & Đăng nhập", "2 · 帐户与登录",
@"This tab lists local users and Administrators group members, account kind, admin status, password-required/expires flags, disabled or locked state, and the local password and lockout policy. Select an account for details, administrator members and collection notes.

What to look for:
• Too many administrators. Daily work should be a standard account; keep one named administrator account for elevation. Disable built-in Administrator and Guest unless deliberately needed. Every extra admin is another account whose compromise owns the PC.
• Accounts nobody recognizes, old staff accounts still enabled, or a shared account with a known password. Disable first, delete later after checking files and ownership.
• Password policy: length and expiry flags, and lockout threshold. A threshold such as 10 failed sign-ins slows guessing; 0 means accounts never lock out, which invites unlimited password guessing against local and remote sign-in.
• Locked or disabled state that explains a sign-in ticket, before resetting anything.

Honest limits: this app can probe local accounts and policy, but cannot verify whether a Microsoft, Entra or Google account has MFA on, or whether Windows Hello PIN/face/fingerprint is enrolled (the documented Hello probe is a WinRT/UWP API not available to this desktop app). Those are labelled not verifiable and checked in Settings > Accounts > Sign-in options or the identity provider, never guessed.",
@"Tab này liệt kê người dùng cục bộ và thành viên nhóm Administrators, loại tài khoản, trạng thái admin, cờ bắt buộc/hết hạn mật khẩu, trạng thái tắt hoặc khóa, và policy mật khẩu, khóa cục bộ. Chọn tài khoản xem chi tiết, thành viên quản trị và ghi chú thu thập.

Điều cần tìm:
• Quá nhiều quản trị viên. Việc hằng ngày nên là tài khoản thường; giữ một tài khoản quản trị có tên riêng cho nâng quyền. Tắt Administrator tích hợp và Guest trừ khi thật sự cần. Mỗi admin thêm là tài khoản nữa mà xâm nhập nó sở hữu máy.
• Tài khoản không ai nhận ra, tài khoản nhân viên cũ còn bật, hoặc tài khoản dùng chung mật khẩu ai cũng biết. Tắt trước, xóa sau khi kiểm tra file và sở hữu.
• Policy mật khẩu: độ dài và cờ hết hạn, và ngưỡng khóa. Ngưỡng như 10 lần đăng nhập sai làm chậm dò; 0 nghĩa tài khoản không bao giờ khóa, mời dò mật khẩu không giới hạn vào đăng nhập cục bộ và từ xa.
• Trạng thái khóa hoặc tắt giải thích ticket đăng nhập, trước khi đặt lại bất cứ thứ gì.

Giới hạn trung thực: ứng dụng kiểm tra được tài khoản và policy cục bộ, nhưng không xác minh được tài khoản Microsoft, Entra hay Google đã bật MFA chưa, hay Windows Hello PIN/khuôn mặt/vân tay đã đăng ký chưa (API kiểm tra Hello là WinRT/UWP, không dùng được trong ứng dụng desktop này). Chúng ghi không xác minh được và kiểm tra trong Settings > Accounts > Sign-in options hoặc nhà cung cấp danh tính, không bao giờ đoán.",
@"此选项卡列出本地用户和 Administrators 组成员、帐户类型、管理员状态、密码必需/过期标志、禁用或锁定状态，以及本地密码和锁定策略。选择帐户查看详情、管理员成员和收集备注。

要查找什么：
• 管理员太多。日常工作应是标准帐户；保留一个具名管理员帐户用于提权。除非刻意需要，禁用内置 Administrator 和 Guest。每个额外管理员都是另一个被入侵即拥有电脑的帐户。
• 无人认识的帐户、仍启用的旧员工帐户，或密码人尽皆知的共享帐户。先禁用，检查文件和所有权后再删除。
• 密码策略：长度和过期标志，以及锁定阈值。如 10 次失败登录的阈值减慢猜测；0 意味着帐户永不锁定，招致对本地和远程登录的无限密码猜测。
• 解释登录工单的锁定或禁用状态，在重置任何内容之前。

诚实限制：此应用可探测本地帐户和策略，但无法验证 Microsoft、Entra 或 Google 帐户是否开启 MFA，或 Windows Hello PIN/面部/指纹是否已注册（记录的 Hello 探测是 WinRT/UWP API，此桌面应用不可用）。这些标注为不可验证，在设置 > 帐户 > 登录选项或身份提供者中检查，永不猜测。"),
                S("3 · Guidance: MFA and account posture", "3 · Hướng dẫn: MFA và tư thế tài khoản", "3 · 指导：MFA 与帐户态势",
@"Guidance is a two-minute checklist in the app language, because MFA itself lives on the identity provider, not on this PC. MFA (multi-factor authentication) means proving identity with more than a password: something you know plus something you have (authenticator app, security key) or are (fingerprint, face). A stolen password alone then does not open the account.

The checklist, in order:
• Microsoft account: account.microsoft.com > Security > Advanced security options, turn on two-step verification / Microsoft Authenticator. Do the equivalent in Entra ID or Google Workspace for work accounts, per IT policy.
• Windows Hello: Settings > Accounts > Sign-in options, set a PIN and, if hardware supports it, face or fingerprint. Hello PIN/biometric data is tied to this device (TPM-backed) and is not readable by apps; a PIN here is not a weak password sent over the network.
• Separate admin: daily work in a standard account, one named administrator for elevation, built-in Administrator and Guest disabled unless needed.
• Extensions: remove REVIEW/HIGH-ATTENTION extensions the user does not recognize; prefer store installs and re-check after new software.
• Lockout policy: a threshold slows guessing; 0 means never lock out.

Phishing-resistant MFA (security keys, passkeys, Windows Hello for Business) beats SMS codes, which can be SIM-swapped or phished. Where only SMS is available, it is still far better than password-only. Record in the ticket what was enabled and where, never the codes or keys themselves. This is ISO/IEC 27001:2022 Annex A 5.17 and 8.5 (secure authentication) in practice.",
@"Hướng dẫn là danh sách hai phút bằng ngôn ngữ ứng dụng, vì MFA nằm ở nhà cung cấp danh tính, không trên máy này. MFA (xác thực đa yếu tố) nghĩa chứng minh danh tính bằng hơn mật khẩu: thứ bạn biết cộng thứ bạn có (ứng dụng xác thực, khóa bảo mật) hoặc thứ bạn là (vân tay, khuôn mặt). Mật khẩu bị trộm một mình khi đó không mở tài khoản.

Danh sách, theo thứ tự:
• Tài khoản Microsoft: account.microsoft.com > Security > Advanced security options, bật xác minh hai bước / Microsoft Authenticator. Làm tương đương trong Entra ID hoặc Google Workspace cho tài khoản công việc, theo chính sách IT.
• Windows Hello: Settings > Accounts > Sign-in options, đặt PIN và, nếu phần cứng hỗ trợ, khuôn mặt hoặc vân tay. PIN/sinh trắc Hello gắn thiết bị này (TPM hỗ trợ) và ứng dụng không đọc được; PIN tại đây không phải mật khẩu yếu gửi qua mạng.
• Tách admin: việc hằng ngày tài khoản thường, một quản trị có tên riêng cho nâng quyền, Administrator tích hợp và Guest tắt trừ khi cần.
• Extension: gỡ extension REVIEW/HIGH-ATTENTION người dùng không nhận ra; ưu tiên cài store và kiểm tra lại sau phần mềm mới.
• Policy khóa: ngưỡng làm chậm dò; 0 nghĩa không bao giờ khóa.

MFA chống phishing (khóa bảo mật, passkey, Windows Hello for Business) hơn mã SMS, thứ có thể bị SIM-swap hoặc phishing. Nơi chỉ có SMS, nó vẫn tốt hơn nhiều chỉ mật khẩu. Ghi ticket điều đã bật và ở đâu, không bao giờ ghi mã hay khóa. Đây là ISO/IEC 27001:2022 Phụ lục A 5.17 và 8.5 (xác thực an toàn) trong thực tế.",
@"指导是应用语言的两分钟清单，因为 MFA 本身在身份提供者上，不在这台电脑上。MFA（多因素身份验证）意味着用不止密码证明身份：你知道的加你拥有的（验证器应用、安全密钥）或你本身（指纹、面部）。仅被盗密码不能打开帐户。

清单，按顺序：
• Microsoft 帐户：account.microsoft.com > Security > Advanced security options，开启两步验证/Microsoft Authenticator。工作帐户在 Entra ID 或 Google Workspace 中按 IT 策略做等同操作。
• Windows Hello：设置 > 帐户 > 登录选项，设置 PIN，如硬件支持则面部或指纹。Hello PIN/生物识别数据绑定此设备（TPM 支持），应用不可读；这里的 PIN 不是通过网络发送的弱密码。
• 分离管理员：日常工作用标准帐户，一个具名管理员用于提权，内置 Administrator 和 Guest 除非需要否则禁用。
• 扩展：移除用户不认识的 REVIEW/HIGH-ATTENTION 扩展；优先商店安装，新软件后重新检查。
• 锁定策略：阈值减慢猜测；0 意味着永不锁定。

抗钓鱼 MFA（安全密钥、通行密钥、Windows Hello for Business）优于 SMS 代码，后者可被 SIM 交换或钓鱼。仅有 SMS 时，它仍远优于仅密码。在工单中记录启用了什么、在哪里，永不记录代码或密钥本身。这是实践中的 ISO/IEC 27001:2022 附录 A 5.17 和 8.5（安全身份验证）。"),
                S("4 · BitLocker", "4 · BitLocker", "4 · BitLocker",
@"BitLocker encrypts a whole volume so a removed or stolen drive cannot be read on another PC. This tab is read-only status per volume: protection on/off, encrypted percentage, conversion state, and key protector types only (for example TPM, PIN, recovery password). It does not turn BitLocker on or off; that is done in Windows, deliberately.

How to read it:
• Protection ON plus Fully Encrypted is the healthy state for a laptop. Protection OFF or suspended on an encrypted volume means the key is effectively available and the encryption is not protecting you right now; find out why it was suspended (update, firmware, troubleshooting) and resume it.
• A recovery-password protector should exist ('Yes, back it up'). Protection ON with no recovery password is a data-loss trap: if the TPM/PIN path fails, you may lose access to the volume.
• 'View recovery key' shows the selected volume's recovery password only after explicit confirmation and administrator rights, in a masked dialog that clears and closes itself after 30 seconds. It is never copied or logged by the app. Anyone who sees or copies that key can unlock the volume, so check nobody is watching or screen-sharing, and never put the key in a ticket, email or chat.

Back up each volume's recovery password separately from the PC: Microsoft account, Active Directory or Entra ID escrow for work PCs, or printed/USB stored apart. Re-check after re-keying or motherboard/TPM changes. Retiring or transferring the PC: see Secure Erase Purge/Destroy, because removing key protectors is only crypto-erase when every copy of the key is destroyed.",
@"BitLocker mã hóa toàn ổ để ổ bị tháo hoặc trộm không đọc được trên máy khác. Tab này là trạng thái chỉ đọc từng ổ: bảo vệ bật/tắt, phần trăm đã mã hóa, trạng thái chuyển đổi, và chỉ loại key protector (ví dụ TPM, PIN, recovery password). Nó không bật hay tắt BitLocker; việc đó làm trong Windows, cố ý.

Cách đọc:
• Bảo vệ BẬT cộng Đã mã hóa hoàn toàn là trạng thái khỏe cho laptop. Bảo vệ TẮT hoặc tạm dừng trên ổ đã mã hóa nghĩa khóa thực tế sẵn có và mã hóa không bảo vệ bạn lúc này; tìm vì sao nó tạm dừng (cập nhật, firmware, sửa lỗi) và tiếp tục nó.
• Nên có recovery-password protector ('Có, sao lưu nó'). Bảo vệ BẬT mà không recovery password là bẫy mất dữ liệu: nếu đường TPM/PIN hỏng, bạn có thể mất quyền truy cập ổ.
• 'Xem recovery key' hiện recovery password của ổ đã chọn chỉ sau xác nhận rõ và quyền quản trị, trong hộp thoại che key tự xóa và đóng sau 30 giây. Ứng dụng không bao giờ sao chép hay ghi log nó. Bất kỳ ai thấy hoặc sao chép key đó đều mở được ổ, hãy chắc không ai xem hay chia sẻ màn hình, và không bao giờ đặt key vào ticket, email hay chat.

Sao lưu recovery password từng ổ riêng khỏi máy: tài khoản Microsoft, Active Directory hoặc Entra ID cho máy công việc, hoặc in/USB cất riêng. Kiểm tra lại sau đổi key hoặc thay mainboard/TPM. Loại bỏ hoặc chuyển máy: xem Secure Erase Purge/Destroy, vì gỡ key protector chỉ là crypto-erase khi mọi bản sao khóa bị hủy.",
@"BitLocker 加密整个卷，使被移除或被盗的驱动器无法在另一台电脑上读取。此选项卡是每卷只读状态：保护开/关、加密百分比、转换状态，以及仅密钥保护器类型（例如 TPM、PIN、恢复密码）。它不开启或关闭 BitLocker；那是特意在 Windows 中做的。

如何读：
• 保护开启加完全加密是笔记本的健康状态。加密卷上保护关闭或暂停意味着密钥实际上可用，加密此刻不保护你；查明为何暂停（更新、固件、排障）并恢复它。
• 应存在恢复密码保护器（“是，备份它”）。保护开启但无恢复密码是数据丢失陷阱：若 TPM/PIN 路径失败，你可能失去卷访问。
• “查看恢复密钥”仅在明确确认和管理员权限后显示所选卷的恢复密码，在 30 秒后自清除并关闭的遮罩对话框中。应用永不复制或记录它。任何看到或复制该密钥的人都能解锁卷，因此确保无人观看或共享屏幕，永不将密钥放入工单、邮件或聊天。

将每卷恢复密码与电脑分开备份：Microsoft 帐户、工作电脑的 Active Directory 或 Entra ID 托管，或打印/USB 分开存放。重新密钥或主板/TPM 更换后重新检查。退役或转让电脑：见安全擦除 Purge/Destroy，因为移除密钥保护器仅当密钥的每个副本都被销毁时才是加密擦除。"),
                S("6 · Browser Quick Inspection", "6 · Kiểm tra nhanh trình duyệt", "6 · 浏览器快速检查",
@"Quick Inspection is lazy: it is built and reads profile data only when opened. Databases are copied to a temp folder and the copies are opened read-only, so a running browser is not locked and the live profile is not modified by inspection.

What it shows: history URL/visit counts and top domains (full history URLs stay out of the list), recent downloads with source domain, extension count, startup pages/homepage and default search provider, and cookie metadata by host: counts, Secure/HttpOnly/persistent flags, expired count, latest expiry, and a third-party-like estimate (cookie domain never seen in history domains; a heuristic, not proof of tracking).

Hijack checks flag startup/search URLs that are plain HTTP, IP hosts, shortlinks, punycode or brand look-alikes, and unusual search providers. Confirm with the user before changing anything; many legitimate company portals and search tools look unusual.

URL checker: paste a URL for heuristic scoring (HTTPS, shortlink, IP host, @ trick, many subdomains, high-abuse TLD, brand-in-wrong-domain, long URL, odd port) plus your local allow/block domain policy. It is not a reputation service and LOW is not a safety guarantee.

Writes, both confirmed and backup-first with the browser closed: delete cookies for one selected host (you are signed out of that host), and merge previewed bookmarks into Chrome/Edge. Bookmark export writes standard HTML; import preview counts new/duplicate/unsafe items before anything changes.

Hard boundary: saved passwords are never extracted, restored, listed or queried. Cookie values and session tokens are never selected, displayed, exported or logged; only host/expiry/flag metadata is counted. This follows ISO/IEC 27001:2022 Annex A 5.17/8.5 (authentication information), 8.7 (malware) and 8.9 (configuration).",
@"Kiểm tra nhanh là lazy: chỉ dựng và đọc dữ liệu profile khi mở. Cơ sở dữ liệu được sao chép sang thư mục tạm và bản sao mở chỉ đọc, nên trình duyệt đang chạy không bị khóa và profile thật không bị sửa khi kiểm tra.

Nó hiện: số URL/lượt thăm lịch sử và tên miền hàng đầu (URL lịch sử đầy đủ không vào danh sách), tải xuống gần đây kèm tên miền nguồn, số extension, trang khởi động/trang chủ và nhà cung cấp tìm kiếm mặc định, và metadata cookie theo host: số lượng, cờ Secure/HttpOnly/bền, số hết hạn, hạn muộn nhất, và ước lượng giống bên thứ ba (tên miền cookie chưa từng thấy trong tên miền lịch sử; heuristic, không phải bằng chứng theo dõi).

Kiểm tra chiếm trang gắn cờ URL khởi động/tìm kiếm là HTTP thường, host IP, link rút gọn, punycode hoặc giả mạo thương hiệu, và nhà cung cấp tìm kiếm lạ. Xác nhận với người dùng trước khi thay đổi; nhiều cổng công ty và công cụ tìm kiếm hợp lệ trông lạ.

Kiểm tra URL: dán URL để chấm heuristic (HTTPS, link rút gọn, host IP, mẹo @, nhiều subdomain, TLD lạm dụng cao, thương hiệu trong tên miền sai, URL dài, cổng lạ) cộng chính sách cho phép/chặn tên miền cục bộ. Nó không phải dịch vụ uy tín và LOW không đảm bảo an toàn.

Ghi, cả hai đều xác nhận và sao lưu trước khi đóng trình duyệt: xóa cookie của một host đã chọn (bạn bị đăng xuất khỏi host đó), và gộp bookmark đã xem trước vào Chrome/Edge. Xuất bookmark ghi HTML chuẩn; xem trước nhập đếm mục mới/trùng/không an toàn trước khi thay đổi.

Ranh giới cứng: mật khẩu đã lưu không bao giờ bị trích xuất, khôi phục, liệt kê hay truy vấn. Giá trị cookie và token phiên không bao giờ bị chọn, hiện, xuất hay ghi log; chỉ metadata host/hạn/cờ được đếm. Điều này theo ISO/IEC 27001:2022 Phụ lục A 5.17/8.5 (thông tin xác thực), 8.7 (mã độc) và 8.9 (cấu hình).",
@"快速检查是懒加载：仅在打开时构建并读取配置文件数据。数据库复制到临时文件夹，副本只读打开，因此运行中的浏览器不被锁定，检查不修改真实配置文件。

它显示：历史 URL/访问计数和热门域名（完整历史 URL 不进入列表）、带来源域名的最近下载、扩展数量、启动页/主页和默认搜索引擎，以及按主机的 cookie 元数据：计数、Secure/HttpOnly/持久标志、过期计数、最晚过期，以及疑似第三方估计（cookie 域名从未出现在历史域名中；启发式，不是跟踪证明）。

劫持检查标记纯 HTTP、IP 主机、短链接、punycode 或品牌仿冒的启动/搜索 URL，以及异常搜索引擎。更改前与用户确认；许多合法公司门户和搜索工具看起来异常。

URL 检查器：粘贴 URL 进行启发式评分（HTTPS、短链接、IP 主机、@ 技巧、许多子域名、高滥用 TLD、错误域名中的品牌、长 URL、异常端口）加你的本地允许/阻止域名策略。它不是信誉服务，LOW 不是安全保证。

写入，两者都需确认、关闭浏览器并先备份：删除一个所选主机的 cookie（你将退出该主机），以及将已预览书签合并到 Chrome/Edge。书签导出写入标准 HTML；导入预览在更改前计数新增/重复/不安全项。

硬边界：已保存密码永不被提取、恢复、列出或查询。Cookie 值和会话令牌永不被选择、显示、导出或记录；仅计数主机/过期/标志元数据。这遵循 ISO/IEC 27001:2022 附录 A 5.17/8.5（身份验证信息）、8.7（恶意软件）和 8.9（配置）。"),
                S("5 · Certificates (read-only)", "5 · Chứng chỉ (chỉ đọc)", "5 · 证书（只读）",
@"The Certificates tab lists CurrentUser and LocalMachine certificates soonest-expiry first, highlighting expired and 30/60/90-day windows for VPN, Wi-Fi and code-signing renewal planning. It is read-only and never reads, shows or exports private keys. Expired root/CA entries are common; removal is an IT trust decision in certmgr, not here.",
@"Tab Chứng chỉ liệt kê chứng chỉ CurrentUser và LocalMachine, hết hạn sớm nhất ở trên, tô màu đã hết hạn và mốc 30/60/90 ngày để lên kế hoạch gia hạn VPN, Wi-Fi, ký số. Chỉ đọc, không bao giờ đọc, hiện hay xuất khóa riêng. Chứng chỉ root/CA hết hạn là bình thường; gỡ bỏ là quyết định tin cậy của IT trong certmgr, không phải tại đây.",
@"证书选项卡按到期先后列出 CurrentUser 和 LocalMachine 证书，高亮已过期及 30/60/90 天窗口，以便规划 VPN、Wi-Fi 和代码签名续订。它是只读的，永远不会读取、显示或导出私钥。过期的根/CA 条目很常见；删除是 IT 在 certmgr 中的信任决策，不在此处。"),
                S("Theory: credential stores, sessions and disk encryption", "Lý thuyết: kho thông tin xác thực, phiên và mã hóa đĩa", "理论：凭据存储、会话与磁盘加密",
@"Browsers store passwords, cookies and session tokens in profile databases, protected by the operating system user account and, on Windows, DPAPI (Data Protection API) encryption tied to that user. That protection stops another user or a copied profile folder being read casually; it does not stop malware or a malicious extension running as the signed-in user, which is why extension hygiene and not running unknown programs matter more than the store's encryption.

A session cookie is a bearer token: whoever presents it is treated as signed in, often without MFA again. Stealing cookies is therefore account takeover without a password. Shorter sessions, signing out of sensitive sites, and phishing-resistant MFA reduce that risk; clearing cookies on a shared PC is basic hygiene.

BitLocker uses AES encryption (128-bit or 256-bit, XTS mode on modern Windows) with a volume master key protected by key protectors: TPM (chip on the motherboard that releases the key only if boot measurements look untampered), optional PIN, and the 48-digit recovery password. Encryption protects data at rest, powered off or drive removed. It does not protect a running, unlocked, signed-in PC from malware or a thief who takes it awake. That is why screen lock, Hello/PIN, and shutting down (not just sleeping) when travelling complete the picture.

Standards: ISO/IEC 27001:2022 Annex A 8.24 (cryptography), 8.10/7.10 (media handling and disposal link to Secure Erase), 5.17/8.5 (authentication), 8.7 (malware).",
@"Trình duyệt lưu mật khẩu, cookie và token phiên trong cơ sở dữ liệu profile, bảo vệ bởi tài khoản người dùng hệ điều hành và, trên Windows, mã hóa DPAPI (Data Protection API) gắn người dùng đó. Bảo vệ đó ngăn người dùng khác hoặc thư mục profile sao chép bị đọc tùy tiện; nó không ngăn mã độc hay extension độc chạy như người dùng đã đăng nhập, đó là vì sao vệ sinh extension và không chạy chương trình lạ quan trọng hơn mã hóa của kho.

Cookie phiên là token bearer: ai trình nó được coi đã đăng nhập, thường không MFA lại. Trộm cookie vì vậy là chiếm tài khoản không cần mật khẩu. Phiên ngắn hơn, đăng xuất trang nhạy cảm, và MFA chống phishing giảm rủi ro đó; xóa cookie trên máy dùng chung là vệ sinh cơ bản.

BitLocker dùng mã hóa AES (128-bit hoặc 256-bit, chế độ XTS trên Windows hiện đại) với khóa chính ổ bảo vệ bởi key protector: TPM (chip trên mainboard chỉ nhả khóa nếu đo khởi động trông không bị can thiệp), PIN tùy chọn, và recovery password 48 chữ số. Mã hóa bảo vệ dữ liệu khi nghỉ, tắt nguồn hoặc tháo ổ. Nó không bảo vệ máy đang chạy, mở khóa, đã đăng nhập khỏi mã độc hay kẻ trộm lấy máy lúc thức. Đó là vì sao khóa màn hình, Hello/PIN, và tắt máy (không chỉ ngủ) khi đi lại hoàn thiện bức tranh.

Chuẩn: ISO/IEC 27001:2022 Phụ lục A 8.24 (mật mã), 8.10/7.10 (xử lý và loại bỏ phương tiện liên kết Secure Erase), 5.17/8.5 (xác thực), 8.7 (mã độc).",
@"浏览器将密码、cookie 和会话令牌存储在配置文件数据库中，受操作系统用户帐户保护，在 Windows 上受绑定该用户的 DPAPI（数据保护 API）加密保护。该保护阻止其他用户或复制的配置文件文件夹被随意读取；它不阻止以已登录用户运行的恶意软件或恶意扩展，这就是扩展卫生和不运行未知程序比存储加密更重要的原因。

会话 cookie 是 bearer 令牌：谁出示它就被视为已登录，通常无需再次 MFA。因此窃取 cookie 是无需密码的帐户接管。更短会话、退出敏感站点和抗钓鱼 MFA 降低该风险；在共享电脑上清除 cookie 是基本卫生。

BitLocker 使用 AES 加密（128 位或 256 位，现代 Windows 上 XTS 模式），卷主密钥受密钥保护器保护：TPM（主板芯片，仅当启动测量看起来未被篡改时释放密钥）、可选 PIN 和 48 位恢复密码。加密保护静止数据，关机或移除驱动器时。它不保护正在运行、解锁、已登录的电脑免受恶意软件或拿走唤醒电脑的窃贼。这就是屏幕锁定、Hello/PIN 和旅行时关机（不只是睡眠）完善图景的原因。

标准：ISO/IEC 27001:2022 附录 A 8.24（密码学）、8.10/7.10（介质处理与处置，关联安全擦除）、5.17/8.5（身份验证）、8.7（恶意软件）。"),
            };
            map["yaraScannerTab"] = new[] {
                S("About YARA Scanner (Threat Triage)", "Giới thiệu Quét YARA (Phân loại mối đe dọa)", "关于 YARA 扫描器（威胁分诊）",
@"YARA is a pattern-matching tool used by security researchers to describe malware families: a rule says 'a file or process memory containing these strings, byte patterns or conditions is interesting'. This workspace runs the official yara64.exe engine with rules you choose, against folders, files, quick targets or a running process, and helps you triage matches: investigate, quarantine, report.

Set expectations correctly:
• A match is an indicator for investigation, not proof of malware or compromise. Legitimate files can match a broad rule (false positive), and real malware can match no rule (false negative). Rules only find what they describe.
• No match on a completed scan is not a guarantee of safety. An incomplete, cancelled or timed-out scan is not clean at all; the verdict says Incomplete and you must rescan.
• YARA complements, and does not replace, Defender/antivirus, patching, execution control and backups. Think of it as a targeted second opinion and evidence collector for a ticket.

The six tabs follow the workflow: 1 Scan Targets, 2 Rules & Engine, 3 Findings & Report, 4 Quarantine, 5 Rule Pack & Weekly Scan, 6 URL / File Check. Start at tab 2 once to confirm the engine and rules exist, then scan from tab 1.",
@"YARA là công cụ khớp mẫu nhà nghiên cứu bảo mật dùng mô tả họ mã độc: quy tắc nói 'file hoặc bộ nhớ tiến trình chứa chuỗi, mẫu byte hoặc điều kiện này là đáng chú ý'. Khu vực này chạy engine yara64.exe chính thức với quy tắc bạn chọn, chống thư mục, file, mục tiêu nhanh hoặc tiến trình đang chạy, và giúp phân loại kết quả khớp: điều tra, cách ly, báo cáo.

Đặt kỳ vọng đúng:
• Khớp là dấu hiệu điều tra, không phải bằng chứng mã độc hay xâm nhập. File hợp lệ có thể khớp quy tắc rộng (dương tính giả), và mã độc thật có thể không khớp quy tắc nào (âm tính giả). Quy tắc chỉ tìm thứ chúng mô tả.
• Không khớp trên lần quét hoàn tất không đảm bảo an toàn. Quét chưa hoàn tất, hủy hoặc hết thời gian không sạch chút nào; kết luận ghi Chưa hoàn tất và bạn phải quét lại.
• YARA bổ sung, không thay, Defender/antivirus, vá lỗi, kiểm soát thực thi và sao lưu. Coi nó là ý kiến thứ hai có mục tiêu và thu thập bằng chứng cho ticket.

Sáu tab theo quy trình: 1 Mục tiêu quét, 2 Quy tắc & Engine, 3 Phát hiện & Báo cáo, 4 Cách ly, 5 Gói quy tắc & Quét hàng tuần, 6 Kiểm tra URL / Tệp. Bắt đầu tab 2 một lần xác nhận engine và quy tắc tồn tại, rồi quét từ tab 1.",
@"YARA 是安全研究人员用来描述恶意软件家族的模式匹配工具：规则说“包含这些字符串、字节模式或条件的文件或进程内存值得关注”。此工作区用你选择的规则运行官方 yara64.exe 引擎，针对文件夹、文件、快速目标或正在运行的进程，并帮助你分诊匹配：调查、隔离、报告。

正确设定预期：
• 匹配是调查指标，不是恶意软件或入侵的证明。合法文件可匹配宽泛规则（误报），真实恶意软件可不匹配任何规则（漏报）。规则只找到它们描述的。
• 完成扫描无匹配不保证安全。未完成、取消或超时的扫描根本不干净；判定为未完成，你必须重新扫描。
• YARA 补充而不替代 Defender/杀毒、补丁、执行控制和备份。把它看作有针对性的第二意见和工单证据收集器。

六个选项卡遵循流程：1 扫描目标、2 规则与引擎、3 发现与报告、4 隔离、5 规则包与每周扫描、6 URL / 文件检查。先在选项卡 2 确认引擎和规则存在，然后从选项卡 1 扫描。"),
                S("1 · Scan Targets", "1 · Mục tiêu quét", "1 · 扫描目标",
@"Choose what to scan: type or browse to a folder or file, then Scan Selected Target; use a quick target (Downloads, Temp, Startup) which starts immediately; or double-click a running process to scan its memory. Scan options include skipping files larger than a set size; skipped files are reported as notes, never silently treated as clean.

Where to aim:
• Downloads and Temp are where attachments and droppers land. Startup folders show persistence. A user's document folder matters after a phishing click. Process memory can catch fileless malware that exists only while running, but scanning a process is a snapshot; it can exit or change.
• For a process match: check its executable path and signer, note PID and rule, then rescan. Do not kill it blindly; killing can destroy evidence and, if it is a system or business process, cause an outage. Escalate with the finding details.
• Green process status means that process completed a scan with no match; amber means incomplete; red means a match to investigate. Status is per process, not a whole-PC verdict.

Cancel stops a running scan, and a cancelled scan's verdict is Incomplete, never clean. Large folders take time; narrow the target or raise the size limit consciously rather than cancelling and concluding.",
@"Chọn thứ quét: gõ hoặc duyệt thư mục hay file, rồi Quét mục tiêu đã chọn; dùng mục tiêu nhanh (Downloads, Temp, Startup) bắt đầu ngay; hoặc nhấp đúp tiến trình đang chạy quét bộ nhớ nó. Tùy chọn quét gồm bỏ qua file lớn hơn kích thước đặt; file bỏ qua báo thành ghi chú, không bao giờ lặng lẽ coi sạch.

Nhắm vào đâu:
• Downloads và Temp là nơi đính kèm và dropper rơi. Thư mục Startup hiện duy trì. Thư mục tài liệu người dùng quan trọng sau nhấp phishing. Bộ nhớ tiến trình bắt được mã độc không file chỉ tồn tại khi chạy, nhưng quét tiến trình là ảnh chụp; nó có thể thoát hoặc đổi.
• Với khớp tiến trình: kiểm tra đường dẫn chương trình và người ký, ghi PID và quy tắc, rồi quét lại. Đừng giết mù; giết có thể hủy bằng chứng và, nếu là tiến trình hệ thống hay nghiệp vụ, gây ngừng dịch vụ. Chuyển cấp kèm chi tiết phát hiện.
• Trạng thái tiến trình xanh nghĩa tiến trình đó hoàn tất quét không khớp; vàng nghĩa chưa hoàn tất; đỏ nghĩa khớp cần điều tra. Trạng thái theo tiến trình, không phải phán quyết toàn máy.

Hủy dừng quét đang chạy, và kết luận quét hủy là Chưa hoàn tất, không bao giờ sạch. Thư mục lớn tốn thời gian; thu hẹp mục tiêu hoặc nâng giới hạn kích thước có ý thức thay vì hủy rồi kết luận.",
@"选择扫描对象：输入或浏览到文件夹或文件，然后扫描所选目标；使用快速目标（下载、临时、启动）立即开始；或双击正在运行的进程扫描其内存。扫描选项包括跳过大于设定大小的文件；跳过的文件报告为备注，永不悄悄视为干净。

瞄准哪里：
• 下载和临时是附件和投放器落下的地方。启动文件夹显示持久化。钓鱼点击后用户文档文件夹重要。进程内存可捕获仅运行时存在的无文件恶意软件，但扫描进程是快照；它可退出或变化。
• 进程匹配时：检查其可执行路径和签名者，记录 PID 和规则，然后重新扫描。不要盲目杀死它；杀死可破坏证据，若是系统或业务进程可导致中断。带发现详情上报。
• 绿色进程状态意味着该进程完成扫描无匹配；黄色意味着未完成；红色意味着匹配需调查。状态是每进程的，不是整机判定。

取消停止正在运行的扫描，取消扫描的判定是未完成，永不干净。大文件夹耗时；有意识地缩小目标或提高大小限制，而不是取消后下结论。"),
                S("2 · Rules & Engine", "2 · Quy tắc & Engine", "2 · 规则与引擎",
@"This tab manages the yara64.exe engine and the rules folder (rules\\*.yar and *.yara, subfolders are categories). The official yara64.exe is never downloaded automatically; place it next to the app, in tools\\, or browse to it, use Auto-Locate, or open Official Downloads. Only use the engine from the official YARA project; a random 'yara64.exe' from a forum is itself a malware risk.

Rules workflow:
• Refresh Rules lists rule files with category, size and modified date. Ticked rules are used for scanning; unticked rules do not run, so a 'clean' scan with the important rules unticked means little.
• Import Rule (.yar) adds a rule file. Validate Selected Rules compile-checks rules against a probe file before you trust them; a rule that does not compile does not protect you.
• Open rules\\ Folder shows where rules live, for backup or manual review. Read a rule before using it: who wrote it, what it matches, how broad it is. A rule matching a common string will flood you with false positives.

Keep engine and rules current together, and record versions in the ticket. A scan result is only interpretable with the rule set that produced it.",
@"Tab này quản lý engine yara64.exe và thư mục quy tắc (rules\\*.yar và *.yara, thư mục con là danh mục). yara64.exe chính thức không bao giờ tự tải; đặt cạnh ứng dụng, trong tools\\, hoặc duyệt tới nó, dùng Tự định vị, hoặc mở Tải chính thức. Chỉ dùng engine từ dự án YARA chính thức; 'yara64.exe' ngẫu nhiên từ diễn đàn tự nó là rủi ro mã độc.

Quy trình quy tắc:
• Làm mới quy tắc liệt kê file quy tắc với danh mục, kích thước và ngày sửa. Quy tắc đã tick dùng quét; quy tắc không tick không chạy, nên quét 'sạch' với quy tắc quan trọng không tick nghĩa ít.
• Nhập quy tắc (.yar) thêm file quy tắc. Xác thực quy tắc đã chọn kiểm tra biên dịch quy tắc chống file thăm dò trước khi tin chúng; quy tắc không biên dịch không bảo vệ bạn.
• Mở thư mục rules\\ hiện nơi quy tắc sống, để sao lưu hoặc xem thủ công. Đọc quy tắc trước dùng: ai viết, nó khớp gì, rộng đến đâu. Quy tắc khớp chuỗi phổ biến sẽ ngập bạn dương tính giả.

Giữ engine và quy tắc cập nhật cùng nhau, và ghi phiên bản vào ticket. Kết quả quét chỉ hiểu được với bộ quy tắc tạo ra nó.",
@"此选项卡管理 yara64.exe 引擎和规则文件夹（rules\\*.yar 和 *.yara，子文件夹是类别）。官方 yara64.exe 永不自动下载；将其放在应用旁、tools\\ 中，或浏览到它，使用自动定位，或打开官方下载。仅使用官方 YARA 项目的引擎；论坛随机“yara64.exe”本身是恶意软件风险。

规则流程：
• 刷新规则列出规则文件及类别、大小和修改日期。勾选的规则用于扫描；未勾选的不运行，因此重要规则未勾选的“干净”扫描意义不大。
• 导入规则（.yar）添加规则文件。验证所选规则在信任前对探测文件编译检查规则；不编译的规则不保护你。
• 打开 rules\\ 文件夹显示规则所在位置，用于备份或手动审查。使用前阅读规则：谁写的、匹配什么、多宽泛。匹配常见字符串的规则会让你淹没在误报中。

保持引擎和规则一起更新，并在工单中记录版本。扫描结果仅结合产生它的规则集才可解释。"),
                S("3 · Findings & Report", "3 · Phát hiện & Báo cáo", "3 · 发现与报告",
@"Findings list each match with rule, matched target and SHA-256 hash. SHA-256 is a fingerprint: the same file always gives the same hash, and a changed file gives a different one, so hashes let you identify a file in a ticket, compare across PCs, and check reputation without sending the file itself.

Actions:
• Copy SHA-256 of Selected for the ticket or a reputation lookup. Never upload a possibly sensitive or customer file to a public scanner without approval; a hash lookup shares far less.
• Open Matched Folder to see context: neighbouring files, timestamps, whether it sits in Downloads, Temp or a program folder. Context often decides false positive versus incident.
• Export HTML Report saves findings for the ticket. Results also attach automatically to the next ISO/IEC 27001 audit report you generate, so scan before generating that report if you want findings included.
• Quarantine Selected File moves a matched file into isolation (next tab). A match alone is not proof, so quarantine when the file is unrecognized, in a risky location, or the user cannot explain it; investigate first when it is a known business file.

Read the verdict wording literally: completed with matches, completed no match, or incomplete. Incomplete means fix the error, timeout or missing rules/engine, then rescan the whole target before concluding anything.",
@"Phát hiện liệt kê từng khớp với quy tắc, mục tiêu khớp và mã băm SHA-256. SHA-256 là dấu vân tay: cùng file luôn cho cùng mã băm, file đổi cho mã khác, nên mã băm cho bạn nhận diện file trong ticket, so sánh giữa máy, và kiểm tra uy tín không gửi chính file.

Hành động:
• Sao chép SHA-256 đã chọn cho ticket hoặc tra uy tín. Không bao giờ tải file có thể nhạy cảm hoặc của khách lên trình quét công cộng không phê duyệt; tra mã băm chia sẻ ít hơn nhiều.
• Mở thư mục khớp xem ngữ cảnh: file kề, dấu thời gian, nó nằm Downloads, Temp hay thư mục chương trình. Ngữ cảnh thường quyết định dương tính giả hay sự cố.
• Xuất báo cáo HTML lưu phát hiện cho ticket. Kết quả cũng tự đính kèm báo cáo kiểm toán ISO/IEC 27001 tiếp theo bạn tạo, nên quét trước tạo báo cáo đó nếu muốn phát hiện gồm vào.
• Cách ly file đã chọn chuyển file khớp vào cô lập (tab sau). Khớp một mình không phải bằng chứng, nên cách ly khi file không nhận ra, ở vị trí rủi ro, hoặc người dùng không giải thích được; điều tra trước khi là file nghiệp vụ đã biết.

Đọc nguyên văn kết luận: hoàn tất có khớp, hoàn tất không khớp, hoặc chưa hoàn tất. Chưa hoàn tất nghĩa sửa lỗi, hết thời gian hoặc thiếu quy tắc/engine, rồi quét lại toàn mục tiêu trước kết luận bất cứ điều gì.",
@"发现列出每个匹配及规则、匹配目标和 SHA-256 哈希。SHA-256 是指纹：同一文件总是给出同一哈希，改变的文件给出不同哈希，因此哈希让你在工单中识别文件、跨电脑比较，并检查信誉而不发送文件本身。

操作：
• 复制所选 SHA-256 用于工单或信誉查询。未经批准切勿将可能敏感或客户文件上传到公共扫描器；哈希查询共享少得多。
• 打开匹配文件夹查看上下文：邻近文件、时间戳、它位于下载、临时还是程序文件夹。上下文常决定误报还是事件。
• 导出 HTML 报告保存发现用于工单。结果也自动附加到你生成的下一份 ISO/IEC 27001 审计报告，因此若想包含发现，在生成该报告前扫描。
• 隔离所选文件将匹配文件移入隔离（下一选项卡）。仅匹配不是证明，因此当文件不认识、位于风险位置或用户无法解释时隔离；当它是已知业务文件时先调查。

逐字读判定措辞：完成有匹配、完成无匹配或未完成。未完成意味着修复错误、超时或缺失规则/引擎，然后重新扫描整个目标再下任何结论。"),
                S("4 · Quarantine", "4 · Cách ly", "4 · 隔离",
@"Quarantine moves a matched file into a safe folder and renames it with a .quarantine extension so it cannot run by double-click or by its original association. The list shows original file and quarantined time (UTC). Refresh List, Open Quarantine Folder, Restore Selected and Delete Permanently are the actions.

• Restore puts a file back exactly where it was, after verifying its SHA-256, and never overwrites an existing file. Restore only when investigation shows a false positive or a needed business file, and record who approved it. Restoring a real malicious file re-arms it.
• Delete Permanently destroys the quarantined copy with no recovery. Do this after the incident or ticket is closed and retention needs are met; before that, the quarantined file is evidence.
• Quarantine is not disinfection. It does not clean an infected document, remove persistence (scheduled tasks, Run keys, services), or undo credential theft. If a real infection is likely, follow incident procedure: isolate the PC from the network, preserve evidence, reset credentials from a clean device, and consider rebuild.

Handle the quarantine folder as hazardous: do not open, copy out or email quarantined files casually. Note the original path, hash, rule and decision in the ticket for every quarantined item.",
@"Cách ly chuyển file khớp vào thư mục an toàn và đổi tên với phần mở rộng .quarantine để nó không chạy bằng nhấp đúp hay liên kết gốc. Danh sách hiện file gốc và thời gian cách ly (UTC). Làm mới danh sách, Mở thư mục cách ly, Khôi phục đã chọn và Xóa vĩnh viễn là hành động.

• Khôi phục đặt file lại đúng nơi cũ, sau xác minh SHA-256, và không bao giờ ghi đè file hiện có. Chỉ khôi phục khi điều tra cho thấy dương tính giả hoặc file nghiệp vụ cần, và ghi người phê duyệt. Khôi phục file độc thật tái vũ trang nó.
• Xóa vĩnh viễn hủy bản cách ly không khôi phục. Làm điều này sau sự cố hoặc ticket đóng và nhu cầu lưu giữ đáp ứng; trước đó, file cách ly là bằng chứng.
• Cách ly không phải khử nhiễm. Nó không làm sạch tài liệu nhiễm, gỡ duy trì (tác vụ theo lịch, khóa Run, dịch vụ), hay hoàn tác trộm thông tin xác thực. Nếu nhiễm thật khả thi, theo quy trình sự cố: cô lập máy khỏi mạng, giữ bằng chứng, đặt lại thông tin xác thực từ thiết bị sạch, và cân nhắc dựng lại.

Xử lý thư mục cách ly như nguy hiểm: không mở, sao chép ra hay email file cách ly tùy tiện. Ghi đường dẫn gốc, mã băm, quy tắc và quyết định vào ticket cho từng mục cách ly.",
@"隔离将匹配文件移入安全文件夹并重命名为 .quarantine 扩展名，使其无法通过双击或原关联运行。列表显示原文件和隔离时间（UTC）。刷新列表、打开隔离文件夹、恢复所选和永久删除是操作。

• 恢复在验证 SHA-256 后将文件放回原处，永不覆盖现有文件。仅当调查显示误报或需要的业务文件时恢复，并记录批准人。恢复真实恶意文件会重新武装它。
• 永久删除销毁隔离副本且不可恢复。在事件或工单关闭且满足保留需求后这样做；在此之前，隔离文件是证据。
• 隔离不是消毒。它不清理受感染文档、不移除持久化（计划任务、Run 键、服务），也不撤销凭据窃取。若真实感染可能，遵循事件程序：将电脑与网络隔离、保存证据、从干净设备重置凭据，并考虑重建。

将隔离文件夹视为危险：不要随意打开、复制出或邮件隔离文件。在工单中记录每个隔离项的原路径、哈希、规则和决定。"),
                S("5 · Rule Pack & Weekly Scan", "5 · Gói quy tắc & Quét hàng tuần", "5 · 规则包与每周扫描",
@"Rule packs are versioned bundles of rules with a manifest (source, license, version, ZIP and per-file SHA-256). This tab shows a catalog of curated sources, installed packs with version, state, rule files and source/license, and actions to enable, disable, roll back, import a pack ZIP or folder, download a catalog pack, or download from an HTTPS ZIP URL with an expected SHA-256.

Safety design to respect:
• Only YARA Forge tiers are downloaded in-app from the catalog; other sources are documented, not downloaded. Enabling one YARA Forge tier disables the others because they overlap.
• Import verifies hashes, rejects executable/script payloads and unsafe paths, compile-checks rules, and backs up the previous version automatically before each update. Rollback Previous Version and Legacy Rules Rollback return to that backup.
• Only import packs from sources you trust, and check the source and license confirmation. A rule pack is code-like input: bad rules cause false positives that can quarantine business files, or blind spots that miss real malware.

Weekly scheduled scan creates a Windows Task Scheduler task that scans Downloads and Startup folders with the rules in rules\\, on the chosen day and time. It runs only while the user is logged on, stores no password, and does not wake the PC, so pick a time the PC is normally on and logged in. Create, Remove and Check Status manage it; the exact schtasks command is shown for transparency. Keep the app in its folder afterwards, or recreate the task. Review scheduled results; a weekly scan nobody reads is theatre, not a control.",
@"Gói quy tắc là bó quy tắc có phiên bản kèm manifest (nguồn, giấy phép, phiên bản, ZIP và SHA-256 từng file). Tab này hiện danh mục nguồn chọn lọc, gói đã cài với phiên bản, trạng thái, file quy tắc và nguồn/giấy phép, và hành động bật, tắt, quay lui, nhập gói ZIP hoặc thư mục, tải gói danh mục, hoặc tải từ URL ZIP HTTPS với SHA-256 kỳ vọng.

Thiết kế an toàn cần tôn trọng:
• Chỉ tầng YARA Forge tải trong ứng dụng từ danh mục; nguồn khác ghi tài liệu, không tải. Bật một tầng YARA Forge tắt tầng khác vì chúng chồng lấp.
• Nhập xác minh mã băm, từ chối payload thực thi/script và đường dẫn không an toàn, kiểm tra biên dịch quy tắc, và tự sao lưu phiên bản trước trước mỗi cập nhật. Quay lui phiên bản trước và Quay lui quy tắc cũ về bản sao lưu đó.
• Chỉ nhập gói từ nguồn tin cậy, và kiểm tra xác nhận nguồn và giấy phép. Gói quy tắc là đầu vào giống mã: quy tắc xấu gây dương tính giả cách ly file nghiệp vụ, hoặc điểm mù bỏ sót mã độc thật.

Quét hàng tuần theo lịch tạo tác vụ Windows Task Scheduler quét thư mục Downloads và Startup với quy tắc trong rules\\, vào ngày và giờ chọn. Nó chỉ chạy khi người dùng đăng nhập, không lưu mật khẩu, và không đánh thức máy, nên chọn giờ máy thường bật và đăng nhập. Tạo, Gỡ và Kiểm tra trạng thái quản lý nó; lệnh schtasks chính xác hiện cho minh bạch. Giữ ứng dụng trong thư mục sau đó, hoặc tạo lại tác vụ. Xem kết quả theo lịch; quét hàng tuần không ai đọc là sân khấu, không phải kiểm soát.",
@"规则包是带清单（来源、许可证、版本、ZIP 和每文件 SHA-256）的版本化规则束。此选项卡显示精选来源目录、已安装包及版本、状态、规则文件和来源/许可证，以及启用、禁用、回滚、导入包 ZIP 或文件夹、下载目录包，或从带预期 SHA-256 的 HTTPS ZIP URL 下载的操作。

要尊重的安全设计：
• 仅 YARA Forge 层级在应用内从目录下载；其他来源仅记录，不下载。启用一个 YARA Forge 层级会禁用其他层级，因为它们重叠。
• 导入验证哈希、拒绝可执行/脚本载荷和不安全路径、编译检查规则，并在每次更新前自动备份先前版本。回滚先前版本和旧规则回滚返回该备份。
• 仅从可信来源导入包，并检查来源和许可证确认。规则包是类代码输入：坏规则导致隔离业务文件的误报，或错过真实恶意软件的盲点。

每周计划扫描创建 Windows 任务计划程序任务，在选定日期和时间用 rules\\ 中的规则扫描下载和启动文件夹。它仅在用户登录时运行、不存储密码、不唤醒电脑，因此选择电脑通常开启并登录的时间。创建、移除和检查状态管理它；确切 schtasks 命令显示以透明。之后将应用保留在其文件夹中，或重新创建任务。审查计划结果；无人阅读的每周扫描是表演，不是控制。"),
                S("6 · URL / File Check (offline)", "6 · Kiểm tra URL / Tệp (offline)", "6 · URL / 文件检查（离线）",
@"Paste a URL or drop a file for an offline second opinion. URL checks are heuristics: brand spoofing, punycode look-alikes, shortlinks hiding the target, IP-address hosts, plain HTTP, @ tricks, many subdomains and high-abuse TLDs, plus your local allow/block domain policy and an optional cached public blocklist (URLhaus hostfile, updated only when you click, over HTTPS). File checks compute SHA-256/SHA-1/MD5, detect the real type from magic bytes, flag disguises (executable content with a document extension, double extensions, right-to-left override names, shortcuts, disk images), read Mark-of-the-Web, verify Authenticode trust and signer, scan with the bundled YARA rules, and run a targeted Microsoft Defender scan with remediation disabled so nothing is auto-removed.

VirusTotal is a manual web search link only: this app has no VirusTotal API key and uploads nothing. Clicking opens your browser with the hash or URL as the search term; on that site you decide whether to search or upload, and never upload customer or sensitive files without approval - a hash lookup shares far less.

Honest limits: heuristics and blocklists miss new phishing domains, YARA only finds described patterns, Defender only finds known/detected threats, and a trusted signature proves who signed a file, not that it is safe or wanted. No signal found is not a guarantee of safety. Do not open a suspicious file to test it; escalate with the hash, source and this result. Standards: ISO/IEC 27001:2022 Annex A 8.7 (malware), 8.9 (configuration), 5.17/8.5 (authentication, for phishing), and NIST SP 800-83 phishing guidance in spirit.",
@"Dán URL hoặc thả tệp để có ý kiến thứ hai offline. Kiểm tra URL là heuristic: giả mạo thương hiệu, punycode giống thật, link rút gọn giấu đích, host địa chỉ IP, HTTP thường, mẹo @, nhiều subdomain và TLD lạm dụng cao, cộng chính sách cho phép/chặn tên miền cục bộ và blocklist công khai lưu tùy chọn (hostfile URLhaus, chỉ cập nhật khi bạn bấm, qua HTTPS). Kiểm tra tệp tính SHA-256/SHA-1/MD5, nhận diện loại thật từ magic bytes, gắn cờ ngụy trang (nội dung chương trình với đuôi tài liệu, đuôi kép, tên đảo phải-trái, shortcut, ảnh đĩa), đọc Mark-of-the-Web, xác minh tin cậy Authenticode và người ký, quét bằng quy tắc YARA đi kèm, và chạy quét Microsoft Defender có mục tiêu với remediation tắt để không tự gỡ gì.

VirusTotal chỉ là link tìm kiếm web thủ công: ứng dụng này không có khóa API VirusTotal và không tải lên gì. Bấm mở trình duyệt với hash hoặc URL làm từ khóa; trên trang đó bạn quyết định tìm hay tải lên, và không bao giờ tải tệp khách hàng hay nhạy cảm không phê duyệt - tra hash chia sẻ ít hơn nhiều.

Giới hạn trung thực: heuristic và blocklist bỏ sót tên miền phishing mới, YARA chỉ tìm mẫu đã mô tả, Defender chỉ tìm mối đe dọa đã biết/phát hiện, và chữ ký đáng tin chứng minh ai ký tệp, không chứng minh nó an toàn hay mong muốn. Không thấy tín hiệu không đảm bảo an toàn. Đừng mở tệp đáng ngờ để thử; chuyển cấp kèm hash, nguồn và kết quả này. Chuẩn: ISO/IEC 27001:2022 Phụ lục A 8.7 (mã độc), 8.9 (cấu hình), 5.17/8.5 (xác thực, cho phishing), và tinh thần hướng dẫn phishing NIST SP 800-83.",
@"粘贴 URL 或拖放文件，获得离线第二意见。URL 检查是启发式：品牌仿冒、punycode 仿冒、隐藏目标的短链接、IP 地址主机、明文 HTTP、@ 技巧、许多子域名和高滥用 TLD，加你的本地允许/阻止域名策略和可选缓存公共阻止列表（URLhaus hostfile，仅在你点击时通过 HTTPS 更新）。文件检查计算 SHA-256/SHA-1/MD5、从魔术字节检测真实类型、标记伪装（文档扩展名的可执行内容、双扩展名、从右到左覆盖名称、快捷方式、磁盘镜像）、读取 Mark-of-the-Web、验证 Authenticode 信任和签名者、用捆绑 YARA 规则扫描，并运行禁用修复的 Defender 定向扫描，以免自动移除任何内容。

VirusTotal 仅是手动网页搜索链接：此应用没有 VirusTotal API 密钥，不上传任何内容。点击会在浏览器中以哈希或 URL 为搜索词打开；在该站点由你决定搜索还是上传，未经批准永不上传客户或敏感文件——哈希查询共享少得多。

诚实限制：启发式和阻止列表会漏掉新钓鱼域名，YARA 仅找到已描述模式，Defender 仅找到已知/检测到的威胁，受信任签名证明谁签了文件，不证明它安全或被需要。未发现信号不保证安全。不要打开可疑文件测试；带哈希、来源和此结果上报。标准：ISO/IEC 27001:2022 附录 A 8.7（恶意软件）、8.9（配置）、5.17/8.5（身份验证，针对钓鱼），以及 NIST SP 800-83 钓鱼指导精神。"),
                S("Theory: signatures, heuristics and false positives", "Lý thuyết: chữ ký, heuristic và dương tính giả", "理论：签名、启发式与误报",
@"YARA rules are mostly signature and pattern based: known strings, byte sequences, file structure conditions, sometimes with metadata about author and family. That makes them fast, explainable and shareable, and also brittle: packing, encryption, recompiling or changing a string can evade a rule, and a broad string can match innocent files.

False positive means a clean file matched. Common causes: a rule written for a packer or compiler also used by legitimate software, a string shared with a library, or an over-broad condition. False negative means malware matched nothing, because it is new, packed, fileless, or the relevant rule was unticked or outdated.

Good triage therefore combines signals: rule name and author, file hash reputation, signer, location, timestamps, user story ('I downloaded this from the vendor' versus 'it appeared after an attachment'), Defender verdict, and behaviour. One signal decides little; agreement of several decides action.

Standards view: ISO/IEC 27001:2022 Annex A 8.7 (malware protection), 8.16 (monitoring activities), 5.24-5.28 (incident management and evidence). Keeping hashes, reports and quarantine records is what turns a scan into evidence an incident process can use.",
@"Quy tắc YARA chủ yếu dựa chữ ký và mẫu: chuỗi đã biết, dãy byte, điều kiện cấu trúc file, đôi khi kèm metadata tác giả và họ. Điều đó làm chúng nhanh, giải thích được và chia sẻ được, và cũng giòn: đóng gói, mã hóa, biên dịch lại hoặc đổi chuỗi có thể né quy tắc, và chuỗi rộng có thể khớp file vô tội.

Dương tính giả nghĩa file sạch khớp. Nguyên nhân thường: quy tắc viết cho packer hoặc trình biên dịch cũng phần mềm hợp lệ dùng, chuỗi chia sẻ với thư viện, hoặc điều kiện quá rộng. Âm tính giả nghĩa mã độc không khớp gì, vì nó mới, đóng gói, không file, hoặc quy tắc liên quan không tick hay lỗi thời.

Phân loại tốt vì vậy kết hợp tín hiệu: tên quy tắc và tác giả, uy tín mã băm file, người ký, vị trí, dấu thời gian, câu chuyện người dùng ('tôi tải từ nhà cung cấp' so 'nó xuất hiện sau đính kèm'), phán quyết Defender, và hành vi. Một tín hiệu quyết định ít; đồng thuận nhiều tín hiệu quyết định hành động.

Góc nhìn chuẩn: ISO/IEC 27001:2022 Phụ lục A 8.7 (chống mã độc), 8.16 (giám sát hoạt động), 5.24-5.28 (quản lý sự cố và bằng chứng). Giữ mã băm, báo cáo và hồ sơ cách ly biến quét thành bằng chứng quy trình sự cố dùng được.",
@"YARA 规则多基于签名和模式：已知字符串、字节序列、文件结构条件，有时带作者和家族元数据。这使它们快速、可解释、可共享，也脆弱：打包、加密、重新编译或改变字符串可逃避规则，宽泛字符串可匹配无辜文件。

误报意味着干净文件匹配。常见原因：为合法软件也使用的打包器或编译器编写的规则、与库共享的字符串，或过宽条件。漏报意味着恶意软件无匹配，因为它新、打包、无文件，或相关规则未勾选或过时。

因此良好分诊结合信号：规则名称和作者、文件哈希信誉、签名者、位置、时间戳、用户故事（“我从供应商下载”与“它在附件后出现”）、Defender 判定和行为。一个信号决定很少；多个信号一致决定行动。

标准视角：ISO/IEC 27001:2022 附录 A 8.7（恶意软件防护）、8.16（监控活动）、5.24-5.28（事件管理与证据）。保留哈希、报告和隔离记录将扫描变成事件流程可用的证据。"),
            };
            map["secureEraseTab"] = new[] {
                S("About Secure Erase (NIST SP 800-88)", "Giới thiệu Xóa an toàn (NIST SP 800-88)", "关于安全擦除（NIST SP 800-88）",
@"Secure Erase is media sanitization: making data unrecoverable to a defined level, with a record. It follows NIST SP 800-88 Rev. 2, which defines three classes. Clear: logical techniques that protect against simple, non-invasive recovery (for example overwriting files or free space). Purge: stronger techniques that protect against laboratory recovery while keeping the media usable (for example drive sanitize commands or cryptographic erase with key destruction). Destroy: physical destruction so the media cannot be reused (shredding, disintegration, incineration by a qualified vendor).

What this app does and does not do, honestly:
• Clear is implemented for files/folders and for free space, with preview, typed confirmation and verification.
• Purge is guided only: the app enumerates disks read-only, hard-blocks unsafe targets, and guides an operator-executed BitLocker crypto-erase for eligible secondary drives. It never issues ATA/NVMe sanitize commands and never erases a disk or partition itself.
• Destroy is attested only: you or a vendor destroy the media outside the app, and the app records it.

Never one-click: preview, acknowledgement, typed confirmation and double confirm stand between you and every destructive step. Start at tab 1 (Decide). If legal hold, investigation, or backup status is unclear, stop; sanitization is irreversible and destroying evidence or the only copy of data is a serious incident.",
@"Xóa an toàn là vệ sinh phương tiện: làm dữ liệu không khôi phục được tới mức xác định, kèm hồ sơ. Nó theo NIST SP 800-88 Rev. 2, định nghĩa ba lớp. Clear: kỹ thuật logic chống khôi phục đơn giản, không xâm lấn (ví dụ ghi đè file hoặc không gian trống). Purge: kỹ thuật mạnh hơn chống khôi phục phòng thí nghiệm trong khi giữ phương tiện dùng được (ví dụ lệnh sanitize ổ hoặc xóa mật mã hủy khóa). Destroy: hủy vật lý để phương tiện không tái dùng (băm nhỏ, phá hủy, thiêu bởi nhà cung cấp đủ năng lực).

Ứng dụng này làm và không làm gì, trung thực:
• Clear triển khai cho file/thư mục và không gian trống, kèm xem trước, xác nhận gõ và xác minh.
• Purge chỉ hướng dẫn: ứng dụng liệt kê đĩa chỉ đọc, chặn cứng mục tiêu không an toàn, và hướng dẫn crypto-erase BitLocker do người vận hành thực hiện cho ổ phụ đủ điều kiện. Nó không bao giờ phát lệnh sanitize ATA/NVMe và không bao giờ tự xóa đĩa hay phân vùng.
• Destroy chỉ chứng thực: bạn hoặc nhà cung cấp hủy phương tiện ngoài ứng dụng, và ứng dụng ghi lại.

Không bao giờ một nhấp: xem trước, thừa nhận, xác nhận gõ và xác nhận kép đứng giữa bạn và mọi bước hủy. Bắt đầu tab 1 (Quyết định). Nếu giữ pháp lý, điều tra, hoặc trạng thái sao lưu không rõ, dừng; vệ sinh không đảo ngược và hủy bằng chứng hay bản sao duy nhất của dữ liệu là sự cố nghiêm trọng.",
@"安全擦除是介质净化：使数据不可恢复到定义级别，并有记录。它遵循 NIST SP 800-88 Rev. 2，定义三类。Clear（清除）：防止简单、非侵入式恢复的逻辑技术（例如覆写文件或空闲空间）。Purge（清除/净化）：防止实验室恢复同时保持介质可用的更强技术（例如驱动器净化命令或销毁密钥的加密擦除）。Destroy（销毁）：物理销毁使介质无法再用（由合格供应商粉碎、分解、焚烧）。

本应用做什么和不做什么，诚实说明：
• Clear 已为文件/文件夹和空闲空间实现，带预览、键入确认和验证。
• Purge 仅指导：应用只读枚举磁盘、硬阻断不安全目标，并指导操作员对合格辅助驱动器执行 BitLocker 加密擦除。它永不发出 ATA/NVMe 净化命令，永不自己擦除磁盘或分区。
• Destroy 仅证明：你或供应商在应用外销毁介质，应用记录它。

永不一键：预览、确认、键入确认和双重确认站在你与每个破坏步骤之间。从选项卡 1（决定）开始。若法律保留、调查或备份状态不清楚，停止；净化不可逆，销毁证据或数据唯一副本是严重事件。"),
                S("1 · Decide", "1 · Quyết định", "1 · 决定",
@"Tab 1 executes nothing. It is a decision helper: choose media type (HDD, SSD, NVMe, USB, SD card, optical, tape), whether it will be reused or transferred, data sensitivity, whether the drive works and is detected, and whether legal hold applies. Recommend then suggests Clear, Purge or Destroy with reasoning.

How the decision works in NIST terms:
• Legal hold overrides everything: preserve, do not sanitize, escalate to whoever issued the hold.
• Reuse inside the organization with low sensitivity may allow Clear. Transfer outside, sensitive data, or higher assurance needs Purge if the drive supports it and works. A dead, undetected or failed drive cannot be reliably purged, so Destroy is the honest answer for sensitive data.
• Optical media and many tapes cannot be purged like a disk; Destroy or specialist handling applies. SD cards and USB sticks have flash controllers with wear-leveling, like SSDs, so overwrite is weaker than it looks.

Record the decision and its inputs in the ticket before touching tabs 2-4. Choosing a weaker class than the data needs, to save time or keep a drive, is a risk decision that needs an owner, not a technician shortcut.",
@"Tab 1 không thực thi gì. Nó là trợ giúp quyết định: chọn loại phương tiện (HDD, SSD, NVMe, USB, thẻ SD, quang, băng), nó tái dùng hay chuyển giao, độ nhạy dữ liệu, ổ hoạt động và được phát hiện, và giữ pháp lý có áp dụng. Khuyến nghị rồi gợi ý Clear, Purge hoặc Destroy kèm lý do.

Quyết định hoạt động theo thuật ngữ NIST:
• Giữ pháp lý ghi đè mọi thứ: bảo quản, không vệ sinh, chuyển người ban hành giữ.
• Tái dùng trong tổ chức với độ nhạy thấp có thể cho Clear. Chuyển ra ngoài, dữ liệu nhạy cảm, hoặc đảm bảo cao hơn cần Purge nếu ổ hỗ trợ và hoạt động. Ổ chết, không phát hiện hoặc hỏng không purge đáng tin được, nên Destroy là câu trả lời trung thực cho dữ liệu nhạy cảm.
• Phương tiện quang và nhiều băng không purge như đĩa; Destroy hoặc xử lý chuyên gia áp dụng. Thẻ SD và USB có bộ điều khiển flash cân bằng mòn, như SSD, nên ghi đè yếu hơn vẻ ngoài.

Ghi quyết định và đầu vào vào ticket trước đụng tab 2-4. Chọn lớp yếu hơn dữ liệu cần, để tiết kiệm thời gian hay giữ ổ, là quyết định rủi ro cần người sở hữu, không phải lối tắt kỹ thuật viên.",
@"选项卡 1 不执行任何操作。它是决策助手：选择介质类型（HDD、SSD、NVMe、USB、SD 卡、光盘、磁带）、是否再用或转让、数据敏感性、驱动器是否工作并被检测，以及法律保留是否适用。然后推荐建议 Clear、Purge 或 Destroy 并附理由。

决策在 NIST 术语中如何工作：
• 法律保留凌驾一切：保存、不要净化、上报给发布保留者。
• 组织内低敏感再用可能允许 Clear。转让到外部、敏感数据或更高保证需要 Purge（若驱动器支持且工作）。死亡、未检测或故障驱动器无法可靠 Purge，因此对敏感数据 Destroy 是诚实答案。
• 光学介质和许多磁带无法像磁盘那样 Purge；适用 Destroy 或专家处理。SD 卡和 U 盘有带磨损均衡的闪存控制器，如 SSD，因此覆写比看起来弱。

在触碰选项卡 2-4 前，将决定及其输入记录在工单中。选择比数据所需更弱的类别以省时或保留驱动器，是需要所有者的风险决定，不是技术人员捷径。"),
                S("2 · File/Folder Clear", "2 · Clear file/thư mục", "2 · 文件/文件夹清除",
@"This tab overwrites selected files or a folder, verifies, then renames and deletes them. Workflow: browse file or folder, Preview (read-only) to see exact file count and total size, choose passes (1 pass is NIST Clear; 3 passes is slower with more wear and little extra assurance on modern drives), pattern (fixed zeros or random), and verification (sampled read-back faster, full read-back every byte). Then acknowledge backup and no legal hold, type the confirmation, and Erase previewed files.

Read the preview literally. It is the contract: those files, that size. If the count surprises you, stop; a wrong folder here is unrecoverable. Refused / Not Ready messages explain hard blocks; do not work around them.

Limits of file Clear:
• Overwriting a file overwrites its current storage, not copies elsewhere: shadow copies, backups, cloud sync versions, email attachments, thumbnails, search index, pagefile/hibernation, and SSD spare area may retain data. For sensitive data leaving the organization, file Clear alone is usually not enough; Purge or Destroy the media.
• On SSD/NVMe, wear-leveling and TRIM mean the overwritten logical blocks may not be the physical cells that held the data. See the SSD theory section.
• Verification read-back proves the logical view now reads as the pattern; it cannot prove no physical remnant exists.

A log and certificate record are saved; keep them with the ticket.",
@"Tab này ghi đè file hoặc thư mục đã chọn, xác minh, rồi đổi tên và xóa chúng. Quy trình: duyệt file hoặc thư mục, Xem trước (chỉ đọc) thấy đúng số file và tổng kích thước, chọn lượt (1 lượt là NIST Clear; 3 lượt chậm hơn mòn nhiều và ít đảm bảo thêm trên ổ hiện đại), mẫu (số không cố định hoặc ngẫu nhiên), và xác minh (đọc lại mẫu nhanh hơn, đọc lại đầy đủ mọi byte). Rồi thừa nhận sao lưu và không giữ pháp lý, gõ xác nhận, và Xóa file đã xem trước.

Đọc nguyên văn xem trước. Nó là hợp đồng: những file đó, kích thước đó. Nếu số lượng làm bạn ngạc nhiên, dừng; thư mục sai tại đây không khôi phục được. Thông điệp Từ chối / Chưa sẵn sàng giải thích chặn cứng; đừng vòng qua chúng.

Giới hạn Clear file:
• Ghi đè file ghi đè lưu trữ hiện tại của nó, không bản sao nơi khác: shadow copy, sao lưu, phiên bản đồng bộ đám mây, đính kèm email, ảnh thu nhỏ, chỉ mục tìm kiếm, pagefile/ngủ đông, và vùng dự phòng SSD có thể giữ dữ liệu. Với dữ liệu nhạy cảm rời tổ chức, Clear file một mình thường không đủ; Purge hoặc Destroy phương tiện.
• Trên SSD/NVMe, cân bằng mòn và TRIM nghĩa khối logic ghi đè có thể không phải ô vật lý giữ dữ liệu. Xem phần lý thuyết SSD.
• Đọc lại xác minh chứng minh góc nhìn logic nay đọc như mẫu; nó không chứng minh không tàn dư vật lý tồn tại.

Nhật ký và hồ sơ chứng nhận được lưu; giữ chúng với ticket.",
@"此选项卡覆写所选文件或文件夹、验证，然后重命名并删除。流程：浏览文件或文件夹、预览（只读）查看确切文件数和总大小、选择遍数（1 遍是 NIST Clear；3 遍更慢、磨损更多，在现代驱动器上额外保证很少）、模式（固定零或随机）和验证（采样回读更快、完全回读每字节）。然后确认备份和无法律保留、键入确认，并擦除预览文件。

逐字读预览。它是合同：那些文件、那个大小。若数量让你惊讶，停止；这里选错文件夹不可恢复。拒绝/未就绪消息解释硬阻断；不要绕过它们。

文件 Clear 的限制：
• 覆写文件覆写其当前存储，不是别处的副本：卷影副本、备份、云同步版本、邮件附件、缩略图、搜索索引、页面文件/休眠和 SSD 备用区域可能保留数据。对于离开组织的敏感数据，仅文件 Clear 通常不够；Purge 或 Destroy 介质。
• 在 SSD/NVMe 上，磨损均衡和 TRIM 意味着覆写的逻辑块可能不是保存数据的物理单元。见 SSD 理论部分。
• 验证回读证明逻辑视图现在读作模式；它不能证明无物理残留。

日志和证书记录会保存；将它们与工单一起保留。"),
                S("3 · Free-Space Wipe", "3 · Xóa không gian trống", "3 · 空闲空间擦除",
@"Free-space wipe overwrites the unused space on a non-system drive, so previously deleted files in that free space become harder to recover with simple tools. Pick a folder on a non-system drive, Preview to see available space, reserve kept free, and bytes to write, acknowledge the warning, type confirmation, then Wipe free space. System drives are refused here; use file Clear or a Purge/Destroy path for system media.

Understand what it is for: after deleting sensitive files from a drive that stays in service, wiping free space reduces casual recovery. It is Clear-level only.

Costs and limits:
• It fills free space, so it takes time proportional to drive size, adds SSD wear, and can affect performance while running. Do not run it on a nearly full drive, a failing drive, or during the user's critical work.
• It does not touch allocated files, shadow copies, or data in SSD over-provisioning and remapped cells. Deleted data in those places may survive.
• Cloud sync can re-download what you deleted and wiped locally. Check sync, recycle bin and backups first, or you wipe and then restore the very data you meant to remove.

Preview numbers are the safety check: drive letter, available space and bytes to write must match the drive you intend. If they do not, cancel.",
@"Xóa không gian trống ghi đè không gian không dùng trên ổ không hệ thống, để file đã xóa trước trong không gian trống đó khó khôi phục bằng công cụ đơn giản. Chọn thư mục trên ổ không hệ thống, Xem trước thấy không gian khả dụng, dự trữ giữ trống, và byte sẽ ghi, thừa nhận cảnh báo, gõ xác nhận, rồi Xóa không gian trống. Ổ hệ thống bị từ chối tại đây; dùng Clear file hoặc đường Purge/Destroy cho phương tiện hệ thống.

Hiểu nó để làm gì: sau xóa file nhạy cảm khỏi ổ còn phục vụ, xóa không gian trống giảm khôi phục tùy tiện. Nó chỉ mức Clear.

Chi phí và giới hạn:
• Nó lấp không gian trống, nên tốn thời gian theo kích thước ổ, thêm mòn SSD, và ảnh hưởng hiệu năng khi chạy. Không chạy trên ổ gần đầy, ổ sắp hỏng, hoặc khi công việc trọng yếu người dùng.
• Nó không đụng file đã cấp, shadow copy, hay dữ liệu trong dự phòng SSD và ô ánh xạ lại. Dữ liệu đã xóa ở nơi đó có thể sống sót.
• Đồng bộ đám mây có thể tải lại thứ bạn xóa và xóa cục bộ. Kiểm tra đồng bộ, thùng rác và sao lưu trước, kẻo bạn xóa rồi khôi phục chính dữ liệu định gỡ.

Số xem trước là kiểm tra an toàn: ký tự ổ, không gian khả dụng và byte sẽ ghi phải khớp ổ bạn định. Nếu không, hủy.",
@"空闲空间擦除覆写非系统驱动器上的未用空间，使该空闲空间中先前删除的文件更难用简单工具恢复。选择非系统驱动器上的文件夹、预览查看可用空间、保留空闲和要写入字节、确认警告、键入确认，然后擦除空闲空间。系统驱动器在此被拒绝；对系统介质使用文件 Clear 或 Purge/Destroy 路径。

理解其用途：从继续服役的驱动器删除敏感文件后，擦除空闲空间减少随意恢复。它仅是 Clear 级别。

成本与限制：
• 它填充空闲空间，因此耗时与驱动器大小成比例、增加 SSD 磨损，运行时影响性能。不要在近满驱动器、故障驱动器或用户关键工作期间运行。
• 它不触碰已分配文件、卷影副本，或 SSD 过度预留和重映射单元中的数据。那些地方的已删除数据可能存活。
• 云同步可重新下载你本地删除和擦除的内容。先检查同步、回收站和备份，否则你擦除后又恢复正是要移除的数据。

预览数字是安全检查：驱动器盘符、可用空间和要写入字节必须与你打算的驱动器匹配。若不匹配，取消。"),
                S("4 · Purge/Destroy (guided and attested)", "4 · Purge/Destroy (hướng dẫn và chứng thực)", "4 · Purge/Destroy（指导与证明）",
@"This tab enumerates physical disks read-only: model, serial, size, bus, media, volumes, BitLocker status and eligibility. Blocked disks stay visible with the reason; there is no override. Hard blocks protect the system disk, the disk Windows is running from, and other unsafe targets. Select a disk to see partitions that would be lost, hard-block reasons and capability guidance.

Guided BitLocker crypto-erase, for eligible secondary drives only, is gated: the session must be launched with /unsafe, run as administrator, you type ENABLE PURGE to enable guided Purge for the session, type the full serial, type PURGE, and confirm. The app then shows steps you execute yourself in Windows tools: verify manage-bde status shows Fully Encrypted and Protection On for the exact letter, remove key protectors as guided, format or recreate volumes so the drive is empty and reusable, verify, and choose the outcome honestly: completed and verified empty, failed, or aborted before deleting key protectors. Disk identity is re-verified before steps and before recording. If verification finds readable data, treat the drive as NOT sanitized; use the manufacturer tool or Destroy.

Crypto-erase logic: data was encrypted with a key; destroying every copy of that key makes the ciphertext unrecoverable, even though the bits remain. It only works if the volume was fully encrypted before sensitive data was written, and no key copy survives in escrow, printout, or another protector. If BitLocker was turned on after data existed, plaintext remnants may remain outside the encrypted area.

Attested records document Purge/Destroy done outside this app (manufacturer sanitize tool, BIOS, destruction vendor): class, media model/size, serial (required for Destroy), method/tool, operator, witness, date, vendor, certificate number and chain of custody. The app records; it does not erase. Never create a record for work that did not happen.",
@"Tab này liệt kê đĩa vật lý chỉ đọc: model, serial, kích thước, bus, phương tiện, ổ, trạng thái BitLocker và đủ điều kiện. Đĩa bị chặn vẫn hiện kèm lý do; không có ghi đè. Chặn cứng bảo vệ đĩa hệ thống, đĩa Windows đang chạy, và mục tiêu không an toàn khác. Chọn đĩa xem phân vùng sẽ mất, lý do chặn cứng và hướng dẫn khả năng.

Crypto-erase BitLocker hướng dẫn, chỉ ổ phụ đủ điều kiện, bị cổng: phiên phải khởi chạy với /unsafe, chạy quản trị, bạn gõ ENABLE PURGE bật Purge hướng dẫn cho phiên, gõ đầy đủ serial, gõ PURGE, và xác nhận. Ứng dụng rồi hiện bước bạn tự thực hiện trong công cụ Windows: xác minh trạng thái manage-bde hiện Fully Encrypted và Protection On cho đúng ký tự, gỡ key protector theo hướng dẫn, định dạng hoặc tạo lại ổ để ổ trống và tái dùng, xác minh, và chọn kết quả trung thực: hoàn tất và xác minh trống, thất bại, hoặc hủy trước xóa key protector. Danh tính đĩa xác minh lại trước bước và trước ghi. Nếu xác minh thấy dữ liệu đọc được, coi ổ CHƯA vệ sinh; dùng công cụ nhà sản xuất hoặc Destroy.

Logic crypto-erase: dữ liệu mã hóa bằng khóa; hủy mọi bản sao khóa làm bản mã không khôi phục được, dù bit còn. Nó chỉ hoạt động nếu ổ mã hóa hoàn toàn trước dữ liệu nhạy cảm ghi, và không bản sao khóa sống sót trong escrow, bản in, hay protector khác. Nếu BitLocker bật sau dữ liệu tồn tại, tàn dư bản rõ có thể còn ngoài vùng mã hóa.

Hồ sơ chứng thực ghi Purge/Destroy làm ngoài ứng dụng này (công cụ sanitize nhà sản xuất, BIOS, nhà cung cấp hủy): lớp, model/kích thước phương tiện, serial (bắt buộc Destroy), phương pháp/công cụ, người vận hành, nhân chứng, ngày, nhà cung cấp, số chứng nhận và chuỗi lưu giữ. Ứng dụng ghi; nó không xóa. Không bao giờ tạo hồ sơ cho việc không xảy ra.",
@"此选项卡只读枚举物理磁盘：型号、序列号、大小、总线、介质、卷、BitLocker 状态和资格。被阻断磁盘仍可见并附理由；无覆盖。硬阻断保护系统磁盘、Windows 运行的磁盘和其他不安全目标。选择磁盘查看将丢失的分区、硬阻断理由和能力指导。

指导的 BitLocker 加密擦除，仅合格辅助驱动器，有门控：会话必须以 /unsafe 启动、以管理员运行，你键入 ENABLE PURGE 为会话启用指导 Purge、键入完整序列号、键入 PURGE 并确认。然后应用显示你在 Windows 工具中自己执行的步骤：验证 manage-bde 状态对确切盘符显示完全加密和保护开启、按指导移除密钥保护器、格式化或重新创建卷使驱动器为空且可再用、验证，并诚实选择结果：完成并验证为空、失败，或在删除密钥保护器前中止。步骤前和记录前重新验证磁盘身份。若验证发现可读数据，将驱动器视为未净化；使用制造商工具或 Destroy。

加密擦除逻辑：数据用密钥加密；销毁该密钥的每个副本使密文不可恢复，即使位仍在。它仅当卷在敏感数据写入前已完全加密，且无密钥副本在托管、打印或其他保护器中存活时有效。若 BitLocker 在数据存在后开启，明文残留可能留在加密区域外。

证明记录记录在此应用外完成的 Purge/Destroy（制造商净化工具、BIOS、销毁供应商）：类别、介质型号/大小、序列号（Destroy 必需）、方法/工具、操作员、见证人、日期、供应商、证书号和监管链。应用记录；它不擦除。永不为未发生的工作创建记录。"),
                S("5 · Records", "5 · Hồ sơ", "5 · 记录",
@"Every erase, wipe, guided Purge and attested Purge/Destroy creates a sanitization record/certificate (JSON, TXT and HTML) in %APPDATA%\\AIO_Tools_ITHelpdesk\\secure-erase, plus an audit entry in Restore & Undo history. This tab lists records, previews the selected one, exports it, and can Verify record chain.

Records are hash-chained: each record's hash covers the previous record's hash, so editing or deleting an earlier record is detectable. Verify record chain recomputes every hash and checks the links, read-only. A broken chain does not prove malice (files can be copied or restored incompletely), but it means the records can no longer be trusted as-is; investigate before relying on them for an audit or disposal decision.

A good record answers: what media (model, serial, size), what class and method, who operated and witnessed, when, what verification was done and its result, and where the media went next (reuse, transfer, vendor, destruction certificate). Export the record to the ticket or asset register; a record left only on the PC being disposed of is useless.

Failed and aborted outcomes are recorded too, and must stay recorded. A failed Purge record stating the drive is NOT sanitized protects the next person; deleting it to make the paperwork look clean is falsification.",
@"Mọi xóa, wipe, Purge hướng dẫn và Purge/Destroy chứng thực tạo hồ sơ/chứng nhận vệ sinh (JSON, TXT và HTML) trong %APPDATA%\\AIO_Tools_ITHelpdesk\\secure-erase, cộng mục kiểm toán trong lịch sử Khôi phục & Hoàn tác. Tab này liệt kê hồ sơ, xem trước hồ sơ chọn, xuất nó, và Xác minh chuỗi hồ sơ được.

Hồ sơ nối chuỗi hash: hash mỗi hồ sơ bao hash hồ sơ trước, nên sửa hoặc xóa hồ sơ trước phát hiện được. Xác minh chuỗi hồ sơ tính lại mọi hash và kiểm tra liên kết, chỉ đọc. Chuỗi hỏng không chứng minh ác ý (file có thể sao chép hoặc khôi phục không đầy đủ), nhưng nghĩa hồ sơ không còn tin nguyên trạng; điều tra trước dựa vào chúng cho kiểm toán hay quyết định loại bỏ.

Hồ sơ tốt trả lời: phương tiện gì (model, serial, kích thước), lớp và phương pháp gì, ai vận hành và chứng kiến, khi nào, xác minh gì và kết quả, và phương tiện đi đâu tiếp (tái dùng, chuyển, nhà cung cấp, chứng nhận hủy). Xuất hồ sơ vào ticket hoặc sổ tài sản; hồ sơ chỉ để trên máy bị loại bỏ là vô dụng.

Kết quả thất bại và hủy cũng ghi, và phải ở lại. Hồ sơ Purge thất bại ghi ổ CHƯA vệ sinh bảo vệ người sau; xóa nó làm giấy tờ trông sạch là giả mạo.",
@"每次擦除、擦拭、指导 Purge 和证明 Purge/Destroy 都在 %APPDATA%\\AIO_Tools_ITHelpdesk\\secure-erase 创建净化记录/证书（JSON、TXT 和 HTML），加恢复与撤销历史中的审计条目。此选项卡列出记录、预览所选、导出它，并可验证记录链。

记录是哈希链的：每条记录的哈希涵盖前一条记录的哈希，因此编辑或删除早期记录可检测。验证记录链重新计算每个哈希并检查链接，只读。断链不证明恶意（文件可被复制或不完全恢复），但意味着记录不能再原样信任；在依赖它们做审计或处置决定前调查。

好记录回答：什么介质（型号、序列号、大小）、什么类别和方法、谁操作和见证、何时、做了什么验证及其结果，以及介质下一步去哪里（再用、转让、供应商、销毁证书）。将记录导出到工单或资产登记；仅留在被处置电脑上的记录无用。

失败和中止结果也记录，且必须保留。声明驱动器未净化的失败 Purge 记录保护下一个人；删除它使文书看起来干净是伪造。"),
                S("Theory: SSD, TRIM, wear-leveling and verification", "Lý thuyết: SSD, TRIM, cân bằng mòn và xác minh", "理论：SSD、TRIM、磨损均衡与验证",
@"Hard disks store data in fixed sectors, so overwriting a sector replaces the data. SSD and NVMe flash do not work that way. The controller maps logical addresses to physical flash cells and constantly moves data for wear-leveling (spreading writes so cells age evenly), garbage collection and over-provisioning (spare capacity you cannot address). Overwriting a logical address usually writes a new cell and marks the old cell stale; the old data may remain until garbage collection erases that block. TRIM is the operating system telling the drive 'these logical blocks are no longer needed', which lets the controller erase them in background; timing and completeness vary by drive and firmware.

Consequences:
• File overwrite and free-space wipe on SSD are Clear at best, with real uncertainty about physical remnants. More passes mostly add wear, not assurance, which is why 1 pass is the NIST Clear recommendation.
• For sensitive SSD/NVMe leaving control, prefer Purge: manufacturer/ATA/NVMe sanitize or format with crypto-erase, or BitLocker crypto-erase if encryption was always on, executed with the proper tool and recorded. If Purge cannot be verified, Destroy.
• Verification by reading back logical addresses proves what the drive now returns, not what physical cells retain. That gap is exactly why NIST separates Clear from Purge.

Standards mapping: NIST SP 800-88 Rev. 2 is the method reference; ISO/IEC 27001:2022 Annex A 8.10 (information deletion), 7.10 (storage media), 7.14 (secure disposal or re-use of equipment) and 5.33 (protection of records) require the decision, method and record this workspace produces.",
@"Đĩa cứng lưu dữ liệu trong sector cố định, nên ghi đè sector thay dữ liệu. Flash SSD và NVMe không vậy. Bộ điều khiển ánh xạ địa chỉ logic tới ô flash vật lý và liên tục chuyển dữ liệu cho cân bằng mòn (rải ghi để ô già đều), thu gom rác và dự phòng thừa (dung lượng dự phòng bạn không địa chỉ được). Ghi đè địa chỉ logic thường ghi ô mới và đánh dấu ô cũ lỗi thời; dữ liệu cũ có thể còn đến khi thu gom rác xóa khối đó. TRIM là hệ điều hành nói ổ 'khối logic này không còn cần', cho bộ điều khiển xóa chúng nền; thời gian và đầy đủ khác theo ổ và firmware.

Hệ quả:
• Ghi đè file và xóa không gian trống trên SSD tối đa Clear, với bất định thật về tàn dư vật lý. Nhiều lượt chủ yếu thêm mòn, không đảm bảo, đó là vì sao 1 lượt là khuyến nghị NIST Clear.
• Với SSD/NVMe nhạy cảm rời kiểm soát, ưu tiên Purge: sanitize nhà sản xuất/ATA/NVMe hoặc định dạng crypto-erase, hoặc crypto-erase BitLocker nếu mã hóa luôn bật, thực hiện bằng công cụ đúng và ghi lại. Nếu Purge không xác minh được, Destroy.
• Xác minh đọc lại địa chỉ logic chứng minh ổ nay trả gì, không ô vật lý giữ gì. Khoảng cách đó đúng vì sao NIST tách Clear khỏi Purge.

Ánh xạ chuẩn: NIST SP 800-88 Rev. 2 là tham chiếu phương pháp; ISO/IEC 27001:2022 Phụ lục A 8.10 (xóa thông tin), 7.10 (phương tiện lưu trữ), 7.14 (loại bỏ hoặc tái dùng thiết bị an toàn) và 5.33 (bảo vệ hồ sơ) yêu cầu quyết định, phương pháp và hồ sơ khu vực này tạo.",
@"硬盘将数据存储在固定扇区，因此覆写扇区替换数据。SSD 和 NVMe 闪存不是这样。控制器将逻辑地址映射到物理闪存单元，并不断移动数据以磨损均衡（分散写入使单元均匀老化）、垃圾回收和过度预留（你无法寻址的备用容量）。覆写逻辑地址通常写入新单元并将旧单元标记为陈旧；旧数据可能保留直到垃圾回收擦除该块。TRIM 是操作系统告诉驱动器“这些逻辑块不再需要”，让控制器在后台擦除它们；时间和完整性因驱动器和固件而异。

后果：
• SSD 上的文件覆写和空闲空间擦除至多是 Clear，对物理残留有真实不确定性。更多遍数主要增加磨损，而非保证，这就是 1 遍是 NIST Clear 推荐的原因。
• 对于离开控制的敏感 SSD/NVMe，优先 Purge：制造商/ATA/NVMe 净化或带加密擦除的格式化，或若加密始终开启的 BitLocker 加密擦除，用正确工具执行并记录。若 Purge 无法验证，Destroy。
• 通过回读逻辑地址验证证明驱动器现在返回什么，不是物理单元保留什么。该差距正是 NIST 将 Clear 与 Purge 分开的原因。

标准映射：NIST SP 800-88 Rev. 2 是方法参考；ISO/IEC 27001:2022 附录 A 8.10（信息删除）、7.10（存储介质）、7.14（设备安全处置或再用）和 5.33（记录保护）要求此工作区产生的决定、方法和记录。"),
            };
        }
    }
}
