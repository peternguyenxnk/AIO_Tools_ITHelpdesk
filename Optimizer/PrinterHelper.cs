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

        static string L(string en, string vn) { return I18n.Pick(en, vn); }

        // Win32_PrintJob.Name is "PrinterName, JobId"; printer names
        // may contain commas, so split on the LAST comma. Pure logic,
        // unit-tested in Optimizer.CoreTests.
        internal static string PrinterNameFromJobName(string jobName)
        {
            if (string.IsNullOrEmpty(jobName)) return string.Empty;
            int comma = jobName.LastIndexOf(',');
            return comma > 0 ? jobName.Substring(0, comma).Trim() : jobName.Trim();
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
                            string ownerPrinter =
                                PrinterNameFromJobName(Text(job, "Name"));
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
                    ? ActionResult.Success(string.Format(
                        L("Default printer is now: {0}",
                          "Máy in mặc định hiện là: {0}"), printerName))
                    : ActionResult.Failure(L(
                        "Windows accepted the request but the default printer did not change for this user context. Try setting it in Windows Settings > Printers & scanners.",
                        "Windows đã nhận yêu cầu nhưng máy in mặc định không đổi trong ngữ cảnh user này. Hãy thử đặt trong Windows Settings > Printers & scanners."));
            }
            AuditChainHelper.Append("PrinterSetDefault",
                "printer=" + printerName + " ok=" + (result.Ok ? "yes" : "no"));
            return result;
        }

        internal static ActionResult PrintTestPage(string printerName)
        {
            ActionResult result = InvokePrinterMethod(printerName, "PrintTestPage");
            if (result.Ok)
                result = ActionResult.Success(string.Format(L(
                    "Test page sent to: {0}. Check the printer output; a sent job is not proof it printed.",
                    "Đã gửi trang test tới: {0}. Kiểm tra bản in thật; job đã gửi không chứng minh đã in được."),
                    printerName));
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
                    ? ActionResult.Success(string.Format(L(
                        "All queued jobs cancelled for: {0}",
                        "Đã hủy mọi job đang chờ của: {0}"), printerName))
                    : ActionResult.Failure(string.Format(L(
                        "{0} job(s) still in the queue for {1}. A job already sent to the physical printer may still print; restarting the spooler is the next step.",
                        "Còn {0} job trong hàng đợi của {1}. Job đã gửi tới máy in vật lý có thể vẫn in; bước tiếp theo là khởi động lại spooler."),
                        remaining, printerName));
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
                        ? ActionResult.Success(L(
                            "Print Spooler restarted and is Running.",
                            "Print Spooler đã khởi động lại và đang chạy (Running)."))
                        : ActionResult.Failure(string.Format(L(
                            "Print Spooler state after restart: {0}",
                            "Trạng thái Print Spooler sau khi khởi động lại: {0}"),
                            service.Status));
                }
            }
            catch (Exception ex)
            {
                result = ActionResult.Failure(string.Format(L(
                    "Could not restart Print Spooler: {0} Dependent services or a stuck job may be blocking it.",
                    "Không khởi động lại được Print Spooler: {0} Dịch vụ phụ thuộc hoặc job bị kẹt có thể đang chặn."),
                    ex.Message));
            }
            AuditChainHelper.Append("PrinterRestartSpooler",
                "ok=" + (result.Ok ? "yes" : "no"));
            return result;
        }

        // ---------- network printer reachability ----------

        internal static ActionResult TestNetworkPrinter(PrinterInfo printer)
        {
            if (printer == null)
                return ActionResult.Failure(L(
                    "No printer selected.", "Chưa chọn máy in."));
            string host = HostFromPort(printer.PortName);
            if (string.IsNullOrEmpty(host))
                return ActionResult.Failure(string.Format(L(
                    "Port '{0}' does not expose a host/IP to test (USB, WSD and shared queues cannot be probed this way).",
                    "Cổng '{0}' không lộ host/IP để kiểm tra (máy in USB, WSD và hàng đợi chia sẻ không kiểm tra được cách này)."),
                    printer.PortName));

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
                : ActionResult.Failure(summary + Environment.NewLine + L(
                    "No print port answered. Check printer power, network cable/Wi-Fi and whether its IP address changed (DHCP).",
                    "Không cổng in nào trả lời. Kiểm tra nguồn máy in, cáp mạng/Wi-Fi và IP có bị đổi (DHCP) không."));
        }

        internal static ActionResult OpenPrinterSettings()
        {
            return OpenExternal("ms-settings:printers", L(
                "Opened Windows Settings > Printers & scanners.",
                "Đã mở Windows Settings > Printers & scanners."));
        }

        internal static ActionResult OpenPrintManagement()
        {
            return OpenExternal("printmanagement.msc", L(
                "Opened Print Management.", "Đã mở Print Management."));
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
                return ActionResult.Failure(string.Format(L(
                    "Could not open {0}: {1}",
                    "Không mở được {0}: {1}"), target, ex.Message) +
                    (target.EndsWith(".msc", StringComparison.OrdinalIgnoreCase)
                        ? L(" Print Management is not available on Windows Home editions.",
                            " Print Management không có trên Windows bản Home.")
                        : string.Empty));
            }
        }

        static ActionResult InvokePrinterMethod(string printerName, string method)
        {
            if (string.IsNullOrWhiteSpace(printerName))
                return ActionResult.Failure(L(
                    "No printer selected.", "Chưa chọn máy in."));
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
                                ? ActionResult.Success(string.Format(L(
                                    "{0} accepted for {1}",
                                    "{0} đã được chấp nhận cho {1}"),
                                    method, printerName))
                                : ActionResult.Failure(string.Format(L(
                                    "{0} failed for {1} (WMI return code {2}).",
                                    "{0} thất bại cho {1} (mã trả về WMI {2})."),
                                    method, printerName, code));
                        }
                    }
                }
                return ActionResult.Failure(string.Format(L(
                    "Printer not found anymore: {0}. Refresh the list.",
                    "Không còn thấy máy in: {0}. Hãy làm mới danh sách."),
                    printerName));
            }
            catch (Exception ex)
            {
                return ActionResult.Failure(string.Format(L(
                    "{0} error: {1}", "{0} lỗi: {1}"), method, ex.Message));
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
                            string printer =
                                PrinterNameFromJobName(Text(job, "Name"));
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

        internal static string HostFromPort(string portName)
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

        internal static string StatusText(uint printerStatus, uint errorState, bool offline)
        {
            string status;
            switch (printerStatus)
            {
                case 3: status = L("Idle", "Rảnh"); break;
                case 4: status = L("Printing", "Đang in"); break;
                case 5: status = L("Warmup", "Đang khởi động"); break;
                case 6: status = L("Stopped", "Đã dừng"); break;
                case 7: status = L("Offline", "Ngoại tuyến"); break;
                case 1: status = L("Other", "Khác"); break;
                default: status = L("Unknown", "Không rõ"); break;
            }
            if (offline && status != L("Offline", "Ngoại tuyến"))
                status += L(" (offline)", " (ngoại tuyến)");
            string error = ErrorStateText(errorState);
            if (!string.IsNullOrEmpty(error)) status += " - " + error;
            return status;
        }

        internal static string ErrorStateText(uint errorState)
        {
            switch (errorState)
            {
                case 3: return L("Low paper", "Sắp hết giấy");
                case 4: return L("No paper", "Hết giấy");
                case 5: return L("Low toner/ink", "Sắp hết mực");
                case 6: return L("No toner/ink", "Hết mực");
                case 7: return L("Door open", "Cửa máy đang mở");
                case 8: return L("Paper jam", "Kẹt giấy");
                case 9: return L("Offline", "Ngoại tuyến");
                case 10: return L("Service requested", "Cần bảo trì");
                case 11: return L("Output bin full", "Khay ra đầy");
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
