using System;
using System.Collections.Generic;

namespace Optimizer {
    // Step classification (owner safety flow, 2026-12-19):
    // ReadOnly checks always come first; a Change step may only be
    // worked after the panel's explicit confirmation + verified
    // restore point gate; Evidence steps collect/report proof and
    // change nothing. No playbook step runs a fix by itself.
    internal enum PlaybookStepKind { ReadOnly, Change, Evidence }

    internal sealed class PlaybookStep {
        public PlaybookStepKind Kind { get; set; } = PlaybookStepKind.ReadOnly;
        public string TitleEn { get; set; } = string.Empty;
        public string TitleVn { get; set; } = string.Empty;
        public string DetailEn { get; set; } = string.Empty;
        public string DetailVn { get; set; } = string.Empty;

        // Existing app tab this step links to (MainForm navigation key),
        // or empty for a manual/Windows-Settings step. Playbooks never
        // run a second copy of a tool: they guide and link.
        public string NavigateTo { get; set; } = string.Empty;
        public string NavigateLabel { get; set; } = string.Empty;

        // How this step is undone, in plain language. Empty = read-only
        // step, nothing to undo.
        public string UndoEn { get; set; } = string.Empty;
    }

    internal sealed class Playbook {
        public string Id { get; set; } = string.Empty;
        public string TitleEn { get; set; } = string.Empty;
        public string TitleVn { get; set; } = string.Empty;
        public string SymptomEn { get; set; } = string.Empty;
        public string SymptomVn { get; set; } = string.Empty;
        public List<PlaybookStep> Steps { get; } = new List<PlaybookStep>();
    }

    /// <summary>
    /// Guided remediation playbooks (WAITING_LIST 1.10, R2).
    ///
    /// Catalog only - no remediation logic lives here. Each playbook is
    /// an ordered, classified step list that links to the existing tool
    /// tabs (Cleaner, Network, Startup, Devices &amp; Drivers, Reports,
    /// Alerts &amp; Audit, Restore &amp; Undo) instead of duplicating
    /// their code. The panel enforces the safety flow: read-only
    /// checks first -> explicit confirmation before the first Change
    /// step, with a verified System Restore Point
    /// (TweakUndoHelper.CreateRestorePointVerified) -> one change at a
    /// time -> verify -> evidence/report -> rollback guidance.
    /// Evidence-only playbooks (BSOD, suspected malware triage) never
    /// demand a restore point because they change nothing.
    /// Every start/step/verify/rollback event is written to the
    /// hash-chained audit log (AuditChainHelper) by the panel.
    ///
    /// Rollback honesty: a restore point rolls back system files,
    /// registry and drivers - NOT personal files, and not every change
    /// (e.g. deleted files, secure erase). Steps that change settings
    /// name their specific undo (tweak undo history, CIS per-item
    /// restore, startup re-enable) where one exists.
    /// </summary>
    internal static class PlaybookHelper {
        internal static List<Playbook> Catalog()
        {
            List<Playbook> list = new List<Playbook>();
            // Owner catalog (2026-12-19): the 12 requested helpdesk
            // playbooks first, in request order; the pre-existing
            // Driver / device error playbook is kept last.
            list.Add(NetworkBroken());      // No Internet
            list.Add(PrinterOffline());
            list.Add(OutlookProfile());
            list.Add(TeamsCache());
            list.Add(SlowStartup());        // Slow PC
            list.Add(DiskFull());           // Disk Full
            list.Add(UpdateFailed());       // Windows Update Stuck
            list.Add(WifiCaptivePortal());
            list.Add(DomainTrust());
            list.Add(BsodEvidence());
            list.Add(SuspectedMalware());
            list.Add(NewEmployeeSetup());
            list.Add(VpnRemoteAccess());
            list.Add(HighCpuMemory());
            list.Add(DriverError());
            return list;
        }

        static PlaybookStep Step(string titleEn, string titleVn, string detailEn,
            string detailVn, string navigateTo, string navigateLabel, string undoEn)
        {
            return new PlaybookStep
            {
                // A step that names an undo changes something; a step
                // without one is read-only guidance/checks.
                Kind = string.IsNullOrEmpty(undoEn)
                    ? PlaybookStepKind.ReadOnly : PlaybookStepKind.Change,
                TitleEn = titleEn,
                TitleVn = titleVn,
                DetailEn = detailEn,
                DetailVn = detailVn,
                NavigateTo = navigateTo ?? string.Empty,
                NavigateLabel = navigateLabel ?? string.Empty,
                UndoEn = undoEn ?? string.Empty
            };
        }

        // Every playbook ends with evidence: attach proof to the
        // ticket instead of closing on memory. Read-only link to
        // Reports, Alerts & Audit > Reports & Dispatch.
        static PlaybookStep EvidenceStep(string detailEn, string detailVn)
        {
            PlaybookStep step = Step("Collect evidence / report", "Thu thập bằng chứng / báo cáo",
                detailEn, detailVn,
                "reports", "Open Reports & Dispatch", string.Empty);
            step.Kind = PlaybookStepKind.Evidence;
            return step;
        }

