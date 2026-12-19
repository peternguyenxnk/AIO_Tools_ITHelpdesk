using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Optimizer {
    internal static class PingerHelper {
        internal static string[] DNSOptions =
        {
            "Automatic",
            "Cloudflare",
            "OpenDNS",
            "Quad9",
            "Google",
            "AlternateDNS",
            "Adguard",
            "CleanBrowsing",
            "CleanBrowsing (adult filter)"
        };

        internal static string[] GoogleDNSv4 = { "8.8.8.8", "8.8.4.4" };
        internal static string[] GoogleDNSv6 = { "2001:4860:4860::8888", "2001:4860:4860::8844" };

        internal static string[] OpenDNSv4 = { "208.67.222.222", "208.67.220.220" };
        internal static string[] OpenDNSv6 = { "2620:0:ccc::2", "2620:0:ccd::2" };

        internal static string[] CloudflareDNSv4 = { "1.1.1.1", "1.0.0.1" };
        internal static string[] CloudflareDNSv6 = { "2606:4700:4700::1111", "2606:4700:4700::1001" };

        internal static string[] Quad9DNSv4 = { "9.9.9.9", "149.112.112.112" };
        internal static string[] Quad9DNSv6 = { "2620:fe::fe", string.Empty };

        internal static string[] CleanBrowsingDNSv4 = { "185.228.168.168", "185.228.168.169" };
        internal static string[] CleanBrowsingDNSv6 = { "2a0d:2a00:1::", "2a0d:2a00:2::" };

        internal static string[] CleanBrowsingAdultDNSv4 = { "185.228.168.10", "185.228.168.11" };
        internal static string[] CleanBrowsingAdultDNSv6 = { "2a0d:2a00:1::1", "2a0d:2a00:2::1" };

        internal static string[] AlternateDNSv4 = { "76.76.19.19", "76.223.122.150" };
        internal static string[] AlternateDNSv6 = { "2602:fcbc::ad", "2602:fcbc:2::ad" };

        internal static string[] AdguardDNSv4 = { "94.140.14.14", "94.140.15.15" };
        internal static string[] AdguardDNSv6 = { "2a10:50c0::ad1:ff", "2a10:50c0::ad2:ff" };

        internal static Ping pinger = new Ping();

        internal static bool ShowHiddenAdapters = false;
        internal static NetworkInterface[] NetworkAdapters = GetActiveNetworkAdapters();

        static IPAddress addressToPing;

        internal static NetworkInterface[] GetActiveNetworkAdapters()
        {
            try
            {
                if (ShowHiddenAdapters) NetworkAdapters = NetworkInterface.GetAllNetworkInterfaces();

                if (!ShowHiddenAdapters) NetworkAdapters = NetworkInterface.GetAllNetworkInterfaces().Where(
                    a => a.OperationalStatus == OperationalStatus.Up &&
                    (a.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 || a.NetworkInterfaceType == NetworkInterfaceType.Ethernet) &&
                    a.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily.ToString() == "InterNetwork")).ToArray();
            }
            catch (Exception ex)
            {
                Logger.LogError("PingerHelper.GetActiveNetworkAdapters", ex.Message, ex.StackTrace);
                return null;
            }

            return NetworkAdapters;
        }

        internal static IEnumerable<string> GetDNSFromNetworkAdapter(NetworkInterface nic)
        {
            try
            {
                return nic.GetIPProperties().DnsAddresses.Select(z => z.ToString());
            }
            catch (Exception ex)
            {
                Logger.LogError("PingerHelper.GetDNSFromNetworkAdapter", ex.Message, ex.StackTrace);
                return null;
            }
        }

        // DNS changer: validate every address, quote the adapter name,
        // and run netsh.exe directly (no cmd shell), so adapter names /
        // custom DNS text can never inject shell commands. Returns an
        // error string (empty = all netsh calls exited 0).
        internal static string ValidateDns(string[] v4, string[] v6)
        {
            foreach (string s in v4 ?? new string[0])
            {
                if (string.IsNullOrWhiteSpace(s)) continue;
                IPAddress ip;
                if (!IPAddress.TryParse(s.Trim(), out ip) ||
                    ip.AddressFamily != AddressFamily.InterNetwork)
                    return "Invalid IPv4 DNS address: " + s;
            }
            foreach (string s in v6 ?? new string[0])
            {
                if (string.IsNullOrWhiteSpace(s)) continue;
                IPAddress ip;
                if (!IPAddress.TryParse(s.Trim(), out ip) ||
                    ip.AddressFamily != AddressFamily.InterNetworkV6)
                    return "Invalid IPv6 DNS address: " + s;
            }
            return string.Empty;
        }

        static string RunNetsh(string args)
        {
            try
            {
                System.Diagnostics.ProcessStartInfo psi =
                    new System.Diagnostics.ProcessStartInfo("netsh.exe", args)
                    {
                        UseShellExecute = false, CreateNoWindow = true,
                        RedirectStandardOutput = true, RedirectStandardError = true
                    };
                using (System.Diagnostics.Process p = System.Diagnostics.Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                    if (!p.WaitForExit(20000)) { try { p.Kill(); } catch { } return "netsh timed out: " + args; }
                    return p.ExitCode == 0 ? string.Empty
                        : "netsh failed (exit " + p.ExitCode + "): " + output.Trim();
                }
            }
            catch (Exception ex) { return "netsh could not run: " + ex.Message; }
        }

        static string QuoteName(string nic)
        {
            return "\"" + (nic ?? string.Empty).Replace("\"", string.Empty) + "\"";
        }

        internal static string SetDNS(string nic, string[] dnsv4, string[] dnsv6)
        {
            string invalid = ValidateDns(dnsv4, dnsv6);
            if (!string.IsNullOrEmpty(invalid)) return invalid;
            string name = QuoteName(nic);
            List<string> errors = new List<string>();
            string[] v4 = (dnsv4 ?? new string[0]).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToArray();
            string[] v6 = (dnsv6 ?? new string[0]).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToArray();
            if (v4.Length > 0)
            {
                string e = RunNetsh("interface ipv4 set dnsservers name=" + name + " static " + v4[0] + " primary");
                if (!string.IsNullOrEmpty(e)) errors.Add(e);
                if (v4.Length > 1)
                {
                    e = RunNetsh("interface ipv4 add dnsservers name=" + name + " " + v4[1] + " index=2");
                    if (!string.IsNullOrEmpty(e)) errors.Add(e);
                }
            }
            if (v6.Length > 0)
            {
                string e = RunNetsh("interface ipv6 set dnsservers name=" + name + " static " + v6[0] + " primary");
                if (!string.IsNullOrEmpty(e)) errors.Add(e);
                if (v6.Length > 1)
                {
                    e = RunNetsh("interface ipv6 add dnsservers name=" + name + " " + v6[1] + " index=2");
                    if (!string.IsNullOrEmpty(e)) errors.Add(e);
                }
            }
            return string.Join("\n", errors.ToArray());
        }

        internal static string ResetDefaultDNS(string nic)
        {
            string name = QuoteName(nic);
            string a = RunNetsh("interface ipv4 set dnsservers name=" + name + " dhcp");
            string b = RunNetsh("interface ipv6 set dnsservers name=" + name + " dhcp");
            return string.Join("\n", new[] { a, b }.Where(x => !string.IsNullOrEmpty(x)).ToArray());
        }

        internal static string ResetDefaultDNSForAllNICs()
        {
            List<string> errors = new List<string>();
            foreach (string nic in NetworkAdapters.Select(x => x.Name))
            {
                string e = ResetDefaultDNS(nic);
                if (!string.IsNullOrEmpty(e)) errors.Add(nic + ": " + e);
            }
            return string.Join("\n", errors.ToArray());
        }

        internal static string SetDNSForAllNICs(string[] dnsv4, string[] dnsv6)
        {
            List<string> errors = new List<string>();
            foreach (string nic in NetworkAdapters.Select(x => x.Name))
            {
                string e = SetDNS(nic, dnsv4, dnsv6);
                if (!string.IsNullOrEmpty(e)) errors.Add(nic + ": " + e);
            }
            return string.Join("\n", errors.ToArray());
        }

        internal static PingReply PingHost(string nameOrAddress)
        {
            PingReply reply;
            try
            {
                addressToPing = Dns.GetHostAddresses(nameOrAddress).First(address => address.AddressFamily == AddressFamily.InterNetwork);

                reply = pinger.Send(addressToPing);
                return reply;
            }
            catch
            {
                return null;
            }
        }

        // It uses the InternalDNS setting for this
        internal static bool IsInternetAvailable()
        {
            const int timeout = 1000;
            string host = OptionsHelper.CurrentOptions.InternalDNS ?? Constants.INTERNAL_DNS;

            var ping = new Ping();
            var buffer = new byte[32];
            var pingOptions = new PingOptions();

            try
            {
                var reply = ping.Send(host, timeout, buffer, pingOptions);
                return (reply != null && reply.Status == IPStatus.Success);
            }
            catch (Exception)
            {
                return false;
            }
        }

        internal static void FlushDNSCache()
        {
            Utilities.RunCommand("ipconfig /flushdns");
        }

        //internal static string PortScan(string IP, int port)
        //{
        //    IPAddress ipAddress = IPAddress.Parse(IP);
        //    IPEndPoint endPoint = new IPEndPoint(ipAddress, port);
        //    Socket sock = null;

        //    try
        //    {
        //        sock = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        //        IAsyncResult result = sock.BeginConnect(endPoint, null, null);
        //        bool success = result.AsyncWaitHandle.WaitOne(100, true);
        //        if (sock.Connected)
        //        {
        //            sock.EndConnect(result);
        //            return $"{port} - [✓]";
        //        }
        //        else
        //        {
        //            return $"{port} - [×]";
        //        }


        //    }
        //    catch
        //    {
        //        return $"{port} - [×]";
        //    }
        //    finally
        //    {
        //        if (sock != null) sock.Close();
        //    }
        //}
    }
}
