using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace Optimizer {
    /// <summary>
    /// One-click ticket diagnostic bundle (read-only).
    ///
    /// Collects a bounded, redacted set of diagnostics into a ZIP with an
    /// HTML summary + plain-text sections, for attaching to a support
    /// ticket. Reuses OverviewHealthHelper.Collect() for health/OS/CPU/
    /// RAM/disk/driver-problem data and ReportRedactionHelper for masking
    /// (privacy-first defaults: IPs, usernames/hostname, Wi-Fi, serials/
    /// MACs masked unless the user unticked them in report settings).
    ///
    /// Never collected: passwords, tokens, license/product keys, browser
    /// data, Wi-Fi keys, file contents, process command lines. Event Log
    /// messages are truncated and passed through the same redaction.
    /// Unavailable data is reported as N/A, never invented.
    /// </summary>
    internal static class DiagnosticBundleHelper {
        internal sealed class BundleOptions {
            public bool Health = true;
            public bool EventLog = true;
            public bool Devices = true;
            public bool WindowsUpdate = true;
            public bool Network = true;
            public bool Processes = true;
            public bool Software = true;
        }

        internal sealed class BundleResult {
            public bool Ok;
            public string Error = string.Empty;
            public string ZipPath = string.Empty;
            public List<string> Sections = new List<string>();
        }

        const int MaxEventEntries = 100;
        const int EventWindowDays = 7;
        const int MaxMessageChars = 500;

        internal static BundleResult Create(string zipPath, BundleOptions options,
            CancellationToken token, Action<string> progress)
        {
            BundleResult result = new BundleResult { ZipPath = zipPath };
            if (options == null) options = new BundleOptions();
            ReportRedactionOptions redact = ReportRedactionHelper.Load();
            List<KeyValuePair<string, string>> sections =
                new List<KeyValuePair<string, string>>();
            try
            {
                string stamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss",
                    CultureInfo.InvariantCulture);
                StringBuilder header = new StringBuilder();
                header.AppendLine("AIO Tools IT Helpdesk - diagnostic bundle");
                header.AppendLine("Created (local): " + stamp);
                header.AppendLine("App version: " + Program.GetCurrentVersionTostring() +
                    "  Build: " + Program.GetBuildStampString());
                header.AppendLine("Redaction: " + redact.Describe());
                header.AppendLine("Contents are read-only diagnostics. No passwords, " +
                    "tokens, license keys, browser data or file contents are included.");
                sections.Add(Pair("00-readme.txt", header.ToString()));

                OverviewHealthHelper.OverviewSnapshot snap = null;
                if (options.Health || options.Devices)
                {
                    Report(progress, "Collecting health summary...");
                    token.ThrowIfCancellationRequested();
                    snap = SafeCollect();
                }
                if (options.Health)
                {
                    sections.Add(Pair("01-health.txt", HealthText(snap)));
                    result.Sections.Add("health");
                }
                if (options.EventLog)
                {
                    Report(progress, "Reading recent Event Log errors...");
                    token.ThrowIfCancellationRequested();
                    sections.Add(Pair("02-event-log.txt", EventLogText(token)));
                    result.Sections.Add("event log");
                }
                if (options.Devices)
                {
                    sections.Add(Pair("03-devices-drivers.txt", DevicesText(snap)));
                    result.Sections.Add("devices/drivers");
                }
                if (options.WindowsUpdate)
                {
                    Report(progress, "Checking Windows Update status...");
                    token.ThrowIfCancellationRequested();
                    sections.Add(Pair("04-windows-update.txt", WindowsUpdateText()));
                    result.Sections.Add("windows update");
                }
                if (options.Network)
                {
                    sections.Add(Pair("05-network.txt", NetworkText()));
                    result.Sections.Add("network");
                }
                if (options.Processes)
                {
                    Report(progress, "Listing top processes...");
                    token.ThrowIfCancellationRequested();
                    sections.Add(Pair("06-processes.txt", ProcessesText()));
                    result.Sections.Add("processes");
                }
                if (options.Software)
                {
                    Report(progress, "Counting installed software...");
                    token.ThrowIfCancellationRequested();
                    sections.Add(Pair("07-software.txt", SoftwareText()));
                    result.Sections.Add("software");
                }

                // Redact every section before anything is written.
                for (int i = 0; i < sections.Count; i++)
                    sections[i] = Pair(sections[i].Key,
                        ReportRedactionHelper.Redact(sections[i].Value, redact));
                string html = ReportRedactionHelper.Redact(
                    BuildHtml(stamp, sections), redact);

                Report(progress, "Writing ZIP...");
                token.ThrowIfCancellationRequested();
                string dir = Path.GetDirectoryName(Path.GetFullPath(zipPath));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string temp = zipPath + ".tmp-" + Guid.NewGuid().ToString("N");
                try
                {
                    using (FileStream fs = new FileStream(temp, FileMode.CreateNew))
                    using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Create))
                    {
                        AddEntry(zip, "summary.html", html);
                        foreach (KeyValuePair<string, string> s in sections)
                        {
                            token.ThrowIfCancellationRequested();
                            AddEntry(zip, s.Key, s.Value);
                        }
                    }
                    if (File.Exists(zipPath)) File.Delete(zipPath);
                    File.Move(temp, zipPath);
                }
                finally
                {
                    try { if (File.Exists(temp)) File.Delete(temp); } catch { }
                }
                AuditChainHelper.Append("DiagnosticBundle",
                    "Diagnostic bundle created (" +
                    string.Join(", ", result.Sections.ToArray()) + ").");
                result.Ok = true;
            }
            catch (OperationCanceledException)
            {
                result.Error = "Cancelled.";
            }
            catch (Exception ex)
            {
                result.Error = ex.GetType().Name + ": " + ex.Message;
                Logger.LogError("DiagnosticBundleHelper.Create",
                    "Diagnostic bundle failed.", ex.GetType().Name);
            }
            return result;
        }

        static KeyValuePair<string, string> Pair(string k, string v)
        {
            return new KeyValuePair<string, string>(k, v ?? string.Empty);
        }

        static void Report(Action<string> progress, string text)
        {
            if (progress != null) progress(text);
        }

        static void AddEntry(ZipArchive zip, string name, string text)
        {
            ZipArchiveEntry entry = zip.CreateEntry(name, CompressionLevel.Optimal);
            using (StreamWriter w = new StreamWriter(entry.Open(), new UTF8Encoding(false)))
                w.Write(text ?? string.Empty);
        }

        static OverviewHealthHelper.OverviewSnapshot SafeCollect()
        {
            try { return OverviewHealthHelper.Collect(); }
            catch { return null; }
        }

        static string Na(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "N/A" : value.Trim();
        }

        static string Gb(long bytes)
        {
            if (bytes <= 0) return "N/A";
            return (bytes / 1073741824.0).ToString("0.0", CultureInfo.InvariantCulture) + " GB";
        }

        static string HealthText(OverviewHealthHelper.OverviewSnapshot s)
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("HEALTH SUMMARY");
            if (s == null)
            {
                b.AppendLine("N/A - health collection failed on this machine.");
                return b.ToString();
            }
            b.AppendLine("Health score: " + s.Score + "/100 (" +
                OverviewHealthHelper.GradeEn(s.Score) + ")");
            foreach (OverviewHealthHelper.Deduction d in s.Deductions)
                b.AppendLine("  -" + d.Points + "  " + d.TitleEn + " - " + d.DetailEn);
            b.AppendLine("Machine: " + Na(s.MachineName) + "  Model: " + Na(s.MachineModel));
            b.AppendLine("Running as administrator: " + (s.IsAdministrator ? "yes" : "no"));
            b.AppendLine("OS: " + Na(s.OsCaption) + "  " + Na(s.OsDetail));
            b.AppendLine("CPU: " + Na(s.CpuName) + "  cores " + s.PhysicalCores +
                " / threads " + s.LogicalProcessors +
                (s.MaxClockMhz > 0 ? "  max " + s.MaxClockMhz + " MHz" : ""));
            b.AppendLine("RAM: " + Gb(s.RamTotalBytes) + "  modules " + s.RamModules +
                "  " + Na(s.RamType) +
                (s.RamSpeedMhz > 0 ? " " + s.RamSpeedMhz + " MHz" : ""));
            b.AppendLine("GPU: " + Na(s.GpuName) + "  " + Na(s.GpuDetail) +
                "  driver " + Na(s.GpuDriver));
            b.AppendLine("Disk: " + Na(s.DiskModel) + "  " + Na(s.DiskInterface) +
                "  " + Na(s.DiskMedia) + "  " + Gb(s.DiskCapacityBytes));
            b.AppendLine("Disk health: " + DiskHealthText(s));
            b.AppendLine("System drive " + Na(s.SystemDriveLetter) + ": free " +
                Gb(s.SystemDriveFreeBytes) + " of " + Gb(s.SystemDriveTotalBytes));
            b.AppendLine("Battery: " + (s.BatteryPresent
                ? (s.BatteryPercent >= 0 ? s.BatteryPercent + "%" : "N/A") +
                  (s.BatteryHealthPercent >= 0
                      ? ", health " + s.BatteryHealthPercent.ToString("0",
                            CultureInfo.InvariantCulture) + "%" : "")
                : "none / N/A"));
            b.AppendLine("Unexpected shutdowns (30 days): " +
                (s.ShutdownHistoryAvailable
                    ? s.UnexpectedShutdowns30d.ToString(CultureInfo.InvariantCulture)
                    : "N/A"));
            b.AppendLine("Temperature: " + (s.TemperatureC.HasValue
                ? s.TemperatureC.Value.ToString("0", CultureInfo.InvariantCulture) +
                  " C (" + Na(s.TemperatureSourceEn) + ")"
                : "N/A (not exposed)"));
            b.AppendLine("TPM: " + (s.TpmEnabled.HasValue
                ? "enabled=" + s.TpmEnabled.Value + ", activated=" +
                  (s.TpmActivated.HasValue ? s.TpmActivated.Value.ToString() : "N/A")
                : "N/A"));
            return b.ToString();
        }

        static string DiskHealthText(OverviewHealthHelper.OverviewSnapshot s)
        {
            if (s.SmartFailurePredicted) return "SMART failure predicted";
            switch (s.DiskHealthStatus)
            {
                case 0: return "Healthy";
                case 1: return "Warning";
                case 2: return "Unhealthy";
                default: return "N/A (not exposed)";
            }
        }

        static string EventLogText(CancellationToken token)
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("RECENT EVENT LOG ERRORS (last " + EventWindowDays +
                " days, max " + MaxEventEntries + " entries, newest first)");
            DateTime cutoff = DateTime.Now.AddDays(-EventWindowDays);
            int total = 0;
            foreach (string logName in new[] { "System", "Application" })
            {
                b.AppendLine();
                b.AppendLine("== " + logName + " ==");
                int shown = 0;
                try
                {
                    using (EventLog log = new EventLog(logName))
                    {
                        EventLogEntryCollection entries = log.Entries;
                        for (int i = entries.Count - 1; i >= 0 && total < MaxEventEntries; i--)
                        {
                            if ((i & 63) == 0) token.ThrowIfCancellationRequested();
                            EventLogEntry e;
                            try { e = entries[i]; } catch { continue; }
                            if (e.TimeGenerated < cutoff) break;
                            if (e.EntryType != EventLogEntryType.Error &&
                                e.EntryType != EventLogEntryType.Warning) continue;
                            string msg = e.Message ?? string.Empty;
                            msg = msg.Replace("\r", " ").Replace("\n", " ").Trim();
                            if (msg.Length > MaxMessageChars)
                                msg = msg.Substring(0, MaxMessageChars) + "...";
                            b.AppendLine(e.TimeGenerated.ToString("yyyy-MM-dd HH:mm",
                                    CultureInfo.InvariantCulture) + "  " + e.EntryType +
                                "  " + Na(e.Source) + "  ID " + e.InstanceId +
                                "  " + msg);
                            shown++;
                            total++;
                        }
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    b.AppendLine("N/A - could not read log (" + ex.GetType().Name + ").");
                }
                if (shown == 0) b.AppendLine("(no errors/warnings in window)");
            }
            return b.ToString();
        }

        static string DevicesText(OverviewHealthHelper.OverviewSnapshot s)
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("PROBLEM DEVICES / DRIVERS");
            if (s == null || !s.DriverProbeOk)
            {
                b.AppendLine("N/A - device probe unavailable.");
                return b.ToString();
            }
            b.AppendLine("Problem devices: " + s.DriverProblemCount +
                "  (disabled/not-connected excluded: " +
                s.DriverDisabledOrAbsentCount + ")");
            foreach (string name in s.DriverProblemNames)
                b.AppendLine("  - " + name);
            if (s.DriverProblemCount == 0)
                b.AppendLine("No problem devices reported by Windows.");
            return b.ToString();
        }

        static string WindowsUpdateText()
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("WINDOWS UPDATE");
            // Last successful detection/install are recorded by the
            // Windows Update client under this documented key.
            b.AppendLine("Last successful search: " +
                ReadReg(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\Results\Detect",
                    "LastSuccessTime"));
            b.AppendLine("Last successful install: " +
                ReadReg(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\Results\Install",
                    "LastSuccessTime"));
            b.AppendLine("Update service (wuauserv): " + ServiceState("wuauserv"));
            b.AppendLine("BITS service: " + ServiceState("BITS"));
            b.AppendLine("Pending reboot (Component Based Servicing): " +
                (RegKeyExists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending")
                    ? "yes" : "no"));
            b.AppendLine("Pending reboot (Windows Update): " +
                (RegKeyExists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired")
                    ? "yes" : "no"));
            return b.ToString();
        }

        static string ReadReg(string path, string name)
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(path))
                {
                    object v = key != null ? key.GetValue(name) : null;
                    return v != null ? v.ToString() : "N/A";
                }
            }
            catch { return "N/A"; }
        }

        static bool RegKeyExists(string path)
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(path))
                    return key != null;
            }
            catch { return false; }
        }

        internal static string ServiceState(string serviceName)
        {
            try
            {
                using (ServiceController sc = new ServiceController(serviceName))
                    return sc.Status.ToString() + " (start: " + sc.StartType + ")";
            }
            catch { return "N/A"; }
        }

        static string NetworkText()
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("NETWORK ADAPTERS (up only; MAC/IP masked per redaction settings)");
            try
            {
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    b.AppendLine();
                    b.AppendLine(Na(nic.Name) + "  [" + nic.NetworkInterfaceType + "]  " +
                        (nic.Speed > 0
                            ? (nic.Speed / 1000000).ToString(CultureInfo.InvariantCulture) + " Mbps"
                            : "speed N/A"));
                    b.AppendLine("  Description: " + Na(nic.Description));
                    IPInterfaceProperties props = nic.GetIPProperties();
                    foreach (UnicastIPAddressInformation ip in props.UnicastAddresses)
                    {
                        if (ip.Address.AddressFamily == AddressFamily.InterNetwork ||
                            ip.Address.AddressFamily == AddressFamily.InterNetworkV6)
                            b.AppendLine("  IP: " + ip.Address);
                    }
                    foreach (GatewayIPAddressInformation gw in props.GatewayAddresses)
                        b.AppendLine("  Gateway: " + gw.Address);
                    foreach (System.Net.IPAddress dns in props.DnsAddresses)
                        b.AppendLine("  DNS: " + dns);
                }
            }
            catch (Exception ex)
            {
                b.AppendLine("N/A - " + ex.GetType().Name);
            }
            return b.ToString();
        }

        static string ProcessesText()
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("TOP PROCESSES BY MEMORY (snapshot; command lines are never collected)");
            List<string[]> rows = new List<string[]>();
            try
            {
                foreach (Process p in Process.GetProcesses())
                {
                    try
                    {
                        rows.Add(new[]
                        {
                            p.ProcessName,
                            p.Id.ToString(CultureInfo.InvariantCulture),
                            p.WorkingSet64.ToString(CultureInfo.InvariantCulture),
                            p.TotalProcessorTime.TotalSeconds.ToString("0",
                                CultureInfo.InvariantCulture)
                        });
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
            }
            catch { }
            rows.Sort((x, y) => long.Parse(y[2], CultureInfo.InvariantCulture)
                .CompareTo(long.Parse(x[2], CultureInfo.InvariantCulture)));
            b.AppendLine("Name | PID | Memory | CPU seconds (total)");
            int shown = Math.Min(20, rows.Count);
            for (int i = 0; i < shown; i++)
                b.AppendLine(rows[i][0] + " | " + rows[i][1] + " | " +
                    Gb(long.Parse(rows[i][2], CultureInfo.InvariantCulture)) +
                    " | " + rows[i][3]);
            if (shown == 0) b.AppendLine("N/A");
            return b.ToString();
        }

        static string SoftwareText()
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("INSTALLED SOFTWARE (names/versions only; no license keys)");
            try
            {
                List<InstalledSoftware> apps =
                    SoftwareInventoryHelper.GetInstalledSoftware(false);
                b.AppendLine("Count: " + apps.Count);
                apps.Sort((x, y) => string.Compare(x.Name, y.Name,
                    StringComparison.OrdinalIgnoreCase));
                foreach (InstalledSoftware app in apps)
                    b.AppendLine("  - " + Na(app.Name) +
                        (string.IsNullOrWhiteSpace(app.Version)
                            ? "" : "  " + app.Version.Trim()));
            }
            catch (Exception ex)
            {
                b.AppendLine("N/A - " + ex.GetType().Name);
            }
            return b.ToString();
        }

        static string BuildHtml(string stamp,
            List<KeyValuePair<string, string>> sections)
        {
            StringBuilder b = new StringBuilder();
            b.Append("<!DOCTYPE html><html><head><meta charset=\"utf-8\">" +
                "<title>Diagnostic bundle</title><style>" +
                "body{font-family:Segoe UI,Arial,sans-serif;margin:24px;color:#1a1a1a}" +
                "pre{background:#f4f4f4;padding:12px;white-space:pre-wrap;word-break:break-word}" +
                "h1{font-size:20px}h2{font-size:15px;margin-top:24px}</style></head><body>");
            b.Append("<h1>Diagnostic bundle</h1><p>Created (local): " +
                Escape(stamp) + " &middot; AIO Tools IT Helpdesk " +
                Escape(Program.GetCurrentVersionTostring()) + "</p>");
            foreach (KeyValuePair<string, string> s in sections)
            {
                b.Append("<h2>").Append(Escape(s.Key)).Append("</h2><pre>")
                    .Append(Escape(s.Value)).Append("</pre>");
            }
            b.Append("</body></html>");
            return b.ToString();
        }

        internal static string Escape(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return text.Replace("&", "&amp;").Replace("<", "&lt;")
                .Replace(">", "&gt;").Replace("\"", "&quot;");
        }
    }
}
