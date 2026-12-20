using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Management;
using Microsoft.Win32;

namespace Optimizer
{
    internal sealed class ToggleReading
    {
        public ToggleLiveState State;
        // For Managed readings: the direction policy forces (true=ON,
        // false=OFF), null when the direction cannot be determined.
        // Verification must compare against this, never accept Managed
        // as matching both directions.
        public bool? ForcedOn;
        public string DetailEn = "";
        public string DetailVn = "";
    }

    // Reads/applies catalog toggles against real Windows state every time.
    // Nothing is read from OptionsHelper/app cache. Managed = a Policies key
    // controls the feature; Unsupported = edition/build cannot do it;
    // Unknown = probe failed (never guessed).
    internal static class ToggleStateReader
    {
        static ToggleReading R(ToggleLiveState s, string en, string vn)
        { return new ToggleReading { State = s, DetailEn = en, DetailVn = vn }; }
        static ToggleReading RM(bool forcedOn, string en, string vn)
        { return new ToggleReading { State = ToggleLiveState.Managed, ForcedOn = forcedOn, DetailEn = en, DetailVn = vn }; }

        static int? Dword(bool machine, string path, string name)
        {
            try
            {
                using (RegistryKey root = machine ? Registry.LocalMachine : Registry.CurrentUser)
                using (RegistryKey key = root.OpenSubKey(path))
                {
                    if (key == null) return null;
                    object v = key.GetValue(name);
                    if (v == null) return null;
                    return Convert.ToInt32(v, CultureInfo.InvariantCulture);
                }
            }
            catch { return null; }
        }

        static bool SetDword(bool machine, string path, string name, int value)
        {
            try
            {
                using (RegistryKey root = machine ? Registry.LocalMachine : Registry.CurrentUser)
                using (RegistryKey key = root.CreateSubKey(path))
                {
                    if (key == null) return false;
                    key.SetValue(name, value, RegistryValueKind.DWord);
                    return true;
                }
            }
            catch (Exception ex) { AppLog.Warn("toggle", "SetDword failed " + path + "\\" + name + ": " + ex.Message); return false; }
        }

        static bool DeleteValue(bool machine, string path, string name)
        {
            try
            {
                using (RegistryKey root = machine ? Registry.LocalMachine : Registry.CurrentUser)
                using (RegistryKey key = root.OpenSubKey(path, true))
                {
                    if (key == null) return true;
                    key.DeleteValue(name, false);
                    return true;
                }
            }
            catch { return false; }
        }

        static string Str(bool machine, string path, string name)
        {
            try
            {
                using (RegistryKey root = machine ? Registry.LocalMachine : Registry.CurrentUser)
                using (RegistryKey key = root.OpenSubKey(path))
                    return key == null ? null : key.GetValue(name) as string;
            }
            catch { return null; }
        }