        static Playbook DiskFull()
        {
            Playbook p = new Playbook
            {
                Id = "disk-full",
                TitleEn = "Disk Full",
                TitleVn = "Ổ đĩa đầy / sắp hết dung lượng",
                SymptomEn = "Drive nearly full, updates failing, apps complaining about space.",
                SymptomVn = "Ổ đĩa gần đầy, cập nhật lỗi, ứng dụng báo thiếu dung lượng."
            };
            p.Steps.Add(Step("Measure first", "Đo trước khi xóa",
                "Open Overview and note free space per drive. Do not delete anything yet.",
                "Mở Tổng quan, ghi lại dung lượng trống từng ổ. Chưa xóa gì vội.",
                "overview", "Open Overview", string.Empty));
            p.Steps.Add(Step("Clean safe junk", "Dọn rác an toàn",
                "Cleaner tab: Temp, Recycle Bin, browser caches. Review the selected count before cleaning.",
                "Tab Cleaner: Temp, Thùng rác, cache trình duyệt. Kiểm tra số mục đã chọn trước khi dọn.",
                "cleaner", "Open Cleaner",
                "Cleaned temp/cache files cannot be restored - that is why only safe categories are listed."));
            p.Steps.Add(Step("Find big personal files", "Tìm tệp cá nhân lớn",
                "Check Downloads, Videos and Desktop for large installers/ISOs. Move (do not delete) to another drive or external disk.",
                "Kiểm tra Downloads, Videos, Desktop. Di chuyển (không xóa) tệp lớn sang ổ khác.",
                string.Empty, string.Empty,
                "Moved files can be moved back; nothing was deleted."));
            p.Steps.Add(Step("Review old software", "Rà soát phần mềm cũ",
                "Software & License > Unused candidates lists apps installed >180 days ago. Uninstall only apps you recognize and no longer need, via Windows Settings.",
                "Software & License > Unused candidates liệt kê ứng dụng cài >180 ngày. Chỉ gỡ ứng dụng bạn nhận ra và không cần nữa.",
                "software", "Open Software & License",
                "Reinstall from the vendor if needed; keep license/account details first."));
            p.Steps.Add(Step("Verify", "Kiểm chứng",
                "Re-check free space in Overview. Aim for at least 10-15% free on the system drive, then retry the failed update/app.",
                "Kiểm tra lại dung lượng trống. Mục tiêu trống ít nhất 10-15% ổ hệ thống.",
                "overview", "Open Overview", string.Empty));
            p.Steps.Add(EvidenceStep("Export the HTML report (free space before/after is in the health section) and attach it to the ticket.", "Xuất báo cáo HTML và đính kèm vào ticket."));
            return p;
        }

        static Playbook NetworkBroken()
        {
            Playbook p = new Playbook
            {
                Id = "network-broken",
                TitleEn = "No Internet",
                TitleVn = "Mất internet",
                SymptomEn = "No internet, DNS errors, or one app cannot connect.",
                SymptomVn = "Mất internet, lỗi DNS, hoặc một ứng dụng không kết nối được."
            };
            p.Steps.Add(Step("Check the basics", "Kiểm tra cơ bản",
                "Wi-Fi/cable connected? Try another device on the same network. Note whether only this PC is affected.",
                "Wi-Fi/cáp đã kết nối? Thử thiết bị khác cùng mạng. Ghi nhận chỉ máy này bị hay cả mạng.",
                string.Empty, string.Empty, string.Empty));
            p.Steps.Add(Step("Run network diagnostics", "Chạy chẩn đoán mạng",
                "Network > Monitor: adapter state, gateway/DNS reachability, latency. Screenshot or note the failing hop.",
                "Mạng > Giám sát: trạng thái adapter, gateway/DNS, độ trễ. Ghi lại điểm lỗi.",
                "network", "Open Network > Monitor", string.Empty));
            p.Steps.Add(Step("Flush DNS, then renew DHCP", "Xóa cache DNS, rồi xin lại IP",
                "Network > Toolbox > Tools > Quick Fix: Flush DNS first (safe), test, then DHCP renew if needed. One change at a time.",
                "Mạng > Hộp công cụ > Công cụ > Quick Fix: Flush DNS trước (an toàn), kiểm tra, rồi mới DHCP renew nếu cần.",
                "networkToolbox", "Open Network > Toolbox",
                "DNS cache rebuilds itself; DHCP renew can be repeated. No settings are permanently changed."));
            p.Steps.Add(Step("Reset Winsock/TCP-IP (last resort)", "Reset Winsock/TCP-IP (cuối cùng)",
                "Only if the above fail: Winsock/TCP-IP reset from Network > Toolbox > Tools > Quick Fix, then RESTART. VPN/filter drivers may need reinstall.",
                "Chỉ khi các bước trên thất bại: reset Winsock/TCP-IP trong Mạng > Hộp công cụ > Công cụ > Quick Fix rồi KHỞI ĐỘNG LẠI. VPN có thể cần cài lại.",
                "networkToolbox", "Open Network > Toolbox",
                "Use the restore point created at playbook start, or reinstall the VPN/filter driver."));
            p.Steps.Add(Step("Verify", "Kiểm chứng",
                "Browse two sites, run the latency/DNS check again in Network > Monitor, and confirm the originally failing app connects.",
                "Mở hai trang web, chạy lại kiểm tra DNS/độ trễ trong Mạng > Giám sát, xác nhận ứng dụng ban đầu kết nối được.",
                "network", "Open Network > Monitor", string.Empty));
            p.Steps.Add(EvidenceStep("Export the HTML report and note gateway/DNS results, so escalation does not repeat the same checks.", "Xuất báo cáo HTML, ghi kết quả gateway/DNS để chuyển cấp không phải kiểm tra lại."));
            return p;
        }

        static Playbook SlowStartup()
        {
            Playbook p = new Playbook
            {
                Id = "slow-startup",
                TitleEn = "Slow PC",
                TitleVn = "Máy chậm",
                SymptomEn = "PC is slow to start, sign in, or respond during work.",
                SymptomVn = "Máy mất vài phút sau đăng nhập mới dùng được."
            };
            p.Steps.Add(Step("Measure and list startup items", "Đo và liệt kê mục khởi động",
                "Apps & Startup > Startup Apps: list every Run-key/folder item. Note unknown names - compare with Alerts baseline if enabled.",
                "Tab Startup: liệt kê mọi mục khởi động. Ghi lại tên lạ, đối chiếu baseline cảnh báo nếu đã bật.",
                "startup", "Open Startup", string.Empty));
            p.Steps.Add(Step("Disable, do not delete", "Tắt, đừng xóa",
                "Disable one or two heavy non-essential items at a time (chat updaters, launchers). Keep security/AV enabled.",
                "Tắt từng một-hai mục nặng không thiết yếu. Giữ nguyên bảo mật/antivirus.",
                "startup", "Open Startup",
                "Re-enable the same item in Apps & Startup > Startup Apps - disable is fully reversible."));
            p.Steps.Add(Step("Check disk and health", "Kiểm tra đĩa và sức khỏe máy",
                "Overview health score + Hardware > Diagnostics quick test. A failing/slow disk mimics slow startup.",
                "Điểm sức khỏe Tổng quan + kiểm tra nhanh ở Phần cứng > Chẩn đoán. Đĩa hỏng/chậm cũng gây khởi động chậm.",
                "diagnostics", "Open Hardware > Diagnostics", string.Empty));
            p.Steps.Add(Step("Verify with a restart", "Kiểm chứng bằng khởi động lại",
                "Restart once and time sign-in to usable desktop. If worse, re-enable the last disabled item.",
                "Khởi động lại một lần và đo thời gian. Nếu tệ hơn, bật lại mục vừa tắt.",
                string.Empty, string.Empty,
                "Re-enable items or use Restore & Undo / the playbook restore point."));
            p.Steps.Add(EvidenceStep("Export the HTML report (health score, startup-related findings) and attach timings to the ticket.", "Xuất báo cáo HTML và đính kèm thời gian đo vào ticket."));
            return p;
        }

