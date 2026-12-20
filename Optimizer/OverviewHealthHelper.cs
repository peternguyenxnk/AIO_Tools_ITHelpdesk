using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Principal;
using System.Text.RegularExpressions;

namespace Optimizer {
    /// <summary>
    /// Data + scoring layer for OverviewPanel (v1.0.3 Batch 5, Modern Overview).
    /// UI only lives in Controls/OverviewPanel.cs; everything that reads the
    /// machine or decides the health score lives here so it can be reviewed
    /// and troubleshot separately.
    ///
    /// Reuse, not reinvention:
    ///  - Live CPU/RAM/Disk/Network sampling: SystemDashboardHelper.LiveMonitor
    ///    (the Dashboard &amp; History sampler, incl. its warm-up baselines).
    ///  - CPU/RAM/GPU inventory: IndiciumHelper collectors, deduplicated the
    ///    same way HardwarePanel does (identical CPU entries grouped, RAM by
    ///    slot+capacity, GPU by name) so counts never double.
    ///  - Disk SMART prediction: HardwareDiagnosticsHelper.DiskSmart().
    ///  - Driver errors: DeviceDriverHelper.GetPnpDevices(errorsOnly).
    ///  - Unexpected shutdowns: SystemDashboardHelper.GetHistory(30 days).
    ///
    /// Verified sources (Microsoft Learn, checked 2026-12-19):
    ///  - Win32_Processor CurrentClockSpeed/MaxClockSpeed (MHz),
    ///    NumberOfCores (physical) vs NumberOfLogicalProcessors (threads).
    ///  - MSFT_StorageReliabilityCounter Temperature/TemperatureMax (deg C)
    ///    in root\Microsoft\Windows\Storage - the same query HardwarePanel
    ///    already uses; many disks/buses expose nothing, which is reported
    ///    as not exposed, never estimated.
    ///  - MSAcpi_ThermalZoneTemperature CurrentTemperature in root\WMI is
    ///    tenths of a kelvin (deg C = raw/10 - 273.15). It is an ACPI thermal
    ///    ZONE, not a guaranteed CPU-core sensor, and is labelled as such.
    ///  - Win32_Battery EstimatedChargeRemaining (%) and BatteryStatus
    ///    (1 discharging, 2 AC/not discharging, 3 full, 4 low, 5 critical,
    ///    6-9 charging variants, 11 partially charged).
    ///  - Win32_Tpm (root\CIMV2\Security\MicrosoftTpm) IsEnabled/IsActivated
    ///    methods; no instance or a failed call = not counted, not guessed.
    ///  - WindowsPrincipal/WindowsBuiltInRole.Administrator for the badge.
    /// Fan speed and GPU utilization have no documented interface for a
    /// .NET Framework 4.8 WinForms app, so they are listed as not counted
    /// instead of showing invented values.
    ///
    /// Health-score methodology (also printed in the panel):
    /// Start at 100, subtract only for probed evidence, clamp 0-100:
    ///  - Unexpected shutdowns (30 d): 1-2 = -3, 3-5 = -6, 6+ = -10.
    ///  - System drive free: &lt;15% = -8, &lt;10% = -15 (not both).
    ///  - Physical-disk health Warning = -12; Unhealthy or SMART failure
    ///    predicted = -25. Unknown/not exposed = not counted.
    ///  - Battery health (full/design): &lt;80% = -6, &lt;60% = -12.
    ///    No battery (desktop/VM) or capacity not exposed = not counted.
    ///  - Driver/device problems (excl. disabled/not-connected):
    ///    1-2 = -4, 3+ = -8.
    ///  - RAM pressure at last sample: &gt;=90% = -5, &gt;=95% = -10.
    ///  - Temperature when exposed: disk &gt;=70 C (or within 5 C of its
    ///    rated max) = -6, disk &gt;=80 C = -12; ACPI zone &gt;=85 C = -6,
    ///    &gt;=95 C = -12. Not exposed = not counted.
    ///  - TPM present but disabled/not activated = -4; TPM state not
    ///    readable = not counted.
    /// Grades: 90+ Excellent, 75+ Good, 60+ Fair, 40+ Poor, else Critical.
    /// </summary>
    internal static class OverviewHealthHelper {
        internal sealed class Deduction {
            public int Points { get; set; }
            public string TitleEn { get; set; }
            public string TitleVn { get; set; }
            public string DetailEn { get; set; }
            public string DetailVn { get; set; }
        }

        internal sealed class OverviewSnapshot {
            public DateTime CollectedLocal { get; set; }
            public bool IsAdministrator { get; set; }
            public string MachineName { get; set; }
            public string MachineModel { get; set; }
            public string OsCaption { get; set; }
            public string OsDetail { get; set; }

            public string CpuName { get; set; }
            public int PhysicalCores { get; set; }
            public int LogicalProcessors { get; set; }
            public int MaxClockMhz { get; set; }

            public int RamModules { get; set; }
            public long RamTotalBytes { get; set; }
            public int RamSpeedMhz { get; set; }
            public string RamType { get; set; }

            public string DiskModel { get; set; }
            public string DiskInterface { get; set; }
            public string DiskMedia { get; set; }
            public long DiskCapacityBytes { get; set; }
            // Worst MSFT_PhysicalDisk HealthStatus: 0 healthy, 1 warning,
            // 2 unhealthy, -1 unknown/not exposed.
            public int DiskHealthStatus { get; set; }
            public bool SmartFailurePredicted { get; set; }
            public bool SmartExposed { get; set; }

            public string SystemDriveLetter { get; set; }
            public long SystemDriveTotalBytes { get; set; }
            public long SystemDriveFreeBytes { get; set; }

            public string GpuName { get; set; }
            public string GpuDetail { get; set; }
            public string GpuDriver { get; set; }
            public long GpuMemoryBytes { get; set; }

            public bool BatteryPresent { get; set; }
            public int BatteryPercent { get; set; }        // -1 unknown
            public int BatteryStatusCode { get; set; }     // -1 unknown
            public double BatteryHealthPercent { get; set; } // -1 unknown
            public double BatteryWearPercent { get; set; }   // -1 unknown

            public int DriverProblemCount { get; set; }
            public bool DriverProbeOk { get; set; }
            public int DriverDisabledOrAbsentCount { get; set; }
            public List<string> DriverProblemNames { get; set; }

            public int UnexpectedShutdowns30d { get; set; }
            public bool ShutdownHistoryAvailable { get; set; }

