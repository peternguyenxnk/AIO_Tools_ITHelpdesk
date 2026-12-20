using System.Collections.Generic;

namespace Optimizer
{
    // Structured toggle metadata (owner task 4). current_state is NOT stored
    // here: ToggleStateReader reads the real Windows state on every refresh,
    // never a value cached by the app. ON = feature enabled, OFF = disabled,
    // Managed = Group Policy/MDM controls it, Unsupported = not on this
    // Windows edition/build, Unknown = state could not be determined.
    internal enum ToggleLiveState { On, Off, Managed, Unsupported, Unknown }
    internal enum ToggleRiskLevel { Low, Medium, High }

    internal sealed class ToggleDefinition
    {
        public string Id;
        public string NameEn;
        public string NameVn;
        public string Category;          // Privacy / Performance / Explorer / Security / Update / System
        public string Tab;               // General / WindowsFeatures
        public string Type;              // toggle / status / guidance
        public bool RequiresAdmin;
        public bool RequiresRestart;
        public bool RequiresExplorerRestart;
        public ToggleRiskLevel Risk;
        public string SupportedOs;
        public string ExistingControl;   // set when a dedicated card already exists (not re-rendered)
        public bool GuidanceOnly;        // status + guidance, never force-install/disable
        public string WhatEn;
        public string WhatVn;
        public string CautionEn;
        public string CautionVn;

        public bool Render { get { return string.IsNullOrEmpty(ExistingControl); } }
        public string Name(bool vn) { return vn ? NameVn : NameEn; }
    }

    internal static class ToggleCatalog
    {
        static ToggleDefinition D(string id, string en, string vn, string cat, string tab,
            bool admin, bool restart, bool explorer, ToggleRiskLevel risk, string os,
            string existing, bool guidance, string whatEn, string whatVn, string cautionEn, string cautionVn)
        {
            return new ToggleDefinition
            {
                Id = id, NameEn = en, NameVn = vn, Category = cat, Tab = tab,
                Type = guidance ? "guidance" : "toggle",
                RequiresAdmin = admin, RequiresRestart = restart, RequiresExplorerRestart = explorer,
                Risk = risk, SupportedOs = os, ExistingControl = existing, GuidanceOnly = guidance,
                WhatEn = whatEn, WhatVn = whatVn, CautionEn = cautionEn, CautionVn = cautionVn
            };
        }

