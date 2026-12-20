using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace Optimizer {
    /// <summary>Supplementary batch C helpers: Autoruns-lite collection
    /// and reversible toggling, Wi-Fi channel congestion analysis, and
    /// an honest limited file search. Pure logic (congestion scoring,
    /// name matching, protection rules) is separated from Windows API
    /// access so the core tests can exercise it without a live system.
    /// Everything here is read-only except AutorunsToggle, which only
    /// flips reversible state after a backup line is written and never
    /// touches protected (system/security/driver) entries.</summary>
    internal static class SuppCHelpers {

        // ---------------- Autoruns-lite ----------------

        internal enum AutorunCategory { RunKeys, StartupFolders, Services, ScheduledTasks, Drivers, BrowserHelpers }

        internal sealed class AutorunEntry {
            internal AutorunCategory Category;
            internal string Name;
            internal string Command;
            internal string Location;
            internal bool Enabled = true;
            internal bool CanToggle;
            internal string ProtectedReason; // null when toggleable
            internal string ToggleKey;       // internal id used by Toggle()
        }

        static readonly string[] ProtectedWords = {
            "defender", "security", "antivirus", "firewall", "credential",
            "lsass", "winlogon", "explorer.exe", "dwm.exe", "ctfmon",
            "audiodg", "spooler", "wlan", "dhcp", "dnscache", "rpcss",
            "eventlog", "plugplay", "power", "profsvc", "sens", "themes",
            "winmgmt", "wuauserv", "bits", "cryptsvc", "trustedinstaller",
            "searchindexer", "sysmain", "securityhealth", "msmpeng",
            "nissrv", "sense", "wdnissvc", "windefend", "mpssvc", "bfe"
        };

        /// <summary>Conservative protection rule (pure, unit-tested):
        /// anything under the Windows directory, or whose name/command
        /// mentions security/system components, is read-only.</summary>
        internal static bool IsProtected(string name, string command)
        {
            string n = (name ?? string.Empty).ToLowerInvariant();
            string c = (command ?? string.Empty).ToLowerInvariant();
            if (c.Contains("\\windows\\system32") || c.Contains("\\windows\\syswow64") ||
                c.Contains("system32\\drivers") || c.StartsWith("system32") ||
                c.Contains("\\windows\\servicing"))
                return true;
            for (int i = 0; i < ProtectedWords.Length; i++)
                if (n.Contains(ProtectedWords[i]) || c.Contains(ProtectedWords[i]))
                    return true;
            return false;
        }

        static AutorunEntry Entry(AutorunCategory cat, string name, string command,
            string location, bool enabled, bool canToggle, string toggleKey)
        {
            bool prot = IsProtected(name, command);
            return new AutorunEntry {
                Category = cat, Name = name ?? string.Empty,
                Command = command ?? string.Empty, Location = location ?? string.Empty,
                Enabled = enabled, CanToggle = canToggle && !prot,
                ProtectedReason = prot ? "protected" : (canToggle ? null : "readonly"),
                ToggleKey = toggleKey
            };
        }

        internal static List<AutorunEntry> Collect(AutorunCategory category)
        {
            switch (category) {
                case AutorunCategory.RunKeys: return CollectRunKeys();
                case AutorunCategory.StartupFolders: return CollectStartupFolders();
                case AutorunCategory.Services: return CollectServices(false);
                case AutorunCategory.Drivers: return CollectServices(true);
                case AutorunCategory.ScheduledTasks: return CollectTasks();
                case AutorunCategory.BrowserHelpers: return CollectBrowserHelpers();
                default: return new List<AutorunEntry>();
            }
        }

        static List<AutorunEntry> CollectRunKeys()
        {
            var list = new List<AutorunEntry>();
            var spots = new[] {
                new[] { "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Run", "Run" },
                new[] { "HKCU", @"Software\Microsoft\Windows\CurrentVersion\RunOnce", "RunOnce" },
                new[] { "HKLM", @"Software\Microsoft\Windows\CurrentVersion\Run", "Run" },
                new[] { "HKLM", @"Software\Microsoft\Windows\CurrentVersion\RunOnce", "RunOnce" },
                new[] { "HKLM", @"Software\Wow6432Node\Microsoft\Windows\CurrentVersion\Run", "Run32" },
                new[] { "HKLM", @"Software\Microsoft\Windows NT\CurrentVersion\Winlogon", "Winlogon" }
            };
            foreach (string[] spot in spots) {
                try {
                    RegistryKey hive = spot[0] == "HKCU" ? Registry.CurrentUser : Registry.LocalMachine;
                    using (RegistryKey key = hive.OpenSubKey(spot[1], false)) {
                        if (key == null) continue;
                        foreach (string valueName in key.GetValueNames()) {
                            if (spot[2] == "Winlogon" &&
                                valueName != "Shell" && valueName != "Userinit") continue;
                            string cmd = Convert.ToString(key.GetValue(valueName), CultureInfo.InvariantCulture);
                            bool once = spot[2] == "RunOnce" || spot[2] == "Winlogon";
                            bool enabled = ReadStartupApproved(spot[0], spot[2], valueName);
                            list.Add(Entry(AutorunCategory.RunKeys, valueName, cmd,
                                spot[0] + "\\" + spot[1], enabled, !once,
                                "reg|" + spot[0] + "|" + spot[2] + "|" + valueName));
                        }
                    }
                } catch { /* one unreadable key never blocks the rest */ }
            }
            return list;
        }

        static bool ReadStartupApproved(string hiveName, string kind, string valueName)
        {
            try {
                RegistryKey hive = hiveName == "HKCU" ? Registry.CurrentUser : Registry.LocalMachine;
                using (RegistryKey key = hive.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\" + kind, false)) {
                    byte[] data = key == null ? null : key.GetValue(valueName) as byte[];
                    if (data == null || data.Length == 0) return true;
                    return (data[0] & 1) == 0;
                }
            } catch { return true; }
        }

        static List<AutorunEntry> CollectStartupFolders()
        {
            var list = new List<AutorunEntry>();
            var folders = new[] {
                new[] { "HKCU", Environment.GetFolderPath(Environment.SpecialFolder.Startup) },
                new[] { "HKLM", Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup) }
            };
            foreach (string[] folder in folders) {
                try {
                    if (string.IsNullOrEmpty(folder[1]) || !Directory.Exists(folder[1])) continue;
                    foreach (string file in Directory.GetFiles(folder[1])) {
                        string name = Path.GetFileName(file);
                        if (string.Equals(name, "desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                        bool enabled = ReadStartupApproved(folder[0], "StartupFolder", name);
                        list.Add(Entry(AutorunCategory.StartupFolders, name, file, folder[1],
                            enabled, true, "reg|" + folder[0] + "|StartupFolder|" + name));
                    }
                } catch { }
            }
            return list;
        }

        // Services and drivers share HKLM\SYSTEM\CurrentControlSet\Services.
        // Type 1/2 = kernel/file-system driver (read-only here);
        // Type 16/32/256 = Win32 service. Start: 0 boot, 1 system,
        // 2 automatic, 3 manual, 4 disabled.
        static List<AutorunEntry> CollectServices(bool drivers)
        {
            var list = new List<AutorunEntry>();
            try {
                using (RegistryKey root = Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Services", false)) {
                    if (root == null) return list;
                    foreach (string name in root.GetSubKeyNames()) {
                        try {
                            using (RegistryKey key = root.OpenSubKey(name, false)) {
                                if (key == null) continue;
                                int type = ToInt(key.GetValue("Type"));
                                int start = ToInt(key.GetValue("Start"));
                                bool isDriver = type == 1 || type == 2;
                                if (drivers != isDriver) continue;
                                if (!drivers && start != 2) continue;       // auto services only
                                if (drivers && start > 2) continue;          // boot/system/auto drivers
                                string display = Convert.ToString(key.GetValue("DisplayName"),
                                    CultureInfo.InvariantCulture);
                                if (string.IsNullOrEmpty(display) || display.StartsWith("@"))
                                    display = name;
                                string image = Convert.ToString(key.GetValue("ImagePath"),
                                    CultureInfo.InvariantCulture);
                                list.Add(Entry(
                                    drivers ? AutorunCategory.Drivers : AutorunCategory.Services,
                                    display + " (" + name + ")", image,
                                    @"HKLM\SYSTEM\CurrentControlSet\Services\" + name +
                                    "  Start=" + start,
                                    start != 4, !drivers, "svc|" + name));
                            }
                        } catch { }
                    }
                }
            } catch { }
            return list.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        static int ToInt(object value)
        {
            try { return value == null ? -1 : Convert.ToInt32(value, CultureInfo.InvariantCulture); }
            catch { return -1; }
        }

        // Scheduled tasks that run at logon/boot, via the official
        // schtasks CSV listing. Microsoft tasks are read-only.
        static List<AutorunEntry> CollectTasks()
        {
            var list = new List<AutorunEntry>();
            string output = RunCapture("schtasks.exe", "/Query /FO CSV /V", 15000);
            if (string.IsNullOrEmpty(output)) return list;
            string[] lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length < 2) return list;
            string[] header = SplitCsv(lines[0]);
            int iName = IndexOf(header, "TaskName"), iStatus = IndexOf(header, "Status"),
                iSched = IndexOf(header, "Schedule Type"), iRun = IndexOf(header, "Task To Run");
            if (iName < 0) return list;
            for (int i = 1; i < lines.Length; i++) {
                string[] cols = SplitCsv(lines[i]);
                if (cols.Length <= iName) continue;
                string sched = iSched >= 0 && cols.Length > iSched ? cols[iSched] : string.Empty;
                if (sched.IndexOf("logon", StringComparison.OrdinalIgnoreCase) < 0 &&
                    sched.IndexOf("startup", StringComparison.OrdinalIgnoreCase) < 0 &&
                    sched.IndexOf("boot", StringComparison.OrdinalIgnoreCase) < 0) continue;
                string taskName = cols[iName].Trim();
                if (taskName.Length == 0 || taskName == "TaskName") continue;
                string status = iStatus >= 0 && cols.Length > iStatus ? cols[iStatus] : string.Empty;
                string run = iRun >= 0 && cols.Length > iRun ? cols[iRun] : string.Empty;
                bool microsoft = taskName.StartsWith(@"\Microsoft\",
                    StringComparison.OrdinalIgnoreCase);
                var e = Entry(AutorunCategory.ScheduledTasks, taskName, run,
                    "Task Scheduler · " + sched,
                    status.IndexOf("Disabled", StringComparison.OrdinalIgnoreCase) < 0,
                    !microsoft, "task|" + taskName);
                if (microsoft) { e.CanToggle = false; e.ProtectedReason = "protected"; }
                list.Add(e);
            }
            return list;
        }

        static int IndexOf(string[] values, string wanted)
        {
            for (int i = 0; i < values.Length; i++)
                if (string.Equals(values[i].Trim().Trim('"'), wanted,
                    StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        internal static string[] SplitCsv(string line)
        {
            var cols = new List<string>();
            var sb = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++) {
                char ch = line[i];
                if (quoted) {
                    if (ch == '"') {
                        if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                        else quoted = false;
                    } else sb.Append(ch);
                } else if (ch == '"') quoted = true;
                else if (ch == ',') { cols.Add(sb.ToString()); sb.Length = 0; }
                else sb.Append(ch);
            }
            cols.Add(sb.ToString());
            return cols.ToArray();
        }

        // Browser helpers/extensions: read-only listing of installed
        // extension folders (Chrome/Edge) and Firefox profile
        // extensions. Toggling is left to the browser itself.
        static List<AutorunEntry> CollectBrowserHelpers()
        {
            var list = new List<AutorunEntry>();
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var roots = new[] {
                new[] { "Chrome", Path.Combine(local, @"Google\Chrome\User Data") },
                new[] { "Edge", Path.Combine(local, @"Microsoft\Edge\User Data") }
            };
            foreach (string[] root in roots) {
                try {
                    if (!Directory.Exists(root[1])) continue;
                    foreach (string profile in Directory.GetDirectories(root[1])) {
                        string extDir = Path.Combine(profile, "Extensions");
                        if (!Directory.Exists(extDir)) continue;
                        foreach (string ext in Directory.GetDirectories(extDir)) {
                            string id = Path.GetFileName(ext);
                            string manifestName = ReadManifestName(ext);
                            list.Add(Entry(AutorunCategory.BrowserHelpers,
                                root[0] + ": " + (manifestName ?? id), ext,
                                Path.GetFileName(profile), true, false, null));
                        }
                    }
                } catch { }
            }
            try {
                string ff = Path.Combine(roaming, @"Mozilla\Firefox\Profiles");
                if (Directory.Exists(ff))
                    foreach (string profile in Directory.GetDirectories(ff)) {
                        string extDir = Path.Combine(profile, "extensions");
                        if (!Directory.Exists(extDir)) continue;
                        foreach (string file in Directory.GetFiles(extDir))
                            list.Add(Entry(AutorunCategory.BrowserHelpers,
                                "Firefox: " + Path.GetFileName(file), file,
                                Path.GetFileName(profile), true, false, null));
                    }
            } catch { }
            return list;
        }

        static string ReadManifestName(string extensionDir)
        {
            try {
                foreach (string version in Directory.GetDirectories(extensionDir)) {
                    string manifest = Path.Combine(version, "manifest.json");
                    if (!File.Exists(manifest)) continue;
                    string text = File.ReadAllText(manifest);
                    int at = text.IndexOf("\"name\"", StringComparison.Ordinal);
                    if (at < 0) return null;
                    int colon = text.IndexOf(':', at);
                    int open = colon < 0 ? -1 : text.IndexOf('"', colon);
                    int close = open < 0 ? -1 : text.IndexOf('"', open + 1);
                    if (close <= open) return null;
                    string name = text.Substring(open + 1, close - open - 1);
                    return name.StartsWith("__MSG_") ? null : name;
                }
            } catch { }
            return null;
        }

        internal static string BackupPath
        {
            get {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "AIO_Helpdesk", "autoruns-backup.log");
            }
        }

        static void WriteBackup(AutorunEntry entry, bool enable)
        {
            string dir = Path.GetDirectoryName(BackupPath);
            Directory.CreateDirectory(dir);
            File.AppendAllText(BackupPath,
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) +
                " | " + entry.Category + " | " + entry.Name + " | " + entry.Location +
                " | was " + (entry.Enabled ? "enabled" : "disabled") +
                " -> " + (enable ? "enabled" : "disabled") +
                " | " + entry.Command + Environment.NewLine, Encoding.UTF8);
        }

        /// <summary>Flip one entry. Refuses protected/read-only entries.
        /// Writes the backup line first; returns an error string or null.</summary>
        internal static string Toggle(AutorunEntry entry, bool enable)
        {
            if (entry == null || !entry.CanToggle || string.IsNullOrEmpty(entry.ToggleKey))
                return "protected";
            try { WriteBackup(entry, enable); }
            catch (Exception ex) { return "backup: " + ex.Message; }
            try {
                string[] parts = entry.ToggleKey.Split('|');
                if (parts[0] == "reg" && parts.Length == 4) {
                    RegistryKey hive = parts[1] == "HKCU"
                        ? Registry.CurrentUser : Registry.LocalMachine;
                    using (RegistryKey key = hive.CreateSubKey(
                        @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\" + parts[2], true)) {
                        if (key == null) return "registry unavailable";
                        byte[] old = key.GetValue(parts[3]) as byte[];
                        byte[] data = new byte[12];
                        if (old != null && old.Length >= 4) Array.Copy(old, data, 4);
                        else data[0] = 0x02;
                        if (enable) data[0] = (byte)(data[0] & ~1);
                        else {
                            data[0] = (byte)(data[0] | 1);
                            Array.Copy(BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()), 0, data, 4, 8);
                        }
                        key.SetValue(parts[3], data, RegistryValueKind.Binary);
                    }
                    entry.Enabled = enable;
                    return null;
                }
                if (parts[0] == "svc" && parts.Length == 2) {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(
                        @"SYSTEM\CurrentControlSet\Services\" + parts[1], true)) {
                        if (key == null) return "service not found";
                        int start = ToInt(key.GetValue("Start"));
                        // Only automatic <-> manual; never boot/system/disabled.
                        if (enable && start == 3) key.SetValue("Start", 2, RegistryValueKind.DWord);
                        else if (!enable && start == 2) key.SetValue("Start", 3, RegistryValueKind.DWord);
                        else return "service start type changed; refresh first";
                    }
                    entry.Enabled = enable;
                    return null;
                }
                if (parts[0] == "task" && parts.Length >= 2) {
                    string taskName = entry.ToggleKey.Substring(5);
                    string output = RunCapture("schtasks.exe",
                        "/Change /TN \"" + taskName + "\" " + (enable ? "/ENABLE" : "/DISABLE"),
                        15000);
                    if (output == null) return "schtasks failed";
                    entry.Enabled = enable;
                    return null;
                }
                return "unknown entry";
            } catch (UnauthorizedAccessException) { return "admin required"; }
            catch (System.Security.SecurityException) { return "admin required"; }
            catch (Exception ex) { return ex.Message; }
        }

        internal static string RunCapture(string fileName, string arguments, int timeoutMs)
        {
            try {
                using (var process = new Process {
                    StartInfo = new ProcessStartInfo {
                        FileName = fileName, Arguments = arguments,
                        UseShellExecute = false, RedirectStandardOutput = true,
                        RedirectStandardError = true, CreateNoWindow = true
                    }
                }) {
                    process.Start();
                    string output = process.StandardOutput.ReadToEnd();
                    if (!process.WaitForExit(timeoutMs)) {
                        try { process.Kill(); } catch { }
                        return null;
                    }
                    return process.ExitCode == 0 ? output : null;
                }
            } catch { return null; }
        }

        // ---------------- Wi-Fi congestion ----------------

        internal sealed class ChannelAdvice {
            internal int Channel;
            internal int Networks;
            internal int Score; // lower = less congested
        }

        /// <summary>Score 2.4 GHz channels 1/6/11 and common 5 GHz
        /// channels from observed (channel, signal%) pairs. Nearby
        /// channels overlap on 2.4 GHz, so a network on channel 3
        /// also congests 1 and 6 (weighted less). Pure logic.</summary>
        internal static List<ChannelAdvice> ScoreChannels(
            IEnumerable<KeyValuePair<int, int>> observed, bool band24)
        {
            int[] candidates = band24
                ? new[] { 1, 6, 11 }
                : new[] { 36, 40, 44, 48, 149, 153, 157, 161 };
            var result = new List<ChannelAdvice>();
            var seen = observed == null
                ? new List<KeyValuePair<int, int>>()
                : observed.ToList();
            foreach (int candidate in candidates) {
                int score = 0, count = 0;
                foreach (KeyValuePair<int, int> net in seen) {
                    int distance = Math.Abs(net.Key - candidate);
                    if (band24) {
                        if (distance >= 5) continue;
                        score += net.Value * (5 - distance);
                        if (distance == 0) count++;
                    } else {
                        if (distance != 0) continue;
                        score += net.Value * 5;
                        count++;
                    }
                }
                result.Add(new ChannelAdvice {
                    Channel = candidate, Networks = count, Score = score
                });
            }
            return result.OrderBy(a => a.Score).ThenBy(a => a.Channel).ToList();
        }

        internal static bool IsWeakSecurity(string security)
        {
            if (string.IsNullOrEmpty(security)) return false;
            string s = security.ToUpperInvariant();
            return s.Contains("OPEN") || s.Contains("WEP") ||
                   (s.Contains("WPA") && !s.Contains("WPA2") && !s.Contains("WPA3"));
        }

        // ---------------- Fast file search ----------------

        internal sealed class FileHit {
            internal string Path;
            internal long Size;
            internal DateTime Modified;
        }

        internal sealed class SearchOptions {
            internal string Root;
            internal string Query;          // name contains, accent-insensitive
            internal string Extension;      // ".pdf" or empty
            internal long MinSize;          // bytes, 0 = any
            internal long MaxSize;          // bytes, 0 = any
            internal DateTime? ModifiedAfter;
            internal int Limit = 500;
        }

        internal sealed class SearchResult {
            internal List<FileHit> Hits = new List<FileHit>();
            internal int Scanned;
            internal int SkippedFolders;
            internal bool LimitReached;
            internal bool Cancelled;
        }

        /// <summary>Strip Vietnamese/Latin diacritics for matching
        /// (pure, unit-tested). đ/Đ do not decompose, handled first.</summary>
        internal static string Fold(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string replaced = text.Replace('đ', 'd').Replace('Đ', 'D');
            string decomposed = replaced.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposed.Length);
            foreach (char ch in decomposed) {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                    sb.Append(ch);
            }
            return sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
        }

        internal static bool NameMatches(string fileName, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            return Fold(fileName).Contains(Fold(query.Trim()));
        }

        /// <summary>Limited, honest scan: walks the chosen folder
        /// (no index service is installed), skips folders without
        /// permission and reparse points (no link loops), stops at
        /// the result limit or on cancellation, and reports counts.</summary>
        internal static SearchResult Search(SearchOptions options,
            CancellationToken token, Action<int> progress)
        {
            var result = new SearchResult();
            if (options == null || string.IsNullOrEmpty(options.Root) ||
                !Directory.Exists(options.Root)) return result;
            int limit = options.Limit > 0 ? options.Limit : 500;
            var pending = new Stack<string>();
            pending.Push(options.Root);
            while (pending.Count > 0) {
                if (token.IsCancellationRequested) { result.Cancelled = true; break; }
                string dir = pending.Pop();
                string[] files;
                try { files = Directory.GetFiles(dir); }
                catch { result.SkippedFolders++; continue; }
                foreach (string file in files) {
                    if (token.IsCancellationRequested) { result.Cancelled = true; break; }
                    result.Scanned++;
                    if (progress != null && result.Scanned % 2000 == 0)
                        progress(result.Scanned);
                    string name = Path.GetFileName(file);
                    if (!NameMatches(name, options.Query)) continue;
                    if (!string.IsNullOrEmpty(options.Extension) &&
                        !string.Equals(Path.GetExtension(name), options.Extension,
                            StringComparison.OrdinalIgnoreCase)) continue;
                    try {
                        var info = new FileInfo(file);
                        if (options.MinSize > 0 && info.Length < options.MinSize) continue;
                        if (options.MaxSize > 0 && info.Length > options.MaxSize) continue;
                        if (options.ModifiedAfter.HasValue &&
                            info.LastWriteTime < options.ModifiedAfter.Value) continue;
                        result.Hits.Add(new FileHit {
                            Path = file, Size = info.Length, Modified = info.LastWriteTime
                        });
                    } catch { continue; }
                    if (result.Hits.Count >= limit) { result.LimitReached = true; return result; }
                }
                if (result.Cancelled) break;
                string[] subDirs;
                try { subDirs = Directory.GetDirectories(dir); }
                catch { result.SkippedFolders++; continue; }
                foreach (string sub in subDirs) {
                    try {
                        if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0)
                            continue; // never follow links: no loops
                    } catch { result.SkippedFolders++; continue; }
                    pending.Push(sub);
                }
            }
            return result;
        }
    }
}