            public double? TemperatureC { get; set; }
            public double? TemperatureMaxC { get; set; }
            public string TemperatureSourceEn { get; set; }
            public string TemperatureSourceVn { get; set; }
            public bool TemperatureIsDisk { get; set; }

            // null = state not readable (not counted); true/false = probed.
            public bool? TpmEnabled { get; set; }
            public bool? TpmActivated { get; set; }

            public int Score { get; set; }
            public List<Deduction> Deductions { get; set; }
            public List<string> NotCountedEn { get; set; }
            public List<string> NotCountedVn { get; set; }

            public OverviewSnapshot()
            {
                MachineName = Environment.MachineName;
                MachineModel = string.Empty;
                OsCaption = string.Empty;
                OsDetail = string.Empty;
                CpuName = string.Empty;
                RamType = string.Empty;
                DiskModel = string.Empty;
                DiskInterface = string.Empty;
                DiskMedia = string.Empty;
                DiskHealthStatus = -1;
                SystemDriveLetter = "C:";
                GpuName = string.Empty;
                GpuDetail = string.Empty;
                GpuDriver = string.Empty;
                BatteryPercent = -1;
                BatteryStatusCode = -1;
                BatteryHealthPercent = -1;
                BatteryWearPercent = -1;
                DriverProblemNames = new List<string>();
                TemperatureSourceEn = string.Empty;
                TemperatureSourceVn = string.Empty;
                Deductions = new List<Deduction>();
                NotCountedEn = new List<string>();
                NotCountedVn = new List<string>();
            }
        }

        internal sealed class LiveExtras {
            public int? ClockMhz { get; set; }
            public double? TemperatureC { get; set; }
            public double? TemperatureMaxC { get; set; }
            public bool TemperatureIsDisk { get; set; }
            public string TemperatureSourceEn { get; set; }
            public string TemperatureSourceVn { get; set; }
            public int? BatteryPercent { get; set; }
            public int BatteryStatusCode { get; set; }
            public LiveExtras()
            {
                BatteryStatusCode = -1;
                TemperatureSourceEn = string.Empty;
                TemperatureSourceVn = string.Empty;
            }
        }

        /// <summary>
        /// One live sample for the Overview bars/charts: the shared Dashboard
        /// LiveMonitor snapshot plus clock/temperature/battery extras.
        /// Temperature WMI is refreshed at most every 5 s (it is the slowest
        /// query and temperatures do not move meaningfully in 1 s); the
        /// cached value is still a real probed value, never interpolated.
        /// </summary>
        internal sealed class LiveSampler : IDisposable {
            readonly SystemDashboardHelper.LiveMonitor _monitor =
                new SystemDashboardHelper.LiveMonitor();
            LiveExtras _cachedTemp;
            DateTime _tempReadUtc = DateTime.MinValue;
            bool _disposed;

            public void ResetBaselines()
            {
                _monitor.ResetBaselines();
            }

            public SystemDashboardHelper.LiveSnapshot Sample(out LiveExtras extras)
            {
                SystemDashboardHelper.LiveSnapshot snap = _monitor.Sample();
                extras = ReadExtras();
                return snap;
            }

            LiveExtras ReadExtras()
            {
                LiveExtras extras = new LiveExtras();
                extras.ClockMhz = ReadClockMhz();
                ReadBatteryCharge(extras);
                if (_cachedTemp == null ||
                    (DateTime.UtcNow - _tempReadUtc).TotalSeconds >= 5)
                {
                    _cachedTemp = ReadTemperature();
                    _tempReadUtc = DateTime.UtcNow;
                }
                if (_cachedTemp != null)
                {
                    extras.TemperatureC = _cachedTemp.TemperatureC;
                    extras.TemperatureMaxC = _cachedTemp.TemperatureMaxC;
                    extras.TemperatureIsDisk = _cachedTemp.TemperatureIsDisk;
                    extras.TemperatureSourceEn = _cachedTemp.TemperatureSourceEn;
                    extras.TemperatureSourceVn = _cachedTemp.TemperatureSourceVn;
                }
                return extras;
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                _monitor.Dispose();
            }
        }

        // ---------------------------------------------------------- collect

        internal static OverviewSnapshot Collect()
        {
            OverviewSnapshot snap = new OverviewSnapshot();
            snap.CollectedLocal = DateTime.Now;
            snap.IsAdministrator = IsAdministrator();
            CollectMachineAndOs(snap);
            CollectCpu(snap);
            CollectRam(snap);
            CollectDisk(snap);
            CollectSystemDrive(snap);
            CollectGpu(snap);
            CollectBattery(snap);
            CollectDrivers(snap);
            CollectShutdowns(snap);
            LiveExtras temp = ReadTemperature();
            if (temp != null && temp.TemperatureC.HasValue)
            {
                snap.TemperatureC = temp.TemperatureC;
                snap.TemperatureMaxC = temp.TemperatureMaxC;
                snap.TemperatureIsDisk = temp.TemperatureIsDisk;
                snap.TemperatureSourceEn = temp.TemperatureSourceEn;
                snap.TemperatureSourceVn = temp.TemperatureSourceVn;
            }
            CollectTpm(snap);
            Score(snap, null);
            return snap;
        }

        internal static bool IsAdministrator()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch { return false; }
        }

