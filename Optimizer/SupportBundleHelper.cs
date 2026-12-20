using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Management;
using System.Net.NetworkInformation;
using System.Text;

namespace Optimizer {
    /// <summary>
    /// 1-Click Read-Only IT Support Ticket Bundle exporter (.zip).
    /// Collects system overview, network diagnostics, recent 48h Critical/Error event logs,
    /// stopped auto-start services / PnP issues, and recent app logs without changing any system state.
    /// </summary>
    internal static class SupportBundleHelper {
        internal sealed class BundleResult {
            public bool Success;
            public string ZipPath;
            public int FileCount;
            public long SizeBytes;
            public string Summary;
            public string Error;
        }

        internal static string DefaultFileName()
        {
            string host = SanitizeFileToken(Environment.MachineName);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            return string.Format(CultureInfo.InvariantCulture, "IT_Support_Bundle_{0}_{1}.zip", host, stamp);
        }

        internal static BundleResult CreateBundle(string targetZipPath, Action<string> progress = null)
        {
            BundleResult result = new BundleResult { ZipPath = targetZipPath };
            try
            {
                if (string.IsNullOrWhiteSpace(targetZipPath))
                    throw new ArgumentException("Target ZIP path is empty.");

                string dir = Path.GetDirectoryName(targetZipPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                if (File.Exists(targetZipPath))
                    File.Delete(targetZipPath);

                int count = 0;
                using (FileStream fs = new FileStream(targetZipPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
                using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Create, false, Encoding.UTF8))
                {
                    Report(progress, "Collecting system summary...");
                    AddTextEntry(zip, "01_System_Summary.txt", BuildSystemSummary());
                    count++;

                    Report(progress, "Collecting network diagnostics...");
                    AddTextEntry(zip, "02_Network_Diagnostics.txt", BuildNetworkDiagnostics());
                    count++;

                    Report(progress, "Collecting Event Log errors (last 48h)...");
                    AddTextEntry(zip, "03_EventLog_Errors_48h.txt", BuildEventLogErrors48h());
                    count++;

                    Report(progress, "Collecting services & driver status...");
                    AddTextEntry(zip, "04_Services_And_Drivers.txt", BuildServicesAndDrivers());
                    count++;

                    Report(progress, "Collecting recent app logs...");
                    AddTextEntry(zip, "05_App_Logs.txt", BuildRecentAppLogs());
                    count++;

                    AddTextEntry(zip, "README_TICKET.txt", BuildReadme(count + 1));
                    count++;
                }

                FileInfo fi = new FileInfo(targetZipPath);
                result.Success = true;
                result.FileCount = count;
                result.SizeBytes = fi.Exists ? fi.Length : 0;
                result.Summary = string.Format(
                    CultureInfo.InvariantCulture,
                    "Exported {0} diagnostic files ({1:0.0} KB) to:\n{2}",
                    result.FileCount,
                    result.SizeBytes / 1024.0,
                    targetZipPath);
                AppLog.Info("support-bundle", "created " + targetZipPath + " files=" + count + " bytes=" + result.SizeBytes);
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Error = ex.Message;
                AppLog.Error("support-bundle", "failed: " + ex.Message);
            }
            return result;
        }

        static void Report(Action<string> progress, string message)
        {
            if (progress != null)
            {
                try { progress(message); } catch { }
            }
        }

        static void AddTextEntry(ZipArchive zip, string name, string content)
        {
            ZipArchiveEntry entry = zip.CreateEntry(name, CompressionLevel.Optimal);
            using (StreamWriter writer = new StreamWriter(entry.Open(), new UTF8Encoding(false)))
            {
                writer.Write(content ?? string.Empty);
            }
        }

        static string BuildReadme(int fileCount)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("AIO Tools IT Helpdesk — Support Ticket Diagnostic Bundle");
            sb.AppendLine("========================================================");
            sb.AppendLine("Generated (Local): " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            sb.AppendLine("Generated (UTC)  : " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            sb.AppendLine("App Version      : " + Program.GetCurrentVersionTostring());
            sb.AppendLine("Host             : " + Environment.MachineName);
            sb.AppendLine("Files Included   : " + fileCount);
            sb.AppendLine();
            sb.AppendLine("This bundle was collected in strict READ-ONLY mode. No system settings were modified.");
            return sb.ToString();
        }

        static string BuildSystemSummary()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== SYSTEM SUMMARY ===");
            sb.AppendLine("Timestamp   : " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            sb.AppendLine("Machine     : " + Environment.MachineName);
            sb.AppendLine("User        : " + Environment.UserDomainName + "\\" + Environment.UserName);
            sb.AppendLine("OS          : " + Utilities.GetOS());
            sb.AppendLine("Bitness     : " + Utilities.GetBitness());
            sb.AppendLine(".NET Runtime: " + Utilities.GetNETFramework());
            sb.AppendLine("CPU Cores   : " + Environment.ProcessorCount);
            sb.AppendLine("Uptime (min): " + (Environment.TickCount / 60000));
            sb.AppendLine();

            sb.AppendLine("=== DRIVES ===");
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    if (!d.IsReady) continue;
                    double totalGb = d.TotalSize / (1024.0 * 1024.0 * 1024.0);
                    double freeGb = d.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                    double usedPct = d.TotalSize > 0 ? (1.0 - (double)d.AvailableFreeSpace / d.TotalSize) * 100.0 : 0.0;
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                        "  {0,-4} [{1,-5}] {2,6:0.0} GB free / {3,6:0.0} GB total ({4:0.0}% used)",
                        d.Name, d.DriveFormat, freeGb, totalGb, usedPct));
                }
            }
            catch (Exception ex) { sb.AppendLine("  Drive query error: " + ex.Message); }