        static Playbook UpdateFailed()
        {
            Playbook p = new Playbook
            {
                Id = "update-failed",
                TitleEn = "Windows Update Stuck",
                TitleVn = "Windows Update bị kẹt",
                SymptomEn = "Update install error, stuck pending restart, repeated failure.",
                SymptomVn = "Lỗi cài cập nhật, kẹt chờ khởi động lại, thất bại lặp lại."
            };
            p.Steps.Add(Step("Read the exact error", "Đọc đúng mã lỗi",
                "Settings > Windows Update > Update history: note KB number + error code. Reports, Alerts & Audit > Alerts & Audit shows recent Event 20 failures if enabled.",
                "Cài đặt > Windows Update > Lịch sử: ghi số KB + mã lỗi. Tab cảnh báo hiển thị lỗi Event 20 gần đây.",
                "alerts", "Open Alerts & Audit subtab", string.Empty));
            p.Steps.Add(Step("Free space and restart once", "Giải phóng dung lượng, khởi động lại",
                "Ensure 10-15% free on C: (Disk full playbook), then a full Restart (not shutdown) to clear pending servicing.",
                "Đảm bảo C: trống 10-15%, rồi Restart đầy đủ để xóa trạng thái chờ.",
                "overview", "Open Overview", string.Empty));
            p.Steps.Add(Step("Run Windows Update troubleshooter", "Chạy trình khắc phục Windows Update",
                "Settings > System > Troubleshoot > Other troubleshooters > Windows Update. Let it finish, note what it fixed.",
                "Cài đặt > Hệ thống > Khắc phục sự cố > Windows Update. Ghi lại kết quả.",
                string.Empty, string.Empty,
                "Troubleshooter changes are covered by the playbook restore point."));
            p.Steps.Add(Step("System file check (guided)", "Kiểm tra tệp hệ thống",
                "Devices & Drivers > Admin Tools launches sfc/DISM guidance. Run only if the error code points to component-store corruption; it can take a while.",
                "Devices & Drivers > Admin Tools mở hướng dẫn sfc/DISM. Chỉ chạy khi mã lỗi gợi ý hỏng component store.",
                "drivers", "Open Devices & Drivers",
                "sfc/DISM repair system files; the restore point is the rollback if servicing gets worse."));
            p.Steps.Add(Step("Retry and verify", "Thử lại và kiểm chứng",
                "Check for updates again, install, restart if asked, then confirm Update history shows Success and no new Event 20 alert.",
                "Kiểm tra cập nhật lại, cài, khởi động lại nếu yêu cầu, xác nhận lịch sử báo thành công.",
                "alerts", "Open Alerts & Audit subtab", string.Empty));
            p.Steps.Add(EvidenceStep("Export the HTML report with the KB number and error code in the ticket, success or failure.", "Xuất báo cáo HTML kèm số KB và mã lỗi trong ticket."));
            return p;
        }

