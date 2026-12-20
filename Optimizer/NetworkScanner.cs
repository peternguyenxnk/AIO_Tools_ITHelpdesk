using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Optimizer {
    /// <summary>
    /// Network Scanner - Local subnet host discovery with ARP &amp; OUI vendor enrichment.
    /// </summary>
    internal static class NetworkScanner {
        static readonly Dictionary<string, string> _knownVendors = BuildVendorTable();

        static Dictionary<string, string> BuildVendorTable()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string[,] entries = new string[,]
            {
                { "00:50:56", "VMware" }, { "00:0C:29", "VMware" }, { "00:05:69", "VMware" }, { "00:1C:14", "VMware" },
                { "00:1C:42", "Parallels" }, { "08:00:27", "Oracle VirtualBox" },
                { "00:03:FF", "Microsoft" }, { "00:15:5D", "Microsoft (Hyper-V)" },
                { "28:D2:44", "Intel" }, { "30:9C:23", "Intel" }, { "54:BE:53", "Intel" }, { "B4:AE:2B", "Intel" },
                { "C8:5B:76", "Intel" }, { "D4:3A:65", "Intel" }, { "F8:BC:12", "Intel" },
                { "00:1A:A0", "Dell" }, { "18:03:73", "Dell" }, { "20:47:47", "Dell" }, { "24:6E:96", "Dell" },
                { "B0:83:FE", "Dell" }, { "F8:B1:56", "Dell" },
                { "00:1B:21", "Lenovo" }, { "20:59:A0", "Lenovo" }, { "54:E6:FC", "Lenovo" }, { "80:01:80", "Lenovo" },
                { "00:26:18", "HP" }, { "30:E9:8D", "HP" }, { "60:45:5C", "HP" }, { "94:57:A5", "HP" },
                { "C8:D3:FF", "HP" }, { "F0:92:FA", "HP" },
                { "00:17:31", "Cisco" }, { "00:1B:0C", "Cisco" }, { "00:1D:45", "Cisco" }, { "00:25:0E", "Cisco" },
                { "00:26:0B", "Cisco" },
                { "B8:27:EB", "Raspberry Pi" }, { "DC:A6:32", "Raspberry Pi" }, { "E4:5F:01", "Raspberry Pi" },
                { "18:E8:29", "Ubiquiti" }, { "24:5A:4C", "Ubiquiti" }, { "74:83:C2", "Ubiquiti" }, { "F0:9F:C2", "Ubiquiti" },
                { "14:CC:20", "TP-Link" }, { "50:C7:BF", "TP-Link" }, { "98:DA:C4", "TP-Link" }, { "C0:25:E9", "TP-Link" },
                { "04:D9:F5", "ASUS" }, { "1C:87:2C", "ASUS" }, { "2C:FD:A1", "ASUS" },
                { "00:1B:77", "Apple" }, { "00:1E:C2", "Apple" }, { "00:23:12", "Apple" }, { "00:25:00", "Apple" },
                { "00:26:08", "Apple" }, { "04:0C:CC", "Apple" }, { "18:65:90", "Apple" }, { "28:CF:E9", "Apple" },
                { "3C:07:71", "Apple" }, { "60:03:47", "Apple" }, { "78:4F:43", "Apple" }, { "8C:85:90", "Apple" },
                { "A4:5E:60", "Apple" }, { "AC:BC:32", "Apple" }, { "BC:52:B0", "Apple" }, { "D0:03:4B", "Apple" },
                { "F0:18:98", "Apple" }, { "F8:FF:C2", "Apple" }
            };

            int len = entries.GetLength(0);
            for (int i = 0; i < len; i++)
            {
                map[entries[i, 0]] = entries[i, 1];
            }
            return map;
        }

        public static string DetectLocalSubnetPrefix()
        {
            try
            {
                foreach (var iface in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (iface.OperationalStatus != OperationalStatus.Up) continue;
                    if (iface.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                    var props = iface.GetIPProperties();
                    if (props.GatewayAddresses.Count == 0) continue;

                    foreach (var ua in props.UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            string[] parts = ua.Address.ToString().Split('.');
                            if (parts.Length == 4)
                            {
                                return parts[0] + "." + parts[1] + "." + parts[2] + ".";
                            }
                        }
                    }
                }

                string fallbackIp = GetLocalIPAddress();
                if (!string.IsNullOrEmpty(fallbackIp))
                {
                    string[] parts = fallbackIp.Split('.');
                    if (parts.Length == 4)
                    {
                        return parts[0] + "." + parts[1] + "." + parts[2] + ".";
                    }
                }
            }
            catch { }
            return "192.168.1.";
        }

        public static async Task<List<NetworkDevice>> ScanLocalSubnetAsync(string subnetPrefix = null, int timeoutMs = 450, CancellationToken cancellationToken = default(CancellationToken))
        {
            var devices = new List<NetworkDevice>();

            try
            {
                string prefix = string.IsNullOrWhiteSpace(subnetPrefix)
                    ? DetectLocalSubnetPrefix()
                    : subnetPrefix.Trim();

                if (!prefix.EndsWith(".", StringComparison.Ordinal))
                {
                    string[] p = prefix.Split('.');
                    if (p.Length >= 3) prefix = p[0] + "." + p[1] + "." + p[2] + ".";
                    else prefix += ".";
                }

                var scanTasks = Enumerable.Range(1, 254)
                    .Select(i => ScanHostAsync(prefix + i, i, timeoutMs, cancellationToken))
                    .ToArray();

                // Real cancellation: SendPingAsync cannot be cancelled,
                // so race completion against the token and keep only
                // hosts that actually finished (partial, honest).
                Task<NetworkDevice[]> all = Task.WhenAll(scanTasks);
                if (cancellationToken.CanBeCanceled)
                {
                    Task cancelled = Task.Delay(Timeout.Infinite, cancellationToken);
                    Task winner = await Task.WhenAny(all, cancelled).ConfigureAwait(false);
                    if (winner != all)
                    {
                        devices = scanTasks
                            .Where(t => t.Status == TaskStatus.RanToCompletion && t.Result != null && t.Result.IsOnline)
                            .Select(t => t.Result).ToList();
                        return devices.OrderBy(d => d.HostOctet).ToList();
                    }
                }
                var results = await all.ConfigureAwait(false);
                devices = results.Where(d => d != null && d.IsOnline).ToList();

                var arpTable = NetworkMonitor.GetArpTable();
                foreach (var device in devices)
                {
                    var arpEntry = arpTable.FirstOrDefault(a => string.Equals(a.IPAddress, device.IPAddress, StringComparison.Ordinal));
                    if (arpEntry != null)
                    {
                        device.MacAddress = arpEntry.MacAddress;
                        device.Manufacturer = GetMacVendor(arpEntry.MacAddress);
                    }
                    else
                    {
                        device.MacAddress = "-";
                        device.Manufacturer = "Local / Unknown";
                    }
                }

                var dnsTasks = devices.Select(async d =>
                {
                    if (cancellationToken.IsCancellationRequested) return;
                    try
                    {
                        var hostEntry = await Dns.GetHostEntryAsync(d.IPAddress).ConfigureAwait(false);
                        d.Hostname = hostEntry != null && !string.IsNullOrEmpty(hostEntry.HostName) ? hostEntry.HostName : "-";
                    }
                    catch
                    {
                        d.Hostname = "-";
                    }
                }).ToArray();

                await Task.WhenAll(dnsTasks).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Logger.LogError("NetworkScanner.ScanLocalSubnetAsync", ex.Message, ex.StackTrace);
            }

            return devices.OrderBy(d => d.HostOctet).ToList();
        }

        static async Task<NetworkDevice> ScanHostAsync(string ip, int octet, int timeoutMs, CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return null;
            try
            {
                using (var ping = new Ping())
                {
                    var reply = await ping.SendPingAsync(ip, timeoutMs).ConfigureAwait(false);
                    if (reply != null && reply.Status == IPStatus.Success)
                    {
                        return new NetworkDevice
                        {
                            IPAddress = ip,
                            HostOctet = octet,
                            IsOnline = true,
                            ResponseTimeMs = (int)reply.RoundtripTime,
                            LastSeen = DateTime.Now
                        };
                    }
                }
            }
            catch { }
            return null;
        }

        static string GetLocalIPAddress()
        {
            try
            {
                var host = Dns.GetHostEntry(Dns.GetHostName());
                foreach (var ip in host.AddressList)
                {
                    if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                    {
                        return ip.ToString();
                    }
                }
            }
            catch { }
            return null;
        }

        public static string GetMacVendor(string macAddress)
        {
            if (string.IsNullOrEmpty(macAddress) || macAddress.Length < 8) return "Unknown";

            string macClean = macAddress.Replace("-", ":").Replace(".", ":").ToUpperInvariant();
            string[] macParts = macClean.Split(':');
            if (macParts.Length >= 3)
            {
                string oui = macParts[0] + ":" + macParts[1] + ":" + macParts[2];
                string vendor;
                if (_knownVendors.TryGetValue(oui, out vendor))
                {
                    return vendor;
                }
            }
            return "Unknown";
        }

        public static Task<string> GetMacVendorAsync(string macAddress)
        {
            return Task.FromResult(GetMacVendor(macAddress));
        }

        public sealed class NetworkDevice {
            public string IPAddress { get; set; }
            public int HostOctet { get; set; }
            public string MacAddress { get; set; }
            public string Hostname { get; set; }
            public string Manufacturer { get; set; }
            public bool IsOnline { get; set; }
            public int ResponseTimeMs { get; set; }
            public DateTime? LastSeen { get; set; }
        }
    }
}
