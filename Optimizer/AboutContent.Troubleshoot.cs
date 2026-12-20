using System.Collections.Generic;

namespace Optimizer {
    /// <summary>About sections for Diagnostics sub-tabs 8-9:
    /// Troubleshoot Commands and Error Catalog. Appended to the
    /// diagnostics workspace sections so About appears once.</summary>
    internal static partial class AboutContent {
        static void AddTroubleshoot(Dictionary<string, AboutSection[]> map)
        {
            var extra = new[] {
                S("Troubleshoot Commands: what this is",
                  "Lệnh xử lý sự cố: đây là gì",
                  "故障排查命令：这是什么",
@"A library of reviewed Windows commands grouped by problem area (network, Windows Update, drivers, disk, boot guidance, cleanup, printer, keyboard/mouse, display/audio/camera, services, accounts, security, backup, registry, event logs, power, USB, browser). Every group is sorted basic to advanced, common commands first. You can copy a command, run it and capture the output inside the app, or open PowerShell/CMD as administrator with the command prefilled.

Only allowlisted commands exist here. There is no free-form shell box, so a pasted or mistyped destructive command cannot run by accident. Parameters such as host, port, drive or folder are validated before anything runs.",
@"Thư viện lệnh Windows đã kiểm duyệt, chia theo nhóm sự cố (mạng, Windows Update, driver, ổ cứng, hướng dẫn khởi động, dọn rác, máy in, bàn phím/chuột, màn hình/âm thanh/camera, dịch vụ, tài khoản, bảo mật, sao lưu, registry, nhật ký sự kiện, nguồn điện, USB, trình duyệt). Mọi nhóm sắp xếp cơ bản đến nâng cao, lệnh thường dùng trước. Bạn có thể sao chép lệnh, chạy và thu kết quả ngay trong app, hoặc mở PowerShell/CMD quyền quản trị với lệnh điền sẵn.

Chỉ có lệnh trong danh sách cho phép. Không có ô nhập lệnh tự do, nên không thể chạy nhầm lệnh phá hoại do dán hoặc gõ sai. Tham số như tên máy, cổng, ổ đĩa, thư mục được kiểm tra chặt trước khi chạy.",
@"已审核的 Windows 命令库，按问题分组（网络、Windows 更新、驱动、磁盘、启动指导、清理、打印机、键盘/鼠标、显示/音频/摄像头、服务、账户、安全、备份、注册表、事件日志、电源、USB、浏览器）。每组按基础到高级排序，常用命令在前。可复制命令、在应用内运行并捕获输出，或以管理员身份打开预填命令的 PowerShell/CMD。

这里只有白名单命令，没有自由输入 shell，因此不会误运行粘贴或打错的破坏性命令。主机、端口、驱动器、文件夹等参数在运行前严格校验。"),
                S("Risk levels, UAC and exit codes",
                  "Mức rủi ro, UAC và mã thoát",
                  "风险级别、UAC 与退出代码",
@"Read-only commands change nothing and run immediately. Light-fix commands preview the exact command and ask for confirmation. Disruptive commands can drop the network, close apps or need a restart, so they warn strongly first: save your work. Guidance-only entries (for example boot repair) have no run button at all; follow them in the Windows Recovery Environment or with IT support.

UAC is the Windows prompt asking for administrator rights; declining it means nothing ran, and the app says so instead of claiming success. The exit code is the number a command returns: 0 usually means success, anything else is shown in the log with the elapsed time. You can stop a running command, and long commands time out instead of hanging forever. Exported logs are redacted (user profile, user name, password/token patterns).",
@"Lệnh chỉ đọc không thay đổi gì và chạy ngay. Lệnh sửa nhẹ hiện lệnh nguyên văn và hỏi xác nhận. Lệnh gián đoạn có thể mất mạng, đóng ứng dụng hoặc cần khởi động lại nên cảnh báo mạnh trước: hãy lưu việc. Mục chỉ hướng dẫn (ví dụ sửa khởi động) không có nút chạy; thực hiện trong môi trường khôi phục Windows hoặc cùng IT hỗ trợ.

UAC là hộp thoại Windows hỏi quyền quản trị; từ chối nghĩa là chưa chạy gì cả, và app báo đúng như vậy thay vì báo thành công giả. Mã thoát là số lệnh trả về: 0 thường là thành công, số khác hiện trong nhật ký kèm thời gian chạy. Bạn có thể dừng lệnh đang chạy, lệnh dài có giới hạn thời gian. Nhật ký xuất ra được che thông tin nhạy cảm (thư mục người dùng, tên người dùng, mẫu mật khẩu/token).",
@"只读命令不改变任何内容，立即运行。轻微修复命令会预览完整命令并要求确认。有中断的命令可能断网、关闭应用或需要重启，因此会先强烈警告：请保存工作。仅指导条目（例如启动修复）完全没有运行按钮；请在 Windows 恢复环境中或在 IT 支持下操作。

UAC 是 Windows 请求管理员权限的提示；拒绝意味着什么都没运行，应用会如实说明而不是假报成功。退出代码是命令返回的数字：0 通常表示成功，其他数字会与耗时一起显示在日志中。可以停止正在运行的命令，长命令会超时而不是无限挂起。导出的日志已脱敏（用户目录、用户名、密码/token 模式）。"),
                S("Error Catalog: reading an error code",
                  "Thông báo lỗi: cách đọc mã lỗi",
                  "错误目录：如何读错误代码",
@"Paste an error code or message (for example Code 43, 0x80070005, INACCESSIBLE_BOOT_DEVICE) or browse by group: Windows Update, blue screen, network, drivers, printer, activation, disk, app crashes, boot, audio/display/camera, keyboard/mouse/Bluetooth, security. Each entry explains the meaning in plain language, common causes, and fix steps from easiest to hardest, with related allowlisted commands one click away and official Microsoft support as reference.

Theory: a hex code such as 0x80070005 is a Windows HRESULT; the last part identifies the failure (here access denied). Device Manager codes (10, 28, 43...) describe why a device cannot start. Blue-screen stop codes name the failing subsystem, not always the root cause, so work from the easiest reversible step and stop when data loss is possible.",
@"Dán mã lỗi hoặc thông báo (ví dụ Code 43, 0x80070005, INACCESSIBLE_BOOT_DEVICE) hoặc duyệt theo nhóm: Windows Update, màn hình xanh, mạng, driver, máy in, kích hoạt, ổ cứng, ứng dụng crash, khởi động, âm thanh/màn hình/camera, bàn phím/chuột/Bluetooth, bảo mật. Mỗi mục giải thích ý nghĩa đời thường, nguyên nhân thường gặp, bước sửa dễ đến khó, lệnh liên quan đã kiểm duyệt bấm là tới, và hỗ trợ Microsoft chính thức để tham khảo.

Lý thuyết: mã hex như 0x80070005 là HRESULT của Windows; phần cuối xác định lỗi (ở đây là không có quyền). Mã Device Manager (10, 28, 43...) mô tả vì sao thiết bị không khởi động được. Mã màn hình xanh gọi tên phân hệ lỗi, không phải lúc nào cũng là nguyên nhân gốc, nên hãy làm từ bước dễ và hoàn tác được, dừng khi có nguy cơ mất dữ liệu.",
@"粘贴错误代码或消息（例如 Code 43、0x80070005、INACCESSIBLE_BOOT_DEVICE）或按组浏览：Windows 更新、蓝屏、网络、驱动、打印机、激活、磁盘、应用崩溃、启动、音频/显示/摄像头、键盘/鼠标/蓝牙、安全。每条都用通俗语言解释含义、常见原因和从易到难的修复步骤，相关白名单命令一键可达，并以 Microsoft 官方支持为参考。

理论：0x80070005 等十六进制代码是 Windows HRESULT；尾部标识故障（此处为拒绝访问）。设备管理器代码（10、28、43…）说明设备为何无法启动。蓝屏停止代码指出故障子系统，不一定是根因，因此应从最容易且可逆的步骤开始，有数据丢失风险时停止。"),
                S("Safety rules that never bend",
                  "Quy tắc an toàn không phá vỡ",
                  "不可突破的安全规则",
@"Driver restore previews the selected packages first and installs selectively, never blindly in bulk. Disk repair goes read-only, then scan, then fix scheduled at restart; never format. Boot repair in normal Windows is read-only; fixing BCD/MBR happens only as guided steps in WinRE after backup and BitLocker checks. Cleanup always previews and quarantines or uses the Recycle Bin by default. There is no password reveal or change, no activation crack, no disabling Defender or Firewall, no registry cleaner, and no deleting event logs in this library.",
@"Khôi phục driver xem trước gói đã chọn và cài chọn lọc, không cài hàng loạt mù. Sửa ổ đĩa đi từ chỉ đọc, quét, rồi sửa hẹn khởi động lại; không bao giờ format. Sửa khởi động trong Windows thường chỉ đọc; sửa BCD/MBR chỉ là bước hướng dẫn trong WinRE sau sao lưu và kiểm tra BitLocker. Dọn rác luôn xem trước và cách ly hoặc dùng Thùng rác mặc định. Thư viện này không hiện hay đổi mật khẩu, không crack kích hoạt, không tắt Defender hay Firewall, không dọn registry, không xóa nhật ký sự kiện.",
@"驱动恢复先预览所选包并选择性安装，绝不盲目批量安装。磁盘修复从只读、扫描到重启时修复；绝不格式化。正常 Windows 中启动修复只读；修复 BCD/MBR 仅作为 WinRE 中的指导步骤，且需先备份并检查 BitLocker。清理始终预览并默认隔离或使用回收站。本库不显示或更改密码、不破解激活、不禁用 Defender 或防火墙、不清理注册表、不删除事件日志。")
            };
            AboutSection[] existing;
            if (map.TryGetValue("diagnosticsTab", out existing) && existing != null)
            {
                var all = new List<AboutSection>(existing);
                all.AddRange(extra);
                map["diagnosticsTab"] = all.ToArray();
            }
            else map["diagnosticsTab"] = extra;
        }
    }
}
