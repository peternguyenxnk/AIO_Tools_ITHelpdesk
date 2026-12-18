using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>Network Toolbox tab (UI only; logic in NetworkToolsHelper). Classified: Overview / Traceroute / DNS Lookup / Port Checker / Quick Fix.</summary>
    internal sealed class NetworkToolsPanel : UserControl {
        internal event Action<string> NavigateRequested;
        readonly ToolTip _tips = new ToolTip { InitialDelay = 400, ReshowDelay = 100, AutoPopDelay = 20000 };
        CancellationTokenSource _cts;
        TextBox _traceHost, _dnsHost, _portHost, _portNum;
        ComboBox _dnsType;
        TextBox _overviewLog, _traceLog, _dnsLog, _portLog, _fixLog;

        internal NetworkToolsPanel()
        {
            Dock = DockStyle.Fill;
            TableLayoutPanel root = PanelUi.Rows(74, 0);
            root.Controls.Add(PanelUi.Header("NETWORK / TOOLBOX", "Network Toolbox", "Beginner-friendly network checks: your connection, route, DNS names, open ports and quick fixes. Hover any button for a plain-language explanation."), 0, 0);
            root.Controls.Add(PanelUi.Tabs(Page("1 \u00b7 Overview", BuildOverview()), Page("2 \u00b7 Traceroute", BuildTrace()), Page("3 \u00b7 DNS Lookup", BuildDns()), Page("4 \u00b7 Port Checker", BuildPort()), Page("5 \u00b7 Quick Fix", BuildFix())), 0, 1);
            Controls.Add(root);
            PanelUi.ApplyTheme(this, ThemeManager.Current);
            RefreshOverview();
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

        void Tip(Control c, string text) { _tips.SetToolTip(c, text); }

        FluentButton CancelButton()
        {
            return PanelUi.Button("Cancel", 90, ButtonKind.Standard, () => { CancellationTokenSource cts = _cts; if (cts != null) cts.Cancel(); });
        }

        FluentButton LinkButton(string text, string target)
        {
            FluentButton b = PanelUi.Button(text, 130, ButtonKind.Standard, () => { Action<string> h = NavigateRequested; if (h != null) h(target); });
            Tip(b, "Opens the Network Monitor tab (" + text + ") instead of duplicating it here.");
            return b;
        }

        Control BuildOverview()
        {
            TableLayoutPanel root = PanelUi.Rows(40, 0, 40);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton refresh = PanelUi.Button("Refresh my connection", 190, ButtonKind.Primary, RefreshOverview);
            Tip(refresh, "What it does: Shows this PC's network adapters, IP address, gateway (router) and DNS servers.\n\nUse it when: You need your IP for support, or to check whether the PC got a valid address from the router.");
            bar.Controls.Add(refresh);
            bar.Controls.Add(PanelUi.Label("More detail lives in Network Monitor:", 10f, Typography.Weight.Regular, true));
            bar.Controls.Add(LinkButton("LAN Scanner", "lan"));
            bar.Controls.Add(LinkButton("Wi-Fi Analyzer", "wifi"));
            bar.Controls.Add(LinkButton("Connections", "connections"));
            root.Controls.Add(bar, 0, 0);
            _overviewLog = PanelUi.LogBox(string.Empty);
            root.Controls.Add(_overviewLog, 0, 1);
            root.Controls.Add(PanelUi.Label("Tip: 169.254.x.x means the router did not give this PC an address. Try Quick Fix, then Renew IP address.", 10f, Typography.Weight.Regular, true), 0, 2);
            return root;
        }

        Control BuildTrace()
        {
            TableLayoutPanel root = PanelUi.Rows(40, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            _traceHost = Input("1.1.1.1", 260);
            FluentButton btn = PanelUi.Button("Trace route", 130, ButtonKind.Primary, RunTrace);
            Tip(btn, "What it does: Shows every router (hop) your traffic passes through to reach the target, with delay per hop.\n\nUse it when: Ping is slow/failing and you want to see where it stops. Stars (*) mean that hop did not reply; that alone is not always a fault.");
            bar.Controls.Add(PanelUi.Label("Target:", 10.5f, Typography.Weight.Semibold, false));
            bar.Controls.Add(_traceHost);
            bar.Controls.Add(btn);
            bar.Controls.Add(CancelButton());
            root.Controls.Add(bar, 0, 0);
            _traceLog = PanelUi.LogBox("Enter a host/IP and select Trace route.");
            root.Controls.Add(_traceLog, 0, 1);
            return root;
        }

        Control BuildDns()
        {
            TableLayoutPanel root = PanelUi.Rows(40, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            _dnsHost = Input("example.com", 260);
            _dnsType = PanelUi.Combo(new[] { "A", "AAAA", "CNAME", "MX", "TXT", "NS" }, 0, 100);
            FluentButton btn = PanelUi.Button("Look up", 120, ButtonKind.Primary, RunDns);
            Tip(btn, "What it does: Asks DNS what a name points to. A = IPv4, AAAA = IPv6, CNAME = alias, MX = mail servers, TXT = text records (verification/SPF), NS = name servers.\n\nUse it when: A website/mail does not work and you want to check whether the name resolves at all.");
            bar.Controls.Add(PanelUi.Label("Name:", 10.5f, Typography.Weight.Semibold, false));
            bar.Controls.Add(_dnsHost);
            bar.Controls.Add(_dnsType);
            bar.Controls.Add(btn);
            bar.Controls.Add(CancelButton());
            root.Controls.Add(bar, 0, 0);
            _dnsLog = PanelUi.LogBox("Enter a domain and select Look up.");
            root.Controls.Add(_dnsLog, 0, 1);
            return root;
        }

        Control BuildPort()
        {
            TableLayoutPanel root = PanelUi.Rows(40, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            _portHost = Input("example.com", 240);
            _portNum = Input("443", 80);
            FluentButton btn = PanelUi.Button("Check port", 130, ButtonKind.Primary, RunPort);
            Tip(btn, "What it does: Tries a TCP connection to host:port (443 = HTTPS, 3389 = Remote Desktop, 445 = file sharing, 22 = SSH).\n\nOPEN means something accepted. CLOSED/no answer means the service is off or a firewall blocks it.");
            bar.Controls.Add(PanelUi.Label("Host:", 10.5f, Typography.Weight.Semibold, false));
            bar.Controls.Add(_portHost);
            bar.Controls.Add(PanelUi.Label("Port:", 10.5f, Typography.Weight.Semibold, false));
            bar.Controls.Add(_portNum);
            bar.Controls.Add(btn);
            bar.Controls.Add(CancelButton());
            root.Controls.Add(bar, 0, 0);
            _portLog = PanelUi.LogBox("Common ports: 80 HTTP, 443 HTTPS, 3389 Remote Desktop, 445 SMB file sharing, 22 SSH.");
            root.Controls.Add(_portLog, 0, 1);
            return root;
        }

        Control BuildFix()
        {
            TableLayoutPanel root = PanelUi.Rows(84, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton flush = PanelUi.Button("Flush DNS cache", 160, ButtonKind.Standard, () => RunFix("Flush DNS", t => NetworkToolsHelper.FlushDns(t)));
            Tip(flush, "What it does: Forgets remembered website addresses so Windows asks DNS again.\n\nSafe: yes. Use it when a site moved or shows an old/wrong address.");
            FluentButton renew = PanelUi.Button("Renew IP address", 170, ButtonKind.Standard, () => RunFix("Renew IP", t => NetworkToolsHelper.RenewDhcp(t, null)));
            Tip(renew, "What it does: Releases this PC's IP address and asks the router for a fresh one (DHCP).\n\nCaution: network drops for a few seconds; downloads/calls disconnect.");
            FluentButton winsock = PanelUi.Button("Reset Winsock...", 160, ButtonKind.Standard, () => ConfirmReset("Reset Winsock?", "This resets the Windows socket catalog. Some VPN/antivirus network filters may need reinstalling, and a restart is required.", t => NetworkToolsHelper.ResetWinsock(t)));
            Tip(winsock, "What it does: Repairs the Windows networking catalog (Winsock) when programs cannot connect although Wi-Fi looks fine.\n\nCaution: restart required; VPN/antivirus filters may need reinstalling.");
            FluentButton tcpip = PanelUi.Button("Reset TCP/IP...", 160, ButtonKind.Standard, () => ConfirmReset("Reset TCP/IP?", "This resets TCP/IP settings to defaults. Static IP/DNS settings will be lost and a restart is required.", t => NetworkToolsHelper.ResetTcpIp(t)));
            Tip(tcpip, "What it does: Resets the TCP/IP stack to factory defaults, a last-resort network repair.\n\nCaution: static IP/DNS settings are lost; restart required. Note your settings first.");
            bar.Controls.Add(flush);
            bar.Controls.Add(renew);
            bar.Controls.Add(winsock);
            bar.Controls.Add(tcpip);
            bar.Controls.Add(CancelButton());
            root.Controls.Add(bar, 0, 0);
            _fixLog = PanelUi.LogBox("Start with Flush DNS (safe). Renew IP drops the connection briefly. Winsock/TCP-IP resets ask for confirmation and need a restart.");
            root.Controls.Add(_fixLog, 0, 1);
            return root;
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
                _portLog.Text = "Enter a host and a port number between 1 and 65535.";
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
