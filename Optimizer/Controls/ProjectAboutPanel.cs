using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>Main About page (sidebar, LAST below Options): the in-app
    /// equivalent of the GitHub README - what the project is, who it
    /// is for, every feature group, safety rules, requirements and
    /// support links. Only information already public in the README
    /// is shown. Searchable via the shared AboutPanel renderer;
    /// EN/VI/zh-Hans, wrap-safe at every DPI.</summary>
    internal sealed class ProjectAboutPanel : UserControl {
        static string L(string en, string vi, string zh)
        {
            return AboutContent.Pick(en, vi, zh);
        }

        internal ProjectAboutPanel()
        {
            Dock = DockStyle.Fill;
            Margin = new Padding(0);

            var header = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 3,
                Margin = new Padding(0),
                Padding = new Padding(Draw.SI(16), Draw.SI(14), Draw.SI(16), Draw.SI(4))
            };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            var title = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(Draw.SI(900), 0),
                Font = Typography.Get(16f, Typography.Weight.Semibold),
                Text = "AIO Tools IT Helpdesk"
            };
            var subtitle = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(Draw.SI(900), 0),
                Font = Typography.Get(10.5f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), 0, Draw.SI(8)),
                Text = L(
                    "One Windows toolkit for endpoint diagnosis, hardening, recovery and audit reporting - built for IT Helpdesk, Desktop Support and SysAdmin work on real machines.",
                    "Một bộ công cụ Windows cho chẩn đoán, tăng cứng, khôi phục và báo cáo kiểm toán - dành cho IT Helpdesk, Desktop Support và SysAdmin trên máy thật.",
                    "一套用于终端诊断、加固、恢复与审计报告的 Windows 工具包 - 面向 IT 服务台、桌面支持与系统管理员的真实机器。")
            };

            var links = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            links.Controls.Add(LinkButton("GitHub", Constants.GITHUB_REPO));
            links.Controls.Add(LinkButton("WhatsApp", Constants.SUPPORT_WHATSAPP_URL));
            links.Controls.Add(LinkButton("Telegram", Constants.SUPPORT_TELEGRAM_URL));
            links.Controls.Add(LinkButton("Email", Constants.SUPPORT_EMAIL_URL));
            links.Controls.Add(LinkButton(L("Report a bug", "Báo lỗi", "报告问题"),
                Constants.GITHUB_REPO + "/issues"));
            links.Controls.Add(LinkButton(L("Releases", "Bản phát hành", "发布版本"),
                Constants.GITHUB_REPO + "/releases"));

            header.Controls.Add(title, 0, 0);
            header.Controls.Add(subtitle, 0, 1);
            header.Controls.Add(links, 0, 2);

            var body = new AboutPanel(Sections()) { Dock = DockStyle.Fill };
            Controls.Add(body);
            Controls.Add(header);
        }

        static Button LinkButton(string text, string url)
        {
            var b = new Button
            {
                AutoSize = true,
                Text = text,
                Font = Typography.Get(10f, Typography.Weight.Semibold),
                Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(6)),
                Padding = new Padding(Draw.SI(14), Draw.SI(6), Draw.SI(14), Draw.SI(6))
            };
            b.Click += (s, e) =>
            {
                try { Process.Start(url); }
                catch (Exception ex) { AppLog.Error("ProjectAbout.OpenLink", ex); }
            };
            return b;
        }

        static AboutSection S(string tEn, string tVi, string tZh,
            string bEn, string bVi, string bZh)
        {
            return new AboutSection(tEn, tVi, tZh, bEn, bVi, bZh);
        }


        // ISO-style vertical presentation (approved sample): table of
        // contents first, numbered chapters, one feature per line
        // (semicolon bundles become separate bullet lines), and a
        // structured Purpose/Input/Result/Risk/Standard footer per
        // chapter. Content itself is unchanged.
        static AboutSection[] IsoSections(AboutSection[] sections)
        {
            // Aligned to Sections() order: admin, tree, groups
            // 1-10, Safety, Requirements.
            string[] riskEn = { "Read-only", "Read-only", "Read-only",
                "Medium - hardening changes confirm first",
                "Low - confirmed changes",
                "Medium - destructive tools confirm first",
                "Low - network changes confirm first",
                "Low - diagnostics read-only",
                "Medium - driver/printer changes confirm first",
                "Medium - restore confirms first",
                "Low - sending is manual only", "Low", "Low", "Low" };
            string[] stdEn = { "GPL-3.0", "ISO/IEC 27001 mapping aid",
                "ISO/IEC 27001 mapping aid",
                "CIS Benchmarks, NIST SP 800-53", "Winget / Microsoft Store",
                "NIST SP 800-88, ISO 32000",
                "RFC 1034/1035, RFC 792, RFC 826",
                "NVMe/ATA SMART, FIPS 180-4",
                "Microsoft driver signing", "Windows restore points",
                "ISO/IEC 27001 Annex A", "EN/VI/zh-Hans UI",
                "ISO/IEC 27001 Annex A", ".NET Framework 4.8" };
            System.Collections.Generic.List<AboutSection> outList =
                new System.Collections.Generic.List<AboutSection>();
            System.Text.StringBuilder tocEn = new System.Text.StringBuilder();
            System.Text.StringBuilder tocVi = new System.Text.StringBuilder();
            System.Text.StringBuilder tocZh = new System.Text.StringBuilder();
            for (int i = 0; i < sections.Length; i++)
            {
                tocEn.AppendLine((i + 1) + ". " + StripNumber(sections[i].TitleEn));
                tocVi.AppendLine((i + 1) + ". " + StripNumber(sections[i].TitleVi));
                tocZh.AppendLine((i + 1) + ". " + StripNumber(sections[i].TitleZh));
            }
            outList.Add(new AboutSection(
                "Contents", "Mục lục", "目录",
                tocEn.ToString(), tocVi.ToString(), tocZh.ToString()));
            for (int i = 0; i < sections.Length; i++)
            {
                AboutSection sec = sections[i];
                string risk = i < riskEn.Length ? riskEn[i] : "Low";
                string std = i < stdEn.Length ? stdEn[i] : "-";
                int chapter = i + 1;
                outList.Add(new AboutSection(
                    chapter + ". " + StripNumber(sec.TitleEn),
                    chapter + ". " + StripNumber(sec.TitleVi),
                    chapter + ". " + StripNumber(sec.TitleZh),
                    Vertical(sec.BodyEn, chapter) + "\n\n" + chapter + ".0 Purpose: see the numbered feature lines above.\nHow to use: open this group in the sidebar, read its About tab first, then the functional tab.\nInput: real Windows state / your selection.\nResult: shown, logged or exported in the owning group.\nRisk: " + risk + ".\nStandard: " + std + ".",
                    Vertical(sec.BodyVi, chapter) + "\n\n" + chapter + ".0 Mục đích: xem các dòng tính năng đã đánh số ở trên.\nCách dùng: mở nhóm này ở menu bên trái, đọc tab Giới thiệu trước, rồi tới tab chức năng.\nĐầu vào: trạng thái thật của Windows / lựa chọn của bạn.\nKết quả: hiển thị, ghi nhật ký hoặc xuất trong nhóm sở hữu.\nRủi ro: " + risk + ".\nChuẩn: " + std + ".",
                    Vertical(sec.BodyZh, chapter) + "\n\n" + chapter + ".0 目的：见上方编号功能行。\n使用方法：在左侧菜单打开本组，先读“关于”选项卡，再用功能选项卡。\n输入：Windows 真实状态 / 您的选择。\n结果：在所属组中显示、记录或导出。\n风险：" + risk + "。\n标准：" + std + "。"));
            }
            return outList.ToArray();
        }

        static string StripNumber(string title)
        {
            if (string.IsNullOrEmpty(title)) return title;
            int dot = title.IndexOf(" · ");
            if (dot > 0 && dot <= 3) return title.Substring(dot + 3);
            return title;
        }

        // Hierarchical numbering by group: chapter.feature, e.g.
        // 3.1, 3.2 under chapter 3 - one feature per numbered line.
        static string Vertical(string body, int chapter)
        {
            if (string.IsNullOrEmpty(body)) return body;
            string[] parts = body.Split(new[] { "; " },
                System.StringSplitOptions.None);
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < parts.Length; i++)
            {
                if (i > 0) sb.AppendLine();
                sb.Append(chapter).Append('.').Append(i + 1)
                  .Append(' ').Append(parts[i].Trim());
                if (i < parts.Length - 1 &&
                    !parts[i].TrimEnd().EndsWith(";")) sb.Append(';');
            }
            return sb.ToString();
        }

        internal static AboutSection[] Sections()
        {
            string version = "";
            try { version = Program.GetCurrentVersionTostring(); } catch { }
            AboutSection[] sections = new[]
            {
                S("About the project and its admin",
                  "Về dự án và người quản trị",
                  "关于项目与管理员",
                  "AIO Tools IT Helpdesk " + version + " (Preview) is maintained by " +
                  Constants.AUTHOR + " (MyLabs InfraOps). It is free and open source " +
                  "under GPL-3.0: " + Constants.GITHUB_REPO + "\n\n" +
                  "The idea is simple: a helpdesk technician on a real Windows machine " +
                  "should be able to diagnose, harden, recover and report from one place, " +
                  "seeing the real state of Windows - never invented values - with clear " +
                  "warnings and an undo path wherever the platform allows one.\n\n" +
                  "Support: WhatsApp/Telegram " + Constants.CONTACT_WHATSAPP +
                  ", email " + Constants.CONTACT_EMAIL + ", or GitHub Issues for bugs " +
                  "and feature requests. No data is collected by the app; reports leave " +
                  "the machine only when you explicitly send them.",
                  "AIO Tools IT Helpdesk " + version + " (Preview) do " +
                  Constants.AUTHOR + " (MyLabs InfraOps) phát triển và duy trì. Phần mềm " +
                  "miễn phí, mã nguồn mở theo giấy phép GPL-3.0: " + Constants.GITHUB_REPO + "\n\n" +
                  "Ý tưởng rất đơn giản: kỹ thuật viên helpdesk trên một máy Windows thật " +
                  "có thể chẩn đoán, tăng cứng, khôi phục và báo cáo ngay tại một nơi, " +
                  "thấy đúng trạng thái thật của Windows - không bao giờ bịa số liệu - " +
                  "với cảnh báo rõ ràng và đường hoàn tác ở mọi nơi nền tảng cho phép.\n\n" +
                  "Hỗ trợ: WhatsApp/Telegram " + Constants.CONTACT_WHATSAPP +
                  ", email " + Constants.CONTACT_EMAIL + ", hoặc GitHub Issues để báo lỗi " +
                  "và đề xuất tính năng. Ứng dụng không thu thập dữ liệu; báo cáo chỉ rời " +
                  "khỏi máy khi bạn chủ động gửi.",
                  "AIO Tools IT Helpdesk " + version + "（Preview）由 " +
                  Constants.AUTHOR + "（MyLabs InfraOps）维护。软件免费开源，采用 GPL-3.0 许可：" +
                  Constants.GITHUB_REPO + "\n\n" +
                  "理念很简单：服务台技术人员在一台真实的 Windows 机器上，应能在一个地方完成诊断、" +
                  "加固、恢复与报告，看到 Windows 的真实状态 - 绝不编造数值 - 并有清晰警告，" +
                  "且在平台允许时提供撤销路径。\n\n" +
                  "支持：WhatsApp/Telegram " + Constants.CONTACT_WHATSAPP +
                  "，邮箱 " + Constants.CONTACT_EMAIL + "，或通过 GitHub Issues 报告问题与建议功能。" +
                  "应用不收集数据；报告仅在你主动发送时离开本机。"),
                S("Feature tree and architecture",
                  "Cây tính năng và kiến trúc",
                  "功能树与架构",
                  "AIO Tools IT Helpdesk\n" +
                  "├─ 1 Overview - health dashboard and shortcuts\n" +
                  "├─ 2 Security - General toggles, Advanced, Execution/App Install Control, CIS, Browser & Account, YARA + URL/File check, Playbooks\n" +
                  "├─ 3 Software - Download/Winget, Installed & Startup, Microsoft 365, Software & License, Portable Apps\n" +
                  "├─ 4 Utilities & Files - Cleanup, File Unlock, Secure Erase, PDF, File Compressor, Copy Queue, ISO, Hex, USB history, Screenshot, Hash, File Recovery/Search, Registry, Integrator\n" +
                  "├─ 5 Network - Toolbox (DNS, Pinger, Tools), Monitor, Hosts, Wi-Fi Analyzer\n" +
                  "├─ 6 Hardware & Diagnostics - Inventory, Diagnostics, Useful Commands, Error Catalog, Disk Health, Folder Activity\n" +
                  "├─ 7 Devices & Driver - devices/drivers, Printer\n" +
                  "├─ 8 History & Recovery - history, undo, restore points\n" +
                  "├─ 9 Reports - HTML/Quick Report, CMDB, bundle, snapshots, Monitoring, Cloud Readiness\n" +
                  "├─ 10 Options - language, theme and application settings\n" +
                  "└─ 11 About - this in-app README\n\n" +
                  "Architecture: sidebar group -> sub-tabs -> feature panel. Every group has one About tab first (never auto-opened) explaining its sub-tabs, theory and standards. Ctrl+K jumps straight to a feature. Dangerous actions confirm first and keep an undo or quarantine path where Windows allows one.",
                  "AIO Tools IT Helpdesk\n" +
                  "├─ 1 Tổng quan - bảng sức khỏe và lối tắt\n" +
                  "├─ 2 Bảo mật - công tắc Chung, Nâng cao, Kiểm soát thực thi/cài ứng dụng, CIS, Trình duyệt & Tài khoản, YARA + Kiểm tra URL/Tệp, Playbook\n" +
                  "├─ 3 Phần mềm - Tải/Winget, Đã cài & Khởi động, Microsoft 365, Phần mềm & Giấy phép, Portable Apps\n" +
                  "├─ 4 Tiện ích & Tệp - Dọn dẹp, Mở khóa tệp, Xóa an toàn, PDF, Nén tệp, Hàng chờ sao chép, ISO, Hex, Lịch sử USB, Chụp màn hình, Băm, Khôi phục/Tìm tệp, Registry, Integrator\n" +
                  "├─ 5 Mạng - Hộp công cụ (DNS, Pinger, Công cụ), Giám sát, Hosts, Phân tích Wi-Fi\n" +
                  "├─ 6 Phần cứng & Chẩn đoán - Kiểm kê, Chẩn đoán, Lệnh hữu ích, Danh mục lỗi, Sức khỏe ổ cứng, Hoạt động thư mục\n" +
                  "├─ 7 Thiết bị & Driver - thiết bị/driver, Máy in\n" +
                  "├─ 8 Lịch sử & Khôi phục - lịch sử, hoàn tác, điểm khôi phục\n" +
                  "├─ 9 Báo cáo - HTML/Báo cáo nhanh, CMDB, gói chẩn đoán, ảnh chụp, Giám sát, Sẵn sàng đám mây\n" +
                  "├─ 10 Tùy chọn - ngôn ngữ, giao diện và cài đặt ứng dụng\n" +
                  "└─ 11 Giới thiệu - README trong ứng dụng này\n\n" +
                  "Kiến trúc: nhóm ở thanh bên -> tab con -> bảng tính năng. Mỗi nhóm có một tab Giới thiệu đầu tiên (không tự mở) giải thích tab con, lý thuyết và chuẩn. Ctrl+K nhảy thẳng tới tính năng. Thao tác nguy hiểm luôn xác nhận trước và giữ đường hoàn tác hoặc cách ly khi Windows cho phép.",
                  "AIO Tools IT Helpdesk\n" +
                  "├─ 1 总览 - 健康仪表板与快捷方式\n" +
                  "├─ 2 安全 - 通用开关、高级、执行/应用安装控制、CIS、浏览器与账户、YARA + URL/文件检查、Playbook\n" +
                  "├─ 3 软件 - 下载/Winget、已安装与启动、Microsoft 365、软件与许可、Portable Apps\n" +
                  "├─ 4 实用工具与文件 - 清理、文件解锁、安全擦除、PDF、文件压缩、复制队列、ISO、Hex、USB 历史、截图、哈希、文件恢复/搜索、注册表、Integrator\n" +
                  "├─ 5 网络 - 工具箱（DNS、Pinger、工具）、监控、Hosts、Wi-Fi 分析\n" +
                  "├─ 6 硬件与诊断 - 清单、诊断、实用命令、错误目录、磁盘健康、文件夹活动\n" +
                  "├─ 7 设备与驱动 - 设备/驱动、打印机\n" +
                  "├─ 8 历史与恢复 - 历史、撤销、还原点\n" +
                  "├─ 9 报告 - HTML/快速报告、CMDB、诊断包、快照、监控、云就绪\n" +
                  "├─ 10 选项 - 语言、主题与应用设置\n" +
                  "└─ 11 关于 - 本应用内 README\n\n" +
                  "架构：侧边栏组 -> 子标签 -> 功能面板。每组有一个置于首位（不自动打开）的关于标签，说明子标签、理论与标准。Ctrl+K 直达功能。危险操作先确认，并在 Windows 允许时保留撤销或隔离路径。"),
                S("1 · Overview",
                  "1 · Tổng quan",
                  "1 · 总览",
                  "Rich health dashboard: health score with stated methodology and the " +
                  "exact deductions behind it, machine/user/domain identity, protection " +
                  "status, live CPU/RAM/disk/battery/driver cards, performance charts, " +
                  "priority actions, recent changes and shortcuts (including Useful " +
                  "Commands and Ctrl+K). Missing sensors are shown as N/A, never invented.",
                  "Bảng điều khiển sức khỏe giàu thông tin: điểm sức khỏe kèm phương pháp " +
                  "tính và từng khoản trừ cụ thể, danh tính máy/người dùng/tên miền, trạng " +
                  "thái bảo vệ, thẻ CPU/RAM/ổ đĩa/pin/driver trực tiếp, biểu đồ hiệu năng, " +
                  "việc ưu tiên, thay đổi gần đây và lối tắt (gồm Lệnh hữu ích và Ctrl+K). " +
                  "Cảm biến thiếu hiển thị N/A, không bao giờ bịa.",
                  "丰富的健康仪表板：带计算方法与具体扣分项的健康分、机器/用户/域身份、保护状态、" +
                  "CPU/内存/磁盘/电池/驱动实时卡片、性能图表、优先事项、最近变更与快捷方式" +
                  "（含实用命令与 Ctrl+K）。缺失传感器显示 N/A，绝不编造。"),
                S("2 · Security",
                  "2 · Bảo mật",
                  "2 · 安全",
                  "General hardening toggles read from real Windows state (Advanced only " +
                  "with /unsafe); Execution & App Install Control (script/LOLBin blocking, " +
                  "install policy with backup/restore, AppLocker AuditOnly export); CIS " +
                  "Benchmark (31 probed controls, expected-vs-actual, per-item restore); " +
                  "Browser & Account (extension audit, Quick Inspection of history/" +
                  "downloads/cookies metadata - never saved passwords or cookie values - " +
                  "bookmark export/import preview, BitLocker status, certificate expiry); " +
                  "YARA triage (bundled hash-verified engine and rules, manual quarantine " +
                  "only) plus offline URL/File check (heuristics, YARA, Defender targeted " +
                  "scan, signature and disguise checks, manual VirusTotal web link - no " +
                  "API, no upload); 13 guided Playbooks with BSOD analysis.",
                  "Công tắc tăng cứng chung đọc từ trạng thái Windows thật (Nâng cao chỉ với " +
                  "/unsafe); Kiểm soát thực thi & cài ứng dụng (chặn script/LOLBin, chính " +
                  "sách cài đặt có sao lưu/khôi phục, xuất AppLocker AuditOnly); CIS " +
                  "Benchmark (31 kiểm soát được dò, kỳ vọng so thực tế, khôi phục từng mục); " +
                  "Trình duyệt & Tài khoản (kiểm tra tiện ích, Kiểm tra nhanh lịch sử/tải " +
                  "xuống/siêu dữ liệu cookie - không bao giờ mật khẩu đã lưu hay giá trị " +
                  "cookie - xem trước xuất/nhập dấu trang, trạng thái BitLocker, hạn chứng " +
                  "chỉ); Phân loại YARA (động cơ và luật đi kèm đã kiểm chứng băm, chỉ cách " +
                  "ly thủ công) cùng Kiểm tra URL/Tệp ngoại tuyến (heuristic, YARA, Defender " +
                  "quét mục tiêu, kiểm tra chữ ký và ngụy trang, liên kết VirusTotal thủ " +
                  "công - không API, không tải lên); 13 Playbook hướng dẫn kèm phân tích BSOD.",
                  "从真实 Windows 状态读取的通用加固开关（高级仅 /unsafe）；执行与应用安装控制（脚本/" +
                  "LOLBin 阻止、带备份/恢复的安装策略、AppLocker AuditOnly 导出）；CIS 基准（31 项探测" +
                  "控制、期望与实际对比、逐项恢复）；浏览器与账户（扩展审计、历史/下载/cookie 元数据快速" +
                  "检查 - 绝不读取已保存密码或 cookie 值 - 书签导出/导入预览、BitLocker 状态、证书到期）；" +
                  "YARA 分诊（内置经哈希验证的引擎与规则、仅手动隔离）及离线 URL/文件检查（启发式、YARA、" +
                  "Defender 定向扫描、签名与伪装检查、手动 VirusTotal 网页链接 - 无 API、不上传）；" +
                  "13 个引导式 Playbook 与蓝屏分析。"),
                S("3 · Software",
                  "3 · Phần mềm",
                  "3 · 软件",
                  "Download/Winget (curated installers plus Winget search, upgrade list and " +
                  "confirmed install/upgrade with exact package IDs, company standard-list " +
                  "import/export); Installed & Startup (installed-app inventory with " +
                  "search/filter/sort, export TXT/HTML/CSV/XML/Excel, local groups/notes, " +
                  "uninstall, startup impact estimates with keep/disable guidance, " +
                  "Autoruns-lite); Microsoft 365 repair (masked account, cache cleanup by " +
                  "rename with restore, never reads mail/documents/passwords); Software & " +
                  "License (Windows/Office license status, legitimate activation check, " +
                  "copy-only license commands); Portable Apps (official download links " +
                  "only - nothing bundled or downloaded by the app).",
                  "Tải ứng dụng/Winget (trình cài chọn lọc cùng tìm kiếm Winget, danh sách " +
                  "nâng cấp, cài/nâng cấp có xác nhận với đúng mã gói, nhập/xuất danh sách " +
                  "chuẩn công ty); Đã cài & Khởi động (kiểm kê ứng dụng đã cài với tìm " +
                  "kiếm/lọc/sắp xếp, xuất TXT/HTML/CSV/XML/Excel, nhóm/ghi chú cục bộ, gỡ " +
                  "cài đặt, ước tính ảnh hưởng khởi động kèm gợi ý giữ/tắt, Autoruns-lite); " +
                  "Sửa Microsoft 365 (che tài khoản, dọn bộ nhớ đệm bằng đổi tên có khôi " +
                  "phục, không bao giờ đọc thư/tài liệu/mật khẩu); Phần mềm & Giấy phép " +
                  "(trạng thái giấy phép Windows/Office, kiểm tra kích hoạt hợp lệ, lệnh " +
                  "giấy phép chỉ sao chép); Ứng dụng di động (chỉ liên kết tải chính thức - " +
                  "ứng dụng không đóng gói hay tải thay).",
                  "下载/Winget（精选安装程序，以及 Winget 搜索、升级列表、按确切包 ID 确认安装/升级、" +
                  "公司标准清单导入/导出）；已安装与启动（已安装应用清单，含搜索/筛选/排序、" +
                  "导出 TXT/HTML/CSV/XML/Excel、本地分组/备注、卸载、启动影响估算与保留/禁用建议、" +
                  "Autoruns-lite）；Microsoft 365 修复（账号脱敏、缓存改名清理可恢复、绝不读取邮件/" +
                  "文档/密码）；软件与许可（Windows/Office 许可状态、正版激活检查、仅复制的许可命令）；" +
                  "便携应用（仅官方下载链接 - 应用不打包也不代下载）。"),
                S("4 · Utilities & Files",
                  "4 · Tiện ích & Tệp",
                  "4 · 实用工具与文件",
                  "Cleanup (analyze first, per-category guidance); File Unlock (which " +
                  "process locks a file); Secure Erase (NIST SP 800-88 Clear with " +
                  "verification and hash-chained records, guided Purge/Destroy - behind a " +
                  "permanent warning strip); PDF basic tools (merge, split/extract, " +
                  "delete, rotate, reorder, metadata); File Compressor (images, PDF, " +
                  "Office, ZIP/TAR/TAR.GZIP with size estimate and verified output, never " +
                  "overwrites originals); Copy Queue (queued copy/sync/move/delete with " +
                  "preview, hash verification, quarantine and Windows Task Scheduler " +
                  "jobs); ISO mount/eject; read-only Hex viewer; USB device history; " +
                  "Screenshot; Hash & duplicates (SHA-256/SHA-1/MD5); File Recovery " +
                  "(Recycle Bin + Shadow Copy) and fast File Search; Registry fixes; " +
                  "Explorer Integrator (context menus, reversible).",
                  "Dọn dẹp (phân tích trước, hướng dẫn theo từng nhóm); Mở khóa tệp (tiến " +
                  "trình nào đang khóa tệp); Xóa an toàn (Clear theo NIST SP 800-88 có kiểm " +
                  "chứng và bản ghi chuỗi băm, Purge/Destroy có hướng dẫn - sau dải cảnh báo " +
                  "thường trực); PDF cơ bản (ghép, tách/trích, xóa, xoay, sắp xếp lại, siêu " +
                  "dữ liệu); Nén tệp (ảnh, PDF, Office, ZIP/TAR/TAR.GZIP có ước tính dung " +
                  "lượng và kiểm chứng đầu ra, không bao giờ ghi đè bản gốc); Hàng chờ sao " +
                  "chép (sao chép/đồng bộ/di chuyển/xóa theo hàng chờ, có xem trước, kiểm " +
                  "chứng băm, cách ly và lịch qua Windows Task Scheduler); Gắn/tháo ISO; " +
                  "Xem Hex chỉ đọc; Lịch sử thiết bị USB; Chụp màn hình; Băm & tệp trùng " +
                  "(SHA-256/SHA-1/MD5); Khôi phục tệp (Thùng rác + Shadow Copy) và Tìm tệp " +
                  "nhanh; Sửa Registry; Tích hợp Explorer (menu chuột phải, hoàn tác được).",
                  "清理（先分析、按类别指导）；文件解锁（哪个进程锁定文件）；安全擦除（按 NIST SP 800-88 " +
                  "Clear，含验证与哈希链记录，引导式 Purge/Destroy - 位于常驻警告条之后）；PDF 基础工具" +
                  "（合并、拆分/提取、删除、旋转、重排、元数据）；文件压缩（图片、PDF、Office、" +
                  "ZIP/TAR/TAR.GZIP，含大小估算与输出验证，绝不覆盖原文件）；复制队列（排队复制/同步/" +
                  "移动/删除，含预览、哈希验证、隔离与 Windows 任务计划作业）；ISO 挂载/弹出；只读 Hex " +
                  "查看；USB 设备历史；截图；哈希与重复文件（SHA-256/SHA-1/MD5）；文件恢复（回收站 + " +
                  "卷影副本）与快速文件搜索；注册表修复；Explorer 集成（右键菜单，可撤销）。"),
                S("5 · Network",
                  "5 · Mạng",
                  "5 · 网络",
                  "Toolbox, Monitor and Hosts in one workspace: adapters, connections and " +
                  "listening ports, ARP, DNS cache/lookup, Wi-Fi analysis (including " +
                  "surrounding networks), LAN scan, traceroute, port check, ping, DNS " +
                  "switcher, Wake-on-LAN and a HOSTS editor with backup. The About tab " +
                  "explains DNS, Ping/ICMP, TCP/UDP, ports, ARP, DHCP, NAT and Wi-Fi " +
                  "with their RFC/IEEE standards.",
                  "Hộp công cụ, Giám sát và Hosts trong một không gian: bộ điều hợp, kết nối " +
                  "và cổng đang nghe, ARP, bộ nhớ đệm/tra cứu DNS, phân tích Wi-Fi (gồm " +
                  "mạng xung quanh), quét LAN, traceroute, kiểm tra cổng, ping, đổi DNS, " +
                  "Wake-on-LAN và trình sửa HOSTS có sao lưu. Tab Giới thiệu giải thích " +
                  "DNS, Ping/ICMP, TCP/UDP, cổng, ARP, DHCP, NAT và Wi-Fi kèm chuẩn RFC/IEEE.",
                  "工具箱、监视与 Hosts 同处一区：适配器、连接与监听端口、ARP、DNS 缓存/查询、Wi-Fi 分析" +
                  "（含周边网络）、LAN 扫描、traceroute、端口检查、ping、DNS 切换、Wake-on-LAN 以及带备份的 " +
                  "HOSTS 编辑器。关于标签页讲解 DNS、Ping/ICMP、TCP/UDP、端口、ARP、DHCP、NAT 与 Wi-Fi " +
                  "及其 RFC/IEEE 标准。"),
                S("6 · Hardware & Diagnostics",
                  "6 · Phần cứng & Chẩn đoán",
                  "6 · 硬件与诊断",
                  "Inventory (machine, CPU, RAM, disk, GPU, battery - each card loads " +
                  "independently with its own timeout and retry); Diagnostics (interactive " +
                  "keyboard/display/speaker/microphone/webcam/mouse tests, battery health, " +
                  "RAM test guidance); Useful Commands (231 allowlisted troubleshooting " +
                  "commands in 18 groups, sorted basic to advanced, copy or run in " +
                  "PowerShell/CMD admin) and Error Catalog (102 common Windows errors " +
                  "with cause and fix steps); Disk Health (NVMe health log, ATA SMART, " +
                  "wear, temperature, power-on hours, benchmark, partition viewer); " +
                  "Folder Activity.",
                  "Kiểm kê (máy, CPU, RAM, ổ đĩa, GPU, pin - mỗi thẻ tải độc lập với thời " +
                  "gian chờ và thử lại riêng); Chẩn đoán (kiểm tra tương tác bàn phím/màn " +
                  "hình/loa/mic/webcam/chuột, sức khỏe pin, hướng dẫn test RAM); Lệnh hữu " +
                  "ích (231 lệnh xử lý sự cố trong danh sách cho phép, 18 nhóm, sắp xếp từ " +
                  "cơ bản đến nâng cao, sao chép hoặc chạy PowerShell/CMD quản trị) và Danh " +
                  "mục lỗi (102 lỗi Windows thường gặp kèm nguyên nhân và cách khắc phục); " +
                  "Sức khỏe ổ cứng (nhật ký NVMe, ATA SMART, độ mòn, nhiệt độ, giờ chạy, " +
                  "đo tốc độ, xem phân vùng); Hoạt động thư mục.",
                  "清单（机器、CPU、内存、磁盘、GPU、电池 - 每张卡独立加载，含各自超时与重试）；诊断" +
                  "（键盘/显示/扬声器/麦克风/摄像头/鼠标交互测试、电池健康、内存测试指导）；实用命令" +
                  "（231 条白名单排障命令，18 组，由基础到高级，可复制或以管理员 PowerShell/CMD 运行）与" +
                  "错误目录（102 个常见 Windows 错误，含原因与修复步骤）；磁盘健康（NVMe 健康日志、" +
                  "ATA SMART、磨损、温度、通电小时、基准测试、分区查看）；文件夹活动。"),
                S("7 · Devices & Driver",
                  "7 · Thiết bị & Driver",
                  "7 · 设备与驱动",
                  "PnP device health with problem-device highlighting, driver backup / " +
                  "install / remove assistance with Authenticode signature checks, Wi-Fi " +
                  "profile export/import (including encrypted export), standard Windows " +
                  "driver backup/restore, and a full Printer panel (spooler, default " +
                  "printer, offline/port/driver checks, stuck-queue handling with " +
                  "confirmation and read-back verification).",
                  "Sức khỏe thiết bị PnP với làm nổi thiết bị lỗi, hỗ trợ sao lưu/cài/gỡ " +
                  "driver kèm kiểm tra chữ ký Authenticode, xuất/nhập cấu hình Wi-Fi (gồm " +
                  "xuất mã hóa), sao lưu/khôi phục driver Windows chuẩn, và bảng Máy in đầy " +
                  "đủ (spooler, máy in mặc định, kiểm tra ngoại tuyến/cổng/driver, xử lý " +
                  "hàng chờ kẹt có xác nhận và kiểm chứng đọc lại).",
                  "PnP 设备健康并高亮问题设备，驱动备份/安装/移除辅助并校验 Authenticode 签名，" +
                  "Wi-Fi 配置导出/导入（含加密导出），标准 Windows 驱动备份/恢复，以及完整打印机面板" +
                  "（后台处理程序、默认打印机、离线/端口/驱动检查、卡队列处理含确认与回读验证）。"),
                S("8 · History & Recovery",
                  "8 · Lịch sử & Khôi phục",
                  "8 · 历史与恢复",
                  "System and scan history, tweak undo, Global Restore Defaults, and " +
                  "one-click restore-point creation with preflight diagnostics and " +
                  "new-sequence verification - success is claimed only when Windows " +
                  "confirms a new restore point exists.",
                  "Lịch sử hệ thống và quét, hoàn tác tinh chỉnh, Khôi phục mặc định toàn " +
                  "cục, và tạo điểm khôi phục một chạm kèm chẩn đoán tiền kiểm và kiểm chứng " +
                  "chuỗi mới - chỉ báo thành công khi Windows xác nhận điểm khôi phục mới " +
                  "thật sự tồn tại.",
                  "系统与扫描历史、调整撤销、全局恢复默认，以及一键创建还原点（含预检诊断与新序号验证）" +
                  "- 仅当 Windows 确认新还原点存在时才报告成功。"),
                S("9 · Reports",
                  "9 · Báo cáo",
                  "9 · 报告",
                  "Offline HTML report in the app language (ISO/IEC 27001 mapping aid, " +
                  "risk register, asset inventory, change diff, redaction, SHA-256 " +
                  "digest), one-page Quick Report beside it, CMDB export (CSV or JSON), " +
                  "redacted diagnostic bundle, before/after snapshots with diff, dispatch " +
                  "to Teams/Slack/Discord/Telegram/SMTP, threshold alerts, hash-chained " +
                  "audit log, Monitoring (HTTPS only, off by default, preview before any " +
                  "manual send) and Cloud Readiness checks.",
                  "Báo cáo HTML ngoại tuyến theo ngôn ngữ ứng dụng (hỗ trợ ánh xạ ISO/IEC " +
                  "27001, sổ rủi ro, kiểm kê tài sản, so sánh thay đổi, che dữ liệu, bản " +
                  "tóm tắt SHA-256), Báo cáo nhanh một trang bên cạnh, xuất CMDB (CSV hoặc " +
                  "JSON), gói chẩn đoán đã che, ảnh chụp trước/sau kèm so sánh, gửi tới " +
                  "Teams/Slack/Discord/Telegram/SMTP, cảnh báo ngưỡng, nhật ký kiểm toán " +
                  "chuỗi băm, Giám sát (chỉ HTTPS, tắt mặc định, xem trước trước mọi lần " +
                  "gửi thủ công) và kiểm tra Sẵn sàng đám mây.",
                  "按应用语言生成的离线 HTML 报告（ISO/IEC 27001 映射辅助、风险登记、资产清单、变更差异、" +
                  "脱敏、SHA-256 摘要），旁置一页快速报告，CMDB 导出（CSV 或 JSON），脱敏诊断包，前后快照" +
                  "与差异，发送至 Teams/Slack/Discord/Telegram/SMTP，阈值警报，哈希链审计日志，监控" +
                  "（仅 HTTPS、默认关闭、手动发送前预览）与云就绪检查。"),
                S("10 · Options, About and Ctrl+K",
                  "10 · Tùy chọn, Giới thiệu và Ctrl+K",
                  "10 · 选项、关于与 Ctrl+K",
                  "Options: language (English, Vietnamese, Simplified Chinese full UI; " +
                  "other languages use documented English fallback), light/dark theme and " +
                  "accent, settings export/import (never secrets), keyboard-shortcuts " +
                  "help (Ctrl+/), logs folder. This About page sits last in the sidebar, below Options. " +
                  "Every group also has its own About tab first (leftmost, never " +
                  "auto-opened) explaining each sub-tab plus the underlying theory and " +
                  "standards. Ctrl+K opens the command palette with deep links to " +
                  "features, commands and errors, diacritics-insensitive in Vietnamese.",
                  "Tùy chọn: ngôn ngữ (tiếng Anh, tiếng Việt, tiếng Trung giản thể đầy đủ; " +
                  "ngôn ngữ khác dùng tiếng Anh dự phòng có ghi rõ), giao diện sáng/tối và " +
                  "màu nhấn, xuất/nhập cài đặt (không bao giờ chứa bí mật), trợ giúp phím " +
                  "tắt (Ctrl+/), thư mục nhật ký. Trang Giới thiệu này nằm cuối cùng trong menu, dưới Tùy " +
                  "chọn. Mỗi nhóm cũng có tab Giới thiệu riêng ở đầu tiên (trái nhất, không " +
                  "tự mở) giải thích từng tab con cùng lý thuyết và chuẩn nền tảng. Ctrl+K " +
                  "mở bảng lệnh với liên kết sâu tới tính năng, lệnh và lỗi, tìm không dấu " +
                  "tiếng Việt.",
                  "选项：语言（英文、越南文、简体中文完整界面；其他语言使用有记录的英文回退）、深浅主题与" +
                  "强调色、设置导出/导入（绝不含机密）、键盘快捷键帮助（Ctrl+/）、日志文件夹。本关于页位于侧边栏最后，选项之下。每个组也有自己的关于标签页，位于最左且从不自动打开，讲解每个子标签及背后的理论" +
                  "与标准。Ctrl+K 打开命令面板，深链到功能、命令与错误，支持越南文无音调搜索。"),
                S("Safety by design",
                  "An toàn theo thiết kế",
                  "安全设计",
                  "- Real state first: values are read from Windows, not from the app's " +
                  "last saved value; missing data is N/A.\n" +
                  "- Undo where possible: tweak changes are recorded, CIS items restore " +
                  "individually, HOSTS edits are backed up, quarantine is reversible.\n" +
                  "- Confirm destructive work: uninstall, secure erase, free-space wipe, " +
                  "process kill, scheduled-task changes and driver removal all confirm first.\n" +
                  "- No fake success: an incomplete scan is never reported clean; a skipped " +
                  "restore point is never reported created.\n" +
                  "- Secrets stay secret: recovery keys, passwords, tokens and cookie " +
                  "values are never collected, logged or exported; stored secrets use DPAPI.\n" +
                  "- No credential extraction, no password bypass, no crack tools, no " +
                  "bundled proprietary software - legitimate administration only.",
                  "- Trạng thái thật trước: giá trị đọc từ Windows, không phải giá trị ứng " +
                  "dụng lưu lần trước; thiếu dữ liệu là N/A.\n" +
                  "- Hoàn tác khi có thể: thay đổi tinh chỉnh được ghi lại, mục CIS khôi " +
                  "phục từng mục, sửa HOSTS có sao lưu, cách ly đảo ngược được.\n" +
                  "- Xác nhận việc phá hủy: gỡ cài đặt, xóa an toàn, xóa không gian trống, " +
                  "kết thúc tiến trình, thay đổi tác vụ lịch và gỡ driver đều xác nhận trước.\n" +
                  "- Không thành công giả: quét chưa xong không bao giờ báo sạch; điểm khôi " +
                  "phục bị bỏ qua không bao giờ báo đã tạo.\n" +
                  "- Bí mật giữ kín: khóa khôi phục, mật khẩu, token và giá trị cookie " +
                  "không bao giờ bị thu thập, ghi nhật ký hay xuất; bí mật lưu trữ dùng DPAPI.\n" +
                  "- Không trích xuất thông tin đăng nhập, không vượt mật khẩu, không công " +
                  "cụ crack, không đóng gói phần mềm độc quyền - chỉ quản trị hợp lệ.",
                  "- 真实状态优先：数值读自 Windows，而非应用上次保存值；缺失数据为 N/A。\n" +
                  "- 尽可能可撤销：调整变更有记录、CIS 项逐项恢复、HOSTS 编辑有备份、隔离可逆。\n" +
                  "- 破坏性操作先确认：卸载、安全擦除、空闲空间擦除、结束进程、计划任务变更与驱动移除均先确认。\n" +
                  "- 无虚假成功：未完成的扫描绝不报告干净；跳过的还原点绝不报告已创建。\n" +
                  "- 机密保密：恢复密钥、密码、令牌与 cookie 值绝不收集、记录或导出；存储的机密使用 DPAPI。\n" +
                  "- 不提取凭据、不绕过密码、无破解工具、不打包专有软件 - 仅正当管理。"),
                S("Requirements, install and limitations",
                  "Yêu cầu, cài đặt và giới hạn",
                  "要求、安装与限制",
                  "Windows 10 or 11 (64-bit recommended; Server supported for advanced " +
                  "features), .NET Framework 4.8, administrator rights (expect a UAC " +
                  "prompt). Extract the whole release ZIP to a stable folder, keep the " +
                  "exe, its .config, the PDF library DLLs, tools\\ and rules\\ together, " +
                  "verify SHA256SUMS.txt, then run. Release ZIPs are currently unsigned, " +
                  "so SmartScreen may warn - verify the SHA-256 sums and only run a " +
                  "download obtained from the project's Releases page: " +
                  Constants.GITHUB_REPO + "/releases\n\n" +
                  "Honest limits: the CIS score covers a probed subset, not the complete " +
                  "CIS Benchmark; the ISO report is a mapping aid, not certification; " +
                  "offline URL/file checks report signals, not a guarantee of safety; " +
                  "virtual machines expose little disk/sensor health, so N/A there is " +
                  "correct, not a bug. License: GPL-3.0.",
                  "Windows 10 hoặc 11 (khuyến nghị 64-bit; Server hỗ trợ tính năng nâng " +
                  "cao), .NET Framework 4.8, quyền quản trị (sẽ có hộp UAC). Giải nén toàn " +
                  "bộ ZIP phát hành vào thư mục ổn định, giữ exe, tệp .config của nó, các " +
                  "DLL thư viện PDF, tools\\ và rules\\ cùng nhau, kiểm chứng " +
                  "SHA256SUMS.txt rồi chạy. ZIP phát hành hiện chưa ký số nên SmartScreen " +
                  "có thể cảnh báo - hãy kiểm chứng tổng SHA-256 và chỉ chạy bản tải từ " +
                  "trang Releases của dự án: " + Constants.GITHUB_REPO + "/releases\n\n" +
                  "Giới hạn trung thực: điểm CIS chỉ gồm tập con được dò, không phải toàn " +
                  "bộ CIS Benchmark; báo cáo ISO là hỗ trợ ánh xạ, không phải chứng nhận; " +
                  "kiểm tra URL/tệp ngoại tuyến báo tín hiệu, không đảm bảo an toàn; máy ảo " +
                  "lộ rất ít sức khỏe ổ đĩa/cảm biến nên N/A ở đó là đúng, không phải lỗi. " +
                  "Giấy phép: GPL-3.0.",
                  "Windows 10 或 11（推荐 64 位；Server 支持高级功能）、.NET Framework 4.8、管理员权限" +
                  "（会出现 UAC 提示）。将整个发布 ZIP 解压到稳定文件夹，保持 exe、其 .config、PDF 库 DLL、" +
                  "tools\\ 与 rules\\ 在一起，验证 SHA256SUMS.txt 后运行。发布 ZIP 目前未签名，SmartScreen " +
                  "可能警告 - 请验证 SHA-256，并仅运行从项目 Releases 页下载的文件：" +
                  Constants.GITHUB_REPO + "/releases\n\n" +
                  "诚实限制：CIS 分数仅覆盖探测子集，并非完整 CIS 基准；ISO 报告是映射辅助，并非认证；" +
                  "离线 URL/文件检查报告信号，不保证安全；虚拟机很少暴露磁盘/传感器健康，因此那里的 N/A " +
                  "是正确的，不是错误。许可：GPL-3.0。")
            };
            return IsoSections(sections);
        }
    }
}
