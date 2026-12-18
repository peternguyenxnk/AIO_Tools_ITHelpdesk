using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace Optimizer {
    /// <summary>
    /// Network Monitoring & Visibility - v1.0.2
    /// Provides real-time network monitoring capabilities for IT admins
    /// </summary>
    internal static class NetworkMonitor {
        #region P/Invoke Declarations

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern int GetIpNetTable(IntPtr pIpNetTable, ref int Size, bool Order);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MIB_IPNETROW {
            [MarshalAs(UnmanagedType.U4)]
            public int Index;
            [MarshalAs(UnmanagedType.U4)]
            public int PhysAddrLength;
            [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 1)]
            public IntPtr PhysAddr;
            [MarshalAs(UnmanagedType.U4)]
            public int AddrLength;
            [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 3)]
            public IntPtr Addr;
        }

        #endregion

        #region 1. Real-time Network Adapter Monitor

        /// <summary>
        /// Get all network adapters with bandwidth/utilization statistics
        /// </summary>
        public static List<NetworkAdapterInfo> GetNetworkAdapters() {
            var adapters = new List<NetworkAdapterInfo>();
            try {
                var interfaces = NetworkInterface.GetAllNetworkInterfaces();
                foreach (var iface in interfaces) {
                    var stats = iface.GetIPv4Statistics();
                    var adapter = new NetworkAdapterInfo {
                        Id = iface.Id,
                        Name = iface.Name,
                        Description = iface.Description,
                        Type = iface.NetworkInterfaceType.ToString(),
                        Status = iface.OperationalStatus.ToString(),
                        Speed = iface.Speed,
                        MacAddress = iface.GetPhysicalAddress().ToString(),
                        BytesReceived = stats.BytesReceived,
                        BytesSent = stats.BytesSent,
                        PacketsReceived = stats.PacketsReceived,
                        PacketsSent = stats.PacketsSent,
                        IsReceiveOnly = iface.IsReceiveOnly,
                        SupportsMulticast = iface.SupportsMulticast
                    };

                    var ipProps = iface.GetIPProperties();
                    foreach (var ua in ipProps.UnicastAddresses) {
                        adapter.IPv4Addresses.Add(ua.Address.ToString());
                    }
                    foreach (var gateway in ipProps.GatewayAddresses) {
                        adapter.Gateways.Add(gateway.Address.ToString());
                    }
                    foreach (var dns in ipProps.DnsAddresses) {
                        adapter.DnsServers.Add(dns.ToString());
                    }

                    adapters.Add(adapter);
                }
            } catch (Exception ex) {
                Logger.LogError("NetworkMonitor.GetNetworkAdapters", ex.Message, ex.StackTrace);
            }
            return adapters;
        }

        #endregion

        #region 2. Active Connections Viewer (Netstat-like)

        /// <summary>
        /// Get all active TCP connections (netstat-like)
        /// </summary>
        public static List<ActiveConnection> GetActiveTcpConnections() {
            var connections = new List<ActiveConnection>();
            try {
                var tcpConnections = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpConnections();
                foreach (var conn in tcpConnections) {
                    connections.Add(new ActiveConnection {
                        LocalEndPoint = conn.LocalEndPoint.ToString(),
                        RemoteEndPoint = conn.RemoteEndPoint.ToString(),
                        State = conn.State.ToString(),
                        Protocol = "TCP"
                    });
                }
            } catch (Exception ex) {
                Logger.LogError("NetworkMonitor.GetActiveTcpConnections", ex.Message, ex.StackTrace);
            }
            return connections;
        }

        /// <summary>
        /// Get all active UDP listeners
        /// </summary>
        public static List<ActiveConnection> GetActiveUdpListeners() {
            var connections = new List<ActiveConnection>();
            try {
                var udpEndpoints = IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners();
                foreach (var ep in udpEndpoints) {
                    connections.Add(new ActiveConnection {
                        LocalEndPoint = ep.ToString(),
                        RemoteEndPoint = "N/A",
                        State = "Listening",
                        Protocol = "UDP"
                    });
                }
            } catch (Exception ex) {
                Logger.LogError("NetworkMonitor.GetActiveUdpListeners", ex.Message, ex.StackTrace);
            }
            return connections;
        }

        #endregion

        #region 3. Listening Ports Scanner

        /// <summary>
        /// Get all listening ports (TCP + UDP)
        /// </summary>
        public static List<ListeningPort> GetListeningPorts() {
            var ports = new List<ListeningPort>();
            try {
                var tcpListeners = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
                foreach (var ep in tcpListeners) {
                    ports.Add(new ListeningPort {
                        Port = ep.Port,
                        Address = ep.Address.ToString(),
                        Protocol = "TCP",
                        State = "Listening"
                    });
                }

                var udpEndpoints = IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners();
                foreach (var ep in udpEndpoints) {
                    ports.Add(new ListeningPort {
                        Port = ep.Port,
                        Address = ep.Address.ToString(),
                        Protocol = "UDP",
                        State = "Listening"
                    });
                }
            } catch (Exception ex) {
                Logger.LogError("NetworkMonitor.GetListeningPorts", ex.Message, ex.StackTrace);
            }
            return ports.OrderBy(p => p.Port).ToList();
        }

        #endregion

        #region 4. ARP Table Monitor

        /// <summary>
        /// Get ARP table (IP to MAC mappings)
        /// </summary>
        public static List<ArpEntry> GetArpTable() {
            var entries = new List<ArpEntry>();
            try {
                int size = 15000;
                IntPtr buffer = Marshal.AllocHGlobal(size);
                try {
                    int result = GetIpNetTable(buffer, ref size, true);
                    if (result == 0) {
                        int entrySize = Marshal.SizeOf(typeof(MIB_IPNETROW));
                        IntPtr current = buffer;

                        for (int i = 0; i < 1000; i++) {
                            MIB_IPNETROW row = (MIB_IPNETROW)Marshal.PtrToStructure(current, typeof(MIB_IPNETROW));
                            if (row.Index == 0) break;

                            entries.Add(new ArpEntry {
                                InterfaceIndex = row.Index,
                                MacAddress = FormatMacAddress(row.PhysAddr, row.PhysAddrLength),
                                IPAddress = FormatIPAddress(row.Addr, row.AddrLength)
                            });

                            current = IntPtr.Add(current, entrySize);
                        }
                    }
                } finally {
                    Marshal.FreeHGlobal(buffer);
                }
            } catch (Exception ex) {
                Logger.LogError("NetworkMonitor.GetArpTable", ex.Message, ex.StackTrace);
            }
            return entries;
        }

        private static string FormatMacAddress(IntPtr ptr, int length) {
            if (ptr == IntPtr.Zero || length <= 0) return "";
            byte[] bytes = new byte[length];
            Marshal.Copy(ptr, bytes, 0, length);
            return string.Join(":", bytes.Select(b => b.ToString("X2")));
        }

        private static string FormatIPAddress(IntPtr ptr, int length) {
            if (ptr == IntPtr.Zero || length <= 0) return "";
            byte[] bytes = new byte[length];
            Marshal.Copy(ptr, bytes, 0, length);
            if (length == 4) {
                return string.Join(".", bytes.Select(b => b.ToString()));
            } else if (length == 16) {
                var parts = new string[8];
                for (int i = 0; i < 8; i++) {
                    parts[i] = $"{bytes[i * 2]:X2}{bytes[i * 2 + 1]:X2}";
                }
                return string.Join(":", parts);
            }
            return "";
        }

        #endregion

        #region 5. DNS Cache Viewer/Flusher

        /// <summary>
        /// Get DNS cache entries
        /// </summary>
        public static List<DnsCacheEntry> GetDnsCache() {
            var entries = new List<DnsCacheEntry>();
            try {
                var process = new Process {
                    StartInfo = new ProcessStartInfo {
                        FileName = "ipconfig",
                        Arguments = "/displaydns",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    }
                };
                process.Start();
                string output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();

                var lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                DnsCacheEntry current = null;

                foreach (var line in lines) {
                    var trimmed = line.Trim();
                    if (trimmed.Contains("Record Name")) {
                        if (current != null) entries.Add(current);
                        current = new DnsCacheEntry {
                            RecordName = trimmed.Split(':').LastOrDefault()?.Trim() ?? ""
                        };
                    } else if (trimmed.Contains("Record Type")) {
                        if (current != null) current.RecordType = trimmed.Split(':').LastOrDefault()?.Trim() ?? "";
                    } else if (trimmed.Contains("Time To Live")) {
                        if (current != null && int.TryParse(trimmed.Split(':').LastOrDefault()?.Trim(), out int ttl)) {
                            current.TTL = ttl;
                        }
                    } else if (trimmed.Contains("Data Length")) {
                        if (current != null && int.TryParse(trimmed.Split(':').LastOrDefault()?.Trim(), out int len)) {
                            current.DataLength = len;
                        }
                    }
                }
                if (current != null) entries.Add(current);
            } catch (Exception ex) {
                Logger.LogError("NetworkMonitor.GetDnsCache", ex.Message, ex.StackTrace);
            }
            return entries;
        }

        /// <summary>
        /// Flush DNS cache
        /// </summary>
        public static bool FlushDnsCache() {
            try {
                var process = new Process {
                    StartInfo = new ProcessStartInfo {
                        FileName = "ipconfig",
                        Arguments = "/flushdns",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };
                process.Start();
                process.WaitForExit();
                return process.ExitCode == 0;
            } catch (Exception ex) {
                Logger.LogError("NetworkMonitor.FlushDnsCache", ex.Message, ex.StackTrace);
                return false;
            }
        }

        #endregion

        #region 6. Bandwidth Usage per Process

        /// <summary>
        /// Get per-process network usage summary
        /// Note: Full implementation requires ETW/NDIS filter driver
        /// </summary>
        public static List<ProcessBandwidthInfo> GetProcessBandwidth() {
            var results = new List<ProcessBandwidthInfo>();
            try {
                var processes = Process.GetProcesses()
                    .Where(p => !p.HasExited)
                    .OrderByDescending(p => p.WorkingSet64)
                    .Take(50);

                foreach (var proc in processes) {
                    try {
                        results.Add(new ProcessBandwidthInfo {
                            ProcessId = proc.Id,
                            ProcessName = proc.ProcessName,
                            WorkingSetMB = proc.WorkingSet64 / (1024 * 1024),
                            BytesReceived = 0,
                            BytesSent = 0
                        });
                    } catch { }
                }
            } catch (Exception ex) {
                Logger.LogError("NetworkMonitor.GetProcessBandwidth", ex.Message, ex.StackTrace);
            }
            return results;
        }

        #endregion

        #region Data Models

        public class NetworkAdapterInfo {
            public string Id { get; set; }
            public string Name { get; set; }
            public string Description { get; set; }
            public string Type { get; set; }
            public string Status { get; set; }
            public long Speed { get; set; }
            public string MacAddress { get; set; }
            public long BytesReceived { get; set; }
            public long BytesSent { get; set; }
            public long PacketsReceived { get; set; }
            public long PacketsSent { get; set; }
            public bool IsReceiveOnly { get; set; }
            public bool SupportsMulticast { get; set; }
            public List<string> IPv4Addresses { get; set; } = new List<string>();
            public List<string> Gateways { get; set; } = new List<string>();
            public List<string> DnsServers { get; set; } = new List<string>();
        }

        public class ActiveConnection {
            public string LocalEndPoint { get; set; }
            public string RemoteEndPoint { get; set; }
            public string State { get; set; }
            public string Protocol { get; set; }
            public int ProcessId { get; set; }
            public string ProcessName { get; set; }
        }

        public class ListeningPort {
            public int Port { get; set; }
            public string Address { get; set; }
            public string Protocol { get; set; }
            public string State { get; set; }
        }

        public class ArpEntry {
            public int InterfaceIndex { get; set; }
            public string MacAddress { get; set; }
            public string IPAddress { get; set; }
        }

        public class DnsCacheEntry {
            public string RecordName { get; set; }
            public string RecordType { get; set; }
            public int TTL { get; set; }
            public int DataLength { get; set; }
        }

        public class ProcessBandwidthInfo {
            public int ProcessId { get; set; }
            public string ProcessName { get; set; }
            public long WorkingSetMB { get; set; }
            public long BytesReceived { get; set; }
            public long BytesSent { get; set; }
        }

        #endregion
    }
}