using System.Collections.Generic;

namespace Optimizer {
    /// <summary>About sections for Phase B (1.1): Printer in
    /// Devices &amp; Drivers, Microsoft 365 Repair in Apps, App
    /// Install Control in Execution Control. Appended to the
    /// existing workspace About content so each workspace still has
    /// exactly one global About tab, first on the left, never
    /// auto-opened. (Monitoring arrived in Phase C; see
    /// AboutContent.PhaseC.cs.)</summary>
    internal static partial class AboutContent {
        internal static void AddPhaseB(Dictionary<string, AboutSection[]> map)
        {
            Append(map, "deviceDriverTab", new[] {
                S("Printer & Print Spooler (Devices & Driver)",
                  "Máy in & Print Spooler (Thiết bị & Driver)",
                  "打印机与打印后台处理程序（设备与驱动）",
@"What it shows: every printer Windows knows, with default flag, status (idle, printing, offline, paper/toner errors), queued job count, driver, port and location, plus the selected printer's job queue (document, owner, status, size, submitted time) and the Print Spooler service state. Data comes from WMI (Win32_Printer / Win32_PrintJob), the same source Windows itself reports, loaded only when you first open the tab or press Refresh.

What you can change, each with confirmation where it affects others and a read-back afterwards: Set as Default (verified against the real default), Print Test Page (a sent job is not proof it printed), Cancel All Jobs for the selected printer, Restart Spooler (affects every printer on this PC; queued jobs may be lost), Test Network Printer (ping plus TCP 9100/631/515 probe of the host from its port; USB/WSD/shared queues expose no host), and shortcuts to Windows printer Settings and Print Management. Change actions are written to the audit log. Fix order for a stuck queue: cancel jobs first, restart the spooler only if jobs remain.

Theory: applications print to a queue, not directly to hardware. The Print Spooler service stores jobs as spool files and feeds them to the printer through its driver and port monitor, so one stuck job or a wedged spooler blocks everything behind it. Network printers usually accept raw printing on TCP 9100 (JetDirect), IPP on 631, or LPD on 515; if none answer, check power, cable/Wi-Fi and whether the printer IP changed under DHCP - a fixed IP or DHCP reservation prevents that class of failure. A job already sent to the physical printer may still print after cancellation, because the printer's own memory is outside Windows control.",
@"Hiển thị gì: mọi máy in Windows biết, với cờ mặc định, trạng thái (rảnh, đang in, ngoại tuyến, lỗi giấy/mực), số job đang chờ, driver, cổng và vị trí, kèm hàng đợi job của máy in đã chọn (tài liệu, người gửi, trạng thái, dung lượng, thời gian gửi) và trạng thái dịch vụ Print Spooler. Dữ liệu từ WMI (Win32_Printer / Win32_PrintJob), cùng nguồn Windows tự báo, chỉ tải khi bạn mở tab lần đầu hoặc bấm Làm mới.

Đổi được gì, việc ảnh hưởng người khác đều hỏi xác nhận và đọc lại kiểm chứng sau: Đặt làm mặc định (kiểm chứng với mặc định thật), In trang test (job đã gửi không chứng minh đã in), Hủy mọi job của máy in đã chọn, Khởi động lại Spooler (ảnh hưởng mọi máy in trên máy; job đang chờ có thể mất), Kiểm tra máy in mạng (ping kèm kiểm tra TCP 9100/631/515 tới host theo cổng; máy in USB/WSD/chia sẻ không lộ host), và lối tắt tới Settings máy in và Print Management của Windows. Thay đổi được ghi audit log. Thứ tự xử lý kẹt hàng đợi: hủy job trước, chỉ khởi động lại spooler khi job vẫn còn.

Lý thuyết: ứng dụng in vào hàng đợi, không in thẳng tới phần cứng. Dịch vụ Print Spooler lưu job thành file spool và đưa tới máy in qua driver và port monitor, nên một job kẹt hoặc spooler treo chặn mọi thứ phía sau. Máy in mạng thường nhận in raw qua TCP 9100 (JetDirect), IPP qua 631, hoặc LPD qua 515; nếu không cổng nào trả lời, kiểm tra nguồn, cáp/Wi-Fi và IP máy in có bị đổi do DHCP không - IP cố định hoặc đặt trước DHCP tránh được lớp lỗi này. Job đã gửi tới máy in vật lý có thể vẫn in sau khi hủy, vì bộ nhớ của chính máy in nằm ngoài kiểm soát của Windows.",
@"显示什么：Windows 已知的每台打印机，包括默认标记、状态（空闲、打印中、离线、纸张/墨粉错误）、排队作业数、驱动、端口和位置，以及所选打印机的作业队列（文档、所有者、状态、大小、提交时间）和 Print Spooler 服务状态。数据来自 WMI（Win32_Printer / Win32_PrintJob），与 Windows 自身报告的来源相同，仅在首次打开标签或按刷新时加载。

可更改什么，影响他人的操作都会先确认并在事后读回验证：设为默认（按真实默认验证）、打印测试页（作业已发送不证明已打印）、取消所选打印机的全部作业、重启 Spooler（影响本机所有打印机；排队作业可能丢失）、测试网络打印机（ping 并探测其端口主机的 TCP 9100/631/515；USB/WSD/共享队列不暴露主机），以及 Windows 打印机设置和打印管理的快捷方式。更改操作写入审计日志。队列卡住的修复顺序：先取消作业，作业仍在时才重启 spooler。

原理：应用程序打印到队列，而不是直接到硬件。Print Spooler 服务将作业存为 spool 文件，并通过驱动和端口监视器送到打印机，因此一个卡住的作业或挂起的 spooler 会阻塞其后的一切。网络打印机通常在 TCP 9100（JetDirect）接受原始打印、631 接受 IPP、515 接受 LPD；若都无响应，检查电源、网线/Wi-Fi 以及打印机 IP 是否因 DHCP 改变——固定 IP 或 DHCP 保留可避免这类故障。已发送到物理打印机的作业在取消后仍可能打印，因为打印机自身内存不在 Windows 控制之内。")
            });
            Append(map, "microsoft365Tab", new[] {
                S("Microsoft 365 Repair Center (Apps)",
                  "Trung tâm sửa Microsoft 365 (Ứng dụng)",
                  "Microsoft 365 修复中心（应用）",
@"What it shows, read-only: Office Click-to-Run version/products/platform/update channel (or legacy MSI install), Office apps currently running with uptime and memory, Office/Outlook cache sizes, classic Outlook profiles and mail accounts with addresses masked (p***@example.com - full addresses never reach the screen, the exported report or the audit log), OST/PST data file sizes, local signature count, classic/new Teams data and running state, and OneDrive account folders with profile paths redacted. Mail and document content is never read, and stored passwords are never read or shown.

What you can change, with confirmation: back up classic Outlook signatures (ZIP with a SHA-256 manifest of every file) plus a rules .rwz file you exported inside Outlook yourself - this app never automates Outlook or reads mailbox data, and Exchange/Microsoft 365 rules mostly live server-side with the mailbox anyway. Restore signatures keeps the current ones as a timestamped backup folder first, and refuses packages with unsafe paths. Cache reset for Teams and for Excel/Word/Outlook renames cache folders to timestamped .bak backups - nothing is deleted - and is blocked while those apps are running; Restore puts the latest backup back. OST/PST mail files, AutoRecover (unsaved work) and signatures are never cache targets. Check Mail Sign-in shows masked accounts plus the password-prompt checklist (modern sign-in uses OAuth/MFA tokens, so there is usually no reusable mail password on the PC); shortcuts open Credential Manager, Mail Profiles and Office Repair (Quick Repair first).

Theory: Click-to-Run is Microsoft's streaming installer/updater for Office, delivered on update channels (Current, Monthly Enterprise, Semi-Annual) - channel and version explain most 'feature missing' reports. Outlook caches the mailbox in an OST file for offline work; very large OST files are a common slowness cause, but deleting one forces a full re-download, so this tab only reports sizes. Caches exist to avoid re-downloading address books, attachments and document state; renaming instead of deleting makes the reset reversible while forcing a clean rebuild. New Outlook keeps signatures, rules and accounts in the cloud profile, so an empty local result is reported honestly instead of as a successful backup.",
@"Hiển thị gì, chỉ đọc: phiên bản/sản phẩm/nền tảng/kênh cập nhật Office Click-to-Run (hoặc bản cài MSI cũ), ứng dụng Office đang chạy kèm thời gian chạy và bộ nhớ, dung lượng cache Office/Outlook, profile Outlook classic và tài khoản thư với địa chỉ đã che (p***@example.com - địa chỉ đầy đủ không bao giờ tới màn hình, báo cáo xuất hay audit log), dung lượng file OST/PST, số chữ ký cục bộ, dữ liệu Teams classic/new và trạng thái chạy, thư mục tài khoản OneDrive với đường dẫn profile đã ẩn. Không bao giờ đọc nội dung thư/tài liệu, không đọc hay hiện mật khẩu đã lưu.

Đổi được gì, có xác nhận: backup chữ ký Outlook classic (ZIP kèm manifest SHA-256 từng file) cộng file rules .rwz do chính bạn export trong Outlook - app này không tự động hóa Outlook hay đọc dữ liệu hộp thư, và rules Exchange/Microsoft 365 phần lớn vốn nằm phía server theo hộp thư. Khôi phục chữ ký giữ chữ ký hiện tại thành thư mục backup có dấu thời gian trước, và từ chối gói có đường dẫn không an toàn. Reset cache Teams và Excel/Word/Outlook đổi tên thư mục cache thành bản .bak có dấu thời gian - không xóa gì - và bị chặn khi các app đó đang chạy; Khôi phục đưa bản backup gần nhất trở lại. File thư OST/PST, AutoRecover (công việc chưa lưu) và chữ ký không bao giờ là mục tiêu cache. Kiểm tra đăng nhập mail hiện tài khoản đã che kèm checklist vòng lặp hỏi mật khẩu (đăng nhập hiện đại dùng token OAuth/MFA, nên thường không có mật khẩu thư dùng lại trên máy); lối tắt mở Credential Manager, Mail Profiles và Sửa Office (Quick Repair trước).

Lý thuyết: Click-to-Run là trình cài/cập nhật dạng streaming của Microsoft cho Office, phát hành theo kênh cập nhật (Current, Monthly Enterprise, Semi-Annual) - kênh và phiên bản giải thích phần lớn báo cáo 'thiếu tính năng'. Outlook cache hộp thư trong file OST để làm việc ngoại tuyến; OST rất lớn là nguyên nhân chậm thường gặp, nhưng xóa nó buộc tải lại toàn bộ, nên tab này chỉ báo dung lượng. Cache tồn tại để khỏi tải lại sổ địa chỉ, đính kèm và trạng thái tài liệu; đổi tên thay vì xóa khiến reset khôi phục được mà vẫn buộc dựng lại sạch. New Outlook giữ chữ ký, rules và tài khoản trong profile cloud, nên kết quả cục bộ trống được báo trung thực thay vì coi là backup thành công.",
@"显示什么（只读）：Office Click-to-Run 版本/产品/平台/更新频道（或旧 MSI 安装）、正在运行的 Office 应用及运行时长和内存、Office/Outlook 缓存大小、经典 Outlook 配置文件和已掩码的邮件账户（p***@example.com——完整地址永不出现在屏幕、导出报告或审计日志中）、OST/PST 数据文件大小、本地签名数量、经典/新 Teams 数据与运行状态，以及已脱敏路径的 OneDrive 账户文件夹。永不读取邮件或文档内容，永不读取或显示已存密码。

可更改什么（需确认）：备份经典 Outlook 签名（ZIP 附每个文件的 SHA-256 清单）加你自己在 Outlook 内导出的规则 .rwz 文件——本应用永不自动化 Outlook 或读取邮箱数据，且 Exchange/Microsoft 365 规则大多本就位于服务器端随邮箱。恢复签名会先将当前签名保留为带时间戳的备份文件夹，并拒绝含不安全路径的包。Teams 与 Excel/Word/Outlook 的缓存重置将缓存文件夹重命名为带时间戳的 .bak 备份——不删除任何内容——且在这些应用运行时被阻止；恢复可放回最新备份。OST/PST 邮件文件、AutoRecover（未保存工作）和签名永不是缓存目标。检查邮件登录显示掩码账户和密码提示清单（现代登录使用 OAuth/MFA 令牌，电脑上通常没有可复用的邮件密码）；快捷方式打开凭据管理器、邮件配置文件和 Office 修复（先快速修复）。

原理：Click-to-Run 是 Microsoft 为 Office 提供的流式安装/更新程序，按更新频道（Current、Monthly Enterprise、Semi-Annual）发布——频道和版本解释了大多数“缺功能”报告。Outlook 将邮箱缓存在 OST 文件中以便离线工作；过大的 OST 是常见变慢原因，但删除它会强制全部重新下载，因此本标签仅报告大小。缓存用于避免重新下载地址簿、附件和文档状态；重命名而非删除使重置可逆，同时强制干净重建。新 Outlook 将签名、规则和账户保存在云配置文件中，因此本地为空会如实报告，而不是当作备份成功。")
            });
            Append(map, "executionControlTab", new[] {
                S("App Install Control (Security / Execution Control)",
                  "Kiểm soát cài ứng dụng (Kiểm soát thực thi)",
                  "应用安装控制（执行控制）",
@"What it shows, read-only: Windows edition and whether this app runs as administrator, UAC state, and the real machine policy state for each install door - Windows Installer (DisableMSI), Microsoft Store (RemoveWindowsStore), winget/App Installer (EnableAppInstaller), packaged MSIX/AppX for non-admins (BlockNonAdminUserInstall), Windows Update policy and services, and AppLocker collections with their enforcement mode. Windows Update is diagnose-and-open only in this version: this tab never blocks updates, because a forgotten block misses security patches.

What you can change, administrator only, each with confirmation, previous value backed up first (including 'was unset', restored by deleting the value again) and read back to verify: block unmanaged MSI (DisableMSI=1, IT-managed/elevated installs still work), block all MSI (=2, also blocks repair - reopen before maintenance), allow MSI, block/allow Store, block/allow winget, block/allow non-admin MSIX, and Restore Previous Policy, which only accepts the known policy values above from its backup file. Honest limits: Microsoft only enforces the Store policy on Enterprise/Education, so on Pro/Home the value can be set while the Store still opens - use an AppLocker packaged-app deny rule there. MSI policy does not block .exe installers or portable apps. Domain Group Policy can override these local values; a failed read-back says so instead of claiming success.

AppLocker is export-only here: the starter policy XML is AuditOnly (logs, blocks nothing) for IT to review, import on a pilot PC, watch the AppLocker event log for 1-2 weeks, add allow rules for approved apps (publisher rules preferred), and only then enforce - a wrong allowlist locks out legitimate apps, so this app never applies AppLocker itself. Above all: install control only holds for standard user accounts. A local administrator can undo any of this and install anyway, so give daily users standard accounts and keep a separate admin account for approved installs. Theory: these are documented Windows policy values, the same ones Group Policy writes; least privilege (standard accounts plus blocked install doors plus audited allowlisting) is the control, not any single toggle.",
@"Hiển thị gì, chỉ đọc: phiên bản Windows và app có chạy quyền quản trị không, trạng thái UAC, và trạng thái policy toàn máy thật của từng cửa cài đặt - Windows Installer (DisableMSI), Microsoft Store (RemoveWindowsStore), winget/App Installer (EnableAppInstaller), MSIX/AppX đóng gói cho user thường (BlockNonAdminUserInstall), policy và dịch vụ Windows Update, bộ rule AppLocker với chế độ ép. Windows Update ở bản này chỉ chẩn đoán và mở trang: tab này không bao giờ chặn cập nhật, vì chặn rồi quên sẽ lỡ vá bảo mật.

Đổi được gì, chỉ quản trị viên, mỗi việc hỏi xác nhận, sao lưu giá trị cũ trước (kể cả 'chưa đặt', khôi phục bằng cách xóa giá trị lại) và đọc lại kiểm chứng: chặn MSI chưa duyệt (DisableMSI=1, IT cài có quản lý/nâng quyền vẫn được), chặn mọi MSI (=2, cũng chặn sửa chữa - mở lại trước bảo trì), cho phép MSI, chặn/cho phép Store, chặn/cho phép winget, chặn/cho phép MSIX cho user thường, và Khôi phục policy cũ, chỉ nhận các giá trị policy đã biết ở trên từ file backup. Giới hạn trung thực: Microsoft chỉ ép policy Store trên Enterprise/Education, nên trên Pro/Home đặt giá trị rồi Store vẫn mở - ở đó dùng rule AppLocker từ chối app đóng gói. Policy MSI không chặn installer .exe hay app portable. Group Policy domain có thể ghi đè giá trị cục bộ; đọc lại thất bại sẽ báo rõ thay vì nhận thành công.

AppLocker tại đây chỉ xuất file: policy XML khởi đầu là AuditOnly (chỉ ghi log, không chặn) để IT duyệt, import trên máy pilot, theo dõi nhật ký sự kiện AppLocker 1-2 tuần, thêm rule cho phép app được duyệt (ưu tiên rule nhà phát hành), rồi mới Enforce - allowlist sai khóa cả app hợp lệ, nên app này không bao giờ tự áp AppLocker. Trên hết: kiểm soát cài đặt chỉ giữ được với tài khoản thường. Quản trị viên cục bộ có thể gỡ mọi thứ và vẫn cài được, nên cho user hằng ngày tài khoản thường và giữ tài khoản admin riêng cho cài đặt được duyệt. Lý thuyết: đây là các giá trị policy Windows có tài liệu, cùng giá trị Group Policy ghi; đặc quyền tối thiểu (tài khoản thường cộng chặn cửa cài cộng allowlist có audit) mới là kiểm soát, không phải một công tắc đơn lẻ.",
@"显示什么（只读）：Windows 版本及本应用是否以管理员运行、UAC 状态，以及每个安装入口的真实机器策略状态——Windows Installer（DisableMSI）、Microsoft Store（RemoveWindowsStore）、winget/App Installer（EnableAppInstaller）、非管理员打包 MSIX/AppX（BlockNonAdminUserInstall）、Windows Update 策略与服务，以及 AppLocker 规则集及其执行模式。本版本 Windows Update 仅诊断和打开：本标签永不阻止更新，因为忘记的阻止会错过安全补丁。

可更改什么（仅管理员，每项需确认，先备份原值——包括“未设置”，恢复时再次删除该值——并读回验证）：阻止未托管 MSI（DisableMSI=1，IT 托管/提升安装仍可）、阻止全部 MSI（=2，也阻止修复——维护前重新打开）、允许 MSI、阻止/允许 Store、阻止/允许 winget、阻止/允许非管理员 MSIX，以及恢复先前策略（仅接受备份文件中上述已知策略值）。诚实限制：Microsoft 仅在 Enterprise/Education 上执行 Store 策略，因此 Pro/Home 上设了值 Store 仍可打开——那里应使用 AppLocker 打包应用拒绝规则。MSI 策略不阻止 .exe 安装程序或便携应用。域组策略可覆盖这些本地值；读回失败会明确说明而非声称成功。

AppLocker 在此仅导出：起始策略 XML 为 AuditOnly（只记录、不阻止），供 IT 审查、在试点电脑导入、观察 AppLocker 事件日志 1-2 周、为批准应用添加允许规则（优先发布者规则），然后才执行——错误的允许列表会锁住合法应用，因此本应用永不自行应用 AppLocker。最重要的是：安装控制仅对标准用户账户有效。本地管理员可以撤销一切并照样安装，因此日常用户应使用标准账户，并保留单独的管理员账户用于批准的安装。原理：这些是已记录的 Windows 策略值，与组策略写入的相同；最小权限（标准账户加封堵安装入口加经审计的允许列表）才是控制，而非任何单个开关。")
            });
        }

        static void Append(Dictionary<string, AboutSection[]> map,
            string key, AboutSection[] extra)
        {
            AboutSection[] existing;
            if (!map.TryGetValue(key, out existing) || existing == null)
            {
                map[key] = extra;
                return;
            }
            var merged = new List<AboutSection>(existing);
            merged.AddRange(extra);
            map[key] = merged.ToArray();
        }
    }
}
