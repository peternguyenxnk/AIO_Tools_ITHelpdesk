using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Optimizer {
    /// <summary>
    /// Native Windows Device Management, Driver Backup/Install (pnputil),
    /// Wi-Fi Profile &amp; Password Backup (netsh), and System Health Helper.
    /// </summary>
    internal static class DeviceDriverHelper {
        internal sealed class PnpDeviceInfo {
            public string Name { get; set; }
            public string DeviceClass { get; set; }
            public string Manufacturer { get; set; }
            public int ErrorCode { get; set; }
            public string StatusText { get; set; }
            public string DeviceId { get; set; }
        }

        internal sealed class DriverInfo {
            public string DeviceName { get; set; }
            public string DeviceClass { get; set; }
            public string Provider { get; set; }
            public string Version { get; set; }
            public string InfName { get; set; }
            public bool IsSigned { get; set; }
        }

        internal sealed class WifiProfileInfo {
            public string Ssid { get; set; }
            public string Authentication { get; set; }
            public string Password { get; set; }
        }

        internal sealed class HealthAlertItem {
            public string Area { get; set; }
            public string Severity { get; set; } // OK, Warning, Error
            public string Summary { get; set; }
            public string Details { get; set; }
        }

        internal sealed class VendorDriverLink {
            public string Category { get; set; }
            public string Vendor { get; set; }
            public string Title { get; set; }
            public string Url { get; set; }
        }

        internal static List<PnpDeviceInfo> GetPnpDevices(bool errorsOnly)
        {
            var list = new List<PnpDeviceInfo>();
            try
            {
                string query = errorsOnly
                    ? "SELECT Name, PNPClass, Manufacturer, ConfigManagerErrorCode, DeviceID FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0"
                    : "SELECT Name, PNPClass, Manufacturer, ConfigManagerErrorCode, DeviceID FROM Win32_PnPEntity";

                using (var searcher = new ManagementObjectSearcher(query))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        try
                        {
                            int err = obj["ConfigManagerErrorCode"] != null ? Convert.ToInt32(obj["ConfigManagerErrorCode"]) : 0;
                            list.Add(new PnpDeviceInfo
                            {
                                Name = SafeStr(obj["Name"], "(Unnamed Device)"),
                                DeviceClass = SafeStr(obj["PNPClass"], "Other"),
                                Manufacturer = SafeStr(obj["Manufacturer"], "-"),
                                ErrorCode = err,
                                StatusText = MapConfigManagerError(err),
                                DeviceId = SafeStr(obj["DeviceID"], "")
                            });
                        }
                        finally
                        {
                            obj.Dispose();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("DeviceDriverHelper.GetPnpDevices", ex.Message, ex.StackTrace);
            }

            return list.OrderByDescending(d => d.ErrorCode != 0).ThenBy(d => d.DeviceClass).ThenBy(d => d.Name).ToList();
        }

        internal static string MapConfigManagerError(int code)
        {
            switch (code)
            {
                case 0: return "OK (Working Properly)";
                case 1: return "Error 1: Device not configured correctly";
                case 10: return "Error 10: Device cannot start";
                case 12: return "Error 12: Cannot find enough free resources";
                case 18: return "Error 18: Reinstall drivers for this device";
                case 22: return "Disabled (Error 22)";
                case 28: return "Error 28: Drivers are not installed";
                case 31: return "Error 31: Windows cannot load required drivers";
                case 39: return "Error 39: Driver corrupted or missing";
                case 43: return "Error 43: Device stopped (reported problems)";
                case 45: return "Not Connected (Error 45)";
                case 52: return "Error 52: Unsigned driver blocked";
                default: return "Error " + code.ToString(CultureInfo.InvariantCulture);
            }
        }

        internal static List<DriverInfo> GetThirdPartyDrivers()
        {
            var list = new List<DriverInfo>();
            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    "SELECT DeviceName, DeviceClass, DriverProviderName, DriverVersion, InfName, IsSigned FROM Win32_PnPSignedDriver"))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        try
                        {
                            string inf = SafeStr(obj["InfName"], "");
                            if (string.IsNullOrEmpty(inf)) continue;
                            // Focus on OEM (3rd-party) or key hardware classes (Display, Net, Media)
                            string cls = SafeStr(obj["DeviceClass"], "");
                            bool isOem = inf.StartsWith("oem", StringComparison.OrdinalIgnoreCase);
                            bool isEssential = cls.Equals("DISPLAY", StringComparison.OrdinalIgnoreCase) ||
                                               cls.Equals("NET", StringComparison.OrdinalIgnoreCase) ||
                                               cls.Equals("MEDIA", StringComparison.OrdinalIgnoreCase) ||
                                               cls.Equals("BLUETOOTH", StringComparison.OrdinalIgnoreCase);
                            if (!isOem && !isEssential) continue;

                            list.Add(new DriverInfo
                            {
                                DeviceName = SafeStr(obj["DeviceName"], "(Unknown Device)"),
                                DeviceClass = string.IsNullOrEmpty(cls) ? "Other" : cls,
                                Provider = SafeStr(obj["DriverProviderName"], "-"),
                                Version = SafeStr(obj["DriverVersion"], "-"),
                                InfName = inf,
                                IsSigned = obj["IsSigned"] != null && Convert.ToBoolean(obj["IsSigned"])
                            });
                        }
                        finally
                        {
                            obj.Dispose();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("DeviceDriverHelper.GetThirdPartyDrivers", ex.Message, ex.StackTrace);
            }

            return list.OrderBy(d => d.DeviceClass).ThenBy(d => d.DeviceName).ToList();
        }

        internal static Task<string> RunProcessAsync(string fileName, string arguments)
        {
            return Task.Run(() =>
            {
                try
                {
                    using (var proc = new Process
                    {
                        StartInfo = new ProcessStartInfo
                        {
                            FileName = fileName,
                            Arguments = arguments,
                            UseShellExecute = false,
                            RedirectStandardOutput = true,
                            RedirectStandardError = true,
                            CreateNoWindow = true
                        }
                    })
                    {
                        proc.Start();
                        string stdout = proc.StandardOutput.ReadToEnd();
                        string stderr = proc.StandardError.ReadToEnd();
                        proc.WaitForExit();
                        string combined = (stdout + "\r\n" + stderr).Trim();
                        return string.Format(CultureInfo.InvariantCulture, "[Exit Code: {0}]\r\n{1}", proc.ExitCode, combined);
                    }
                }
                catch (Exception ex)
                {
                    Logger.LogError("DeviceDriverHelper.RunProcessAsync", ex.Message, ex.StackTrace);
                    return "Execution error: " + ex.Message;
                }
            });
        }

        internal static List<WifiProfileInfo> GetSavedWifiProfiles()
        {
            var list = new List<WifiProfileInfo>();
            try
            {
                string profilesOut = RunProcessSync("netsh", "wlan show profiles");
                var profileNames = new List<string>();

                foreach (string rawLine in profilesOut.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int colon = rawLine.IndexOf(':');
                    if (colon <= 0) continue;
                    string left = rawLine.Substring(0, colon);
                    string right = rawLine.Substring(colon + 1).Trim();
                    if (!string.IsNullOrEmpty(right) &&
                        (left.IndexOf("All User Profile", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         left.IndexOf("Profile", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         left.IndexOf("Hồ sơ", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        if (!profileNames.Contains(right)) profileNames.Add(right);
                    }
                }

                foreach (string name in profileNames)
                {
                    string safeName = name.Replace("\"", "");
                    string detail = RunProcessSync("netsh", "wlan show profile name=\"" + safeName + "\" key=clear");
                    string auth = "-";
                    string key = "(None / Open)";

                    foreach (string rawLine in detail.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        int colon = rawLine.IndexOf(':');
                        if (colon <= 0) continue;
                        string k = rawLine.Substring(0, colon).Trim();
                        string v = rawLine.Substring(colon + 1).Trim();

                        if (k.IndexOf("Authentication", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            k.IndexOf("Xác thực", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            auth = v;
                        }
                        else if (k.IndexOf("Key Content", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 k.IndexOf("Nội dung khóa", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            key = v;
                        }
                    }

                    list.Add(new WifiProfileInfo
                    {
                        Ssid = name,
                        Authentication = auth,
                        Password = key
                    });
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("DeviceDriverHelper.GetSavedWifiProfiles", ex.Message, ex.StackTrace);
            }

            return list;
        }

        internal static List<HealthAlertItem> CollectSystemHealthAlerts()
        {
            var items = new List<HealthAlertItem>();

            // 1. Disk Free Space Check
            try
            {
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (!drive.IsReady || drive.DriveType != DriveType.Fixed) continue;
                    double freePct = drive.TotalSize > 0 ? (drive.AvailableFreeSpace * 100.0 / drive.TotalSize) : 100.0;
                    string sev = freePct < 10.0 ? "Error" : (freePct < 18.0 ? "Warning" : "OK");
                    items.Add(new HealthAlertItem
                    {
                        Area = "Storage (" + drive.Name.TrimEnd('\\') + ")",
                        Severity = sev,
                        Summary = string.Format(CultureInfo.InvariantCulture, "{0:0.1} GB free ({1:0}%)", drive.AvailableFreeSpace / 1073741824.0, freePct),
                        Details = string.Format(CultureInfo.InvariantCulture, "Total: {0:0.1} GB | FileSystem: {1}", drive.TotalSize / 1073741824.0, drive.DriveFormat)
                    });
                }
            }
            catch { }

            // 2. Antivirus Posture (SecurityCenter2)
            try
            {
                var avNames = new List<string>();
                using (var searcher = new ManagementObjectSearcher(@"root\SecurityCenter2", "SELECT displayName FROM AntiVirusProduct"))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        try
                        {
                            string n = SafeStr(obj["displayName"], "");
                            if (!string.IsNullOrEmpty(n)) avNames.Add(n);
                        }
                        finally { obj.Dispose(); }
                    }
                }
                items.Add(new HealthAlertItem
                {
                    Area = "Antivirus",
                    Severity = avNames.Count > 0 ? "OK" : "Warning",
                    Summary = avNames.Count > 0 ? string.Join(", ", avNames) : "No registered Antivirus detected",
                    Details = "Queried via WMI root\\SecurityCenter2"
                });
            }
            catch
            {
                items.Add(new HealthAlertItem
                {
                    Area = "Antivirus",
                    Severity = "Warning",
                    Summary = "Antivirus status UNKNOWN - SecurityCenter2 unavailable (e.g. Windows Server)",
                    Details = "Not an OK result. Verify Windows Defender via Get-MpComputerStatus / Windows Security."
                });
            }

            // 3. PnP Device Error Count
            var pnpErrors = GetPnpDevices(true);
            items.Add(new HealthAlertItem
            {
                Area = "Device Manager",
                Severity = pnpErrors.Count > 0 ? "Warning" : "OK",
                Summary = pnpErrors.Count > 0
                    ? string.Format(CultureInfo.InvariantCulture, "{0} device(s) have driver/hardware errors", pnpErrors.Count)
                    : "All PnP devices reporting healthy (0 errors)",
                Details = pnpErrors.Count > 0 ? string.Join("; ", pnpErrors.Take(3).Select(d => d.Name)) : "No yellow-bang devices"
            });

            // 4. Recent Unexpected Shutdowns (Event ID 41 / 6008 in System log, last 7 days)
            try
            {
                int shutdownCount = 0;
                DateTime cutoff = DateTime.Now.AddDays(-7);
                using (var log = new EventLog("System"))
                {
                    int checkedCount = 0;
                    for (int i = log.Entries.Count - 1; i >= 0 && checkedCount < 400; i--, checkedCount++)
                    {
                        var entry = log.Entries[i];
                        if (entry.TimeGenerated < cutoff) break;
                        long id = entry.InstanceId & 0xFFFF;
                        string src = entry.Source ?? string.Empty;
                        if ((id == 41 && src.IndexOf("Kernel-Power", StringComparison.OrdinalIgnoreCase) >= 0) ||
                            (id == 6008 && src.IndexOf("EventLog", StringComparison.OrdinalIgnoreCase) >= 0))
                            shutdownCount++;
                    }
                }
                items.Add(new HealthAlertItem
                {
                    Area = "System Stability (7d)",
                    Severity = shutdownCount > 0 ? "Warning" : "OK",
                    Summary = shutdownCount > 0
                        ? string.Format(CultureInfo.InvariantCulture, "{0} unexpected shutdown/Kernel-Power event(s) in last 7 days", shutdownCount)
                        : "0 unexpected shutdowns in last 7 days",
                    Details = "Checked System Event Log for Event IDs 41 & 6008"
                });
            }
            catch { }

            // 5. Battery Status (Laptops)
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT Name, EstimatedChargeRemaining, Status FROM Win32_Battery"))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        try
                        {
                            string charge = obj["EstimatedChargeRemaining"] != null ? (obj["EstimatedChargeRemaining"].ToString() + "%") : "-";
                            items.Add(new HealthAlertItem
                            {
                                Area = "Battery",
                                Severity = "OK",
                                Summary = SafeStr(obj["Name"], "Battery") + " — Charge: " + charge,
                                Details = "Status: " + SafeStr(obj["Status"], "OK")
                            });
                        }
                        finally { obj.Dispose(); }
                    }
                }
            }
            catch { }

            return items;
        }

        internal static List<VendorDriverLink> GetEssentialDriverLinks()
        {
            return new List<VendorDriverLink>
            {
                new VendorDriverLink { Category = "Wi-Fi / LAN / Chipset", Vendor = "Intel", Title = "Intel Driver & Support Assistant (Wi-Fi / Bluetooth / Ethernet)", Url = "https://www.intel.com/content/www/us/en/support/detect.html" },
                new VendorDriverLink { Category = "Audio & Ethernet LAN", Vendor = "Realtek", Title = "Realtek Official PCIe LAN & HD Audio Downloads", Url = "https://www.realtek.com/Download/Index?cate_id=193" },
                new VendorDriverLink { Category = "Display / GPU", Vendor = "NVIDIA", Title = "NVIDIA Official GeForce / RTX Drivers", Url = "https://www.nvidia.com/Download/index.aspx" },
                new VendorDriverLink { Category = "Display / Chipset", Vendor = "AMD", Title = "AMD Auto-Detect & Adrenalin / Chipset Drivers", Url = "https://www.amd.com/en/support/download/drivers.html" },
                new VendorDriverLink { Category = "OEM Support", Vendor = "Dell", Title = "Dell Command | Update & Support Drivers", Url = "https://www.dell.com/support/home/en-us/products" },
                new VendorDriverLink { Category = "OEM Support", Vendor = "Lenovo", Title = "Lenovo Commercial Vantage / System Update", Url = "https://pcsupport.lenovo.com/" },
                new VendorDriverLink { Category = "OEM Support", Vendor = "HP", Title = "HP Support Assistant & Official Drivers", Url = "https://support.hp.com/drivers" }
            };
        }

        static string RunProcessSync(string fileName, string arguments)
        {
            try
            {
                using (var proc = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = fileName,
                        Arguments = arguments,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    }
                })
                {
                    proc.Start();
                    string output = proc.StandardOutput.ReadToEnd();
                    proc.WaitForExit(5000);
                    return output;
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        static string SafeStr(object obj, string fallback)
        {
            string s = obj != null ? obj.ToString().Trim() : string.Empty;
            return string.IsNullOrEmpty(s) ? fallback : s;
        }
    }
}
