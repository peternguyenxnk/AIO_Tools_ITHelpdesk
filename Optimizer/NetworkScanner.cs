using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading.Tasks;

namespace Optimizer {
    /// <summary>
    /// Network Scanner - Local network device discovery
    /// Scans local subnet for connected devices
    /// </summary>
    internal static class NetworkScanner {
        /// <summary>
        /// Scan local subnet for connected devices
        /// </summary>
        public static async Task<List<NetworkDevice>> ScanLocalSubnetAsync(string subnetPrefix = "192.168.1.", int timeoutMs = 500) {
            var devices = new List<NetworkDevice>();
            var tasks = new List<Task<NetworkDevice>>();

            try {
                // Get local IP to determine subnet
                var localIP = GetLocalIPAddress();
                if (string.IsNullOrEmpty(localIP)) {
                    Logger.LogError("NetworkScanner.ScanLocalSubnet", "Could not determine local IP address", "");
                    return devices;
                }

                // Extract subnet prefix from local IP
                var parts = localIP.Split('.');
                if (parts.Length != 4) return devices;
                
                string detectedSubnet = $"{parts[0]}.{parts[1]}.{parts[2]}.";
                if (!string.IsNullOrEmpty(subnetPrefix) && subnetPrefix != "192.168.1.") {
                    detectedSubnet = subnetPrefix;
                }

                // Scan all 254 hosts in parallel
                var scanTasks = Enumerable.Range(1, 254)
                    .Select(i => Task.Run(() => ScanHost(detectedSubnet + i, timeoutMs)))
                    .ToArray();

                var results = await Task.WhenAll(scanTasks);
                devices = results.Where(d => d != null && d.IsOnline).ToList();

                // Enrich with ARP table data
                var arpTable = NetworkMonitor.GetArpTable();
                foreach (var device in devices) {
                    var arpEntry = arpTable.FirstOrDefault(a => a.IPAddress == device.IPAddress);
                    if (arpEntry != null) {
                        device.MacAddress = arpEntry.MacAddress;
                    }
                }

                // Try to resolve hostnames
                foreach (var device in devices) {
                    try {
                        var hostEntry = await Dns.GetHostEntryAsync(device.IPAddress);
                        device.Hostname = hostEntry.HostName;
                    } catch {
                        device.Hostname = "Unknown";
                    }
                }

            } catch (Exception ex) {
                Logger.LogError("NetworkScanner.ScanLocalSubnet", ex.Message, ex.StackTrace);
            }

            return devices.OrderBy(d => d.IPAddress).ToList();
        }

        private static async Task<NetworkDevice> ScanHost(string ip, int timeoutMs) {
            try {
                using (var ping = new Ping()) {
                    var reply = await ping.SendPingAsync(ip, timeoutMs);
                    if (reply.Status == IPStatus.Success) {
                        return new NetworkDevice {
                            IPAddress = ip,
                            IsOnline = true,
                            ResponseTimeMs = (int)reply.RoundtripTime,
                            LastSeen = DateTime.Now
                        };
                    }
                }
            } catch { }
            return null;
        }

        private static string GetLocalIPAddress() {
            try {
                var host = Dns.GetHostEntry(Dns.GetHostName());
                foreach (var ip in host.AddressList) {
                    if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) {
                        return ip.ToString();
                    }
                }
            } catch { }
            return null;
        }