        static Playbook DriverError()
        {
            Playbook p = new Playbook
            {
                Id = "driver-error",
                TitleEn = "Driver / device error",
                TitleVn = "Lỗi driver / thiết bị",
                SymptomEn = "Yellow warning in Device Manager, device stopped working after update.",
                SymptomVn = "Cảnh báo vàng trong Device Manager, thiết bị ngừng hoạt động sau cập nhật."
            };
            p.Steps.Add(Step("Identify the device", "Xác định thiết bị",
                "Devices & Drivers > Device Health: note device name, status and error code. Do not uninstall yet.",
                "Devices & Drivers > Device Health: ghi tên thiết bị, trạng thái, mã lỗi. Chưa gỡ vội.",
                "drivers", "Open Devices & Drivers", string.Empty));
            p.Steps.Add(Step("Back up current drivers", "Sao lưu driver hiện tại",
                "Driver Backup in the same tab (pnputil export) before changing anything, so a bad new driver can be rolled back.",
                "Sao lưu driver (pnputil export) trước khi thay đổi để có đường quay lại.",
                "drivers", "Open Devices & Drivers",
                "The backup itself is the rollback source; keep the folder until verified."));
            p.Steps.Add(Step("Install official driver only", "Chỉ cài driver chính thức",
                "Use the vendor links in the tab (audio/Wi-Fi/LAN/GPU) or Windows Update optional drivers. Never random driver-booster sites.",
                "Dùng liên kết hãng trong tab hoặc driver tùy chọn của Windows Update. Không dùng trang driver-booster lạ.",
                "drivers", "Open Devices & Drivers",
                "Device Manager > device > Driver > Roll Back Driver, or restore the pnputil backup."));
            p.Steps.Add(Step("Verify device health", "Kiểm chứng thiết bị",
                "Refresh Device Health: status OK, then functionally test (sound, Wi-Fi, display) before closing the playbook.",
                "Làm mới Device Health: trạng thái OK, rồi kiểm tra thực tế (âm thanh, Wi-Fi, hiển thị).",
                "drivers", "Open Devices & Drivers",
                "If still broken: roll back driver or use the playbook restore point."));
            p.Steps.Add(EvidenceStep("Export the HTML report (device status section) and attach the driver version used.", "Xuất báo cáo HTML và đính kèm phiên bản driver đã dùng."));
            return p;
        }
        static Playbook PrinterOffline()
        {
            Playbook p = new Playbook
            {
                Id = "printer-offline",
                TitleEn = "Printer Offline",
                TitleVn = "Máy in ngoại tuyến",
                SymptomEn = "Printer shows Offline / not responding, jobs stuck in queue.",
                SymptomVn = "Máy in báo Offline / không phản hồi, lệnh in kẹt trong hàng đợi."
            };
            p.Steps.Add(Step("Check printer and queue (read-only)", "Kiểm tra máy in và hàng đợi (chỉ đọc)",
                "Power, paper, error lights, cable/Wi-Fi. In Windows Settings > Bluetooth & devices > Printers, note the exact status and how many jobs are queued. Do not cancel anything yet.",
                "Nguồn, giấy, đèn lỗi, cáp/Wi-Fi. Trong Cài đặt > Máy in, ghi trạng thái và số lệnh đang chờ. Chưa hủy gì vội.",
                "drivers", "Open Devices & Drivers", string.Empty));
            p.Steps.Add(Step("Check reachability (read-only)", "Kiểm tra kết nối (chỉ đọc)",
                "Network printer: note its IP from the printer panel and ping it in Network > Toolbox. USB printer: try another cable/port. Note whether other PCs can print.",
                "Máy in mạng: ghi IP và ping trong Mạng > Hộp công cụ. Máy in USB: thử cáp/cổng khác. Ghi nhận máy khác có in được không.",
                "networkToolbox", "Open Network > Toolbox", string.Empty));
            p.Steps.Add(Step("Clear only the stuck job (confirm)", "Chỉ xóa lệnh in bị kẹt (xác nhận)",
                "After confirming with the user, cancel ONLY the stuck/error job in the queue, then send a Windows test page. Other queued jobs stay.",
                "Sau khi người dùng xác nhận, chỉ hủy lệnh in bị kẹt/lỗi, rồi in trang kiểm tra. Giữ các lệnh khác.",
                string.Empty, string.Empty,
                "A cancelled print job cannot be restored; the document must be printed again - that is why only the stuck job is cancelled."));
            p.Steps.Add(Step("Restart Print Spooler (confirm, last resort)", "Khởi động lại Print Spooler (xác nhận, cuối cùng)",
                "Only if the queue is wedged: Services > Print Spooler > Restart, after warning the user. This can drop queued jobs on this PC.",
                "Chỉ khi hàng đợi kẹt cứng: Services > Print Spooler > Restart, sau khi cảnh báo người dùng. Có thể mất các lệnh đang chờ trên máy này.",
                string.Empty, string.Empty,
                "The spooler restarts itself; dropped jobs must be reprinted. No printer settings are changed."));
            p.Steps.Add(Step("Verify", "Kiểm chứng",
                "Print a test page, then the user's real document. Confirm status is Ready and the queue drains.",
                "In trang kiểm tra, rồi tài liệu thật của người dùng. Xác nhận trạng thái Ready và hàng đợi trống dần.",
                "drivers", "Open Devices & Drivers", string.Empty));
            p.Steps.Add(EvidenceStep("Note printer model, IP/USB, error status and what fixed it in the ticket; export the HTML report if escalating to the printer vendor.",
                "Ghi model máy in, IP/USB, trạng thái lỗi và cách khắc phục vào ticket; xuất báo cáo HTML nếu chuyển hãng."));
            return p;
        }

        static Playbook OutlookProfile()
        {
            Playbook p = new Playbook
            {
                Id = "outlook-profile",
                TitleEn = "Outlook Profile",
                TitleVn = "Hồ sơ Outlook",
                SymptomEn = "Outlook will not open, keeps asking for password, or mail stopped syncing.",
                SymptomVn = "Outlook không mở, hỏi mật khẩu liên tục, hoặc thư ngừng đồng bộ."
            };
            p.Steps.Add(Step("Check account outside Outlook (read-only)", "Kiểm tra tài khoản ngoài Outlook (chỉ đọc)",
                "Sign in to webmail (Outlook on the web) with the user. If webmail fails too, it is an account/password/MFA issue, not a profile issue - stop and fix the account first.",
                "Đăng nhập webmail cùng người dùng. Nếu webmail cũng lỗi thì là tài khoản/mật khẩu/MFA, không phải hồ sơ - xử lý tài khoản trước.",
                string.Empty, string.Empty, string.Empty));
            p.Steps.Add(Step("Record current profile (read-only)", "Ghi lại hồ sơ hiện tại (chỉ đọc)",
                "Note Outlook version, account address, data file locations (File > Account Settings > Data Files) and any .pst the user relies on. Never delete the old profile or its .ost/.pst in this playbook.",
                "Ghi phiên bản Outlook, địa chỉ tài khoản, vị trí tệp dữ liệu và .pst người dùng cần. Không xóa hồ sơ cũ hay .ost/.pst trong playbook này.",
                string.Empty, string.Empty, string.Empty));
            p.Steps.Add(Step("Create a NEW profile (confirm)", "Tạo hồ sơ MỚI (xác nhận)",
                "Control Panel > Mail > Show Profiles > Add: create a new profile beside the old one and add the account (user enters password/MFA themselves). Keep the old profile untouched as fallback.",
                "Control Panel > Mail > Show Profiles > Add: tạo hồ sơ mới bên cạnh hồ sơ cũ, thêm tài khoản (người dùng tự nhập mật khẩu/MFA). Giữ nguyên hồ sơ cũ để dự phòng.",
                string.Empty, string.Empty,
                "Switch back to the old profile in Mail > Show Profiles; nothing was deleted."));
            p.Steps.Add(Step("Verify send/receive", "Kiểm chứng gửi/nhận",
                "Open Outlook with the new profile, let it sync, send a test mail to yourself and confirm receipt, check calendar/contacts appear.",
                "Mở Outlook bằng hồ sơ mới, để đồng bộ, gửi thư kiểm tra và xác nhận nhận được, kiểm tra lịch/danh bạ.",
                string.Empty, string.Empty, string.Empty));
            p.Steps.Add(EvidenceStep("Record profile names (old kept), account type and sync result in the ticket; export the HTML report if escalating to the mail admin.",
                "Ghi tên hồ sơ (hồ sơ cũ vẫn giữ), loại tài khoản và kết quả đồng bộ vào ticket."));
            return p;
        }

