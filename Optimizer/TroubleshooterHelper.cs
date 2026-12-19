using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.ServiceProcess;
using System.Text;
using Microsoft.Win32;

namespace Optimizer {
    /// <summary>
    /// Printer / Windows Update troubleshooters + BSOD minidump
    /// analysis (1.0.2). Read-only checks first; the only changes
    /// are the explicitly confirmed fixes (clear print queue,
    /// restart spooler, reset update cache by rename, trigger an
    /// update check). Results are reported honestly: a fix that
    /// could not be verified is never reported as success.
    /// Minidump analysis is read-only and never claims a certain
    /// root cause - it reports the bugcheck and, when extractable,
    /// the likely module, with plain-language next steps.
    /// </summary>
    internal static class TroubleshooterHelper {
        internal sealed class CheckLine {
            public string Item;
            public string Result;
            public string Detail;
            public CheckLine(string item, string result, string detail)
            {
                Item = item; Result = result; Detail = detail ?? string.Empty;
            }
        }

        static string ServiceState(string name)
        {
            try
            {
                using (ServiceController sc = new ServiceController(name))
                    return sc.Status.ToString() + " (start: " + sc.StartType + ")";
            }
            catch (Exception ex) { return "unknown (" + ex.Message + ")"; }
        }

        static bool RestartService(string name, out string message)
        {
            try
            {
                using (ServiceController sc = new ServiceController(name))
                {
                    if (sc.Status != ServiceControllerStatus.Stopped)
                    {
                        sc.Stop();
                        sc.WaitForStatus(ServiceControllerStatus.Stopped,
                            TimeSpan.FromSeconds(30));
                    }
                    sc.Start();
                    sc.WaitForStatus(ServiceControllerStatus.Running,
                        TimeSpan.FromSeconds(30));
                    message = name + " is running again (verified).";
                    return true;
                }
            }
            catch (Exception ex)
            {
                message = name + " restart failed: " + ex.Message;
                return false;
            }
        }

