using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Reflection;
using System.Threading.Tasks;

namespace Optimizer {
    /// <summary>
    /// Computer Health Report data layer (Preview 1.0.3, owner order
    /// 2026-12-19). Rendering lives in SystemReportHtmlRenderer; this file
    /// only resolves the report language, captures the in-session
    /// Before/After snapshots and collects the extra health evidence.
    ///
    /// Report language rule (supersedes the earlier English-only rule):
    /// the HTML report follows the app language. English and Vietnamese
    /// are fully localized; every other app language falls back to
    /// English and the report states that fallback explicitly.
    ///
    /// Real collectors only, reused where they already exist:
    ///  - OverviewHealthHelper.Collect (health score, CPU/RAM/GPU/disk/
    ///    battery/temperature/TPM/drivers/unexpected shutdowns).
    ///  - SystemDashboardHelper.GetHistory(30 days) reliability timeline
    ///    and LiveMonitor RAM sample (GlobalMemoryStatusEx).
    ///  - StartupHelper.GetStartupItems + StartupApproval enabled state.
    ///  - SoftwareLicenseHelper.CollectLicenseInfo (Windows activation
    ///    status, partial key, OEM OA3 presence; the full OEM key is
    ///    never copied into report data - only its masked form).
    ///  - Win32_VideoController CurrentHorizontalResolution /
    ///    CurrentVerticalResolution / CurrentRefreshRate (display) and
    ///    Win32_OperatingSystem LastBootUpTime (uptime), documented WMI
    ///    classes already used by the Overview/asset collectors.
    ///  - System Event Log counts for the last 30 days: WHEA-Logger
    ///    entries and disk-source Error/Warning entries, scanned
    ///    newest-first with the same 20,000-entry cap as
    ///    SystemDashboardHelper.ReadEventLog.
    /// Anything not exposed (VM sensors, no battery, missing firmware
    /// data) stays null/N/A and is rendered as not counted, never
    /// estimated. Owner sample values are never hard-coded.
    /// </summary>
    internal static class ComputerHealthReport {
        // ---------------------------------------------------- language

        internal sealed class ReportLanguage {
            public bool Vietnamese;
            public string HtmlLang;        // "en" or "vi"
            public string AppLanguageName; // enum name, e.g. VN, DE
            public bool IsFallback;        // app language has no report text
        }

        internal static ReportLanguage ResolveLanguage(LanguageCode code)
        {
            ReportLanguage lang = new ReportLanguage
            {
                AppLanguageName = code.ToString(),
                Vietnamese = code == LanguageCode.VN,
                HtmlLang = code == LanguageCode.VN ? "vi" : "en",
                IsFallback = code != LanguageCode.EN && code != LanguageCode.VN
            };
            return lang;
        }

        // ------------------------------------------- session Before/After

        internal sealed class SessionSnapshot {
            public bool Available;
            public DateTime CapturedLocal;
            // Why Before is missing (EN/VN), empty when Available.
            public string UnavailableEn = string.Empty;
            public string UnavailableVn = string.Empty;
            public int? HealthScore;
            public string SystemDriveLetter = string.Empty;
            public long? SystemDriveFreeBytes;
            public long? SystemDriveTotalBytes;
            public int? StartupEnabledCount;
            public int? StartupTotalCount;
            public int? TweaksAppliedCount;
            public int? TweaksTotalCount;
            public double? RamUsedPercent;
        }

        static readonly object BeforeGate = new object();
        static SessionSnapshot _before;
        static bool _beforeStarted;
        static bool _beforeFailed;

        /// <summary>
        /// Called once when the main window opens. Collection runs on a
        /// background thread so startup is never blocked; if the owner
        /// exports before it finishes, the report says so honestly.
        /// Stored in memory only for this app session.
        /// </summary>
        internal static void CaptureBeforeInBackground()
        {
            lock (BeforeGate)
            {
                if (_beforeStarted) return;
                _beforeStarted = true;
            }
            Task.Run(delegate
            {
                try
                {
                    SessionSnapshot snap = CaptureSessionSnapshot(null);
                    lock (BeforeGate) { _before = snap; }
                    AppLog.Info("report", "health Before snapshot captured at app open");
                }
                catch (Exception ex)
                {
                    lock (BeforeGate) { _beforeFailed = true; }
                    AppLog.Warn("report", "health Before snapshot failed: " +
                        ex.GetType().Name);
                }
            });
        }

