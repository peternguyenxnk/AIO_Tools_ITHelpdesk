using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Text;

namespace Optimizer {
    /// <summary>Opt-in alert settings (Remaining-features R2). Defaults OFF.</summary>
    internal sealed class AlertSettings {
        [JsonProperty("enabled")]
        public bool Enabled { get; set; }            // master opt-in, default false

        [JsonProperty("diskFree")]
        public bool DiskFree { get; set; } = true;

        [JsonProperty("diskFreePercent")]
        public int DiskFreePercent { get; set; } = 10;   // alert below this % free

        [JsonProperty("smart")]
        public bool Smart { get; set; } = true;

        [JsonProperty("batteryWear")]
        public bool BatteryWear { get; set; } = true;

        [JsonProperty("batteryWearPercent")]
        public int BatteryWearPercent { get; set; } = 30; // alert at/above this wear %

        [JsonProperty("temperature")]
        public bool Temperature { get; set; } = true;

        [JsonProperty("temperatureC")]
        public int TemperatureC { get; set; } = 75;

        [JsonProperty("updateFailures")]
        public bool UpdateFailures { get; set; } = true;

        [JsonProperty("updateFailureDays")]
        public int UpdateFailureDays { get; set; } = 14;

        [JsonProperty("startupBaseline")]
        public bool StartupBaseline { get; set; } = true;

        [JsonProperty("balloon")]
        public bool Balloon { get; set; }            // tray balloon, default false

        [JsonProperty("intervalMinutes")]
        public int IntervalMinutes { get; set; } = 60; // periodic while app runs
    }

    internal sealed class AlertEntry {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;

        // Stable dedupe key, e.g. "disk:C:" or "startup:<name>|<location>".
        [JsonProperty("key")]
        public string Key { get; set; } = string.Empty;

        [JsonProperty("category")]
        public string Category { get; set; } = string.Empty;

        // WARN or CRIT (INFO rows are check notes, never stored as alerts).
        [JsonProperty("severity")]
        public string Severity { get; set; } = "WARN";

        [JsonProperty("title")]
        public string Title { get; set; } = string.Empty;

        [JsonProperty("detail")]
        public string Detail { get; set; } = string.Empty;

        [JsonProperty("createdUtc")]
        public DateTime CreatedUtc { get; set; }

        [JsonProperty("read")]
        public bool Read { get; set; }

        [JsonProperty("dismissed")]
        public bool Dismissed { get; set; }

        [JsonProperty("dismissedUtc")]
        public DateTime? DismissedUtc { get; set; }

        [JsonProperty("snoozedUntilUtc")]
        public DateTime? SnoozedUntilUtc { get; set; }
    }

    internal sealed class AlertCheckResult {
        public int NewAlerts { get; set; }
        public int ActiveAlerts { get; set; }
        public List<string> Notes { get; } = new List<string>();
        public List<AlertEntry> Raised { get; } = new List<AlertEntry>();
    }

    /// <summary>
    /// Notification center + opt-in threshold alerts (WAITING_LIST 1.5, R2).
    ///
    /// Local only: alerts live in %APPDATA%\AIO_Tools_ITHelpdesk\
    /// alerts.json, settings in alert-settings.json, the startup baseline
    /// in startup-baseline.json. No background service and no sampling
    /// while the app is closed: checks run on app start (only when the
    /// user opted in), on manual request, and on a bounded timer while
    /// the app is running (MainForm owns the timer).
    ///
    /// Verified read-only sources, all already used elsewhere in this app:
    ///  - Disk free: System.IO.DriveInfo (AvailableFreeSpace / TotalSize).
    ///  - SMART/health: MSFT_PhysicalDisk HealthStatus (root\Microsoft\
    ///    Windows\Storage) + MSStorageDriver_FailurePredictStatus
    ///    (root\WMI) - same queries as HardwareDiagnosticsHelper.DiskSmart.
    ///  - Battery wear: Win32_Battery capacities with root\WMI
    ///    BatteryStaticData / BatteryFullChargedCapacity fallback - same
    ///    sources as HardwareDiagnosticsHelper.BatteryHealth.
    ///  - Temperature: OverviewHealthHelper.ReadTemperature (disk
    ///    reliability counter, then ACPI thermal zone; honest N/A).
    ///  - Windows Update failures: System event log, source
    ///    Microsoft-Windows-WindowsUpdateClient, Event ID 20
    ///    ("Installation Failure") within the configured window. Reading
    ///    is capped to the newest entries so a huge log cannot stall it.
    ///  - Unknown startup item: StartupHelper.GetStartupItems() compared
    ///    with a user-approved baseline snapshot (name + location +
    ///    command). First enable records the baseline and raises nothing.
    ///
    /// No-nagging rules: master switch defaults OFF; a condition raises
    /// ONE active alert per dedupe key (re-checks update nothing while it
    /// is active/snoozed/dismissed-and-still-true within 7 days); snooze
    /// hides for 24 h; dismiss keeps history. Tray balloon is a separate
    /// opt-in and only fires for newly raised alerts.
    /// </summary>
    internal static class AlertCenterHelper {
        static bool Vn { get { return OptionsHelper.CurrentOptions != null &&
            OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN; } }

