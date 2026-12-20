using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Management;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.ServiceProcess;

namespace Optimizer {
    /// <summary>
    /// Printer &amp; Print Spooler module (1.1). Read-only inventory comes
    /// from WMI (Win32_Printer / Win32_PrintJob) so the list matches what
    /// Windows itself reports. Every change action returns a real result
    /// (WMI return code / service state re-read after the action) and is
    /// written to the hash-chained audit log by the caller-facing methods
    /// here, never reported as success on assumption.
    /// </summary>
    internal static class PrinterHelper {
        internal sealed class PrinterInfo {
            public string Name { get; set; } = string.Empty;
            public bool IsDefault { get; set; }
            public bool IsOffline { get; set; }
            public bool IsNetwork { get; set; }
            public string StatusText { get; set; } = string.Empty;
            public string DriverName { get; set; } = string.Empty;
            public string PortName { get; set; } = string.Empty;
            public string Location { get; set; } = string.Empty;
            public int JobCount { get; set; }
        }

        internal sealed class PrintJobInfo {
            public string JobId { get; set; } = string.Empty;
            public string PrinterName { get; set; } = string.Empty;
            public string Document { get; set; } = string.Empty;
            public string Owner { get; set; } = string.Empty;
            public string StatusText { get; set; } = string.Empty;
            public long SizeBytes { get; set; }
            public string SubmittedText { get; set; } = string.Empty;
        }

        internal sealed class SpoolerInfo {
            public bool IsRunning { get; set; }
            public string StatusText { get; set; } = "Unknown";
            public string StartMode { get; set; } = "Unknown";
        }

        internal sealed class ActionResult {
            public bool Ok { get; set; }
            public string Message { get; set; } = string.Empty;

            internal static ActionResult Success(string message)
            {
                return new ActionResult { Ok = true, Message = message };
            }

            internal static ActionResult Failure(string message)
            {
                return new ActionResult { Ok = false, Message = message };
            }
        }

        // ---------- read-only inventory ----------

        internal static List<PrinterInfo> GetPrinters(out string error)
        {
            error = null;
            List<PrinterInfo> printers = new List<PrinterInfo>();
            try
            {
                Dictionary<string, int> jobsByPrinter = CountJobsByPrinter();
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT Name, Default, WorkOffline, Network, PrinterStatus, " +
                    "DetectedErrorState, DriverName, PortName, Location " +
                    "FROM Win32_Printer"))
                {
                    foreach (ManagementObject printer in searcher.Get())
                    {
                        using (printer)
                        {
                            PrinterInfo info = new PrinterInfo
                            {
                                Name = Text(printer, "Name"),
                                IsDefault = Bool(printer, "Default"),
                                IsOffline = Bool(printer, "WorkOffline"),
                                IsNetwork = Bool(printer, "Network"),
                                DriverName = Text(printer, "DriverName"),
                                PortName = Text(printer, "PortName"),
                                Location = Text(printer, "Location")
                            };
                            info.StatusText = StatusText(
                                UInt(printer, "PrinterStatus"),
                                UInt(printer, "DetectedErrorState"),
                                info.IsOffline);
                            int count;
                            if (jobsByPrinter.TryGetValue(info.Name, out count))
                                info.JobCount = count;
                            printers.Add(info);
                        }
                    }
                }
                printers.Sort((a, b) =>
                {
                    int byDefault = b.IsDefault.CompareTo(a.IsDefault);
                    return byDefault != 0
                        ? byDefault
                        : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                });
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
            return printers;
        }

