using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace Optimizer {
    /// <summary>
    /// Data layer for DashboardPanel. Two clearly separated concerns:
    ///  1. LiveMonitor  - real-time CPU / RAM / Disk / Network sampling (no UI code).
    ///  2. GetHistory   - Windows reliability timeline (Win32_ReliabilityRecords + Event Log).
    ///
    /// Sampling deliberately prefers locale-independent Win32 APIs (GetSystemTimes,
    /// GlobalMemoryStatusEx, NetworkInterface statistics) over English performance-counter
    /// names, which do not exist on localized Windows installations. Only the physical-disk
    /// counters still come from PerformanceCounter, and they degrade to "N/A" with a warning
    /// instead of failing the whole dashboard.
    /// </summary>
    internal static class SystemDashboardHelper {
        internal sealed class LiveSnapshot {
            public DateTime TimestampLocal { get; set; }
            public double? CpuPercent { get; set; }
            public double? MemoryUsedPercent { get; set; }
            public long MemoryUsedBytes { get; set; }
            public long MemoryTotalBytes { get; set; }
            public double? DiskBusyPercent { get; set; }
            public double DiskBytesPerSecond { get; set; }
            public double? NetworkUtilizationPercent { get; set; }
            public double NetworkReceivedPerSecond { get; set; }
            public double NetworkSentPerSecond { get; set; }
            public string AdapterSummary { get; set; }
            /// <summary>Which source produced the RAM figures
            /// ("GlobalMemoryStatusEx" or the documented fallback),
            /// for the log/tooltip. Empty when RAM is honestly N/A.</summary>
            public string MemorySource { get; set; }
            public List<string> Warnings { get; set; }
            /// <summary>True when delta metrics (CPU/network) had no baseline yet,
            /// so the UI shows "warming up" instead of a misleading N/A.</summary>
            public bool WarmingUp { get; set; }
        }

        internal sealed class HistoryEvent {
            public DateTime TimeLocal { get; set; }
            public string Category { get; set; }   // Crash / Hang / BSOD / Unexpected Shutdown / Update / Reliability
            public string Source { get; set; }
            public string Product { get; set; }
            public string EventId { get; set; }
            public string Message { get; set; }
        }

        // ------------------------------------------------------------------ live sampling

        internal sealed class LiveMonitor : IDisposable {
            // Sample() runs on a background thread; the lock keeps baseline state
            // consistent if a warm-up reset ever overlaps a timer sample.
            readonly object _gate = new object();
            ulong _prevIdle, _prevKernel, _prevUser;
            bool _hasCpuBaseline;
            long _prevNetReceived, _prevNetSent;
            DateTime _prevNetTimeUtc;
            bool _hasNetBaseline;
            PerformanceCounter _diskBusy;
            PerformanceCounter _diskBytes;
            PerformanceCounter _memAvailable;
            long _memTotalFallback;
            bool _memSourceLogged;
            bool _memFailureLogged;
            string _diskWarning;
            bool _disposed;

            public LiveMonitor()
            {
                try
                {
                    _diskBusy = new PerformanceCounter("PhysicalDisk", "% Disk Time", "_Total", true);
                    _diskBytes = new PerformanceCounter("PhysicalDisk", "Disk Bytes/sec", "_Total", true);
                }
                catch (Exception ex)
                {
                    _diskWarning = "Disk counters unavailable (" + ex.GetType().Name +
                        "). This happens on localized Windows where counter names differ; CPU/RAM/Network still work.";
                    DisposeCounters();
                }
                // Prime every delta baseline up front (disk rate counters return 0
                // on their first NextValue(); CPU/network need a previous reading),
                // so the first real Sample() can already report values.
                ResetBaselines();
            }

            /// <summary>
            /// Captures fresh CPU / network / disk baselines NOW. The panel calls
            /// this when the Live tab is shown or resumed, waits ~450 ms, then
            /// samples - so delta values appear almost immediately and never span
            /// a hidden/paused period (which would average them toward zero).
            /// </summary>
            public void ResetBaselines()
            {
                lock (_gate)
                {
                    _hasCpuBaseline = false;
                    _hasNetBaseline = false;
                    try
                    {
                        ulong idle, kernel, user;
                        if (GetSystemTimes(out idle, out kernel, out user))
                        {
                            _prevIdle = idle; _prevKernel = kernel; _prevUser = user;
                            _hasCpuBaseline = true;
                        }
                    }
                    catch { /* Sample() will surface the failure as a warning */ }
                    try
                    {
                        long received, sent, linkBitsPerSecond;
                        List<string> adapters;
                        ReadNetworkTotals(out received, out sent, out linkBitsPerSecond, out adapters);
                        _prevNetReceived = received;
                        _prevNetSent = sent;
                        _prevNetTimeUtc = DateTime.UtcNow;
                        _hasNetBaseline = true;
                    }
                    catch { /* Sample() will surface the failure as a warning */ }
                    try
                    {
                        if (_diskBusy != null) _diskBusy.NextValue();
                        if (_diskBytes != null) _diskBytes.NextValue();
                    }
                    catch { /* SampleDisk() will surface the failure as a warning */ }
                }
            }

            public LiveSnapshot Sample()
            {
                lock (_gate)
                {
                    LiveSnapshot snap = new LiveSnapshot
                    {
                        TimestampLocal = DateTime.Now,
                        DiskBytesPerSecond = -1,
                        NetworkReceivedPerSecond = -1,
                        NetworkSentPerSecond = -1,
                        AdapterSummary = string.Empty,
                        Warnings = new List<string>()
                    };
                    if (_diskWarning != null) snap.Warnings.Add(_diskWarning);

                    SampleCpu(snap);
                    SampleMemory(snap);
                    SampleDisk(snap);
                    SampleNetwork(snap);
                    return snap;
                }
            }

            void SampleCpu(LiveSnapshot snap)
            {
                try
                {
                    ulong idle, kernel, user;
                    if (!GetSystemTimes(out idle, out kernel, out user))
                    {
                        snap.Warnings.Add("CPU sampling failed: GetSystemTimes returned an error.");
                        return;
                    }
                    if (!_hasCpuBaseline) snap.WarmingUp = true;
                    if (_hasCpuBaseline)
                    {
                        ulong idleDelta = idle - _prevIdle;
                        ulong totalDelta = (kernel - _prevKernel) + (user - _prevUser);
                        if (totalDelta > 0 && idleDelta <= totalDelta)
                        {
                            double busy = 100.0 * (1.0 - (double)idleDelta / totalDelta);
                            if (!double.IsNaN(busy) && !double.IsInfinity(busy))
                                snap.CpuPercent = Math.Max(0, Math.Min(100, busy));
                        }
                    }
                    _prevIdle = idle; _prevKernel = kernel; _prevUser = user;
                    _hasCpuBaseline = true;
                }
                catch (Exception ex)
                {
                    snap.Warnings.Add("CPU sampling failed: " + ex.Message);
                }
            }

            void SampleMemory(LiveSnapshot snap)
            {
                // Primary: GlobalMemoryStatusEx with a STRUCT passed by
                // ref. The previous declaration was a sealed CLASS also
                // passed by ref, i.e. a pointer-to-pointer: the native
                // dwLength check read pointer bytes, failed with
                // ERROR_INVALID_PARAMETER, and RAM was always N/A
                // (owner screenshot). Struct + ref is the canonical
                // MEMORYSTATUSEX marshalling; dwLength must be set to
                // Marshal.SizeOf before the call.
                string primaryError = null;
                try
                {
                    MEMORYSTATUSEX status = new MEMORYSTATUSEX();
                    status.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                    if (GlobalMemoryStatusEx(ref status))
                    {
                        if (status.ullTotalPhys > 0 &&
                            status.ullAvailPhys <= status.ullTotalPhys)
                        {
                            snap.MemoryTotalBytes = (long)status.ullTotalPhys;
                            snap.MemoryUsedBytes =
                                (long)(status.ullTotalPhys - status.ullAvailPhys);
                            snap.MemoryUsedPercent = status.dwMemoryLoad <= 100
                                ? status.dwMemoryLoad
                                : 100.0 * snap.MemoryUsedBytes / snap.MemoryTotalBytes;
                            snap.MemorySource = "GlobalMemoryStatusEx";
                            LogMemorySourceOnce(snap.MemorySource);
                            return;
                        }
                        primaryError = "GlobalMemoryStatusEx returned invalid totals";
                    }
                    else
                    {
                        primaryError = "GlobalMemoryStatusEx failed, Win32 error " +
                            Marshal.GetLastWin32Error();
                    }
                }
                catch (Exception ex)
                {
                    primaryError = "GlobalMemoryStatusEx threw " +
                        ex.GetType().Name + ": " + ex.Message;
                }

                // Documented fallback (only when the primary fails):
                // available RAM from the "Memory\Available MBytes"
                // performance counter, total RAM from WMI
                // Win32_ComputerSystem.TotalPhysicalMemory (cached;
                // Win32_OperatingSystem TotalVisibleMemorySize as the
                // second WMI source). If every source fails, RAM stays
                // honest N/A - never estimated.
                try
                {
                    if (_memAvailable == null)
                        _memAvailable = new PerformanceCounter(
                            "Memory", "Available MBytes", true);
                    double availableMb = _memAvailable.NextValue();
                    long total = MemoryTotalFromWmi();
                    if (total > 0 && !double.IsNaN(availableMb) &&
                        !double.IsInfinity(availableMb) && availableMb >= 0)
                    {
                        long available = (long)(availableMb * 1024.0 * 1024.0);
                        if (available > total) available = total;
                        snap.MemoryTotalBytes = total;
                        snap.MemoryUsedBytes = total - available;
                        snap.MemoryUsedPercent =
                            100.0 * snap.MemoryUsedBytes / total;
                        snap.MemorySource =
                            "fallback: Memory\\Available MBytes + WMI total";
                        LogMemorySourceOnce(snap.MemorySource +
                            " (primary: " + primaryError + ")");
                        return;
                    }
                }
                catch (Exception ex)
                {
                    primaryError += "; fallback threw " +
                        ex.GetType().Name + ": " + ex.Message;
                    if (_memAvailable != null)
                    {
                        _memAvailable.Dispose();
                        _memAvailable = null;
                    }
                }

                snap.MemorySource = string.Empty;
                snap.Warnings.Add("Memory sampling unavailable: " + primaryError);
                if (!_memFailureLogged)
                {
                    _memFailureLogged = true;
                    try { AppLog.Warn("Dashboard", "RAM N/A: " + primaryError); }
                    catch { }
                }
            }

            void LogMemorySourceOnce(string source)
            {
                if (_memSourceLogged) return;
                _memSourceLogged = true;
                try { AppLog.Info("Dashboard", "RAM source: " + source); }
                catch { }
            }

            long MemoryTotalFromWmi()
            {
                if (_memTotalFallback > 0) return _memTotalFallback;
                _memTotalFallback = QueryWmiLong(
                    "SELECT TotalPhysicalMemory FROM Win32_ComputerSystem",
                    "TotalPhysicalMemory");
                if (_memTotalFallback <= 0)
                {
                    // TotalVisibleMemorySize is in kilobytes.
                    long kb = QueryWmiLong(
                        "SELECT TotalVisibleMemorySize FROM Win32_OperatingSystem",
                        "TotalVisibleMemorySize");
                    if (kb > 0) _memTotalFallback = kb * 1024L;
                }
                return _memTotalFallback;
            }

            static long QueryWmiLong(string query, string property)
            {
                try
                {
                    using (ManagementObjectSearcher searcher =
                        new ManagementObjectSearcher(query))
                    using (ManagementObjectCollection rows = searcher.Get())
                    {
                        foreach (ManagementBaseObject row in rows)
                        {
                            using (row)
                            {
                                object value = row[property];
                                if (value != null)
                                    return Convert.ToInt64(value,
                                        CultureInfo.InvariantCulture);
                            }
                        }
                    }
                }
                catch { /* caller falls through to honest N/A */ }
                return 0;
            }

            void SampleDisk(LiveSnapshot snap)
            {
                if (_diskBusy == null || _diskBytes == null) return;
                try
                {
                    // % Disk Time can exceed 100 on parallel/SSD devices; the gauge caps at 100.
                    float busy = _diskBusy.NextValue();
                    float bytes = _diskBytes.NextValue();
                    if (!float.IsNaN(busy) && !float.IsInfinity(busy))
                        snap.DiskBusyPercent = Math.Max(0, busy);
                    if (!float.IsNaN(bytes) && !float.IsInfinity(bytes))
                        snap.DiskBytesPerSecond = Math.Max(0, bytes);
                }
                catch (Exception ex)
                {
                    snap.Warnings.Add("Disk sampling failed: " + ex.Message);
                    DisposeCounters();
                }
            }

            void SampleNetwork(LiveSnapshot snap)
            {
                try
                {
                    long received, sent, linkBitsPerSecond;
                    List<string> adapters;
                    ReadNetworkTotals(out received, out sent, out linkBitsPerSecond, out adapters);
                    // Cap the summary so the gauge detail zone never overflows:
                    // first two adapters, then "+N more".
                    if (adapters.Count == 0)
                        snap.Warnings.Add(
                            "No active network adapter found; network rates are N/A.");
                    snap.AdapterSummary = adapters.Count == 0
                        ? "No active adapter"
                        : adapters.Count <= 2
                            ? string.Join(", ", adapters.ToArray())
                            : adapters[0] + ", " + adapters[1] + " +" + (adapters.Count - 2) + " more";

                    DateTime nowUtc = DateTime.UtcNow;
                    if (!_hasNetBaseline)
                    {
                        snap.WarmingUp = true;
                    }
                    else
                    {
                        double seconds = (nowUtc - _prevNetTimeUtc).TotalSeconds;
                        if (received < _prevNetReceived || sent < _prevNetSent)
                        {
                            // Adapter reset / counter wrap: this delta is
                            // meaningless. Re-baseline (below) and report
                            // warming-up instead of a negative/huge rate
                            // that could poison the gauge paint.
                            snap.WarmingUp = true;
                        }
                        else if (seconds > 0.1 && !double.IsNaN(seconds) &&
                                 !double.IsInfinity(seconds))
                        {
                            double rx = (received - _prevNetReceived) / seconds;
                            double tx = (sent - _prevNetSent) / seconds;
                            if (!double.IsNaN(rx) && !double.IsInfinity(rx) && rx >= 0)
                                snap.NetworkReceivedPerSecond = rx;
                            if (!double.IsNaN(tx) && !double.IsInfinity(tx) && tx >= 0)
                                snap.NetworkSentPerSecond = tx;
                            // nic.Speed is -1 when unknown and can report
                            // absurd values on virtual adapters; only a
                            // plausible link speed may be a denominator.
                            if (linkBitsPerSecond >= 1000000L &&
                                linkBitsPerSecond <= 400000000000L &&
                                snap.NetworkReceivedPerSecond >= 0 &&
                                snap.NetworkSentPerSecond >= 0)
                            {
                                double usedBits = (snap.NetworkReceivedPerSecond +
                                    snap.NetworkSentPerSecond) * 8.0;
                                double util = 100.0 * usedBits / linkBitsPerSecond;
                                if (!double.IsNaN(util) && !double.IsInfinity(util))
                                    snap.NetworkUtilizationPercent =
                                        Math.Max(0, Math.Min(100, util));
                            }
                        }
                        else
                        {
                            snap.WarmingUp = true;
                        }
                    }
                    _prevNetReceived = received;
                    _prevNetSent = sent;
                    _prevNetTimeUtc = nowUtc;
                    _hasNetBaseline = true;
                }
                catch (Exception ex)
                {
                    snap.Warnings.Add("Network sampling failed: " + ex.Message);
                }
            }

            static void ReadNetworkTotals(out long received, out long sent,
                out long linkBitsPerSecond, out List<string> adapters)
            {
                received = 0; sent = 0; linkBitsPerSecond = 0;
                adapters = new List<string>();
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    // Virtual/VPN adapters double-count the physical
                    // adapter's traffic; exclude them from totals.
                    string nicText = (nic.Name + " " + nic.Description).ToLowerInvariant();
                    if (nicText.Contains("virtual") || nicText.Contains("hyper-v") ||
                        nicText.Contains("vmware") || nicText.Contains("virtualbox") ||
                        nicText.Contains("wan miniport") || nicText.Contains("tap-") ||
                        nicText.Contains("vpn")) continue;
                    IPv4InterfaceStatistics stats = nic.GetIPv4Statistics();
                    received += stats.BytesReceived;
                    sent += stats.BytesSent;
                    // Utilization denominator: fastest link, not the sum
                    // of all links (summing understates utilization).
                    if (nic.Speed > linkBitsPerSecond) linkBitsPerSecond = nic.Speed;
                    adapters.Add(nic.Name);
                }
            }

            void DisposeCounters()
            {
                if (_diskBusy != null) { _diskBusy.Dispose(); _diskBusy = null; }
                if (_diskBytes != null) { _diskBytes.Dispose(); _diskBytes = null; }
                if (_memAvailable != null) { _memAvailable.Dispose(); _memAvailable = null; }
            }

            public void Dispose()
            {
                lock (_gate)
                {
                    if (_disposed) return;
                    _disposed = true;
                    DisposeCounters();
                }
            }

            // MEMORYSTATUSEX (Win32): dwLength MUST be initialised to
            // sizeof(MEMORYSTATUSEX) before the call. Declared as a
            // struct and passed by ref - a class passed by ref would
            // hand the native API a pointer-to-pointer and the
            // dwLength check would always fail (the RAM N/A bug).
            [StructLayout(LayoutKind.Sequential)]
            struct MEMORYSTATUSEX {
                public uint dwLength;
                public uint dwMemoryLoad;
                public ulong ullTotalPhys;
                public ulong ullAvailPhys;
                public ulong ullTotalPageFile;
                public ulong ullAvailPageFile;
                public ulong ullTotalVirtual;
                public ulong ullAvailVirtual;
                public ulong ullAvailExtendedVirtual;
            }

            [DllImport("kernel32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

            // FILETIME values are 100-ns intervals; reading them as ulong keeps the delta math exact.
            [DllImport("kernel32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            static extern bool GetSystemTimes(out ulong idleTime, out ulong kernelTime, out ulong userTime);
        }

        // ------------------------------------------------------------------ system history

        /// <summary>
        /// Reliability timeline for the last <paramref name="days"/> days, newest first.
        /// Primary source: Win32_ReliabilityRecords (the data behind Reliability Monitor).
        /// Event Log is merged in for unexpected shutdowns (Kernel-Power 41 / EventLog 6008)
        /// and bugchecks, which the reliability provider does not always surface.
        /// </summary>
        internal static List<HistoryEvent> GetHistory(int days, int maxEvents, List<string> warnings)
        {
            DateTime cutoffLocal = DateTime.Now.AddDays(-Math.Max(1, days));
            List<HistoryEvent> events = new List<HistoryEvent>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            ReadReliabilityRecords(cutoffLocal, events, seen, warnings);
            ReadEventLog("System", new long[] { 41, 6008, 1001 }, cutoffLocal, events, seen, warnings);
            ReadEventLog("Application", new long[] { 1000, 1002 }, cutoffLocal, events, seen, warnings);

            events.Sort((a, b) => b.TimeLocal.CompareTo(a.TimeLocal));
            if (events.Count > maxEvents)
                events.RemoveRange(maxEvents, events.Count - maxEvents);
            return events;
        }

        static void ReadReliabilityRecords(DateTime cutoffLocal, List<HistoryEvent> events,
            HashSet<string> seen, List<string> warnings)
        {
            try
            {
                string cutoffDmtf = ManagementDateTimeConverter.ToDmtfDateTime(cutoffLocal.ToUniversalTime());
                string query = "SELECT TimeGenerated, SourceName, EventIdentifier, ProductName, Message " +
                               "FROM Win32_ReliabilityRecords WHERE TimeGenerated >= '" + cutoffDmtf + "'";
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(query))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementBaseObject obj in results)
                    {
                        using (obj)
                        {
                            string source = SafeString(obj["SourceName"]);
                            string eventId = SafeString(obj["EventIdentifier"]);
                            DateTime timeLocal = ParseWmiDate(obj["TimeGenerated"]);
                            if (timeLocal == DateTime.MinValue || timeLocal < cutoffLocal) continue;

                            HistoryEvent ev = new HistoryEvent
                            {
                                TimeLocal = timeLocal,
                                Source = source,
                                Product = SafeString(obj["ProductName"]),
                                EventId = eventId,
                                Message = CollapseWhitespace(SafeString(obj["Message"])),
                                Category = Classify(source, eventId)
                            };
                            AddIfNew(ev, events, seen);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                warnings.Add("Win32_ReliabilityRecords unavailable: " + ex.Message +
                    " (the reliability provider is disabled by default on Windows Server).");
            }
        }

        static void ReadEventLog(string logName, long[] wantedIds, DateTime cutoffLocal,
            List<HistoryEvent> events, HashSet<string> seen, List<string> warnings)
        {
            try
            {
                using (EventLog log = new EventLog(logName))
                {
                    EventLogEntryCollection entries = log.Entries;
                    int scanned = 0;
                    // Walk newest-first and stop at the cutoff; cap the scan so a huge log
                    // can never stall the panel.
                    for (int i = entries.Count - 1; i >= 0 && scanned < 20000; i--, scanned++)
                    {
                        EventLogEntry entry;
                        try { entry = entries[i]; }
                        catch { continue; }
                        if (entry.TimeGenerated < cutoffLocal) break;

                        long id = entry.InstanceId & 0xFFFF;
                        if (Array.IndexOf(wantedIds, id) < 0) continue;

                        string message;
                        try { message = entry.Message; }
                        catch { message = string.Empty; }

                        HistoryEvent ev = new HistoryEvent
                        {
                            TimeLocal = entry.TimeGenerated,
                            Source = entry.Source ?? string.Empty,
                            Product = string.Empty,
                            EventId = id.ToString(CultureInfo.InvariantCulture),
                            Message = CollapseWhitespace(message),
                            Category = Classify(entry.Source, id.ToString(CultureInfo.InvariantCulture))
                        };
                        AddIfNew(ev, events, seen);
                    }
                }
            }
            catch (Exception ex)
            {
                warnings.Add(logName + " event log could not be read: " + ex.Message);
            }
        }

        static void AddIfNew(HistoryEvent ev, List<HistoryEvent> events, HashSet<string> seen)
        {
            // Include product + message prefix: same-second events from
            // the same source with different products are distinct and
            // must not be deduped away; true duplicates across
            // ReliabilityRecords/EventLog share these fields.
            string msg = ev.Message ?? string.Empty;
            if (msg.Length > 80) msg = msg.Substring(0, 80);
            string key = ev.TimeLocal.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) +
                         "|" + ev.Source + "|" + ev.EventId + "|" + (ev.Product ?? string.Empty) +
                         "|" + msg;
            if (seen.Add(key)) events.Add(ev);
        }

        /// <summary>Maps a (source, event id) pair to the category shown in the UI filter.</summary>
        internal static string Classify(string source, string eventId)
        {
            string s = (source ?? string.Empty).Trim();
            // Event IDs are only meaningful per-source: 1001/1000/1002/
            // 41/6008 from unrelated providers must not be classified
            // as BSOD/crash/hang/shutdown.
            if ((eventId == "41" && s.IndexOf("Kernel-Power", StringComparison.OrdinalIgnoreCase) >= 0) ||
                (eventId == "6008" && s.IndexOf("EventLog", StringComparison.OrdinalIgnoreCase) >= 0))
                return "Unexpected Shutdown";
            if (s.IndexOf("BugCheck", StringComparison.OrdinalIgnoreCase) >= 0 ||
                s.IndexOf("WER-SystemErrorReporting", StringComparison.OrdinalIgnoreCase) >= 0)
                return "BSOD";
            if (s.Equals("Application Hang", StringComparison.OrdinalIgnoreCase)) return "Hang";
            if (s.Equals("Application Error", StringComparison.OrdinalIgnoreCase) ||
                s.IndexOf("Windows Error Reporting", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Crash";
            if (s.IndexOf("MsiInstaller", StringComparison.OrdinalIgnoreCase) >= 0 ||
                s.IndexOf("WindowsUpdateClient", StringComparison.OrdinalIgnoreCase) >= 0 ||
                s.IndexOf("Servicing", StringComparison.OrdinalIgnoreCase) >= 0) return "Update";
            return "Reliability";
        }

        static DateTime ParseWmiDate(object value)
        {
            string text = value as string;
            if (string.IsNullOrEmpty(text)) return DateTime.MinValue;
            try { return ManagementDateTimeConverter.ToDateTime(text).ToLocalTime(); }
            catch { return DateTime.MinValue; }
        }

        static string SafeString(object value)
        {
            return value == null ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        static string CollapseWhitespace(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string collapsed = text.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
            while (collapsed.Contains("  ")) collapsed = collapsed.Replace("  ", " ");
            collapsed = collapsed.Trim();
            return collapsed.Length > 600 ? collapsed.Substring(0, 600) + "…" : collapsed;
        }
    }
}