        internal static SessionSnapshot GetBefore()
        {
            lock (BeforeGate)
            {
                if (_before != null) return _before;
                SessionSnapshot missing = new SessionSnapshot { Available = false };
                if (!_beforeStarted)
                {
                    missing.UnavailableEn =
                        "Not captured: this report was generated without opening " +
                        "the app window in this process (for example the silent " +
                        "scheduled report), so there is no app-open Before value.";
                    missing.UnavailableVn =
                        "Chưa ghi nhận: báo cáo này được tạo mà không mở cửa sổ " +
                        "ứng dụng trong tiến trình này (ví dụ báo cáo hẹn giờ " +
                        "chạy ngầm), nên không có giá trị Trước khi mở ứng dụng.";
                }
                else if (_beforeFailed)
                {
                    missing.UnavailableEn =
                        "Not captured: the app-open snapshot failed; see the " +
                        "app log. No Before value is invented.";
                    missing.UnavailableVn =
                        "Chưa ghi nhận: ảnh chụp khi mở ứng dụng thất bại; xem " +
                        "nhật ký ứng dụng. Không bịa giá trị Trước.";
                }
                else
                {
                    missing.UnavailableEn =
                        "Not captured yet: the app-open snapshot was still " +
                        "collecting when this report was exported.";
                    missing.UnavailableVn =
                        "Chưa ghi nhận: ảnh chụp khi mở ứng dụng vẫn đang thu " +
                        "thập khi xuất báo cáo này.";
                }
                return missing;
            }
        }

        /// <summary>
        /// One Before/After measurement. When a health Overview snapshot
        /// was just collected for the report, pass it in so the After
        /// score is the same measurement the health section prints.
        /// </summary>
        internal static SessionSnapshot CaptureSessionSnapshot(
            OverviewHealthHelper.OverviewSnapshot overview)
        {
            SessionSnapshot snap = new SessionSnapshot
            {
                Available = true,
                CapturedLocal = DateTime.Now
            };

            double? ramUsed = SampleRamUsedPercent();
            snap.RamUsedPercent = ramUsed;

            try
            {
                OverviewHealthHelper.OverviewSnapshot ov =
                    overview ?? OverviewHealthHelper.Collect();
                if (overview == null && ramUsed.HasValue)
                    OverviewHealthHelper.Score(ov, ramUsed);
                snap.HealthScore = ov.Score;
                snap.SystemDriveLetter = ov.SystemDriveLetter;
                if (ov.SystemDriveTotalBytes > 0)
                {
                    snap.SystemDriveFreeBytes = ov.SystemDriveFreeBytes;
                    snap.SystemDriveTotalBytes = ov.SystemDriveTotalBytes;
                }
            }
            catch (Exception ex)
            {
                AppLog.Warn("report", "session health score failed: " +
                    ex.GetType().Name);
            }

            if (!snap.SystemDriveFreeBytes.HasValue)
            {
                try
                {
                    string root = Path.GetPathRoot(Environment.SystemDirectory);
                    if (string.IsNullOrEmpty(root)) root = @"C:\";
                    DriveInfo drive = new DriveInfo(root);
                    if (drive.IsReady)
                    {
                        snap.SystemDriveLetter = root.TrimEnd('\\');
                        snap.SystemDriveFreeBytes = drive.AvailableFreeSpace;
                        snap.SystemDriveTotalBytes = drive.TotalSize;
                    }
                }
                catch { /* stays N/A */ }
            }

            try
            {
                List<StartupItem> items = StartupHelper.GetStartupItems();
                snap.StartupTotalCount = items.Count;
                snap.StartupEnabledCount = items.Count(i => i.Enabled);
            }
            catch (Exception ex)
            {
                AppLog.Warn("report", "session startup count failed: " +
                    ex.GetType().Name);
            }

            try
            {
                int applied, total;
                CountAppliedTweaks(out applied, out total);
                snap.TweaksAppliedCount = applied;
                snap.TweaksTotalCount = total;
            }
            catch (Exception ex)
            {
                AppLog.Warn("report", "session tweak count failed: " +
                    ex.GetType().Name);
            }

            return snap;
        }