        const int MaxEntries = 500;
        static readonly object Gate = new object();

        internal static string SettingsPath
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "alert-settings.json"); }
        }

        internal static string StorePath
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "alerts.json"); }
        }

        static string BaselinePath
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "startup-baseline.json"); }
        }

        sealed class StoreFile {
            [JsonProperty("version")]
            public int Version { get; set; } = 1;

            [JsonProperty("entries")]
            public List<AlertEntry> Entries { get; set; } = new List<AlertEntry>();
        }

        sealed class BaselineFile {
            [JsonProperty("createdUtc")]
            public DateTime CreatedUtc { get; set; }

            [JsonProperty("items")]
            public List<string> Items { get; set; } = new List<string>();
        }

        // ---------------------------------------------------------- settings

        internal static AlertSettings LoadSettings()
        {
            lock (Gate)
            {
                try
                {
                    if (File.Exists(SettingsPath))
                    {
                        AlertSettings loaded = JsonConvert.DeserializeObject<AlertSettings>(
                            File.ReadAllText(SettingsPath, Encoding.UTF8));
                        if (loaded != null) return Clamp(loaded);
                    }
                }
                catch (Exception ex)
                {
                    Logger.LogError("AlertCenterHelper.LoadSettings",
                        "Alert settings could not be read; defaults (off) used.",
                        ex.GetType().Name);
                }
                return new AlertSettings();
            }
        }

        internal static bool SaveSettings(AlertSettings settings)
        {
            lock (Gate)
            {
                try
                {
                    WriteAtomic(SettingsPath,
                        JsonConvert.SerializeObject(Clamp(settings), Formatting.Indented));
                    return true;
                }
                catch (Exception ex)
                {
                    Logger.LogError("AlertCenterHelper.SaveSettings",
                        "Alert settings could not be saved.", ex.GetType().Name);
                    return false;
                }
            }
        }

        static AlertSettings Clamp(AlertSettings s)
        {
            if (s == null) return new AlertSettings();
            s.DiskFreePercent = Math.Max(1, Math.Min(50, s.DiskFreePercent));
            s.BatteryWearPercent = Math.Max(5, Math.Min(90, s.BatteryWearPercent));
            s.TemperatureC = Math.Max(40, Math.Min(110, s.TemperatureC));
            s.UpdateFailureDays = Math.Max(1, Math.Min(90, s.UpdateFailureDays));
            s.IntervalMinutes = Math.Max(15, Math.Min(1440, s.IntervalMinutes));
            return s;
        }

        // ---------------------------------------------------------- store

        /// <summary>All alerts, newest first (history included).</summary>
        internal static List<AlertEntry> LoadAll()
        {
            lock (Gate)
            {
                List<AlertEntry> copy = new List<AlertEntry>(ReadStoreLocked().Entries);
                copy.Sort((a, b) => b.CreatedUtc.CompareTo(a.CreatedUtc));
                return copy;
            }
        }

        internal static int UnreadActiveCount()
        {
            DateTime now = DateTime.UtcNow;
            int count = 0;
            foreach (AlertEntry e in LoadAll())
            {
                if (!e.Read && IsActive(e, now)) count++;
            }
            return count;
        }

        static bool IsActive(AlertEntry e, DateTime nowUtc)
        {
            if (e.Dismissed) return false;
            if (e.SnoozedUntilUtc.HasValue && e.SnoozedUntilUtc.Value > nowUtc) return false;
            return true;
        }

        internal static void MarkRead(string id)
        {
            Mutate(id, e => { e.Read = true; });
        }

        internal static void MarkAllRead()
        {
            lock (Gate)
            {
                StoreFile store = ReadStoreLocked();
                foreach (AlertEntry e in store.Entries) e.Read = true;
                WriteStoreLocked(store);
            }
        }

        internal static void Dismiss(string id)
        {
            Mutate(id, e => { e.Dismissed = true; e.DismissedUtc = DateTime.UtcNow; e.Read = true; });
        }

        internal static void Snooze(string id, int hours)
        {
            Mutate(id, e =>
            {
                e.SnoozedUntilUtc = DateTime.UtcNow.AddHours(Math.Max(1, hours));
                e.Read = true;
            });
        }

        static void Mutate(string id, Action<AlertEntry> change)
        {
            if (string.IsNullOrEmpty(id)) return;
            lock (Gate)
            {
                StoreFile store = ReadStoreLocked();
                foreach (AlertEntry e in store.Entries)
                {
                    if (string.Equals(e.Id, id, StringComparison.Ordinal))
                    {
                        change(e);
                        WriteStoreLocked(store);
                        return;
                    }
                }
            }
        }

        // ---------------------------------------------------------- checks

        /// <summary>
        /// Runs every enabled threshold check once. Safe to call from a
        /// background thread. When the master switch is off and
        /// <paramref name="manual"/> is false, does nothing.
        /// </summary>
        internal static AlertCheckResult RunChecks(bool manual)
        {
            AlertCheckResult result = new AlertCheckResult();
            AlertSettings settings = LoadSettings();
            if (!settings.Enabled && !manual)
            {
                result.Notes.Add("Alerts are off (opt-in). Enable them in " +
                    "Alerts & Audit > Alert Settings, or use Check Now for a one-off run.");
                result.ActiveAlerts = CountActive();
                return result;
            }
            List<AlertEntry> candidates = new List<AlertEntry>();
            if (settings.DiskFree) CheckDiskFree(settings, candidates, result.Notes);
            if (settings.Smart) CheckSmart(candidates, result.Notes);
            if (settings.BatteryWear) CheckBatteryWear(settings, candidates, result.Notes);
            if (settings.Temperature) CheckTemperature(settings, candidates, result.Notes);
            if (settings.UpdateFailures) CheckUpdateFailures(settings, candidates, result.Notes);
            if (settings.StartupBaseline) CheckStartupBaseline(candidates, result.Notes);

            lock (Gate)
            {
                StoreFile store = ReadStoreLocked();
                DateTime now = DateTime.UtcNow;
                foreach (AlertEntry candidate in candidates)
                {
                    if (AlreadyKnown(store.Entries, candidate.Key, now)) continue;
                    candidate.Id = Guid.NewGuid().ToString("N");
                    candidate.CreatedUtc = now;
                    store.Entries.Add(candidate);
                    result.Raised.Add(candidate);
                }
                while (store.Entries.Count > MaxEntries)
                    store.Entries.RemoveAt(0);
                WriteStoreLocked(store);
                result.NewAlerts = result.Raised.Count;
                int active = 0;
                foreach (AlertEntry e in store.Entries)
                {
                    if (IsActive(e, now)) active++;
                }
                result.ActiveAlerts = active;
            }
            if (result.NewAlerts > 0)
            {
                AuditChainHelper.Append("AlertRaised",
                    result.NewAlerts + " new alert(s) raised by threshold check.");
            }
            return result;
        }

        static int CountActive()
        {
            DateTime now = DateTime.UtcNow;
            int active = 0;
            foreach (AlertEntry e in LoadAll())
            {
                if (IsActive(e, now)) active++;
            }
            return active;
        }

        // One active/snoozed alert per key; a dismissed alert suppresses
        // re-raising the same condition for 7 days (no nagging).
        static bool AlreadyKnown(List<AlertEntry> entries, string key, DateTime nowUtc)
        {
            foreach (AlertEntry e in entries)
            {
                if (!string.Equals(e.Key, key, StringComparison.OrdinalIgnoreCase)) continue;
                if (IsActive(e, nowUtc)) return true;
                if (e.SnoozedUntilUtc.HasValue && e.SnoozedUntilUtc.Value > nowUtc) return true;
                if (e.Dismissed && (nowUtc - (e.DismissedUtc ?? e.CreatedUtc)).TotalDays < 7) return true; // 7 days from dismissal (legacy entries: creation)
            }
            return false;
        }

        static void CheckDiskFree(AlertSettings settings, List<AlertEntry> candidates,
            List<string> notes)
        {
            try
            {
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    try
                    {
                        if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                        long total = drive.TotalSize;
                        long free = drive.AvailableFreeSpace;
                        if (total <= 0) continue;
                        double freePercent = free * 100.0 / total;
                        notes.Add("Disk " + drive.Name + " free " +
                            freePercent.ToString("0.0", CultureInfo.InvariantCulture) +
                            "% (" + PanelUi.FormatBytes(free) + " of " +
                            PanelUi.FormatBytes(total) + ").");
                        if (freePercent < settings.DiskFreePercent)
                        {
                            candidates.Add(new AlertEntry
                            {
                                Key = "disk:" + drive.Name,
                                Category = "Disk",
                                Severity = freePercent < settings.DiskFreePercent / 2.0
                                    ? "CRIT" : "WARN",
                                Title = "Low disk space on " + drive.Name,
                                Detail = freePercent.ToString("0.0", CultureInfo.InvariantCulture) +
                                    "% free (" + PanelUi.FormatBytes(free) + " of " +
                                    PanelUi.FormatBytes(total) + "), below your " +
                                    settings.DiskFreePercent + "% threshold. " +
                                    "What to do: run the Cleaner tab, empty Recycle Bin, " +
                                    "or move large files. Playbooks > Disk full walks through it. " +
                                    "| Ổ đĩa sắp đầy, hãy dọn dẹp hoặc di chuyển tệp lớn."
                            });
                        }
                    }
                    catch (Exception)
                    {
                        // One unreadable drive must not stop the other checks.
                    }
                }
            }
            catch (Exception ex)
            {
                notes.Add("Disk free check unavailable: " + ex.GetType().Name);
            }
        }

        static void CheckSmart(List<AlertEntry> candidates, List<string> notes)
        {
            bool anySignal = false;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    @"root\Microsoft\Windows\Storage",
                    "SELECT FriendlyName, HealthStatus FROM MSFT_PhysicalDisk"))
                using (ManagementObjectCollection disks = searcher.Get())
                {
                    foreach (ManagementBaseObject disk in disks)
                    {
                        using (disk)
                        {
                            anySignal = true;
                            int health = SafeInt(disk["HealthStatus"], -1);
                            string name = SafeString(disk["FriendlyName"]);
                            if (health == 1 || health == 2)
                            {
                                candidates.Add(new AlertEntry
                                {
                                    Key = "smart:" + name,
                                    Category = "SMART",
                                    Severity = health == 2 ? "CRIT" : "WARN",
                                    Title = "Disk health " +
                                        (health == 2 ? "UNHEALTHY" : "WARNING") + ": " + name,
                                    Detail = "MSFT_PhysicalDisk reports HealthStatus=" + health +
                                        ". What to do: back up important data now, then run " +
                                        "Hardware > Diagnostics > Disk SMART and plan replacement " +
                                        (Vn ? "Hãy sao lưu dữ liệu ngay nếu ổ vẫn không khỏe." : "Back up data now if it stays unhealthy.")
                                });
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                notes.Add("Physical-disk health not exposed here (" + ex.GetType().Name + ").");
            }
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    @"root\WMI",
                    "SELECT InstanceName, PredictFailure FROM MSStorageDriver_FailurePredictStatus"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            anySignal = true;
                            bool predict = row["PredictFailure"] is bool &&
                                           (bool)row["PredictFailure"];
                            if (predict)
                            {
                                string name = SafeString(row["InstanceName"]);
                                candidates.Add(new AlertEntry
                                {
                                    Key = "smart-predict:" + name,
                                    Category = "SMART",
                                    Severity = "CRIT",
                                    Title = "SMART failure predicted: " + name,
                                    Detail = "The drive firmware predicts failure. " +
                                        "What to do: back up immediately and replace the drive. " +
                                        "| Ổ đĩa dự báo hỏng, hãy sao lưu và thay thế ngay."
                                });
                            }
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Classic SMART prediction is absent on many NVMe/USB/VM disks.
            }
            if (!anySignal)
                notes.Add("SMART: not exposed by this disk/bus (normal for VM/USB/many NVMe).");
            else
                notes.Add("SMART: checked physical-disk health + failure prediction.");
        }

        static void CheckBatteryWear(AlertSettings settings, List<AlertEntry> candidates,
            List<string> notes)
        {
            long design = 0;
            long full = 0;
            bool present = false;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT DesignCapacity, FullChargeCapacity FROM Win32_Battery"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            present = true;
                            design = Math.Max(design, SafeLong(row["DesignCapacity"]));
                            full = Math.Max(full, SafeLong(row["FullChargeCapacity"]));
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Fall through to root\WMI capacities below.
            }
            if (present && (design <= 0 || full <= 0))
            {
                design = Math.Max(design, QueryRootWmiLong(
                    "SELECT DesignedCapacity FROM BatteryStaticData", "DesignedCapacity"));
                full = Math.Max(full, QueryRootWmiLong(
                    "SELECT FullChargedCapacity FROM BatteryFullChargedCapacity",
                    "FullChargedCapacity"));
            }
            if (!present)
            {
                notes.Add("Battery: no battery detected (desktop/VM), wear check skipped.");
                return;
            }
            if (design <= 0 || full <= 0 || full > design * 2)
            {
                notes.Add("Battery: capacity not exposed by firmware, wear unknown (not guessed).");
                return;
            }
            double health = full * 100.0 / design;
            double wear = Math.Max(0, 100.0 - health);
            notes.Add("Battery wear " + wear.ToString("0", CultureInfo.InvariantCulture) +
                "% (health " + health.ToString("0", CultureInfo.InvariantCulture) + "%).");
            if (wear >= settings.BatteryWearPercent)
            {
                candidates.Add(new AlertEntry
                {
                    Key = "battery-wear",
                    Category = "Battery",
                    Severity = wear >= 50 ? "CRIT" : "WARN",
                    Title = "Battery wear " +
                        wear.ToString("0", CultureInfo.InvariantCulture) + "%",
                    Detail = "Full-charge capacity is " +
                        health.ToString("0", CultureInfo.InvariantCulture) +
                        "% of design capacity, at/above your " +
                        settings.BatteryWearPercent + "% wear threshold. " +
                        "What to do: expect shorter runtime; plan battery replacement " +
                        (Vn ? "Pin đã chai; cân nhắc thay pin nếu thời gian dùng không còn đủ." : "Consider replacing the battery if runtime no longer meets needs.")
                });
            }
        }

        static void CheckTemperature(AlertSettings settings, List<AlertEntry> candidates,
            List<string> notes)
        {
            try
            {
                OverviewHealthHelper.LiveExtras temp = OverviewHealthHelper.ReadTemperature();
                if (temp == null || !temp.TemperatureC.HasValue)
                {
                    notes.Add("Temperature: not exposed by this hardware/driver (honest N/A).");
                    return;
                }
                double c = temp.TemperatureC.Value;
                notes.Add("Temperature " + c.ToString("0", CultureInfo.InvariantCulture) +
                    " C (" + temp.TemperatureSourceEn + ").");
                if (c >= settings.TemperatureC)
                {
                    candidates.Add(new AlertEntry
                    {
                        Key = "temperature",
                        Category = "Temperature",
                        Severity = c >= settings.TemperatureC + 10 ? "CRIT" : "WARN",
                        Title = "High temperature " +
                            c.ToString("0", CultureInfo.InvariantCulture) + " C",
                        Detail = "Source: " + temp.TemperatureSourceEn + ", at/above your " +
                            settings.TemperatureC + " C threshold. What to do: check vents/" +
                            "fans, close heavy workloads, re-check in Overview. " +
                            "| Nhiệt độ cao, kiểm tra quạt/thông gió."
                    });
                }
            }
            catch (Exception ex)
            {
                notes.Add("Temperature check unavailable: " + ex.GetType().Name);
            }
        }

        static void CheckUpdateFailures(AlertSettings settings, List<AlertEntry> candidates,
            List<string> notes)
        {
            DateTime cutoff = DateTime.Now.AddDays(-settings.UpdateFailureDays);
            int failures = 0;
            string latest = string.Empty;
            try
            {
                using (EventLog log = new EventLog("System"))
                {
                    EventLogEntryCollection entries = log.Entries;
                    int scanned = 0;
                    // Newest entries are at the end; cap the scan so a huge
                    // System log cannot stall the check.
                    for (int i = entries.Count - 1; i >= 0 && scanned < 4000; i--, scanned++)
                    {
                        EventLogEntry entry;
                        try { entry = entries[i]; }
                        catch (Exception) { continue; }
                        if (entry.TimeGenerated < cutoff) break;
                        if (entry.InstanceId != 20) continue;
                        string source = entry.Source ?? string.Empty;
                        if (source.IndexOf("WindowsUpdateClient",
                                StringComparison.OrdinalIgnoreCase) < 0) continue;
                        failures++;
                        if (latest.Length == 0)
                        {
                            latest = entry.TimeGenerated.ToString("yyyy-MM-dd HH:mm",
                                CultureInfo.InvariantCulture) + " - " +
                                FirstLine(entry.Message);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                notes.Add("Windows Update history unavailable: " + ex.GetType().Name);
                return;
            }
            notes.Add("Windows Update install failures (Event 20, last " +
                settings.UpdateFailureDays + " day(s)): " + failures + ".");
            if (failures > 0)
            {
                candidates.Add(new AlertEntry
                {
                    // Day-scoped key: one alert per day with failures, not per event.
                    Key = "wu-failure:" + DateTime.Now.ToString("yyyy-MM-dd",
                        CultureInfo.InvariantCulture),
                    Category = "Windows Update",
                    Severity = failures >= 3 ? "CRIT" : "WARN",
                    Title = failures + " Windows Update install failure(s) in " +
                        settings.UpdateFailureDays + " day(s)",
                    Detail = "Latest: " + latest + ". What to do: Settings > Windows " +
                        "Update > Update history for the error code, then Playbooks > " +
                        (Vn ? "Cập nhật Windows thất bại; xem lịch sử cập nhật." : "Windows Update failed; check update history.")
                });
            }
        }

        static void CheckStartupBaseline(List<AlertEntry> candidates, List<string> notes)
        {
            List<string> current = CurrentStartupKeys();
            BaselineFile baseline = LoadBaseline();
            if (baseline == null)
            {
                SaveBaseline(current);
                notes.Add("Startup baseline recorded (" + current.Count +
                    " item(s)). Future NEW startup items will alert; existing ones will not.");
                return;
            }
            HashSet<string> known = new HashSet<string>(baseline.Items,
                StringComparer.OrdinalIgnoreCase);
            int unknown = 0;
            foreach (string key in current)
            {
                if (known.Contains(key)) continue;
                unknown++;
                string[] parts = key.Split('|');
                string name = parts.Length > 0 ? parts[0] : key;
                string location = parts.Length > 1 ? parts[1] : string.Empty;
                candidates.Add(new AlertEntry
                {
                    Key = "startup:" + key,
                    Category = "Startup",
                    Severity = "WARN",
                    Title = "New startup item: " + name,
                    Detail = "Not in your approved baseline (" + location + "). " +
                        "What to do: if you just installed this app it is expected - " +
                        "use Accept Current Startup as Baseline. If not, review it in " +
                        "Apps & Startup > Startup Apps / YARA scan before trusting it. " +
                        "| Mục khởi động mới, hãy kiểm tra nếu bạn không cài đặt nó."
                });
            }
            notes.Add("Startup baseline: " + current.Count + " item(s), " +
                unknown + " not in baseline.");
        }

        /// <summary>Replaces the baseline with the current startup set (user-approved).</summary>
        internal static int AcceptCurrentStartupBaseline()
        {
            List<string> current = CurrentStartupKeys();
            lock (Gate)
            {
                SaveBaselineLocked(current);
            }
            AuditChainHelper.Append("StartupBaselineAccepted",
                current.Count + " startup item(s) accepted as baseline.");
            return current.Count;
        }

        internal static bool HasStartupBaseline()
        {
            return LoadBaseline() != null;
        }

        static List<string> CurrentStartupKeys()
        {
            List<string> keys = new List<string>();
            try
            {
                foreach (StartupItem item in StartupHelper.GetStartupItems())
                {
                    string name = (item.Name ?? string.Empty).Trim();
                    if (name.Length == 0) continue;
                    string location = item.RegistryLocation + "/" + item.StartupType;
                    string command = (item.FileLocation ?? string.Empty).Trim();
                    if (command.Length > 180) command = command.Substring(0, 180);
                    keys.Add(name + "|" + location + "|" + command);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("AlertCenterHelper.Startup",
                    "Startup items could not be read.", ex.GetType().Name);
            }
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            return keys;
        }

        static BaselineFile LoadBaseline()
        {
            lock (Gate)
            {
                try
                {
                    if (!File.Exists(BaselinePath)) return null;
                    BaselineFile loaded = JsonConvert.DeserializeObject<BaselineFile>(
                        File.ReadAllText(BaselinePath, Encoding.UTF8));
                    if (loaded == null || loaded.Items == null) return null;
                    return loaded;
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        static void SaveBaseline(List<string> items)
        {
            lock (Gate)
            {
                SaveBaselineLocked(items);
            }
        }

        static void SaveBaselineLocked(List<string> items)
        {
            try
            {
                BaselineFile file = new BaselineFile
                {
                    CreatedUtc = DateTime.UtcNow,
                    Items = items
                };
                WriteAtomic(BaselinePath,
                    JsonConvert.SerializeObject(file, Formatting.Indented));
            }
            catch (Exception ex)
            {
                Logger.LogError("AlertCenterHelper.Baseline",
                    "Startup baseline could not be saved.", ex.GetType().Name);
            }
        }

        // ---------------------------------------------------------- io helpers

        static StoreFile ReadStoreLocked()
        {
            try
            {
                if (!File.Exists(StorePath)) return new StoreFile();
                StoreFile store = JsonConvert.DeserializeObject<StoreFile>(
                    File.ReadAllText(StorePath, Encoding.UTF8));
                if (store == null) return new StoreFile();
                if (store.Entries == null) store.Entries = new List<AlertEntry>();
                return store;
            }
            catch (Exception ex)
            {
                Logger.LogError("AlertCenterHelper.ReadStore",
                    "Alert history could not be read; starting from an empty view.",
                    ex.GetType().Name);
                return new StoreFile();
            }
        }

        static void WriteStoreLocked(StoreFile store)
        {
            try
            {
                WriteAtomic(StorePath,
                    JsonConvert.SerializeObject(store, Formatting.Indented));
            }
            catch (Exception ex)
            {
                Logger.LogError("AlertCenterHelper.WriteStore",
                    "Alert history could not be written.", ex.GetType().Name);
            }
        }

        static void WriteAtomic(string path, string content)
        {
            Directory.CreateDirectory(SecretProtectionHelper.AppDataFolder);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(content);
                using (FileStream fs = new FileStream(temp, FileMode.CreateNew,
                           FileAccess.Write, FileShare.None, 4096,
                           FileOptions.WriteThrough))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        static string FirstLine(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            string clean = text.Replace("\r", " ").Replace("\n", " ").Trim();
            return clean.Length > 220 ? clean.Substring(0, 220) + "..." : clean;
        }

        static int SafeInt(object value, int fallback)
        {
            try { return value == null ? fallback : Convert.ToInt32(value, CultureInfo.InvariantCulture); }
            catch (Exception) { return fallback; }
        }

        static long SafeLong(object value)
        {
            try { return value == null ? 0 : Convert.ToInt64(value, CultureInfo.InvariantCulture); }
            catch (Exception) { return 0; }
        }

        static string SafeString(object value)
        {
            return value == null ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture).Trim();
        }

        static long QueryRootWmiLong(string query, string property)
        {
            try
            {
                using (ManagementObjectSearcher searcher =
                    new ManagementObjectSearcher(@"root\WMI", query))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            long value = SafeLong(row[property]);
                            if (value > 0) return value;
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Not exposed on this hardware.
            }
            return 0;
        }
    }
}
