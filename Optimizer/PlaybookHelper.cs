using System;
using System.Collections.Generic;

namespace Optimizer {
    internal sealed class PlaybookStep {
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
    /// tabs (Cleaner, Network, Startup, Devices &amp; Drivers, Report,
    /// Restore &amp; Undo) instead of duplicating their code. The panel
    /// enforces the safety flow: explain -> create System Restore Point
    /// (TweakUndoHelper.CreateRestorePointVerified, the verified Batch 1
    /// path) -> work steps one by one -> verify -> rollback guidance.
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
            list.Add(DiskFull());
            list.Add(NetworkBroken());
            list.Add(SlowStartup());
            list.Add(UpdateFailed());
            list.Add(DriverError());
            return list;
        }

        static PlaybookStep Step(string titleEn, string titleVn, string detailEn,
            string detailVn, string navigateTo, string navigateLabel, string undoEn)
        {
            return new PlaybookStep
            {
                TitleEn = titleEn,
                TitleVn = titleVn,
                DetailEn = detailEn,
                DetailVn = detailVn,
                NavigateTo = navigateTo ?? string.Empty,
                NavigateLabel = navigateLabel ?? string.Empty,
                UndoEn = undoEn ?? string.Empty
            };
        }

        static Playbook DiskFull()
        {
            Playbook p = new Playbook
            {
                Id = "disk-full",
                TitleEn = "Disk full / low free space",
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
            return p;
        }

        static Playbook NetworkBroken()
        {
            Playbook p = new Playbook
            {
                Id = "network-broken",
                TitleEn = "Network broken / no internet",
                TitleVn = "Mạng hỏng / mất internet",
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
            return p;
        }

        static Playbook SlowStartup()
        {
            Playbook p = new Playbook
            {
                Id = "slow-startup",
                TitleEn = "Slow startup / slow sign-in",
                TitleVn = "Khởi động chậm / đăng nhập chậm",
                SymptomEn = "PC takes minutes to become usable after sign-in.",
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
            return p;
        }

        static Playbook UpdateFailed()
        {
            Playbook p = new Playbook
            {
                Id = "update-failed",
                TitleEn = "Windows Update failed",
                TitleVn = "Cập nhật Windows thất bại",
                SymptomEn = "Update install error, stuck pending restart, repeated failure.",
                SymptomVn = "Lỗi cài cập nhật, kẹt chờ khởi động lại, thất bại lặp lại."
            };
            p.Steps.Add(Step("Read the exact error", "Đọc đúng mã lỗi",
                "Settings > Windows Update > Update history: note KB number + error code. Alerts tab shows recent Event 20 failures if enabled.",
                "Cài đặt > Windows Update > Lịch sử: ghi số KB + mã lỗi. Tab cảnh báo hiển thị lỗi Event 20 gần đây.",
                "alerts", "Open Alerts & Audit", string.Empty));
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
                "alerts", "Open Alerts & Audit", string.Empty));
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
            return p;
        }
    }
}