        static double? SampleRamUsedPercent()
        {
            try
            {
                using (SystemDashboardHelper.LiveMonitor monitor =
                    new SystemDashboardHelper.LiveMonitor())
                {
                    SystemDashboardHelper.LiveSnapshot live = monitor.Sample();
                    return live.MemoryUsedPercent;
                }
            }
            catch { return null; }
        }

        // "Optimization tweaks applied" = saved app-option tweak switches
        // currently set ON, out of all tracked tweak switches in Options
        // (General/apps/Edge/Windows 8/10/11/Advanced sections). App
        // behaviour switches (tray, autostart, update check) and the
        // tool-disable switches are excluded. This is saved app state,
        // labelled as such in the report - not a live Windows probe.
        static readonly HashSet<string> NonTweakSwitches =
            new HashSet<string>(StringComparer.Ordinal)
            {
                "EnableTray", "AutoStart", "UpdateOnLaunch",
                "DisableIndicium", "DisableAppsTool", "DisableHostsEditor",
                "DisableUWPApps", "DisableStartupTool", "DisableCleaner",
                "DisableIntegrator", "DisablePinger"
            };

        static void CountAppliedTweaks(out int applied, out int total)
        {
            applied = 0;
            total = 0;
            Options opts = OptionsHelper.CurrentOptions ?? new Options();
            foreach (PropertyInfo prop in typeof(Options).GetProperties())
            {
                if (prop.PropertyType != typeof(bool)) continue;
                if (NonTweakSwitches.Contains(prop.Name)) continue;
                total++;
                object value = prop.GetValue(opts, null);
                if (value is bool && (bool)value) applied++;
            }
        }

        // ------------------------------------------------ health evidence

        internal sealed class LicenseLine {
            public string Product = string.Empty;
            public string Status = string.Empty;
            // Masked only (XXXXX-...-last5) or "not exposed". The full
            // OEM key never enters report data.
            public string MaskedKey = string.Empty;
        }

        internal sealed class HealthData {
            public OverviewHealthHelper.OverviewSnapshot Overview;
            public double? RamUsedPercent;
            public List<SystemDashboardHelper.HistoryEvent> History30 =
                new List<SystemDashboardHelper.HistoryEvent>();
            public List<string> HistoryWarnings = new List<string>();
            public int? WheaCount30;
            public int? DiskErrorCount30;
            public List<LicenseLine> Licenses = new List<LicenseLine>();
            public string DisplayAdapter = string.Empty;
            public int DisplayWidth;
            public int DisplayHeight;
            public int DisplayRefreshHz;
            public DateTime? LastBootLocal;
            public bool IsVirtualMachine;
            public string VirtualMachineEvidence = string.Empty;
            public List<string> Notes = new List<string>();
        }

        internal static HealthData CollectHealthData()
        {
            HealthData health = new HealthData();
            health.RamUsedPercent = SampleRamUsedPercent();

            try
            {
                health.Overview = OverviewHealthHelper.Collect();
                if (health.RamUsedPercent.HasValue)
                    OverviewHealthHelper.Score(health.Overview,
                        health.RamUsedPercent);
            }
            catch (Exception ex)
            {
                health.Notes.Add("Overview health collector failed (" +
                    ex.GetType().Name + "); health section shows N/A where " +
                    "no other collector covers the value.");
            }

            try
            {
                List<string> warnings = new List<string>();
                health.History30 = SystemDashboardHelper.GetHistory(
                    30, 500, warnings);
                health.HistoryWarnings = warnings;
            }
            catch (Exception ex)
            {
                health.Notes.Add("Reliability history (30 days) failed (" +
                    ex.GetType().Name + ").");
            }

            CountEventLogErrors(health);
            CollectLicenses(health);
            CollectDisplay(health);
            CollectLastBoot(health);
            DetectVirtualMachine(health);
            return health;
        }

