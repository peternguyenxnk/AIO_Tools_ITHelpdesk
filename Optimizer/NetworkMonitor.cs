using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Optimizer {
    /// <summary>
    /// Network Monitoring &amp; Visibility Engine
    /// Provides real-time adapter throughput, PID-mapped TCP/UDP tables, ARP table, DNS cache, and Wi-Fi discovery.
    /// </summary>
    internal static class NetworkMonitor {
        #region Win32 P/Invoke (iphlpapi.dll)

        const int AF_INET = 2;
        const int ERROR_INSUFFICIENT_BUFFER = 122;
        const int TCP_TABLE_OWNER_PID_ALL = 5;
        const int UDP_TABLE_OWNER_PID = 1;

        [DllImport("iphlpapi.dll", SetLastError = true)]
        static extern int GetIpNetTable(IntPtr pIpNetTable, ref int pdwSize, bool bOrder);

        [DllImport("iphlpapi.dll", SetLastError = true)]
        static extern uint GetExtendedTcpTable(IntPtr pTcpTable, ref int dwOutBufLen, bool sort, int ipVersion, int tblClass, uint reserved);

        [DllImport("iphlpapi.dll", SetLastError = true)]
        static extern uint GetExtendedUdpTable(IntPtr pUdpTable, ref int dwOutBufLen, bool sort, int ipVersion, int tblClass, uint reserved);

#pragma warning disable 0649
        // Win32 MIB_IPNETROW (ipmib.h) - 24 bytes on both x86 and x64
        [StructLayout(LayoutKind.Sequential)]
        struct MIB_IPNETROW {
            public int dwIndex;
            public int dwPhysAddrLen;
            public byte mac0;
            public byte mac1;
            public byte mac2;
            public byte mac3;
            public byte mac4;
            public byte mac5;
            public byte mac6;
            public byte mac7;
            public uint dwAddr;
            public int dwType;
        }

        // Win32 MIB_TCPROW_OWNER_PID - 24 bytes on both x86 and x64
        [StructLayout(LayoutKind.Sequential)]
        struct MIB_TCPROW_OWNER_PID {
            public uint dwState;
            public uint dwLocalAddr;
            public byte localPort1;
            public byte localPort2;
            public byte localPort3;
            public byte localPort4;
            public uint dwRemoteAddr;
            public byte remotePort1;
            public byte remotePort2;
            public byte remotePort3;
            public byte remotePort4;
            public int dwOwningPid;
        }

        // Win32 MIB_UDPROW_OWNER_PID - 12 bytes on both x86 and x64
        [StructLayout(LayoutKind.Sequential)]
        struct MIB_UDPROW_OWNER_PID {
            public uint dwLocalAddr;
            public byte localPort1;
            public byte localPort2;
            public byte localPort3;
            public byte localPort4;
            public int dwOwningPid;
        }
#pragma warning restore 0649

        #endregion

        #region 1. Real-time Network Adapter Monitor (with RX/TX Rate Sampling)

        sealed class NicSample {
            public long BytesReceived;
            public long BytesSent;
            public DateTime TimestampUtc;
        }

        static readonly object _sampleLock = new object();
        static readonly Dictionary<string, NicSample> _prevSamples = new Dictionary<string, NicSample>(StringComparer.OrdinalIgnoreCase);

        public static List<NetworkAdapterInfo> GetNetworkAdapters()
        {
            var adapters = new List<NetworkAdapterInfo>();
            try
            {
                DateTime now = DateTime.UtcNow;
                var interfaces = NetworkInterface.GetAllNetworkInterfaces();

                foreach (var iface in interfaces)
                {
                    long rxBytes = 0;
                    long txBytes = 0;
                    long rxPackets = 0;
                    long txPackets = 0;

                    try
                    {
                        var stats = iface.GetIPStatistics();
                        rxBytes = stats.BytesReceived;
                        txBytes = stats.BytesSent;
                        rxPackets = stats.UnicastPacketsReceived;
                        txPackets = stats.UnicastPacketsSent;
                    }
                    catch
                    {
                        try
                        {
                            var v4 = iface.GetIPv4Statistics();
                            rxBytes = v4.BytesReceived;
                            txBytes = v4.BytesSent;
                        }
                        catch { }
                    }

                    double downKBps = 0;
                    double upKBps = 0;

                    lock (_sampleLock)
                    {
                        NicSample prev;
                        if (_prevSamples.TryGetValue(iface.Id, out prev))
                        {
                            double elapsedSec = (now - prev.TimestampUtc).TotalSeconds;
                            if (elapsedSec >= 0.15)
                            {
                                long dRx = Math.Max(0, rxBytes - prev.BytesReceived);
                                long dTx = Math.Max(0, txBytes - prev.BytesSent);
                                downKBps = (dRx / 1024.0) / elapsedSec;
                                upKBps = (dTx / 1024.0) / elapsedSec;
                            }
                        }

                        _prevSamples[iface.Id] = new NicSample
                        {
                            BytesReceived = rxBytes,
                            BytesSent = txBytes,
                            TimestampUtc = now
                        };
                    }

                    byte[] macBytes = iface.GetPhysicalAddress().GetAddressBytes();
                    string formattedMac = macBytes.Length > 0
                        ? string.Join(":", macBytes.Select(b => b.ToString("X2", CultureInfo.InvariantCulture)))
                        : string.Empty;

                    var adapter = new NetworkAdapterInfo
                    {
                        Id = iface.Id,
                        Name = iface.Name,
                        Description = iface.Description,
                        Type = iface.NetworkInterfaceType.ToString(),
                        Status = iface.OperationalStatus.ToString(),
                        Speed = iface.Speed,
                        MacAddress = formattedMac,
                        BytesReceived = rxBytes,
                        BytesSent = txBytes,
                        PacketsReceived = rxPackets,
                        PacketsSent = txPackets,
                        DownloadKBps = downKBps,
                        UploadKBps = upKBps,
                        IsReceiveOnly = iface.IsReceiveOnly,
                        SupportsMulticast = iface.SupportsMulticast
                    };

                    try
                    {
                        var ipProps = iface.GetIPProperties();
                        foreach (var ua in ipProps.UnicastAddresses)
                        {
                            if (ua.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                                adapter.IPv4Addresses.Add(ua.Address.ToString());
                            else if (ua.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
                                adapter.IPv6Addresses.Add(ua.Address.ToString());
                        }
                        foreach (var gateway in ipProps.GatewayAddresses)
                        {
                            if (gateway.Address != null && !gateway.Address.ToString().Equals("0.0.0.0", StringComparison.Ordinal))
                            {
                                adapter.Gateways.Add(gateway.Address.ToString());
                            }
                        }
                        foreach (var dns in ipProps.DnsAddresses)
                        {
                            adapter.DnsServers.Add(dns.ToString());
                        }
                    }
                    catch { }

                    adapters.Add(adapter);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("NetworkMonitor.GetNetworkAdapters", ex.Message, ex.StackTrace);
            }
            return adapters;
        }

        #endregion

        #region 2. Active Connections & Listening Ports (with PID / Process Name via iphlpapi)

        static Dictionary<int, string> SnapshotProcessNames()
        {
            var map = new Dictionary<int, string>();
            map[0] = "Idle";
            map[4] = "System";
            try
            {
                foreach (var p in Process.GetProcesses())
                {
                    try
                    {
                        map[p.Id] = p.ProcessName;
                    }
                    catch { }
                    finally
                    {
                        p.Dispose();
                    }
                }
            }
            catch { }
            return map;
        }

        static string MapTcpState(uint state)
        {
            switch (state)
            {
                case 1: return "Closed";
                case 2: return "Listen";
                case 3: return "SynSent";
                case 4: return "SynReceived";
                case 5: return "Established";
                case 6: return "FinWait1";
                case 7: return "FinWait2";
                case 8: return "CloseWait";
                case 9: return "Closing";
                case 10: return "LastAck";
                case 11: return "TimeWait";
                case 12: return "DeleteTcb";
                default: return state.ToString(CultureInfo.InvariantCulture);
            }
        }

        public static List<ActiveConnection> GetActiveTcpConnections()
        {
            var connections = new List<ActiveConnection>();
            var procMap = SnapshotProcessNames();

            try
            {
                int bufSize = 0;
                GetExtendedTcpTable(IntPtr.Zero, ref bufSize, true, AF_INET, TCP_TABLE_OWNER_PID_ALL, 0);
                if (bufSize <= 0) return connections;

                IntPtr tcpTablePtr = Marshal.AllocHGlobal(bufSize);
                try
                {
                    uint ret = GetExtendedTcpTable(tcpTablePtr, ref bufSize, true, AF_INET, TCP_TABLE_OWNER_PID_ALL, 0);
                    if (ret == 0)
                    {
                        int numEntries = Marshal.ReadInt32(tcpTablePtr);
                        int rowSize = Marshal.SizeOf(typeof(MIB_TCPROW_OWNER_PID));
                        int maxSafe = Math.Max(0, (bufSize - 4) / rowSize);
                        int count = Math.Min(numEntries, maxSafe);
                        IntPtr rowPtr = IntPtr.Add(tcpTablePtr, 4);

                        for (int i = 0; i < count; i++)
                        {
                            MIB_TCPROW_OWNER_PID row = (MIB_TCPROW_OWNER_PID)Marshal.PtrToStructure(rowPtr, typeof(MIB_TCPROW_OWNER_PID));
                            int localPort = (row.localPort1 << 8) | row.localPort2;
                            int remotePort = (row.remotePort1 << 8) | row.remotePort2;
                            string localIp = new IPAddress(row.dwLocalAddr).ToString();
                            string remoteIp = new IPAddress(row.dwRemoteAddr).ToString();

                            string procName;
                            if (!procMap.TryGetValue(row.dwOwningPid, out procName))
                            {
                                procName = "PID " + row.dwOwningPid;
                            }

                            connections.Add(new ActiveConnection
                            {
                                Protocol = "TCP",
                                LocalAddress = localIp,
                                LocalPort = localPort,
                                LocalEndPoint = localIp + ":" + localPort,
                                RemoteAddress = remoteIp,
                                RemotePort = remotePort,
                                RemoteEndPoint = row.dwState == 2 ? "*:*" : (remoteIp + ":" + remotePort),
                                State = MapTcpState(row.dwState),
                                ProcessId = row.dwOwningPid,
                                ProcessName = procName
                            });

                            rowPtr = IntPtr.Add(rowPtr, rowSize);
                        }
                        return connections;
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(tcpTablePtr);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("NetworkMonitor.GetActiveTcpConnections", ex.Message, ex.StackTrace);
            }

            // Fallback to managed API if GetExtendedTcpTable fails
            try
            {
                var tcpConnections = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpConnections();
                foreach (var conn in tcpConnections)
                {
                    connections.Add(new ActiveConnection
                    {
                        Protocol = "TCP",
                        LocalAddress = conn.LocalEndPoint.Address.ToString(),
                        LocalPort = conn.LocalEndPoint.Port,
                        LocalEndPoint = conn.LocalEndPoint.ToString(),
                        RemoteAddress = conn.RemoteEndPoint.Address.ToString(),
                        RemotePort = conn.RemoteEndPoint.Port,
                        RemoteEndPoint = conn.RemoteEndPoint.ToString(),
                        State = conn.State.ToString(),
                        ProcessId = 0,
                        ProcessName = "N/A"
                    });
                }
            }
            catch { }

            return connections;
        }

        public static List<ActiveConnection> GetActiveUdpListeners()
        {
            var connections = new List<ActiveConnection>();
            var procMap = SnapshotProcessNames();

            try
            {
                int bufSize = 0;
                GetExtendedUdpTable(IntPtr.Zero, ref bufSize, true, AF_INET, UDP_TABLE_OWNER_PID, 0);
                if (bufSize <= 0) return connections;

                IntPtr udpTablePtr = Marshal.AllocHGlobal(bufSize);
                try
                {
                    uint ret = GetExtendedUdpTable(udpTablePtr, ref bufSize, true, AF_INET, UDP_TABLE_OWNER_PID, 0);
                    if (ret == 0)
                    {
                        int numEntries = Marshal.ReadInt32(udpTablePtr);
                        int rowSize = Marshal.SizeOf(typeof(MIB_UDPROW_OWNER_PID));
                        int maxSafe = Math.Max(0, (bufSize - 4) / rowSize);
                        int count = Math.Min(numEntries, maxSafe);
                        IntPtr rowPtr = IntPtr.Add(udpTablePtr, 4);

                        for (int i = 0; i < count; i++)
                        {
                            MIB_UDPROW_OWNER_PID row = (MIB_UDPROW_OWNER_PID)Marshal.PtrToStructure(rowPtr, typeof(MIB_UDPROW_OWNER_PID));
                            int localPort = (row.localPort1 << 8) | row.localPort2;
                            string localIp = new IPAddress(row.dwLocalAddr).ToString();

                            string procName;
                            if (!procMap.TryGetValue(row.dwOwningPid, out procName))
                            {
                                procName = "PID " + row.dwOwningPid;
                            }

                            connections.Add(new ActiveConnection
                            {
                                Protocol = "UDP",
                                LocalAddress = localIp,
                                LocalPort = localPort,
                                LocalEndPoint = localIp + ":" + localPort,
                                RemoteAddress = "*",
                                RemotePort = 0,
                                RemoteEndPoint = "*:*",
                                State = "Listen",
                                ProcessId = row.dwOwningPid,
                                ProcessName = procName
                            });

                            rowPtr = IntPtr.Add(rowPtr, rowSize);
                        }
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(udpTablePtr);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("NetworkMonitor.GetActiveUdpListeners", ex.Message, ex.StackTrace);
            }

            return connections;
        }

        public static List<ListeningPort> GetListeningPorts()
        {
            var ports = new List<ListeningPort>();
            try
            {
                foreach (var tcp in GetActiveTcpConnections())
                {
                    if (string.Equals(tcp.State, "Listen", StringComparison.OrdinalIgnoreCase))
                    {
                        ports.Add(new ListeningPort
                        {
                            Port = tcp.LocalPort,
                            Address = tcp.LocalAddress,
                            Protocol = "TCP",
                            State = "Listen",
                            ProcessId = tcp.ProcessId,
                            ProcessName = tcp.ProcessName
                        });
                    }
                }

                foreach (var udp in GetActiveUdpListeners())
                {
                    ports.Add(new ListeningPort
                    {
                        Port = udp.LocalPort,
                        Address = udp.LocalAddress,
                        Protocol = "UDP",
                        State = "Listen",
                        ProcessId = udp.ProcessId,
                        ProcessName = udp.ProcessName
                    });
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("NetworkMonitor.GetListeningPorts", ex.Message, ex.StackTrace);
            }
            return ports.OrderBy(p => p.Port).ThenBy(p => p.Protocol).ToList();
        }

        #endregion

        #region 3. ARP Table Monitor (Safe Win32 MIB_IPNETTABLE Marshaling)

        public static List<ArpEntry> GetArpTable()
        {
            var entries = new List<ArpEntry>();
            try
            {
                int size = 0;
                int result = GetIpNetTable(IntPtr.Zero, ref size, true);
                if (result != ERROR_INSUFFICIENT_BUFFER && result != 0) return entries;
                if (size <= 4) return entries;

                IntPtr buffer = Marshal.AllocHGlobal(size);
                try
                {
                    result = GetIpNetTable(buffer, ref size, true);
                    if (result == 0)
                    {
                        int numEntries = Marshal.ReadInt32(buffer);
                        int entrySize = Marshal.SizeOf(typeof(MIB_IPNETROW));
                        int maxSafe = Math.Max(0, (size - 4) / entrySize);
                        int count = Math.Min(numEntries, maxSafe);
                        IntPtr current = IntPtr.Add(buffer, 4);

                        for (int i = 0; i < count; i++)
                        {
                            MIB_IPNETROW row = (MIB_IPNETROW)Marshal.PtrToStructure(current, typeof(MIB_IPNETROW));
                            current = IntPtr.Add(current, entrySize);

                            // Skip invalid ARP entries (dwType == 2)
                            if (row.dwType == 2) continue;

                            byte[] rawMac = new byte[] { row.mac0, row.mac1, row.mac2, row.mac3, row.mac4, row.mac5, row.mac6, row.mac7 };
                            int macLen = Math.Max(0, Math.Min(row.dwPhysAddrLen, 8));
                            string macStr = macLen > 0
                                ? string.Join(":", rawMac.Take(macLen).Select(b => b.ToString("X2", CultureInfo.InvariantCulture)))
                                : "00:00:00:00:00:00";

                            string ipStr = new IPAddress((long)row.dwAddr).ToString();
                            string typeStr = row.dwType == 4 ? "Static" : (row.dwType == 3 ? "Dynamic" : "Other");

                            entries.Add(new ArpEntry
                            {
                                InterfaceIndex = row.dwIndex,
                                IPAddress = ipStr,
                                MacAddress = macStr,
                                EntryType = typeStr,
                                Vendor = NetworkScanner.GetMacVendor(macStr)
                            });
                        }
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("NetworkMonitor.GetArpTable", ex.Message, ex.StackTrace);
            }
            return entries;
        }

        #endregion

        #region 4. DNS Cache Viewer & Flusher

        public static List<DnsCacheEntry> GetDnsCache()
        {
            var entries = new List<DnsCacheEntry>();
            try
            {
                using (var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "ipconfig",
                        Arguments = "/displaydns",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    }
                })
                {
                    process.Start();
                    string output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit(5000);

                    var lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    DnsCacheEntry current = null;

                    foreach (var line in lines)
                    {
                        string trimmed = line.Trim();
                        int colon = trimmed.IndexOf(':');
                        if (colon > 0)
                        {
                            string key = trimmed.Substring(0, colon).Trim();
                            string val = trimmed.Substring(colon + 1).Trim();

                            if (key.IndexOf("Record Name", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                if (current != null && !string.IsNullOrEmpty(current.RecordName)) entries.Add(current);
                                current = new DnsCacheEntry { RecordName = val };
                            }
                            else if (current != null)
                            {
                                if (key.IndexOf("Record Type", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    current.RecordType = MapDnsRecordType(val);
                                }
                                else if (key.IndexOf("Time To Live", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    int ttl;
                                    if (int.TryParse(val, out ttl)) current.TTL = ttl;
                                }
                                else if (key.IndexOf("Data Length", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    int len;
                                    if (int.TryParse(val, out len)) current.DataLength = len;
                                }
                                else if (string.IsNullOrEmpty(current.DataValue) &&
                                         (key.IndexOf("Record", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                          key.IndexOf("Host", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                          key.IndexOf("CNAME", StringComparison.OrdinalIgnoreCase) >= 0))
                                {
                                    current.DataValue = val;
                                }
                            }
                        }
                    }

                    if (current != null && !string.IsNullOrEmpty(current.RecordName))
                    {
                        entries.Add(current);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("NetworkMonitor.GetDnsCache", ex.Message, ex.StackTrace);
            }
            return entries;
        }

        static string MapDnsRecordType(string raw)
        {
            switch (raw)
            {
                case "1": return "A (IPv4)";
                case "5": return "CNAME";
                case "12": return "PTR";
                case "15": return "MX";
                case "16": return "TXT";
                case "28": return "AAAA (IPv6)";
                case "33": return "SRV";
                case "65": return "HTTPS";
                default: return raw;
            }
        }

        public static bool FlushDnsCache()
        {
            try
            {
                using (var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "ipconfig",
                        Arguments = "/flushdns",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                })
                {
                    process.Start();
                    process.WaitForExit(5000);
                    return process.ExitCode == 0;
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("NetworkMonitor.FlushDnsCache", ex.Message, ex.StackTrace);
                return false;
            }
        }

        #endregion

        #region 5. Per-Process Network Socket Footprint

        public static List<ProcessNetworkActivity> GetProcessNetworkActivity()
        {
            var list = new List<ProcessNetworkActivity>();
            try
            {
                var tcp = GetActiveTcpConnections();
                var udp = GetActiveUdpListeners();

                var byPid = new Dictionary<int, ProcessNetworkActivity>();

                foreach (var c in tcp)
                {
                    ProcessNetworkActivity item;
                    if (!byPid.TryGetValue(c.ProcessId, out item))
                    {
                        item = new ProcessNetworkActivity
                        {
                            ProcessId = c.ProcessId,
                            ProcessName = c.ProcessName
                        };
                        byPid[c.ProcessId] = item;
                    }

                    if (string.Equals(c.State, "Established", StringComparison.OrdinalIgnoreCase))
                        item.EstablishedTcpCount++;
                    else if (string.Equals(c.State, "Listen", StringComparison.OrdinalIgnoreCase))
                        item.ListeningTcpCount++;
                    else
                        item.OtherTcpCount++;
                }

                foreach (var u in udp)
                {
                    ProcessNetworkActivity item;
                    if (!byPid.TryGetValue(u.ProcessId, out item))
                    {
                        item = new ProcessNetworkActivity
                        {
                            ProcessId = u.ProcessId,
                            ProcessName = u.ProcessName
                        };
                        byPid[u.ProcessId] = item;
                    }
                    item.UdpEndpointCount++;
                }

                foreach (var p in Process.GetProcesses())
                {
                    try
                    {
                        ProcessNetworkActivity item;
                        if (byPid.TryGetValue(p.Id, out item))
                        {
                            item.WorkingSetMB = p.WorkingSet64 / (1024 * 1024);
                        }
                    }
                    catch { }
                    finally
                    {
                        p.Dispose();
                    }
                }

                list = byPid.Values
                    .OrderByDescending(x => x.EstablishedTcpCount)
                    .ThenByDescending(x => x.TotalSockets)
                    .ToList();
            }
            catch (Exception ex)
            {
                Logger.LogError("NetworkMonitor.GetProcessNetworkActivity", ex.Message, ex.StackTrace);
            }
            return list;
        }

        #endregion

        #region 6. Wireless (Wi-Fi) Network Analyzer

        static readonly Regex _ssidHeaderRegex = new Regex(@"^SSID\s+\d+\s*:\s*(.*)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex _bssidRegex = new Regex(@"([0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2}", RegexOptions.Compiled);
        static readonly Regex _signalRegex = new Regex(@"(\d+)\s*%", RegexOptions.Compiled);
        static readonly Regex _radioRegex = new Regex(@"802\.11[a-zA-Z0-9/]+", RegexOptions.Compiled);

        public static List<WirelessNetworkInfo> GetWirelessNetworks(out string statusMessage)
        {
            var networks = new List<WirelessNetworkInfo>();
            statusMessage = "Ready";

            try
            {
                using (var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "netsh",
                        Arguments = "wlan show networks mode=bssid",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    }
                })
                {
                    process.Start();
                    string output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit(5000);

                    if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(output))
                    {
                        statusMessage = "Wireless AutoConfig (wlansvc) not running or no Wi-Fi adapter present.";
                        return networks;
                    }

                    var lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    WirelessNetworkInfo current = null;
                    string lastBssid = string.Empty;

                    foreach (var rawLine in lines)
                    {
                        string line = rawLine.Trim();
                        Match ssidMatch = _ssidHeaderRegex.Match(line);
                        if (ssidMatch.Success)
                        {
                            if (current != null) networks.Add(current);
                            string ssid = ssidMatch.Groups[1].Value.Trim();
                            current = new WirelessNetworkInfo
                            {
                                Ssid = string.IsNullOrEmpty(ssid) ? "(Hidden Network)" : ssid,
                                Security = "Unknown",
                                RadioType = "-",
                                Channel = "-"
                            };
                            lastBssid = string.Empty;
                            continue;
                        }

                        if (current == null) continue;

                        Match bssidMatch = _bssidRegex.Match(line);
                        if (bssidMatch.Success)
                        {
                            lastBssid = bssidMatch.Value.ToUpperInvariant();
                            if (string.IsNullOrEmpty(current.PrimaryBssid))
                            {
                                current.PrimaryBssid = lastBssid;
                            }
                            current.BssidCount++;
                            continue;
                        }

                        Match sigMatch = _signalRegex.Match(line);
                        if (sigMatch.Success)
                        {
                            int sig;
                            if (int.TryParse(sigMatch.Groups[1].Value, out sig) && sig > current.SignalPercent)
                            {
                                current.SignalPercent = sig;
                                if (!string.IsNullOrEmpty(lastBssid)) current.PrimaryBssid = lastBssid;
                            }
                            continue;
                        }

                        Match radioMatch = _radioRegex.Match(line);
                        if (radioMatch.Success)
                        {
                            current.RadioType = radioMatch.Value;
                            continue;
                        }

                        int colon = line.IndexOf(':');
                        if (colon > 0)
                        {
                            string key = line.Substring(0, colon).Trim();
                            string val = line.Substring(colon + 1).Trim();

                            if (key.IndexOf("Auth", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                val.IndexOf("WPA", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                val.IndexOf("Open", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                val.IndexOf("WEP", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                if (current.Security == "Unknown" && !string.IsNullOrEmpty(val))
                                    current.Security = val;
                            }
                            else if (key.IndexOf("Channel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                     key.IndexOf("Kênh", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                int ch;
                                if (int.TryParse(val, out ch))
                                    current.Channel = ch.ToString(CultureInfo.InvariantCulture);
                            }
                        }
                    }

                    if (current != null) networks.Add(current);

                    statusMessage = networks.Count > 0
                        ? string.Format(CultureInfo.InvariantCulture, "Detected {0} Wi-Fi network(s).", networks.Count)
                        : "No Wi-Fi networks found (adapter disconnected or Wi-Fi disabled).";
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("NetworkMonitor.GetWirelessNetworks", ex.Message, ex.StackTrace);
                statusMessage = "Wi-Fi scan error: " + ex.Message;
            }

            return networks.OrderByDescending(n => n.SignalPercent).ToList();
        }

        #endregion

        #region Data Models

        public sealed class NetworkAdapterInfo {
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
            public double DownloadKBps { get; set; }
            public double UploadKBps { get; set; }
            public bool IsReceiveOnly { get; set; }
            public bool SupportsMulticast { get; set; }
            public List<string> IPv4Addresses { get; set; } = new List<string>();
            public List<string> IPv6Addresses { get; set; } = new List<string>();
            public List<string> Gateways { get; set; } = new List<string>();
            public List<string> DnsServers { get; set; } = new List<string>();
        }

        public sealed class ActiveConnection {
            public string LocalAddress { get; set; }
            public int LocalPort { get; set; }
            public string LocalEndPoint { get; set; }
            public string RemoteAddress { get; set; }
            public int RemotePort { get; set; }
            public string RemoteEndPoint { get; set; }
            public string State { get; set; }
            public string Protocol { get; set; }
            public int ProcessId { get; set; }
            public string ProcessName { get; set; }
        }

        public sealed class ListeningPort {
            public int Port { get; set; }
            public string Address { get; set; }
            public string Protocol { get; set; }
            public string State { get; set; }
            public int ProcessId { get; set; }
            public string ProcessName { get; set; }
        }

        public sealed class ArpEntry {
            public int InterfaceIndex { get; set; }
            public string IPAddress { get; set; }
            public string MacAddress { get; set; }
            public string EntryType { get; set; }
            public string Vendor { get; set; }
        }

        public sealed class DnsCacheEntry {
            public string RecordName { get; set; }
            public string RecordType { get; set; }
            public int TTL { get; set; }
            public int DataLength { get; set; }
            public string DataValue { get; set; }
        }

        public sealed class ProcessNetworkActivity {
            public int ProcessId { get; set; }
            public string ProcessName { get; set; }
            public int EstablishedTcpCount { get; set; }
            public int ListeningTcpCount { get; set; }
            public int OtherTcpCount { get; set; }
            public int UdpEndpointCount { get; set; }
            public int TotalSockets { get { return EstablishedTcpCount + ListeningTcpCount + OtherTcpCount + UdpEndpointCount; } }
            public long WorkingSetMB { get; set; }
        }

        public sealed class WirelessNetworkInfo {
            public string Ssid { get; set; }
            public string PrimaryBssid { get; set; }
            public int BssidCount { get; set; }
            public int SignalPercent { get; set; }
            public string RadioType { get; set; }
            public string Channel { get; set; }
            public string Security { get; set; }
        }

        #endregion
    }
}