        static Playbook TeamsCache()
        {
            Playbook p = new Playbook
            {
                Id = "teams-cache",
                TitleEn = "Teams Cache",
                TitleVn = "Bộ nhớ đệm Teams",
                SymptomEn = "Teams blank/looping sign-in, stale presence, meetings failing to join.",
                SymptomVn = "Teams trắng màn hình/lặp đăng nhập, trạng thái cũ, không vào được cuộc họp."
            };
            p.Steps.Add(Step("Check service and web Teams (read-only)", "Kiểm tra dịch vụ và Teams web (chỉ đọc)",
                "Open Teams on the web with the user. If web fails too, suspect account/service, not cache. Note the exact error and Teams version.",
                "Mở Teams trên web cùng người dùng. Nếu web cũng lỗi thì nghi tài khoản/dịch vụ, không phải cache. Ghi mã lỗi và phiên bản Teams.",
                "network", "Open Network > Monitor", string.Empty));
            p.Steps.Add(Step("Quit Teams fully (confirm)", "Thoát hẳn Teams (xác nhận)",
                "After confirming no meeting/call is active, right-click the Teams tray icon > Quit. Closing the window alone leaves it running.",
                "Sau khi xác nhận không có cuộc họp/cuộc gọi, chuột phải biểu tượng Teams ở khay > Quit. Đóng cửa sổ thôi chưa thoát hẳn.",
                string.Empty, string.Empty,
                "Reopen Teams from the Start menu; quitting changes no settings."));
            p.Steps.Add(Step("Rename cache folder, do not delete (confirm)", "Đổi tên thư mục cache, không xóa (xác nhận)",
                "Rename (not delete) the Teams cache folder so Teams rebuilds it: classic Teams %appdata%\\Microsoft\\Teams, new Teams %localappdata%\\Packages\\MSTeams_8wekyb3d8bbwe\\LocalCache. Only rename a folder that exists; if neither exists, stop - cache is not the cause. Unsent drafts in the old cache stay in the renamed folder.",
                "Đổi tên (không xóa) thư mục cache để Teams tạo lại: Teams cổ điển %appdata%\\Microsoft\\Teams, Teams mới %localappdata%\\Packages\\MSTeams_8wekyb3d8bbwe\\LocalCache. Chỉ đổi tên thư mục có tồn tại; nếu không có thì dừng - cache không phải nguyên nhân.",
                string.Empty, string.Empty,
                "Quit Teams, delete the newly created cache folder and rename the old folder back."));
            p.Steps.Add(Step("Sign in and verify", "Đăng nhập và kiểm chứng",
                "Start Teams, user signs in (password/MFA themselves), confirm chats/presence load and join a test meeting.",
                "Mở Teams, người dùng tự đăng nhập, xác nhận trò chuyện/trạng thái tải được và vào thử cuộc họp.",
                string.Empty, string.Empty, string.Empty));
            p.Steps.Add(EvidenceStep("Record Teams version (classic/new), which cache folder was renamed, and the result in the ticket.",
                "Ghi phiên bản Teams, thư mục cache đã đổi tên và kết quả vào ticket."));
            return p;
        }

        static Playbook WifiCaptivePortal()
        {
            Playbook p = new Playbook
            {
                Id = "wifi-captive-portal",
                TitleEn = "Wi-Fi Captive Portal",
                TitleVn = "Cổng đăng nhập Wi-Fi",
                SymptomEn = "Connected to Wi-Fi but no internet; hotel/guest portal page never appears.",
                SymptomVn = "Đã kết nối Wi-Fi nhưng không có internet; trang cổng khách không hiện."
            };
            p.Steps.Add(Step("Verify the network (read-only)", "Xác minh mạng (chỉ đọc)",
                "Confirm the exact SSID with the venue/owner - never enter credentials into a portal for an unknown SSID. Note IP/gateway in Network > Monitor: a 169.254.x.x address means DHCP failed, not a portal.",
                "Xác nhận đúng SSID với địa điểm/chủ mạng - không nhập thông tin vào cổng của SSID lạ. Ghi IP/gateway trong Mạng > Giám sát: 169.254.x.x nghĩa là DHCP lỗi.",
                "network", "Open Network > Monitor", string.Empty));
            p.Steps.Add(Step("Trigger the portal (read-only)", "Kích hoạt trang cổng (chỉ đọc)",
                "Open a plain http site (not https) or the gateway address in the browser; most portals intercept that request. Complete the venue sign-in/accept page with the user present.",
                "Mở một trang http thường (không phải https) hoặc địa chỉ gateway; cổng thường chặn yêu cầu đó. Hoàn thành trang đăng nhập/chấp nhận cùng người dùng.",
                string.Empty, string.Empty, string.Empty));
            p.Steps.Add(Step("Forget and rejoin (confirm)", "Quên mạng và kết nối lại (xác nhận)",
                "Only if the portal still does not appear: Settings > Wi-Fi > Forget this network, then rejoin and complete the portal. The user re-enters any Wi-Fi password themselves.",
                "Chỉ khi cổng vẫn không hiện: Cài đặt > Wi-Fi > Quên mạng này, rồi kết nối lại và hoàn thành cổng. Người dùng tự nhập lại mật khẩu Wi-Fi.",
                string.Empty, string.Empty,
                "Rejoin the same SSID; forgetting removes only this PC's saved profile for that network."));
            p.Steps.Add(Step("Verify", "Kiểm chứng",
                "Browse two https sites and confirm the originally failing app (VPN/mail) connects. Note portal time limit if the venue sets one.",
                "Mở hai trang https và xác nhận ứng dụng ban đầu (VPN/thư) kết nối được. Ghi thời hạn cổng nếu có.",
                "network", "Open Network > Monitor", string.Empty));
            p.Steps.Add(EvidenceStep("Record SSID, gateway, portal result and expiry in the ticket - never record portal/Wi-Fi passwords.",
                "Ghi SSID, gateway, kết quả cổng và thời hạn vào ticket - không ghi mật khẩu."));
            return p;
        }