        static int Build()
        {
            int b;
            return int.TryParse(Str(true, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild"), out b) ? b : 0;
        }
        static bool IsWin11 { get { return Utilities.CurrentWindowsVersion == WindowsVersion.Windows11 || Build() >= 22000; } }
        static string Edition { get { return Str(true, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "EditionID") ?? ""; } }

        // Simple DWORD feature: value == onValue => On, == offValue => Off,
        // absent => defaultOn. Optional policy that forces a state => Managed.
        sealed class Spec
        {
            public bool Machine; public string Path; public string Name;
            public int On; public int Off; public bool DefaultOn;
            public bool PolicyMachine; public string PolicyPath; public string PolicyName;
            public int PolicyForcesOnWhen; public bool HasPolicy;
        }

        static Spec S(bool m, string p, string n, int on, int off, bool def)
        { return new Spec { Machine = m, Path = p, Name = n, On = on, Off = off, DefaultOn = def }; }
        static Spec SP(bool m, string p, string n, int on, int off, bool def,
                       bool pm, string pp, string pn, int policyForcesOnWhen)
        {
            Spec s = S(m, p, n, on, off, def);
            s.HasPolicy = true; s.PolicyMachine = pm; s.PolicyPath = pp; s.PolicyName = pn;
            s.PolicyForcesOnWhen = policyForcesOnWhen;
            return s;
        }

        const string Adv = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        const string Cdm = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";

        static readonly Dictionary<string, Spec> Specs = new Dictionary<string, Spec>
        {
            { "advertising_id", SP(false, @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 1, 0, true,
                true, @"SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo", "DisabledByGroupPolicy", -1) },
            { "search_highlights", SP(false, @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDynamicSearchBoxEnabled", 1, 0, true,
                true, @"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "EnableDynamicContentInWSB", 1) },
            { "transparency", S(false, @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 1, 0, true) },
            { "visual_effects", S(false, @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", 1, 2, true) },
            { "hags", S(true, @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2, 1, false) },
            { "background_apps", S(false, @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 0, 1, true) },
            { "game_dvr", SP(false, @"System\GameConfigStore", "GameDVR_Enabled", 1, 0, true,
                true, @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", 1) },
            { "fast_startup", S(true, @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 1, 0, true) },
            { "show_file_extensions", S(false, Adv, "HideFileExt", 0, 1, false) },
            { "show_hidden_files", S(false, Adv, "Hidden", 1, 2, false) },
            { "thumbnails", S(false, Adv, "IconsOnly", 0, 1, true) },
            { "recent_files", SP(false, Adv, "Start_TrackDocs", 1, 0, true,
                false, @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoRecentDocsHistory", -1) },
            { "developer_mode", S(true, @"SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock", "AllowDevelopmentWithoutDevLicense", 1, 0, false) },
            { "usb_storage", S(true, @"SYSTEM\CurrentControlSet\Services\USBSTOR", "Start", 3, 4, true) },
            { "remote_assistance", SP(true, @"SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp", 1, 0, false,
                true, @"SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services", "fAllowToGetHelp", 1) },
            { "wpad", S(false, @"Software\Microsoft\Windows\CurrentVersion\Internet Settings", "AutoDetect", 1, 0, true) },
            { "clipboard_history", SP(false, @"Software\Microsoft\Clipboard", "EnableClipboardHistory", 1, 0, false,
                true, @"SOFTWARE\Policies\Microsoft\Windows\System", "AllowClipboardHistory", 1) },
            { "notifications", S(false, @"Software\Microsoft\Windows\CurrentVersion\PushNotifications", "ToastEnabled", 1, 0, true) },
            // Desktop version watermark hide (owner, 2026-12-19).
            // Semantics verified against Microsoft Q&A + vendor guides:
            // HKCU\Control Panel\Desktop PaintDesktopVersion (DWORD)
            // 1 = paint edition/build text on desktop, 0 = do not paint;
            // absent = Windows default (not painted, except Insider /
            // evaluation builds where Windows forces its own watermark).
            // This toggle is ON = hide (0), OFF = show (1), so absent
            // reads ON (hidden). Cosmetic only: it does not activate
            // Windows and may not remove the "Activate Windows" notice.
            // State is read from the real registry on every refresh;
            // the change is recorded for Restore & Undo by the panel.
            { "desktop_watermark_hide", S(false, @"Control Panel\Desktop", "PaintDesktopVersion", 0, 1, true) },
        };

        public static ToggleReading Read(ToggleDefinition d)
        {
            try { return ReadCore(d); }
            catch (Exception ex)
            {
                AppLog.Warn("toggle", "Read failed " + d.Id + ": " + ex.Message);
                return R(ToggleLiveState.Unknown, "Could not read Windows state.", "Không đọc được trạng thái Windows.");
            }
        }

        static ToggleReading ReadSpec(Spec s)
        {
            if (s.HasPolicy)
            {
                int? p = Dword(s.PolicyMachine, s.PolicyPath, s.PolicyName);
                if (p.HasValue)
                {
                    // PolicyForcesOnWhen == -1: only value 1 forces OFF;
                    // value 0 means "not disabled by policy" and must NOT
                    // be reported as Managed (policy-0 misread fix).
                    if (s.PolicyForcesOnWhen == -1)
                    {
                        if (p.Value == 1)
                            return RM(false, "Managed by policy: forced OFF.",
                                "Bị quản lý bởi policy: ép TẮT.");
                    }
                    else if (p.Value == 0 || p.Value == 1)
                    {
                        bool forcedOn = p.Value == s.PolicyForcesOnWhen;
                        return RM(forcedOn,
                            "Managed by policy: forced " + (forcedOn ? "ON" : "OFF") + ".",
                            "Bị quản lý bởi policy: ép " + (forcedOn ? "BẬT" : "TẮT") + ".");
                    }
                    else
                        return R(ToggleLiveState.Unknown,
                            "Unexpected policy value " + p.Value + ".",
                            "Giá trị policy bất thường " + p.Value + ".");
                }
            }
            int? v = Dword(s.Machine, s.Path, s.Name);
            if (!v.HasValue)
                return R(s.DefaultOn ? ToggleLiveState.On : ToggleLiveState.Off,
                    "Windows default (no value set).", "Mặc định Windows (chưa đặt giá trị).");
            if (v.Value == s.On) return R(ToggleLiveState.On, "", "");
            if (v.Value == s.Off) return R(ToggleLiveState.Off, "", "");
            return R(ToggleLiveState.Unknown, "Unexpected value " + v.Value + ".", "Giá trị bất thường " + v.Value + ".");
        }

        static ToggleReading ReadCore(ToggleDefinition d)
        {
            Spec spec;
            if (Specs.TryGetValue(d.Id, out spec)) return ReadSpec(spec);

            switch (d.Id)
            {
                case "consumer_features":
                {
                    int? p = Dword(true, @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures");
                    bool gated = Edition.IndexOf("Enterprise", StringComparison.OrdinalIgnoreCase) < 0
                              && Edition.IndexOf("Education", StringComparison.OrdinalIgnoreCase) < 0;
                    // Microsoft documents DisableWindowsConsumerFeatures
                    // for Enterprise/Education only; on Home/Pro the value
                    // is ignored, so claiming ON/OFF there would be fake.
                    if (gated)
                        return R(ToggleLiveState.Unsupported,
                            "Policy is Enterprise/Education-only; this edition (" + Edition + ") ignores it, so the app cannot switch this.",
                            "Policy chỉ cho Enterprise/Education; edition này (" + Edition + ") bỏ qua, nên ứng dụng không chuyển được mục này.");
                    if (p.HasValue && p.Value == 1)
                        return RM(false, "Policy disables consumer features (forced OFF).",
                                 "Policy tắt consumer features (ép TẮT).");
                    if (p.HasValue && p.Value != 0)
                        return R(ToggleLiveState.Unknown, "Unexpected policy value " + p.Value + ".", "Giá trị policy bất thường " + p.Value + ".");
                    return R(ToggleLiveState.On, "Not disabled by policy.", "Không bị policy tắt.");
                }
                case "windows_recall":
                {
                    if (!IsWin11 || Build() < 26100)
                        return R(ToggleLiveState.Unsupported, "Needs Windows 11 24H2+ Copilot+ PC.", "Cần Windows 11 24H2+ máy Copilot+.");
                    int? p = Dword(true, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis");
                    if (!p.HasValue) p = Dword(false, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis");
                    if (p.HasValue && p.Value == 1)
                        return RM(false, "Snapshots disabled by policy (forced OFF).", "Ảnh chụp bị tắt bởi policy (ép TẮT).");
                    if (p.HasValue && p.Value != 0)
                        return R(ToggleLiveState.Unknown, "Unexpected policy value " + p.Value + ".", "Giá trị policy bất thường " + p.Value + ".");
                    // Absent/0 = policy allows snapshots. That is the
                    // switch state; it does not prove this PC is Copilot+
                    // or that snapshots are actually being taken.
                    return R(ToggleLiveState.On,
                        "Allowed by policy (ON). Only Copilot+ PCs actually take snapshots; hardware not confirmed here.",
                        "Policy cho phép (BẬT). Chỉ máy Copilot+ mới thật sự chụp; chưa xác nhận phần cứng ở đây.");
                }
                case "taskbar_web_search":
                {
                    int? pol = Dword(true, @"SOFTWARE\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions");
                    if (pol.HasValue && pol.Value == 1) return RM(false, "Managed by policy: forced OFF.", "Bị quản lý bởi policy: ép TẮT.");
                    if (pol.HasValue && pol.Value != 0) return R(ToggleLiveState.Unknown, "Unexpected policy value " + pol.Value + ".", "Giá trị policy bất thường " + pol.Value + ".");
                    int? v = Dword(false, @"SOFTWARE\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions");
                    if (v.HasValue && v.Value == 1) return R(ToggleLiveState.Off, "", "");
                    int? bing = Dword(false, @"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled");
                    if (bing.HasValue && bing.Value == 0) return R(ToggleLiveState.Off, "", "");
                    return R(ToggleLiveState.On, "", "");
                }
                case "start_suggestions":
                {
                    int? v = Dword(false, Adv, "Start_IrisRecommendations");
                    int? sp = Dword(false, Adv, "SystemPaneSuggestionsEnabled");
                    bool off = (v.HasValue && v.Value == 0) || (sp.HasValue && sp.Value == 0);
                    return R(off ? ToggleLiveState.Off : ToggleLiveState.On, "", "");
                }
                case "windows_tips":
                {
                    int? a = Dword(false, Cdm, "SubscribedContent-338389Enabled");
                    int? b = Dword(false, Cdm, "SoftLandingEnabled");
                    bool off = (a.HasValue && a.Value == 0) && (b.HasValue && b.Value == 0);
                    return R(off ? ToggleLiveState.Off : ToggleLiveState.On, "", "");
                }
                case "suggested_content_settings":
                {
                    string[] names = { "SubscribedContent-338393Enabled", "SubscribedContent-338694Enabled", "SubscribedContent-353696Enabled" };
                    bool allOff = true;
                    foreach (string n in names) { int? v = Dword(false, Cdm, n); if (!v.HasValue || v.Value != 0) allOff = false; }
                    return R(allOff ? ToggleLiveState.Off : ToggleLiveState.On, "", "");
                }
                case "startup_apps":
                {
                    int count = CountRunEntries();
                    return R(ToggleLiveState.Unknown,
                        count + " Run-key startup entries (see Apps & Startup > Startup Apps).",
                        count + " mục khởi động Run-key (xem tab Startup).");
                }
                case "power_high_performance":
                    return ActiveSchemeIs("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
                case "ultimate_performance":
                    return ReadUltimate();
                case "defender_realtime": return ReadDefender();
                case "defender_exclusions": return ReadExclusions();
                case "remote_desktop":
                {
                    if (Edition.IndexOf("Core", StringComparison.OrdinalIgnoreCase) >= 0)
                        return R(ToggleLiveState.Unsupported, "Home edition cannot host RDP.", "Bản Home không làm host RDP được.");
                    int? pol = Dword(true, @"SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services", "fDenyTSConnections");
                    if (pol.HasValue && (pol.Value == 0 || pol.Value == 1))
                        return RM(pol.Value == 0,
                            "Managed by policy: forced " + (pol.Value == 0 ? "ON" : "OFF") + ". " + RdpServiceDetailEn(),
                            "Bị quản lý bởi policy: ép " + (pol.Value == 0 ? "BẬT" : "TẮT") + ". " + RdpServiceDetailVn());
                    if (pol.HasValue)
                        return R(ToggleLiveState.Unknown, "Unexpected policy value " + pol.Value + ".", "Giá trị policy bất thường " + pol.Value + ".");
                    int? v = Dword(true, @"SYSTEM\CurrentControlSet\Control\Terminal Server", "fDenyTSConnections");
                    if (!v.HasValue) return R(ToggleLiveState.Unknown, "", "");
                    bool rdpOn = v.Value == 0;
                    return R(rdpOn ? ToggleLiveState.On : ToggleLiveState.Off,
                        (rdpOn ? "Connections allowed. " : "Connections denied. ") + RdpServiceDetailEn(),
                        (rdpOn ? "Cho phép kết nối. " : "Chặn kết nối. ") + RdpServiceDetailVn());
                }
                case "network_discovery": return ReadFirewallGroup("Network Discovery", "-32752");
                case "file_printer_sharing": return ReadFirewallGroup("File and Printer Sharing", "-28502");
                case "windows_sandbox": return ReadOptionalFeature("Containers-DisposableClientVM");
                case "hyper_v": return ReadOptionalFeature("Microsoft-Hyper-V-All");
                case "wsl": return ReadOptionalFeature("Microsoft-Windows-Subsystem-Linux");
                case "pause_updates":
                {
                    string expiry = Str(true, @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PauseUpdatesExpiryTime");
                    DateTime until;
                    if (!string.IsNullOrEmpty(expiry) && DateTime.TryParse(expiry, CultureInfo.InvariantCulture,
                            DateTimeStyles.RoundtripKind, out until) && until > DateTime.UtcNow)
                        return R(ToggleLiveState.On, "Paused until " + until.ToLocalTime().ToString("yyyy-MM-dd HH:mm") + ".",
                                 "Tạm dừng đến " + until.ToLocalTime().ToString("yyyy-MM-dd HH:mm") + ".");
                    return R(ToggleLiveState.Off, "", "");
                }
                case "metered_connection":
                    return R(ToggleLiveState.Unknown, "Per-network setting; open Settings > Network.", "Cài đặt theo từng mạng; mở Settings > Network.");
                case "update_auto_restart":
                {
                    int? p = Dword(true, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoRebootWithLoggedOnUsers");
                    if (p.HasValue && p.Value == 1)
                        return RM(false, "Policy: no auto-restart with logged-on users (forced OFF).", "Policy: không tự khởi động lại khi có người đăng nhập (ép TẮT).");
                    if (p.HasValue && p.Value != 0)
                        return R(ToggleLiveState.Unknown, "Unexpected policy value " + p.Value + ".", "Giá trị policy bất thường " + p.Value + ".");
                    return R(ToggleLiveState.On, "Auto-restart not blocked by policy.", "Tự khởi động lại không bị policy chặn.");
                }
                case "storage_sense":
                {
                    int? pol = Dword(true, @"SOFTWARE\Policies\Microsoft\Windows\StorageSense", "AllowStorageSenseGlobal");
                    if (pol.HasValue && (pol.Value == 0 || pol.Value == 1))
                        return RM(pol.Value == 1, "Managed by policy: forced " + (pol.Value == 1 ? "ON" : "OFF") + ".",
                            "Bị quản lý bởi policy: ép " + (pol.Value == 1 ? "BẬT" : "TẮT") + ".");
                    if (pol.HasValue) return R(ToggleLiveState.Unknown, "Unexpected policy value " + pol.Value + ".", "Giá trị policy bất thường " + pol.Value + ".");
                    int? v = Dword(false, @"Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy", "01");
                    if (!v.HasValue) return R(ToggleLiveState.Off, "Windows default off.", "Mặc định Windows tắt.");
                    return R(v.Value == 1 ? ToggleLiveState.On : ToggleLiveState.Off, "", "");
                }
                case "onedrive_startup":
                {
                    string run = Str(false, @"Software\Microsoft\Windows\CurrentVersion\Run", "OneDrive");
                    if (string.IsNullOrEmpty(run))
                        return R(ToggleLiveState.Off, "No OneDrive Run entry.", "Không có mục Run OneDrive.");
                    byte[] approved = null;
                    try
                    {
                        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(
                            @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"))
                            if (k != null) approved = k.GetValue("OneDrive") as byte[];
                    }
                    catch { }
                    if (approved != null && approved.Length > 0 && approved[0] == 3)
                        return R(ToggleLiveState.Off, "Disabled in Startup apps.", "Đã tắt trong Startup apps.");
                    return R(ToggleLiveState.On, "", "");
                }
                default:
                    return R(ToggleLiveState.Unknown, "", "");
            }
        }

        static int CountRunEntries()
        {
            int count = 0;
            string[] paths = { @"Software\Microsoft\Windows\CurrentVersion\Run" };
            foreach (bool machine in new[] { false, true })
                foreach (string path in paths)
                    try
                    {
                        using (RegistryKey root = machine ? Registry.LocalMachine : Registry.CurrentUser)
                        using (RegistryKey k = root.OpenSubKey(path))
                            if (k != null) count += k.GetValueNames().Length;
                    }
                    catch { }
            return count;
        }

        static string RunCapture(string exe, string args)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false, RedirectStandardOutput = true,
                    RedirectStandardError = true, CreateNoWindow = true
                };
                using (Process p = Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    if (!p.WaitForExit(15000)) { try { p.Kill(); } catch { } return ""; }
                    return output ?? "";
                }
            }
            catch { return ""; }
        }

        static ToggleReading ActiveSchemeIs(string guid)
        {
            string output = RunCapture("powercfg.exe", "/getactivescheme");
            if (string.IsNullOrEmpty(output)) return R(ToggleLiveState.Unknown, "", "");
            bool active = output.IndexOf(guid, StringComparison.OrdinalIgnoreCase) >= 0;
            return R(active ? ToggleLiveState.On : ToggleLiveState.Off,
                active ? "Active scheme." : "Another scheme is active.",
                active ? "Scheme đang dùng." : "Scheme khác đang dùng.");
        }

        static ToggleReading ReadDefender()
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    @"root\Microsoft\Windows\Defender", "SELECT RealTimeProtectionEnabled, IsTamperProtected FROM MSFT_MpComputerStatus"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject mo in results)
                    {
                        bool on = Convert.ToBoolean(mo["RealTimeProtectionEnabled"]);
                        bool tamper = false;
                        try { tamper = Convert.ToBoolean(mo["IsTamperProtected"]); } catch { }
                        return R(on ? ToggleLiveState.On : ToggleLiveState.Off,
                            "Tamper Protection " + (tamper ? "ON" : "off") + ". Change in Windows Security.",
                            "Tamper Protection " + (tamper ? "BẬT" : "tắt") + ". Thay đổi trong Windows Security.");
                    }
                }
            }
            catch { }
            return R(ToggleLiveState.Unknown, "Could not query Defender status.", "Không truy vấn được trạng thái Defender.");
        }

        static ToggleReading ReadExclusions()
        {
            int count = 0;
            foreach (string sub in new[] { "Paths", "Extensions", "Processes" })
                try
                {
                    using (RegistryKey k = Registry.LocalMachine.OpenSubKey(
                        @"SOFTWARE\Microsoft\Windows Defender\Exclusions\" + sub))
                        if (k != null) count += k.GetValueNames().Length;
                }
                catch { }
            return R(count > 0 ? ToggleLiveState.On : ToggleLiveState.Off,
                count + " exclusion entries readable (review in Windows Security).",
                count + " mục loại trừ đọc được (kiểm tra trong Windows Security).");
        }

        static ToggleReading ReadOptionalFeature(string feature)
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT InstallState FROM Win32_OptionalFeature WHERE Name = '" + feature + "'"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject mo in results)
                    {
                        int state = Convert.ToInt32(mo["InstallState"]);
                        // 1=Enabled, 2=Disabled, 3=Absent
                        if (state == 1) return R(ToggleLiveState.On, "Feature enabled.", "Feature đã bật.");
                        if (state == 2) return R(ToggleLiveState.Off, "Feature disabled (status only).", "Feature đã tắt (chỉ trạng thái).");
                        return R(ToggleLiveState.Unsupported, "Feature absent on this edition.", "Feature không có trên edition này.");
                    }
                }
                return R(ToggleLiveState.Unsupported, "Feature not found on this edition.", "Không thấy feature trên edition này.");
            }
            catch
            {
                return R(ToggleLiveState.Unknown, "Could not query optional feature.", "Không truy vấn được optional feature.");
            }
        }

        // Firewall rule groups via COM HNetCfg.FwPolicy2; grouping may be an
        // English name or a @FirewallAPI.dll,-<id> resource string.
        static List<object> FirewallRules(string englishGroup, string resourceId)
        {
            List<object> matched = new List<object>();
            try
            {
                Type type = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
                if (type == null) return matched;
                object policy = Activator.CreateInstance(type);
                object rules = type.InvokeMember("Rules", System.Reflection.BindingFlags.GetProperty, null, policy, null);
                System.Collections.IEnumerable enumerable = rules as System.Collections.IEnumerable;
                if (enumerable == null) return matched;
                foreach (object rule in enumerable)
                {
                    Type rt = rule.GetType();
                    string grouping = Convert.ToString(rt.InvokeMember("Grouping",
                        System.Reflection.BindingFlags.GetProperty, null, rule, null));
                    if (grouping != null && (grouping.IndexOf(englishGroup, StringComparison.OrdinalIgnoreCase) >= 0
                        || grouping.IndexOf(resourceId, StringComparison.OrdinalIgnoreCase) >= 0))
                        matched.Add(rule);
                }
            }
            catch { }
            return matched;
        }

        static ToggleReading ReadFirewallGroup(string group, string resourceId)
        {
            List<object> rules = FirewallRules(group, resourceId);
            if (rules.Count == 0)
                return R(ToggleLiveState.Unknown, "Firewall group not found (localized name?).", "Không thấy nhóm firewall (tên bản địa hóa?).");
            int enabled = 0; int enabledPublicOnly = 0; int enabledPrivateDomain = 0;
            foreach (object rule in rules)
            {
                try
                {
                    bool on = Convert.ToBoolean(rule.GetType().InvokeMember("Enabled",
                        System.Reflection.BindingFlags.GetProperty, null, rule, null));
                    if (!on) continue;
                    enabled++;
                    int profiles = RuleProfiles(rule);
                    // NET_FW_PROFILE2: Domain=1, Private=2, Public=4, All=2147483647.
                    if (profiles == int.MaxValue || (profiles & 3) != 0) enabledPrivateDomain++;
                    else if ((profiles & 4) != 0) enabledPublicOnly++;
                }
                catch { }
            }
            if (enabled == 0) return R(ToggleLiveState.Off, rules.Count + " rules, all disabled.", rules.Count + " rule, đều tắt.");
            if (enabledPrivateDomain == 0 && enabledPublicOnly > 0)
                return R(ToggleLiveState.On,
                    "WARNING: only Public-profile rules are enabled (" + enabled + "/" + rules.Count + "). Turn OFF here, then ON to enable Private/Domain only.",
                    "CẢNH BÁO: chỉ rule profile Public đang bật (" + enabled + "/" + rules.Count + "). Tắt tại đây rồi bật lại để chỉ bật Private/Domain.");
            return R(ToggleLiveState.On,
                enabled + "/" + rules.Count + " rules enabled (Private/Domain; Public profile is never enabled by this app).",
                enabled + "/" + rules.Count + " rule đã bật (Private/Domain; ứng dụng không bao giờ bật profile Public).");
        }

        static bool SetFirewallGroup(string group, string resourceId, bool enable)
        {
            List<object> rules = FirewallRules(group, resourceId);
            if (rules.Count == 0) return false;
            bool ok = true; int changed = 0;
            foreach (object rule in rules)
            {
                try
                {
                    if (enable)
                    {
                        int profiles = RuleProfiles(rule);
                        // Never enable Public-only or All-profile rules:
                        // discovery/sharing on public networks is the
                        // dangerous case this toggle must not create.
                        if (profiles == int.MaxValue || (profiles & 3) == 0) continue;
                    }
                    rule.GetType().InvokeMember("Enabled", System.Reflection.BindingFlags.SetProperty,
                        null, rule, new object[] { enable });
                    changed++;
                }
                catch { ok = false; }
            }
            return ok && changed > 0;
        }

        static int RuleProfiles(object rule)
        {
            try
            {
                return Convert.ToInt32(rule.GetType().InvokeMember("Profiles",
                    System.Reflection.BindingFlags.GetProperty, null, rule, null));
            }
            catch { return 0; }
        }

        static string RdpServiceDetailEn()
        {
            try
            {
                using (System.ServiceProcess.ServiceController sc =
                    new System.ServiceProcess.ServiceController("TermService"))
                    return "Remote Desktop Service (TermService): " + sc.Status + ".";
            }
            catch { return "Remote Desktop Service (TermService) status could not be read."; }
        }
        static string RdpServiceDetailVn()
        {
            try
            {
                using (System.ServiceProcess.ServiceController sc =
                    new System.ServiceProcess.ServiceController("TermService"))
                    return "Dịch vụ Remote Desktop (TermService): " + sc.Status + ".";
            }
            catch { return "Không đọc được trạng thái dịch vụ Remote Desktop (TermService)."; }
        }

        // Prior power scheme is remembered (per toggle) before switching
        // ON, so OFF restores the user's previous plan instead of
        // destroying it by forcing Balanced.
        const string PowerPriorKey = @"Software\AIO_Helpdesk\PowerPriorScheme";
        static string ActiveSchemeGuid()
        {
            return ExtractGuid(RunCapture("powercfg.exe", "/getactivescheme"));
        }
        static void RememberPriorScheme(string id)
        {
            string active = ActiveSchemeGuid();
            if (string.IsNullOrEmpty(active)) return;
            SetString(false, PowerPriorKey, id, active);
        }
        static bool RestorePriorScheme(string id, out string message)
        {
            message = "";
            string prior = Str(false, PowerPriorKey, id);
            string target = !string.IsNullOrEmpty(prior) && ExtractGuid(prior) != null
                ? ExtractGuid(prior) : "381b4222-f694-41f0-9685-ff5bb260df2e";
            RunCapture("powercfg.exe", "/setactive " + target);
            bool ok = string.Equals(ActiveSchemeGuid(), target, StringComparison.OrdinalIgnoreCase);
            if (ok && string.IsNullOrEmpty(prior))
                message = "No previous plan was recorded by this app, so Balanced was activated. Pick another plan in Windows Settings if needed.";
            else if (ok)
                message = "Previous power plan restored (" + target + ").";
            else
                message = "Could not activate the previous power plan (" + target + "); it may have been deleted.";
            return ok;
        }
        // Existing Ultimate Performance scheme (template or a duplicate
        // created earlier). Reusing it prevents a new duplicate scheme
        // on every ON, and reading must accept the duplicate's GUID.
        static string FindUltimateSchemeGuid()
        {
            string list = RunCapture("powercfg.exe", "/list");
            if (string.IsNullOrEmpty(list)) return null;
            string found = null;
            foreach (string line in list.Split('\n'))
            {
                string guid = ExtractGuid(line);
                if (guid == null) continue;
                if (string.Equals(guid, "e9a42b02-d5df-448d-aa00-03f14749eb61", StringComparison.OrdinalIgnoreCase))
                    return guid;
                if (line.IndexOf("Ultimate Performance", StringComparison.OrdinalIgnoreCase) >= 0)
                    found = guid;
            }
            return found;
        }
        static ToggleReading ReadUltimate()
        {
            string active = ActiveSchemeGuid();
            if (string.IsNullOrEmpty(active)) return R(ToggleLiveState.Unknown, "", "");
            string ultimate = FindUltimateSchemeGuid();
            bool on = ultimate != null && string.Equals(active, ultimate, StringComparison.OrdinalIgnoreCase);
            return R(on ? ToggleLiveState.On : ToggleLiveState.Off,
                on ? "Ultimate Performance scheme is active." :
                     ultimate == null ? "Scheme not created yet; another plan is active." : "Another scheme is active.",
                on ? "Scheme Ultimate Performance đang dùng." :
                     ultimate == null ? "Chưa tạo scheme; kế hoạch khác đang dùng." : "Scheme khác đang dùng.");
        }

        public static bool Apply(ToggleDefinition d, bool on, out string message)
        {
            message = "";
            if (d.GuidanceOnly)
            {
                message = "Guidance only; not changed by the app.";
                return false;
            }
            try
            {
                bool ok = ApplyCore(d, on, out message);
                if (!ok) return false;
                ToggleReading after = Read(d);
                // Managed only verifies when policy forces the wanted
                // direction; accepting it for both ON and OFF was a
                // fake-success bug.
                bool matches = after.State == ToggleLiveState.Managed
                    ? after.ForcedOn.HasValue && after.ForcedOn.Value == on
                    : on ? after.State == ToggleLiveState.On
                         : after.State == ToggleLiveState.Off;
                if (!matches)
                {
                    message = "Written, but re-reading Windows shows " + after.State +
                        (after.State == ToggleLiveState.Managed
                            ? " (forced " + (after.ForcedOn.HasValue ? (after.ForcedOn.Value ? "ON" : "OFF") : "unknown direction") + ")"
                            : string.Empty) +
                        ". The change was NOT verified; a restart/sign-out may be required, or policy overrides it.";
                    AppLog.Warn("toggle", "Verify mismatch " + d.Id + " wanted " + on + " read " + after.State);
                    return false;
                }
                if (string.IsNullOrEmpty(message))
                    message = SelfVerifyNote(d.Id);
                AppLog.Info("toggle", d.Id + " set " + (on ? "ON" : "OFF") + ", verified " + after.State);
                return true;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                AppLog.Warn("toggle", "Apply failed " + d.Id + ": " + ex.Message);
                return false;
            }
        }

        // Some toggles can only re-read the same registry value that was
        // written. That verifies the write, not that Windows applied the
        // effect (restart, driver support, per-app overrides...). Say so.
        static string SelfVerifyNote(string id)
        {
            switch (id)
            {
                case "background_apps":
                    return "Registry value verified. Windows 11 applies background access per-app, so individual apps may still differ in Settings.";
                case "hags":
                    return "Registry value verified. HAGS takes effect only after a restart and only with a supported GPU/driver; check Settings > Display > Graphics after restarting.";
                case "fast_startup":
                    return "Registry value verified. Fast Startup also needs hibernation enabled (hiberfil.sys); if hibernation is off this has no effect.";
                case "visual_effects":
                    return "Preset value verified. Windows may keep per-effect choices until Explorer restarts/sign-out; check System Properties > Performance if nothing changed.";
                case "taskbar_web_search":
                    return "Registry values verified. Search may need an Explorer restart/sign-out before web results disappear/appear.";
                case "pause_updates":
                    return "Pause expiry verified in the registry. Windows Update may still finish already-downloaded updates; check Settings > Windows Update.";
                case "desktop_watermark_hide":
                    // Explorer restart prompt (never forced): the shell
                    // reads PaintDesktopVersion at start, so prompt the
                    // owner to restart Explorer or sign out/in.
                    return OptionsHelper.CurrentOptions != null &&
                        OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN
                        ? "Đã kiểm tra giá trị registry. Hãy khởi động lại Explorer (hoặc đăng xuất/đăng nhập) để thấy thay đổi - ứng dụng không tự ép khởi động lại. Chỉ là hình thức: không kích hoạt Windows và có thể không xóa được thông báo 'Activate Windows'."
                        : "Registry value verified. Restart Explorer (or sign out/in) to see the change - the app does not force an Explorer restart. Cosmetic only: this does not activate Windows and may not remove the 'Activate Windows' notice.";
                case "storage_sense":
                    return "Registry value verified. Storage Sense runs on its own schedule/cadence, not immediately.";
                default:
                    return "Verified by re-reading Windows state.";
            }
        }

        static bool ApplyCore(ToggleDefinition d, bool on, out string message)
        {
            message = "";
            Spec spec;
            if (Specs.TryGetValue(d.Id, out spec))
            {
                bool ok = SetDword(spec.Machine, spec.Path, spec.Name, on ? spec.On : spec.Off);
                if (ok && d.Id == "game_dvr")
                {
                    SetDword(false, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", on ? 1 : 0);
                }
                if (!ok) message = "Registry write failed (admin rights?).";
                return ok;
            }

            switch (d.Id)
            {
                case "consumer_features":
                    if (Edition.IndexOf("Enterprise", StringComparison.OrdinalIgnoreCase) < 0
                        && Edition.IndexOf("Education", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        message = "Not applied: DisableWindowsConsumerFeatures is Enterprise/Education-only and this edition (" + Edition + ") ignores it.";
                        return false;
                    }
                    return on
                        ? DeleteValue(true, @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures")
                        : SetDword(true, @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures", 1);
                case "windows_recall":
                    return on
                        ? DeleteValue(true, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis")
                        : SetDword(true, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1);
                case "taskbar_web_search":
                {
                    bool a = SetDword(false, @"SOFTWARE\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", on ? 0 : 1);
                    bool b = SetDword(false, @"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", on ? 1 : 0);
                    return a && b;
                }
                case "start_suggestions":
                    return SetDword(false, Adv, "Start_IrisRecommendations", on ? 1 : 0)
                        && SetDword(false, Adv, "SystemPaneSuggestionsEnabled", on ? 1 : 0);
                case "windows_tips":
                    return SetDword(false, Cdm, "SubscribedContent-338389Enabled", on ? 1 : 0)
                        && SetDword(false, Cdm, "SoftLandingEnabled", on ? 1 : 0);
                case "suggested_content_settings":
                {
                    bool ok = true;
                    foreach (string n in new[] { "SubscribedContent-338393Enabled", "SubscribedContent-338694Enabled", "SubscribedContent-353696Enabled" })
                        ok = SetDword(false, Cdm, n, on ? 1 : 0) && ok;
                    return ok;
                }
                case "power_high_performance":
                {
                    if (!on) return RestorePriorScheme(d.Id, out message);
                    RememberPriorScheme(d.Id);
                    RunCapture("powercfg.exe", "/setactive 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
                    bool okHp = ActiveSchemeIs("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c").State == ToggleLiveState.On;
                    if (!okHp) message = "High Performance scheme could not be activated (it may not exist on this PC).";
                    return okHp;
                }
                case "ultimate_performance":
                {
                    if (!on) return RestorePriorScheme(d.Id, out message);
                    RememberPriorScheme(d.Id);
                    string guid = FindUltimateSchemeGuid();
                    if (string.IsNullOrEmpty(guid))
                    {
                        string output = RunCapture("powercfg.exe", "-duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61");
                        guid = ExtractGuid(output);
                    }
                    if (string.IsNullOrEmpty(guid)) { message = "powercfg did not return a scheme GUID."; return false; }
                    RunCapture("powercfg.exe", "/setactive " + guid);
                    bool okUp = string.Equals(ActiveSchemeGuid(), guid, StringComparison.OrdinalIgnoreCase);
                    if (!okUp) message = "Ultimate Performance scheme exists (" + guid + ") but could not be activated.";
                    return okUp;
                }
                case "remote_desktop":
                {
                    bool ok = SetDword(true, @"SYSTEM\CurrentControlSet\Control\Terminal Server", "fDenyTSConnections", on ? 0 : 1);
                    if (!ok) { message = "Registry write failed (admin rights?)."; return false; }
                    bool firewallOk = SetFirewallGroup("Remote Desktop", "-28752", on);
                    if (!firewallOk)
                    {
                        message = "RDP registry value was set, but the Remote Desktop firewall group could not be " +
                            (on ? "enabled (Private/Domain rules)" : "disabled") +
                            ", so this is only partially applied. Check Windows Defender Firewall.";
                        return false;
                    }
                    if (on)
                    {
                        try
                        {
                            using (System.ServiceProcess.ServiceController sc =
                                new System.ServiceProcess.ServiceController("TermService"))
                            {
                                if (sc.Status != System.ServiceProcess.ServiceControllerStatus.Running)
                                {
                                    sc.Start();
                                    sc.WaitForStatus(System.ServiceProcess.ServiceControllerStatus.Running,
                                        TimeSpan.FromSeconds(10));
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            message = "RDP + firewall set, but Remote Desktop Service (TermService) could not be started: " +
                                ex.Message + " A restart may be required.";
                            return false;
                        }
                    }
                    return true;
                }
                case "network_discovery":
                    if (!SetFirewallGroup("Network Discovery", "-32752", on)) { message = "Firewall group not found."; return false; }
                    return true;
                case "file_printer_sharing":
                    if (!SetFirewallGroup("File and Printer Sharing", "-28502", on)) { message = "Firewall group not found."; return false; }
                    return true;
                case "pause_updates":
                {
                    const string path = @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings";
                    if (!on)
                    {
                        bool ok = true;
                        foreach (string n in new[] { "PauseFeatureUpdatesStartTime", "PauseFeatureUpdatesEndTime",
                            "PauseQualityUpdatesStartTime", "PauseQualityUpdatesEndTime", "PauseUpdatesExpiryTime" })
                            ok = DeleteValue(true, path, n) && ok;
                        return ok;
                    }
                    DateTime start = DateTime.UtcNow;
                    DateTime end = start.AddDays(7);
                    bool ok2 = true;
                    ok2 = SetString(true, path, "PauseFeatureUpdatesStartTime", Iso(start)) && ok2;
                    ok2 = SetString(true, path, "PauseFeatureUpdatesEndTime", Iso(end)) && ok2;
                    ok2 = SetString(true, path, "PauseQualityUpdatesStartTime", Iso(start)) && ok2;
                    ok2 = SetString(true, path, "PauseQualityUpdatesEndTime", Iso(end)) && ok2;
                    ok2 = SetString(true, path, "PauseUpdatesExpiryTime", Iso(end)) && ok2;
                    return ok2;
                }
                case "update_auto_restart":
                    return on
                        ? DeleteValue(true, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoRebootWithLoggedOnUsers")
                        : SetDword(true, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoRebootWithLoggedOnUsers", 1);
                case "storage_sense":
                    return SetDword(false, @"Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy", "01", on ? 1 : 0);
                case "onedrive_startup":
                {
                    string run = Str(false, @"Software\Microsoft\Windows\CurrentVersion\Run", "OneDrive");
                    if (string.IsNullOrEmpty(run)) { message = "OneDrive Run entry not found."; return false; }
                    try
                    {
                        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(
                            @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"))
                        {
                            byte[] data = new byte[12];
                            data[0] = on ? (byte)2 : (byte)3;
                            k.SetValue("OneDrive", data, RegistryValueKind.Binary);
                            return true;
                        }
                    }
                    catch { return false; }
                }
                default:
                    message = "No apply mechanism for " + d.Id + ".";
                    return false;
            }
        }

        static string Iso(DateTime utc)
        { return utc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture); }

        static bool SetString(bool machine, string path, string name, string value)
        {
            try
            {
                using (RegistryKey root = machine ? Registry.LocalMachine : Registry.CurrentUser)
                using (RegistryKey key = root.CreateSubKey(path))
                {
                    if (key == null) return false;
                    key.SetValue(name, value, RegistryValueKind.String);
                    return true;
                }
            }
            catch { return false; }
        }

        static string ExtractGuid(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(text,
                "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
            return m.Success ? m.Value : null;
        }
    }
}