        static void CountEventLogErrors(HealthData health)
        {
            DateTime cutoff = DateTime.Now.AddDays(-30);
            int whea = 0;
            int disk = 0;
            try
            {
                using (EventLog log = new EventLog("System"))
                {
                    EventLogEntryCollection entries = log.Entries;
                    int scanned = 0;
                    for (int i = entries.Count - 1; i >= 0 && scanned < 20000;
                         i--, scanned++)
                    {
                        EventLogEntry entry;
                        try { entry = entries[i]; }
                        catch { continue; }
                        if (entry.TimeGenerated < cutoff) break;
                        string source = entry.Source ?? string.Empty;
                        if (source.IndexOf("WHEA",
                                StringComparison.OrdinalIgnoreCase) >= 0)
                            whea++;
                        else if (source.IndexOf("disk",
                                     StringComparison.OrdinalIgnoreCase) >= 0 &&
                                 (entry.EntryType == EventLogEntryType.Error ||
                                  entry.EntryType == EventLogEntryType.Warning))
                            disk++;
                    }
                }
                health.WheaCount30 = whea;
                health.DiskErrorCount30 = disk;
            }
            catch (Exception ex)
            {
                health.Notes.Add("System Event Log WHEA/disk count failed (" +
                    ex.GetType().Name + "); shown as N/A, not zero.");
            }
        }

        static void CollectLicenses(HealthData health)
        {
            try
            {
                foreach (LicenseInfoItem item in
                         SoftwareLicenseHelper.CollectLicenseInfo())
                {
                    health.Licenses.Add(new LicenseLine
                    {
                        Product = item.Product ?? string.Empty,
                        Status = item.Status ?? string.Empty,
                        MaskedKey = item.MaskedKey ?? string.Empty
                    });
                }
            }
            catch (Exception ex)
            {
                health.Notes.Add("License collector failed (" +
                    ex.GetType().Name + ").");
            }
        }

        static void CollectDisplay(HealthData health)
        {
            try
            {
                using (ManagementObjectSearcher searcher =
                    new ManagementObjectSearcher(
                        "SELECT Name, CurrentHorizontalResolution, " +
                        "CurrentVerticalResolution, CurrentRefreshRate " +
                        "FROM Win32_VideoController"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            int width = SafeInt(row["CurrentHorizontalResolution"]);
                            int height = SafeInt(row["CurrentVerticalResolution"]);
                            if (width <= 0 || height <= 0) continue;
                            health.DisplayAdapter =
                                Convert.ToString(row["Name"],
                                    CultureInfo.InvariantCulture) ?? string.Empty;
                            health.DisplayWidth = width;
                            health.DisplayHeight = height;
                            health.DisplayRefreshHz =
                                SafeInt(row["CurrentRefreshRate"]);
                            return;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                health.Notes.Add("Display collector failed (" +
                    ex.GetType().Name + "); resolution shown as N/A.");
            }
        }

        static void CollectLastBoot(HealthData health)
        {
            try
            {
                using (ManagementObjectSearcher searcher =
                    new ManagementObjectSearcher(
                        "SELECT LastBootUpTime FROM Win32_OperatingSystem"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            string raw = Convert.ToString(row["LastBootUpTime"],
                                CultureInfo.InvariantCulture);
                            if (string.IsNullOrEmpty(raw)) continue;
                            health.LastBootLocal =
                                ManagementDateTimeConverter.ToDateTime(raw)
                                    .ToLocalTime();
                            return;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                health.Notes.Add("Last-boot collector failed (" +
                    ex.GetType().Name + "); uptime shown as N/A.");
            }
        }

        static void DetectVirtualMachine(HealthData health)
        {
            string model = health.Overview != null
                ? health.Overview.MachineModel ?? string.Empty
                : string.Empty;
            string[] markers =
            {
                "VMware", "VirtualBox", "Parallels", "QEMU", "Hyper-V",
                "Virtual Machine", "KVM", "Xen"
            };
            foreach (string marker in markers)
            {
                if (model.IndexOf(marker,
                        StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    health.IsVirtualMachine = true;
                    health.VirtualMachineEvidence = model;
                    return;
                }
            }
        }

        static int SafeInt(object value)
        {
            try
            {
                return value == null
                    ? 0
                    : Convert.ToInt32(value, CultureInfo.InvariantCulture);
            }
            catch { return 0; }
        }
    }
}
