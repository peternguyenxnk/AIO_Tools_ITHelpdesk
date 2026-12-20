using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>Network Toolbox tools panel (UI only; logic in NetworkToolsHelper + NetworkExtrasHelper), shown on the Tools page of Network &gt; Toolbox. Classified: Overview / Traceroute / DNS Lookup / Port Checker / Quick Fix / Public IP / Speed Test / Wake-on-LAN / Scan History.</summary>
    internal sealed class NetworkToolsPanel : UserControl {
        internal event Action<string> NavigateRequested;
        readonly ToolTip _tips = new ToolTip { InitialDelay = 400, ReshowDelay = 100, AutoPopDelay = 20000 };
        CancellationTokenSource _cts;
        TextBox _traceHost, _dnsHost, _portHost, _portNum;
        ComboBox _dnsType;
        TextBox _overviewLog, _traceLog, _dnsLog, _portLog, _fixLog;
        TextBox _publicIpLog, _speedLog, _wolLog;
        TextBox _speedDownloadUrl, _speedUploadUrl;
        ComboBox _speedSize;
        ProgressBar _speedProgress;
        TextBox _wolName, _wolMac, _wolBroadcast, _wolPort;
        PanelUi.BufferedListView _wolList, _historyList, _historyDevices;
        Label _historyStatus;
        List<NetworkExtrasHelper.ScanHistoryEntry> _historyScans = new List<NetworkExtrasHelper.ScanHistoryEntry>();
        bool _initialDataLoaded;

        internal NetworkToolsPanel()
        {
            Dock = DockStyle.Fill;
            TableLayoutPanel root = PanelUi.Rows(74, 0);
            root.Controls.Add(PanelUi.Header(I18n.T("NETWORK / TOOLBOX"), I18n.T("Network Toolbox"), I18n.T("Beginner-friendly network checks: your connection, route, DNS names, open ports and quick fixes. Hover any button for a plain-language explanation.")), 0, 0);
            root.Controls.Add(PanelUi.Tabs(Page("1 \u00b7 Overview", BuildOverview()), Page("2 \u00b7 Traceroute", BuildTrace()), Page("3 \u00b7 DNS Lookup", BuildDns()), Page("4 \u00b7 Port Checker", BuildPort()), Page("5 \u00b7 Quick Fix", BuildFix()), Page("6 \u00b7 Public IP", BuildPublicIp()), Page("7 \u00b7 Speed Test", BuildSpeed()), Page("8 \u00b7 Wake-on-LAN", BuildWol()), Page("9 \u00b7 Scan History", BuildHistory())), 0, 1);
            Controls.Add(root);
            PanelUi.ApplyTheme(this, ThemeManager.Current);
            // Startup must never block here (build 166 hang at
            // InitNetworkToolsUi): saved-data file reads and the
            // adapter overview load lazily, async, on first show.
            // Public IP is NEVER fetched automatically.
            VisibleChanged += (sender, e) => { if (Visible) LoadInitialDataOnce(); };
            AppLog.Trace("NetworkToolsPanel ctor ok (data deferred)");
        }

        void LoadInitialDataOnce()
        {
            if (_initialDataLoaded || IsDisposed) return;
            _initialDataLoaded = true;
            AppLog.Trace("NetworkToolsPanel initial data start");
            // Each section isolated + async with UI marshal; a slow
            // store (shared/redirected profile) cannot freeze the UI.
            Task.Run(() =>
            {
                List<NetworkExtrasHelper.WakeDevice> devices = null;
                List<NetworkExtrasHelper.ScanHistoryEntry> scans = null;
                string wolError = null, historyError = null;
                try { devices = NetworkExtrasHelper.LoadWakeDevices(); }
                catch (Exception ex) { wolError = ex.Message; }
                try { scans = NetworkExtrasHelper.LoadScanHistory(); }
                catch (Exception ex) { historyError = ex.Message; }
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    if (wolError != null) PanelUi.AppendLog(_wolLog, "Saved devices could not be loaded: " + wolError);
                    else ApplyWolDevices(devices);
                    if (historyError != null) _historyStatus.Text = "History could not be loaded: " + historyError;
                    else ApplyHistory(scans);
                    AppLog.Trace("NetworkToolsPanel initial data ok");
                });
            });
            RefreshOverview();
        }

        void ApplyWolDevices(List<NetworkExtrasHelper.WakeDevice> devices)
        {
            _wolList.BeginUpdate();
            try
            {
                _wolList.Items.Clear();
                foreach (NetworkExtrasHelper.WakeDevice device in devices)
                {
                    ListViewItem item = new ListViewItem(device.Name ?? string.Empty);
                    item.SubItems.Add(device.MacAddress ?? string.Empty);
                    item.SubItems.Add(device.BroadcastAddress ?? string.Empty);
                    item.SubItems.Add(device.Port.ToString(CultureInfo.InvariantCulture));
                    item.SubItems.Add(device.LastSentUtc.HasValue
                        ? device.LastSentUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                        : "never");
                    _wolList.Items.Add(item);
                }
            }
            finally { _wolList.EndUpdate(); }
        }

        void ApplyHistory(List<NetworkExtrasHelper.ScanHistoryEntry> scans)
        {
            _historyScans = scans ?? new List<NetworkExtrasHelper.ScanHistoryEntry>();
            _historyList.BeginUpdate();
            try
            {
                _historyList.Items.Clear();
                foreach (NetworkExtrasHelper.ScanHistoryEntry scan in _historyScans)
                {
                    ListViewItem item = new ListViewItem(
                        scan.ScannedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
                    item.SubItems.Add(scan.SubnetPrefix ?? string.Empty);
                    item.SubItems.Add(scan.Devices == null ? "0" : scan.Devices.Count.ToString(CultureInfo.InvariantCulture));
                    _historyList.Items.Add(item);
                }
            }
            finally { _historyList.EndUpdate(); }
            _historyDevices.Items.Clear();
            _historyStatus.Text = _historyScans.Count == 0
                ? "No saved scans yet. Run Network Monitor > Scan; finished scans appear here."
                : _historyScans.Count + " saved scan(s). Select one to see its devices.";
            if (_historyList.Items.Count > 0)
                _historyList.Items[0].Selected = true;
        }

        static TabPage Page(string title, Control content)
        {
            TabPage page = new TabPage(title) { Padding = new Padding(Draw.SI(10)) };
            content.Dock = DockStyle.Fill;
            page.Controls.Add(content);
            return page;
        }

        TextBox Input(string text, int width)
        {
            return new TextBox { Text = text, Width = Draw.SI(width), Font = Typography.Get(11f, Typography.Weight.Regular), Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4)) };
        }

        // Detailed bilingual hover catalog (EN text kept as fallback)
        void Tip(Control c, string text) { FeatureDescriptions.AttachTip(c, text); }

        FluentButton CancelButton()
        {
            return PanelUi.Button(I18n.T("Cancel"), 90, ButtonKind.Standard, () => { CancellationTokenSource cts = _cts; if (cts != null) cts.Cancel(); });
        }

        FluentButton LinkButton(string text, string target)
        {
            FluentButton b = PanelUi.Button(text, 130, ButtonKind.Standard, () => { Action<string> h = NavigateRequested; if (h != null) h(target); });
            Tip(b, "Opens Network > Monitor (" + text + ") instead of duplicating it here.");
            return b;
        }

        Control BuildOverview()
        {
            TableLayoutPanel root = PanelUi.Rows(40, 0, 40);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton refresh = PanelUi.Button(I18n.T("Refresh my connection"), 190, ButtonKind.Primary, RefreshOverview);
            Tip(refresh, "What it does: Shows this PC's network adapters, IP address, gateway (router) and DNS servers.\n\nUse it when: You need your IP for support, or to check whether the PC got a valid address from the router.");
            bar.Controls.Add(refresh);
            bar.Controls.Add(PanelUi.Label(I18n.T("More detail lives in Network > Monitor:"), 10f, Typography.Weight.Regular, true));
            bar.Controls.Add(LinkButton("LAN Scanner", "lan"));
            bar.Controls.Add(LinkButton("Wi-Fi Analyzer", "wifi"));
            bar.Controls.Add(LinkButton("Connections", "connections"));
            root.Controls.Add(bar, 0, 0);
            _overviewLog = PanelUi.LogBox(string.Empty);
            root.Controls.Add(_overviewLog, 0, 1);
            root.Controls.Add(PanelUi.Label(I18n.T("Tip: 169.254.x.x means the router did not give this PC an address. Try Quick Fix, then Renew IP address."), 10f, Typography.Weight.Regular, true), 0, 2);
            return root;
        }

        Control BuildTrace()
        {
            TableLayoutPanel root = PanelUi.Rows(40, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            _traceHost = Input("1.1.1.1", 260);
            FluentButton btn = PanelUi.Button(I18n.T("Trace route"), 130, ButtonKind.Primary, RunTrace);
            Tip(btn, "What it does: Shows every router (hop) your traffic passes through to reach the target, with delay per hop.\n\nUse it when: Ping is slow/failing and you want to see where it stops. Stars (*) mean that hop did not reply; that alone is not always a fault.");
            bar.Controls.Add(PanelUi.Label(I18n.T("Target:"), 10.5f, Typography.Weight.Semibold, false));
            bar.Controls.Add(_traceHost);
            bar.Controls.Add(btn);
            bar.Controls.Add(CancelButton());
            root.Controls.Add(bar, 0, 0);
            _traceLog = PanelUi.LogBox(I18n.T("Enter a host/IP and select Trace route."));
            root.Controls.Add(_traceLog, 0, 1);
            return root;
        }

        Control BuildDns()
        {
            TableLayoutPanel root = PanelUi.Rows(40, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            _dnsHost = Input("example.com", 260);
            _dnsType = PanelUi.Combo(new[] { "A", "AAAA", "CNAME", "MX", "TXT", "NS" }, 0, 100);
            FluentButton btn = PanelUi.Button(I18n.T("Look up"), 120, ButtonKind.Primary, RunDns);
            Tip(btn, "What it does: Asks DNS what a name points to. A = IPv4, AAAA = IPv6, CNAME = alias, MX = mail servers, TXT = text records (verification/SPF), NS = name servers.\n\nUse it when: A website/mail does not work and you want to check whether the name resolves at all.");
            bar.Controls.Add(PanelUi.Label(I18n.T("Name:"), 10.5f, Typography.Weight.Semibold, false));
            bar.Controls.Add(_dnsHost);
            bar.Controls.Add(_dnsType);
            bar.Controls.Add(btn);
            bar.Controls.Add(CancelButton());
            root.Controls.Add(bar, 0, 0);
            _dnsLog = PanelUi.LogBox(I18n.T("Enter a domain and select Look up."));
            root.Controls.Add(_dnsLog, 0, 1);
            return root;
        }

        Control BuildPort()
        {
            TableLayoutPanel root = PanelUi.Rows(40, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            _portHost = Input("example.com", 240);
            _portNum = Input("443", 80);
            FluentButton btn = PanelUi.Button(I18n.T("Check port"), 130, ButtonKind.Primary, RunPort);
            Tip(btn, "What it does: Tries a TCP connection to host:port (443 = HTTPS, 3389 = Remote Desktop, 445 = file sharing, 22 = SSH).\n\nOPEN means something accepted. CLOSED/no answer means the service is off or a firewall blocks it.");
            bar.Controls.Add(PanelUi.Label(I18n.T("Host:"), 10.5f, Typography.Weight.Semibold, false));
            bar.Controls.Add(_portHost);
            bar.Controls.Add(PanelUi.Label(I18n.T("Port:"), 10.5f, Typography.Weight.Semibold, false));
            bar.Controls.Add(_portNum);
            bar.Controls.Add(btn);
            bar.Controls.Add(CancelButton());
            root.Controls.Add(bar, 0, 0);
            _portLog = PanelUi.LogBox(I18n.T("Common ports: 80 HTTP, 443 HTTPS, 3389 Remote Desktop, 445 SMB file sharing, 22 SSH."));
            root.Controls.Add(_portLog, 0, 1);
            return root;
        }

        Control BuildFix()
        {
            TableLayoutPanel root = PanelUi.Rows(84, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton flush = PanelUi.Button(I18n.T("Flush DNS cache"), 160, ButtonKind.Standard, () => RunFix("Flush DNS", t => NetworkToolsHelper.FlushDns(t)));
            Tip(flush, "What it does: Forgets remembered website addresses so Windows asks DNS again.\n\nSafe: yes. Use it when a site moved or shows an old/wrong address.");
            FluentButton renew = PanelUi.Button(I18n.T("Renew IP address"), 170, ButtonKind.Standard, () => RunFix("Renew IP", t => NetworkToolsHelper.RenewDhcp(t, null)));
            Tip(renew, "What it does: Releases this PC's IP address and asks the router for a fresh one (DHCP).\n\nCaution: network drops for a few seconds; downloads/calls disconnect.");
            FluentButton winsock = PanelUi.Button(I18n.T("Reset Winsock..."), 160, ButtonKind.Standard, () => ConfirmReset("Reset Winsock?", "This resets the Windows socket catalog. Some VPN/antivirus network filters may need reinstalling, and a restart is required.", t => NetworkToolsHelper.ResetWinsock(t)));
            Tip(winsock, "What it does: Repairs the Windows networking catalog (Winsock) when programs cannot connect although Wi-Fi looks fine.\n\nCaution: restart required; VPN/antivirus filters may need reinstalling.");
            FluentButton tcpip = PanelUi.Button(I18n.T("Reset TCP/IP..."), 160, ButtonKind.Standard, () => ConfirmReset("Reset TCP/IP?", "This resets TCP/IP settings to defaults. Static IP/DNS settings will be lost and a restart is required.", t => NetworkToolsHelper.ResetTcpIp(t)));
            Tip(tcpip, "What it does: Resets the TCP/IP stack to factory defaults, a last-resort network repair.\n\nCaution: static IP/DNS settings are lost; restart required. Note your settings first.");
            bar.Controls.Add(flush);
            bar.Controls.Add(renew);
            bar.Controls.Add(winsock);
            bar.Controls.Add(tcpip);
            bar.Controls.Add(CancelButton());
            root.Controls.Add(bar, 0, 0);
            _fixLog = PanelUi.LogBox(I18n.T("Start with Flush DNS (safe). Renew IP drops the connection briefly. Winsock/TCP-IP resets ask for confirmation and need a restart."));
            root.Controls.Add(_fixLog, 0, 1);
            return root;
        }

        Label NoteLabel(string text)
        {
            Label label = PanelUi.Label(text, 10f, Typography.Weight.Regular, true);
            label.AutoSize = false;
            label.Dock = DockStyle.Fill;
            return label;
        }

        // ------------------------------------------------------------
        // 6. Public IP (Batch E item 14) - opt-in button only
        // ------------------------------------------------------------
        Control BuildPublicIp()
        {
            TableLayoutPanel root = PanelUi.Rows(40, 58, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton btn = PanelUi.Button(I18n.T("Check my public IP"), 200, ButtonKind.Primary, RunPublicIp);
            Tip(btn, "What it does: Asks an external service (ipify, with Cloudflare trace as fallback) what public IP address your internet connection appears from.\n\nPrivacy: this contacts that external service, which will see your public IP - that is how it can answer. Nothing is sent until you click, and no other data is included.\n\nUse it when: Support asks for your public/WAN IP, or you want to confirm a VPN is active. This is not your local 192.168.x.x address.");
            bar.Controls.Add(btn);
            bar.Controls.Add(CancelButton());
            root.Controls.Add(bar, 0, 0);
            root.Controls.Add(NoteLabel("Privacy note: nothing is checked automatically. Clicking the button contacts ipify (api.ipify.org) over HTTPS; if that fails, Cloudflare trace (cloudflare.com/cdn-cgi/trace) is tried. The service sees your public IP address. ISP/organization is not available from these sources, so it is not shown or guessed."), 0, 1);
            _publicIpLog = PanelUi.LogBox(I18n.T("Not checked yet. Click \"Check my public IP\" when you want to look it up."));
            root.Controls.Add(_publicIpLog, 0, 2);
            return root;
        }

        void RunPublicIp()
        {
            _publicIpLog.Text = I18n.T("Contacting ipify over HTTPS...");
            RunAsync(_publicIpLog, token =>
            {
                NetworkExtrasHelper.PublicIpResult result = NetworkExtrasHelper.GetPublicIp(token);
                List<string> lines = new List<string>();
                lines.Add("Public IP address: " + result.IpAddress);
                lines.Add("Source: " + result.Source);
                lines.Add("Checked: " + result.CheckedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) +
                          " local (" + result.CheckedUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " UTC)");
                if (!string.IsNullOrEmpty(result.Colo))
                    lines.Add("Cloudflare data center (colo): " + result.Colo);
                if (!string.IsNullOrEmpty(result.Loc))
                    lines.Add("Country code (loc): " + result.Loc);
                lines.Add("ISP / organization: not available from this source (the documented response contains the IP only).");
                lines.Add(string.Empty);
                lines.Add("Beginner note: this is the address websites see. It is usually shared by every device on your network (NAT) and can change when the router reconnects. A VPN would make this show the VPN server's address instead.");
                return string.Join(Environment.NewLine, lines.ToArray());
            });
        }

        // ------------------------------------------------------------
        // 7. Speed Test (Batch E item 15) - user-configurable URL only.
        // Cloudflare's __down/__up endpoints require an authorization
        // token (Network Quality private beta), so no speed endpoint is
        // hard-coded; see NetworkExtrasHelper header for the evidence.
        // ------------------------------------------------------------
        Control BuildSpeed()
        {
            TableLayoutPanel root = PanelUi.Rows(40, 40, 40, 26, 0);
            FlowLayoutPanel bar1 = PanelUi.Toolbar();
            _speedDownloadUrl = Input("https://speed.cloudflare.com/__down?bytes=25000000", 520);
            Tip(_speedDownloadUrl, "Paste a direct link to a test file you control or trust (https preferred), ideally 10 MB or larger, for example https://your-server.example/testfile.bin\n\nWhy no built-in server? The well-known Cloudflare speed endpoints now require an authorization token for third-party use, so this app does not use them without permission. Your own server/NAS or an ISP test file you trust works.");
            bar1.Controls.Add(PanelUi.Label(I18n.T("Download test-file URL:"), 10.5f, Typography.Weight.Semibold, false));
            bar1.Controls.Add(_speedDownloadUrl);
            root.Controls.Add(bar1, 0, 0);

            FlowLayoutPanel bar2 = PanelUi.Toolbar();
            _speedUploadUrl = Input("https://speed.cloudflare.com/__up?bytes=10000000", 520);
            Tip(_speedUploadUrl, "Optional. Only fill this if you have a server that accepts an HTTP POST of random data (for example your own test server). Leave empty to measure latency + download only - upload is then honestly reported as not measured, never guessed.");
            bar2.Controls.Add(PanelUi.Label(I18n.T("Upload URL (optional):"), 10.5f, Typography.Weight.Semibold, false));
            bar2.Controls.Add(_speedUploadUrl);
            root.Controls.Add(bar2, 0, 1);

            FlowLayoutPanel bar3 = PanelUi.Toolbar();
            _speedSize = PanelUi.Combo(new[] { "5 MB", "10 MB", "25 MB" }, 1, 110);
            Tip(_speedSize, "Maximum download size for the test. Larger = steadier result but uses more data. Upload (if a URL is given) uses the same size, capped at 10 MB. The test stops at this size even if the server file is bigger.");
            FluentButton start = PanelUi.Button(I18n.T("Start speed test..."), 190, ButtonKind.Primary, RunSpeed);
            Tip(start, "What it does: Pings the download host (latency), downloads up to the selected size while timing it, and uploads random data if you gave an upload URL.\n\nData warning: this uses real data (you will be asked to confirm the approximate MB first). Avoid it on metered/mobile connections. Results are single-connection and include connection setup, so treat them as a practical estimate, not a lab measurement.");
            bar3.Controls.Add(PanelUi.Label(I18n.T("Test size:"), 10.5f, Typography.Weight.Semibold, false));
            bar3.Controls.Add(_speedSize);
            bar3.Controls.Add(start);
            FluentButton openSpeed = PanelUi.Button(
                I18n.T("Open Cloudflare Speed Test"), 230,
                ButtonKind.Standard, () =>
                {
                    try { System.Diagnostics.Process.Start(
                        "https://speed.cloudflare.com/"); }
                    catch { }
                });
            Tip(openSpeed, "Opens Cloudflare's official speed test page in your browser. The fields above are pre-filled with Cloudflare measurement endpoints so Start works immediately after the data-use confirmation; replace them with your own server URL if you prefer.");
            bar3.Controls.Add(openSpeed);
            bar3.Controls.Add(CancelButton());
            root.Controls.Add(bar3, 0, 2);

            _speedProgress = new ProgressBar { Dock = DockStyle.Fill, Minimum = 0, Maximum = 100, Value = 0, Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(2)) };
            root.Controls.Add(_speedProgress, 0, 3);
            _speedLog = PanelUi.LogBox(I18n.T("Cloudflare measurement endpoints are pre-filled: press Start and confirm the data use to measure latency, download and upload. Or open the official Cloudflare Speed Test page. Replace the URLs with your own server if you prefer."));
            root.Controls.Add(_speedLog, 0, 4);
            return root;
        }

        void RunSpeed()
        {
            Uri downloadUri;
            Uri uploadUri = null;
            long downloadCap;
            long uploadBytes;
            try
            {
                downloadUri = NetworkExtrasHelper.ValidateTestUrl(_speedDownloadUrl.Text, "Download test-file URL");
                if (_speedUploadUrl.Text.Trim().Length > 0)
                    uploadUri = NetworkExtrasHelper.ValidateTestUrl(_speedUploadUrl.Text, "Upload URL");
                string sizeText = _speedSize.SelectedItem == null ? "10 MB" : _speedSize.SelectedItem.ToString();
                long sizeMb = sizeText.StartsWith("5", StringComparison.Ordinal) ? 5
                    : sizeText.StartsWith("25", StringComparison.Ordinal) ? 25 : 10;
                downloadCap = sizeMb * 1024 * 1024;
                uploadBytes = Math.Min(downloadCap, NetworkExtrasHelper.MaxUploadBytes);
            }
            catch (InvalidOperationException ex)
            {
                _speedLog.Text = ex.Message;
                return;
            }

            long approxMb = downloadCap / (1024 * 1024) + (uploadUri == null ? 0 : uploadBytes / (1024 * 1024));
            string warning = "This speed test will contact " + downloadUri.Host +
                (uploadUri == null ? string.Empty : " and " + uploadUri.Host) +
                " and transfer up to about " + approxMb + " MB of data" +
                (uploadUri == null ? " (download only; upload will not be measured)." : " (download + upload).") +
                Environment.NewLine + Environment.NewLine +
                "Avoid running it on a metered/mobile connection. Continue?";
            if (MessageBox.Show(this, warning, "Start speed test?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            _speedProgress.Value = 0;
            _speedLog.Clear();
            PanelUi.AppendLog(_speedLog, "Speed test started (single connection, capped at about " + approxMb + " MB).");
            string lastPhase = string.Empty;
            RunAsync(null, token =>
            {
                NetworkExtrasHelper.SpeedTestResult result = NetworkExtrasHelper.RunSpeedTest(
                    downloadUri, uploadUri, downloadCap, uploadBytes, token,
                    (phase, bytes) => PanelUi.Ui(this, () =>
                    {
                        if (IsDisposed) return;
                        if (phase != lastPhase)
                        {
                            lastPhase = phase;
                            PanelUi.AppendLog(_speedLog, phase + "...");
                        }
                        long cap = phase == "Uploading" ? uploadBytes : downloadCap;
                        if (cap > 0 && bytes > 0)
                        {
                            int percent = (int)Math.Min(100, bytes * 100 / cap);
                            if (percent > _speedProgress.Value) _speedProgress.Value = percent;
                        }
                    }));
                PanelUi.Ui(this, () => { if (!IsDisposed) _speedProgress.Value = 100; });
                return FormatSpeedResult(result);
            }, _speedLog);
        }

        static string FormatSpeedResult(NetworkExtrasHelper.SpeedTestResult result)
        {
            List<string> lines = new List<string>();
            lines.Add("=== Speed test result (" + result.DownloadHost + ") ===");
            if (result.LatencyAverageMs.HasValue)
            {
                lines.Add("Latency (ping): average " + result.LatencyAverageMs.Value.ToString("0", CultureInfo.InvariantCulture) +
                          " ms, min " + result.LatencyMinMs.Value.ToString("0", CultureInfo.InvariantCulture) +
                          " ms, max " + result.LatencyMaxMs.Value.ToString("0", CultureInfo.InvariantCulture) +
                          " ms (" + result.LatencySamples + " replies, " + result.LatencyFailures + " lost) - " +
                          NetworkExtrasHelper.DescribeLatency(result.LatencyAverageMs.Value) + ".");
            }
            else
            {
                lines.Add("Latency (ping): not available (host did not answer ping).");
            }
            lines.Add("Download: " + result.DownloadMbps.ToString("0.0", CultureInfo.InvariantCulture) + " Mbps (" +
                      PanelUi.FormatBytes(result.DownloadBytes) + " in " +
                      result.DownloadSeconds.ToString("0.00", CultureInfo.InvariantCulture) + " s, content type " +
                      result.DownloadContentType + ") - " + NetworkExtrasHelper.DescribeDownload(result.DownloadMbps) + ".");
            if (result.UploadMbps.HasValue)
            {
                lines.Add("Upload: " + result.UploadMbps.Value.ToString("0.0", CultureInfo.InvariantCulture) + " Mbps (" +
                          PanelUi.FormatBytes(result.UploadBytes) + " in " +
                          result.UploadSeconds.ToString("0.00", CultureInfo.InvariantCulture) + " s).");
            }
            else if (!result.UploadAttempted)
            {
                lines.Add("Upload: not measured (no upload URL given).");
            }
            lines.Add(string.Empty);
            lines.Add("What Mbps means: megabits per second. Divide by 8 for megabytes per second (MB/s) - for example 80 Mbps is about 10 MB/s, so a 100 MB file takes roughly 10 seconds at that rate.");
            lines.Add("Method note: single connection, timing includes DNS/connection setup, so this is a practical estimate. Wi-Fi signal, other devices and the test server itself all affect the number; repeat once before blaming the ISP.");
            foreach (string note in result.Notes)
                lines.Add("Note: " + note);
            return string.Join(Environment.NewLine, lines.ToArray());
        }

        // ------------------------------------------------------------
        // 8. Wake-on-LAN (Batch E item 16)
        // ------------------------------------------------------------
        Control BuildWol()
        {
            TableLayoutPanel root = PanelUi.Rows(40, 40, 0, 64, 0);
            FlowLayoutPanel bar1 = PanelUi.Toolbar();
            _wolName = Input(string.Empty, 170);
            _wolMac = Input(string.Empty, 180);
            _wolBroadcast = Input(NetworkExtrasHelper.DefaultBroadcastAddress(), 150);
            _wolPort = Input("9", 70);
            Tip(_wolMac, "The target computer's network-card MAC address, for example AA:BB:CC:DD:EE:FF. Find it in Network Monitor > Scan/ARP, on the device label, or with ipconfig /all on that PC (Physical Address). Hyphens and bare hex are accepted and normalized.");
            Tip(_wolBroadcast, "Broadcast address of your LAN, normally ending in .255 (pre-filled from this PC's adapter). Wake-on-LAN broadcasts do not cross routers, so the target must be on the same local network.");
            Tip(_wolPort, "UDP port for the magic packet. 9 (discard) is the usual choice; some devices use 7.");
            bar1.Controls.Add(PanelUi.Label(I18n.T("Name:"), 10.5f, Typography.Weight.Semibold, false));
            bar1.Controls.Add(_wolName);
            bar1.Controls.Add(PanelUi.Label(I18n.T("MAC:"), 10.5f, Typography.Weight.Semibold, false));
            bar1.Controls.Add(_wolMac);
            bar1.Controls.Add(PanelUi.Label(I18n.T("Broadcast:"), 10.5f, Typography.Weight.Semibold, false));
            bar1.Controls.Add(_wolBroadcast);
            bar1.Controls.Add(PanelUi.Label(I18n.T("Port:"), 10.5f, Typography.Weight.Semibold, false));
            bar1.Controls.Add(_wolPort);
            root.Controls.Add(bar1, 0, 0);

            FlowLayoutPanel bar2 = PanelUi.Toolbar();
            FluentButton send = PanelUi.Button(I18n.T("Send wake packet"), 190, ButtonKind.Primary, RunWolSend);
            Tip(send, "What it does: Broadcasts a 102-byte magic packet (6x 0xFF + the MAC repeated 16 times) 3 times by UDP.\n\nBefore it can work: Wake-on-LAN must be enabled in the target's BIOS/UEFI and in its network adapter settings (Device Manager > adapter > Power Management / Advanced: Wake on Magic Packet), and the target normally needs a wired Ethernet connection and standby power. Sending does not prove it woke up.");
            FluentButton save = PanelUi.Button(I18n.T("Save device"), 140, ButtonKind.Standard, RunWolSave);
            Tip(save, "Saves name/MAC/broadcast/port to this PC (%APPDATA%\\AIO_Tools_ITHelpdesk\\wol-devices.json, no secrets) so you can wake it again with one click. Saving the same MAC updates the existing entry.");
            FluentButton remove = PanelUi.Button(I18n.T("Remove selected"), 160, ButtonKind.Standard, RunWolRemove);
            Tip(remove, "Removes the selected saved device from this PC's list. It does not change anything on the target device.");
            FluentButton refresh = PanelUi.Button(I18n.T("Refresh list"), 130, ButtonKind.Standard, RefreshWolList);
            bar2.Controls.Add(send);
            bar2.Controls.Add(save);
            bar2.Controls.Add(remove);
            bar2.Controls.Add(refresh);
            bar2.Controls.Add(CancelButton());
            root.Controls.Add(bar2, 0, 1);

            _wolList = PanelUi.ListView(
                new[] { I18n.T("Name"), I18n.T("MAC address"), I18n.T("Broadcast"), I18n.T("Port"), I18n.T("Last sent") },
                new[] { 220, 190, 170, 80, 220 });
            _wolList.SelectedIndexChanged += (s, e) => WolSelectionChanged();
            root.Controls.Add(_wolList, 0, 2);
            root.Controls.Add(NoteLabel("Beginner guide: Wake-on-LAN only works if the target supports it and it is switched on in BIOS/UEFI + adapter settings, the PC has standby power, and it is on the same wired LAN. Wi-Fi wake is rarely supported. If nothing happens, check those first, then the MAC/broadcast values."), 0, 3);
            _wolLog = PanelUi.LogBox(I18n.T("Enter a MAC address (or select a saved device), then Send wake packet."));
            root.Controls.Add(_wolLog, 0, 4);
            return root;
        }

        void WolSelectionChanged()
        {
            if (_wolList.SelectedItems.Count == 0) return;
            ListViewItem item = _wolList.SelectedItems[0];
            _wolName.Text = item.Text;
            if (item.SubItems.Count > 1) _wolMac.Text = item.SubItems[1].Text;
            if (item.SubItems.Count > 2) _wolBroadcast.Text = item.SubItems[2].Text;
            if (item.SubItems.Count > 3) _wolPort.Text = item.SubItems[3].Text;
        }

        void RefreshWolList()
        {
            try
            {
                List<NetworkExtrasHelper.WakeDevice> devices = NetworkExtrasHelper.LoadWakeDevices();
                _wolList.BeginUpdate();
                _wolList.Items.Clear();
                foreach (NetworkExtrasHelper.WakeDevice device in devices)
                {
                    ListViewItem item = new ListViewItem(device.Name ?? string.Empty);
                    item.SubItems.Add(device.MacAddress ?? string.Empty);
                    item.SubItems.Add(device.BroadcastAddress ?? string.Empty);
                    item.SubItems.Add(device.Port.ToString(CultureInfo.InvariantCulture));
                    item.SubItems.Add(device.LastSentUtc.HasValue
                        ? device.LastSentUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                        : "never");
                    _wolList.Items.Add(item);
                }
                _wolList.EndUpdate();
            }
            catch (Exception ex)
            {
                PanelUi.AppendLog(_wolLog, "Saved devices could not be loaded: " + ex.Message);
            }
        }

        void RunWolSave()
        {
            int port;
            if (!int.TryParse(_wolPort.Text.Trim(), out port))
            {
                _wolLog.Text = I18n.T("Port must be a number (normally 9).");
                return;
            }
            try
            {
                NetworkExtrasHelper.SaveWakeDevice(new NetworkExtrasHelper.WakeDevice
                {
                    Name = _wolName.Text,
                    MacAddress = _wolMac.Text,
                    BroadcastAddress = _wolBroadcast.Text,
                    Port = port
                });
                RefreshWolList();
                PanelUi.AppendLog(_wolLog, "Saved. Select it in the list next time, then Send wake packet.");
            }
            catch (Exception ex)
            {
                _wolLog.Text = "Could not save: " + ex.Message;
            }
        }

        void RunWolRemove()
        {
            string mac = _wolMac.Text.Trim();
            if (mac.Length == 0)
            {
                _wolLog.Text = I18n.T("Select a saved device (or enter its MAC) first.");
                return;
            }
            if (MessageBox.Show(this, "Remove the saved device with MAC " + mac + " from this PC's list?",
                    "Remove saved device?", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            try
            {
                NetworkExtrasHelper.RemoveWakeDevice(mac);
                RefreshWolList();
                PanelUi.AppendLog(_wolLog, "Removed " + mac + " from the saved list.");
            }
            catch (Exception ex)
            {
                _wolLog.Text = "Could not remove: " + ex.Message;
            }
        }

        void RunWolSend()
        {
            string mac = _wolMac.Text.Trim();
            string broadcast = _wolBroadcast.Text.Trim();
            int port;
            if (!int.TryParse(_wolPort.Text.Trim(), out port))
            {
                _wolLog.Text = I18n.T("Port must be a number (normally 9).");
                return;
            }
            RunAsync(null, token =>
            {
                string message = NetworkExtrasHelper.SendWakePacket(mac, broadcast, port);
                NetworkExtrasHelper.MarkWakeSent(mac);
                return message;
            }, _wolLog);
        }

        // ------------------------------------------------------------
        // 9. Scan History (Batch E item 16)
        // ------------------------------------------------------------
        Control BuildHistory()
        {
            TableLayoutPanel root = PanelUi.Rows(40, 0, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton refresh = PanelUi.Button(I18n.T("Refresh history"), 160, ButtonKind.Primary, RefreshHistory);
            Tip(refresh, "Reloads saved LAN scans from this PC (%APPDATA%\\AIO_Tools_ITHelpdesk\\scan-history.json, last 30 scans). Scans are recorded automatically when a Network Monitor > Scan finishes; cancelled scans are not recorded.");
            FluentButton export = PanelUi.Button(I18n.T("Export CSV..."), 140, ButtonKind.Standard, ExportHistoryCsv);
            Tip(export, "Exports every saved scan to one CSV file (time, subnet, IP, MAC, hostname, vendor, latency) for tickets or spreadsheets. The file stays where you save it; nothing is uploaded.");
            FluentButton clear = PanelUi.Button(I18n.T("Clear history..."), 150, ButtonKind.Standard, ClearHistory);
            Tip(clear, "Deletes all saved scan history on this PC. It does not affect the network or other tools.");
            _historyStatus = PanelUi.Label(I18n.T("No scans loaded yet."), 10f, Typography.Weight.Regular, true);
            bar.Controls.Add(refresh);
            bar.Controls.Add(export);
            bar.Controls.Add(clear);
            bar.Controls.Add(_historyStatus);
            root.Controls.Add(bar, 0, 0);

            _historyList = PanelUi.ListView(
                new[] { I18n.T("Scan time (local)"), I18n.T("Subnet"), I18n.T("Hosts found") },
                new[] { 260, 220, 400 });
            _historyList.SelectedIndexChanged += (s, e) => HistorySelectionChanged();
            root.Controls.Add(_historyList, 0, 1);

            _historyDevices = PanelUi.ListView(
                new[] { I18n.T("IPv4 address"), I18n.T("MAC address"), I18n.T("Hostname"), I18n.T("Vendor"), I18n.T("Latency") },
                new[] { 170, 190, 280, 220, 120 });
            root.Controls.Add(_historyDevices, 0, 2);
            return root;
        }

        void RefreshHistory()
        {
            try
            {
                _historyScans = NetworkExtrasHelper.LoadScanHistory();
                _historyList.BeginUpdate();
                _historyList.Items.Clear();
                foreach (NetworkExtrasHelper.ScanHistoryEntry scan in _historyScans)
                {
                    ListViewItem item = new ListViewItem(
                        scan.ScannedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
                    item.SubItems.Add(scan.SubnetPrefix ?? string.Empty);
                    item.SubItems.Add(scan.Devices == null ? "0" : scan.Devices.Count.ToString(CultureInfo.InvariantCulture));
                    _historyList.Items.Add(item);
                }
                _historyList.EndUpdate();
                _historyDevices.Items.Clear();
                _historyStatus.Text = _historyScans.Count == 0
                    ? "No saved scans yet. Run Network Monitor > Scan; finished scans appear here."
                    : _historyScans.Count + " saved scan(s). Select one to see its devices.";
                if (_historyList.Items.Count > 0)
                    _historyList.Items[0].Selected = true;
            }
            catch (Exception ex)
            {
                _historyStatus.Text = "History could not be loaded: " + ex.Message;
            }
        }

        void HistorySelectionChanged()
        {
            _historyDevices.BeginUpdate();
            _historyDevices.Items.Clear();
            if (_historyList.SelectedItems.Count > 0)
            {
                int index = _historyList.SelectedItems[0].Index;
                if (index >= 0 && index < _historyScans.Count)
                {
                    NetworkExtrasHelper.ScanHistoryEntry scan = _historyScans[index];
                    if (scan.Devices != null)
                    {
                        foreach (NetworkExtrasHelper.ScanHistoryDevice device in scan.Devices)
                        {
                            ListViewItem item = new ListViewItem(device.IpAddress ?? string.Empty);
                            item.SubItems.Add(device.MacAddress ?? string.Empty);
                            item.SubItems.Add(device.Hostname ?? string.Empty);
                            item.SubItems.Add(device.Vendor ?? string.Empty);
                            item.SubItems.Add(device.ResponseTimeMs.ToString(CultureInfo.InvariantCulture) + " ms");
                            _historyDevices.Items.Add(item);
                        }
                    }
                }
            }
            _historyDevices.EndUpdate();
        }

        void ExportHistoryCsv()
        {
            if (_historyScans.Count == 0)
            {
                _historyStatus.Text = I18n.T("Nothing to export yet. Run a LAN scan first.");
                return;
            }
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = "Export scan history as CSV";
                dialog.Filter = "CSV file (*.csv)|*.csv|All files (*.*)|*.*";
                dialog.FileName = "scan-history-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".csv";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(dialog.FileName,
                        NetworkExtrasHelper.BuildScanHistoryCsv(_historyScans),
                        new UTF8Encoding(true));
                    _historyStatus.Text = "Exported " + _historyScans.Count + " scan(s) to " + dialog.FileName;
                }
                catch (Exception ex)
                {
                    _historyStatus.Text = "Export failed: " + ex.Message;
                }
            }
        }

        void ClearHistory()
        {
            if (_historyScans.Count == 0)
            {
                _historyStatus.Text = I18n.T("History is already empty.");
                return;
            }
            if (MessageBox.Show(this, "Delete all " + _historyScans.Count + " saved scan(s) on this PC?",
                    "Clear scan history?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            try
            {
                NetworkExtrasHelper.ClearScanHistory();
                RefreshHistory();
            }
            catch (Exception ex)
            {
                _historyStatus.Text = "Clear failed: " + ex.Message;
            }
        }

        void RefreshOverview() { RunAsync(_overviewLog, token => string.Join(Environment.NewLine, NetworkToolsHelper.LocalSummary().ToArray())); }

        void RunTrace()
        {
            string host = _traceHost.Text.Trim();
            if (host.Length == 0) return;
            _traceLog.Clear();
            PanelUi.AppendLog(_traceLog, "Tracing route to " + host + " (max 30 hops)...");
            RunAsync(null, token =>
            {
                NetworkToolsHelper.Traceroute(host, 30, token, hop => PanelUi.Ui(this, () => PanelUi.AppendLog(_traceLog, hop.Ttl.ToString().PadLeft(2) + "  " + hop.Address.PadRight(18) + (hop.Ms >= 0 ? hop.Ms + " ms" : "  *  ") + "  " + hop.Status)));
                return "Trace complete.";
            }, _traceLog);
        }

        void RunDns()
        {
            string host = _dnsHost.Text.Trim();
            string type = _dnsType.SelectedItem == null ? "A" : _dnsType.SelectedItem.ToString();
            if (host.Length == 0) return;
            RunAsync(_dnsLog, token => string.Join(Environment.NewLine, NetworkToolsHelper.DnsLookup(host, type, token).ToArray()));
        }

        void RunPort()
        {
            string host = _portHost.Text.Trim();
            int port;
            if (host.Length == 0 || !int.TryParse(_portNum.Text.Trim(), out port) || port < 1 || port > 65535)
            {
                _portLog.Text = I18n.T("Enter a host and a port number between 1 and 65535.");
                return;
            }
            RunAsync(_portLog, token => NetworkToolsHelper.PortCheck(host, port, 4000, token));
        }

        void ConfirmReset(string title, string warning, Func<CancellationToken, string> work)
        {
            if (MessageBox.Show(this, warning + Environment.NewLine + Environment.NewLine + "Continue?", title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            RunFix(title, work);
        }

        void RunFix(string name, Func<CancellationToken, string> work)
        {
            PanelUi.AppendLog(_fixLog, name + "...");
            RunAsync(null, work, _fixLog);
        }

        void RunAsync(TextBox log, Func<CancellationToken, string> work) { RunAsync(log, work, log); }

        void RunAsync(TextBox replaceLog, Func<CancellationToken, string> work, TextBox appendLog)
        {
            if (_cts != null) { PanelUi.AppendLog(appendLog, "Another tool is still running - Cancel it first."); return; }
            CancellationTokenSource cts = new CancellationTokenSource();
            _cts = cts;
            Task.Run(() =>
            {
                string result;
                try { result = work(cts.Token); }
                catch (Exception ex) { result = "Failed: " + ex.Message; }
                PanelUi.Ui(this, () =>
                {
                    if (replaceLog != null) replaceLog.Text = result;
                    else PanelUi.AppendLog(appendLog, result);
                    _cts = null;
                    cts.Dispose();
                });
            });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                CancellationTokenSource cts = _cts;
                if (cts != null) cts.Cancel();
                _tips.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