        static Playbook DomainTrust()
        {
            Playbook p = new Playbook
            {
                Id = "domain-trust",
                TitleEn = "Domain Trust",
                TitleVn = "Tin cậy miền (Domain Trust)",
                SymptomEn = "\"Trust relationship between this workstation and the primary domain failed\" at sign-in.",
                SymptomVn = "\"Trust relationship... failed\" khi đăng nhập."
            };
            p.Steps.Add(Step("Check basics first (read-only)", "Kiểm tra cơ bản trước (chỉ đọc)",
                "Cable/VPN to the office network up? PC clock within 5 minutes of domain time? Note domain name and whether a local admin account is available. Do NOT disjoin/rejoin the domain as a first step.",
                "Cáp/VPN tới mạng văn phòng đã thông? Đồng hồ máy lệch dưới 5 phút so với miền? Ghi tên miền và có tài khoản admin cục bộ không. KHÔNG rời/gia nhập lại miền ngay từ đầu.",
                "network", "Open Network > Monitor", string.Empty));
            p.Steps.Add(Step("Read trust state (read-only)", "Đọc trạng thái tin cậy (chỉ đọc)",
                "In an elevated PowerShell (manual step, nothing is run for you): Test-ComputerSecureChannel -Verbose and dsregcmd /status. Record the exact result; False confirms the broken secure channel.",
                "Trong PowerShell quản trị (bước thủ công): Test-ComputerSecureChannel -Verbose và dsregcmd /status. Ghi kết quả chính xác; False xác nhận kênh bảo mật hỏng.",
                string.Empty, string.Empty, string.Empty));
            p.Steps.Add(Step("Repair secure channel (confirm, admin)", "Sửa kênh bảo mật (xác nhận, quản trị)",
                "With domain-admin approval and credentials entered by the admin only: Reset-ComputerMachinePassword -Server <DC> -Credential <domain admin>. This resets the machine account password without disjoining; user profiles/settings stay.",
                "Với phê duyệt và thông tin của quản trị miền (chỉ quản trị nhập): Reset-ComputerMachinePassword -Server <DC> -Credential <domain admin>. Cách này đặt lại mật khẩu tài khoản máy mà không rời miền.",
                string.Empty, string.Empty,
                "If repair fails, escalate to the domain admin before any disjoin/rejoin - rejoin can orphan profiles and certificates."));
            p.Steps.Add(Step("Restart and verify sign-in", "Khởi động lại và kiểm chứng đăng nhập",
                "Restart, sign in with a domain account (not cached), confirm Group Policy applies (gpupdate /force result) and mapped resources work.",
                "Khởi động lại, đăng nhập bằng tài khoản miền (không dùng cache), xác nhận Group Policy áp dụng và tài nguyên mạng hoạt động.",
                string.Empty, string.Empty, string.Empty));
            p.Steps.Add(EvidenceStep("Attach Test-ComputerSecureChannel before/after output (no credentials) and the HTML report to the ticket.",
                "Đính kèm kết quả Test-ComputerSecureChannel trước/sau (không kèm thông tin đăng nhập) và báo cáo HTML vào ticket."));
            return p;
        }

        static Playbook BsodEvidence()
        {
            Playbook p = new Playbook
            {
                Id = "bsod-evidence",
                TitleEn = "BSOD Evidence",
                TitleVn = "Bằng chứng màn hình xanh (BSOD)",
                SymptomEn = "Blue screen crash, possibly repeating. Evidence first - no fix is attempted here.",
                SymptomVn = "Màn hình xanh, có thể lặp lại. Thu thập bằng chứng trước - không sửa ở đây."
            };
            p.Steps.Add(Step("Record the stop code (read-only)", "Ghi mã dừng (chỉ đọc)",
                "Note date/time, stop code (e.g. DRIVER_IRQL_NOT_LESS_OR_EQUAL), any file named on screen, and what the user was doing. Photograph the screen if it recurs.",
                "Ghi ngày/giờ, mã dừng, tệp được nêu trên màn hình và người dùng đang làm gì. Chụp màn hình nếu tái diễn.",
                string.Empty, string.Empty, string.Empty));
            p.Steps.Add(Step("Check crash history (read-only)", "Kiểm tra lịch sử sự cố (chỉ đọc)",
                "History & Recovery > System & Scan History and Alerts & Audit: how many crashes, same code or varying? Varying codes point more to RAM/disk; one repeating driver file points to that driver.",
                "Lịch sử & Khôi phục và Cảnh báo & Kiểm toán: bao nhiêu lần sập, cùng mã hay khác nhau? Mã khác nhau nghi RAM/đĩa; một tệp driver lặp lại nghi driver đó.",
                "alerts", "Open Alerts & Audit subtab", string.Empty));
            p.Steps.Add(Step("Preserve minidumps (read-only)", "Bảo toàn minidump (chỉ đọc)",
                "Copy (do not move/delete) C:\\Windows\\Minidump\\*.dmp and C:\\Windows\\MEMORY.DMP if present to the ticket folder. Note file dates matching the crash times.",
                "Sao chép (không di chuyển/xóa) C:\\Windows\\Minidump\\*.dmp và MEMORY.DMP nếu có vào thư mục ticket. Ghi ngày tệp khớp giờ sập.",
                string.Empty, string.Empty, string.Empty));
            p.Steps.Add(Step("Note recent changes (read-only)", "Ghi thay đổi gần đây (chỉ đọc)",
                "Recent driver/Windows updates, new hardware/RAM, overclock/undervolt tools. Software & License and Devices & Drivers show install/driver dates.",
                "Cập nhật driver/Windows gần đây, phần cứng/RAM mới, công cụ ép xung. Phần mềm & Bản quyền và Thiết bị & Driver hiển thị ngày cài/driver.",
                "drivers", "Open Devices & Drivers", string.Empty));
            p.Steps.Add(EvidenceStep("Export the HTML report and attach minidump copies + stop codes. Escalate with evidence; driver rollback/RAM tests are a separate confirmed change, not part of evidence collection.",
                "Xuất báo cáo HTML, đính kèm minidump và mã dừng. Chuyển cấp kèm bằng chứng; hoàn tác driver/kiểm tra RAM là thay đổi riêng có xác nhận."));
            return p;
        }