        // ---------------- Printer (read-only) ----------------
        internal static List<CheckLine> PrinterChecks()
        {
            List<CheckLine> lines = new List<CheckLine>();
            lines.Add(new CheckLine("Print Spooler service",
                ServiceState("Spooler"),
                "The spooler must be Running for any printing."));
            try
            {
                string def = string.Empty;
                int count = 0;
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                    "SELECT Name, Default, WorkOffline, PrinterStatus, PortName, DriverName, JobCountSinceLastReset FROM Win32_Printer"))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        count++;
                        string name = Convert.ToString(mo["Name"]);
                        bool isDefault = Convert.ToBoolean(mo["Default"] ?? false);
                        if (isDefault) def = name;
                        bool offline = Convert.ToBoolean(mo["WorkOffline"] ?? false);
                        lines.Add(new CheckLine(
                            (isDefault ? "Default printer: " : "Printer: ") + name,
                            offline ? "OFFLINE" : "online/ready (as reported)",
                            "Port: " + Convert.ToString(mo["PortName"]) +
                            " | Driver: " + Convert.ToString(mo["DriverName"])));
                    }
                }
                if (count == 0)
                    lines.Add(new CheckLine("Printers", "none installed",
                        "No printer is installed on this PC."));
                else if (def.Length == 0)
                    lines.Add(new CheckLine("Default printer", "NOT SET",
                        "Windows has no default printer; apps may pick the wrong one."));
            }
            catch (Exception ex)
            {
                lines.Add(new CheckLine("Printers", "unknown", ex.Message));
            }
            // Stuck queue: spool files waiting on disk.
            try
            {
                string spool = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.System),
                    @"spool\PRINTERS");
                int jobs = 0; long bytes = 0;
                if (Directory.Exists(spool))
                {
                    foreach (string f in Directory.GetFiles(spool))
                    {
                        jobs++;
                        try { bytes += new FileInfo(f).Length; } catch { }
                    }
                }
                lines.Add(new CheckLine("Print queue (spool files)",
                    jobs == 0 ? "empty" : jobs + " file(s) waiting",
                    jobs == 0 ? "No stuck jobs found."
                        : PanelUi.FormatBytes(bytes) +
                          " in the spool folder. A stuck job blocks everything behind it; " +
                          "'Clear print queue' removes these after confirmation."));
            }
            catch (Exception ex)
            {
                lines.Add(new CheckLine("Print queue", "unknown", ex.Message));
            }
            return lines;
        }

        internal static bool ClearPrintQueue(out string message)
        {
            string spool = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.System),
                @"spool\PRINTERS");
            string stopMsg;
            bool stopped = false;
            try
            {
                using (ServiceController sc = new ServiceController("Spooler"))
                {
                    if (sc.Status != ServiceControllerStatus.Stopped)
                    {
                        sc.Stop();
                        sc.WaitForStatus(ServiceControllerStatus.Stopped,
                            TimeSpan.FromSeconds(30));
                    }
                    stopped = true;
                }
            }
            catch (Exception ex)
            {
                message = "Could not stop the Print Spooler: " + ex.Message +
                    " Queue was NOT cleared.";
                return false;
            }
            int removed = 0, failed = 0;
            try
            {
                if (Directory.Exists(spool))
                {
                    foreach (string f in Directory.GetFiles(spool))
                    {
                        try { File.Delete(f); removed++; }
                        catch { failed++; }
                    }
                }
            }
            finally
            {
                RestartService("Spooler", out stopMsg);
            }
            message = "Removed " + removed + " spool file(s)" +
                (failed > 0 ? ", " + failed + " could not be removed" : "") +
                ". " + stopMsg + (stopped ? "" : "");
            return failed == 0;
        }

        internal static bool RestartSpooler(out string message)
        {
            return RestartService("Spooler", out message);
        }

        internal static bool PrintTestPage(string printerName, out string message)
        {
            // WMI PrintTestPage on the chosen/default printer.
            try
            {
                string query = string.IsNullOrEmpty(printerName)
                    ? "SELECT * FROM Win32_Printer WHERE Default = TRUE"
                    : "SELECT * FROM Win32_Printer WHERE Name = '" +
                      printerName.Replace("'", "''") + "'";
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(query))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        object ret = mo.InvokeMethod("PrintTestPage", null);
                        int code = ret == null ? -1 : Convert.ToInt32(ret);
                        message = code == 0
                            ? "Test page sent to " + Convert.ToString(mo["Name"]) +
                              ". Check the printer output - sending is not proof it printed."
                            : "Test page request returned code " + code +
                              " for " + Convert.ToString(mo["Name"]) + ".";
                        return code == 0;
                    }
                }
                message = "No matching printer found for a test page.";
                return false;
            }
            catch (Exception ex)
            {
                message = "Test page failed: " + ex.Message;
                return false;
            }
        }

        // ---------------- Windows Update (read-only) ----------------
        internal static List<CheckLine> UpdateChecks()
        {
            List<CheckLine> lines = new List<CheckLine>();
            lines.Add(new CheckLine("Windows Update service (wuauserv)",
                ServiceState("wuauserv"), "Manual start is normal; it runs on demand."));
            lines.Add(new CheckLine("Background Intelligent Transfer (BITS)",
                ServiceState("BITS"), "Downloads update payloads."));
            lines.Add(new CheckLine("Cryptographic Services (CryptSvc)",
                ServiceState("CryptSvc"), "Verifies update signatures/catalogs."));
            bool reboot = PendingReboot();
            lines.Add(new CheckLine("Pending reboot",
                reboot ? "YES - restart needed" : "no",
                reboot ? "A restart is pending; updates often cannot finish until it happens."
                       : "No pending-reboot markers found."));
            try
            {
                string sys = Path.GetPathRoot(Environment.SystemDirectory);
                DriveInfo d = new DriveInfo(sys);
                long freeGb = d.AvailableFreeSpace / (1024L * 1024 * 1024);
                lines.Add(new CheckLine("Free space on " + sys,
                    PanelUi.FormatBytes(d.AvailableFreeSpace) + " free",
                    freeGb < 10
                        ? "Under 10 GiB free: feature updates commonly fail. Free space first (Cleaner tab)."
                        : "Enough for typical monthly updates."));
            }
            catch (Exception ex)
            {
                lines.Add(new CheckLine("Free space", "unknown", ex.Message));
            }
            string last = LastUpdateActivity();
            lines.Add(new CheckLine("Last update activity (event log)", last,
                "From WindowsUpdateClient events; 'unknown' means no recent events were readable."));
            try
            {
                string dl = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                    @"SoftwareDistribution\Download");
                long size = 0; int files = 0;
                if (Directory.Exists(dl))
                {
                    foreach (string f in Directory.GetFiles(dl, "*",
                        SearchOption.AllDirectories))
                    {
                        files++;
                        try { size += new FileInfo(f).Length; } catch { }
                    }
                }
                lines.Add(new CheckLine("Update download cache",
                    PanelUi.FormatBytes(size) + " (" + files + " files)",
                    "A corrupt cache is a common cause of stuck updates; " +
                    "'Reset update cache' renames it (reversible), never deletes."));
            }
            catch (Exception ex)
            {
                lines.Add(new CheckLine("Update download cache", "unknown", ex.Message));
            }
            lines.Add(new CheckLine("Component store health",
                "not probed automatically",
                "Run 'DISM /Online /Cleanup-Image /CheckHealth' in an elevated terminal " +
                "for a read-only component-store check; this tool does not run DISM for you."));
            return lines;
        }

        static bool PendingReboot()
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending"))
                    if (k != null) return true;
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired"))
                    if (k != null) return true;
            }
            catch { }
            return false;
        }

        static string LastUpdateActivity()
        {
            try
            {
                using (EventLog log = new EventLog("System"))
                {
                    EventLogEntryCollection entries = log.Entries;
                    int start = Math.Max(0, entries.Count - 3000);
                    for (int i = entries.Count - 1; i >= start; i--)
                    {
                        EventLogEntry e;
                        try { e = entries[i]; } catch { continue; }
                        if (e.Source != null && e.Source.IndexOf(
                            "WindowsUpdateClient", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return e.TimeGenerated.ToString("yyyy-MM-dd HH:mm") +
                                " - event " + e.InstanceId;
                        }
                    }
                }
            }
            catch { }
            return "unknown";
        }

        internal static bool ResetUpdateCache(out string message)
        {
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string sd = Path.Combine(win, "SoftwareDistribution");
            string backup = sd + ".old-" + DateTime.Now.ToString("yyyyMMddHHmmss");
            string m1, m2;
            try
            {
                using (ServiceController sc = new ServiceController("wuauserv"))
                {
                    if (sc.Status != ServiceControllerStatus.Stopped)
                    {
                        sc.Stop();
                        sc.WaitForStatus(ServiceControllerStatus.Stopped,
                            TimeSpan.FromSeconds(30));
                    }
                }
                using (ServiceController sc = new ServiceController("BITS"))
                {
                    if (sc.Status != ServiceControllerStatus.Stopped)
                    {
                        sc.Stop();
                        sc.WaitForStatus(ServiceControllerStatus.Stopped,
                            TimeSpan.FromSeconds(30));
                    }
                }
                if (!Directory.Exists(sd))
                {
                    message = "No SoftwareDistribution folder found; nothing to reset.";
                    RestartService("BITS", out m1);
                    RestartService("wuauserv", out m2);
                    return false;
                }
                Directory.Move(sd, backup);
                RestartService("BITS", out m1);
                RestartService("wuauserv", out m2);
                message = "Update cache renamed to " + backup +
                    " (delete it later once updates work; rename it back to undo). " +
                    m1 + " " + m2;
                return true;
            }
            catch (Exception ex)
            {
                RestartService("BITS", out m1);
                RestartService("wuauserv", out m2);
                message = "Reset failed: " + ex.Message +
                    " Services were restarted. " + m1 + " " + m2;
                return false;
            }
        }

        internal static bool TriggerUpdateCheck(out string message)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("UsoClient.exe",
                    "StartScan") { UseShellExecute = false, CreateNoWindow = true };
                using (Process p = Process.Start(psi))
                {
                    if (p != null) p.WaitForExit(15000);
                }
                message = "Update scan requested via UsoClient. " +
                    "Open Settings > Windows Update to watch progress; " +
                    "requesting a scan does not prove updates were found or installed.";
                return true;
            }
            catch (Exception ex)
            {
                message = "Could not trigger an update scan: " + ex.Message +
                    " Open Settings > Windows Update and check manually.";
                return false;
            }
        }

        // ---------------- BSOD minidump analysis (read-only) ----------------
        internal sealed class DumpInfo {
            public string Path;
            public DateTime Modified;
            public long Size;
            public string BugCheck;      // e.g. 0x0000007E
            public string BugCheckName;  // e.g. SYSTEM_THREAD_EXCEPTION_NOT_HANDLED
            public string Parameters;
            public string LikelyModule;  // may be empty = unknown
            public string Explanation;
            public string NextSteps;
        }

        internal static List<DumpInfo> ListDumps()
        {
            List<DumpInfo> list = new List<DumpInfo>();
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            try
            {
                string dir = Path.Combine(win, "Minidump");
                if (Directory.Exists(dir))
                {
                    foreach (string f in Directory.GetFiles(dir, "*.dmp"))
                        list.Add(ReadDump(f));
                }
                string full = Path.Combine(win, "MEMORY.DMP");
                if (File.Exists(full)) list.Add(ReadDump(full));
            }
            catch { }
            list.Sort((a, b) => b.Modified.CompareTo(a.Modified));
            // Correlate the newest dump with the WER bugcheck event
            // when the header alone did not yield a code.
            foreach (DumpInfo d in list)
            {
                if (d.BugCheck.Length == 0) FillFromEventLog(d);
                Explain(d);
            }
            return list;
        }

        static DumpInfo ReadDump(string path)
        {
            DumpInfo d = new DumpInfo
            {
                Path = path, BugCheck = "", BugCheckName = "",
                Parameters = "", LikelyModule = "",
                Explanation = "", NextSteps = ""
            };
            try
            {
                FileInfo fi = new FileInfo(path);
                d.Modified = fi.LastWriteTime;
                d.Size = fi.Length;
                // Crash dump header: signature 'PAGEDUMP'/'PAGEDU64',
                // bugcheck code at offset 0x38 (32-bit) / 0x40
                // (64-bit) in the documented _DUMP_HEADER layout for
                // small dumps. Read defensively; wrong offsets yield
                // implausible codes which we discard as unknown.
                using (FileStream fs = new FileStream(path, FileMode.Open,
                    FileAccess.Read, FileShare.ReadWrite))
                {
                    byte[] head = new byte[512];
                    int read = fs.Read(head, 0, head.Length);
                    if (read >= 0x48)
                    {
                        string sig = Encoding.ASCII.GetString(head, 0, 8);
                        bool is64 = sig.StartsWith("PAGEDU64");
                        bool is32 = sig.StartsWith("PAGEDUMP");
                        if (is64 || is32)
                        {
                            int off = is64 ? 0x40 : 0x38;
                            uint code = BitConverter.ToUInt32(head, off);
                            if (code != 0 && code < 0x1000)
                            {
                                d.BugCheck = "0x" + code.ToString("X8");
                                StringBuilder sb = new StringBuilder();
                                for (int i = 0; i < 4; i++)
                                {
                                    if (sb.Length > 0) sb.Append(", ");
                                    sb.Append("0x").Append(
                                        BitConverter.ToUInt32(head, off + 4 + i * 4)
                                            .ToString("X"));
                                }
                                d.Parameters = sb.ToString();
                            }
                        }
                    }
                }
            }
            catch { }
            return d;
        }

        static void FillFromEventLog(DumpInfo d)
        {
            // Event 1001 (WER) / 41 (Kernel-Power) near the dump time.
            try
            {
                using (EventLog log = new EventLog("System"))
                {
                    EventLogEntryCollection entries = log.Entries;
                    int start = Math.Max(0, entries.Count - 5000);
                    for (int i = entries.Count - 1; i >= start; i--)
                    {
                        EventLogEntry e;
                        try { e = entries[i]; } catch { continue; }
                        if (Math.Abs((e.TimeGenerated - d.Modified).TotalHours) > 48)
                            continue;
                        string msg = e.Message ?? string.Empty;
                        int idx = msg.IndexOf("bugcheck", StringComparison.OrdinalIgnoreCase);
                        if (idx < 0) idx = msg.IndexOf("0x000000", StringComparison.OrdinalIgnoreCase);
                        if (idx < 0) continue;
                        // Extract first 0x........ token after the match.
                        for (int j = idx; j + 10 <= msg.Length; j++)
                        {
                            if (msg[j] == '0' && (msg[j + 1] == 'x' || msg[j + 1] == 'X'))
                            {
                                string token = msg.Substring(j, 10);
                                uint code;
                                if (uint.TryParse(token.Substring(2),
                                    System.Globalization.NumberStyles.HexNumber,
                                    null, out code) && code != 0 && code < 0x1000)
                                {
                                    d.BugCheck = "0x" + code.ToString("X8");
                                    return;
                                }
                            }
                        }
                    }
                }
            }
            catch { }
        }

        static void Explain(DumpInfo d)
        {
            string name, why, next;
            switch (d.BugCheck)
            {
                case "0x0000000A": name = "IRQL_NOT_LESS_OR_EQUAL";
                    why = "A driver touched memory it should not have at a raised interrupt level.";
                    next = "Update/reinstall recently changed drivers (GPU, network, storage); run memory test if it repeats."; break;
                case "0x0000001A": name = "MEMORY_MANAGEMENT";
                    why = "Windows detected corrupted memory structures - often RAM or a faulty driver.";
                    next = "Run Windows Memory Diagnostic; reseat/replace RAM if errors; update drivers."; break;
                case "0x0000003B": name = "SYSTEM_SERVICE_EXCEPTION";
                    why = "An exception in a system service, frequently a graphics or antivirus driver.";
                    next = "Update GPU/antivirus drivers; check for a driver named in the dump with WinDbg if it repeats."; break;
                case "0x00000050": name = "PAGE_FAULT_IN_NONPAGED_AREA";
                    why = "Invalid memory was referenced - RAM, driver, or failing storage.";
                    next = "Memory test, disk health (SMART), update storage/GPU drivers."; break;
                case "0x0000007B": name = "INACCESSIBLE_BOOT_DEVICE";
                    why = "Windows lost access to the boot drive during startup.";
                    next = "Check SATA/NVMe mode changes in BIOS, storage drivers, disk health; Safe Mode may still boot."; break;
                case "0x0000007E": name = "SYSTEM_THREAD_EXCEPTION_NOT_HANDLED";
                    why = "A system thread threw an unhandled exception, usually a driver.";
                    next = "Identify the driver (WinDbg !analyze) or update GPU/network/storage drivers first."; break;
                case "0x0000009F": name = "DRIVER_POWER_STATE_FAILURE";
                    why = "A driver failed a power transition (sleep/hibernate/shutdown).";
                    next = "Update chipset/GPU/network drivers; disable Fast Startup as a test."; break;
                case "0x000000D1": name = "DRIVER_IRQL_NOT_LESS_OR_EQUAL";
                    why = "A driver accessed pageable memory at high IRQL.";
                    next = "Update the implicated driver; network/GPU drivers are common causes."; break;
                case "0x00000116": name = "VIDEO_TDR_FAILURE";
                    why = "The graphics driver stopped responding and recovery failed.";
                    next = "Clean-reinstall GPU driver; check GPU temperature/power."; break;
                case "0x00000124": name = "WHEA_UNCORRECTABLE_ERROR";
                    why = "Hardware reported an uncorrectable error (CPU, RAM, bus, thermal).";
                    next = "Check temperatures, remove overclocks, memory test, firmware/BIOS update."; break;
                case "0x00000133": name = "DPC_WATCHDOG_VIOLATION";
                    why = "A driver spent too long in a deferred procedure call, often storage/network.";
                    next = "Update storage (AHCI/NVMe) and network drivers; check SSD firmware."; break;
                case "0x000000EF": name = "CRITICAL_PROCESS_DIED";
                    why = "A critical Windows process terminated unexpectedly.";
                    next = "Run SFC/DISM health checks, disk health, and review recent updates."; break;
                default:
                    name = d.BugCheck.Length == 0 ? "unknown" : "see Microsoft bugcheck reference";
                    why = d.BugCheck.Length == 0
                        ? "The bugcheck code could not be extracted from the dump header or event log."
                        : "No plain-language summary is bundled for this code.";
                    next = "Open the dump in WinDbg (!analyze -v) for the authoritative analysis; " +
                           "note what changed before the crash (drivers, updates, hardware).";
                    break;
            }
            d.BugCheckName = name;
            d.Explanation = why;
            d.NextSteps = next;
        }

        internal static string DumpSummary(DumpInfo d)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Crash dump: " + d.Path);
            sb.AppendLine("Modified: " + d.Modified.ToString("yyyy-MM-dd HH:mm:ss") +
                " | Size: " + PanelUi.FormatBytes(d.Size));
            sb.AppendLine("Bugcheck: " + (d.BugCheck.Length > 0 ? d.BugCheck : "unknown") +
                " (" + d.BugCheckName + ")");
            if (d.Parameters.Length > 0)
                sb.AppendLine("Parameters: " + d.Parameters);
            sb.AppendLine("Likely module: " +
                (d.LikelyModule.Length > 0 ? d.LikelyModule
                    : "unknown (needs WinDbg !analyze for certainty)"));
            sb.AppendLine("What it means: " + d.Explanation);
            sb.AppendLine("Next steps: " + d.NextSteps);
            sb.AppendLine("Note: this is triage, not a proven root cause.");
            return sb.ToString();
        }
    }
}
