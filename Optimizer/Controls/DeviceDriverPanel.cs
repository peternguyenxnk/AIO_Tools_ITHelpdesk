using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Device Management, Driver Backup/Install, Wi-Fi Password Backup &amp; System Health Panel.
    /// </summary>
    public sealed class DeviceDriverPanel : UserControl, IThemeable {
        sealed class BufferedListView : ListView {
            public BufferedListView()
            {
                DoubleBuffered = true;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            }
        }

        MoonTabs _tabs;
        TabPage _tabDevices, _tabDrivers, _tabWifi, _tabHealth;

        // Tab 1: PnP Devices
        CheckBox _errorsOnlyChk;
        FluentButton _refreshDevBtn, _scanHwBtn, _openDevMgmtBtn;
        BufferedListView _lvDevices;

        // Tab 2: Drivers Backup/Install + Official Links
        FluentButton _refreshDrvBtn, _backupDrvBtn, _installDrvBtn, _removeDrvBtn;
        BufferedListView _lvDrivers;
        BufferedListView _lvVendorLinks;
        TextBox _drvLogBox;

        // Tab 3: Wi-Fi Profiles & Passwords
        CheckBox _showPassChk;
        FluentButton _refreshWifiBtn, _backupWifiBtn, _restoreWifiBtn;
        BufferedListView _lvWifi;

        // Tab 4: System Health & Windows Admin Tools
        FluentButton _refreshHealthBtn;
        BufferedListView _lvHealth;
        FlowLayoutPanel _toolsFlow;
        readonly List<FluentButton> _toolButtons = new List<FluentButton>();

        List<DeviceDriverHelper.WifiProfileInfo> _cachedWifi = new List<DeviceDriverHelper.WifiProfileInfo>();

        public DeviceDriverPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;

            BuildUi();
            ApplyTheme(ThemeManager.Current);
            LoadDevicesTab();
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));

            _tabs = new MoonTabs
            {
                Dock = DockStyle.Fill,
                Alignment = TabAlignment.Top,
                Font = Typography.Get(10.5f, Typography.Weight.Semibold)
            };

            _tabDevices = BuildDevicesTab();
            _tabDrivers = BuildDriversTab();
            _tabWifi = BuildWifiTab();
            _tabHealth = BuildHealthTab();

            _tabs.TabPages.AddRange(new[] { _tabDevices, _tabDrivers, _tabWifi, _tabHealth });
            _tabs.SelectedIndexChanged += (s, e) =>
            {
                switch (_tabs.SelectedIndex)
                {
                    case 0: LoadDevicesTab(); break;
                    case 1: LoadDriversTab(); break;
                    case 2: LoadWifiTab(); break;
                    case 3: LoadHealthTab(); break;
                }
            };
            Controls.Add(_tabs);
        }

        TabPage BuildDevicesTab()
        {
            var page = new TabPage("Device Health (PnP)");
            var layout = MakeTwoRowLayout(44);

            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            _refreshDevBtn = MakeBtn("Refresh Devices", 135, () => LoadDevicesTab());
            _scanHwBtn = MakeBtn("Scan Hardware Changes", 170, () => RunScanHardwareAsync());
            _openDevMgmtBtn = MakeBtn("Open Device Manager", 160, () => LaunchProcess("devmgmt.msc", ""));
            _errorsOnlyChk = new CheckBox
            {
                Text = "Show Errors / Warnings Only",
                AutoSize = true,
                Checked = false,
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(Draw.SI(12), Draw.SI(7), 0, 0)
            };
            _errorsOnlyChk.CheckedChanged += (s, e) => LoadDevicesTab();

            bar.Controls.AddRange(new Control[] { _refreshDevBtn, _scanHwBtn, _openDevMgmtBtn, _errorsOnlyChk });

            _lvDevices = CreateListView(
                new[] { "Device Name", "Class", "Status / Error Code", "Manufacturer", "Device Instance ID" },
                new[] { 270, 110, 230, 160, 260 });

            layout.Controls.Add(bar, 0, 0);
            layout.Controls.Add(_lvDevices, 0, 1);
            page.Controls.Add(layout);
            return page;
        }

        TabPage BuildDriversTab()
        {
            var page = new TabPage("Driver Backup & Install");
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(0, Draw.SI(6), 0, 0)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(42)));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 58f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 42f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(88)));

            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            _refreshDrvBtn = MakeBtn("Refresh Drivers", 130, () => LoadDriversTab());
            _backupDrvBtn = MakeBtn("Backup All Drivers", 150, () => BackupDriversAsync());
            _installDrvBtn = MakeBtn("Install from Folder (.inf)", 175, () => InstallDriversFromFolderAsync());
            _removeDrvBtn = MakeBtn("Remove Selected OEM", 165, () => RemoveSelectedDriverAsync());
            bar.Controls.AddRange(new Control[] { _refreshDrvBtn, _backupDrvBtn, _installDrvBtn, _removeDrvBtn });

            _lvDrivers = CreateListView(
                new[] { "Device Name", "Class", "Provider", "Version", "INF Package", "Signed" },
                new[] { 270, 105, 165, 130, 125, 80 });

            _lvVendorLinks = CreateListView(
                new[] { "Essential Driver Category", "Vendor", "Official Download Portal (Double-Click to Open)" },
                new[] { 180, 110, 560 });
            _lvVendorLinks.DoubleClick += (s, e) =>
            {
                if (_lvVendorLinks.SelectedItems.Count == 0) return;
                var link = _lvVendorLinks.SelectedItems[0].Tag as DeviceDriverHelper.VendorDriverLink;
                if (link != null && !string.IsNullOrEmpty(link.Url)) LaunchProcess(link.Url, "");
            };

            foreach (var link in DeviceDriverHelper.GetEssentialDriverLinks())
            {
                var item = new ListViewItem(link.Category) { Tag = link };
                item.SubItems.Add(link.Vendor);
                item.SubItems.Add(link.Title + "  [" + link.Url + "]");
                _lvVendorLinks.Items.Add(item);
            }

            _drvLogBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Font = Typography.GetMono(8.5f, FontStyle.Regular),
                BorderStyle = BorderStyle.FixedSingle,
                Text = "Ready. Use 'Backup All Drivers' to export 3rd-party drivers with pnputil, or double-click a vendor link above for Audio/Wi-Fi/LAN/GPU drivers."
            };

            root.Controls.Add(bar, 0, 0);
            root.Controls.Add(_lvDrivers, 0, 1);
            root.Controls.Add(_lvVendorLinks, 0, 2);
            root.Controls.Add(_drvLogBox, 0, 3);
            page.Controls.Add(root);
            return page;
        }

        TabPage BuildWifiTab()
        {
            var page = new TabPage("Wi-Fi Passwords & Backup");
            var layout = MakeTwoRowLayout(44);

            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            _refreshWifiBtn = MakeBtn("Refresh Profiles", 135, () => LoadWifiTab());
            _backupWifiBtn = MakeBtn("Backup All Wi-Fi (XML)", 170, () => BackupWifiProfilesAsync());
            _restoreWifiBtn = MakeBtn("Restore Wi-Fi XML", 150, () => RestoreWifiProfileAsync());
            _showPassChk = new CheckBox
            {
                Text = "Reveal Saved Wi-Fi Passwords",
                AutoSize = true,
                Checked = false,
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(Draw.SI(12), Draw.SI(7), 0, 0)
            };
            _showPassChk.CheckedChanged += (s, e) => RenderWifiTable();

            bar.Controls.AddRange(new Control[] { _refreshWifiBtn, _backupWifiBtn, _restoreWifiBtn, _showPassChk });

            _lvWifi = CreateListView(
                new[] { "Wi-Fi Network (SSID)", "Authentication", "Security Key / Password" },
                new[] { 310, 220, 320 });

            layout.Controls.Add(bar, 0, 0);
            layout.Controls.Add(_lvWifi, 0, 1);
            page.Controls.Add(layout);
            return page;
        }

        TabPage BuildHealthTab()
        {
            var page = new TabPage("System Health & Admin Tools");
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(0, Draw.SI(6), 0, 0)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(42)));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 62f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 38f));

            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
            _refreshHealthBtn = MakeBtn("Run Health Check", 150, () => LoadHealthTab());
            bar.Controls.Add(_refreshHealthBtn);

            _lvHealth = CreateListView(
                new[] { "Component / Area", "Status", "Health Summary", "Details" },
                new[] { 180, 95, 340, 310 });

            _toolsFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoScroll = true,
                Padding = new Padding(Draw.SI(6), Draw.SI(8), Draw.SI(6), Draw.SI(6))
            };

            AddAdminShortcut("Device Manager", "devmgmt.msc", "");
            AddAdminShortcut("Services", "services.msc", "");
            AddAdminShortcut("Event Viewer", "eventvwr.msc", "");
            AddAdminShortcut("Resource Monitor", "resmon.exe", "");
            AddAdminShortcut("System Info", "msinfo32.exe", "");
            AddAdminShortcut("DirectX Diag", "dxdiag.exe", "");
            AddAdminShortcut("Network Adapters", "ncpa.cpl", "");
            AddAdminShortcut("Programs & Features", "appwiz.cpl", "");
            AddAdminShortcut("Group Policy", "gpedit.msc", "");
            AddAdminShortcut("Run SFC /scannow", "cmd.exe", "/k sfc /scannow");
            AddAdminShortcut("Run DISM RestoreHealth", "cmd.exe", "/k DISM /Online /Cleanup-Image /RestoreHealth");
            AddAdminShortcut("Reset Winsock & IP", "cmd.exe", "/k netsh winsock reset && netsh int ip reset");

            root.Controls.Add(bar, 0, 0);
            root.Controls.Add(_lvHealth, 0, 1);
            root.Controls.Add(_toolsFlow, 0, 2);
            page.Controls.Add(root);
            return page;
        }

        void AddAdminShortcut(string label, string exe, string args)
        {
            var btn = MakeBtn(label, 172, () => LaunchProcess(exe, args));
            btn.Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(8));
            _toolButtons.Add(btn);
            _toolsFlow.Controls.Add(btn);
        }

        TableLayoutPanel MakeTwoRowLayout(int topHeight)
        {
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(0, Draw.SI(6), 0, 0)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(topHeight)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            return layout;
        }

        FluentButton MakeBtn(string text, int width, Action onClick)
        {
            var btn = new FluentButton
            {
                Text = text,
                Width = Draw.SI(width),
                Height = Draw.SI(31),
                Margin = new Padding(0, 0, Draw.SI(8), 0)
            };
            btn.Click += (s, e) => onClick();
            return btn;
        }

        BufferedListView CreateListView(string[] headers, int[] widths)
        {
            var lv = new BufferedListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                HideSelection = false,
                OwnerDraw = true,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Typography.Get(10F, Typography.Weight.Regular)
            };
            for (int i = 0; i < headers.Length; i++) lv.Columns.Add(headers[i], Draw.SI(widths[i]));
            lv.Resize += (s, e) => StretchLastColumn(lv);
            lv.HandleCreated += (s, e) => StretchLastColumn(lv);
            lv.DrawColumnHeader += DrawHeader;
            lv.DrawItem += (s, e) => { };
            lv.DrawSubItem += DrawSubItem;
            return lv;
        }

        static void StretchLastColumn(ListView lv)
        {
            if (lv.Columns.Count == 0 || lv.ClientSize.Width <= 0) return;
            int used = 0;
            for (int i = 0; i < lv.Columns.Count - 1; i++) used += lv.Columns[i].Width;
            int last = lv.ClientSize.Width - used - SystemInformation.VerticalScrollBarWidth;
            if (last > Draw.SI(80)) lv.Columns[lv.Columns.Count - 1].Width = last;
        }

        void DrawHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            Palette p = ThemeManager.Current;
            using (SolidBrush bg = new SolidBrush(p.Layer2))
            using (Pen line = new Pen(p.Stroke))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
                e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            }
            Rectangle r = new Rectangle(e.Bounds.X + Draw.SI(8), e.Bounds.Y, Math.Max(0, e.Bounds.Width - Draw.SI(10)), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, Typography.Get(9.5f, Typography.Weight.Semibold), r, p.TextSecondary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        void DrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            Palette p = ThemeManager.Current;
            Color bg = e.Item.Selected ? p.Selection : (e.ItemIndex % 2 == 0 ? p.Layer1 : p.WindowBg);
            using (SolidBrush b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, e.Bounds);

            string text = e.SubItem.Text ?? string.Empty;
            Color fg = p.TextPrimary;
            if (text.StartsWith("OK", StringComparison.OrdinalIgnoreCase)) fg = Color.FromArgb(34, 197, 94);
            else if (text.StartsWith("Error", StringComparison.OrdinalIgnoreCase)) fg = Color.FromArgb(248, 113, 113);
            else if (text.StartsWith("Warning", StringComparison.OrdinalIgnoreCase) || text.StartsWith("Disabled", StringComparison.OrdinalIgnoreCase)) fg = Color.FromArgb(245, 158, 11);

            Rectangle r = new Rectangle(e.Bounds.X + Draw.SI(8), e.Bounds.Y, Math.Max(0, e.Bounds.Width - Draw.SI(10)), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, text,
                e.ColumnIndex == 0 ? Typography.Get(10F, Typography.Weight.Semibold) : Typography.Get(10F, Typography.Weight.Regular),
                r, fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        void LoadDevicesTab()
        {
            var devices = DeviceDriverHelper.GetPnpDevices(_errorsOnlyChk.Checked);
            _lvDevices.BeginUpdate();
            _lvDevices.Items.Clear();
            foreach (var d in devices)
            {
                var item = new ListViewItem(d.Name);
                item.SubItems.Add(d.DeviceClass);
                item.SubItems.Add(d.StatusText);
                item.SubItems.Add(d.Manufacturer);
                item.SubItems.Add(d.DeviceId);
                _lvDevices.Items.Add(item);
            }
            _lvDevices.EndUpdate();
        }

        async void RunScanHardwareAsync()
        {
            _scanHwBtn.Enabled = false;
            try
            {
                await DeviceDriverHelper.RunProcessAsync("pnputil.exe", "/scan-devices");
                if (!IsDisposed) LoadDevicesTab();
            }
            finally
            {
                if (!IsDisposed) _scanHwBtn.Enabled = true;
            }
        }

        void LoadDriversTab()
        {
            var drivers = DeviceDriverHelper.GetThirdPartyDrivers();
            _lvDrivers.BeginUpdate();
            _lvDrivers.Items.Clear();
            foreach (var d in drivers)
            {
                var item = new ListViewItem(d.DeviceName) { Tag = d };
                item.SubItems.Add(d.DeviceClass);
                item.SubItems.Add(d.Provider);
                item.SubItems.Add(d.Version);
                item.SubItems.Add(d.InfName);
                item.SubItems.Add(d.IsSigned ? "OK" : "Warning (Unsigned)");
                _lvDrivers.Items.Add(item);
            }
            _lvDrivers.EndUpdate();
        }

        async void BackupDriversAsync()
        {
            using (var fbd = new FolderBrowserDialog { Description = "Select destination folder to export all 3rd-party Windows drivers" })
            {
                if (fbd.ShowDialog(this) != DialogResult.OK) return;
                string outDir = Path.Combine(fbd.SelectedPath, "DriverBackup_" + Environment.MachineName + "_" + DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
                Directory.CreateDirectory(outDir);

                _backupDrvBtn.Enabled = false;
                _drvLogBox.Text = "Exporting drivers to " + outDir + " via pnputil /export-driver * ...";
                try
                {
                    string result = await DeviceDriverHelper.RunProcessAsync("pnputil.exe", "/export-driver * \"" + outDir + "\"");
                    if (!IsDisposed) _drvLogBox.Text = result;
                }
                finally
                {
                    if (!IsDisposed) _backupDrvBtn.Enabled = true;
                }
            }
        }

        async void InstallDriversFromFolderAsync()
        {
            using (var fbd = new FolderBrowserDialog { Description = "Select folder containing .inf driver packages to install" })
            {
                if (fbd.ShowDialog(this) != DialogResult.OK) return;
                _installDrvBtn.Enabled = false;
                _drvLogBox.Text = "Installing .inf drivers from " + fbd.SelectedPath + " ...";
                try
                {
                    string result = await DeviceDriverHelper.RunProcessAsync("pnputil.exe", "/add-driver \"" + fbd.SelectedPath + "\\*.inf\" /subdirs /install");
                    if (!IsDisposed)
                    {
                        _drvLogBox.Text = result;
                        LoadDriversTab();
                    }
                }
                finally
                {
                    if (!IsDisposed) _installDrvBtn.Enabled = true;
                }
            }
        }

        async void RemoveSelectedDriverAsync()
        {
            if (_lvDrivers.SelectedItems.Count == 0)
            {
                FluentMessageBox.Show(this, "Select an oemXX.inf 3rd-party driver row first.", "Remove Driver", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var drv = _lvDrivers.SelectedItems[0].Tag as DeviceDriverHelper.DriverInfo;
            if (drv == null || !drv.InfName.StartsWith("oem", StringComparison.OrdinalIgnoreCase))
            {
                FluentMessageBox.Show(this, "Only 3rd-party OEM packages (oem*.inf) can be safely removed here.", "Remove Driver", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (FluentMessageBox.Show(this, "Remove driver package '" + drv.InfName + "' (" + drv.DeviceName + ")?", "Confirm Remove Driver", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            _removeDrvBtn.Enabled = false;
            try
            {
                string result = await DeviceDriverHelper.RunProcessAsync("pnputil.exe", "/delete-driver " + drv.InfName + " /uninstall");
                if (!IsDisposed)
                {
                    _drvLogBox.Text = result;
                    LoadDriversTab();
                }
            }
            finally
            {
                if (!IsDisposed) _removeDrvBtn.Enabled = true;
            }
        }

        void LoadWifiTab()
        {
            _cachedWifi = DeviceDriverHelper.GetSavedWifiProfiles();
            RenderWifiTable();
        }

        void RenderWifiTable()
        {
            bool reveal = _showPassChk.Checked;
            _lvWifi.BeginUpdate();
            _lvWifi.Items.Clear();
            foreach (var w in _cachedWifi)
            {
                var item = new ListViewItem(w.Ssid);
                item.SubItems.Add(w.Authentication);
                item.SubItems.Add(reveal || w.Password.StartsWith("(", StringComparison.Ordinal) ? w.Password : "••••••••••••");
                _lvWifi.Items.Add(item);
            }
            _lvWifi.EndUpdate();
        }

        async void BackupWifiProfilesAsync()
        {
            using (var fbd = new FolderBrowserDialog { Description = "Select folder to export Wi-Fi profiles (XML with keys)" })
            {
                if (fbd.ShowDialog(this) != DialogResult.OK) return;
                string outDir = Path.Combine(fbd.SelectedPath, "WiFiBackup_" + Environment.MachineName);
                Directory.CreateDirectory(outDir);

                string result = await DeviceDriverHelper.RunProcessAsync("netsh", "wlan export profile folder=\"" + outDir + "\" key=clear");
                if (!IsDisposed)
                {
                    FluentMessageBox.Show(this, "Wi-Fi profiles exported to:\n" + outDir + "\n\nStore securely (contains plain-text Wi-Fi keys).\n\n" + result, "Wi-Fi Backup", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        async void RestoreWifiProfileAsync()
        {
            using (var ofd = new OpenFileDialog { Filter = "Wi-Fi Profile XML (*.xml)|*.xml", Title = "Select Wi-Fi Profile XML to Restore" })
            {
                if (ofd.ShowDialog(this) != DialogResult.OK) return;
                string result = await DeviceDriverHelper.RunProcessAsync("netsh", "wlan add profile filename=\"" + ofd.FileName + "\"");
                if (!IsDisposed)
                {
                    LoadWifiTab();
                    FluentMessageBox.Show(this, result, "Restore Wi-Fi Profile", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        void LoadHealthTab()
        {
            var alerts = DeviceDriverHelper.CollectSystemHealthAlerts();
            _lvHealth.BeginUpdate();
            _lvHealth.Items.Clear();
            foreach (var a in alerts)
            {
                var item = new ListViewItem(a.Area);
                item.SubItems.Add(a.Severity);
                item.SubItems.Add(a.Summary);
                item.SubItems.Add(a.Details);
                _lvHealth.Items.Add(item);
            }
            _lvHealth.EndUpdate();
        }

        static void LaunchProcess(string target, string args)
        {
            try
            {
                Process.Start(new ProcessStartInfo(target, args) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Logger.LogError("DeviceDriverPanel.LaunchProcess", ex.Message, ex.StackTrace);
            }
        }

        public void ApplyTheme(Palette palette)
        {
            BackColor = palette.WindowBg;
            ForeColor = palette.TextPrimary;

            _tabs.ApplyTheme(palette);
            foreach (TabPage tp in new[] { _tabDevices, _tabDrivers, _tabWifi, _tabHealth })
            {
                tp.BackColor = palette.WindowBg;
                tp.ForeColor = palette.TextPrimary;
            }

            _errorsOnlyChk.ForeColor = palette.TextPrimary;
            _showPassChk.ForeColor = palette.TextPrimary;
            _drvLogBox.BackColor = palette.InputFill;
            _drvLogBox.ForeColor = palette.TextSecondary;

            foreach (var lv in new[] { _lvDevices, _lvDrivers, _lvVendorLinks, _lvWifi, _lvHealth })
            {
                lv.BackColor = palette.Layer1;
                lv.ForeColor = palette.TextPrimary;
                ThemeManager.ThemeScrollbars(lv);
                lv.Invalidate();
            }

            foreach (var btn in new[] { _refreshDevBtn, _scanHwBtn, _openDevMgmtBtn, _refreshDrvBtn, _backupDrvBtn, _installDrvBtn, _removeDrvBtn, _refreshWifiBtn, _backupWifiBtn, _restoreWifiBtn, _refreshHealthBtn })
            {
                btn.ApplyTheme(palette);
            }
            foreach (var btn in _toolButtons) btn.ApplyTheme(palette);

            Invalidate();
        }
    }
}