        static Playbook SuspectedMalware()
        {
            Playbook p = new Playbook
            {
                Id = "suspected-malware",
                TitleEn = "Suspected Malware",
                TitleVn = "Nghi nhiễm mã độc",
                SymptomEn = "Suspicious popups, unknown processes, Defender alert, or user clicked a phishing attachment.",
                SymptomVn = "Cửa sổ lạ, tiến trình không rõ, cảnh báo Defender, hoặc người dùng đã mở tệp đính kèm lừa đảo."
            };
            p.Steps.Add(Step("Record symptoms, touch nothing (read-only)", "Ghi triệu chứng, không động vào (chỉ đọc)",
                "Note time, what was clicked/opened, exact alert text and file names. Do not delete files, empty quarantine, or run cleaners - evidence and detection names matter.",
                "Ghi thời gian, đã bấm/mở gì, nội dung cảnh báo và tên tệp. Không xóa tệp, không dọn cách ly, không chạy trình dọn - bằng chứng và tên phát hiện rất quan trọng.",
                "alerts", "Open Alerts & Audit subtab", string.Empty));
            p.Steps.Add(Step("Isolate from network (confirm)", "Cách ly khỏi mạng (xác nhận)",
                "After confirming with the user/security contact: disconnect Wi-Fi/cable or enable airplane mode to stop spread/exfiltration. Keep the PC powered on unless security says otherwise.",
                "Sau khi xác nhận với người dùng/đầu mối bảo mật: ngắt Wi-Fi/cáp hoặc bật chế độ máy bay để chặn lây lan. Giữ máy bật trừ khi bảo mật yêu cầu khác.",
                string.Empty, string.Empty,
                "Reconnect only after security clears the machine; isolation itself changes no files."));
            p.Steps.Add(Step("Scan with Defender and YARA (read-only scan)", "Quét bằng Defender và YARA (quét chỉ đọc)",
                "Windows Security > Virus & threat protection > Full scan (Offline scan if instructed). Then YARA Scanner on Downloads/Temp/Startup targets. A scan reports; it does not auto-delete - quarantine only on security instruction.",
                "Windows Security > Quét toàn bộ (quét Offline nếu được chỉ định). Sau đó quét YARA ở Downloads/Temp/Startup. Quét chỉ báo cáo; chỉ cách ly theo chỉ định bảo mật.",
                "yara", "Open YARA Scanner", string.Empty));
            p.Steps.Add(Step("Check persistence points (read-only)", "Kiểm tra điểm duy trì (chỉ đọc)",
                "Apps & Startup > Startup Apps and Alerts & Audit baseline: unknown new entries since the incident time? Record names/paths, do not disable yet unless security instructs.",
                "Ứng dụng & Khởi động và baseline Cảnh báo & Kiểm toán: mục lạ mới từ thời điểm sự cố? Ghi tên/đường dẫn, chưa tắt trừ khi bảo mật chỉ định.",
                "startup", "Open Startup", string.Empty));
            p.Steps.Add(EvidenceStep("Export the HTML report (YARA section attaches findings), attach Defender detection names and timeline, and escalate to security before any cleanup/reimage decision.",
                "Xuất báo cáo HTML, đính kèm tên phát hiện Defender và dòng thời gian, chuyển bảo mật trước mọi quyết định dọn/cài lại."));
            return p;
        }

        static Playbook NewEmployeeSetup()
        {
            Playbook p = new Playbook
            {
                Id = "new-employee-setup",
                TitleEn = "New Employee Setup",
                TitleVn = "Thiết lập nhân viên mới",
                SymptomEn = "Prepare a PC for a new starter: account, updates, apps, security baseline, handover proof.",
                SymptomVn = "Chuẩn bị máy cho nhân viên mới: tài khoản, cập nhật, ứng dụng, chuẩn bảo mật, bằng chứng bàn giao."
            };
            p.Steps.Add(Step("Confirm identity and asset (read-only)", "Xác nhận danh tính và tài sản (chỉ đọc)",
                "Starter name, department, manager, asset tag/serial from Overview/Hardware. Confirm account and MFA enrollment are ready before touching the PC.",
                "Tên nhân viên, phòng ban, quản lý, mã tài sản/serial từ Tổng quan/Phần cứng. Xác nhận tài khoản và MFA đã sẵn sàng trước khi động vào máy.",
                "hardware", "Open Hardware", string.Empty));
            p.Steps.Add(Step("Update Windows and drivers (confirm)", "Cập nhật Windows và driver (xác nhận)",
                "Install pending Windows updates and official drivers (Devices & Drivers vendor links), restarting as required. Confirm disk encryption (BitLocker) status with IT policy.",
                "Cài cập nhật Windows và driver chính thức, khởi động lại khi cần. Xác nhận trạng thái mã hóa đĩa (BitLocker) theo chính sách IT.",
                "drivers", "Open Devices & Drivers",
                "Updates can be uninstalled from Update history if one breaks the build; drivers via Roll Back Driver."));
            p.Steps.Add(Step("Install standard apps (confirm)", "Cài ứng dụng tiêu chuẩn (xác nhận)",
                "Install only the approved standard set (Apps tab / company portal). No personal installers, no license keys from the user - Software & License records what is installed.",
                "Chỉ cài bộ tiêu chuẩn được phê duyệt. Không dùng bộ cài cá nhân hay khóa bản quyền của người dùng - Phần mềm & Bản quyền ghi lại những gì đã cài.",
                "software", "Open Software & License",
                "Uninstall via Apps & Startup > Installed Apps if the set changes."));
            p.Steps.Add(Step("Security baseline check (read-only)", "Kiểm tra chuẩn bảo mật (chỉ đọc)",
                "CIS Benchmark profile for this Windows version: record score and any FAIL items for IT to accept/fix. Browser & Account Security: confirm MFA/account posture. Do not apply hardening silently during setup.",
                "Hồ sơ CIS Benchmark cho phiên bản Windows này: ghi điểm và mục FAIL để IT chấp nhận/sửa. Bảo mật trình duyệt & tài khoản: xác nhận MFA. Không áp dụng tăng cường âm thầm khi thiết lập.",
                "cis", "Open CIS Benchmark", string.Empty));
            p.Steps.Add(Step("User sign-in test (confirm)", "Kiểm tra đăng nhập của người dùng (xác nhận)",
                "Starter signs in themselves (password/MFA never shared with IT), opens Outlook/Teams, prints a test page, and confirms mapped drives/VPN per role.",
                "Nhân viên tự đăng nhập (không chia sẻ mật khẩu/MFA với IT), mở Outlook/Teams, in thử, xác nhận ổ mạng/VPN theo vai trò.",
                string.Empty, string.Empty,
                "Sign-out leaves the prepared profile intact for handover."));
            p.Steps.Add(EvidenceStep("Export the HTML report as handover proof (asset, health, security sections) and attach the signed checklist to the ticket.",
                "Xuất báo cáo HTML làm bằng chứng bàn giao và đính kèm danh sách đã ký vào ticket."));
            return p;
        }

