using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Full Network Monitoring &amp; Diagnostics Panel
    /// Tabs: Adapters (+ Live RX/TX Chart), Connections (PID), Listening Ports (PID),
    /// Process Sockets, ARP Table, DNS Cache (+ Flush), Wi-Fi Analyzer, and Subnet Scanner.
    /// </summary>
    public sealed class NetworkMonitorPanel : UserControl, IThemeable {
        sealed class ThemedListView : ListView {
            public ThemedListView()
            {
                DoubleBuffered = true;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            }
        }

        sealed class ThroughputChart : Control {
            const int MaxPoints = 60;
            readonly List<double> _rxHistory = new List<double>();
            readonly List<double> _txHistory = new List<double>();
            public string AdapterTitle { get; set; } = "All Active Adapters";
            public double LatestRxKBps { get; private set; }
            public double LatestTxKBps { get; private set; }

            public ThroughputChart()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            public void PushSample(double rxKBps, double txKBps)
            {
                LatestRxKBps = rxKBps;
                LatestTxKBps = txKBps;
                _rxHistory.Add(rxKBps);
                _txHistory.Add(txKBps);
                if (_rxHistory.Count > MaxPoints) _rxHistory.RemoveAt(0);
                if (_txHistory.Count > MaxPoints) _txHistory.RemoveAt(0);
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Palette p = ThemeManager.Current;
                Graphics g = e.Graphics;
                g.Clear(p.Layer1);

                Rectangle bounds = new Rectangle(0, 0, Width - 1, Height - 1);
                using (Pen border = new Pen(p.Stroke))
                {
                    g.DrawRectangle(border, bounds);
                }

                string header = string.Format(
                    CultureInfo.InvariantCulture,
                    "Throughput ({0})   |   Download: {1}   |   Upload: {2}",
                    AdapterTitle,
                    FormatRate(LatestRxKBps),
                    FormatRate(LatestTxKBps));

                TextRenderer.DrawText(
                    g, header, Typography.Get(9.5f, Typography.Weight.Semibold),
                    new Rectangle(Draw.SI(10), Draw.SI(6), Math.Max(10, Width - Draw.SI(20)), Draw.SI(22)),
                    p.TextPrimary,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                Rectangle plot = new Rectangle(Draw.SI(10), Draw.SI(32), Math.Max(10, Width - Draw.SI(20)), Math.Max(10, Height - Draw.SI(42)));
                if (plot.Width < 20 || plot.Height < 20) return;

                using (Pen gridPen = new Pen(p.Stroke) { DashStyle = DashStyle.Dot })
                {
                    g.DrawLine(gridPen, plot.Left, plot.Top + plot.Height / 2, plot.Right, plot.Top + plot.Height / 2);
                    g.DrawLine(gridPen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
                }

                double peak = 64.0;
                for (int i = 0; i < _rxHistory.Count; i++)
                {
                    if (_rxHistory[i] > peak) peak = _rxHistory[i];
                    if (_txHistory[i] > peak) peak = _txHistory[i];
                }
                peak *= 1.15;

                g.SmoothingMode = SmoothingMode.AntiAlias;
                DrawSeries(g, plot, _rxHistory, peak, Color.FromArgb(34, 197, 94));
                DrawSeries(g, plot, _txHistory, peak, p.Accent);
                g.SmoothingMode = SmoothingMode.None;

                TextRenderer.DrawText(
                    g, "Peak scale: " + FormatRate(peak),
                    Typography.Get(8.5f, Typography.Weight.Regular),
                    new Rectangle(plot.Right - Draw.SI(160), Draw.SI(6), Draw.SI(155), Draw.SI(22)),
                    p.TextSecondary,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            static void DrawSeries(Graphics g, Rectangle plot, List<double> values, double maxVal, Color color)
            {
                if (values.Count < 2 || maxVal <= 0) return;

                PointF[] pts = new PointF[values.Count];
                float stepX = (float)plot.Width / (MaxPoints - 1);
                int startOffset = MaxPoints - values.Count;

                for (int i = 0; i < values.Count; i++)
                {
                    float x = plot.Left + (startOffset + i) * stepX;
                    float ratio = (float)Math.Min(1.0, Math.Max(0.0, values[i] / maxVal));
                    float y = plot.Bottom - ratio * plot.Height;
                    pts[i] = new PointF(x, y);
                }

                using (Pen pen = new Pen(color, 2f))
                {
                    g.DrawLines(pen, pts);
                }
            }
        }

        Panel _toolbar;
        FluentButton _refreshBtn;
        CheckBox _autoRefreshChk;
        Label _filterLbl;
        TextBox _filterBox;
        Label _statusLbl;

        MoonTabs _tabs;
        TabPage _tabAdapters, _tabConnections, _tabPorts, _tabProcesses, _tabArp, _tabDns, _tabWifi, _tabScan;

        ThroughputChart _chart;
        ThemedListView _lvAdapters, _lvConnections, _lvPorts, _lvProcesses, _lvArp, _lvDns, _lvWifi, _lvScan;

        FluentButton _flushDnsBtn;
        FluentButton _scanWifiBtn;
        TextBox _subnetBox;
        Label _subnetLbl;
        FluentButton _startScanBtn;
        FluentButton _stopScanBtn;
        Label _scanStatusLbl;

        readonly System.Windows.Forms.Timer _timer;
        CancellationTokenSource _scanCts;
        bool _isScanning;

        public NetworkMonitorPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;

            BuildUi();

            _timer = new System.Windows.Forms.Timer { Interval = 2000 };
            _timer.Tick += (s, e) =>
            {
                if (!Visible || !IsHandleCreated || !_autoRefreshChk.Checked) return;
                RefreshActiveTab(true);
            };
            _timer.Start();

            ApplyTheme(ThemeManager.Current);
            // Warm up adapter delta baseline + load initial tab
            NetworkMonitor.GetNetworkAdapters();
            RefreshActiveTab(false);
        }

        // Deep link from Network > Toolbox (LAN Scanner / Wi-Fi
        // Analyzer / Connections buttons), menu, Overview and
        // playbooks: select one monitor section. Unknown/empty
        // targets keep the current section. Selecting fires
        // SelectedIndexChanged, which refreshes that section;
        // no scan starts by itself.
        internal void ShowSection(string section)
        {
            if (_tabs == null || string.IsNullOrEmpty(section)) return;
            TabPage page = null;
            switch (section)
            {
                case "adapters": page = _tabAdapters; break;
                case "connections": page = _tabConnections; break;
                case "ports": page = _tabPorts; break;
                case "processes": page = _tabProcesses; break;
                case "arp": page = _tabArp; break;
                case "dns": page = _tabDns; break;
                case "wifi": page = _tabWifi; break;
                case "lan": page = _tabScan; break;
            }
            if (page != null && _tabs.TabPages.Contains(page))
                _tabs.SelectedTab = page;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_timer != null)
                {
                    _timer.Stop();
                    _timer.Dispose();
                }
                if (_scanCts != null)
                {
                    _scanCts.Cancel();
                    _scanCts.Dispose();
                    _scanCts = null;
                }
            }
            base.Dispose(disposing);
        }

        void BuildUi()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10))
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // toolbar, never clips buttons
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            Controls.Add(root);

            // Top Toolbar
            _toolbar = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(Draw.SI(10), Draw.SI(7), Draw.SI(10), Draw.SI(6)),
                BorderStyle = BorderStyle.FixedSingle
            };
            var barFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true // wrap, never clip at narrow width/DPI
            };

            _refreshBtn = MakeButton("Refresh Now", 120, () => RefreshActiveTab(false));
            _autoRefreshChk = new CheckBox
            {
                Text = I18n.T("Live Auto-Refresh (2s)"),
                Checked = true,
                AutoSize = true,
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(Draw.SI(12), Draw.SI(6), Draw.SI(12), 0)
            };
            _filterLbl = new Label
            {
                Text = I18n.T("Filter:"),
                AutoSize = true,
                Font = Typography.Get(9.5f, Typography.Weight.Semibold),
                Margin = new Padding(Draw.SI(6), Draw.SI(7), Draw.SI(4), 0)
            };
            _filterBox = new TextBox
            {
                Width = Draw.SI(185),
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(4), Draw.SI(12), 0)
            };
            _filterBox.TextChanged += (s, e) => RefreshActiveTab(false);

            _statusLbl = new Label
            {
                Text = I18n.T("Ready"),
                AutoSize = true,
                Font = Typography.Get(9F, Typography.Weight.Regular),
                Margin = new Padding(Draw.SI(8), Draw.SI(7), 0, 0)
            };

            barFlow.Controls.AddRange(new Control[] { _refreshBtn, _autoRefreshChk, _filterLbl, _filterBox, _statusLbl });
            _toolbar.Controls.Add(barFlow);
            root.Controls.Add(_toolbar, 0, 0);

            // Tabs
            _tabs = new MoonTabs
            {
                Dock = DockStyle.Fill,
                Alignment = TabAlignment.Top,
                Font = Typography.Get(9.5f, Typography.Weight.Semibold),
                Margin = new Padding(0, Draw.SI(8), 0, 0)
            };

            _tabAdapters = BuildAdaptersTab();
            _tabConnections = BuildConnectionsTab();
            _tabPorts = BuildPortsTab();
            _tabProcesses = BuildProcessesTab();
            _tabArp = BuildArpTab();
            _tabDns = BuildDnsTab();
            _tabWifi = BuildWifiTab();
            _tabScan = BuildScanTab();

            _tabs.TabPages.AddRange(new[]
            {
                _tabAdapters, _tabConnections, _tabPorts, _tabProcesses, _tabArp, _tabDns, _tabWifi, _tabScan
            });
            _tabs.SelectedIndexChanged += (s, e) => RefreshActiveTab(false);
            root.Controls.Add(_tabs, 0, 1);
        }

        TabPage BuildAdaptersTab()
        {
            var page = new TabPage(I18n.T("Adapters"));
            var split = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(0, Draw.SI(6), 0, 0)
            };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            split.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(135)));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _chart = new ThroughputChart { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, Draw.SI(8)) };
            _lvAdapters = CreateListView(
                new[] { "Adapter", "Status", "IP Address (IPv4/IPv6)", "Gateway", "Down Rate", "Up Rate", "Total RX", "Total TX", "Link Speed", "MAC" },
                new[] { 150, 75, 125, 115, 95, 95, 90, 90, 90, 130 });

            split.Controls.Add(_chart, 0, 0);
            split.Controls.Add(_lvAdapters, 0, 1);
            page.Controls.Add(split);
            return page;
        }

        TabPage BuildConnectionsTab()
        {
            var page = new TabPage(I18n.T("Connections"));
            _lvConnections = CreateListView(
                new[] { "Proto", "Local Endpoint", "Remote Endpoint", "State", "PID", "Process Name" },
                new[] { 70, 190, 190, 120, 80, 210 });
            page.Controls.Add(_lvConnections);
            return page;
        }

        TabPage BuildPortsTab()
        {
            var page = new TabPage(I18n.T("Ports"));
            _lvPorts = CreateListView(
                new[] { "Port", "Protocol", "Bind Address", "State", "PID", "Process Name" },
                new[] { 85, 85, 175, 110, 85, 240 });
            page.Controls.Add(_lvPorts);
            return page;
        }

        TabPage BuildProcessesTab()
        {
            var page = new TabPage(I18n.T("Processes"));
            _lvProcesses = CreateListView(
                new[] { "Process Name", "PID", "Established TCP", "Listening TCP", "UDP Endpoints", "Total Sockets", "RAM (MB)" },
                new[] { 210, 80, 125, 120, 120, 115, 100 });
            page.Controls.Add(_lvProcesses);
            return page;
        }

        TabPage BuildArpTab()
        {
            var page = new TabPage("ARP");
            _lvArp = CreateListView(
                new[] { "IPv4 Address", "MAC Address", "Vendor (OUI)", "Type", "Interface Idx" },
                new[] { 160, 170, 230, 110, 110 });
            page.Controls.Add(_lvArp);
            return page;
        }

        TabPage BuildDnsTab()
        {
            var page = new TabPage("DNS");
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(0, Draw.SI(6), 0, 0)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // toolbar auto-height, never clipped
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var dnsBar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
            _flushDnsBtn = MakeButton("Flush DNS Cache", 150, () =>
            {
                bool ok = NetworkMonitor.FlushDnsCache();
                FluentMessageBox.Show(this,
                    ok ? "Windows DNS resolver cache flushed successfully." : "Failed to flush DNS cache.",
                    "DNS Cache", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                LoadDnsTab();
            });
            dnsBar.Controls.Add(_flushDnsBtn);

            _lvDns = CreateListView(
                new[] { "Record Name", "Type", "TTL (sec)", "Target / Data" },
                new[] { 290, 110, 100, 310 });

            layout.Controls.Add(dnsBar, 0, 0);
            layout.Controls.Add(_lvDns, 0, 1);
            page.Controls.Add(layout);
            return page;
        }

        TabPage BuildWifiTab()
        {
            var page = new TabPage("Wi-Fi");
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(0, Draw.SI(6), 0, 0)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // toolbar auto-height, never clipped
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var wifiBar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
            _scanWifiBtn = MakeButton("Scan Wi-Fi Networks", 170, () => LoadWifiTab());
            wifiBar.Controls.Add(_scanWifiBtn);

            _lvWifi = CreateListView(
                new[] { "SSID", "Signal", "Channel", "Radio Type", "Authentication", "Primary BSSID", "AP Count" },
                new[] { 210, 90, 85, 110, 150, 160, 85 });

            layout.Controls.Add(wifiBar, 0, 0);
            layout.Controls.Add(_lvWifi, 0, 1);
            page.Controls.Add(layout);
            return page;
        }

        TabPage BuildScanTab()
        {
            var page = new TabPage(I18n.T("Scan"));
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(0, Draw.SI(6), 0, 0)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // toolbar auto-height, never clipped
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var scanBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true
            };
            _subnetLbl = new Label
            {
                Text = I18n.T("Subnet Prefix (/24):"),
                AutoSize = true,
                Font = Typography.Get(9.5f, Typography.Weight.Semibold),
                Margin = new Padding(0, Draw.SI(7), Draw.SI(6), 0)
            };
            _subnetBox = new TextBox
            {
                Text = NetworkScanner.DetectLocalSubnetPrefix(),
                Width = Draw.SI(130),
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(4), Draw.SI(10), 0)
            };
            _startScanBtn = MakeButton("Scan Subnet (1-254)", 165, () => StartSubnetScanAsync());
            _stopScanBtn = MakeButton("Cancel", 90, () => CancelSubnetScan());
            _stopScanBtn.Enabled = false;

            _scanStatusLbl = new Label
            {
                Text = I18n.T("Click 'Scan Subnet' to discover active hosts on your LAN."),
                AutoSize = true,
                Font = Typography.Get(9F, Typography.Weight.Regular),
                Margin = new Padding(Draw.SI(10), Draw.SI(7), 0, 0)
            };

            scanBar.Controls.AddRange(new Control[] { _subnetLbl, _subnetBox, _startScanBtn, _stopScanBtn, _scanStatusLbl });

            _lvScan = CreateListView(
                new[] { "IPv4 Address", "Latency", "MAC Address", "Vendor (OUI)", "Hostname" },
                new[] { 150, 95, 165, 210, 260 });

            layout.Controls.Add(scanBar, 0, 0);
            layout.Controls.Add(_lvScan, 0, 1);
            page.Controls.Add(layout);
            return page;
        }

        FluentButton MakeButton(string text, int width, Action onClick)
        {
            Font font = Typography.Get(10f, Typography.Weight.Semibold);
            Size size = PanelUi.MeasuredButtonSize(text, font, width, 34);
            var btn = new FluentButton
            {
                Text = text,
                Width = size.Width,
                Height = size.Height,
                Font = font,
                Margin = new Padding(0, 0, Draw.SI(6), Draw.SI(4))
            };
            btn.Click += (s, e) => onClick();
            return btn;
        }

        ThemedListView CreateListView(string[] headers, int[] widths)
        {
            var lv = new ThemedListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = false,
                HideSelection = false,
                OwnerDraw = true,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Typography.Get(9F, Typography.Weight.Regular)
            };

            for (int i = 0; i < headers.Length; i++)
            {
                lv.Columns.Add(headers[i], Draw.SI(widths[i]));
            }

            lv.DrawColumnHeader += ListView_DrawColumnHeader;
            lv.DrawItem += (s, e) => { };
            lv.DrawSubItem += ListView_DrawSubItem;
            return lv;
        }

        void ListView_DrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            Palette p = ThemeManager.Current;
            using (SolidBrush bg = new SolidBrush(p.Layer2))
            using (Pen line = new Pen(p.Stroke))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
                e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                e.Graphics.DrawLine(line, e.Bounds.Right - 1, e.Bounds.Top + 4, e.Bounds.Right - 1, e.Bounds.Bottom - 4);
            }

            Rectangle r = new Rectangle(e.Bounds.X + Draw.SI(8), e.Bounds.Y, Math.Max(0, e.Bounds.Width - Draw.SI(10)), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, Typography.Get(9F, Typography.Weight.Semibold), r, p.TextSecondary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        void ListView_DrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            Palette p = ThemeManager.Current;
            Color bgCol = e.Item.Selected ? p.Selection : (e.ItemIndex % 2 == 0 ? p.Layer1 : p.WindowBg);
            using (SolidBrush bg = new SolidBrush(bgCol))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
            }

            Color fg = p.TextPrimary;
            string cell = e.SubItem.Text ?? string.Empty;

            if (string.Equals(cell, "Up", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(cell, "Established", StringComparison.OrdinalIgnoreCase))
            {
                fg = Color.FromArgb(34, 197, 94);
            }
            else if (string.Equals(cell, "Down", StringComparison.OrdinalIgnoreCase))
            {
                fg = p.TextSecondary;
            }
            else if (string.Equals(cell, "Listen", StringComparison.OrdinalIgnoreCase))
            {
                fg = p.AccentText;
            }

            Rectangle r = new Rectangle(e.Bounds.X + Draw.SI(8), e.Bounds.Y, Math.Max(0, e.Bounds.Width - Draw.SI(10)), e.Bounds.Height);
            Font f = e.ColumnIndex == 0 ? Typography.Get(9F, Typography.Weight.Semibold) : Typography.Get(9F, Typography.Weight.Regular);
            TextRenderer.DrawText(e.Graphics, cell, f, r, fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        void RefreshActiveTab(bool fromTimer)
        {
            switch (_tabs.SelectedIndex)
            {
                case 0:
                    LoadAdaptersTab();
                    break;
                case 1:
                    LoadConnectionsTab();
                    break;
                case 2:
                    LoadPortsTab();
                    break;
                case 3:
                    LoadProcessesTab();
                    break;
                case 4:
                    if (!fromTimer) LoadArpTab();
                    break;
                case 5:
                    if (!fromTimer) LoadDnsTab();
                    break;
                case 6:
                    if (!fromTimer) LoadWifiTab();
                    break;
                case 7:
                    // Subnet scan is user-triggered only
                    break;
            }
        }

        bool MatchesFilter(params string[] values)
        {
            string f = (_filterBox.Text ?? string.Empty).Trim();
            if (f.Length == 0) return true;
            for (int i = 0; i < values.Length; i++)
            {
                if (!string.IsNullOrEmpty(values[i]) && values[i].IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        void LoadAdaptersTab()
        {
            var adapters = NetworkMonitor.GetNetworkAdapters();
            double totalRx = 0;
            double totalTx = 0;

            _lvAdapters.BeginUpdate();
            _lvAdapters.Items.Clear();

            foreach (var a in adapters)
            {
                if (string.Equals(a.Status, "Up", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(a.Type, "Loopback", StringComparison.OrdinalIgnoreCase))
                {
                    totalRx += a.DownloadKBps;
                    totalTx += a.UploadKBps;
                }

                string ip = a.IPv4Addresses.Count + a.IPv6Addresses.Count > 0
                    ? string.Join(", ", a.IPv4Addresses.Concat(a.IPv6Addresses).ToArray()) : "-";
                string gw = a.Gateways.Count > 0 ? string.Join(", ", a.Gateways) : "-";
                if (!MatchesFilter(a.Name, a.Description, a.Status, ip, a.MacAddress)) continue;

                var item = new ListViewItem(a.Name);
                item.SubItems.Add(a.Status);
                item.SubItems.Add(ip);
                item.SubItems.Add(gw);
                item.SubItems.Add(FormatRate(a.DownloadKBps));
                item.SubItems.Add(FormatRate(a.UploadKBps));
                item.SubItems.Add(FormatBytes(a.BytesReceived));
                item.SubItems.Add(FormatBytes(a.BytesSent));
                item.SubItems.Add(a.Speed > 0 ? ((a.Speed / 1000000) + " Mbps") : "-");
                item.SubItems.Add(string.IsNullOrEmpty(a.MacAddress) ? "-" : a.MacAddress);
                _lvAdapters.Items.Add(item);
            }

            _lvAdapters.EndUpdate();
            _chart.PushSample(totalRx, totalTx);
            _statusLbl.Text = string.Format(CultureInfo.InvariantCulture, "Adapters: {0}  |  Updated {1:HH:mm:ss}", _lvAdapters.Items.Count, DateTime.Now);
        }

        void LoadConnectionsTab()
        {
            var conns = NetworkMonitor.GetActiveTcpConnections();
            conns.AddRange(NetworkMonitor.GetActiveUdpListeners());

            _lvConnections.BeginUpdate();
            _lvConnections.Items.Clear();

            foreach (var c in conns)
            {
                string pidStr = c.ProcessId.ToString(CultureInfo.InvariantCulture);
                if (!MatchesFilter(c.Protocol, c.LocalEndPoint, c.RemoteEndPoint, c.State, pidStr, c.ProcessName))
                    continue;

                var item = new ListViewItem(c.Protocol);
                item.SubItems.Add(c.LocalEndPoint);
                item.SubItems.Add(c.RemoteEndPoint);
                item.SubItems.Add(c.State);
                item.SubItems.Add(pidStr);
                item.SubItems.Add(c.ProcessName);
                _lvConnections.Items.Add(item);
            }

            _lvConnections.EndUpdate();
            _statusLbl.Text = string.Format(CultureInfo.InvariantCulture, "Connections: {0}  |  Updated {1:HH:mm:ss}", _lvConnections.Items.Count, DateTime.Now);
        }

        void LoadPortsTab()
        {
            var ports = NetworkMonitor.GetListeningPorts();

            _lvPorts.BeginUpdate();
            _lvPorts.Items.Clear();

            foreach (var p in ports)
            {
                string portStr = p.Port.ToString(CultureInfo.InvariantCulture);
                string pidStr = p.ProcessId.ToString(CultureInfo.InvariantCulture);
                if (!MatchesFilter(portStr, p.Protocol, p.Address, pidStr, p.ProcessName))
                    continue;

                var item = new ListViewItem(portStr);
                item.SubItems.Add(p.Protocol);
                item.SubItems.Add(p.Address);
                item.SubItems.Add(p.State);
                item.SubItems.Add(pidStr);
                item.SubItems.Add(p.ProcessName);
                _lvPorts.Items.Add(item);
            }

            _lvPorts.EndUpdate();
            _statusLbl.Text = string.Format(CultureInfo.InvariantCulture, "Listening Ports: {0}  |  Updated {1:HH:mm:ss}", _lvPorts.Items.Count, DateTime.Now);
        }

        void LoadProcessesTab()
        {
            var list = NetworkMonitor.GetProcessNetworkActivity();

            _lvProcesses.BeginUpdate();
            _lvProcesses.Items.Clear();

            foreach (var proc in list)
            {
                string pidStr = proc.ProcessId.ToString(CultureInfo.InvariantCulture);
                if (!MatchesFilter(proc.ProcessName, pidStr)) continue;

                var item = new ListViewItem(proc.ProcessName);
                item.SubItems.Add(pidStr);
                item.SubItems.Add(proc.EstablishedTcpCount.ToString(CultureInfo.InvariantCulture));
                item.SubItems.Add(proc.ListeningTcpCount.ToString(CultureInfo.InvariantCulture));
                item.SubItems.Add(proc.UdpEndpointCount.ToString(CultureInfo.InvariantCulture));
                item.SubItems.Add(proc.TotalSockets.ToString(CultureInfo.InvariantCulture));
                item.SubItems.Add(proc.WorkingSetMB.ToString(CultureInfo.InvariantCulture) + " MB");
                _lvProcesses.Items.Add(item);
            }

            _lvProcesses.EndUpdate();
            _statusLbl.Text = string.Format(CultureInfo.InvariantCulture, "Active Network Processes: {0}", _lvProcesses.Items.Count);
        }

        void LoadArpTab()
        {
            var arp = NetworkMonitor.GetArpTable();

            _lvArp.BeginUpdate();
            _lvArp.Items.Clear();

            foreach (var a in arp)
            {
                if (!MatchesFilter(a.IPAddress, a.MacAddress, a.Vendor, a.EntryType)) continue;

                var item = new ListViewItem(a.IPAddress);
                item.SubItems.Add(a.MacAddress);
                item.SubItems.Add(a.Vendor ?? "Unknown");
                item.SubItems.Add(a.EntryType ?? "Dynamic");
                item.SubItems.Add(a.InterfaceIndex.ToString(CultureInfo.InvariantCulture));
                _lvArp.Items.Add(item);
            }

            _lvArp.EndUpdate();
            _statusLbl.Text = string.Format(CultureInfo.InvariantCulture, "ARP Entries: {0}", _lvArp.Items.Count);
        }

        void LoadDnsTab()
        {
            var dns = NetworkMonitor.GetDnsCache();

            _lvDns.BeginUpdate();
            _lvDns.Items.Clear();

            foreach (var d in dns)
            {
                if (!MatchesFilter(d.RecordName, d.RecordType, d.DataValue)) continue;

                var item = new ListViewItem(d.RecordName);
                item.SubItems.Add(string.IsNullOrEmpty(d.RecordType) ? "-" : d.RecordType);
                item.SubItems.Add(d.TTL.ToString(CultureInfo.InvariantCulture));
                item.SubItems.Add(string.IsNullOrEmpty(d.DataValue) ? "-" : d.DataValue);
                _lvDns.Items.Add(item);
            }

            _lvDns.EndUpdate();
            _statusLbl.Text = string.Format(CultureInfo.InvariantCulture, "Cached DNS Records: {0}", _lvDns.Items.Count);
        }

        void LoadWifiTab()
        {
            string msg;
            var wifi = NetworkMonitor.GetWirelessNetworks(out msg);

            _lvWifi.BeginUpdate();
            _lvWifi.Items.Clear();

            foreach (var w in wifi)
            {
                if (!MatchesFilter(w.Ssid, w.PrimaryBssid, w.Security, w.RadioType)) continue;

                var item = new ListViewItem(w.Ssid);
                item.SubItems.Add(w.SignalPercent + "%");
                item.SubItems.Add(w.Channel);
                item.SubItems.Add(w.RadioType);
                item.SubItems.Add(w.Security);
                item.SubItems.Add(string.IsNullOrEmpty(w.PrimaryBssid) ? "-" : w.PrimaryBssid);
                item.SubItems.Add(w.BssidCount.ToString(CultureInfo.InvariantCulture));
                _lvWifi.Items.Add(item);
            }

            _lvWifi.EndUpdate();
            _statusLbl.Text = msg;
        }

        async void StartSubnetScanAsync()
        {
            if (_isScanning) return;
            _isScanning = true;
            _startScanBtn.Enabled = false;
            _stopScanBtn.Enabled = true;
            _lvScan.Items.Clear();

            if (_scanCts != null) _scanCts.Dispose();
            _scanCts = new CancellationTokenSource();

            string prefix = _subnetBox.Text.Trim();
            _scanStatusLbl.Text = "Scanning " + prefix + "1-254 (ICMP + ARP + Reverse DNS)...";

            try
            {
                var devices = await NetworkScanner.ScanLocalSubnetAsync(prefix, 450, _scanCts.Token);
                if (IsDisposed) return;

                _lvScan.BeginUpdate();
                _lvScan.Items.Clear();
                foreach (var d in devices)
                {
                    var item = new ListViewItem(d.IPAddress);
                    item.SubItems.Add(d.ResponseTimeMs + " ms");
                    item.SubItems.Add(d.MacAddress ?? "-");
                    item.SubItems.Add(d.Manufacturer ?? "Unknown");
                    item.SubItems.Add(d.Hostname ?? "-");
                    _lvScan.Items.Add(item);
                }
                _lvScan.EndUpdate();

                if (_scanCts.IsCancellationRequested)
                {
                    _scanStatusLbl.Text = "Scan cancelled - partial results below (" + devices.Count + " host(s) found before cancel; unscanned hosts are unknown, not offline).";
                }
                else
                {
                    // Batch E item 16: persist finished scans to local history
                    // (Network > Toolbox > Tools > Scan History).
                    // RecordScan never throws into
                    // the scanner; a save failure only changes this status.
                    bool saved = NetworkExtrasHelper.RecordScan(prefix, devices);
                    _scanStatusLbl.Text = string.Format(CultureInfo.InvariantCulture,
                        "Scan complete: {0} active host(s) found.{1}", devices.Count,
                        saved ? " Saved to scan history (Network > Toolbox > Tools > Scan History)."
                              : " (Scan history could not be saved; see log.)");
                }
            }
            catch (Exception ex)
            {
                if (!IsDisposed) _scanStatusLbl.Text = "Scan error: " + ex.Message;
            }
            finally
            {
                if (!IsDisposed)
                {
                    _isScanning = false;
                    _startScanBtn.Enabled = true;
                    _stopScanBtn.Enabled = false;
                }
            }
        }

        void CancelSubnetScan()
        {
            if (_scanCts != null && !_scanCts.IsCancellationRequested)
            {
                _scanCts.Cancel();
                _scanStatusLbl.Text = I18n.T("Cancelling scan...");
            }
        }

        static string FormatRate(double kbps)
        {
            if (kbps >= 1024.0)
                return (kbps / 1024.0).ToString("0.00", CultureInfo.InvariantCulture) + " MB/s";
            return kbps.ToString("0.0", CultureInfo.InvariantCulture) + " KB/s";
        }

        static string FormatBytes(long bytes)
        {
            if (bytes >= 1073741824L)
                return (bytes / 1073741824.0).ToString("0.00", CultureInfo.InvariantCulture) + " GB";
            if (bytes >= 1048576L)
                return (bytes / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
            if (bytes >= 1024L)
                return (bytes / 1024.0).ToString("0", CultureInfo.InvariantCulture) + " KB";
            return bytes.ToString(CultureInfo.InvariantCulture) + " B";
        }

        public void ApplyTheme(Palette palette)
        {
            BackColor = palette.WindowBg;
            ForeColor = palette.TextPrimary;

            _toolbar.BackColor = palette.Layer1;
            _autoRefreshChk.ForeColor = palette.TextPrimary;
            _filterLbl.ForeColor = palette.TextPrimary;
            _filterBox.BackColor = palette.InputFill;
            _filterBox.ForeColor = palette.TextPrimary;
            _statusLbl.ForeColor = palette.TextSecondary;

            _subnetLbl.ForeColor = palette.TextPrimary;
            _subnetBox.BackColor = palette.InputFill;
            _subnetBox.ForeColor = palette.TextPrimary;
            _scanStatusLbl.ForeColor = palette.TextSecondary;

            _tabs.ApplyTheme(palette);
            foreach (TabPage tp in new[] { _tabAdapters, _tabConnections, _tabPorts, _tabProcesses, _tabArp, _tabDns, _tabWifi, _tabScan })
            {
                tp.BackColor = palette.WindowBg;
                tp.ForeColor = palette.TextPrimary;
            }

            foreach (var lv in new[] { _lvAdapters, _lvConnections, _lvPorts, _lvProcesses, _lvArp, _lvDns, _lvWifi, _lvScan })
            {
                lv.BackColor = palette.Layer1;
                lv.ForeColor = palette.TextPrimary;
                ThemeManager.ThemeScrollbars(lv);
                lv.Invalidate();
            }

            foreach (var btn in new[] { _refreshBtn, _flushDnsBtn, _scanWifiBtn, _startScanBtn, _stopScanBtn })
            {
                btn.ApplyTheme(palette);
            }

            _chart.Invalidate();
            Invalidate();
        }
    }
}
