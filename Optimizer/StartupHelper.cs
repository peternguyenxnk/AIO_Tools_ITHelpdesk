using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;

namespace Optimizer {
    internal static class StartupHelper {
        internal static readonly string LocalMachineRun = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
        internal static readonly string LocalMachineRunOnce = "Software\\Microsoft\\Windows\\CurrentVersion\\RunOnce";
        internal static readonly string LocalMachineRunWoW = "Software\\Wow6432Node\\Microsoft\\Windows\\CurrentVersion\\Run";
        internal static readonly string LocalMachineRunOnceWow = "Software\\Wow6432Node\\Microsoft\\Windows\\CurrentVersion\\RunOnce";
        internal static readonly string CurrentUserRun = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
        internal static readonly string CurrentUserRunOnce = "Software\\Microsoft\\Windows\\CurrentVersion\\RunOnce";

        internal static readonly string LocalMachineStartupFolder = CleanHelper.ProgramData + "\\Microsoft\\Windows\\Start Menu\\Programs\\Startup";
        internal static readonly string CurrentUserStartupFolder = CleanHelper.ProfileAppDataRoaming + "\\Microsoft\\Windows\\Start Menu\\Programs\\Startup";

        private static void GetRegistryStartupItemsHelper(ref List<StartupItem> list, StartupItemLocation location, StartupItemType type)
        {
            string keyPath = string.Empty;
            RegistryKey hive = null;

            if (location == StartupItemLocation.HKLM)
            {
                hive = Registry.LocalMachine;

                if (type == StartupItemType.Run)
                {
                    keyPath = LocalMachineRun;
                }
                else if (type == StartupItemType.RunOnce)
                {
                    keyPath = LocalMachineRunOnce;
                }
            }
            else if (location == StartupItemLocation.HKLMWoW)
            {
                hive = Registry.LocalMachine;

                if (type == StartupItemType.Run)
                {
                    keyPath = LocalMachineRunWoW;
                }
                else if (type == StartupItemType.RunOnce)
                {
                    keyPath = LocalMachineRunOnceWow;
                }
            }
            else if (location == StartupItemLocation.HKCU)
            {
                hive = Registry.CurrentUser;

                if (type == StartupItemType.Run)
                {
                    keyPath = CurrentUserRun;
                }
                else if (type == StartupItemType.RunOnce)
                {
                    keyPath = CurrentUserRunOnce;
                }
            }

            if (hive != null)
            {
                try
                {
                    using (RegistryKey key = hive.OpenSubKey(keyPath, false))
                    {
                        if (key == null) return;

                        string[] valueNames = key.GetValueNames();

                        foreach (string x in valueNames)
                        {
                            try
                            {
                                RegistryStartupItem item = new RegistryStartupItem();
                                item.Name = x;
                                item.FileLocation = Convert.ToString(key.GetValue(x));
                                item.Hive = location == StartupItemLocation.HKCU
                                    ? RegistryHive.CurrentUser
                                    : RegistryHive.LocalMachine;
                                item.RegistrySubKey = keyPath;
                                item.RegistryLocation = location;
                                item.StartupType = type;

                                list.Add(item);
                            }
                            catch (Exception ex)
                            {
                                Logger.LogError("Utilities.GetRegistryStartupItemsHelper", ex.Message, ex.StackTrace);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Logger.LogError("Utilities.GetRegistryStartupItemsHelper", ex.Message, ex.StackTrace);
                }
            }
        }

        private static void GetFolderStartupItemsHelper(ref List<StartupItem> list, IEnumerable<string> files, IEnumerable<string> shortcuts, StartupItemLocation folderOrigin)
        {
            foreach (string file in files)
            {
                try
                {
                    FolderStartupItem item = new FolderStartupItem();
                    item.Name = Path.GetFileNameWithoutExtension(file);
                    item.FileLocation = file;
                    item.Shortcut = file;
                    item.RegistryLocation = folderOrigin;

                    list.Add(item);
                }
                catch (Exception ex)
                {
                    Logger.LogError("Utilities.GetFolderStartupItemsHelper", ex.Message, ex.StackTrace);
                }
            }

            foreach (string shortcut in shortcuts)
            {
                try
                {
                    FolderStartupItem item = new FolderStartupItem();
                    item.Name = Path.GetFileNameWithoutExtension(shortcut);
                    item.FileLocation = Utilities.GetShortcutTargetFile(shortcut);
                    item.Shortcut = shortcut;
                    item.RegistryLocation = folderOrigin;

                    list.Add(item);
                }
                catch (Exception ex)
                {
                    Logger.LogError("Utilities.GetFolderStartupItemsHelper", ex.Message, ex.StackTrace);
                }
            }
        }

        private static void GetFolderStartupItems(ref List<StartupItem> list, string folder, StartupItemLocation origin)
        {
            if (!Directory.Exists(folder)) return;

            List<string> startupFiles = new List<string>();
            List<string> shortcuts = new List<string>();

            // Enumerate each Startup folder once instead of performing separate recursive walks.
            try
            {
                foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                {
                    string extension = Path.GetExtension(file);
                    if (extension == ".exe" || extension == ".bat" || extension == ".cmd")
                    {
                        startupFiles.Add(file);
                    }
                    else if (string.Equals(extension, ".lnk", StringComparison.OrdinalIgnoreCase))
                    {
                        shortcuts.Add(file);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("StartupHelper.GetFolderStartupItems", ex.Message, ex.StackTrace);
            }

            GetFolderStartupItemsHelper(ref list, startupFiles, shortcuts, origin);
        }

        // ------------------------------------------------ estimated impact
        // Honest estimate only: Windows does not give this app a measured
        // per-program boot time / RAM figure for Run-key and Startup-folder
        // entries, so the level below is a rough guess from the program
        // type (known categories) and executable size. It is labelled as
        // an estimate in the UI; "no data" is shown when the file cannot
        // be found. Recommendations are conservative: security, driver
        // and hardware-helper programs are always "keep".
        internal enum StartupImpactLevel { Unknown, Low, Medium, High }
        internal enum StartupAdvice { Keep, KeepSecurityOrDriver, ConsiderDisable, NoData }

        internal sealed class StartupImpact {
            internal StartupImpactLevel Level;
            internal StartupAdvice Advice;
            internal long FileBytes; // 0 = unknown
        }

        static readonly string[] KeepKeywords = {
            "defender", "antivirus", "anti-virus", "firewall", "security", "vpn",
            "password", "bitwarden", "1password", "keepass", "authenticator",
            "realtek", "intel", "nvidia", "amd", "radeon", "logitech", "synaptics",
            "touchpad", "printer", "scanner", "bluetooth", "wireless", "driver",
            "onedrive", "backup", "sync" };
        static readonly string[] HeavyKeywords = {
            "steam", "epicgames", "discord", "spotify", "teams", "zoom", "slack",
            "adobe", "creative cloud", "origin", "battle.net", "riot", "chrome",
            "edge", "firefox", "opera", "brave", "skype", "telegram", "whatsapp" };
        static readonly string[] UpdaterKeywords = {
            "update", "updater", "launcher", "helper", "tray", "agent" };

        static bool ContainsAny(string haystack, string[] needles)
        {
            foreach (string n in needles)
                if (haystack.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        internal static StartupImpact EstimateImpact(StartupItem item)
        {
            StartupImpact impact = new StartupImpact
            {
                Level = StartupImpactLevel.Unknown,
                Advice = StartupAdvice.NoData,
                FileBytes = 0
            };
            if (item == null) return impact;
            string hay = ((item.Name ?? string.Empty) + " " +
                          (item.FileLocation ?? string.Empty));
            string path = StartupIcons.ResolvePath(item);
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    impact.FileBytes = new FileInfo(path).Length;
            }
            catch { impact.FileBytes = 0; }

            bool keep = ContainsAny(hay, KeepKeywords);
            bool heavy = ContainsAny(hay, HeavyKeywords);
            if (impact.FileBytes == 0 && !keep && !heavy) return impact;

            if (heavy || impact.FileBytes >= 80L * 1024 * 1024)
                impact.Level = StartupImpactLevel.High;
            else if (ContainsAny(hay, UpdaterKeywords) ||
                     impact.FileBytes >= 15L * 1024 * 1024)
                impact.Level = StartupImpactLevel.Medium;
            else
                impact.Level = StartupImpactLevel.Low;

            if (keep) impact.Advice = StartupAdvice.KeepSecurityOrDriver;
            else if (impact.Level == StartupImpactLevel.High ||
                     (impact.Level == StartupImpactLevel.Medium && heavy))
                impact.Advice = StartupAdvice.ConsiderDisable;
            else impact.Advice = StartupAdvice.Keep;
            return impact;
        }

        /// <summary>One beginner-friendly line, EN/VI/zh-Hans. Always
        /// says "estimate": no measured boot data is claimed.</summary>
        internal static string ImpactText(StartupImpact impact)
        {
            if (impact == null || impact.Advice == StartupAdvice.NoData)
                return AboutContent.Pick(
                    "Estimated impact: no data (file not found) - keep it unless you recognise it and do not need it at sign-in.",
                    "Mức ảnh hưởng ước tính: chưa có dữ liệu (không tìm thấy file) - hãy giữ, trừ khi bạn nhận ra và không cần nó khi đăng nhập.",
                    "预计影响：无数据（未找到文件）- 除非你认识它且登录时不需要，否则请保留。");
            string level = impact.Level == StartupImpactLevel.High
                ? AboutContent.Pick("High", "Cao", "高")
                : impact.Level == StartupImpactLevel.Medium
                    ? AboutContent.Pick("Medium", "Trung bình", "中")
                    : AboutContent.Pick("Low", "Thấp", "低");
            string advice;
            switch (impact.Advice)
            {
                case StartupAdvice.KeepSecurityOrDriver:
                    advice = AboutContent.Pick(
                        "Keep - looks like security, driver or hardware software; disabling can break protection or devices.",
                        "Nên giữ - có vẻ là phần mềm bảo mật, driver hoặc phần cứng; tắt có thể làm mất bảo vệ hoặc thiết bị không hoạt động.",
                        "建议保留 - 似乎是安全、驱动或硬件软件；禁用可能影响防护或设备。");
                    break;
                case StartupAdvice.ConsiderDisable:
                    advice = AboutContent.Pick(
                        "You can turn this off if you do not need it right at sign-in; the app still opens normally later. This can make sign-in feel faster.",
                        "Bạn có thể tắt nếu không cần ngay khi đăng nhập; ứng dụng vẫn mở bình thường sau đó. Việc này có thể giúp đăng nhập nhanh hơn.",
                        "如果登录时不需要，可以关闭它；之后仍可正常打开应用。这样登录可能更快。");
                    break;
                default:
                    advice = AboutContent.Pick(
                        "Keep - small effect on sign-in.",
                        "Nên giữ - ảnh hưởng nhỏ khi đăng nhập.",
                        "建议保留 - 对登录影响较小。");
                    break;
            }
            return AboutContent.Pick("Estimated impact: ", "Mức ảnh hưởng ước tính: ", "预计影响：") +
                   level + " · " + advice + " " +
                   AboutContent.Pick("(rough estimate from program type/size, not a measured boot time)",
                       "(ước tính thô theo loại/kích thước chương trình, không phải thời gian khởi động đo được)",
                       "（根据程序类型/大小粗略估计，并非实测启动时间）");
        }

        internal static List<StartupItem> GetStartupItems()
        {
            List<StartupItem> startupItems = new List<StartupItem>();

            GetRegistryStartupItemsHelper(ref startupItems, StartupItemLocation.HKLM, StartupItemType.Run);
            GetRegistryStartupItemsHelper(ref startupItems, StartupItemLocation.HKLM, StartupItemType.RunOnce);

            GetRegistryStartupItemsHelper(ref startupItems, StartupItemLocation.HKCU, StartupItemType.Run);
            GetRegistryStartupItemsHelper(ref startupItems, StartupItemLocation.HKCU, StartupItemType.RunOnce);

            if (Environment.Is64BitOperatingSystem)
            {
                GetRegistryStartupItemsHelper(ref startupItems, StartupItemLocation.HKLMWoW, StartupItemType.Run);
                GetRegistryStartupItemsHelper(ref startupItems, StartupItemLocation.HKLMWoW, StartupItemType.RunOnce);
            }

            GetFolderStartupItems(ref startupItems, CurrentUserStartupFolder, StartupItemLocation.CUStartupFolder);
            GetFolderStartupItems(ref startupItems, LocalMachineStartupFolder, StartupItemLocation.LMStartupFolder);

            foreach (StartupItem item in startupItems) StartupApproval.Refresh(item);

            return startupItems;
        }
    }
}
