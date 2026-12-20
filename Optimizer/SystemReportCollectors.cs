using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.ServiceProcess;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Optimizer {
    /// <summary>
    /// Batch G: data collectors for the comprehensive standards-based system
    /// report. This file only COLLECTS evidence (no HTML, no scoring):
    /// assessment lives in SystemReportAssessment.cs and rendering in
    /// SystemReportHtmlRenderer.cs, so each layer can be troubleshot alone.
    ///
    /// Evidence rules (PROJECT_INSTRUCTIONS R18): every collector either
    /// returns real data or records an honest "not collected / not exposed"
    /// note with the reason. Nothing is invented. Wi-Fi passwords are never
    /// read (profile names only, no "key=clear"). Process signer is NOT
    /// claimed: only the version-resource CompanyName is shown, labelled as
    /// unverified publisher text, because Authenticode chain verification is
    /// not performed here.
    ///
    /// Verified sources (Microsoft Learn, checked 2026-12-19):
    /// - Installed software: Uninstall registry keys + DisplayName /
    ///   DisplayVersion / Publisher / InstallDate values; RegistryKey.
    ///   OpenBaseKey(hive, RegistryView.Registry64/Registry32).
    /// - Hotfixes: Win32_QuickFixEngineering (HotFixID, Description,
    ///   InstalledOn - format varies, duplicates possible, CBS updates only).
    /// - Services: ServiceController.GetServices() / Status / StartType
    ///   (System.ServiceProcess reference already in the csproj).
    /// - Processes: Process.GetProcesses(), WorkingSet64, MainModule.
    /// - Listening ports: NetworkMonitor (existing GetExtendedTcpTable /
    ///   GetExtendedUdpTable PID mapping); IPGlobalProperties is the
    ///   documented fallback concept but has no PID, so it is not used.
    /// - Defender: MSFT_MpComputerStatus (Root\Microsoft\Windows\Defender,
    ///   AntivirusEnabled / RealTimeProtectionEnabled).
    /// - BitLocker: Win32_EncryptableVolume (Root\CIMV2\Security\
    ///   MicrosoftVolumeEncryption, ProtectionStatus 0=off/1=on/2=unknown,
    ///   ConversionStatus 0=decrypted/1=encrypted/...).
    /// - TPM: Win32_Tpm (Root\CIMV2\Security\MicrosoftTpm,
    ///   IsEnabled_InitialValue / IsActivated_InitialValue / SpecVersion).
    /// - Secure Boot: HKLM\SYSTEM\CurrentControlSet\Control\SecureBoot\
    ///   State\UEFISecureBootEnabled (1 = enabled; absent on legacy BIOS).
    /// - Scheduled tasks: schtasks.exe /query /fo CSV (System32 absolute
    ///   path, no shell, timeout). Verbose action detail is not parsed
    ///   because its column layout is localized.
    /// - Local accounts: Win32_UserAccount (LocalAccount, Name, Disabled,
    ///   Lockout) and Win32_GroupUser membership references.
    /// </summary>
    internal sealed class ReportPolicyRow {
        // Source of IsApplied: these rows come from the app's saved Options
        // (what the user toggled in this app), NOT a live registry/service
        // probe. Renderers must label them as saved-state, not verified.
        public string Source { get; set; } = "Saved app options (not live-probed)";
        public string Domain { get; set; }
        public string ControlName { get; set; }
        public bool IsApplied { get; set; }
        public string IsoControl { get; set; }
        public string CisRef { get; set; }
        public bool IsSecurityExceptionWhenApplied { get; set; }
    }

    internal sealed class SoftwareItem {
        public string Name { get; set; }
        public string Version { get; set; }
        public string Publisher { get; set; }
        public string InstallDate { get; set; }
        public string Source { get; set; }
        public long SizeKb { get; set; }
    }

    internal sealed class HotfixItem {
        public string HotFixId { get; set; }
        public string Description { get; set; }
        public string InstalledOn { get; set; }
    }

    internal sealed class ProcessItem {
        public string Name { get; set; }
        public int Pid { get; set; }
        public string Path { get; set; }
        public string PublisherText { get; set; }
        public long WorkingSetBytes { get; set; }
        public string Observation { get; set; }
    }

    internal sealed class ServiceItem {
        public string Name { get; set; }
        public string DisplayName { get; set; }
        public string Status { get; set; }
        public string StartType { get; set; }
    }

    internal sealed class StartupItemInfo {
        public string Name { get; set; }
        public string Command { get; set; }
        public string Source { get; set; }
        public string Observation { get; set; }
    }

    internal sealed class ScheduledTaskItem {
        public string Name { get; set; }
        public string Status { get; set; }
        public string NextRun { get; set; }
    }

    internal sealed class AdapterItem {
        public string Name { get; set; }
        public string Description { get; set; }
        public string Type { get; set; }
        public string Mac { get; set; }
        public string Ipv4 { get; set; }
        public string Gateway { get; set; }
        public string Dns { get; set; }
        public string Speed { get; set; }
    }

    internal sealed class AccountItem {
        public string Name { get; set; }
        public bool Disabled { get; set; }
        public bool Lockout { get; set; }
        public bool IsAdministrator { get; set; }
    }

    internal sealed class SecurityPosture {
        public string DefenderText { get; set; }
        public bool? DefenderRealTimeOn { get; set; }
        public string AntivirusText { get; set; }
        public bool? AntivirusPresent { get; set; }
        public List<string> FirewallProfiles { get; set; }
        public bool? FirewallAllOn { get; set; }
        public List<string> BitLockerVolumes { get; set; }
        public bool? BitLockerProtected { get; set; }
        public string SecureBootText { get; set; }
        public bool? SecureBootOn { get; set; }
        public string TpmText { get; set; }
        public bool? TpmReady { get; set; }
        public string UacText { get; set; }
        public bool? UacOn { get; set; }

        public SecurityPosture()
        {
            DefenderText = "Not collected";
            AntivirusText = "Not collected";
            FirewallProfiles = new List<string>();
            BitLockerVolumes = new List<string>();
            SecureBootText = "Not collected";
            TpmText = "Not collected";
            UacText = "Not collected";
        }
    }

    internal sealed class SystemReportData {
        public AssetInventory Asset { get; set; }
        public AssetDiff Diff { get; set; }
        public List<CisBenchmarkHelper.CisControl> Cis { get; set; }
        public List<SoftwareItem> Software { get; set; }
        public int SoftwareTotal { get; set; }
        public List<HotfixItem> Hotfixes { get; set; }
        public string HotfixNote { get; set; }
        public List<ProcessItem> Processes { get; set; }
        public int ProcessTotal { get; set; }
        public int ProcessObservationCount { get; set; }
        public List<ServiceItem> Services { get; set; }
        public int ServiceTotal { get; set; }
        public int RunningServiceCount { get; set; }
        public List<StartupItemInfo> Startup { get; set; }
        public List<ScheduledTaskItem> Tasks { get; set; }
        public int TaskTotal { get; set; }
        public string TaskNote { get; set; }
        public List<AdapterItem> Adapters { get; set; }
        public List<NetworkMonitor.ListeningPort> Listening { get; set; }
        public List<string> WifiProfiles { get; set; }
        public string WifiNote { get; set; }
        public List<DeviceDriverHelper.DriverInfo> Drivers { get; set; }
        public List<DeviceDriverHelper.HealthAlertItem> Health { get; set; }
        public List<SystemDashboardHelper.HistoryEvent> History { get; set; }
        public List<HardwareDiagnosticsHelper.DiagnosticResult> Diagnostics { get; set; }
        public List<AccountItem> Accounts { get; set; }
        public SecurityPosture Security { get; set; }
        public List<string> CollectorNotes { get; set; }

        public SystemReportData()
        {
            Cis = new List<CisBenchmarkHelper.CisControl>();
            Software = new List<SoftwareItem>();
            Hotfixes = new List<HotfixItem>();
            HotfixNote = string.Empty;
            Processes = new List<ProcessItem>();
            Services = new List<ServiceItem>();
            Startup = new List<StartupItemInfo>();
            Tasks = new List<ScheduledTaskItem>();
            TaskNote = string.Empty;
            Adapters = new List<AdapterItem>();
            Listening = new List<NetworkMonitor.ListeningPort>();
            WifiProfiles = new List<string>();
            WifiNote = string.Empty;
            Drivers = new List<DeviceDriverHelper.DriverInfo>();
            Health = new List<DeviceDriverHelper.HealthAlertItem>();
            History = new List<SystemDashboardHelper.HistoryEvent>();
            Diagnostics = new List<HardwareDiagnosticsHelper.DiagnosticResult>();
            Accounts = new List<AccountItem>();
            Security = new SecurityPosture();
            CollectorNotes = new List<string>();
        }
    }

    internal static class SystemReportCollectors {
        // Display caps: totals are always reported, lists are capped so a
        // busy server cannot produce a multi-megabyte HTML file.
        internal const int SoftwareCap = 300;
        internal const int ProcessCap = 100;
        internal const int ServiceCap = 150;
        internal const int StartupCap = 100;
        internal const int TaskCap = 150;
        internal const int ListeningCap = 200;
        internal const int DriverCap = 200;
        internal const int HotfixCap = 100;
        internal const int HistoryCap = 50;

        internal static SystemReportData Collect(Action<string> progress)
        {
            SystemReportData data = new SystemReportData();

            Report(progress, "Collecting asset inventory (Batch C collector)...");
            data.Asset = Run("Asset inventory", 60,
                delegate { return AssetInventoryHelper.Collect(null, null); }, null, data);
            if (data.Asset != null)
            {
                try
                {
                    AssetInventory previous = AssetInventoryHelper.LoadSnapshot();
                    data.Diff = AssetInventoryHelper.Diff(previous, data.Asset);
                }
                catch (Exception ex)
                {
                    Note(data, "Change diff not collected: " + ex.GetType().Name);
                }
            }

            Report(progress, "Probing CIS Benchmark controls...");
            List<CisBenchmarkHelper.CisControl> cis = Run("CIS Benchmark probe", 30,
                delegate
                {
                    List<CisBenchmarkHelper.CisControl> controls =
                        CisBenchmarkHelper.GetWindows11Controls();
                    CisBenchmarkHelper.ProbeAll(controls);
                    return controls;
                }, null, data);
            if (cis != null) data.Cis = cis;

            Report(progress, "Collecting installed software (registry uninstall keys)...");
            List<SoftwareItem> software = Run("Installed software", 30,
                delegate { return CollectSoftware(); }, null, data);
            if (software != null)
            {
                data.SoftwareTotal = software.Count;
                data.Software = software.Take(SoftwareCap).ToList();
            }

            Report(progress, "Collecting Windows updates (Win32_QuickFixEngineering)...");
            List<HotfixItem> hotfixes = Run("Windows updates", 30,
                delegate { return CollectHotfixes(); }, null, data);
            if (hotfixes != null)
            {
                data.Hotfixes = hotfixes.Take(HotfixCap).ToList();
                data.HotfixNote = hotfixes.Count + " update(s) listed by " +
                    "Win32_QuickFixEngineering (Component Based Servicing updates only; " +
                    "MSI/Store app updates are not in this class, duplicates are de-duplicated).";
            }
            else
            {
                data.HotfixNote = "Not collected: Win32_QuickFixEngineering query failed or timed out.";
            }

            Report(progress, "Collecting running processes and services...");
            List<ProcessItem> processes = Run("Processes", 30,
                delegate { return CollectProcesses(); }, null, data);
            if (processes != null)
            {
                data.ProcessTotal = processes.Count;
                data.ProcessObservationCount =
                    processes.Count(p => !string.IsNullOrEmpty(p.Observation));
                data.Processes = processes.Take(ProcessCap).ToList();
            }
            List<ServiceItem> services = Run("Services", 30,
                delegate { return CollectServices(); }, null, data);
            if (services != null)
            {
                data.ServiceTotal = services.Count;
                data.RunningServiceCount = services.Count(s => s.Status == "Running");
                data.Services = services
                    .OrderByDescending(s => s.Status == "Running")
                    .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                    .Take(ServiceCap).ToList();
            }

            Report(progress, "Collecting startup items and scheduled tasks...");
            List<StartupItemInfo> startup = Run("Startup items", 20,
                delegate { return CollectStartup(); }, null, data);
            if (startup != null) data.Startup = startup.Take(StartupCap).ToList();
            CollectTasks(data);

            Report(progress, "Collecting network adapters, listening ports and Wi-Fi profiles...");
            List<AdapterItem> adapters = Run("Network adapters", 20,
                delegate { return CollectAdapters(); }, null, data);
            if (adapters != null) data.Adapters = adapters;
            List<NetworkMonitor.ListeningPort> listening = Run("Listening ports", 20,
                delegate { return NetworkMonitor.GetListeningPorts(); }, null, data);
            if (listening != null) data.Listening = listening.Take(ListeningCap).ToList();
            CollectWifiNames(data);

            Report(progress, "Collecting drivers, health, history and diagnostics...");
            List<DeviceDriverHelper.DriverInfo> drivers = Run("Drivers", 40,
                delegate { return DeviceDriverHelper.GetThirdPartyDrivers(); }, null, data);
            if (drivers != null) data.Drivers = drivers.Take(DriverCap).ToList();
            List<DeviceDriverHelper.HealthAlertItem> health = Run("Health alerts", 40,
                delegate { return DeviceDriverHelper.CollectSystemHealthAlerts(); }, null, data);
            if (health != null) data.Health = health;
            List<string> historyWarnings = new List<string>();
            List<SystemDashboardHelper.HistoryEvent> history = Run("Reliability history", 40,
                delegate { return SystemDashboardHelper.GetHistory(30, HistoryCap, historyWarnings); },
                null, data);
            if (history != null) data.History = history;
            foreach (string warning in historyWarnings) Note(data, warning);
            List<HardwareDiagnosticsHelper.DiagnosticResult> diagnostics =
                Run("Disk/battery diagnostics", 40,
                    delegate
                    {
                        List<HardwareDiagnosticsHelper.DiagnosticResult> all =
                            new List<HardwareDiagnosticsHelper.DiagnosticResult>();
                        all.AddRange(HardwareDiagnosticsHelper.DiskSmart());
                        all.AddRange(HardwareDiagnosticsHelper.BatteryHealth());
                        return all;
                    }, null, data);
            if (diagnostics != null) data.Diagnostics = diagnostics;

            Report(progress, "Collecting security posture and local accounts...");
            SecurityPosture posture = Run("Security posture", 40,
                delegate { return CollectSecurityPosture(); }, null, data);
            if (posture != null) data.Security = posture;
            List<AccountItem> accounts = Run("Local accounts", 30,
                delegate { return CollectAccounts(); }, null, data);
            if (accounts != null) data.Accounts = accounts;

            Report(progress, "Collection finished.");
            return data;
        }

        // Runs one collector on a worker with a timeout. A timed-out WMI
        // query is abandoned (the note says so) rather than hanging the
        // whole report; the process is not blocked waiting for it.
        static T Run<T>(string name, int timeoutSeconds, Func<T> collect, T fallback,
            SystemReportData data) where T : class
        {
            try
            {
                Task<T> task = Task.Run(collect);
                if (!task.Wait(TimeSpan.FromSeconds(timeoutSeconds)))
                {
                    Note(data, name + ": not collected (timed out after " +
                        timeoutSeconds + " s; collector abandoned).");
                    return fallback;
                }
                return task.Result;
            }
            catch (AggregateException ex)
            {
                Exception inner = ex.InnerException ?? ex;
                Note(data, name + ": not collected (" + inner.GetType().Name + ").");
                return fallback;
            }
            catch (Exception ex)
            {
                Note(data, name + ": not collected (" + ex.GetType().Name + ").");
                return fallback;
            }
        }

        static void Report(Action<string> progress, string message)
        {
            if (progress == null) return;
            try { progress(message); }
            catch { /* progress UI must never break collection */ }
        }

        static void Note(SystemReportData data, string note)
        {
            if (data != null && !string.IsNullOrWhiteSpace(note) &&
                !data.CollectorNotes.Contains(note))
            {
                data.CollectorNotes.Add(note);
            }
        }

        // Single-section snapshots for lightweight exports (CMDB record):
        // same collectors as the full report, without collecting the rest.
        internal static SecurityPosture CollectSecurityPostureSnapshot()
        {
            return CollectSecurityPosture();
        }

        internal static List<SoftwareItem> CollectSoftwareSnapshot()
        {
            return CollectSoftware();
        }

        internal static List<HotfixItem> CollectHotfixesSnapshot()
        {
            return CollectHotfixes();
        }

        // ---------------------------------------------------------- software

        static List<SoftwareItem> CollectSoftware()
        {
            Dictionary<string, SoftwareItem> byKey =
                new Dictionary<string, SoftwareItem>(StringComparer.OrdinalIgnoreCase);
            CollectSoftwareFromView(RegistryHive.LocalMachine, RegistryView.Registry64,
                "HKLM 64-bit", byKey);
            CollectSoftwareFromView(RegistryHive.LocalMachine, RegistryView.Registry32,
                "HKLM 32-bit (WOW64)", byKey);
            CollectSoftwareFromView(RegistryHive.CurrentUser, RegistryView.Registry64,
                "HKCU (per-user)", byKey);
            CollectSoftwareFromView(RegistryHive.CurrentUser, RegistryView.Registry32,
                "HKCU 32-bit (per-user)", byKey);
            return byKey.Values
                .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(s => s.Version, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        static void CollectSoftwareFromView(RegistryHive hive, RegistryView view,
            string source, Dictionary<string, SoftwareItem> byKey)
        {
            const string uninstallPath =
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
            try
            {
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (RegistryKey uninstall = baseKey.OpenSubKey(uninstallPath))
                {
                    if (uninstall == null) return;
                    foreach (string subName in uninstall.GetSubKeyNames())
                    {
                        try
                        {
                            using (RegistryKey app = uninstall.OpenSubKey(subName))
                            {
                                if (app == null) continue;
                                string name = RegString(app, "DisplayName");
                                if (string.IsNullOrWhiteSpace(name)) continue;
                                // SystemComponent=1 entries are OS components,
                                // not user-installed applications.
                                object systemComponent = app.GetValue("SystemComponent");
                                if (systemComponent is int && (int)systemComponent == 1) continue;
                                SoftwareItem item = new SoftwareItem
                                {
                                    Name = name.Trim(),
                                    Version = RegString(app, "DisplayVersion"),
                                    Publisher = RegString(app, "Publisher"),
                                    InstallDate = FormatInstallDate(RegString(app, "InstallDate")),
                                    Source = source,
                                    SizeKb = RegLong(app, "EstimatedSize")
                                };
                                string key = item.Name + "|" + item.Version + "|" + item.Publisher;
                                if (!byKey.ContainsKey(key)) byKey[key] = item;
                            }
                        }
                        catch (System.Security.SecurityException) { /* skip unreadable entry */ }
                        catch (UnauthorizedAccessException) { /* skip unreadable entry */ }
                        catch (IOException) { /* skip unreadable entry */ }
                    }
                }
            }
            catch (System.Security.SecurityException) { /* view not readable */ }
            catch (UnauthorizedAccessException) { /* view not readable */ }
            catch (IOException) { /* view not readable */ }
        }

        static string FormatInstallDate(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            DateTime parsed;
            if (DateTime.TryParseExact(raw.Trim(), "yyyyMMdd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
            {
                return parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
            return raw.Trim();
        }

        static List<HotfixItem> CollectHotfixes()
        {
            Dictionary<string, HotfixItem> byId =
                new Dictionary<string, HotfixItem>(StringComparer.OrdinalIgnoreCase);
            using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                "SELECT HotFixID, Description, InstalledOn FROM Win32_QuickFixEngineering"))
            using (ManagementObjectCollection results = searcher.Get())
            {
                foreach (ManagementBaseObject obj in results)
                {
                    using (obj)
                    {
                        string id = WmiString(obj, "HotFixID");
                        if (string.IsNullOrWhiteSpace(id)) continue;
                        if (!byId.ContainsKey(id))
                        {
                            byId[id] = new HotfixItem
                            {
                                HotFixId = id,
                                Description = WmiString(obj, "Description"),
                                InstalledOn = WmiString(obj, "InstalledOn")
                            };
                        }
                    }
                }
            }
            return byId.Values
                .OrderByDescending(h => ParseLooseDate(h.InstalledOn))
                .ThenBy(h => h.HotFixId, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        internal static DateTime ParseLooseDate(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return DateTime.MinValue;
            DateTime parsed;
            if (DateTime.TryParse(raw.Trim(), CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out parsed)) return parsed;
            if (DateTime.TryParse(raw.Trim(), CultureInfo.CurrentCulture,
                    DateTimeStyles.None, out parsed)) return parsed;
            return DateTime.MinValue;
        }

        // ------------------------------------------------- processes/services

        static List<ProcessItem> CollectProcesses()
        {
            List<ProcessItem> items = new List<ProcessItem>();
            Process[] processes = Process.GetProcesses();
            foreach (Process process in processes)
            {
                using (process)
                {
                    ProcessItem item = new ProcessItem
                    {
                        Name = SafeProcessName(process),
                        Pid = SafeProcessId(process),
                        Path = string.Empty,
                        PublisherText = string.Empty,
                        WorkingSetBytes = 0,
                        Observation = string.Empty
                    };
                    try { item.WorkingSetBytes = process.WorkingSet64; }
                    catch (InvalidOperationException) { /* exited */ }
                    catch (System.ComponentModel.Win32Exception) { /* access denied */ }
                    try
                    {
                        if (process.MainModule != null)
                            item.Path = process.MainModule.FileName ?? string.Empty;
                    }
                    catch (InvalidOperationException) { /* exited / system process */ }
                    catch (System.ComponentModel.Win32Exception) { /* access denied */ }
                    catch (NotSupportedException) { /* 32/64-bit mismatch */ }
                    if (!string.IsNullOrEmpty(item.Path))
                    {
                        try
                        {
                            FileVersionInfo info = FileVersionInfo.GetVersionInfo(item.Path);
                            item.PublisherText = (info.CompanyName ?? string.Empty).Trim();
                        }
                        catch (FileNotFoundException) { /* raced exit */ }
                        catch (IOException) { /* unreadable */ }
                    }
                    item.Observation = ProcessObservation(item);
                    items.Add(item);
                }
            }
            return items.OrderByDescending(p => p.WorkingSetBytes).ToList();
        }

        static string ProcessObservation(ProcessItem item)
        {
            // Observations for a human to review, never an accusation:
            // legitimate updaters and per-user apps also run from AppData.
            List<string> flags = new List<string>();
            string path = item.Path ?? string.Empty;
            if (path.IndexOf(@"\AppData\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf(@"\Temp\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf(@"\Downloads\", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                flags.Add("runs from a user-writable folder (AppData/Temp/Downloads)");
            }
            if (path.Length > 0 && string.IsNullOrWhiteSpace(item.PublisherText))
                flags.Add("no publisher text in version resource (signer not verified)");
            if (path.Length == 0)
                flags.Add("executable path not exposed (system/protected process)");
            return string.Join("; ", flags.ToArray());
        }

        static string SafeProcessName(Process process)
        {
            try { return process.ProcessName ?? string.Empty; }
            catch (InvalidOperationException) { return "(exited)"; }
        }

        static int SafeProcessId(Process process)
        {
            try { return process.Id; }
            catch (InvalidOperationException) { return -1; }
        }

        static List<ServiceItem> CollectServices()
        {
            List<ServiceItem> items = new List<ServiceItem>();
            ServiceController[] services = ServiceController.GetServices();
            foreach (ServiceController service in services)
            {
                using (service)
                {
                    ServiceItem item = new ServiceItem
                    {
                        Name = string.Empty,
                        DisplayName = string.Empty,
                        Status = "Unknown",
                        StartType = "Unknown"
                    };
                    try { item.Name = service.ServiceName ?? string.Empty; }
                    catch (InvalidOperationException) { /* removed while listing */ }
                    try { item.DisplayName = service.DisplayName ?? string.Empty; }
                    catch (InvalidOperationException) { /* removed while listing */ }
                    try { item.Status = service.Status.ToString(); }
                    catch (InvalidOperationException) { /* removed while listing */ }
                    try { item.StartType = service.StartType.ToString(); }
                    catch (InvalidOperationException) { /* removed while listing */ }
                    catch (System.ComponentModel.Win32Exception) { /* access denied */ }
                    items.Add(item);
                }
            }
            return items;
        }

        static List<StartupItemInfo> CollectStartup()
        {
            List<StartupItemInfo> items = new List<StartupItemInfo>();
            CollectRunKey(RegistryHive.LocalMachine, RegistryView.Registry64,
                "HKLM Run (64-bit)", items);
            CollectRunKey(RegistryHive.LocalMachine, RegistryView.Registry32,
                "HKLM Run (32-bit)", items);
            CollectRunKey(RegistryHive.CurrentUser, RegistryView.Registry64,
                "HKCU Run (per-user)", items);
            CollectStartupFolder(Environment.SpecialFolder.Startup,
                "User Startup folder", items);
            CollectStartupFolder(Environment.SpecialFolder.CommonStartup,
                "All-users Startup folder", items);
            return items
                .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        static void CollectRunKey(RegistryHive hive, RegistryView view,
            string source, List<StartupItemInfo> items)
        {
            string[] subKeys =
            {
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce"
            };
            foreach (string subKeyPath in subKeys)
            {
                try
                {
                    using (RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view))
                    using (RegistryKey key = baseKey.OpenSubKey(subKeyPath))
                    {
                        if (key == null) continue;
                        foreach (string valueName in key.GetValueNames())
                        {
                            object value = key.GetValue(valueName);
                            string command = value == null ? string.Empty : value.ToString();
                            items.Add(new StartupItemInfo
                            {
                                Name = valueName,
                                Command = command,
                                Source = source + (subKeyPath.EndsWith("RunOnce") ? "Once" : string.Empty),
                                Observation = StartupObservation(command)
                            });
                        }
                    }
                }
                catch (System.Security.SecurityException) { /* not readable */ }
                catch (UnauthorizedAccessException) { /* not readable */ }
                catch (IOException) { /* not readable */ }
            }
        }

        static void CollectStartupFolder(Environment.SpecialFolder folder,
            string source, List<StartupItemInfo> items)
        {
            try
            {
                string path = Environment.GetFolderPath(folder);
                if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return;
                foreach (string file in Directory.GetFiles(path))
                {
                    items.Add(new StartupItemInfo
                    {
                        Name = Path.GetFileName(file),
                        Command = file,
                        Source = source,
                        Observation = StartupObservation(file)
                    });
                }
            }
            catch (UnauthorizedAccessException) { /* not readable */ }
            catch (IOException) { /* not readable */ }
        }

        static string StartupObservation(string command)
        {
            if (string.IsNullOrEmpty(command)) return string.Empty;
            if (command.IndexOf(@"\AppData\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                command.IndexOf(@"\Temp\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                command.IndexOf(@"\Downloads\", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "starts from a user-writable folder - verify it is expected";
            }
            return string.Empty;
        }

        static void CollectTasks(SystemReportData data)
        {
            string output;
            string error;
            if (!RunSystemTool("schtasks.exe", "/query /fo CSV", 20, out output, out error))
            {
                data.TaskNote = "Not collected: schtasks.exe /query failed or timed out (" +
                    error + ").";
                Note(data, data.TaskNote);
                return;
            }
            List<ScheduledTaskItem> tasks = new List<ScheduledTaskItem>();
            string[] lines = output.Split(new[] { "\r\n", "\n" },
                StringSplitOptions.RemoveEmptyEntries);
            foreach (string line in lines)
            {
                List<string> cells = ParseCsvLine(line);
                if (cells.Count < 2) continue;
                string name = cells[1].Trim();
                // Header row repeats per folder; its TaskName cell is the
                // localized header text, which never starts with a backslash.
                if (name.Length == 0 || name[0] != '\\') continue;
                tasks.Add(new ScheduledTaskItem
                {
                    Name = name,
                    NextRun = cells.Count > 2 ? cells[2].Trim() : string.Empty,
                    Status = cells.Count > 3 ? cells[3].Trim() : string.Empty
                });
            }
            data.TaskTotal = tasks.Count;
            data.Tasks = tasks
                .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
                .Take(TaskCap).ToList();
            data.TaskNote = "Task names/status/next-run from schtasks.exe /query /fo CSV. " +
                "Action command and trigger detail are not collected (verbose output " +
                "layout is localized); open Task Scheduler for per-task detail.";
        }

        static List<string> ParseCsvLine(string line)
        {
            List<string> cells = new List<string>();
            StringBuilder cell = new StringBuilder();
            bool inQuotes = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"')
                        {
                            cell.Append('"');
                            i++;
                        }
                        else inQuotes = false;
                    }
                    else cell.Append(c);
                }
                else if (c == '"') inQuotes = true;
                else if (c == ',')
                {
                    cells.Add(cell.ToString());
                    cell.Length = 0;
                }
                else cell.Append(c);
            }
            cells.Add(cell.ToString());
            return cells;
        }

        // ------------------------------------------------------------ network

        static List<AdapterItem> CollectAdapters()
        {
            List<AdapterItem> items = new List<AdapterItem>();
            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                AdapterItem item = new AdapterItem
                {
                    Name = nic.Name ?? string.Empty,
                    Description = nic.Description ?? string.Empty,
                    Type = nic.NetworkInterfaceType.ToString(),
                    Mac = FormatMac(nic.GetPhysicalAddress()),
                    Ipv4 = string.Empty,
                    Gateway = string.Empty,
                    Dns = string.Empty,
                    Speed = nic.Speed > 0
                        ? (nic.Speed / 1000000).ToString(CultureInfo.InvariantCulture) + " Mbps"
                        : "not exposed"
                };
                try
                {
                    IPInterfaceProperties props = nic.GetIPProperties();
                    List<string> ipv4 = new List<string>();
                    foreach (UnicastIPAddressInformation addr in props.UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily == AddressFamily.InterNetwork)
                            ipv4.Add(addr.Address.ToString());
                    }
                    item.Ipv4 = string.Join(", ", ipv4.ToArray());
                    List<string> gateways = new List<string>();
                    foreach (GatewayIPAddressInformation gateway in props.GatewayAddresses)
                    {
                        if (gateway.Address.AddressFamily == AddressFamily.InterNetwork)
                            gateways.Add(gateway.Address.ToString());
                    }
                    item.Gateway = string.Join(", ", gateways.ToArray());
                    List<string> dns = new List<string>();
                    foreach (IPAddress server in props.DnsAddresses)
                    {
                        if (server.AddressFamily == AddressFamily.InterNetwork)
                            dns.Add(server.ToString());
                    }
                    item.Dns = string.Join(", ", dns.ToArray());
                }
                catch (NetworkInformationException) { /* adapter raced down */ }
                items.Add(item);
            }
            return items;
        }

        static string FormatMac(PhysicalAddress mac)
        {
            if (mac == null) return string.Empty;
            byte[] bytes = mac.GetAddressBytes();
            if (bytes.Length == 0) return string.Empty;
            List<string> parts = new List<string>();
            foreach (byte b in bytes) parts.Add(b.ToString("X2", CultureInfo.InvariantCulture));
            return string.Join("-", parts.ToArray());
        }

        static void CollectWifiNames(SystemReportData data)
        {
            // Profile NAMES only. The password is never requested: this
            // deliberately does not use "key=clear" (unlike the interactive
            // Wi-Fi backup tool, a dispatched report must not carry keys).
            string output;
            string error;
            if (!RunSystemTool("netsh.exe", "wlan show profiles", 15, out output, out error))
            {
                data.WifiNote = "Not collected: netsh wlan show profiles failed or " +
                    "timed out (" + error + "); no Wi-Fi interface or WLAN service stopped.";
                return;
            }
            string[] lines = output.Split(new[] { "\r\n", "\n" },
                StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in lines)
            {
                int colon = raw.IndexOf(':');
                if (colon <= 0) continue;
                string left = raw.Substring(0, colon);
                string right = raw.Substring(colon + 1).Trim();
                if (right.Length > 0 &&
                    left.IndexOf("Profile", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    !data.WifiProfiles.Contains(right))
                {
                    data.WifiProfiles.Add(right);
                }
            }
            data.WifiNote = "Saved Wi-Fi profile names only; passwords are not " +
                "collected into this report by design.";
        }

        // --------------------------------------------------- security posture

        static SecurityPosture CollectSecurityPosture()
        {
            SecurityPosture posture = new SecurityPosture();
            CollectDefender(posture);
            CollectAntivirus(posture);
            CollectFirewall(posture);
            CollectBitLocker(posture);
            CollectSecureBootAndTpm(posture);
            CollectUac(posture);
            return posture;
        }

        static void CollectDefender(SecurityPosture posture)
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    @"root\Microsoft\Windows\Defender",
                    "SELECT AntivirusEnabled, RealTimeProtectionEnabled, AMServiceEnabled " +
                    "FROM MSFT_MpComputerStatus"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementBaseObject obj in results)
                    {
                        using (obj)
                        {
                            bool antivirus = WmiBool(obj, "AntivirusEnabled");
                            bool realtime = WmiBool(obj, "RealTimeProtectionEnabled");
                            bool service = WmiBool(obj, "AMServiceEnabled");
                            posture.DefenderRealTimeOn = realtime;
                            posture.DefenderText = "Microsoft Defender: service " +
                                OnOff(service) + ", antivirus " + OnOff(antivirus) +
                                ", real-time protection " + OnOff(realtime) +
                                " (MSFT_MpComputerStatus). If a third-party antivirus " +
                                "is primary, Defender may legitimately be passive/off.";
                        }
                        break;
                    }
                }
                if (posture.DefenderRealTimeOn == null)
                    posture.DefenderText = "Not exposed: MSFT_MpComputerStatus returned no rows.";
            }
            catch (ManagementException ex)
            {
                posture.DefenderText = "Not collected: Defender WMI unavailable (" +
                    ex.GetType().Name + ").";
            }
            catch (UnauthorizedAccessException)
            {
                posture.DefenderText = "Not collected: Defender WMI access denied.";
            }
        }

        static void CollectAntivirus(SecurityPosture posture)
        {
            try
            {
                List<string> names = new List<string>();
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    @"root\SecurityCenter2", "SELECT displayName FROM AntiVirusProduct"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementBaseObject obj in results)
                    {
                        using (obj)
                        {
                            string name = WmiString(obj, "displayName");
                            if (!string.IsNullOrWhiteSpace(name) && !names.Contains(name))
                                names.Add(name);
                        }
                    }
                }
                posture.AntivirusPresent = names.Count > 0;
                posture.AntivirusText = names.Count > 0
                    ? "Registered antivirus (SecurityCenter2): " + string.Join(", ", names.ToArray())
                    : "No registered antivirus in SecurityCenter2 (normal on some Windows Server installs).";
            }
            catch (ManagementException)
            {
                posture.AntivirusText =
                    "Not exposed: SecurityCenter2 unavailable (e.g. Windows Server).";
            }
            catch (UnauthorizedAccessException)
            {
                posture.AntivirusText = "Not collected: SecurityCenter2 access denied.";
            }
        }

        static void CollectFirewall(SecurityPosture posture)
        {
            // Same registry locations the CIS 9.x controls probe. The
            // Private profile key is historically named StandardProfile.
            string[,] profiles =
            {
                { "Domain", @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\DomainProfile" },
                { "Private", @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\StandardProfile" },
                { "Public", @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\PublicProfile" }
            };
            bool allKnown = true;
            bool allOn = true;
            for (int i = 0; i < profiles.GetLength(0); i++)
            {
                int? value = RegInt(RegistryHive.LocalMachine, profiles[i, 1], "EnableFirewall");
                if (value == null)
                {
                    allKnown = false;
                    posture.FirewallProfiles.Add(profiles[i, 0] +
                        " profile: not exposed (EnableFirewall value absent; Windows default is on)");
                }
                else
                {
                    bool on = value.Value != 0;
                    if (!on) allOn = false;
                    posture.FirewallProfiles.Add(profiles[i, 0] + " profile: " + OnOff(on));
                }
            }
            posture.FirewallAllOn = allKnown ? (bool?)allOn : null;
        }

        static void CollectBitLocker(SecurityPosture posture)
        {
            try
            {
                bool anyProtected = false;
                bool anyVolume = false;
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    @"root\CIMV2\Security\MicrosoftVolumeEncryption",
                    "SELECT DriveLetter, ProtectionStatus, ConversionStatus " +
                    "FROM Win32_EncryptableVolume"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementBaseObject obj in results)
                    {
                        using (obj)
                        {
                            anyVolume = true;
                            string letter = WmiString(obj, "DriveLetter");
                            int protection = WmiInt(obj, "ProtectionStatus", -1);
                            int conversion = WmiInt(obj, "ConversionStatus", -1);
                            if (protection == 1) anyProtected = true;
                            posture.BitLockerVolumes.Add(
                                (string.IsNullOrEmpty(letter) ? "(no letter)" : letter) +
                                ": protection " + ProtectionText(protection) +
                                ", conversion " + ConversionText(conversion));
                        }
                    }
                }
                if (!anyVolume)
                {
                    posture.BitLockerVolumes.Add(
                        "Not exposed: no encryptable volumes returned (BitLocker " +
                        "unavailable on this edition, or no fixed volumes).");
                }
                else posture.BitLockerProtected = anyProtected;
            }
            catch (ManagementException)
            {
                posture.BitLockerVolumes.Add(
                    "Not collected: BitLocker WMI unavailable on this edition/machine.");
            }
            catch (UnauthorizedAccessException)
            {
                posture.BitLockerVolumes.Add(
                    "Not collected: BitLocker WMI requires elevation.");
            }
        }

        static string ProtectionText(int value)
        {
            if (value == 0) return "OFF";
            if (value == 1) return "ON";
            if (value == 2) return "unknown";
            return "not exposed";
        }

        static string ConversionText(int value)
        {
            switch (value)
            {
                case 0: return "fully decrypted";
                case 1: return "fully encrypted";
                case 2: return "encryption in progress";
                case 3: return "decryption in progress";
                case 4: return "encryption paused";
                case 5: return "decryption paused";
                default: return "not exposed";
            }
        }

        static void CollectSecureBootAndTpm(SecurityPosture posture)
        {
            int? secureBoot = RegInt(RegistryHive.LocalMachine,
                @"SYSTEM\CurrentControlSet\Control\SecureBoot\State",
                "UEFISecureBootEnabled");
            if (secureBoot == null)
            {
                posture.SecureBootText = "Not exposed: UEFISecureBootEnabled absent " +
                    "(legacy BIOS mode, VM without Secure Boot, or value not present).";
            }
            else
            {
                posture.SecureBootOn = secureBoot.Value != 0;
                posture.SecureBootText = "UEFI Secure Boot: " +
                    OnOff(posture.SecureBootOn.Value) + " (UEFISecureBootEnabled=" +
                    secureBoot.Value.ToString(CultureInfo.InvariantCulture) + ").";
            }

            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    @"root\CIMV2\Security\MicrosoftTpm",
                    "SELECT IsEnabled_InitialValue, IsActivated_InitialValue, SpecVersion " +
                    "FROM Win32_Tpm"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementBaseObject obj in results)
                    {
                        using (obj)
                        {
                            bool enabled = WmiBool(obj, "IsEnabled_InitialValue");
                            bool activated = WmiBool(obj, "IsActivated_InitialValue");
                            string spec = WmiString(obj, "SpecVersion");
                            posture.TpmReady = enabled && activated;
                            posture.TpmText = "TPM: enabled " + OnOff(enabled) +
                                ", activated " + OnOff(activated) +
                                (string.IsNullOrEmpty(spec) ? string.Empty
                                    : ", spec " + spec) + " (Win32_Tpm).";
                        }
                        break;
                    }
                }
                if (posture.TpmReady == null)
                    posture.TpmText = "Not exposed: no TPM returned by Win32_Tpm " +
                        "(no TPM, TPM disabled in firmware, or VM without vTPM).";
            }
            catch (ManagementException)
            {
                posture.TpmText = "Not collected: TPM WMI unavailable.";
            }
            catch (UnauthorizedAccessException)
            {
                posture.TpmText = "Not collected: TPM WMI access denied.";
            }
        }

        static void CollectUac(SecurityPosture posture)
        {
            int? enableLua = RegInt(RegistryHive.LocalMachine,
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableLUA");
            if (enableLua == null)
            {
                posture.UacText = "Not exposed: EnableLUA value absent (Windows default is on).";
            }
            else
            {
                posture.UacOn = enableLua.Value != 0;
                posture.UacText = "User Account Control (EnableLUA): " +
                    OnOff(posture.UacOn.Value) + ".";
            }
        }

        static List<AccountItem> CollectAccounts()
        {
            HashSet<string> admins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT GroupComponent, PartComponent FROM Win32_GroupUser"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementBaseObject obj in results)
                    {
                        using (obj)
                        {
                            string group = WmiString(obj, "GroupComponent");
                            string part = WmiString(obj, "PartComponent");
                            // Group name is localized; "Administrators" is the
                            // en-US name. On localized Windows membership may
                            // be missed and the report says so in methodology.
                            if (group.IndexOf("Name=\"Administrators\"",
                                    StringComparison.OrdinalIgnoreCase) < 0) continue;
                            string member = ExtractWmiName(part);
                            if (member.Length > 0) admins.Add(member);
                        }
                    }
                }
            }
            catch (ManagementException) { /* membership unknown; accounts still listed */ }
            catch (UnauthorizedAccessException) { /* membership unknown */ }

            List<AccountItem> items = new List<AccountItem>();
            using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                "SELECT Name, Disabled, Lockout FROM Win32_UserAccount WHERE LocalAccount = TRUE"))
            using (ManagementObjectCollection results = searcher.Get())
            {
                foreach (ManagementBaseObject obj in results)
                {
                    using (obj)
                    {
                        string name = WmiString(obj, "Name");
                        if (string.IsNullOrWhiteSpace(name)) continue;
                        items.Add(new AccountItem
                        {
                            Name = name,
                            Disabled = WmiBool(obj, "Disabled"),
                            Lockout = WmiBool(obj, "Lockout"),
                            IsAdministrator = admins.Contains(name)
                        });
                    }
                }
            }
            return items.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        static string ExtractWmiName(string reference)
        {
            if (string.IsNullOrEmpty(reference)) return string.Empty;
            int marker = reference.IndexOf("Name=\"", StringComparison.OrdinalIgnoreCase);
            if (marker < 0) return string.Empty;
            int start = marker + 6;
            int end = reference.IndexOf('"', start);
            if (end <= start) return string.Empty;
            return reference.Substring(start, end - start);
        }

        // ------------------------------------------------------------ helpers

        internal static bool RunSystemTool(string exeName, string arguments,
            int timeoutSeconds, out string output, out string error)
        {
            output = string.Empty;
            error = string.Empty;
            string exePath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.System), exeName);
            try
            {
                ProcessStartInfo start = new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = arguments,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                using (Process process = Process.Start(start))
                {
                    if (process == null)
                    {
                        error = "process did not start";
                        return false;
                    }
                    Task<string> stdout = process.StandardOutput.ReadToEndAsync();
                    Task<string> stderr = process.StandardError.ReadToEndAsync();
                    if (!process.WaitForExit(timeoutSeconds * 1000))
                    {
                        try { process.Kill(); }
                        catch (InvalidOperationException) { /* already exited */ }
                        catch (System.ComponentModel.Win32Exception) { /* cannot kill */ }
                        error = "timed out after " + timeoutSeconds + " s";
                        return false;
                    }
                    output = stdout.Result ?? string.Empty;
                    string stderrText = stderr.Result ?? string.Empty;
                    if (process.ExitCode != 0 && output.Trim().Length == 0)
                    {
                        error = "exit code " + process.ExitCode +
                            (stderrText.Trim().Length > 0
                                ? ": " + FirstLine(stderrText) : string.Empty);
                        return false;
                    }
                    return true;
                }
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                error = ex.GetType().Name;
                return false;
            }
            catch (InvalidOperationException ex)
            {
                error = ex.GetType().Name;
                return false;
            }
        }

        static string FirstLine(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string[] lines = text.Split(new[] { "\r\n", "\n" },
                StringSplitOptions.RemoveEmptyEntries);
            return lines.Length > 0 ? lines[0].Trim() : string.Empty;
        }

        static string OnOff(bool value)
        {
            return value ? "ON" : "OFF";
        }

        static string RegString(RegistryKey key, string valueName)
        {
            object value = key.GetValue(valueName);
            return value == null ? string.Empty : value.ToString().Trim();
        }

        static long RegLong(RegistryKey key, string valueName)
        {
            object value = key.GetValue(valueName);
            if (value is int) return (int)value;
            if (value is long) return (long)value;
            return 0;
        }

        static int? RegInt(RegistryHive hive, string subKey, string valueName)
        {
            try
            {
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                using (RegistryKey key = baseKey.OpenSubKey(subKey))
                {
                    if (key == null) return null;
                    object value = key.GetValue(valueName);
                    if (value is int) return (int)value;
                    return null;
                }
            }
            catch (System.Security.SecurityException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (IOException) { return null; }
        }

        static string WmiString(ManagementBaseObject obj, string property)
        {
            try
            {
                object value = obj[property];
                return value == null ? string.Empty : value.ToString().Trim();
            }
            catch (ManagementException) { return string.Empty; }
        }

        static bool WmiBool(ManagementBaseObject obj, string property)
        {
            try
            {
                object value = obj[property];
                return value is bool && (bool)value;
            }
            catch (ManagementException) { return false; }
        }

        static int WmiInt(ManagementBaseObject obj, string property, int fallback)
        {
            try
            {
                object value = obj[property];
                if (value == null) return fallback;
                return Convert.ToInt32(value, CultureInfo.InvariantCulture);
            }
            catch (ManagementException) { return fallback; }
            catch (FormatException) { return fallback; }
            catch (InvalidCastException) { return fallback; }
            catch (OverflowException) { return fallback; }
        }
    }
}