        static void CollectMachineAndOs(OverviewSnapshot snap)
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT Manufacturer, Model FROM Win32_ComputerSystem"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            string maker = Clean(row["Manufacturer"]);
                            string model = Clean(row["Model"]);
                            if (IsPlaceholder(model)) model = string.Empty;
                            if (IsPlaceholder(maker)) maker = string.Empty;
                            snap.MachineModel = (maker + " " + model).Trim();
                            break;
                        }
                    }
                }
            }
            catch { /* hostname fallback stays */ }

            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT Caption, Version, BuildNumber FROM Win32_OperatingSystem"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            snap.OsCaption = Clean(row["Caption"]);
                            string version = Clean(row["Version"]);
                            string build = Clean(row["BuildNumber"]);
                            snap.OsDetail = (Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit") +
                                (version.Length > 0 ? " · " + version : string.Empty) +
                                (build.Length > 0 ? " · build " + build : string.Empty);
                            break;
                        }
                    }
                }
            }
            catch { /* fallback below */ }
            if (snap.OsCaption.Length == 0)
            {
                try { snap.OsCaption = Utilities.GetOS(); }
                catch { snap.OsCaption = "Windows"; }
                snap.OsDetail = Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit";
            }
        }

        static void CollectCpu(OverviewSnapshot snap)
        {
            // Same dedupe as HardwarePanel: identical processor entries (VMs
            // report one per vCPU) are grouped, cores/threads summed once.
            Dictionary<string, List<CPU>> byName = new Dictionary<string, List<CPU>>();
            foreach (CPU cpu in IndiciumHelper.GetCPUs())
            {
                string name = string.IsNullOrWhiteSpace(cpu.Name) ? "Processor" : cpu.Name.Trim();
                List<CPU> list;
                if (!byName.TryGetValue(name, out list))
                {
                    list = new List<CPU>();
                    byName[name] = list;
                }
                list.Add(cpu);
            }
            foreach (KeyValuePair<string, List<CPU>> pair in byName)
            {
                if (snap.CpuName.Length == 0) snap.CpuName = pair.Key;
                foreach (CPU cpu in pair.Value)
                {
                    snap.PhysicalCores += (int)cpu.Cores;
                    snap.LogicalProcessors += (int)cpu.LogicalCpus;
                }
            }
            // One logical-thread source everywhere (summary, health card,
            // live bar): Environment.ProcessorCount is what the live
            // sampler actually measures. Some VMs (Parallels) report a
            // single 1-core/1-thread WMI processor while Windows exposes
            // more logical processors; showing "1 / 1" next to a live
            // "8 logical threads" bar was contradictory. When WMI
            // under-reports, trust ProcessorCount for threads and mark
            // physical cores unknown (0) instead of inventing them.
            if (snap.LogicalProcessors < Environment.ProcessorCount)
            {
                if (snap.PhysicalCores >= snap.LogicalProcessors)
                    snap.PhysicalCores = 0;
                snap.LogicalProcessors = Environment.ProcessorCount;
            }
            snap.MaxClockMhz = ReadMaxClockMhz();
        }

        static void CollectRam(OverviewSnapshot snap)
        {
            HashSet<string> seen = new HashSet<string>();
            foreach (RAM ram in IndiciumHelper.GetRAM())
            {
                string slot = !string.IsNullOrWhiteSpace(ram.DeviceLocator)
                    ? ram.DeviceLocator.Trim()
                    : !string.IsNullOrWhiteSpace(ram.BankLabel)
                        ? ram.BankLabel.Trim()
                        : "Module " + (snap.RamModules + 1);
                if (!seen.Add(slot + "|" + ram.Capacity.Bytes)) continue;
                snap.RamModules++;
                snap.RamTotalBytes += (long)Math.Round(ram.Capacity.Bytes);
                if ((int)ram.Speed > snap.RamSpeedMhz) snap.RamSpeedMhz = (int)ram.Speed;
                if (snap.RamType.Length == 0 && !string.IsNullOrWhiteSpace(ram.MemoryType))
                    snap.RamType = ram.MemoryType.Trim();
            }
        }

        static void CollectDisk(OverviewSnapshot snap)
        {
            long bestScore = -1;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    @"root\Microsoft\Windows\Storage",
                    "SELECT FriendlyName, HealthStatus, MediaType, BusType, Size FROM MSFT_PhysicalDisk"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            int health = SafeInt(row["HealthStatus"], -1);
                            if (health >= 0 && health > snap.DiskHealthStatus)
                                snap.DiskHealthStatus = health;
                            long size = SafeLong(row["Size"], 0);
                            int media = SafeInt(row["MediaType"], 0);
                            // Summary disk = largest SSD if any, else largest disk:
                            // the drive a beginner means by "my SSD/disk".
                            long score = size + (media == 4 ? (long)4e12 : 0);
                            if (score > bestScore)
                            {
                                bestScore = score;
                                snap.DiskModel = Clean(row["FriendlyName"]);
                                snap.DiskInterface =
                                    HardwareDiagnosticsHelper.BusTypeText(SafeInt(row["BusType"], 0));
                                snap.DiskMedia = media == 4 ? "SSD" : media == 3 ? "HDD"
                                    : media == 5 ? "SCM" : "Disk";
                                snap.DiskCapacityBytes = size;
                            }
                        }
                    }
                }
            }
            catch { /* Win32_DiskDrive fallback below */ }

            if (snap.DiskModel.Length == 0)
            {
                foreach (Disk disk in IndiciumHelper.GetDisks())
                {
                    if (string.IsNullOrWhiteSpace(disk.Model)) continue;
                    snap.DiskModel = disk.Model.Trim();
                    snap.DiskInterface = string.IsNullOrWhiteSpace(disk.InterfaceType)
                        ? string.Empty : disk.InterfaceType.Trim();
                    snap.DiskMedia = string.IsNullOrWhiteSpace(disk.MediaType)
                        ? "Disk" : disk.MediaType.Trim();
                    snap.DiskCapacityBytes = (long)Math.Round(disk.Capacity.Bytes);
                    break;
                }
            }

            // SMART failure prediction via the existing Diagnostics collector.
            try
            {
                foreach (HardwareDiagnosticsHelper.DiagnosticResult result
                    in HardwareDiagnosticsHelper.DiskSmart())
                {
                    if (result.TestName != "SMART failure prediction") continue;
                    if (result.ResultStatus == HardwareDiagnosticsHelper.Status.Fail)
                    {
                        snap.SmartExposed = true;
                        snap.SmartFailurePredicted = true;
                    }
                    else if (result.ResultStatus == HardwareDiagnosticsHelper.Status.Pass)
                    {
                        snap.SmartExposed = true;
                    }
                }
            }
            catch { /* not exposed stays honest */ }
        }

        static void CollectSystemDrive(OverviewSnapshot snap)
        {
            try
            {
                string root = Path.GetPathRoot(Environment.SystemDirectory);
                if (string.IsNullOrEmpty(root)) root = @"C:\";
                snap.SystemDriveLetter = root.TrimEnd('\\');
                DriveInfo drive = new DriveInfo(root);
                if (drive.IsReady)
                {
                    snap.SystemDriveTotalBytes = drive.TotalSize;
                    snap.SystemDriveFreeBytes = drive.AvailableFreeSpace;
                }
            }
            catch { /* zeros render as N/A */ }
        }

        static void CollectGpu(OverviewSnapshot snap)
        {
            HashSet<string> seen = new HashSet<string>();
            foreach (GPU gpu in IndiciumHelper.GetGPUs())
            {
                string name = string.IsNullOrWhiteSpace(gpu.Name) ? string.Empty : gpu.Name.Trim();
                if (name.Length == 0 || !seen.Add(name.ToLowerInvariant())) continue;
                if (snap.GpuName.Length > 0) continue; // first adapter is the summary
                snap.GpuName = name;
                snap.GpuDriver = string.IsNullOrWhiteSpace(gpu.DriverVersion)
                    ? string.Empty : gpu.DriverVersion.Trim();
                snap.GpuMemoryBytes = (long)Math.Round(gpu.Memory.Bytes);
            }
            if (snap.GpuName.Length > 0) { BuildGpuDetail(snap); return; }
            // Fallback: some VM/basic-display adapters are missed by the
            // Indicium collector but still listed by Win32_VideoController
            // (documented WMI class: Name/DriverVersion/AdapterRAM).
            // AdapterRAM is a uint32 and capped/unreliable on modern GPUs,
            // so it is only ever shown as "reported memory".
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT Name, DriverVersion, AdapterRAM FROM Win32_VideoController"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            string name = Clean(row["Name"]);
                            if (name.Length == 0) continue;
                            snap.GpuName = name;
                            snap.GpuDriver = Clean(row["DriverVersion"]);
                            snap.GpuMemoryBytes = SafeLong(row["AdapterRAM"], 0);
                            break;
                        }
                    }
                }
            }
            catch { /* no adapter exposed: panel shows Not exposed */ }
            BuildGpuDetail(snap);
        }

        static void BuildGpuDetail(OverviewSnapshot snap)
        {
            // English fallback text; the panel re-formats EN/VN from the
            // structured GpuDriver/GpuMemoryBytes fields.
            snap.GpuDetail = (snap.GpuDriver.Length > 0
                    ? "driver " + snap.GpuDriver : "driver not exposed") +
                (snap.GpuMemoryBytes > 0
                    ? " \u00b7 reported memory " +
                      HardwareDiagnosticsHelper.GiB(snap.GpuMemoryBytes) +
                      " (shared on integrated graphics)"
                    : string.Empty);
        }

        static void CollectBattery(OverviewSnapshot snap)
        {
            long design = 0, full = 0;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT EstimatedChargeRemaining, BatteryStatus, DesignCapacity, FullChargeCapacity FROM Win32_Battery"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            snap.BatteryPresent = true;
                            snap.BatteryPercent = SafeInt(row["EstimatedChargeRemaining"], -1);
                            snap.BatteryStatusCode = SafeInt(row["BatteryStatus"], -1);
                            design = SafeLong(row["DesignCapacity"], 0);
                            full = SafeLong(row["FullChargeCapacity"], 0);
                            break;
                        }
                    }
                }
            }
            catch { /* no battery data */ }

            if (!snap.BatteryPresent) return;
            // root\WMI capacity classes are the reliable source on most
            // laptops (same sources HardwareDiagnosticsHelper.BatteryHealth
            // uses; Win32_Battery capacities are often blank).
            if (design <= 0)
                design = QueryRootWmiLong("SELECT DesignedCapacity FROM BatteryStaticData", "DesignedCapacity");
            if (full <= 0)
                full = QueryRootWmiLong("SELECT FullChargedCapacity FROM BatteryFullChargedCapacity", "FullChargedCapacity");
            if (design > 0 && full > 0)
            {
                snap.BatteryHealthPercent = Math.Min(100.0, 100.0 * full / design);
                snap.BatteryWearPercent = Math.Max(0, 100.0 - snap.BatteryHealthPercent);
            }
        }

        static void CollectDrivers(OverviewSnapshot snap)
        {
            try
            {
                snap.DriverProbeOk = true;
                foreach (DeviceDriverHelper.PnpDeviceInfo device
                    in DeviceDriverHelper.GetPnpDevices(true))
                {
                    // 22 = disabled by user, 45 = not connected: normal states,
                    // counted separately so they never look like failures.
                    if (device.ErrorCode == 22 || device.ErrorCode == 45)
                    {
                        snap.DriverDisabledOrAbsentCount++;
                        continue;
                    }
                    snap.DriverProblemCount++;
                    if (snap.DriverProblemNames.Count < 3 &&
                        !string.IsNullOrWhiteSpace(device.Name))
                        snap.DriverProblemNames.Add(device.Name.Trim());
                }
            }
            catch { snap.DriverProbeOk = false; snap.DriverProblemCount = 0; }
        }

        static void CollectShutdowns(OverviewSnapshot snap)
        {
            try
            {
                List<string> warnings = new List<string>();
                List<SystemDashboardHelper.HistoryEvent> events =
                    SystemDashboardHelper.GetHistory(30, 500, warnings);
                snap.ShutdownHistoryAvailable = true;
                foreach (SystemDashboardHelper.HistoryEvent ev in events)
                {
                    if (ev.Category == "Unexpected Shutdown")
                        snap.UnexpectedShutdowns30d++;
                }
            }
            catch { snap.ShutdownHistoryAvailable = false; }
        }

        static void CollectTpm(OverviewSnapshot snap)
        {
            try
            {
                ManagementScope scope = new ManagementScope(@"root\CIMV2\Security\MicrosoftTpm");
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT * FROM Win32_Tpm")))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        ManagementObject tpm = row as ManagementObject;
                        if (tpm == null) { row.Dispose(); continue; }
                        using (tpm)
                        {
                            snap.TpmEnabled = InvokeTpmBool(tpm, "IsEnabled", "IsEnabled");
                            snap.TpmActivated = InvokeTpmBool(tpm, "IsActivated", "IsActivated");
                        }
                        break;
                    }
                }
            }
            catch { /* no TPM instance / access denied: not counted */ }
        }

        static bool? InvokeTpmBool(ManagementObject tpm, string method, string outName)
        {
            try
            {
                using (ManagementBaseObject result = tpm.InvokeMethod(method, null, null))
                {
                    if (result == null) return null;
                    object value = result[outName];
                    if (value == null) return null;
                    return Convert.ToBoolean(value, CultureInfo.InvariantCulture);
                }
            }
            catch { return null; }
        }

        // ---------------------------------------------------------- live extras

        internal static int? ReadClockMhz()
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT CurrentClockSpeed FROM Win32_Processor"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            int mhz = SafeInt(row["CurrentClockSpeed"], 0);
                            // Many firmwares report a fixed base clock here; the
                            // panel labels it "reported clock", never boost.
                            return mhz > 0 ? (int?)mhz : null;
                        }
                    }
                }
            }
            catch { /* honest N/A */ }
            return null;
        }

        static int ReadMaxClockMhz()
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT MaxClockSpeed FROM Win32_Processor"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            int mhz = SafeInt(row["MaxClockSpeed"], 0);
                            if (mhz > 0) return mhz;
                        }
                    }
                }
            }
            catch { /* 0 = not exposed */ }
            return 0;
        }

        static void ReadBatteryCharge(LiveExtras extras)
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT EstimatedChargeRemaining, BatteryStatus FROM Win32_Battery"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            int pct = SafeInt(row["EstimatedChargeRemaining"], -1);
                            extras.BatteryPercent = pct >= 0 ? (int?)Math.Min(100, pct) : null;
                            extras.BatteryStatusCode = SafeInt(row["BatteryStatus"], -1);
                            return;
                        }
                    }
                }
            }
            catch { /* desktop/VM: stays null */ }
        }

        /// <summary>
        /// Disk temperature first (a real device sensor), ACPI thermal zone
        /// second (labelled a zone, not CPU core). Null when neither is
        /// exposed - the caller shows "—" with the reason.
        /// </summary>
        internal static LiveExtras ReadTemperature()
        {
            LiveExtras extras = new LiveExtras();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    @"root\Microsoft\Windows\Storage",
                    "SELECT Temperature, TemperatureMax FROM MSFT_StorageReliabilityCounter"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            long temp = SafeLong(row["Temperature"], -1);
                            long tempMax = SafeLong(row["TemperatureMax"], -1);
                            if (temp > 0 && temp < 150)
                            {
                                extras.TemperatureC = temp;
                                extras.TemperatureMaxC = tempMax > 0 ? (double?)tempMax : null;
                                extras.TemperatureIsDisk = true;
                                extras.TemperatureSourceEn = "disk sensor (MSFT_StorageReliabilityCounter)";
                                extras.TemperatureSourceVn = "cảm biến ổ đĩa (MSFT_StorageReliabilityCounter)";
                                return extras;
                            }
                        }
                    }
                }
            }
            catch { /* fall through to ACPI zone */ }

            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    @"root\WMI",
                    "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            long raw = SafeLong(row["CurrentTemperature"], -1);
                            if (raw <= 0) continue;
                            double celsius = raw / 10.0 - 273.15;
                            // Reject implausible firmware placeholders.
                            if (celsius < 0 || celsius > 130) continue;
                            extras.TemperatureC = celsius;
                            extras.TemperatureIsDisk = false;
                            extras.TemperatureSourceEn = "ACPI thermal zone (not a CPU-core sensor)";
                            extras.TemperatureSourceVn = "vùng nhiệt ACPI (không phải cảm biến lõi CPU)";
                            return extras;
                        }
                    }
                }
            }
            catch { /* not exposed */ }
            return extras;
        }

        internal static string BatteryStateEn(int statusCode)
        {
            switch (statusCode)
            {
                case 1: return "on battery (discharging)";
                case 2: return "on AC power";
                case 3: return "fully charged";
                case 4: return "low";
                case 5: return "critical";
                case 6: return "charging";
                case 7: return "charging (high)";
                case 8: return "charging (low)";
                case 9: return "charging (critical)";
                case 11: return "partially charged";
                default: return "state not exposed";
            }
        }

        internal static string BatteryStateVn(int statusCode)
        {
            switch (statusCode)
            {
                case 1: return "đang dùng pin (xả)";
                case 2: return "đang cắm nguồn AC";
                case 3: return "đã đầy";
                case 4: return "pin yếu";
                case 5: return "pin rất yếu";
                case 6: return "đang sạc";
                case 7: return "đang sạc (mức cao)";
                case 8: return "đang sạc (mức thấp)";
                case 9: return "đang sạc (rất thấp)";
                case 11: return "sạc một phần";
                default: return "không đọc được trạng thái";
            }
        }

        // ---------------------------------------------------------- scoring

        /// <summary>
        /// (Re)computes score/deductions/not-counted from probed snapshot
        /// fields plus the latest live RAM pressure (null before the first
        /// live sample: RAM pressure is then listed as not counted yet).
        /// Pure arithmetic over the snapshot - safe to call on every sample;
        /// the panel only re-renders when the score actually changes.
        /// </summary>
        internal static void Score(OverviewSnapshot snap, double? ramUsedPercent)
        {
            List<Deduction> deductions = new List<Deduction>();
            List<string> notEn = new List<string>();
            List<string> notVn = new List<string>();

            if (!snap.ShutdownHistoryAvailable)
            {
                notEn.Add("Unexpected shutdowns (history not readable)");
                notVn.Add("Tắt máy bất ngờ (không đọc được lịch sử)");
            }
            else if (snap.UnexpectedShutdowns30d > 0)
            {
                int points = snap.UnexpectedShutdowns30d >= 6 ? 10
                    : snap.UnexpectedShutdowns30d >= 3 ? 6 : 3;
                deductions.Add(new Deduction
                {
                    Points = points,
                    TitleEn = "Unexpected shutdowns",
                    TitleVn = "Tắt máy bất ngờ",
                    DetailEn = snap.UnexpectedShutdowns30d + " in the last 30 days (power loss, crash or forced off).",
                    DetailVn = snap.UnexpectedShutdowns30d + " lần trong 30 ngày qua (mất điện, treo máy hoặc tắt cưỡng bức)."
                });
            }

            double freePct = snap.SystemDriveTotalBytes > 0
                ? 100.0 * snap.SystemDriveFreeBytes / snap.SystemDriveTotalBytes : -1;
            if (freePct < 0)
            {
                notEn.Add("System drive free space (not readable)");
                notVn.Add("Dung lượng trống ổ hệ thống (không đọc được)");
            }
            else if (freePct < 15)
            {
                deductions.Add(new Deduction
                {
                    Points = freePct < 10 ? 15 : 8,
                    TitleEn = "System drive nearly full",
                    TitleVn = "Ổ hệ thống gần đầy",
                    DetailEn = snap.SystemDriveLetter + " has " +
                        freePct.ToString("0.0", CultureInfo.InvariantCulture) +
                        "% free. Windows updates and apps need headroom - run Quick Cleanup.",
                    DetailVn = snap.SystemDriveLetter + " còn trống " +
                        freePct.ToString("0.0", CultureInfo.InvariantCulture) +
                        "%. Windows Update và ứng dụng cần khoảng trống - hãy chạy Dọn dẹp nhanh."
                });
            }

            if (snap.SmartFailurePredicted || snap.DiskHealthStatus == 2)
            {
                deductions.Add(new Deduction
                {
                    Points = 25,
                    TitleEn = "Disk failure predicted / unhealthy",
                    TitleVn = "Ổ đĩa dự báo hỏng / không khỏe",
                    DetailEn = "Back up important data now and plan drive replacement.",
                    DetailVn = "Sao lưu dữ liệu quan trọng ngay và lên kế hoạch thay ổ."
                });
            }
            else if (snap.DiskHealthStatus == 1)
            {
                deductions.Add(new Deduction
                {
                    Points = 12,
                    TitleEn = "Disk health warning",
                    TitleVn = "Cảnh báo sức khỏe ổ đĩa",
                    DetailEn = "Windows Storage reports a warning state for a physical disk.",
                    DetailVn = "Windows Storage báo trạng thái cảnh báo cho một ổ vật lý."
                });
            }
            else if (snap.DiskHealthStatus < 0 && !snap.SmartExposed)
            {
                notEn.Add("Disk SMART/health (not exposed by this disk/bus)");
                notVn.Add("SMART/sức khỏe ổ đĩa (ổ/bus này không cung cấp)");
            }

            if (!snap.BatteryPresent)
            {
                notEn.Add("Battery wear (no battery - desktop/VM)");
                notVn.Add("Độ chai pin (không có pin - máy bàn/VM)");
            }
            else if (snap.BatteryHealthPercent < 0)
            {
                notEn.Add("Battery wear (capacity not exposed by firmware)");
                notVn.Add("Độ chai pin (firmware không cung cấp dung lượng)");
            }
            else if (snap.BatteryHealthPercent < 80)
            {
                deductions.Add(new Deduction
                {
                    Points = snap.BatteryHealthPercent < 60 ? 12 : 6,
                    TitleEn = "Battery wear",
                    TitleVn = "Pin đã chai",
                    DetailEn = "Full-charge capacity is " +
                        snap.BatteryHealthPercent.ToString("0", CultureInfo.InvariantCulture) +
                        "% of design (wear " +
                        snap.BatteryWearPercent.ToString("0", CultureInfo.InvariantCulture) +
                        "%). Below 80% is the usual replacement threshold.",
                    DetailVn = "Dung lượng sạc đầy còn " +
                        snap.BatteryHealthPercent.ToString("0", CultureInfo.InvariantCulture) +
                        "% so với thiết kế (chai " +
                        snap.BatteryWearPercent.ToString("0", CultureInfo.InvariantCulture) +
                        "%). Dưới 80% thường nên thay pin."
                });
            }

            if (!snap.DriverProbeOk)
            {
                notEn.Add("Drivers/devices (probe failed)");
                notVn.Add("Driver/thiết bị (kiểm tra thất bại)");
            }
            else if (snap.DriverProblemCount > 0)
            {
                deductions.Add(new Deduction
                {
                    Points = snap.DriverProblemCount >= 3 ? 8 : 4,
                    TitleEn = "Driver/device problems",
                    TitleVn = "Lỗi driver/thiết bị",
                    DetailEn = snap.DriverProblemCount + " device(s) report an error" +
                        (snap.DriverProblemNames.Count > 0
                            ? " (" + string.Join(", ", snap.DriverProblemNames.ToArray()) + ")"
                            : string.Empty) + ". See Devices & Drivers.",
                    DetailVn = snap.DriverProblemCount + " thiết bị báo lỗi" +
                        (snap.DriverProblemNames.Count > 0
                            ? " (" + string.Join(", ", snap.DriverProblemNames.ToArray()) + ")"
                            : string.Empty) + ". Xem mục Devices & Drivers."
                });
            }

            if (!ramUsedPercent.HasValue)
            {
                notEn.Add("RAM pressure (waiting for first live sample)");
                notVn.Add("Áp lực RAM (đang chờ mẫu trực tiếp đầu tiên)");
            }
            else if (ramUsedPercent.Value >= 90)
            {
                deductions.Add(new Deduction
                {
                    Points = ramUsedPercent.Value >= 95 ? 10 : 5,
                    TitleEn = "RAM pressure",
                    TitleVn = "RAM đang quá tải",
                    DetailEn = ramUsedPercent.Value.ToString("0", CultureInfo.InvariantCulture) +
                        "% of physical memory in use at last sample - paging makes the machine slow.",
                    DetailVn = ramUsedPercent.Value.ToString("0", CultureInfo.InvariantCulture) +
                        "% RAM đang dùng ở mẫu gần nhất - tràn sang ổ đĩa làm máy chậm."
                });
            }

            if (!snap.TemperatureC.HasValue)
            {
                notEn.Add("Temperature (no disk/ACPI sensor exposed)");
                notVn.Add("Nhiệt độ (không có cảm biến ổ đĩa/ACPI)");
            }
            else
            {
                double temp = snap.TemperatureC.Value;
                bool nearMax = snap.TemperatureMaxC.HasValue &&
                    temp >= snap.TemperatureMaxC.Value - 5;
                int points = 0;
                if (snap.TemperatureIsDisk)
                    points = temp >= 80 ? 12 : (temp >= 70 || nearMax) ? 6 : 0;
                else
                    points = temp >= 95 ? 12 : temp >= 85 ? 6 : 0;
                if (points > 0)
                {
                    deductions.Add(new Deduction
                    {
                        Points = points,
                        TitleEn = "High temperature",
                        TitleVn = "Nhiệt độ cao",
                        DetailEn = temp.ToString("0", CultureInfo.InvariantCulture) + " °C from " +
                            snap.TemperatureSourceEn + ". Check airflow, dust and workload.",
                        DetailVn = temp.ToString("0", CultureInfo.InvariantCulture) + " °C từ " +
                            snap.TemperatureSourceVn + ". Kiểm tra luồng gió, bụi và tải công việc."
                    });
                }
            }

            if (!snap.TpmEnabled.HasValue && !snap.TpmActivated.HasValue)
            {
                notEn.Add("TPM (state not readable on this machine)");
                notVn.Add("TPM (không đọc được trạng thái trên máy này)");
            }
            else if (snap.TpmEnabled == false || snap.TpmActivated == false)
            {
                deductions.Add(new Deduction
                {
                    Points = 4,
                    TitleEn = "TPM disabled / not activated",
                    TitleVn = "TPM bị tắt / chưa kích hoạt",
                    DetailEn = "BitLocker and Windows Hello work best with TPM enabled in BIOS/UEFI.",
                    DetailVn = "BitLocker và Windows Hello hoạt động tốt nhất khi bật TPM trong BIOS/UEFI."
                });
            }

            // No documented interface exists for these in this app - always
            // listed so the score never silently pretends to cover them.
            notEn.Add("Fan speed (no documented interface)");
            notVn.Add("Tốc độ quạt (không có giao diện được tài liệu hóa)");
            notEn.Add("GPU utilization (no documented interface)");
            notVn.Add("Mức dùng GPU (không có giao diện được tài liệu hóa)");

            int total = 0;
            foreach (Deduction d in deductions) total += d.Points;
            snap.Score = Math.Max(0, Math.Min(100, 100 - total));
            snap.Deductions = deductions;
            snap.NotCountedEn = notEn;
            snap.NotCountedVn = notVn;
        }

        internal static string GradeEn(int score)
        {
            if (score >= 90) return "Excellent";
            if (score >= 75) return "Good";
            if (score >= 60) return "Fair";
            if (score >= 40) return "Poor";
            return "Critical";
        }

        internal static string GradeVn(int score)
        {
            if (score >= 90) return "Rất tốt";
            if (score >= 75) return "Tốt";
            if (score >= 60) return "Trung bình";
            if (score >= 40) return "Kém";
            return "Nghiêm trọng";
        }

        // ---------------------------------------------------------- helpers


        // ---------------------------------------------------------- widgets
        // Overview widget row (Benchmark/Diagnostics, YARA, CIS,
        // Restore/Undo, Network). Real data only, from existing
        // helpers/stores; every field has an honest unknown state
        // (-1 / empty / false) that the panel renders as N/A or
        // "Not run yet" - never an invented score.

        internal sealed class WidgetData {
            // Last diagnostics suite from ScanHistoryStore (Kind=Diagnostic).
            public bool DiagHasRun;
            public string DiagTitle = string.Empty;
            public string DiagStatus = string.Empty;
            public DateTime DiagLocal;
            public int DiagPass = -1;
            public int DiagWarn = -1;
            public int DiagFail = -1;
            // YARA engine/rules/last scan.
            public bool YaraEngineFound;
            public string YaraEngineVersion = string.Empty;
            public int YaraRuleCount = -1;
            public int YaraLastFindings = -1;   // -1 = no scan recorded
            public DateTime YaraLastLocal;
            public bool YaraHasLast;
            // CIS app score (CisBenchmarkHelper probe + ComputeScore).
            public bool CisProbed;
            public int CisPercent = -1;
            public int CisPass;
            public int CisApplicable;
            public int CisFail;
            public int CisNotApplicable;
            // Restore points + undoable tweak changes.
            public int RestorePointCount = -1;  // -1 = list failed
            public DateTime RestoreLatestLocal;
            public bool RestoreHasLatest;
            public int UndoableCount = -1;
            // Primary network adapter (up, with IPv4 gateway).
            public string NetAdapter = string.Empty;
            public string NetIp = string.Empty;
            public string NetGateway = string.Empty;
            public long NetLatencyMs = -1;      // gateway ping, -1 unknown
            public long NetSpeedBps;
            // Windows updates: Win32_QuickFixEngineering (CBS updates
            // only; InstalledOn format varies, parsed best-effort).
            public int HotfixCount = -1;        // -1 = query failed
            public DateTime HotfixLatestLocal;
            public bool HotfixHasLatest;
            public string HotfixLatestId = string.Empty;
            // Most recent recorded activity (scan/report/tweak).
            public string RecentTitle = string.Empty;
            public DateTime RecentLocal;
            public bool RecentHas;
        }

        /// <summary>Collect widget data. Slow probes (YARA --version,
        /// CIS probe, restore-point WMI, gateway ping) - call off the
        /// UI thread only, together with Collect(). Each section is
        /// isolated: one failure leaves that widget N/A, not the row.</summary>
        internal static WidgetData CollectWidgets()
        {
            WidgetData w = new WidgetData();
            try { CollectDiagWidget(w); } catch { }
            try { CollectYaraWidget(w); } catch { }
            try { CollectCisWidget(w); } catch { }
            try { CollectRestoreWidget(w); } catch { }
            try { CollectNetworkWidget(w); } catch { }
            try { CollectUpdatesWidget(w); } catch { }
            try { CollectRecentWidget(w); } catch { }
            return w;
        }

        static void CollectDiagWidget(WidgetData w)
        {
            foreach (ScanHistoryEntry e in ScanHistoryStore.LoadAll())
            {
                if (!string.Equals(e.Kind, "Diagnostic",
                        StringComparison.OrdinalIgnoreCase)) continue;
                w.DiagHasRun = true;
                w.DiagTitle = e.Title ?? string.Empty;
                w.DiagStatus = e.Status ?? string.Empty;
                w.DiagLocal = e.CreatedUtc.ToLocalTime();
                // Status is recorded as "N pass, N warn, N fail" by
                // DiagnosticsPanel; parse counts, never invent a score.
                w.DiagPass = ParseCount(w.DiagStatus, "pass");
                w.DiagWarn = ParseCount(w.DiagStatus, "warn");
                w.DiagFail = ParseCount(w.DiagStatus, "fail");
                break; // LoadAll is newest first
            }
        }

        static void CollectRecentWidget(WidgetData w)
        {
            foreach (ScanHistoryEntry e in ScanHistoryStore.LoadAll())
            {
                w.RecentHas = true;
                w.RecentTitle = (e.Kind ?? string.Empty) + ": " +
                    (e.Title ?? string.Empty);
                w.RecentLocal = e.CreatedUtc.ToLocalTime();
                break; // newest first
            }
        }

        static int ParseCount(string text, string word)
        {
            if (string.IsNullOrEmpty(text)) return -1;
            Match m = Regex.Match(text, @"(\d+)\s*" + word,
                RegexOptions.IgnoreCase);
            int value;
            return m.Success && int.TryParse(m.Groups[1].Value,
                NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
                ? value : -1;
        }

        static void CollectYaraWidget(WidgetData w)
        {
            string engine = YaraScannerHelper.LocateEngine(null);
            w.YaraEngineFound = !string.IsNullOrEmpty(engine);
            if (w.YaraEngineFound)
            {
                string version = YaraScannerHelper.GetEngineVersion(engine);
                w.YaraEngineVersion = version ?? string.Empty;
            }
            w.YaraRuleCount = YaraScannerHelper.ListRules().Count;
            YaraScannerHelper.ScanResult last = YaraScannerHelper.ReportStore.Last;
            if (last != null && last.Findings != null)
            {
                w.YaraHasLast = true;
                w.YaraLastFindings = last.Findings.Count;
                w.YaraLastLocal = last.FinishedUtc.ToLocalTime();
                return;
            }
            foreach (ScanHistoryEntry e in ScanHistoryStore.LoadAll())
            {
                if (!string.Equals(e.Kind, "YARA",
                        StringComparison.OrdinalIgnoreCase)) continue;
                w.YaraHasLast = true;
                w.YaraLastLocal = e.CreatedUtc.ToLocalTime();
                int matches = ParseCount(e.Status, "match");
                w.YaraLastFindings = matches;
                break;
            }
        }

        static void CollectCisWidget(WidgetData w)
        {
            List<CisBenchmarkHelper.CisControl> controls =
                CisBenchmarkHelper.GetWindows11Controls();
            CisBenchmarkHelper.ProbeAll(controls);
            CisBenchmarkHelper.CisScore score =
                CisBenchmarkHelper.ComputeScore(controls);
            w.CisProbed = true;
            w.CisPercent = score.Applicable > 0 ? score.Percent : -1;
            w.CisPass = score.Pass;
            w.CisApplicable = score.Applicable;
            w.CisFail = score.Fail;
            w.CisNotApplicable = score.NotApplicable;
        }

        static void CollectRestoreWidget(WidgetData w)
        {
            string error;
            List<RestorePointInfo> points =
                TweakUndoHelper.ListRestorePoints(out error);
            if (points != null && string.IsNullOrEmpty(error))
            {
                w.RestorePointCount = points.Count;
                foreach (RestorePointInfo point in points)
                {
                    if (!w.RestoreHasLatest ||
                        point.CreationTimeLocal > w.RestoreLatestLocal)
                    {
                        w.RestoreHasLatest = true;
                        w.RestoreLatestLocal = point.CreationTimeLocal;
                    }
                }
            }
            int undoable = 0;
            foreach (TweakUndoEntry entry in TweakUndoHelper.LoadAll())
            {
                if (entry.Kind == "TweakChange" && entry.Status == "Recorded")
                    undoable++;
            }
            w.UndoableCount = undoable;
        }

        static void CollectNetworkWidget(WidgetData w)
        {
            // System.Net.NetworkInformation (documented .NET API):
            // first operational adapter with an IPv4 address + gateway
            // is the primary LAN adapter for this summary.
            foreach (NetworkInterface nic in
                NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;
                IPInterfaceProperties props;
                try { props = nic.GetIPProperties(); }
                catch { continue; }
                string ip = string.Empty;
                foreach (UnicastIPAddressInformation addr in props.UnicastAddresses)
                {
                    if (addr.Address.AddressFamily == AddressFamily.InterNetwork)
                    { ip = addr.Address.ToString(); break; }
                }
                string gateway = string.Empty;
                foreach (GatewayIPAddressInformation gw in props.GatewayAddresses)
                {
                    if (gw.Address.AddressFamily == AddressFamily.InterNetwork &&
                        !gw.Address.Equals(IPAddress.Any))
                    { gateway = gw.Address.ToString(); break; }
                }
                if (ip.Length == 0 || gateway.Length == 0) continue;
                w.NetAdapter = nic.Name ?? string.Empty;
                w.NetIp = ip;
                w.NetGateway = gateway;
                try { w.NetSpeedBps = nic.Speed; } catch { w.NetSpeedBps = 0; }
                break;
            }
            if (w.NetGateway.Length == 0) return;
            // One short ICMP echo to the gateway (LAN only, 800 ms cap);
            // failure/timeout stays unknown (-1), never shown as 0 ms.
            try
            {
                using (Ping ping = new Ping())
                {
                    PingReply reply = ping.Send(w.NetGateway, 800);
                    if (reply != null && reply.Status == IPStatus.Success)
                        w.NetLatencyMs = reply.RoundtripTime;
                }
            }
            catch { w.NetLatencyMs = -1; }
        }

        static void CollectUpdatesWidget(WidgetData w)
        {
            // Same source as the report collector: Win32_QuickFix-
            // Engineering. Count + newest parseable InstalledOn only;
            // no pending-update claim is made from this class.
            int count = 0;
            using (ManagementObjectSearcher searcher =
                new ManagementObjectSearcher(
                    "SELECT HotFixID, InstalledOn FROM Win32_QuickFixEngineering"))
            {
                foreach (ManagementObject item in searcher.Get())
                {
                    count++;
                    string installed = Convert.ToString(item["InstalledOn"],
                        CultureInfo.InvariantCulture);
                    DateTime parsed;
                    if (!string.IsNullOrWhiteSpace(installed) &&
                        (DateTime.TryParse(installed,
                            CultureInfo.InvariantCulture,
                            DateTimeStyles.None, out parsed) ||
                         DateTime.TryParse(installed,
                            CultureInfo.CurrentCulture,
                            DateTimeStyles.None, out parsed)))
                    {
                        if (!w.HotfixHasLatest || parsed > w.HotfixLatestLocal)
                        {
                            w.HotfixHasLatest = true;
                            w.HotfixLatestLocal = parsed;
                            w.HotfixLatestId = Convert.ToString(
                                item["HotFixID"],
                                CultureInfo.InvariantCulture) ?? string.Empty;
                        }
                    }
                }
            }
            w.HotfixCount = count;
        }

        static bool IsPlaceholder(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return true;
            string v = value.Trim().ToLowerInvariant();
            return v.Contains("to be filled") || v.Contains("default string") ||
                v.Contains("system product") || v == "none" || v == "unknown";
        }

        static string Clean(object value)
        {
            string text = value == null ? string.Empty
                : Convert.ToString(value, CultureInfo.InvariantCulture);
            return string.IsNullOrWhiteSpace(text) ? string.Empty : text.Trim();
        }

        static int SafeInt(object value, int fallback)
        {
            if (value == null) return fallback;
            try { return Convert.ToInt32(value, CultureInfo.InvariantCulture); }
            catch { return fallback; }
        }

        static long SafeLong(object value, long fallback)
        {
            if (value == null) return fallback;
            try { return Convert.ToInt64(value, CultureInfo.InvariantCulture); }
            catch { return fallback; }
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
                            long value = SafeLong(row[property], 0);
                            if (value > 0) return value;
                        }
                    }
                }
            }
            catch { /* class not implemented by this firmware */ }
            return 0;
        }
    }
}