            return sb.ToString();
        }

        static string BuildNetworkDiagnostics()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== ACTIVE NETWORK INTERFACES ===");
            try
            {
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    sb.AppendLine("  - " + nic.Name + " (" + nic.NetworkInterfaceType + ", " + (nic.Speed / 1000000L) + " Mbps)");
                    IPInterfaceProperties props = nic.GetIPProperties();
                    foreach (UnicastIPAddressInformation ip in props.UnicastAddresses)
                        sb.AppendLine("      IP : " + ip.Address);
                    foreach (GatewayIPAddressInformation gw in props.GatewayAddresses)
                        sb.AppendLine("      GW : " + gw.Address);
                    foreach (System.Net.IPAddress dns in props.DnsAddresses)
                        sb.AppendLine("      DNS: " + dns);
                }
            }
            catch (Exception ex) { sb.AppendLine("  NIC query error: " + ex.Message); }

            sb.AppendLine();
            sb.AppendLine("=== IPCONFIG /ALL ===");
            sb.AppendLine(RunCommandCapture("ipconfig.exe", "/all", 10000));
            return sb.ToString();
        }

        static string BuildEventLogErrors48h()
        {
            StringBuilder sb = new StringBuilder();
            DateTime cutoff = DateTime.Now.AddHours(-48);
            string[] logs = { "System", "Application" };

            foreach (string logName in logs)
            {
                sb.AppendLine("=== EVENT LOG: " + logName + " (Critical/Error, last 48h, max 40) ===");
                try
                {
                    using (EventLog log = new EventLog(logName))
                    {
                        int written = 0;
                        for (int i = log.Entries.Count - 1; i >= 0 && written < 40; i--)
                        {
                            EventLogEntry entry = log.Entries[i];
                            if (entry.TimeGenerated < cutoff) break;
                            if (entry.EntryType != EventLogEntryType.Error) continue;
                            string msg = (entry.Message ?? string.Empty).Replace("\r\n", " ").Replace("\n", " ");
                            if (msg.Length > 260) msg = msg.Substring(0, 260) + "...";
                            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                                "  [{0:yyyy-MM-dd HH:mm:ss}] Source={1} EventID={2} | {3}",
                                entry.TimeGenerated, entry.Source, entry.InstanceId & 0xFFFF, msg));
                            written++;
                        }
                        if (written == 0) sb.AppendLine("  (No error entries in last 48h)");
                    }
                }
                catch (Exception ex)
                {
                    sb.AppendLine("  Unable to read " + logName + " log: " + ex.Message);
                }
                sb.AppendLine();
            }
            return sb.ToString();
        }

        static string BuildServicesAndDrivers()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== STOPPED AUTO-START SERVICES ===");
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                    "SELECT Name, DisplayName, State, StartMode FROM Win32_Service WHERE StartMode='Auto' AND State<>'Running'"))
                using (ManagementObjectCollection col = s.Get())
                {
                    int n = 0;
                    foreach (ManagementObject obj in col)
                    {
                        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                            "  - {0} ({1}) [State={2}]",
                            obj["Name"], obj["DisplayName"], obj["State"]));
                        n++;
                    }
                    if (n == 0) sb.AppendLine("  (All Auto-start services are running)");
                }
            }
            catch (Exception ex) { sb.AppendLine("  Service WMI query error: " + ex.Message); }

            sb.AppendLine();
            sb.AppendLine("=== PNP DEVICES WITH ERRORS ===");
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                    "SELECT Name, ConfigManagerErrorCode, DeviceID FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0"))
                using (ManagementObjectCollection col = s.Get())
                {
                    int n = 0;
                    foreach (ManagementObject obj in col)
                    {
                        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                            "  - {0} [Code={1}] ({2})",
                            obj["Name"], obj["ConfigManagerErrorCode"], obj["DeviceID"]));
                        n++;
                    }
                    if (n == 0) sb.AppendLine("  (0 device errors reported)");
                }
            }
            catch (Exception ex) { sb.AppendLine("  PnP WMI query error: " + ex.Message); }

            return sb.ToString();
        }

        static string BuildRecentAppLogs()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== RECENT APP LOG (app.log tail) ===");
            try
            {
                string logPath = Path.Combine(AppLog.LogDirectory, "app.log");
                if (!File.Exists(logPath))
                {
                    sb.AppendLine("  (app.log not found)");
                    return sb.ToString();
                }
                string[] lines = File.ReadAllLines(logPath);
                int start = Math.Max(0, lines.Length - 200);
                for (int i = start; i < lines.Length; i++)
                    sb.AppendLine(lines[i]);
            }
            catch (Exception ex)
            {
                sb.AppendLine("  Log read error: " + ex.Message);
            }
            return sb.ToString();
        }

        internal static string RunCommandCapture(string fileName, string arguments, int timeoutMs)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                using (Process proc = Process.Start(psi))
                {
                    if (proc == null) return "(Failed to start " + fileName + ")";
                    string stdout = proc.StandardOutput.ReadToEnd();
                    string stderr = proc.StandardError.ReadToEnd();
                    proc.WaitForExit(timeoutMs);
                    if (!proc.HasExited)
                    {
                        try { proc.Kill(); } catch { }
                        return stdout + "\n(Timed out after " + timeoutMs + " ms)";
                    }
                    return string.IsNullOrWhiteSpace(stderr) ? stdout : (stdout + "\n" + stderr);
                }
            }
            catch (Exception ex)
            {
                return "(Command error: " + ex.Message + ")";
            }
        }

        static string SanitizeFileToken(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "HOST";
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder(raw.Length);
            foreach (char c in raw)
            {
                if (Array.IndexOf(invalid, c) < 0 && !char.IsWhiteSpace(c)) sb.Append(c);
            }
            return sb.Length > 0 ? sb.ToString() : "HOST";
        }
    }
}
