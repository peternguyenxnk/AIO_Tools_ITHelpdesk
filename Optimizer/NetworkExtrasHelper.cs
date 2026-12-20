using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Optimizer {
    /// <summary>
    /// Batch E (items 14-16) network extras logic, separated from UI:
    /// public IP lookup, internet speed test, Wake-on-LAN, LAN scan history.
    ///
    /// Endpoint verification (Evidence Rule R18, checked 2026-12-19):
    /// - Public IP primary: ipify official site (https://www.ipify.org/)
    ///   documents GET https://api.ipify.org returning the caller's public IP
    ///   as plain text (and ?format=json returning {"ip": "..."}). It returns
    ///   the IP only - no ISP/organization field is documented, so this app
    ///   never claims an ISP from it.
    /// - Public IP fallback: Cloudflare official docs use
    ///   https://cloudflare.com/cdn-cgi/trace and show a key=value response
    ///   with ip=, colo= and loc= fields (developers.cloudflare.com
    ///   Privacy Proxy "Get started" + Fundamentals "/cdn-cgi/ endpoint").
    ///   No ISP field is documented there either.
    /// - Speed test: Cloudflare's measurement endpoints
    ///   (speed.cloudflare.com/__down and /__up) are documented in the
    ///   Network Quality docs as requiring an Authorization: Bearer token
    ///   on every request (private beta, authorized clients only;
    ///   developers.cloudflare.com/network-quality/reference/
    ///   measurement-endpoints). They are therefore NOT hard-coded here as
    ///   a no-key endpoint. The speed test runs only against a test-file
    ///   URL the user enters (download timing + ICMP latency), plus an
    ///   optional user-entered upload URL that accepts an HTTP POST.
    ///   No built-in speed endpoint, no invented numbers.
    /// - Wake-on-LAN magic packet: 6 bytes of 0xFF followed by the target
    ///   48-bit MAC address repeated 16 times (102 bytes total), typically
    ///   sent as a UDP broadcast to port 9 (discard) or 7 (echo). No RFC
    ///   defines WoL; this is the widely implemented AMD Magic Packet
    ///   format. Sending a packet never proves the target woke up.
    /// </summary>
    internal static class NetworkExtrasHelper {
        // ----------------------------------------------------------------
        // 14. Public IP (opt-in only; the UI calls this from a button click,
        // never automatically when a tab opens)
        // ----------------------------------------------------------------
        internal sealed class PublicIpResult {
            internal string IpAddress;
            internal string Source;
            internal DateTime CheckedUtc;
            internal string Colo; // Cloudflare data-center code, trace fallback only
            internal string Loc;  // Country code, trace fallback only
        }

        const string IpifyUrl = "https://api.ipify.org";
        const string CloudflareTraceUrl = "https://cloudflare.com/cdn-cgi/trace";
        const int PublicIpTimeoutSeconds = 10;
        const int PublicIpMaxResponseBytes = 4096;

        internal static PublicIpResult GetPublicIp(CancellationToken token)
        {
            string ipifyError;
            try
            {
                string body = HttpsGetTextCapped(IpifyUrl, PublicIpMaxResponseBytes, PublicIpTimeoutSeconds, token);
                string ip = ParsePlainIp(body);
                return new PublicIpResult
                {
                    IpAddress = ip,
                    Source = "ipify (api.ipify.org)",
                    CheckedUtc = DateTime.UtcNow
                };
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { ipifyError = DescribeError(ex); }

            token.ThrowIfCancellationRequested();
            try
            {
                string body = HttpsGetTextCapped(CloudflareTraceUrl, PublicIpMaxResponseBytes, PublicIpTimeoutSeconds, token);
                return ParseCloudflareTrace(body);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    "Public IP lookup failed. ipify: " + ipifyError +
                    " | Cloudflare trace fallback: " + DescribeError(ex) +
                    ". Check the internet connection, proxy/VPN and firewall, then try again.");
            }
        }

        // Strict: the whole trimmed body must be exactly one IP address.
        static string ParsePlainIp(string body)
        {
            string text = (body ?? string.Empty).Trim();
            IPAddress parsed;
            if (text.Length == 0 || text.Length > 45 || !IPAddress.TryParse(text, out parsed))
                throw new InvalidOperationException("unexpected response (not a single IP address)");
            return parsed.ToString();
        }

        // Strict key=value parsing; only ip/colo/loc are read, each validated.
        static PublicIpResult ParseCloudflareTrace(string body)
        {
            string ip = null;
            string colo = null;
            string loc = null;
            foreach (string rawLine in (body ?? string.Empty).Split('\n'))
            {
                string line = rawLine.Trim();
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim();
                string value = line.Substring(eq + 1).Trim();
                if (key == "ip") ip = value;
                else if (key == "colo" && IsUpperLetters(value, 3)) colo = value;
                else if (key == "loc" && IsUpperLetters(value, 2)) loc = value;
            }
            IPAddress parsed;
            if (ip == null || ip.Length > 45 || !IPAddress.TryParse(ip, out parsed))
                throw new InvalidOperationException("unexpected trace response (no valid ip= field)");
            return new PublicIpResult
            {
                IpAddress = parsed.ToString(),
                Source = "Cloudflare trace (cloudflare.com/cdn-cgi/trace)",
                CheckedUtc = DateTime.UtcNow,
                Colo = colo,
                Loc = loc
            };
        }

        static bool IsUpperLetters(string value, int length)
        {
            if (value == null || value.Length != length) return false;
            foreach (char c in value)
                if (c < 'A' || c > 'Z') return false;
            return true;
        }

        static string DescribeError(Exception ex)
        {
            // Type + short message only; never echo a response body.
            string message = ex.Message ?? string.Empty;
            if (message.Length > 160) message = message.Substring(0, 160) + "...";
            return ex.GetType().Name + ": " + message;
        }

        static HttpClient CreateHttpClient(int timeoutSeconds)
        {
            // TLS 1.2 minimum for external HTTPS (older defaults may offer less).
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            HttpClientHandler handler = new HttpClientHandler
            {
                AllowAutoRedirect = false,
                AutomaticDecompression = DecompressionMethods.None
            };
            HttpClient client = new HttpClient(handler);
            client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("AIO-Tools-ITHelpdesk");
            client.DefaultRequestHeaders.Accept.ParseAdd("text/plain");
            return client;
        }

        static string HttpsGetTextCapped(string url, int maxBytes, int timeoutSeconds, CancellationToken token)
        {
            using (HttpClient client = CreateHttpClient(timeoutSeconds))
            using (HttpResponseMessage response = client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token)
                       .ConfigureAwait(false).GetAwaiter().GetResult())
            {
                if (response.StatusCode != HttpStatusCode.OK)
                    throw new InvalidOperationException("HTTP " + (int)response.StatusCode + " " + response.ReasonPhrase);
                using (Stream stream = response.Content.ReadAsStreamAsync().ConfigureAwait(false).GetAwaiter().GetResult())
                using (MemoryStream memory = new MemoryStream())
                {
                    byte[] buffer = new byte[1024];
                    int read;
                    while ((read = stream.ReadAsync(buffer, 0, buffer.Length, token)
                               .ConfigureAwait(false).GetAwaiter().GetResult()) > 0)
                    {
                        if (memory.Length + read > maxBytes)
                            throw new InvalidOperationException("response larger than the " + maxBytes + "-byte safety cap");
                        memory.Write(buffer, 0, read);
                    }
                    return Encoding.ASCII.GetString(memory.ToArray());
                }
            }
        }

        // ----------------------------------------------------------------
        // 15. Internet speed test (user-configurable URL; see header note
        // on why no Cloudflare endpoint is hard-coded)
        // ----------------------------------------------------------------
        internal sealed class SpeedTestResult {
            internal string DownloadHost;
            internal int LatencySamples;
            internal int LatencyFailures;
            internal double? LatencyAverageMs;
            internal double? LatencyMinMs;
            internal double? LatencyMaxMs;
            internal long DownloadBytes;
            internal double DownloadSeconds;
            internal double DownloadMbps;
            internal bool DownloadCapped;
            internal string DownloadContentType;
            internal bool UploadAttempted;
            internal long UploadBytes;
            internal double UploadSeconds;
            internal double? UploadMbps;
            internal List<string> Notes = new List<string>();
        }

        internal const long MaxDownloadBytes = 25L * 1024 * 1024;
        internal const long MaxUploadBytes = 10L * 1024 * 1024;
        const int SpeedTimeoutSeconds = 35;

        internal static Uri ValidateTestUrl(string text, string label)
        {
            string value = (text ?? string.Empty).Trim();
            Uri uri;
            if (value.Length == 0 || !Uri.TryCreate(value, UriKind.Absolute, out uri))
                throw new InvalidOperationException(label + " is not a valid absolute URL (example: https://your-server.example/testfile.bin).");
            if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
                throw new InvalidOperationException(label + " must start with https:// (preferred) or http:// (LAN test server only).");
            if (!string.IsNullOrEmpty(uri.UserInfo))
                throw new InvalidOperationException(label + " must not contain a username/password. Use a plain test-file URL without credentials.");
            if (string.IsNullOrEmpty(uri.Host))
                throw new InvalidOperationException(label + " has no host name.");
            return uri;
        }

        /// <summary>
        /// Latency (ICMP ping to the download host) + download timing +
        /// optional upload timing. Progress reports (phase, bytes so far).
        /// Caps: download/upload byte caps, overall timeout, cancellation.
        /// </summary>
        internal static SpeedTestResult RunSpeedTest(Uri downloadUri, Uri uploadUri,
            long downloadCapBytes, long uploadBytes, CancellationToken token,
            Action<string, long> onProgress)
        {
            if (downloadCapBytes <= 0 || downloadCapBytes > MaxDownloadBytes)
                throw new InvalidOperationException("Download size must be between 1 byte and " + (MaxDownloadBytes / (1024 * 1024)) + " MB.");
            if (uploadUri != null && (uploadBytes <= 0 || uploadBytes > MaxUploadBytes))
                throw new InvalidOperationException("Upload size must be between 1 byte and " + (MaxUploadBytes / (1024 * 1024)) + " MB.");

            SpeedTestResult result = new SpeedTestResult { DownloadHost = downloadUri.Host };
            MeasureLatency(downloadUri.Host, result, token, onProgress);
            MeasureDownload(downloadUri, downloadCapBytes, result, token, onProgress);
            if (uploadUri != null)
                MeasureUpload(uploadUri, uploadBytes, result, token, onProgress);
            else
                result.Notes.Add("Upload not measured: no verified no-key upload endpoint is built in. Enter your own upload URL (a server that accepts an HTTP POST) to measure upload.");
            return result;
        }

        static void MeasureLatency(string host, SpeedTestResult result, CancellationToken token,
            Action<string, long> onProgress)
        {
            if (onProgress != null) onProgress("Latency (ping " + host + ")", 0);
            List<long> samples = new List<long>();
            int failures = 0;
            using (Ping ping = new Ping())
            {
                for (int i = 0; i < 4; i++)
                {
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        PingReply reply = ping.Send(host, 2000);
                        if (reply != null && reply.Status == IPStatus.Success)
                            samples.Add(reply.RoundtripTime);
                        else
                            failures++;
                    }
                    catch (PingException) { failures++; }
                    catch (SocketException) { failures++; }
                    catch (ArgumentException) { failures++; }
                }
            }
            result.LatencySamples = samples.Count;
            result.LatencyFailures = failures;
            if (samples.Count > 0)
            {
                long min = long.MaxValue;
                long max = long.MinValue;
                long sum = 0;
                foreach (long sample in samples)
                {
                    if (sample < min) min = sample;
                    if (sample > max) max = sample;
                    sum += sample;
                }
                result.LatencyMinMs = min;
                result.LatencyMaxMs = max;
                result.LatencyAverageMs = (double)sum / samples.Count;
            }
            else
            {
                result.Notes.Add("Latency not available: the host did not answer ICMP ping (many servers/firewalls block ping). That does not prove the connection is down.");
            }
        }

        static void MeasureDownload(Uri uri, long capBytes, SpeedTestResult result,
            CancellationToken token, Action<string, long> onProgress)
        {
            using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(SpeedTimeoutSeconds));
                using (HttpClient client = CreateHttpClient(SpeedTimeoutSeconds))
                {
                    Stopwatch watch = Stopwatch.StartNew();
                    HttpResponseMessage response;
                    try
                    {
                        response = client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                            .ConfigureAwait(false).GetAwaiter().GetResult();
                    }
                    catch (OperationCanceledException)
                    {
                        if (token.IsCancellationRequested) throw;
                        throw new InvalidOperationException("Download timed out after " + SpeedTimeoutSeconds + " seconds.");
                    }
                    using (response)
                    {
                        if (response.StatusCode != HttpStatusCode.OK)
                            throw new InvalidOperationException("Download URL returned HTTP " + (int)response.StatusCode +
                                " " + response.ReasonPhrase + ". Check the test-file URL.");
                        MediaTypeHeaderValue contentType = response.Content.Headers.ContentType;
                        result.DownloadContentType = contentType == null ? "(not stated)" : contentType.MediaType;
                        long total = 0;
                        bool capped = false;
                        using (Stream stream = response.Content.ReadAsStreamAsync().ConfigureAwait(false).GetAwaiter().GetResult())
                        {
                            byte[] buffer = new byte[65536];
                            while (true)
                            {
                                int read;
                                try
                                {
                                    read = stream.ReadAsync(buffer, 0, buffer.Length, timeout.Token)
                                        .ConfigureAwait(false).GetAwaiter().GetResult();
                                }
                                catch (OperationCanceledException)
                                {
                                    if (token.IsCancellationRequested) throw;
                                    throw new InvalidOperationException("Download timed out after " + SpeedTimeoutSeconds + " seconds.");
                                }
                                if (read <= 0) break;
                                total += read;
                                if (onProgress != null) onProgress("Downloading", total);
                                if (total >= capBytes) { capped = true; break; }
                            }
                        }
                        watch.Stop();
                        result.DownloadBytes = total;
                        result.DownloadCapped = capped;
                        result.DownloadSeconds = watch.Elapsed.TotalSeconds;
                        result.DownloadMbps = Mbps(total, result.DownloadSeconds);
                        if (total == 0)
                            throw new InvalidOperationException("Download URL returned an empty body, so no speed can be measured. Use a real test file.");
                        if (total < 1024 * 1024)
                            result.Notes.Add("Download file was under 1 MB, so the result is rough. Use a larger test file (10 MB or more) for a steadier number.");
                        if (result.DownloadSeconds < 0.5)
                            result.Notes.Add("Download finished in under 0.5 s, so connection setup dominates. A larger test file gives a steadier number.");
                        if (capped)
                            result.Notes.Add("Download stopped at the selected size cap; the file on the server may be larger.");
                    }
                }
            }
        }

        sealed class ProgressUploadContent : HttpContent {
            readonly byte[] _data;
            readonly CancellationToken _token;
            readonly Action<string, long> _onProgress;

            internal ProgressUploadContent(byte[] data, CancellationToken token, Action<string, long> onProgress)
            {
                _data = data;
                _token = token;
                _onProgress = onProgress;
                Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            }

            protected override async Task SerializeToStreamAsync(Stream stream, TransportContext context)
            {
                int offset = 0;
                while (offset < _data.Length)
                {
                    _token.ThrowIfCancellationRequested();
                    int chunk = Math.Min(65536, _data.Length - offset);
                    await stream.WriteAsync(_data, offset, chunk, _token).ConfigureAwait(false);
                    offset += chunk;
                    if (_onProgress != null) _onProgress("Uploading", offset);
                }
            }

            protected override bool TryComputeLength(out long length)
            {
                length = _data.Length;
                return true;
            }
        }

        static void MeasureUpload(Uri uri, long uploadBytes, SpeedTestResult result,
            CancellationToken token, Action<string, long> onProgress)
        {
            result.UploadAttempted = true;
            // Random (incompressible) payload so a compressing proxy cannot
            // make the upload look faster than it is.
            byte[] payload = new byte[(int)uploadBytes];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
                rng.GetBytes(payload);

            using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(SpeedTimeoutSeconds));
                using (HttpClient client = CreateHttpClient(SpeedTimeoutSeconds))
                using (ProgressUploadContent content = new ProgressUploadContent(payload, timeout.Token, onProgress))
                {
                    Stopwatch watch = Stopwatch.StartNew();
                    HttpResponseMessage response;
                    try
                    {
                        response = client.PostAsync(uri, content, timeout.Token)
                            .ConfigureAwait(false).GetAwaiter().GetResult();
                    }
                    catch (OperationCanceledException)
                    {
                        if (token.IsCancellationRequested) throw;
                        throw new InvalidOperationException("Upload timed out after " + SpeedTimeoutSeconds + " seconds.");
                    }
                    using (response)
                    {
                        watch.Stop();
                        if (!response.IsSuccessStatusCode)
                            throw new InvalidOperationException("Upload URL returned HTTP " + (int)response.StatusCode +
                                " " + response.ReasonPhrase + ". The server must accept an HTTP POST of random data.");
                        result.UploadBytes = uploadBytes;
                        result.UploadSeconds = watch.Elapsed.TotalSeconds;
                        result.UploadMbps = Mbps(uploadBytes, result.UploadSeconds);
                    }
                }
            }
        }

        internal static double Mbps(long bytes, double seconds)
        {
            if (bytes <= 0 || seconds <= 0) return 0;
            return bytes * 8.0 / seconds / 1000000.0;
        }

        // Rough plain-language guide only - not a standard or a promise.
        internal static string DescribeDownload(double mbps)
        {
            if (mbps < 5) return "very slow: basic web/email; video will struggle";
            if (mbps < 25) return "enough for HD video on one device and everyday browsing";
            if (mbps < 100) return "comfortable for 4K video, calls and several devices";
            if (mbps < 300) return "fast: large downloads and many devices at once";
            return "very fast: large downloads finish quickly";
        }

        internal static string DescribeLatency(double ms)
        {
            if (ms < 30) return "excellent (games/calls feel responsive)";
            if (ms < 80) return "good for calls and most games";
            if (ms < 150) return "noticeable delay in calls/games";
            return "high delay; calls/games will feel laggy";
        }

        // ----------------------------------------------------------------
        // 16a. Wake-on-LAN (magic packet + saved devices)
        // ----------------------------------------------------------------
        internal sealed class WakeDevice {
            [JsonProperty("name")]
            public string Name { get; set; } = string.Empty;

            [JsonProperty("macAddress")]
            public string MacAddress { get; set; } = string.Empty;

            [JsonProperty("broadcastAddress")]
            public string BroadcastAddress { get; set; } = "255.255.255.255";

            [JsonProperty("port")]
            public int Port { get; set; } = 9;

            [JsonProperty("lastSentUtc")]
            public DateTime? LastSentUtc { get; set; }
        }

        const int MaxWakeDevices = 100;
        static readonly object WakeGate = new object();

        internal static string WakeDevicesPath
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "wol-devices.json"); }
        }

        sealed class WakeStoreFile {
            [JsonProperty("version")]
            public int Version { get; set; } = 1;

            [JsonProperty("devices")]
            public List<WakeDevice> Devices { get; set; } = new List<WakeDevice>();
        }

        /// <summary>
        /// Accepts AA:BB:CC:DD:EE:FF, AA-BB-CC-DD-EE-FF, AABB.CCDD.EEFF or
        /// AABBCCDDEEFF and returns the normalized colon form.
        /// </summary>
        internal static string NormalizeMac(string text)
        {
            string value = (text ?? string.Empty).Trim();
            string hex = value.Replace(":", string.Empty).Replace("-", string.Empty)
                              .Replace(".", string.Empty).Replace(" ", string.Empty);
            if (hex.Length != 12)
                throw new InvalidOperationException("MAC address must be 12 hex digits, for example AA:BB:CC:DD:EE:FF.");
            byte[] bytes = ParseMacBytes(hex);
            bool allZero = true;
            bool allFf = true;
            foreach (byte b in bytes)
            {
                if (b != 0) allZero = false;
                if (b != 0xFF) allFf = false;
            }
            if (allZero || allFf)
                throw new InvalidOperationException("That MAC address is not a real device address (all zeros / broadcast).");
            if ((bytes[0] & 1) != 0)
                throw new InvalidOperationException("That MAC address is a multicast address; Wake-on-LAN needs the device's own (unicast) MAC address.");
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < bytes.Length; i++)
            {
                if (i > 0) sb.Append(':');
                sb.Append(bytes[i].ToString("X2", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        static byte[] ParseMacBytes(string hex)
        {
            byte[] bytes = new byte[6];
            for (int i = 0; i < 6; i++)
            {
                int value;
                if (!int.TryParse(hex.Substring(i * 2, 2), NumberStyles.HexNumber,
                        CultureInfo.InvariantCulture, out value))
                    throw new InvalidOperationException("MAC address contains non-hex characters. Use digits 0-9 and letters A-F.");
                bytes[i] = (byte)value;
            }
            return bytes;
        }

        internal static byte[] BuildMagicPacket(string normalizedMac)
        {
            string hex = normalizedMac.Replace(":", string.Empty);
            byte[] mac = ParseMacBytes(hex);
            byte[] packet = new byte[102];
            for (int i = 0; i < 6; i++) packet[i] = 0xFF;
            for (int repeat = 0; repeat < 16; repeat++)
                Array.Copy(mac, 0, packet, 6 + repeat * 6, 6);
            return packet;
        }

        internal static string DefaultBroadcastAddress()
        {
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    IPInterfaceProperties props = ni.GetIPProperties();
                    bool hasGateway = false;
                    foreach (GatewayIPAddressInformation gw in props.GatewayAddresses)
                        if (gw.Address.AddressFamily == AddressFamily.InterNetwork) hasGateway = true;
                    if (!hasGateway) continue;
                    foreach (UnicastIPAddressInformation ip in props.UnicastAddresses)
                    {
                        if (ip.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        if (ip.IPv4Mask == null) continue;
                        byte[] address = ip.Address.GetAddressBytes();
                        byte[] mask = ip.IPv4Mask.GetAddressBytes();
                        byte[] broadcast = new byte[4];
                        for (int i = 0; i < 4; i++)
                            broadcast[i] = (byte)(address[i] | (~mask[i] & 0xFF));
                        return new IPAddress(broadcast).ToString();
                    }
                }
            }
            catch (NetworkInformationException) { }
            catch (SocketException) { }
            return "255.255.255.255";
        }

        internal static string SendWakePacket(string macText, string broadcastText, int port)
        {
            string mac = NormalizeMac(macText);
            IPAddress broadcast;
            if (!IPAddress.TryParse((broadcastText ?? string.Empty).Trim(), out broadcast) ||
                broadcast.AddressFamily != AddressFamily.InterNetwork)
                throw new InvalidOperationException("Broadcast address must be an IPv4 address, for example 192.168.1.255 or 255.255.255.255.");
            if (port < 1 || port > 65535)
                throw new InvalidOperationException("Port must be between 1 and 65535 (Wake-on-LAN normally uses UDP 9).");
            byte[] packet = BuildMagicPacket(mac);
            using (UdpClient udp = new UdpClient())
            {
                udp.EnableBroadcast = true;
                // Sent 3 times: UDP has no delivery guarantee and a sleeping
                // NIC may miss a single packet. Still not proof of wake-up.
                for (int i = 0; i < 3; i++)
                {
                    udp.Send(packet, packet.Length, new IPEndPoint(broadcast, port));
                    if (i < 2) Thread.Sleep(100);
                }
            }
            return "Magic packet (102 bytes) sent 3 times by UDP broadcast to " + broadcast + ":" + port +
                   " for " + mac + ". This does not prove the device woke up - give it up to a minute, then check/ping it. " +
                   "Wake-on-LAN must be enabled in the target's BIOS/UEFI and network adapter settings, and the target normally needs a wired connection.";
        }

        internal static List<WakeDevice> LoadWakeDevices()
        {
            lock (WakeGate)
            {
                return ReadWakeStoreLocked().Devices;
            }
        }

        internal static List<WakeDevice> SaveWakeDevice(WakeDevice device)
        {
            if (device == null) throw new InvalidOperationException("No device to save.");
            device.Name = (device.Name ?? string.Empty).Trim();
            if (device.Name.Length == 0) device.Name = device.MacAddress;
            if (device.Name.Length > 80) device.Name = device.Name.Substring(0, 80);
            device.MacAddress = NormalizeMac(device.MacAddress);
            IPAddress broadcast;
            if (!IPAddress.TryParse((device.BroadcastAddress ?? string.Empty).Trim(), out broadcast) ||
                broadcast.AddressFamily != AddressFamily.InterNetwork)
                throw new InvalidOperationException("Broadcast address must be an IPv4 address, for example 192.168.1.255.");
            device.BroadcastAddress = broadcast.ToString();
            if (device.Port < 1 || device.Port > 65535)
                throw new InvalidOperationException("Port must be between 1 and 65535 (normally 9).");
            lock (WakeGate)
            {
                WakeStoreFile store = ReadWakeStoreLocked();
                WakeDevice existing = null;
                foreach (WakeDevice d in store.Devices)
                    if (string.Equals(d.MacAddress, device.MacAddress, StringComparison.OrdinalIgnoreCase))
                        existing = d;
                if (existing != null)
                {
                    existing.Name = device.Name;
                    existing.BroadcastAddress = device.BroadcastAddress;
                    existing.Port = device.Port;
                }
                else
                {
                    if (store.Devices.Count >= MaxWakeDevices)
                        throw new InvalidOperationException("Saved-device list is full (" + MaxWakeDevices + "). Remove one first.");
                    store.Devices.Add(device);
                }
                WriteJsonAtomicLocked(WakeDevicesPath, store);
                return store.Devices;
            }
        }

        internal static List<WakeDevice> RemoveWakeDevice(string macText)
        {
            string mac = NormalizeMac(macText);
            lock (WakeGate)
            {
                WakeStoreFile store = ReadWakeStoreLocked();
                store.Devices.RemoveAll(d => string.Equals(d.MacAddress, mac, StringComparison.OrdinalIgnoreCase));
                WriteJsonAtomicLocked(WakeDevicesPath, store);
                return store.Devices;
            }
        }

        internal static void MarkWakeSent(string macText)
        {
            try
            {
                string mac = NormalizeMac(macText);
                lock (WakeGate)
                {
                    WakeStoreFile store = ReadWakeStoreLocked();
                    bool changed = false;
                    foreach (WakeDevice d in store.Devices)
                    {
                        if (string.Equals(d.MacAddress, mac, StringComparison.OrdinalIgnoreCase))
                        {
                            d.LastSentUtc = DateTime.UtcNow;
                            changed = true;
                        }
                    }
                    if (changed) WriteJsonAtomicLocked(WakeDevicesPath, store);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("NetworkExtrasHelper.MarkWakeSent", "Last-sent time could not be saved.", ex.GetType().Name);
            }
        }

        static WakeStoreFile ReadWakeStoreLocked()
        {
            try
            {
                if (!File.Exists(WakeDevicesPath)) return new WakeStoreFile();
                string json = File.ReadAllText(WakeDevicesPath, Encoding.UTF8);
                WakeStoreFile store = JsonConvert.DeserializeObject<WakeStoreFile>(json);
                if (store == null) return new WakeStoreFile();
                if (store.Devices == null) store.Devices = new List<WakeDevice>();
                // Drop malformed entries instead of showing broken rows.
                store.Devices.RemoveAll(d => d == null || string.IsNullOrWhiteSpace(d.MacAddress));
                return store;
            }
            catch (Exception ex)
            {
                Logger.LogError("NetworkExtrasHelper.ReadWakeStore",
                    "Saved Wake-on-LAN devices could not be read; starting from an empty list.", ex.GetType().Name);
                return new WakeStoreFile();
            }
        }

        // ----------------------------------------------------------------
        // 16b. LAN scanner history (persisted scan results + CSV export)
        // ----------------------------------------------------------------
        internal sealed class ScanHistoryDevice {
            [JsonProperty("ipAddress")]
            public string IpAddress { get; set; } = string.Empty;

            [JsonProperty("macAddress")]
            public string MacAddress { get; set; } = string.Empty;

            [JsonProperty("hostname")]
            public string Hostname { get; set; } = string.Empty;

            [JsonProperty("vendor")]
            public string Vendor { get; set; } = string.Empty;

            [JsonProperty("responseTimeMs")]
            public int ResponseTimeMs { get; set; }
        }

        internal sealed class ScanHistoryEntry {
            [JsonProperty("id")]
            public string Id { get; set; } = string.Empty;

            [JsonProperty("scannedUtc")]
            public DateTime ScannedUtc { get; set; }

            [JsonProperty("subnetPrefix")]
            public string SubnetPrefix { get; set; } = string.Empty;

            [JsonProperty("devices")]
            public List<ScanHistoryDevice> Devices { get; set; } = new List<ScanHistoryDevice>();
        }

        const int MaxScanHistoryEntries = 30;
        static readonly object HistoryGate = new object();

        internal static string ScanHistoryPath
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "scan-history.json"); }
        }

        sealed class HistoryStoreFile {
            [JsonProperty("version")]
            public int Version { get; set; } = 1;

            [JsonProperty("scans")]
            public List<ScanHistoryEntry> Scans { get; set; } = new List<ScanHistoryEntry>();
        }

        /// <summary>
        /// Records one completed LAN scan. Called from the Network Monitor
        /// scan completion path; failures are logged and reported by the
        /// return value, never thrown into the scanner UI.
        /// </summary>
        internal static bool RecordScan(string subnetPrefix, List<NetworkScanner.NetworkDevice> devices)
        {
            try
            {
                ScanHistoryEntry entry = new ScanHistoryEntry
                {
                    Id = Guid.NewGuid().ToString("N"),
                    ScannedUtc = DateTime.UtcNow,
                    SubnetPrefix = (subnetPrefix ?? string.Empty).Trim()
                };
                if (devices != null)
                {
                    foreach (NetworkScanner.NetworkDevice d in devices)
                    {
                        if (d == null) continue;
                        entry.Devices.Add(new ScanHistoryDevice
                        {
                            IpAddress = d.IPAddress ?? string.Empty,
                            MacAddress = d.MacAddress ?? string.Empty,
                            Hostname = d.Hostname ?? string.Empty,
                            Vendor = d.Manufacturer ?? string.Empty,
                            ResponseTimeMs = d.ResponseTimeMs
                        });
                    }
                }
                lock (HistoryGate)
                {
                    HistoryStoreFile store = ReadHistoryStoreLocked();
                    store.Scans.Add(entry);
                    store.Scans.Sort((a, b) => a.ScannedUtc.CompareTo(b.ScannedUtc));
                    while (store.Scans.Count > MaxScanHistoryEntries)
                        store.Scans.RemoveAt(0);
                    WriteJsonAtomicLocked(ScanHistoryPath, store);
                }
                return true;
            }
            catch (Exception ex)
            {
                Logger.LogError("NetworkExtrasHelper.RecordScan", "Scan history could not be saved.", ex.GetType().Name);
                return false;
            }
        }

        internal static List<ScanHistoryEntry> LoadScanHistory()
        {
            lock (HistoryGate)
            {
                List<ScanHistoryEntry> scans = ReadHistoryStoreLocked().Scans;
                scans.Sort((a, b) => b.ScannedUtc.CompareTo(a.ScannedUtc));
                return scans;
            }
        }

        internal static void ClearScanHistory()
        {
            lock (HistoryGate)
            {
                WriteJsonAtomicLocked(ScanHistoryPath, new HistoryStoreFile());
            }
        }

        internal static string BuildScanHistoryCsv(List<ScanHistoryEntry> scans)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("scanned_utc,scanned_local,subnet_prefix,ip_address,mac_address,hostname,vendor,response_time_ms");
            if (scans != null)
            {
                foreach (ScanHistoryEntry scan in scans)
                {
                    if (scan == null || scan.Devices == null) continue;
                    string utc = scan.ScannedUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
                    string local = scan.ScannedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                    if (scan.Devices.Count == 0)
                    {
                        sb.AppendLine(string.Join(",", new[]
                        {
                            CsvEscape(utc), CsvEscape(local), CsvEscape(scan.SubnetPrefix),
                            string.Empty, string.Empty, string.Empty, string.Empty, string.Empty
                        }));
                        continue;
                    }
                    foreach (ScanHistoryDevice d in scan.Devices)
                    {
                        sb.AppendLine(string.Join(",", new[]
                        {
                            CsvEscape(utc), CsvEscape(local), CsvEscape(scan.SubnetPrefix),
                            CsvEscape(d.IpAddress), CsvEscape(d.MacAddress), CsvEscape(d.Hostname),
                            CsvEscape(d.Vendor), d.ResponseTimeMs.ToString(CultureInfo.InvariantCulture)
                        }));
                    }
                }
            }
            return sb.ToString();
        }

        static string CsvEscape(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            string v = value.Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ");
            return v.IndexOfAny(new[] { ',', '"', ';' }) >= 0 ? "\"" + v + "\"" : v;
        }

        static HistoryStoreFile ReadHistoryStoreLocked()
        {
            try
            {
                if (!File.Exists(ScanHistoryPath)) return new HistoryStoreFile();
                string json = File.ReadAllText(ScanHistoryPath, Encoding.UTF8);
                HistoryStoreFile store = JsonConvert.DeserializeObject<HistoryStoreFile>(json);
                if (store == null) return new HistoryStoreFile();
                if (store.Scans == null) store.Scans = new List<ScanHistoryEntry>();
                store.Scans.RemoveAll(s => s == null);
                foreach (ScanHistoryEntry scan in store.Scans)
                    if (scan.Devices == null) scan.Devices = new List<ScanHistoryDevice>();
                return store;
            }
            catch (Exception ex)
            {
                Logger.LogError("NetworkExtrasHelper.ReadHistoryStore",
                    "Scan history could not be read; starting from an empty history.", ex.GetType().Name);
                return new HistoryStoreFile();
            }
        }

        // Same atomic-write pattern as DeliveryLogStore (temp file + replace).
        // Caller holds the relevant gate lock. Non-secret data only.
        static void WriteJsonAtomicLocked(string path, object store)
        {
            Directory.CreateDirectory(SecretProtectionHelper.AppDataFolder);
            string json = JsonConvert.SerializeObject(store, Formatting.Indented);
            string tempFile = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(json);
                using (FileStream fs = new FileStream(tempFile, FileMode.CreateNew, FileAccess.Write,
                           FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }
                if (File.Exists(path)) File.Replace(tempFile, path, null);
                else File.Move(tempFile, path);
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }
    }
}
