using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Optimizer {
    /// <summary>Data/process logic for the Network Toolbox tab (separated from UI). Child processes run without a shell, quoted args, timeouts.</summary>
    internal static class NetworkToolsHelper {
        internal sealed class Hop { internal int Ttl; internal string Address; internal long Ms; internal string Status; }

        internal static List<string> LocalSummary()
        {
            List<string> lines = new List<string>();
            lines.Add("Host name: " + Dns.GetHostName());
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                IPInterfaceProperties props = ni.GetIPProperties();
                List<string> ips = new List<string>();
                foreach (UnicastIPAddressInformation ip in props.UnicastAddresses)
                    if (ip.Address.AddressFamily == AddressFamily.InterNetwork) ips.Add(ip.Address.ToString());
                if (ips.Count == 0) continue;
                lines.Add(string.Empty);
                lines.Add(ni.Name + " (" + ni.Description + ")");
                lines.Add("  IPv4: " + string.Join(", ", ips.ToArray()));
                foreach (GatewayIPAddressInformation gw in props.GatewayAddresses)
                    if (gw.Address.AddressFamily == AddressFamily.InterNetwork) lines.Add("  Gateway: " + gw.Address);
                List<string> dns = new List<string>();
                foreach (IPAddress d in props.DnsAddresses) dns.Add(d.ToString());
                if (dns.Count > 0) lines.Add("  DNS servers: " + string.Join(", ", dns.ToArray()));
                lines.Add("  Link speed: " + (ni.Speed / 1000000) + " Mbps");
                lines.Add("  MAC: " + ni.GetPhysicalAddress());
            }
            if (lines.Count == 1) lines.Add("No active IPv4 network adapter found.");
            return lines;
        }

        internal static List<Hop> Traceroute(string host, int maxHops, CancellationToken token, Action<Hop> onHop)
        {
            List<Hop> hops = new List<Hop>();
            IPAddress target = ResolveFirst(host);
            if (target == null) throw new InvalidOperationException("Could not resolve host: " + host);
            byte[] buffer = Encoding.ASCII.GetBytes("AIOToolsTracerouteProbe");
            using (Ping ping = new Ping())
            {
                for (int ttl = 1; ttl <= maxHops && !token.IsCancellationRequested; ttl++)
                {
                    PingReply reply = null;
                    try { reply = ping.Send(target, 2000, buffer, new PingOptions(ttl, true)); }
                    catch (PingException) { }
                    Hop hop = new Hop { Ttl = ttl };
                    if (reply == null) { hop.Address = "*"; hop.Ms = -1; hop.Status = "No reply"; }
                    else { hop.Address = reply.Address == null ? "*" : reply.Address.ToString(); hop.Ms = reply.RoundtripTime; hop.Status = reply.Status.ToString(); }
                    hops.Add(hop);
                    if (onHop != null) onHop(hop);
                    if (reply != null && reply.Status == IPStatus.Success) break;
                }
            }
            return hops;
        }

        internal static IPAddress ResolveFirst(string host)
        {
            IPAddress ip;
            if (IPAddress.TryParse(host, out ip)) return ip;
            IPHostEntry entry = Dns.GetHostEntry(host);
            foreach (IPAddress a in entry.AddressList)
                if (a.AddressFamily == AddressFamily.InterNetwork) return a;
            return entry.AddressList.Length > 0 ? entry.AddressList[0] : null;
        }

        internal static List<string> DnsLookup(string host, string recordType, CancellationToken token)
        {
            List<string> lines = new List<string>();
            string type = (recordType ?? "A").ToUpperInvariant();
            if (type == "A" || type == "AAAA" || type == "CNAME")
            {
                IPHostEntry entry = Dns.GetHostEntry(host);
                lines.Add("Host: " + entry.HostName);
                foreach (IPAddress a in entry.AddressList)
                {
                    if (type == "A" && a.AddressFamily != AddressFamily.InterNetwork) continue;
                    if (type == "AAAA" && a.AddressFamily != AddressFamily.InterNetworkV6) continue;
                    lines.Add(type + "  " + a);
                }
                if (entry.Aliases.Length > 0) lines.Add("Aliases (CNAME): " + string.Join(", ", entry.Aliases));
                if (lines.Count == 1) lines.Add("No " + type + " records returned.");
                return lines;
            }
            string output = RunTool("nslookup.exe", "-type=" + type + " " + Quote(host), 15000, token);
            foreach (string line in output.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None))
                if (line.Trim().Length > 0) lines.Add(line.TrimEnd());
            return lines;
        }

        internal static string PortCheck(string host, int port, int timeoutMs, CancellationToken token)
        {
            IPAddress target = ResolveFirst(host);
            if (target == null) return "Could not resolve host: " + host;
            using (TcpClient client = new TcpClient())
            {
                IAsyncResult ar = client.BeginConnect(target, port, null, null);
                int waited = 0;
                while (!ar.AsyncWaitHandle.WaitOne(100))
                {
                    waited += 100;
                    if (token.IsCancellationRequested) return "Cancelled.";
                    if (waited >= timeoutMs) return "CLOSED / no answer: " + target + ":" + port + " did not respond within " + timeoutMs + " ms (port closed or firewall dropping).";
                }
                try { client.EndConnect(ar); return "OPEN: " + target + ":" + port + " accepted a TCP connection."; }
                catch (SocketException ex) { return "CLOSED: " + target + ":" + port + " refused/failed (" + ex.SocketErrorCode + ")."; }
            }
        }

        internal static string FlushDns(CancellationToken token) { return RunTool("ipconfig.exe", "/flushdns", 15000, token); }

        internal static string RenewDhcp(CancellationToken token, Action<string> onLine)
        {
            string a = RunTool("ipconfig.exe", "/release", 30000, token);
            if (onLine != null) onLine(a);
            return RunTool("ipconfig.exe", "/renew", 60000, token);
        }

        internal static string ResetWinsock(CancellationToken token) { return RunTool("netsh.exe", "winsock reset", 30000, token); }
        internal static string ResetTcpIp(CancellationToken token) { return RunTool("netsh.exe", "int ip reset", 30000, token); }

        internal static string Quote(string arg)
        {
            if (string.IsNullOrEmpty(arg)) return "\"\"";
            if (arg.IndexOfAny(new[] { ' ', '"', '\\' }) < 0) return arg;
            return "\"" + arg.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }

        static string RunTool(string exe, string args, int timeoutMs, CancellationToken token)
        {
            ProcessStartInfo psi = new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (Process p = Process.Start(psi))
            {
                System.Threading.Tasks.Task<string> outTask = p.StandardOutput.ReadToEndAsync();
                System.Threading.Tasks.Task<string> errTask = p.StandardError.ReadToEndAsync();
                int waited = 0;
                while (!p.WaitForExit(100))
                {
                    waited += 100;
                    if (token.IsCancellationRequested || waited >= timeoutMs)
                    {
                        try { p.Kill(); } catch (InvalidOperationException) { }
                        return (outTask.Result + errTask.Result).Trim() + Environment.NewLine + "(stopped: " + (token.IsCancellationRequested ? "cancelled" : "timeout") + ")";
                    }
                }
                int exitCode;
                try { exitCode = p.ExitCode; } catch { exitCode = -1; }
                string output = (outTask.Result + errTask.Result).Trim();
                return output + Environment.NewLine +
                    (exitCode == 0 ? "(exit code 0 - success)"
                                   : "(exit code " + exitCode + " - FAILED; do not treat output above as success)");
            }
        }
    }
}