        public static readonly List<ToggleDefinition> All = new List<ToggleDefinition>
        {
            // ---- Privacy & Telemetry (General) ----
            D("advertising_id","Advertising ID","ID quảng cáo","Privacy","General",false,false,false,ToggleRiskLevel.Low,"Windows 10, Windows 11",null,false,
              "Lets apps use an anonymous ID to personalize ads.","Cho phép ứng dụng dùng ID ẩn danh để cá nhân hóa quảng cáo.",
              "Turning it off does not remove ads, only personalization.","Tắt không hết quảng cáo, chỉ hết cá nhân hóa."),
            D("consumer_features","Consumer Features (suggested apps)","Consumer Features (ứng dụng gợi ý)","Privacy","General",true,true,false,ToggleRiskLevel.Low,"Windows 10/11 Enterprise/Education policy; limited on Home/Pro",null,false,
              "Windows suggests/installs consumer apps and tiles.","Windows gợi ý/cài ứng dụng và ô nội dung tiêu dùng.",
              "Microsoft policy is edition-gated; on Home/Pro it may have no effect. Needs sign-in/restart.","Policy Microsoft giới hạn theo edition; Home/Pro có thể không hiệu quả. Cần đăng nhập lại/khởi động lại."),
            D("windows_recall","Windows Recall snapshots","Ảnh chụp Windows Recall","Privacy","General",true,false,false,ToggleRiskLevel.Medium,"Windows 11 24H2+ Copilot+ PCs",null,false,
              "Recall periodically snapshots your screen for AI search.","Recall chụp màn hình định kỳ để tìm kiếm bằng AI.",
              "Unsupported on non-Copilot+ PCs. This sets the documented policy; it does not uninstall Recall.","Không hỗ trợ trên máy không phải Copilot+. Chỉ đặt policy chính thức, không gỡ Recall."),
            D("copilot","Copilot","Copilot","Privacy","WindowsFeatures",false,false,true,ToggleRiskLevel.Low,"Windows 11","copilotSw",false,
              "Existing dedicated toggle.","Đã có toggle riêng.","Existing card above.","Thẻ sẵn có ở trên."),
            D("search_highlights","Search Highlights","Search Highlights","Privacy","General",false,false,true,ToggleRiskLevel.Low,"Windows 10 21H2+, Windows 11",null,false,
              "Shows dynamic highlights in the taskbar search box.","Hiển thị nội dung nổi bật động trong ô tìm kiếm taskbar.",
              "User-preference key; may need Explorer restart.","Khóa tùy chọn người dùng; có thể cần khởi động lại Explorer."),
            D("taskbar_web_search","Web search in taskbar Search","Tìm kiếm web trong Search taskbar","Privacy","General",false,false,true,ToggleRiskLevel.Low,"Windows 10, Windows 11",null,false,
              "Search box also shows web/Bing results and suggestions.","Ô tìm kiếm hiển thị thêm kết quả web/Bing và gợi ý.",
              "Turning off keeps local file/app search.","Tắt vẫn tìm file/ứng dụng local bình thường."),
            D("start_suggestions","Start menu suggestions","Gợi ý trong Start Menu","Privacy","General",false,false,true,ToggleRiskLevel.Low,"Windows 10, Windows 11",null,false,
              "Start shows recommended/suggested content.","Start hiển thị nội dung đề xuất/gợi ý.",
              "Some surfaces are edition/policy controlled.","Một số bề mặt do edition/policy kiểm soát."),
            D("widgets","Widgets / News & Interests","Widgets / Tin tức","Privacy","WindowsFeatures",false,false,true,ToggleRiskLevel.Low,"Windows 10, Windows 11","widgetsSw",false,
              "Existing dedicated toggle.","Đã có toggle riêng.","Existing card above.","Thẻ sẵn có ở trên."),
            D("windows_tips","Windows Tips","Mẹo Windows (Tips)","Privacy","General",false,false,false,ToggleRiskLevel.Low,"Windows 10, Windows 11",null,false,
              "Windows shows tips and suggested content notifications.","Windows hiển thị mẹo và thông báo nội dung gợi ý.",
              "Per-surface content-delivery keys.","Khóa content-delivery theo từng bề mặt."),
            D("suggested_content_settings","Suggested content in Settings","Nội dung gợi ý trong Settings","Privacy","General",false,false,false,ToggleRiskLevel.Low,"Windows 10, Windows 11",null,false,
              "Settings shows suggested content cards.","Settings hiển thị thẻ nội dung gợi ý.",
              "Per-surface content-delivery keys.","Khóa content-delivery theo từng bề mặt."),
            D("notifications","Windows notifications (toasts)","Thông báo Windows (toast)","Privacy","General",false,false,true,ToggleRiskLevel.Medium,"Windows 10, Windows 11",null,false,
              "Apps can show toast notifications.","Ứng dụng được hiển thị thông báo toast.",
              "Turning off hides all toasts, including security alerts. Filter per-app in Settings if unsure.","Tắt sẽ ẩn mọi toast, kể cả cảnh báo bảo mật. Nên lọc từng ứng dụng trong Settings nếu chưa chắc."),

            // ---- Performance & Gaming (General) ----
            D("startup_apps","Startup apps","Ứng dụng khởi động","Performance","General",false,false,false,ToggleRiskLevel.Low,"Windows 10, Windows 11",null,true,
              "Apps that start automatically at sign-in. Managed per-app in Apps & Startup > Startup Apps.","Ứng dụng tự chạy khi đăng nhập. Quản lý từng ứng dụng ở Ứng dụng & Khởi động > Ứng dụng khởi động.",
              "Status only here; disabling the wrong item can break updates/security agents.","Chỉ hiển thị trạng thái; tắt nhầm có thể hỏng cập nhật/agent bảo mật."),
            D("transparency","Transparency effects","Hiệu ứng trong suốt","Performance","General",false,false,false,ToggleRiskLevel.Low,"Windows 10, Windows 11",null,false,
              "Acrylic/mica transparency in taskbar, Start and windows.","Trong suốt acrylic/mica ở taskbar, Start và cửa sổ.",
              "Turning off can help weak GPUs slightly.","Tắt có thể giúp GPU yếu nhẹ nhàng hơn."),
            D("visual_effects","Visual effects (appearance preset)","Hiệu ứng hình ảnh (preset giao diện)","Performance","General",false,false,true,ToggleRiskLevel.Low,"Windows 10, Windows 11",null,false,
              "ON = appearance preset, OFF = performance preset (fewer animations/shadows).","BẬT = preset giao diện, TẮT = preset hiệu năng (ít animation/bóng đổ).",
              "Custom per-effect choices are replaced by the preset.","Lựa chọn từng hiệu ứng tùy chỉnh sẽ bị preset thay thế."),
            D("hags","Hardware-accelerated GPU scheduling (HAGS)","Lập lịch GPU phần cứng (HAGS)","Performance","General",true,true,false,ToggleRiskLevel.Medium,"Windows 10 2004+, Windows 11, supported GPU/driver",null,false,
              "GPU manages its own scheduling to reduce latency.","GPU tự quản lý lập lịch để giảm độ trễ.",
              "Requires restart and supported driver; can cause stutter on some systems.","Cần khởi động lại và driver hỗ trợ; một số máy có thể giật."),
            D("power_high_performance","High Performance power plan","Kế hoạch nguồn High Performance","Performance","General",false,false,false,ToggleRiskLevel.Medium,"Windows 10, Windows 11",null,false,
              "Active power plan is High Performance.","Kế hoạch nguồn đang dùng là High Performance.",
              "More heat/battery use on laptops. OFF restores the plan that was active before this app switched it on (Balanced if none was recorded).","Máy laptop nóng/tốn pin hơn. TẮT khôi phục kế hoạch trước khi ứng dụng bật (Balanced nếu chưa ghi nhận)."),
            D("ultimate_performance","Ultimate Performance power plan","Kế hoạch nguồn Ultimate Performance","Performance","General",true,false,false,ToggleRiskLevel.Medium,"Windows 10 1809+, Windows 11",null,false,
              "Unlocks and activates the Ultimate Performance scheme.","Mở khóa và kích hoạt scheme Ultimate Performance.",
              "Desktop/workstation oriented; more heat/power. An existing Ultimate scheme is reused (no duplicate per ON). OFF restores the previous plan.","Hướng máy bàn/workstation; nóng/tốn điện hơn. Scheme Ultimate sẵn có được dùng lại (không tạo trùng mỗi lần bật). TẮT khôi phục kế hoạch trước."),
            D("background_apps","Background apps (global)","Ứng dụng chạy nền (toàn cục)","Performance","General",false,false,false,ToggleRiskLevel.Medium,"Windows 10 global; Windows 11 per-app",null,false,
              "Store apps may run in the background.","Ứng dụng Store được chạy nền.",
              "Windows 11 removed the global switch; per-app settings still apply. Mail/calendar sync may stop.","Windows 11 bỏ công tắc toàn cục; cài đặt từng ứng dụng vẫn áp dụng. Đồng bộ mail/lịch có thể dừng."),
            D("game_mode","Game Mode","Game Mode","Performance","WindowsFeatures",false,false,false,ToggleRiskLevel.Low,"Windows 10, Windows 11","gameModeSw",false,
              "Existing dedicated toggle.","Đã có toggle riêng.","Existing card above.","Thẻ sẵn có ở trên."),
            D("xbox_game_bar","Xbox Game Bar","Xbox Game Bar","Performance","WindowsFeatures",false,false,false,ToggleRiskLevel.Low,"Windows 10, Windows 11","gameBarSw",false,
              "Existing dedicated toggle.","Đã có toggle riêng.","Existing card above.","Thẻ sẵn có ở trên."),
            D("game_dvr","Game DVR / background recording","Game DVR / ghi hình nền","Performance","General",false,false,false,ToggleRiskLevel.Medium,"Windows 10, Windows 11",null,false,
              "Records gameplay in the background for captures.","Ghi gameplay nền để chụp/quay lại.",
              "Turning off can improve FPS; clips/replay stop working.","Tắt có thể tăng FPS; clip/replay ngừng hoạt động."),
            D("fast_startup","Fast Startup","Khởi động nhanh (Fast Startup)","Performance","General",true,false,false,ToggleRiskLevel.Medium,"Windows 10, Windows 11",null,false,
              "Hybrid shutdown for faster boot.","Tắt máy lai để khởi động nhanh hơn.",
              "Needs hibernation enabled; can interfere with dual-boot and some updates/drivers.","Cần bật hibernation; có thể ảnh hưởng dual-boot và một số cập nhật/driver."),

            // ---- File Explorer & UI (General) ----
            D("show_file_extensions","Show file extensions","Hiện phần mở rộng file","Explorer","General",false,false,true,ToggleRiskLevel.Low,"Windows 10, Windows 11",null,false,
              "Explorer shows .exe/.pdf etc. after file names.","Explorer hiện .exe/.pdf... sau tên file.",
              "Recommended ON: helps spot disguised malware files.","Nên BẬT: giúp nhận diện file mã độc giả danh."),
            D("show_hidden_files","Show hidden files","Hiện file ẩn","Explorer","General",false,false,true,ToggleRiskLevel.Medium,"Windows 10, Windows 11",null,false,
              "Explorer shows hidden files and folders.","Explorer hiện file và thư mục ẩn.",
              "Do not delete unknown hidden system files.","Không xóa file hệ thống ẩn không rõ."),
            D("classic_context_menu","Classic context menu (Windows 11)","Menu chuột phải cổ điển (Windows 11)","Explorer","WindowsFeatures",false,false,true,ToggleRiskLevel.Low,"Windows 11","classicContextSw",false,
              "Existing dedicated toggle.","Đã có toggle riêng.","Existing card above.","Thẻ sẵn có ở trên."),
            D("thumbnails","Thumbnails in Explorer","Ảnh thu nhỏ trong Explorer","Explorer","General",false,false,true,ToggleRiskLevel.Low,"Windows 10, Windows 11",null,false,
              "Explorer shows picture/video thumbnails instead of icons.","Explorer hiện ảnh thu nhỏ thay vì biểu tượng.",
              "Turning off can speed folders with many media files.","Tắt có thể nhanh hơn ở thư mục nhiều media."),
            D("recent_files","Recent files in Explorer/Start","File gần đây trong Explorer/Start","Explorer","General",false,false,true,ToggleRiskLevel.Low,"Windows 10, Windows 11",null,false,
              "Windows tracks recently opened documents.","Windows theo dõi tài liệu mở gần đây.",
              "Turning off is a privacy choice; Quick Access becomes emptier.","Tắt là lựa chọn riêng tư; Quick Access trống hơn."),

            D("desktop_watermark_hide","Hide desktop version watermark","Ẩn watermark phiên bản trên desktop","Explorer","General",false,false,true,ToggleRiskLevel.Low,"Windows 10, Windows 11",null,false,
              "ON hides the Windows edition/build text painted on the desktop (HKCU\\Control Panel\\Desktop PaintDesktopVersion = 0; absent also means hidden). OFF shows it (= 1). Cosmetic only: this does not activate Windows and may not remove the 'Activate Windows' notice on an unactivated PC, nor Insider/evaluation watermarks Windows forces.",
              "BẬT ẩn chữ edition/build Windows vẽ trên desktop (HKCU\\Control Panel\\Desktop PaintDesktopVersion = 0; không có giá trị cũng là ẩn). TẮT hiện chữ (= 1). Chỉ là hình thức: không kích hoạt Windows và có thể không xóa được thông báo 'Activate Windows' trên máy chưa kích hoạt, cũng không xóa watermark Insider/evaluation mà Windows ép hiện.",
              "Per-user setting; restart Explorer (or sign out/in) to see the change - the app prompts but never forces an Explorer restart. Fully reversible here or via Restore & Undo.",
              "Cài đặt theo từng người dùng; khởi động lại Explorer (hoặc đăng xuất/đăng nhập) để thấy thay đổi - ứng dụng nhắc nhưng không bao giờ ép khởi động lại Explorer. Hoàn tác được tại đây hoặc qua Restore & Undo."),

            // ---- Security & Defender (Windows Features) ----
            D("defender_realtime","Defender real-time protection","Bảo vệ thời gian thực Defender","Security","WindowsFeatures",true,false,false,ToggleRiskLevel.High,"Windows 10, Windows 11",null,true,
              "Microsoft Defender scans files/processes in real time.","Microsoft Defender quét file/tiến trình theo thời gian thực.",
              "Status/guidance only: Tamper Protection blocks registry disabling. Use Windows Security UI; never leave it off.","Chỉ trạng thái/hướng dẫn: Tamper Protection chặn tắt bằng registry. Dùng Windows Security; đừng để tắt."),
            D("defender_exclusions","Defender exclusions","Loại trừ Defender","Security","WindowsFeatures",true,false,false,ToggleRiskLevel.High,"Windows 10, Windows 11",null,true,
              "Folders/files/processes Defender does not scan.","Thư mục/file/tiến trình Defender không quét.",
              "Status only. Exclusions are a common malware hiding place; review in Windows Security.","Chỉ trạng thái. Loại trừ là nơi mã độc hay ẩn; kiểm tra trong Windows Security."),
            D("remote_desktop","Remote Desktop (host)","Remote Desktop (máy chủ)","Security","WindowsFeatures",true,false,false,ToggleRiskLevel.High,"Windows 10/11 Pro+ as host",null,false,
              "Others can connect to this PC via RDP.","Người khác kết nối tới máy này qua RDP.",
              "High risk if exposed to internet. Use strong password/VPN; Home edition cannot host.","Rủi ro cao nếu phơi ra internet. Mật khẩu mạnh/VPN; bản Home không làm host được."),
            D("remote_assistance","Remote Assistance","Remote Assistance","Security","WindowsFeatures",true,false,false,ToggleRiskLevel.High,"Windows 10, Windows 11",null,false,
              "Allows solicited Remote Assistance invitations.","Cho phép lời mời Remote Assistance.",
              "Only enable when you expect a trusted helper; scams abuse this.","Chỉ bật khi chờ người hỗ trợ tin cậy; lừa đảo hay lạm dụng."),
            D("network_discovery","Network Discovery","Khám phá mạng (Network Discovery)","Security","WindowsFeatures",true,false,false,ToggleRiskLevel.Medium,"Windows 10, Windows 11",null,false,
              "This PC can see/be seen by devices on the local network (firewall group).","Máy thấy/được thấy bởi thiết bị mạng local (nhóm firewall).",
              "Keep off on public/untrusted networks. This app only enables Private/Domain firewall rules, never Public.","Tắt trên mạng công cộng/không tin cậy. Ứng dụng chỉ bật rule firewall Private/Domain, không bao giờ Public."),
            D("file_printer_sharing","File and Printer Sharing","Chia sẻ File và Máy in","Security","WindowsFeatures",true,false,false,ToggleRiskLevel.High,"Windows 10, Windows 11",null,false,
              "Firewall group allowing SMB/printer sharing inbound.","Nhóm firewall cho phép chia sẻ SMB/máy in vào máy.",
              "Keep off on public networks; shares still need permissions. This app only enables Private/Domain firewall rules, never Public.","Tắt trên mạng công cộng; thư mục chia sẻ vẫn cần phân quyền. Ứng dụng chỉ bật rule Private/Domain, không bao giờ Public."),
            D("windows_sandbox","Windows Sandbox","Windows Sandbox","Security","WindowsFeatures",true,true,false,ToggleRiskLevel.Medium,"Windows 10/11 Pro/Enterprise/Education",null,true,
              "Disposable isolated desktop for testing files/apps.","Môi trường desktop cô lập dùng một lần để thử file/ứng dụng.",
              "Status only; enabling is an optional-feature install + restart, not forced here.","Chỉ trạng thái; bật là cài optional feature + khởi động lại, không ép cài tại đây."),
            D("hyper_v","Hyper-V","Hyper-V","Security","WindowsFeatures",true,true,false,ToggleRiskLevel.Medium,"Windows 10/11 Pro/Enterprise/Education",null,true,
              "Microsoft hypervisor for virtual machines.","Hypervisor Microsoft cho máy ảo.",
              "Status only; can affect other hypervisors/gaming anti-cheat. Not forced here.","Chỉ trạng thái; ảnh hưởng hypervisor khác/anti-cheat game. Không ép cài tại đây."),
            D("wsl","Windows Subsystem for Linux (WSL)","WSL (Linux trên Windows)","Security","WindowsFeatures",true,true,false,ToggleRiskLevel.Medium,"Windows 10, Windows 11",null,true,
              "Run Linux distributions on Windows.","Chạy bản phân phối Linux trên Windows.",
              "Status only; install needs feature enable + restart + distro. Not forced here.","Chỉ trạng thái; cài cần bật feature + khởi động lại + distro. Không ép cài tại đây."),
            D("developer_mode","Developer Mode","Developer Mode","Security","WindowsFeatures",true,false,false,ToggleRiskLevel.Medium,"Windows 10, Windows 11",null,false,
              "Allows app sideloading/development deployment.","Cho phép sideload/triển khai ứng dụng phát triển.",
              "Only enable for development; sideloaded apps bypass Store checks.","Chỉ bật khi phát triển; ứng dụng sideload bỏ qua kiểm tra Store."),
            D("usb_storage","USB storage access","Truy cập lưu trữ USB","Security","WindowsFeatures",true,false,false,ToggleRiskLevel.High,"Windows 10, Windows 11",null,false,
              "USB mass-storage devices (flash drives/disks) can mount.","Thiết bị lưu trữ USB (USB flash/ổ đĩa) được gắn vào.",
              "Turning off blocks all USB storage; replug/restart may be needed. Keyboards/mice unaffected.","Tắt chặn mọi lưu trữ USB; có thể cần cắm lại/khởi động lại. Bàn phím/chuột không ảnh hưởng."),

            // ---- Windows Update & Maintenance (Windows Features) ----
            D("pause_updates","Pause Windows Update (7 days)","Tạm dừng Windows Update (7 ngày)","Update","WindowsFeatures",true,false,false,ToggleRiskLevel.High,"Windows 10, Windows 11",null,false,
              "Pauses feature/quality updates for 7 days via Windows Update UX settings.","Tạm dừng cập nhật tính năng/chất lượng 7 ngày qua cài đặt Windows Update UX.",
              "Security patches are delayed. Turn back off as soon as possible.","Bản vá bảo mật bị chậm. Bật lại sớm nhất có thể."),
            D("metered_connection","Metered connection","Kết nối đo lưu lượng (metered)","Update","WindowsFeatures",false,false,false,ToggleRiskLevel.Medium,"Windows 10, Windows 11",null,true,
              "Per-network setting limiting background data/update downloads.","Cài đặt theo từng mạng giới hạn dữ liệu nền/tải cập nhật.",
              "No verified global registry toggle; guidance only — set per Wi-Fi/Ethernet in Settings.","Không có toggle registry toàn cục đã kiểm chứng; chỉ hướng dẫn — đặt theo từng Wi-Fi/Ethernet trong Settings."),
            D("update_auto_restart","Auto-restart after update","Tự khởi động lại sau cập nhật","Update","WindowsFeatures",true,false,false,ToggleRiskLevel.Medium,"Windows 10, Windows 11",null,false,
              "Windows may auto-restart to finish updates even with a user logged on.","Windows có thể tự khởi động lại để hoàn tất cập nhật dù người dùng đang đăng nhập.",
              "OFF sets NoAutoRebootWithLoggedOnUsers policy; updates still need a manual restart.","TẮT đặt policy NoAutoRebootWithLoggedOnUsers; cập nhật vẫn cần khởi động lại thủ công."),
            D("driver_updates","Driver updates via Windows Update","Cập nhật driver qua Windows Update","Update","WindowsFeatures",true,false,false,ToggleRiskLevel.Medium,"Windows 10, Windows 11","driversSw",false,
              "Existing dedicated toggle (Exclude Drivers).","Đã có toggle riêng (Exclude Drivers).","Existing card above.","Thẻ sẵn có ở trên."),
            D("wpad","Proxy auto-detection (WPAD)","Tự phát hiện proxy (WPAD)","Update","WindowsFeatures",false,false,false,ToggleRiskLevel.Medium,"Windows 10, Windows 11",null,false,
              "Windows auto-detects proxy settings on the network.","Windows tự phát hiện cài đặt proxy trên mạng.",
              "Turning off can break corporate networks that require a proxy.","Tắt có thể hỏng mạng công ty cần proxy."),
            D("storage_sense","Storage Sense","Storage Sense","Update","WindowsFeatures",false,false,false,ToggleRiskLevel.Medium,"Windows 10, Windows 11",null,false,
              "Automatically frees space (temp files, recycle bin, cloud dehydration).","Tự giải phóng dung lượng (file tạm, thùng rác, cloud).",
              "Check its schedule: it can delete old Downloads if configured that way.","Kiểm tra lịch của nó: có thể xóa Downloads cũ nếu cấu hình vậy."),

            // ---- System & Power User (General) ----
            D("clipboard_history","Clipboard History","Lịch sử Clipboard","System","General",false,false,false,ToggleRiskLevel.Medium,"Windows 10 1809+, Windows 11",null,false,
              "Win+V shows clipboard history.","Win+V hiện lịch sử clipboard.",
              "Copied passwords remain in history until cleared.","Mật khẩu đã copy còn trong lịch sử đến khi xóa."),
            D("long_paths","Long Paths (Win32)","Long Paths (Win32)","System","WindowsFeatures",true,true,false,ToggleRiskLevel.Low,"Windows 10 1607+, Windows 11","longPathsSw",false,
              "Existing dedicated toggle.","Đã có toggle riêng.","Existing card above.","Thẻ sẵn có ở trên."),
            D("onedrive_startup","OneDrive auto-start","OneDrive tự khởi động","System","General",false,false,false,ToggleRiskLevel.Low,"Windows 10, Windows 11",null,false,
              "OneDrive starts automatically at sign-in.","OneDrive tự chạy khi đăng nhập.",
              "Turning off only stops auto-start; files stop syncing until you open OneDrive.","Tắt chỉ dừng tự khởi động; file ngừng đồng bộ đến khi mở OneDrive."),
        };

        public static List<ToggleDefinition> ForTab(string tab)
        {
            List<ToggleDefinition> list = new List<ToggleDefinition>();
            foreach (ToggleDefinition d in All)
                if (d.Tab == tab && d.Render) list.Add(d);
            return list;
        }
    }
}