        static Playbook VpnRemoteAccess()
        {
            Playbook p = new Playbook
            {
                Id = "vpn-remote-access",
                TitleEn = "VPN / Remote Desktop Failure",
                TitleVn = "Lỗi VPN / Remote Desktop (RDP)",
                SymptomEn = "VPN fails to connect, drops frequently, or Remote Desktop cannot reach internal hosts.",
                SymptomVn = "VPN không kết nối được, hay rớt mạng, hoặc Remote Desktop không truy cập được máy chủ nội bộ."
            };
            p.Steps.Add(Step("Verify base internet & DNS first (read-only)", "Kiểm tra mạng nền & DNS trước (chỉ đọc)",
                "Open Network tab: confirm active adapter has valid IP, gateway, and can reach public DNS before troubleshooting the VPN tunnel.",
                "Mở tab Mạng: xác nhận adapter đang có IP/Gateway hợp lệ và kết nối được internet nền trước khi xử lý VPN.",
                "network", "Open Network", string.Empty));
            p.Steps.Add(Step("Check time sync & system clock (read-only)", "Kiểm tra đồng bộ giờ hệ thống (chỉ đọc)",
                "Clock skew (>5 minutes) breaks Kerberos/TLS/MFA tokens for VPN and RDP. Open Tools > IT Quick Tools > Domain / Time Check.",
                "Lệch giờ (>5 phút) làm lỗi xác thực Kerberos/TLS/MFA của VPN và RDP. Mở Công cụ > Tiện ích Nhanh IT > Kiểm tra Domain & Giờ.",
                string.Empty, string.Empty, string.Empty));
            p.Steps.Add(Step("Flush DNS cache & test target port (confirm)", "Làm mới DNS & kiểm tra cổng đích (xác nhận)",
                "Run Flush & Register DNS, then use Network > Port Checker to test TCP 443 (SSL VPN) or 3389 (RDP) to the gateway/target.",
                "Chạy Flush & Register DNS, sau đó dùng Mạng > Kiểm tra cổng (TCP 443 cho SSL VPN hoặc 3389 cho RDP).",
                "network", "Open Network",
                "DNS cache rebuilds automatically on the next lookup."));
            p.Steps.Add(Step("Verify VPN adapter & Hosts overrides (read-only)", "Kiểm tra VPN adapter & tệp Hosts (chỉ đọc)",
                "Check Devices & Drivers for WAN Miniport / TAP-Windows errors, and Network > Hosts for stale internal IP entries.",
                "Kiểm tra Thiết bị & Driver xem WAN Miniport / TAP-Windows có lỗi không, và kiểm tra tệp Hosts xem có bản ghi IP cũ không.",
                "drivers", "Open Devices & Drivers", string.Empty));
            p.Steps.Add(EvidenceStep("Export Support Ticket Bundle (.zip) via Tools > IT Quick Tools (includes ipconfig /all and 48h Event Logs) and attach to the ticket.",
                "Xuất Gói Hỗ trợ (.zip) qua Công cụ > Tiện ích Nhanh IT (gồm ipconfig /all và Event Log 48h) rồi đính kèm ticket."));
            return p;
        }

        static Playbook HighCpuMemory()
        {
            Playbook p = new Playbook
            {
                Id = "high-cpu-memory",
                TitleEn = "High CPU / RAM Usage (100%)",
                TitleVn = "CPU / RAM tăng cao bất thường (100%)",
                SymptomEn = "Fan spinning loudly, UI lagging, CPU or RAM pinned near 90-100%.",
                SymptomVn = "Quạt quay lớn, máy giật lag, CPU hoặc RAM luôn ở mức 90-100%."
            };
            p.Steps.Add(Step("Capture live baseline first (read-only)", "Ghi nhận thông số trực tiếp trước (chỉ đọc)",
                "Open Overview: observe the 60-second CPU/RAM dual chart and check if the spike is sustained or transient.",
                "Mở Tổng quan: quan sát biểu đồ kép CPU/RAM 60 giây để biết tải tăng liên tục hay chỉ thoáng qua.",
                "overview", "Open Overview", string.Empty));
            p.Steps.Add(Step("Inspect disk & folder I/O hotspots (read-only)", "Kiểm tra tiến trình chiếm I/O ổ đĩa (chỉ đọc)",
                "Open Folder & Disk Activity to see if Windows Update, Defender scan, indexer, or a runaway app is saturating disk/CPU.",
                "Mở Hoạt động Ổ đĩa để xem Windows Update, quét Defender, Search Indexer hay ứng dụng nào đang chiếm tải.",
                "hardware", "Open Hardware & Disk", string.Empty));
            p.Steps.Add(Step("Rule out suspicious processes (read-only)", "Loại trừ tiến trình đáng ngờ (chỉ đọc)",
                "If an unknown binary is pegging CPU, run a targeted YARA scan on its folder before killing or deleting anything.",
                "Nếu tiến trình lạ chiếm CPU, chạy quét YARA trực tiếp vào thư mục chứa file trước khi tắt hoặc xóa.",
                "yara", "Open YARA Scanner", string.Empty));
            p.Steps.Add(Step("Trim unnecessary startup apps (confirm)", "Tắt ứng dụng khởi động thừa (xác nhận)",
                "Open Apps & Software > UWP & Startup to disable non-essential auto-start apps that consume background RAM.",
                "Mở Ứng dụng & Bản quyền > UWP & Startup để tắt các app tự khởi động không cần thiết đang ăn RAM nền.",
                "apps", "Open Apps & Software",
                "Disabled startup entries can be re-enabled in one click from the same list."));
            p.Steps.Add(EvidenceStep("Export Health Report or Support Bundle (.zip) after recovery to document before/after resource usage.",
                "Xuất Báo cáo sức khỏe hoặc Gói Hỗ trợ (.zip) sau khi xử lý để lưu bằng chứng trước/sau."));
            return p;
        }

    }
}