        /// <summary>
        /// Get MAC vendor information (requires online lookup)
        /// </summary>
        public static async Task<string> GetMacVendorAsync(string macAddress) {
            if (string.IsNullOrEmpty(macAddress) || macAddress.Length < 8) return "Unknown";

            // Common MAC address prefixes for major vendors
            var knownVendors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
                { "00:50:56", "VMware" },
                { "00:0C:29", "VMware" },
                { "00:1C:42", "Parallels" },
                { "00:03:FF", "Microsoft" },
                { "00:15:5D", "Microsoft (Hyper-V)" },
                { "28:D2:44", "Intel" },
                { "30:9C:23", "Intel" },
                { "54:BE:53", "Intel" },
                { "B4:AE:2B", "Intel" },
                { "C8:5B:76", "Intel" },
                { "D4:3A:65", "Intel" },
                { "F8:BC:12", "Intel" },
                { "00:1A:A0", "Dell" },
                { "18:03:73", "Dell" },
                { "20:47:47", "Dell" },
                { "24:6E:96", "Dell" },
                { "B0:83:FE", "Dell" },
                { "F8:B1:56", "Dell" },
                { "00:1B:21", "Lenovo" },
                { "20:59:A0", "Lenovo" },
                { "54:E6:FC", "Lenovo" },
                { "80:01:80", "Lenovo" },
                { "00:26:18", "Hewlett-Packard" },
                { "30:E9:8D", "Hewlett-Packard" },
                { "60:45:5C", "Hewlett-Packard" },
                { "94:57:A5", "Hewlett-Packard" },
                { "C8:D3:FF", "Hewlett-Packard" },
                { "F0:92:FA", "Hewlett-Packard" },
                { "00:17:31", "Cisco" },
                { "00:1B:0C", "Cisco" },
                { "00:1D:45", "Cisco" },
                { "00:25:0E", "Cisco" },
                { "00:26:0B", "Cisco" },
                { "00:50:56", "VMware" },
                { "00:05:69", "VMware" },
                { "00:1C:14", "VMware" },
                { "00:0F:4B", "VMware" },
                { "00:1B:77", "Apple" },
                { "00:1E:C2", "Apple" },
                { "00:23:12", "Apple" },
                { "00:25:00", "Apple" },
                { "00:26:08", "Apple" },
                { "00:26:4B", "Apple" },
                { "00:26:BB", "Apple" },
                { "04:0C:CC", "Apple" },
                { "04:26:65", "Apple" },
                { "08:66:98", "Apple" },
                { "08:66:DA", "Apple" },
                { "0C:3E:9F", "Apple" },
                { "10:40:61", "Apple" },
                { "10:9D:F5", "Apple" },
                { "14:20:5F", "Apple" },
                { "14:9C:4EB", "Apple" },
                { "18:26:DA", "Apple" },
                { "18:65:90", "Apple" },
                { "1C:1B:0D", "Apple" },
                { "1C:9E:CF", "Apple" },
                { "20:7C:8F", "Apple" },
                { "20:A2:E4", "Apple" },
                { "24:A0:74", "Apple" },
                { "24:AB:81", "Apple" },
                { "28:CF:E9", "Apple" },
                { "2C:BE:EB", "Apple" },
                { "30:F7:C5", "Apple" },
                { "34:51:C9", "Apple" },
                { "3C:07:71", "Apple" },
                { "40:33:1A", "Apple" },
                { "40:98:4E", "Apple" },
                { "44:2A:60", "Apple" },
                { "48:60:BC", "Apple" },
                { "48:99:2B", "Apple" },
                { "4C:7C:29", "Apple" },
                { "50:71:E6", "Apple" },
                { "54:4E:90", "Apple" },
                { "54:72:4F", "Apple" },
                { "54:AE:27", "Apple" },
                { "58:17:0C", "Apple" },
                { "58:55:4D", "Apple" },
                { "5C:59:48", "Apple" },
                { "5C:F9:DD", "Apple" },
                { "60:03:47", "Apple" },
                { "60:C5:47", "Apple" },
                { "60:F4:45", "Apple" },
                { "64:20:0C", "Apple" },
                { "64:76:BA", "Apple" },
                { "68:5B:35", "Apple" },
                { "68:96:7B", "Apple" },
                { "6C:40:08", "Apple" },
                { "6C:70:9F", "Apple" },
                { "70:56:81", "Apple" },
                { "70:DE:02", "Apple" },
                { "74:1B:B2", "Apple" },
                { "74:E5:37", "Apple" },
                { "78:31:C1", "Apple" },
                { "78:4F:43", "Apple" },
                { "78:6C:1C", "Apple" },
                { "78:9F:70", "Apple" },
                { "7C:50:49", "Apple" },
                { "7C:6D:62", "Apple" },
                { "7C:D1:5A", "Apple" },
                { "80:7B:1E", "Apple" },
                { "80:ED:2C", "Apple" },
                { "84:38:35", "Apple" },
                { "84:85:06", "Apple" },
                { "84:FC:FE", "Apple" },
                { "88:53:95", "Apple" },
                { "88:66:A5", "Apple" },
                { "8C:00:6D", "Apple" },
                { "8C:29:37", "Apple" },
                { "8C:58:77", "Apple" },
                { "8C:85:90", "Apple" },
                { "90:27:E4", "Apple" },
                { "90:60:F1", "Apple" },
                { "90:72:40", "Apple" },
                { "90:84:0D", "Apple" },
                { "90:B1:34", "Apple" },
                { "94:94:26", "Apple" },
                { "98:03:D8", "Apple" },
                { "98:B8:E3", "Apple" },
                { "98:D6:F7", "Apple" },
                { "9C:04:EB", "Apple" },
                { "9C:20:7B", "Apple" },
                { "9C:29:3F", "Apple" },
                { "9C:4E:36", "Apple" },
                { "9C:B2:54", "Apple" },
                { "A0:18:28", "Apple" },
                { "A0:3C:2D", "Apple" },
                { "A0:99:9B", "Apple" },
                { "A4:5E:60", "Apple" },
                { "A4:B1:C1", "Apple" },
                { "A4:D1:8C", "Apple" },
                { "A8:20:66", "Apple" },
                { "A8:5B:78", "Apple" },
                { "A8:60:B6", "Apple" },
                { "A8:66:7F", "Apple" },
                { "A8:8E:24", "Apple" },
                { "A8:BE:27", "Apple" },
                { "AC:1F:72", "Apple" },
                { "AC:3C:0B", "Apple" },
                { "AC:61:23", "Apple" },
                { "AC:7A:46", "Apple" },
                { "AC:87:A3", "Apple" },
                { "AC:BC:32", "Apple" },
                { "AC:CF:23", "Apple" },
                { "B0:34:8B", "Apple" },
                { "B0:48:7A", "Apple" },
                { "B0:65:BD", "Apple" },
                { "B0:70:2D", "Apple" },
                { "B0:9F:BA", "Apple" },
                { "B0:AE:BC", "Apple" },
                { "B4:18:D1", "Apple" },
                { "B4:8B:19", "Apple" },
                { "B4:9D:B4", "Apple" },
                { "B4:A8:2E", "Apple" },
                { "B4:F6:1C", "Apple" },
                { "B8:09:8A", "Apple" },
                { "B8:17:C2", "Apple" },
                { "B8:53:AC", "Apple" },
                { "B8:63:BC", "Apple" },
                { "B8:78:2E", "Apple" },
                { "B8:8D:12", "Apple" },
                { "B8:E8:56", "Apple" },
                { "B8:FF:6F", "Apple" },
                { "BC:4B:FB", "Apple" },
                { "BC:52:B0", "Apple" },
                { "BC:67:1C", "Apple" },
                { "BC:92:6B", "Apple" },
                { "BC:CC:09", "Apple" },
                { "BC:DC:43", "Apple" },
                { "BC:EE:7B", "Apple" },
                { "C0:1D:02", "Apple" },
                { "C0:63:94", "Apple" },
                { "C0:84:7A", "Apple" },
                { "C0:9F:42", "Apple" },
                { "C0:A2:6D", "Apple" },
                { "C0:CC:3E", "Apple" },
                { "C4:2C:03", "Apple" },
                { "C4:B3:01", "Apple" },
                { "C8:1E:E4", "Apple" },
                { "C8:3C:85", "Apple" },
                { "C8:69:CD", "Apple" },
                { "C8:80:6E", "Apple" },
                { "C8:B3:74", "Apple" },
                { "C8:BD:35", "Apple" },
                { "C8:E0:E9", "Apple" },
                { "CC:03:FA", "Apple" },
                { "CC:08:E0", "Apple" },
                { "CC:20:E8", "Apple" },
                { "CC:29:F5", "Apple" },
                { "CC:78:5F", "Apple" },
                { "CC:B3 AB", "Apple" },
                { "CC:FB:6B", "Apple" },
                { "D0:03:4B", "Apple" },
                { "D0:23:DB", "Apple" },
                { "D0:25:98", "Apple" },
                { "D0:4F:7E", "Apple" },
                { "D0:81:7A", "Apple" },
                { "D0:A3:B9", "Apple" },
                { "D0:C7:C0", "Apple" },
                { "D0:E1:40", "Apple" },
                { "D4:61:9D", "Apple" },
                { "D4:6A:A8", "Apple" },
                { "D4:9A:20", "Apple" },
                { "D4:DC:A9", "Apple" },
                { "D4:F4:BE", "Apple" },
                { "D8:00:4C", "Apple" },
                { "D8:1D:72", "Apple" },
                { "D8:96:95", "Apple" },
                { "D8:9E:61", "Apple" },
                { "D8:BB:2C", "Apple" },
                { "D8:CF:9C", "Apple" },
                { "DC:2B:61", "Apple" },
                { "DC:9B:9C", "Apple" },
                { "DC:A4:CA", "Apple" },
                { "DC:E7:1D", "Apple" },
                { "E0:5F:B9", "Apple" },
                { "E0:64:BB", "Apple" },
                { "E0:AC:CB", "Apple" },
                { "E0:B2:45", "Apple" },
                { "E0:C7:67", "Apple" },
                { "E0:F8:47", "Apple" },
                { "E4:25:E9", "Apple" },
                { "E4:8B:7F", "Apple" },
                { "E4:98:D6", "Apple" },
                { "E4:CE:70", "Apple" },
                { "E4:E4:AB", "Apple" },
                { "E4:E7:49", "Apple" },
                { "E6:57:8E", "Apple" },
                { "E8:80:2E", "Apple" },
                { "E8:8D:28", "Apple" },
                { "E8:B0:CE", "Apple" },
                { "EC:17:2F", "Apple" },
                { "EC:35:86", "Apple" },
                { "EC:8C:A2", "Apple" },
                { "EC:AE:CA", "Apple" },
                { "F0:18:98", "Apple" },
                { "F0:26:2D", "Apple" },
                { "F0:71:EB", "Apple" },
                { "F0:90:AF", "Apple" },
                { "F0:9E:63", "Apple" },
                { "F0:DB:E2", "Apple" },
                { "F0:DE:71", "Apple" },
                { "F0:F6:1C", "Apple" },
                { "F4:0E:11", "Apple" },
                { "F4:1B:F1", "Apple" },
                { "F4:36:E1", "Apple" },
                { "F4:8E:38", "Apple" },
                { "F4:B3:81", "Apple" },
                { "F4:BC:30", "Apple" },
                { "F4:F1:5A", "Apple" },
                { "F4:F2:6D", "Apple" },
                { "F6:19:67", "Apple" },
                { "F6:2F:EC", "Apple" },
                { "F8:03:77", "Apple" },
                { "F8:0D:60", "Apple" },
                { "F8:1A:67", "Apple" },
                { "F8:27:93", "Apple" },
                { "F8:2F:B8", "Apple" },
                { "F8:38:80", "Apple" },
                { "F8:46:2D", "Apple" },
                { "F8:55:E8", "Apple" },
                { "F8:72:EA", "Apple" },
                { "F8:82:7B", "Apple" },
                { "F8:95:EA", "Apple" },
                { "F8:A9:D0", "Apple" },
                { "F8:B5:99", "Apple" },
                { "F8:D1:5A", "Apple" },
                { "F8:E0:79", "Apple" },
                { "FA:CF:84", "Apple" },
                { "FC:2A:9C", "Apple" },
                { "FC:5F:C4", "Apple" },
                { "FC:81:a5", "Apple" },
                { "FC:FC:48", "Apple" },
                { "FE:C2:39", "Apple" },
                { "FF:E6:B2", "Apple" },
            };

            // Extract OUI (first 3 bytes)
            var macClean = macAddress.Replace("-", ":").Replace(".", ":").ToUpper();
            var macParts = macClean.Split(':');
            if (macParts.Length >= 3) {
                string oui = $"{macParts[0]}:{macParts[1]}:{macParts[2]}";
                if (knownVendors.TryGetValue(oui, out string vendor)) {
                    return vendor;
                }
            }

            return "Unknown";
        }

        /// <summary>
        /// Get network device information
        /// </summary>
        public class NetworkDevice {
            public string IPAddress { get; set; }
            public string MacAddress { get; set; }
            public string Hostname { get; set; }
            public string Manufacturer { get; set; }
            public bool IsOnline { get; set; }
            public int ResponseTimeMs { get; set; }
            public DateTime? LastSeen { get; set; }
            public string DeviceType { get; set; }
            public List<string> OpenPorts { get; set; } = new List<string>();
        }
    }
}