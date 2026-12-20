using System.Collections.Generic;

namespace Optimizer {
    /// <summary>About section for Phase C (1.1): Central
    /// Monitoring as the third sub-tab of Reports, Alerts &amp;
    /// Audit. Appended to that workspace's existing About content
    /// (applicationConfigTab) so the workspace still has exactly
    /// one global About tab, first on the left, never
    /// auto-opened.</summary>
    internal static partial class AboutContent {
        internal static void AddPhaseC(Dictionary<string, AboutSection[]> map)
        {
            Append(map, "applicationConfigTab", new[] {
                S("Central Monitoring / Grafana (Reports)",
                  "Giám sát tập trung / Grafana (Báo cáo)",
                  "集中监控 / Grafana（报告）",
@"What it does: after you configure it, this tab collects this machine's inventory - hostname, group, logged-on user, masked IP addresses, manufacturer/model, masked BIOS serial, OS version/build, CPU/RAM/disks (masked serials)/GPU, installed software, Windows/Office license status with only the last 5 characters of product keys, disk volumes, uptime, pending-reboot and Print Spooler state - and POSTs it as JSON to the ingestion API of your own monitoring server, which stores it for Grafana dashboards. It is the reporting half of the helpdesk loop: the fleet view in Grafana shows which machines exist, what they run and which licenses are not activated.

Safety rules, by design: no server address is built into the app (the endpoint starts blank; IT gives you the address and token). HTTPS is required - plain HTTP is rejected, including localhost, because it would send the inventory and the API token unencrypted; URLs with embedded passwords are refused too. Monitoring is off by default and sending is manual only: there is no automatic or scheduled sending in this version, and every send asks for confirmation first. Preview Payload shows the exact JSON that will leave this PC - serial numbers are masked to their last 4 characters and IP addresses to their first three octets inside the payload itself, so the preview is not a redacted copy of something fuller. The API token is stored encrypted with DPAPI for your Windows user, is never shown on screen, never written to logs or the audit chain, and is not part of the payload. Delete Configuration removes the saved endpoint, Grafana URL and token from this PC. A send times out after 30 seconds and failures say honestly what happened (rejected, unreachable, timeout) instead of claiming success.

Theory: this is agentless-by-default inventory reporting over a standard HTTPS POST with a bearer token, the same shape as Prometheus/Grafana-ecosystem ingestion APIs: the client pushes a versioned JSON snapshot (schemaVersion), the server stores time-stamped rows, and Grafana queries them for dashboards and alerts. TLS (HTTPS) provides encryption and server authentication - verify the certificate belongs to your server; a certificate warning means stop, not click through. Least-data principles apply: collect only what fleet management needs, mask identifiers that are not needed in full, keep secrets in OS-protected storage (DPAPI), and let the user see and approve exactly what leaves the machine. The server side (ingestion API, database, Grafana, token issuing and retention) is operated by IT, not by this app; treat the collected inventory as internal data and control who can view the dashboards.",
@"Làm gì: sau khi bạn cấu hình, tab này thu thập thông tin máy này - hostname, nhóm máy, user đang đăng nhập, địa chỉ IP đã che, hãng/model, serial BIOS đã che, phiên bản/build hệ điều hành, CPU/RAM/ổ cứng (serial đã che)/GPU, phần mềm đã cài, trạng thái license Windows/Office với chỉ 5 ký tự cuối của product key, dung lượng ổ, thời gian chạy, chờ khởi động lại và trạng thái Print Spooler - rồi gửi dạng JSON tới API nhận dữ liệu của server giám sát của chính bạn, nơi lưu trữ cho dashboard Grafana. Đây là nửa báo cáo của vòng helpdesk: góc nhìn toàn bộ máy trong Grafana cho thấy máy nào tồn tại, chạy gì và license nào chưa kích hoạt.

Quy tắc an toàn theo thiết kế: không có địa chỉ server dựng sẵn trong app (endpoint bắt đầu trống; IT cấp địa chỉ và token cho bạn). Bắt buộc HTTPS - HTTP thường bị từ chối, kể cả localhost, vì nó gửi thông tin máy và token API không mã hóa; URL chứa mật khẩu cũng bị từ chối. Giám sát mặc định tắt và chỉ gửi thủ công: bản này không tự gửi hay gửi định kỳ, và mỗi lần gửi đều hỏi xác nhận trước. Xem dữ liệu sẽ gửi hiển thị chính xác JSON sẽ rời khỏi máy này - số serial được che còn 4 ký tự cuối và địa chỉ IP còn ba octet đầu ngay trong dữ liệu, nên bản xem trước không phải bản che của một thứ đầy đủ hơn. Token API được lưu mã hóa DPAPI cho user Windows của bạn, không bao giờ hiển thị, không ghi vào log hay audit chain, và không nằm trong dữ liệu gửi. Xóa cấu hình gỡ endpoint, URL Grafana và token đã lưu khỏi máy này. Một lần gửi hết hạn sau 30 giây và thất bại báo trung thực chuyện gì xảy ra (bị từ chối, không tới được, hết thời gian) thay vì nhận thành công.

Lý thuyết: đây là báo cáo thông tin máy dạng đẩy qua HTTPS POST chuẩn với bearer token, cùng hình dạng API nhận dữ liệu của hệ sinh thái Prometheus/Grafana: client đẩy một bản chụp JSON có phiên bản (schemaVersion), server lưu các dòng có dấu thời gian, và Grafana truy vấn chúng cho dashboard và cảnh báo. TLS (HTTPS) cung cấp mã hóa và xác thực server - hãy kiểm chứng chứng chỉ thuộc về server của bạn; cảnh báo chứng chỉ nghĩa là dừng lại, không bấm qua. Áp dụng nguyên tắc ít dữ liệu nhất: chỉ thu thập thứ quản lý đội máy cần, che định danh không cần đầy đủ, giữ bí mật trong kho được hệ điều hành bảo vệ (DPAPI), và để user thấy và duyệt chính xác thứ rời khỏi máy. Phía server (API nhận dữ liệu, cơ sở dữ liệu, Grafana, cấp token và thời gian lưu) do IT vận hành, không phải app này; coi thông tin máy đã thu thập là dữ liệu nội bộ và kiểm soát ai xem được dashboard.",
@"功能：您配置后，此标签收集本机清单——主机名、设备组、登录用户、掩码 IP 地址、制造商/型号、掩码 BIOS 序列号、操作系统版本/内部版本、CPU/内存/磁盘（序列号已掩码）/GPU、已安装软件、Windows/Office 许可证状态（仅产品密钥最后 5 个字符）、磁盘卷、运行时间、待重启和 Print Spooler 状态——并以 JSON 形式 POST 到您自己监控服务器的接收 API，由其存储供 Grafana 仪表板使用。这是服务台闭环的报告一半：Grafana 中的机群视图显示有哪些机器、运行什么、哪些许可证未激活。

设计上的安全规则：应用未内置任何服务器地址（端点初始为空；由 IT 提供地址和令牌）。必须使用 HTTPS——明文 HTTP 会被拒绝，包括 localhost，因为它会未加密地发送清单和 API 令牌；含嵌入密码的 URL 也会被拒绝。监控默认关闭且仅手动发送：本版本没有自动或定时发送，每次发送都会先要求确认。“预览将发送的数据”显示确切将离开本机的 JSON——序列号在数据本身中掩码为最后 4 个字符，IP 地址掩码为前三个八位组，因此预览不是更完整内容的脱敏副本。API 令牌使用 DPAPI 为您的 Windows 用户加密存储，永不显示、永不写入日志或审计链，也不属于发送数据的一部分。“删除配置”会从本机移除已保存的端点、Grafana URL 和令牌。发送在 30 秒后超时，失败会如实说明发生了什么（被拒绝、无法到达、超时），而不是声称成功。

原理：这是通过标准 HTTPS POST 加 bearer 令牌的清单报告，与 Prometheus/Grafana 生态接收 API 形态相同：客户端推送带版本的 JSON 快照（schemaVersion），服务器存储带时间戳的行，Grafana 查询它们用于仪表板和警报。TLS（HTTPS）提供加密和服务器身份验证——请确认证书属于您的服务器；证书警告意味着停止，而不是点过去。遵循最小数据原则：仅收集机群管理所需内容，掩码不需要完整的标识符，将秘密保存在操作系统保护的存储中（DPAPI），并让用户看到并批准确切离开机器的内容。服务器端（接收 API、数据库、Grafana、令牌签发与保留）由 IT 运营，而非本应用；请将收集的清单视为内部数据，并控制谁可以查看仪表板。")
            });
        }
    }
}