        internal static List<PrintJobInfo> GetJobs(string printerName, out string error)
        {
            error = null;
            List<PrintJobInfo> jobs = new List<PrintJobInfo>();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT JobId, Name, Document, Owner, JobStatus, Size, TimeSubmitted " +
                    "FROM Win32_PrintJob"))
                {
                    foreach (ManagementObject job in searcher.Get())
                    {
                        using (job)
                        {
                            // Win32_PrintJob.Name is "PrinterName, JobId".
                            string name = Text(job, "Name");
                            string ownerPrinter = name;
                            int comma = name.LastIndexOf(',');
                            if (comma > 0) ownerPrinter = name.Substring(0, comma).Trim();
                            if (!string.IsNullOrEmpty(printerName) &&
                                !string.Equals(ownerPrinter, printerName,
                                    StringComparison.OrdinalIgnoreCase))
                                continue;
                            jobs.Add(new PrintJobInfo
                            {
                                JobId = Text(job, "JobId"),
                                PrinterName = ownerPrinter,
                                Document = Text(job, "Document"),
                                Owner = Text(job, "Owner"),
                                StatusText = Text(job, "JobStatus"),
                                SizeBytes = Long(job, "Size"),
                                SubmittedText = WmiDateText(job, "TimeSubmitted")
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
            return jobs;
        }

        internal static SpoolerInfo GetSpooler()
        {
            SpoolerInfo info = new SpoolerInfo();
            try
            {
                using (ServiceController service = new ServiceController("Spooler"))
                {
                    info.IsRunning = service.Status == ServiceControllerStatus.Running;
                    info.StatusText = service.Status.ToString();
                    info.StartMode = service.StartType.ToString();
                }
            }
            catch (Exception ex)
            {
                info.StatusText = "Unknown (" + ex.Message + ")";
            }
            return info;
        }

        // ---------- change actions (confirm in UI, audit here) ----------

        internal static ActionResult SetDefaultPrinter(string printerName)
        {
            ActionResult result = InvokePrinterMethod(printerName, "SetDefaultPrinter");
            if (result.Ok)
            {
                // Re-read real state: the WMI method acts in the current
                // user context, so verify instead of assuming.
                string error;
                bool verified = false;
                foreach (PrinterInfo printer in GetPrinters(out error))
                {
                    if (string.Equals(printer.Name, printerName,
                            StringComparison.OrdinalIgnoreCase))
                        verified = printer.IsDefault;
                }
                result = verified
                    ? ActionResult.Success("Default printer is now: " + printerName)
                    : ActionResult.Failure(
                        "Windows accepted the request but the default printer " +
                        "did not change for this user context. Try setting it " +
                        "in Windows Settings > Printers & scanners.");
            }
            AuditChainHelper.Append("PrinterSetDefault",
                "printer=" + printerName + " ok=" + (result.Ok ? "yes" : "no"));
            return result;
        }

        internal static ActionResult PrintTestPage(string printerName)
        {
            ActionResult result = InvokePrinterMethod(printerName, "PrintTestPage");
            if (result.Ok)
                result = ActionResult.Success(
                    "Test page sent to: " + printerName +
                    ". Check the printer output; a sent job is not proof it printed.");
            AuditChainHelper.Append("PrinterTestPage",
                "printer=" + printerName + " ok=" + (result.Ok ? "yes" : "no"));
            return result;
        }

        internal static ActionResult CancelAllJobs(string printerName)
        {
            ActionResult result = InvokePrinterMethod(printerName, "CancelAllJobs");
            if (result.Ok)
            {
                string error;
                int remaining = GetJobs(printerName, out error).Count;
                result = remaining == 0
                    ? ActionResult.Success("All queued jobs cancelled for: " + printerName)
                    : ActionResult.Failure(
                        remaining + " job(s) still in the queue for " + printerName +
                        ". A job already sent to the physical printer may still print; " +
                        "restarting the spooler is the next step.");
            }
            AuditChainHelper.Append("PrinterCancelAllJobs",
                "printer=" + printerName + " ok=" + (result.Ok ? "yes" : "no"));
            return result;
        }

        internal static ActionResult RestartSpooler()
        {
            ActionResult result;
            try
            {
                using (ServiceController service = new ServiceController("Spooler"))
                {
                    if (service.Status == ServiceControllerStatus.Running ||
                        service.Status == ServiceControllerStatus.StartPending)
                    {
                        service.Stop();
                        service.WaitForStatus(ServiceControllerStatus.Stopped,
                            TimeSpan.FromSeconds(30));
                    }
                    service.Refresh();
                    if (service.Status != ServiceControllerStatus.Running)
                    {
                        service.Start();
                        service.WaitForStatus(ServiceControllerStatus.Running,
                            TimeSpan.FromSeconds(30));
                    }
                    service.Refresh();
                    result = service.Status == ServiceControllerStatus.Running
                        ? ActionResult.Success("Print Spooler restarted and is Running.")
                        : ActionResult.Failure(
                            "Print Spooler state after restart: " + service.Status);
                }
            }
            catch (Exception ex)
            {
                result = ActionResult.Failure(
                    "Could not restart Print Spooler: " + ex.Message +
                    " Dependent services or a stuck job may be blocking it.");
            }
            AuditChainHelper.Append("PrinterRestartSpooler",
                "ok=" + (result.Ok ? "yes" : "no"));
            return result;
        }

        // ---------- network printer reachability ----------

        internal static ActionResult TestNetworkPrinter(PrinterInfo printer)
        {
            if (printer == null)
                return ActionResult.Failure("No printer selected.");
            string host = HostFromPort(printer.PortName);
            if (string.IsNullOrEmpty(host))
                return ActionResult.Failure(
                    "Port '" + printer.PortName + "' does not expose a host/IP " +
                    "to test (USB, WSD and shared queues cannot be probed this way).");

            List<string> lines = new List<string>();
            bool anyOpen = false;
            try
            {
                using (Ping ping = new Ping())
                {
                    PingReply reply = ping.Send(host, 2000);
                    lines.Add("Ping " + host + ": " + reply.Status +
                        (reply.Status == IPStatus.Success
                            ? " (" + reply.RoundtripTime + " ms)" : string.Empty));
                }
            }
            catch (Exception ex)
            {
                lines.Add("Ping " + host + ": error (" + ex.Message + ")");
            }
            foreach (int port in new[] { 9100, 631, 515 })
            {
                bool open = TcpPortOpen(host, port, 1500);
                anyOpen = anyOpen || open;
                lines.Add("TCP " + host + ":" + port + " " +
                    (open ? "OPEN" : "closed / no answer"));
            }
            string summary = string.Join(Environment.NewLine, lines.ToArray());
            return anyOpen
                ? ActionResult.Success(summary)
                : ActionResult.Failure(summary + Environment.NewLine +
                    "No print port answered. Check printer power, network cable/Wi-Fi " +
                    "and whether its IP address changed (DHCP).");
        }

        internal static ActionResult OpenPrinterSettings()
        {
            return OpenExternal("ms-settings:printers",
                "Opened Windows Settings > Printers & scanners.");
        }

        internal static ActionResult OpenPrintManagement()
        {
            return OpenExternal("printmanagement.msc",
                "Opened Print Management.");
        }

        // ---------- internals ----------

        static ActionResult OpenExternal(string target, string successMessage)
        {
            try
            {
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
                return ActionResult.Success(successMessage);
            }
            catch (Exception ex)
            {
                return ActionResult.Failure(
                    "Could not open " + target + ": " + ex.Message +
                    (target.EndsWith(".msc", StringComparison.OrdinalIgnoreCase)
                        ? " Print Management is not available on Windows Home editions."
                        : string.Empty));
            }
        }

        static ActionResult InvokePrinterMethod(string printerName, string method)
        {
            if (string.IsNullOrWhiteSpace(printerName))
                return ActionResult.Failure("No printer selected.");
            try
            {
                string query = "SELECT * FROM Win32_Printer WHERE Name='" +
                    printerName.Replace("'", "''") + "'";
                using (ManagementObjectSearcher searcher =
                    new ManagementObjectSearcher(query))
                {
                    foreach (ManagementObject printer in searcher.Get())
                    {
                        using (printer)
                        {
                            object raw = printer.InvokeMethod(method, null);
                            uint code = raw == null
                                ? 0
                                : Convert.ToUInt32(raw, CultureInfo.InvariantCulture);
                            return code == 0
                                ? ActionResult.Success(method + " accepted for " + printerName)
                                : ActionResult.Failure(
                                    method + " failed for " + printerName +
                                    " (WMI return code " + code + ").");
                        }
                    }
                }
                return ActionResult.Failure(
                    "Printer not found anymore: " + printerName +
                    ". Refresh the list.");
            }
            catch (Exception ex)
            {
                return ActionResult.Failure(method + " error: " + ex.Message);
            }
        }

        static Dictionary<string, int> CountJobsByPrinter()
        {
            Dictionary<string, int> counts =
                new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT Name FROM Win32_PrintJob"))
                {
                    foreach (ManagementObject job in searcher.Get())
                    {
                        using (job)
                        {
                            string name = Text(job, "Name");
                            int comma = name.LastIndexOf(',');
                            string printer = comma > 0
                                ? name.Substring(0, comma).Trim() : name;
                            int count;
                            counts.TryGetValue(printer, out count);
                            counts[printer] = count + 1;
                        }
                    }
                }
            }
            catch
            {
                // Job counts are best-effort; the printer list itself is
                // the primary data and its own error is reported.
            }
            return counts;
        }

        static string HostFromPort(string portName)
        {
            if (string.IsNullOrWhiteSpace(portName)) return null;
            string port = portName.Trim();
            // Common Standard TCP/IP port names: "IP_192.168.1.50",
            // "192.168.1.50", "printer-hostname", sometimes with a suffix
            // like "IP_192.168.1.50_1" created by Windows.
            if (port.StartsWith("IP_", StringComparison.OrdinalIgnoreCase))
                port = port.Substring(3);
            if (port.StartsWith("WSD-", StringComparison.OrdinalIgnoreCase) ||
                port.StartsWith("USB", StringComparison.OrdinalIgnoreCase) ||
                port.StartsWith("LPT", StringComparison.OrdinalIgnoreCase) ||
                port.StartsWith("COM", StringComparison.OrdinalIgnoreCase) ||
                port.StartsWith("FILE:", StringComparison.OrdinalIgnoreCase) ||
                port.IndexOf('\\') >= 0)
                return null;
            // Strip a trailing "_<n>" duplicate-port suffix after an IPv4.
            int underscore = port.LastIndexOf('_');
            if (underscore > 0)
            {
                string head = port.Substring(0, underscore);
                System.Net.IPAddress parsed;
                if (System.Net.IPAddress.TryParse(head, out parsed))
                    port = head;
            }
            return port.Length == 0 ? null : port;
        }

        static bool TcpPortOpen(string host, int port, int timeoutMs)
        {
            try
            {
                using (TcpClient client = new TcpClient())
                {
                    IAsyncResult async = client.BeginConnect(host, port, null, null);
                    bool completed = async.AsyncWaitHandle.WaitOne(timeoutMs);
                    if (!completed) return false;
                    client.EndConnect(async);
                    return client.Connected;
                }
            }
            catch
            {
                return false;
            }
        }

        static string StatusText(uint printerStatus, uint errorState, bool offline)
        {
            string status;
            switch (printerStatus)
            {
                case 3: status = "Idle"; break;
                case 4: status = "Printing"; break;
                case 5: status = "Warmup"; break;
                case 6: status = "Stopped"; break;
                case 7: status = "Offline"; break;
                case 1: status = "Other"; break;
                default: status = "Unknown"; break;
            }
            if (offline && status != "Offline") status += " (offline)";
            string error = ErrorStateText(errorState);
            if (!string.IsNullOrEmpty(error)) status += " - " + error;
            return status;
        }

        static string ErrorStateText(uint errorState)
        {
            switch (errorState)
            {
                case 3: return "Low paper";
                case 4: return "No paper";
                case 5: return "Low toner/ink";
                case 6: return "No toner/ink";
                case 7: return "Door open";
                case 8: return "Paper jam";
                case 9: return "Offline";
                case 10: return "Service requested";
                case 11: return "Output bin full";
                default: return string.Empty;
            }
        }

        static string Text(ManagementObject obj, string property)
        {
            try
            {
                object value = obj[property];
                return value == null ? string.Empty : value.ToString().Trim();
            }
            catch
            {
                return string.Empty;
            }
        }

        static bool Bool(ManagementObject obj, string property)
        {
            try
            {
                object value = obj[property];
                return value != null && Convert.ToBoolean(value, CultureInfo.InvariantCulture);
            }
            catch
            {
                return false;
            }
        }

        static uint UInt(ManagementObject obj, string property)
        {
            try
            {
                object value = obj[property];
                return value == null
                    ? 0
                    : Convert.ToUInt32(value, CultureInfo.InvariantCulture);
            }
            catch
            {
                return 0;
            }
        }

        static long Long(ManagementObject obj, string property)
        {
            try
            {
                object value = obj[property];
                return value == null
                    ? 0
                    : Convert.ToInt64(value, CultureInfo.InvariantCulture);
            }
            catch
            {
                return 0;
            }
        }

        static string WmiDateText(ManagementObject obj, string property)
        {
            string raw = Text(obj, property);
            if (raw.Length == 0) return string.Empty;
            try
            {
                DateTime value = ManagementDateTimeConverter.ToDateTime(raw);
                return value.ToString("yyyy-MM-dd HH:mm",
                    CultureInfo.InvariantCulture);
            }
            catch
            {
                return raw;
            }
        }
    }
}
