using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Device Management, Driver Backup/Install, Wi-Fi Password Backup &amp; System Health Panel.
    /// R3: per-device driver status/version/provider/date, official-link +
    /// Microsoft Catalog search, Authenticode-verified installer run (only
    /// after signature display + explicit confirmation + restore-point
    /// prompt), remove/rollback guidance, and encrypted Wi-Fi export/import
    /// (passwords opt-in only). Logic: DriverInstallHelper /
    /// WifiEncryptedExportHelper; this file is UI wiring only.
    /// </summary>
    public sealed class DeviceDriverPanel : UserControl, IThemeable {
        /// <summary>Deep-link request to an existing workspace
        /// (MainForm maps the key; no new top-level tab).</summary>
        internal event Func<string, bool> NavigateRequested;

        internal void ShowDriversTab()
        {
            if (_tabs != null && _tabDrivers != null)
                _tabs.SelectedTab = _tabDrivers;
        }

        TabPage _tabPrinter;

        // Printer & Print Spooler (1.1) lives here as a sub-tab of
        // Devices & Drivers. MainForm owns the lazy placeholder
        // page; this panel only hosts and selects it.
        internal void AddPrinterTab(TabPage page)
        {
            if (page == null || _tabs == null || _tabPrinter != null)
                return;
            _tabPrinter = page;
            _tabs.TabPages.Add(page);
        }

        internal void ShowPrinterTab()
        {
            if (_tabs != null && _tabPrinter != null &&
                _tabs.TabPages.Contains(_tabPrinter))
                _tabs.SelectedTab = _tabPrinter;
        }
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
        FluentButton _catalogBtn, _vendorBtn, _guidanceBtn, _rollbackBtn;
        FluentButton _verifyInstallerBtn, _runInstallerBtn;
        DriverInstallHelper.AuthenticodeResult _lastVerifiedInstaller;
        BufferedListView _lvDrivers;
        BufferedListView _lvVendorLinks;
        TextBox _drvLogBox;

        // Tab 3: Wi-Fi Profiles & Passwords
        CheckBox _showPassChk;
        CheckBox _wifiIncludePassChk, _wifiDpapiChk;
        FluentButton _refreshWifiBtn, _backupWifiBtn, _restoreWifiBtn;
        FluentButton _exportEncWifiBtn, _importEncWifiBtn;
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
                // Page references, not indices: the workspace About
                // tab is injected first into this strip, shifting
                // indices; About itself loads nothing.
                TabPage opened = _tabs.SelectedTab;
                if (opened == _tabDevices) LoadDevicesTab();
                else if (opened == _tabDrivers) LoadDriversTab();
                else if (opened == _tabWifi) LoadWifiTab();
                else if (opened == _tabHealth) LoadHealthTab();
            };
            Controls.Add(_tabs);
        }

        TabPage BuildDevicesTab()
        {
            var page = new TabPage(I18n.T("Device Health (PnP)"));
            var layout = MakeTwoRowLayout(44);

            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = true }; // wrap to next row, never clip two-line buttons
            _refreshDevBtn = MakeBtn("Refresh Devices", 135, () => LoadDevicesTab());
            _scanHwBtn = MakeBtn("Scan Hardware Changes", 170, () => RunScanHardwareAsync());
            _openDevMgmtBtn = MakeBtn("Open Device Manager", 160, () => LaunchProcess("devmgmt.msc", ""));
            _errorsOnlyChk = new CheckBox
            {
                Text = I18n.T("Show Errors / Warnings Only"),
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
            var page = new TabPage(I18n.T("Driver Backup & Install"));
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(0, Draw.SI(6), 0, 0)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // wrapping driver button bar, never clipped
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 58f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 42f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(88)));

            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = true };
            _refreshDrvBtn = MakeBtn("Refresh Drivers", 130, () => LoadDriversTab());
            _backupDrvBtn = MakeBtn("Backup All Drivers", 150, () => BackupDriversAsync());
            _installDrvBtn = MakeBtn("Install from Folder (.inf)", 175, () => InstallDriversFromFolderAsync());
            _removeDrvBtn = MakeBtn("Remove Selected OEM", 165, () => RemoveSelectedDriverAsync());
            _catalogBtn = MakeBtn("Microsoft Catalog Search", 185, () => OpenCatalogSearch());
            _vendorBtn = MakeBtn("Official Vendor Page", 170, () => OpenVendorPage());
            _guidanceBtn = MakeBtn("Install Guidance", 140, () => ShowDriverGuidance(false));
            _rollbackBtn = MakeBtn("Rollback Guidance", 150, () => ShowDriverGuidance(true));
            _verifyInstallerBtn = MakeBtn("Verify Downloaded Installer", 205, () => VerifyInstaller());
            _runInstallerBtn = MakeBtn("Run Verified Installer", 180, () => RunVerifiedInstaller());
            _runInstallerBtn.Enabled = false;
            bar.Controls.AddRange(new Control[] { _refreshDrvBtn, _backupDrvBtn, _installDrvBtn, _removeDrvBtn, _catalogBtn, _vendorBtn, _guidanceBtn, _rollbackBtn, _verifyInstallerBtn, _runInstallerBtn });

            _lvDrivers = CreateListView(
                new[] { "Device Name", "Class", "Status", "Provider", "Version", "Driver Date", "INF Package", "Signed" },
                new[] { 250, 90, 170, 150, 115, 95, 105, 80 });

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
                Text = I18n.T("Ready. No drivers are bundled (size/licence unverified): use official vendor links or Microsoft Catalog search, verify the downloaded installer signature here, and only then run it. Backup first; a restore-point prompt appears before install/remove.")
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
            var page = new TabPage(I18n.T("Wi-Fi Passwords & Backup"));
            var layout = MakeTwoRowLayout(82);

            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = true };
            _refreshWifiBtn = MakeBtn("Refresh Profiles", 135, () => LoadWifiTab());
            _exportEncWifiBtn = MakeBtn("Export Encrypted Wi-Fi", 185, () => ExportEncryptedWifi());
            _importEncWifiBtn = MakeBtn("Import Encrypted Wi-Fi", 185, () => ImportEncryptedWifi());
            _backupWifiBtn = MakeBtn("Backup Plaintext XML (legacy)", 215, () => BackupWifiProfilesAsync());
            _restoreWifiBtn = MakeBtn("Restore Wi-Fi XML", 150, () => RestoreWifiProfileAsync());
            _wifiIncludePassChk = new CheckBox
            {
                Text = I18n.T("Include passwords in encrypted export (opt-in)"),
                AutoSize = true,
                Checked = false,
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(Draw.SI(12), Draw.SI(7), 0, 0)
            };
            _wifiDpapiChk = new CheckBox
            {
                Text = I18n.T("DPAPI instead of passphrase (same PC/user only)"),
                AutoSize = true,
                Checked = false,
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(Draw.SI(12), Draw.SI(7), 0, 0)
            };
            _showPassChk = new CheckBox
            {
                Text = I18n.T("Reveal Saved Wi-Fi Passwords"),
                AutoSize = true,
                Checked = false,
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(Draw.SI(12), Draw.SI(7), 0, 0)
            };
            _showPassChk.CheckedChanged += (s, e) => RenderWifiTable();

            bar.Controls.AddRange(new Control[] { _refreshWifiBtn, _exportEncWifiBtn, _importEncWifiBtn, _backupWifiBtn, _restoreWifiBtn, _showPassChk, _wifiIncludePassChk, _wifiDpapiChk });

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
            var page = new TabPage(I18n.T("System Health & Admin Tools"));
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(0, Draw.SI(6), 0, 0)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // toolbar auto-height, never clipped
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 62f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 38f));

            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = true };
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

            // Admin tools start with the safety net: jump to the
            // existing History & Recovery > System Restore Points
            // workspace (canonical home), never a duplicate panel.
            var restoreBtn = MakeBtn("Create Restore Point…", 215, () =>
            {
                Func<string, bool> handler = NavigateRequested;
                if (handler == null || !handler("restore"))
                    LaunchProcess("SystemPropertiesProtection.exe", "");
            });
            restoreBtn.Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(8));
            _toolButtons.Add(restoreBtn);
            _toolsFlow.Controls.Add(restoreBtn);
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
            // Auto-height toolbar row (topHeight kept only as the
            // caller's historical minimum hint): a fixed 44px row
            // clipped the two-line "Scan Hardware Changes" / "Open
            // Device Manager" buttons; the wrapping bar now grows.
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            return layout;
        }

        FluentButton MakeBtn(string text, int width, Action onClick)
        {
            Font font = Typography.Get(10f, Typography.Weight.Semibold);
            Size size = PanelUi.MeasuredButtonSize(text, font, width, 34);
            var btn = new FluentButton
            {
                Text = text,
                Width = size.Width,
                Height = size.Height,
                Font = font,
                Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(4))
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
            int[] baseWidths = new int[widths.Length];
            for (int i = 0; i < headers.Length; i++) { baseWidths[i] = Draw.SI(widths[i]); lv.Columns.Add(headers[i], baseWidths[i]); }
            lv.Tag = baseWidths;
            lv.Resize += (s, e) => PanelUi.FitColumns(lv);
            lv.HandleCreated += (s, e) => PanelUi.FitColumns(lv);
            lv.DrawColumnHeader += DrawHeader;
            lv.DrawItem += (s, e) => { };
            lv.DrawSubItem += DrawSubItem;
            return lv;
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
            var drivers = DriverInstallHelper.GetDeviceDriverStatuses();
            _lvDrivers.BeginUpdate();
            _lvDrivers.Items.Clear();
            foreach (var d in drivers)
            {
                var item = new ListViewItem(d.DeviceName) { Tag = d };
                item.SubItems.Add(d.DeviceClass);
                item.SubItems.Add(d.StatusText);
                item.SubItems.Add(d.Provider);
                item.SubItems.Add(d.Version);
                item.SubItems.Add(d.DriverDate);
                item.SubItems.Add(d.InfName);
                item.SubItems.Add(d.IsSigned ? "OK" : "Warning (Unsigned/unknown)");
                _lvDrivers.Items.Add(item);
            }
            _lvDrivers.EndUpdate();
        }

        DriverInstallHelper.DeviceDriverStatus SelectedDriver()
        {
            if (_lvDrivers.SelectedItems.Count == 0) return null;
            return _lvDrivers.SelectedItems[0].Tag as DriverInstallHelper.DeviceDriverStatus;
        }

        void OpenCatalogSearch()
        {
            var row = SelectedDriver();
            string term = row != null ? row.HardwareSearchTerm : string.Empty;
            LaunchProcess(DriverInstallHelper.MicrosoftCatalogSearchUrl(term), "");
            _drvLogBox.Text = "Opened Microsoft Update Catalog search" +
                (term.Length > 0 ? " for " + term : string.Empty) +
                ". Match Windows version + architecture (usually x64) and classification Drivers before downloading. " +
                "Downloaded .cab packages can be extracted and installed via 'Install from Folder (.inf)' after backup.";
        }

        void OpenVendorPage()
        {
            var row = SelectedDriver();
            string url = row != null
                ? DriverInstallHelper.OfficialVendorUrl(row.Provider, row.DeviceName)
                : null;
            if (url == null)
            {
                _drvLogBox.Text = I18n.T("No Intel/AMD/NVIDIA/Realtek match for the selected device. " +
                    "Use Microsoft Catalog Search, Windows Update optional driver updates, or the PC maker's official support page for this exact model.");
                return;
            }
            LaunchProcess(url, "");
            _drvLogBox.Text = "Opened official vendor page: " + url +
                " - pick the exact device model there; no deep download link is guessed by this app.";
        }

        void ShowDriverGuidance(bool rollback)
        {
            var row = SelectedDriver();
            _drvLogBox.Text = rollback
                ? DriverInstallHelper.RollbackGuidance(row)
                : DriverInstallHelper.InstallGuidance(row);
        }

        // Returns false only when the user cancels. Yes = create a verified
        // restore point first; No = explicit continue without one.
        bool PromptRestorePoint(string action)
        {
            DialogResult choice = FluentMessageBox.Show(this,
                "Before " + action + ", create a System Restore Point?\n\n" +
                "Yes = create and verify one now (recommended).\n" +
                "No = continue without one (your explicit choice).\n" +
                "Cancel = do nothing.\n\n" +
                "Restore points roll back system files/registry/drivers, not personal files.",
                "Restore Point First", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
            if (choice == DialogResult.Cancel) return false;
            if (choice == DialogResult.No) return true;
            string message;
            bool ok = TweakUndoHelper.CreateRestorePointVerified(
                "Before " + action, out message);
            _drvLogBox.Text = message;
            if (ok) return true;
            return FluentMessageBox.Show(this,
                "Restore point was not created/verified:\n" + message +
                "\n\nContinue " + action + " without one?",
                "Restore Point Failed", MessageBoxButtons.YesNo, MessageBoxIcon.Warning)
                == DialogResult.Yes;
        }

        void VerifyInstaller()
        {
            using (var ofd = new OpenFileDialog
            {
                Filter = "Driver installer (*.exe;*.msi;*.cab)|*.exe;*.msi;*.cab|All files (*.*)|*.*",
                Title = "Select the downloaded driver installer to verify (it will NOT run)"
            })
            {
                if (ofd.ShowDialog(this) != DialogResult.OK) return;
                _lastVerifiedInstaller = DriverInstallHelper.VerifyAuthenticode(ofd.FileName);
                _drvLogBox.Text = _lastVerifiedInstaller.Describe();
                _runInstallerBtn.Enabled = _lastVerifiedInstaller.WinVerifyTrustOk;
                AuditChainHelper.Append("DriverInstallerVerify",
                    "file=" + Path.GetFileName(ofd.FileName) +
                    " trusted=" + (_lastVerifiedInstaller.WinVerifyTrustOk ? "yes" : "no") +
                    " sha256=" + _lastVerifiedInstaller.Sha256Hex);
                if (!_lastVerifiedInstaller.WinVerifyTrustOk)
                {
                    FluentMessageBox.Show(this,
                        "Windows does not trust this installer, so 'Run Verified Installer' stays disabled.\n\n" +
                        _lastVerifiedInstaller.Describe(),
                        "Installer Not Trusted", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        void RunVerifiedInstaller()
        {
            if (_lastVerifiedInstaller == null) return;
            // Re-verify immediately before running so a swapped file cannot
            // ride on an earlier check.
            var fresh = DriverInstallHelper.VerifyAuthenticode(_lastVerifiedInstaller.FilePath);
            _lastVerifiedInstaller = fresh;
            _drvLogBox.Text = fresh.Describe();
            if (!fresh.WinVerifyTrustOk)
            {
                _runInstallerBtn.Enabled = false;
                FluentMessageBox.Show(this,
                    "Re-verification failed; the installer will not be run.\n\n" + fresh.Describe(),
                    "Installer Not Trusted", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (FluentMessageBox.Show(this,
                    "Run this installer now? Confirm the signer is the expected vendor and the package matches this device/OS.\n\n" +
                    fresh.Describe(),
                    "Confirm Run Driver Installer", MessageBoxButtons.YesNo, MessageBoxIcon.Warning)
                != DialogResult.Yes)
                return;
            if (!PromptRestorePoint("running the driver installer")) return;
            try
            {
                Process.Start(new ProcessStartInfo(fresh.FilePath) { UseShellExecute = true });
                AuditChainHelper.Append("DriverInstallerRun",
                    "file=" + Path.GetFileName(fresh.FilePath) +
                    " sha256=" + fresh.Sha256Hex + " signer=" + fresh.SignerSubject);
                _drvLogBox.Text = I18n.T("Installer started after signature display, explicit confirmation, and restore-point prompt. " +
                    "Restart if asked, then Refresh Drivers and verify version/date/status.");
            }
            catch (Exception ex)
            {
                _drvLogBox.Text = "Could not start installer: " + ex.Message;
            }
        }

        async void BackupDriversAsync()
        {
            using (var fbd = new FolderBrowserDialog { Description = I18n.T("Select destination folder to export all 3rd-party Windows drivers") })
            {
                if (fbd.ShowDialog(this) != DialogResult.OK) return;
                string outDir = Path.Combine(fbd.SelectedPath, "DriverBackup_" + Environment.MachineName + "_" + DateTime.Now.ToString("yyyyMMdd_HHmm", CultureInfo.InvariantCulture));
                string exportArgs = DriverBackupHelper.ExportArguments(outDir);
                if (exportArgs == null)
                {
                    _drvLogBox.Text = I18n.T("Folder path cannot be quoted safely; nothing was exported.");
                    return;
                }
                if (FluentMessageBox.Show(this,
                        I18n.T("Export all third-party driver packages with the standard Windows tool (pnputil /export-driver *) to:") +
                        "\r\n\r\n" + outDir +
                        "\r\n\r\n" + I18n.T("No third-party driver packs are downloaded or bundled. Keep the backup off this machine before reinstalling Windows."),
                        I18n.T("Confirm Driver Backup"),
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;
                Directory.CreateDirectory(outDir);

                _backupDrvBtn.Enabled = false;
                _drvLogBox.Text = I18n.T("Exporting drivers via pnputil /export-driver * to ") + outDir + " ...";
                try
                {
                    string result = await DeviceDriverHelper.RunProcessAsync("pnputil.exe", exportArgs);
                    List<InfPackagePreview> packages =
                        await Task.Run(() => DriverBackupHelper.ScanInfPackages(outDir));
                    int fileCount; long totalBytes;
                    DriverBackupHelper.SummarizeFolder(outDir, out fileCount, out totalBytes);
                    string manifest = DriverBackupHelper.BuildManifestText(packages,
                        DateTime.UtcNow, Environment.MachineName, fileCount, totalBytes);
                    try
                    {
                        File.WriteAllText(Path.Combine(outDir, "DriverBackupManifest.txt"),
                            manifest, new UTF8Encoding(true));
                    }
                    catch { /* manifest is best-effort; export result stands */ }
                    AuditChainHelper.Append("DriverBackup",
                        "packages=" + packages.Count + " files=" + fileCount +
                        " bytes=" + totalBytes);
                    if (!IsDisposed)
                        _drvLogBox.Text = result + "\r\n\r\n" + manifest;
                }
                finally
                {
                    if (!IsDisposed) _backupDrvBtn.Enabled = true;
                }
            }
        }

        async void InstallDriversFromFolderAsync()
        {
            using (var fbd = new FolderBrowserDialog { Description = I18n.T("Select folder containing .inf driver packages to install") })
            {
                if (fbd.ShowDialog(this) != DialogResult.OK) return;
                // Preview first: list every INF package that would be
                // installed, and stop when there is nothing to restore.
                _drvLogBox.Text = I18n.T("Scanning folder for .inf driver packages (preview only, nothing is installed yet)...");
                string folder = fbd.SelectedPath;
                List<InfPackagePreview> packages =
                    await Task.Run(() => DriverBackupHelper.ScanInfPackages(folder));
                string preview = DriverBackupHelper.PreviewText(packages, 25);
                _drvLogBox.Text = preview;
                if (packages.Count == 0)
                {
                    FluentMessageBox.Show(this,
                        I18n.T("No .inf driver packages were found in that folder, so nothing was installed."),
                        I18n.T("Restore Drivers"), MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }
                if (FluentMessageBox.Show(this,
                        I18n.T("Install these driver packages with the standard Windows tool (pnputil /add-driver /subdirs /install)?") +
                        "\r\n\r\n" + preview +
                        "\r\n\r\n" + I18n.T("Only restore packages from a backup you trust, matching this Windows version and architecture. Old drivers can break newer Windows."),
                        I18n.T("Confirm Driver Restore"),
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    return;
                if (!PromptRestorePoint("installing INF driver packages")) return;
                string addArgs = DriverBackupHelper.AddArguments(folder);
                if (addArgs == null)
                {
                    _drvLogBox.Text = I18n.T("Folder path cannot be quoted safely; nothing was installed.");
                    return;
                }
                _installDrvBtn.Enabled = false;
                _drvLogBox.Text = I18n.T("Installing .inf drivers from ") + folder + " ...";
                try
                {
                    string result = await DeviceDriverHelper.RunProcessAsync("pnputil.exe", addArgs);
                    AuditChainHelper.Append("DriverInfInstall",
                        "packages=" + packages.Count +
                        " folder install attempted via pnputil /add-driver /subdirs /install");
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
            var drv = SelectedDriver();
            if (drv == null)
            {
                FluentMessageBox.Show(this, "Select a device/driver row first.", "Remove Driver", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string deleteArgs = DriverInstallHelper.DeleteDriverArguments(drv.InfName);
            if (deleteArgs == null)
            {
                FluentMessageBox.Show(this,
                    "Only 3rd-party OEM packages (oem*.inf) can be removed here. Selected INF: " + drv.InfName +
                    "\n\nSee Rollback Guidance for Device Manager rollback/uninstall instead.",
                    "Remove Driver", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (FluentMessageBox.Show(this,
                    "Remove driver package '" + drv.InfName + "' (" + drv.DeviceName + ", " +
                    drv.Provider + " " + drv.Version + ")?\n\n" +
                    "Command: pnputil " + deleteArgs + " (no /force is ever used). " +
                    "Make sure a backup/replacement exists first.",
                    "Confirm Remove Driver", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            if (!PromptRestorePoint("removing driver package " + drv.InfName)) return;

            _removeDrvBtn.Enabled = false;
            try
            {
                string result = await DeviceDriverHelper.RunProcessAsync("pnputil.exe", deleteArgs);
                AuditChainHelper.Append("DriverPackageRemove",
                    "inf=" + drv.InfName + " device=" + drv.DeviceName);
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
            if (FluentMessageBox.Show(this,
                    "Legacy plaintext export writes Wi-Fi passwords in clear text (netsh key=clear). " +
                    "Anyone who can read those XML files can join your networks.\n\n" +
                    "Prefer 'Export Encrypted Wi-Fi'. Continue with plaintext anyway?",
                    "Plaintext Wi-Fi Export Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Warning)
                != DialogResult.Yes)
                return;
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

        void ExportEncryptedWifi()
        {
            bool includePasswords = _wifiIncludePassChk.Checked;
            bool useDpapi = _wifiDpapiChk.Checked;
            if (includePasswords && FluentMessageBox.Show(this,
                    "You opted in to including Wi-Fi passwords. They will exist in plaintext only " +
                    "inside the encrypted container (and briefly in a temp folder that is deleted).\n\n" +
                    WifiEncryptedExportHelper.FormatDescription() + "\n\nContinue?",
                    "Include Wi-Fi Passwords?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning)
                != DialogResult.Yes)
                return;

            string passphrase = null;
            if (!useDpapi)
            {
                passphrase = PromptPassphrase("Set export passphrase (min 10 characters)", true);
                if (passphrase == null) return;
            }
            using (var sfd = new SaveFileDialog
            {
                Filter = "Encrypted Wi-Fi export (*.aiowifi)|*.aiowifi|All files (*.*)|*.*",
                FileName = "WiFiProfiles_" + Environment.MachineName + ".aiowifi",
                Title = "Save encrypted Wi-Fi export"
            })
            {
                if (sfd.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string summary = WifiEncryptedExportHelper.ExportEncrypted(
                        sfd.FileName, includePasswords, passphrase);
                    FluentMessageBox.Show(this, summary, "Encrypted Wi-Fi Export",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    FluentMessageBox.Show(this, ex.Message, "Encrypted Wi-Fi Export",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        void ImportEncryptedWifi()
        {
            string sourcePath;
            using (var ofd = new OpenFileDialog
            {
                Filter = "Encrypted Wi-Fi export (*.aiowifi)|*.aiowifi|All files (*.*)|*.*",
                Title = "Select encrypted Wi-Fi export to import"
            })
            {
                if (ofd.ShowDialog(this) != DialogResult.OK) return;
                sourcePath = ofd.FileName;
            }
            string passphrase = null;
            if (!_wifiDpapiChk.Checked)
            {
                passphrase = PromptPassphrase("Enter export passphrase", false);
                if (passphrase == null) return;
            }
            try
            {
                var preview = WifiEncryptedExportHelper.PreviewImport(sourcePath, passphrase);
                var lines = new System.Collections.Generic.List<string>();
                foreach (var profile in preview.Manifest.Profiles)
                    lines.Add("- " + profile.Ssid + " (" + profile.Authentication + ")");
                string question = "Import these Wi-Fi profiles for the current user " +
                    "(netsh wlan add profile ... user=current)?\n\n" +
                    string.Join("\n", lines.ToArray()) +
                    "\n\nPasswords in export: " +
                    (preview.Manifest.IncludePasswords ? "yes" : "no") +
                    "\nExisting profiles with the same name may be overwritten by Windows.";
                if (FluentMessageBox.Show(this, question, "Confirm Wi-Fi Import",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    return;
                string summary = WifiEncryptedExportHelper.ImportPreviewed(preview);
                LoadWifiTab();
                FluentMessageBox.Show(this, summary, "Encrypted Wi-Fi Import",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                FluentMessageBox.Show(this, ex.Message, "Encrypted Wi-Fi Import",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // Modal passphrase prompt. Returns null on cancel. The passphrase is
        // never logged, audited, or stored.
        string PromptPassphrase(string title, bool confirm)
        {
            using (var form = new Form
            {
                Text = title,
                Width = Draw.SI(440),
                Height = Draw.SI(confirm ? 230 : 190),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false
            })
            {
                var label = new Label
                {
                    Text = confirm
                        ? "Passphrase (min 10 characters). There is no recovery if you lose it."
                        : "Passphrase for this export file:",
                    Left = Draw.SI(14), Top = Draw.SI(14), Width = Draw.SI(400),
                    Font = Typography.Get(9.5f, Typography.Weight.Regular)
                };
                var box = new TextBox
                {
                    Left = Draw.SI(14), Top = Draw.SI(44), Width = Draw.SI(400),
                    UseSystemPasswordChar = true
                };
                var confirmBox = new TextBox
                {
                    Left = Draw.SI(14), Top = Draw.SI(82), Width = Draw.SI(400),
                    UseSystemPasswordChar = true,
                    Visible = confirm
                };
                var ok = new Button
                {
                    Text = "OK", DialogResult = DialogResult.OK,
                    Left = Draw.SI(238), Top = Draw.SI(confirm ? 128 : 92),
                    Width = Draw.SI(84), Height = Draw.SI(30)
                };
                var cancel = new Button
                {
                    Text = I18n.T("Cancel"), DialogResult = DialogResult.Cancel,
                    Left = Draw.SI(330), Top = ok.Top,
                    Width = Draw.SI(84), Height = Draw.SI(30)
                };
                form.Controls.AddRange(new Control[] { label, box, confirmBox, ok, cancel });
                form.AcceptButton = ok;
                form.CancelButton = cancel;
                if (form.ShowDialog(this) != DialogResult.OK) return null;
                if (confirm && box.Text != confirmBox.Text)
                {
                    FluentMessageBox.Show(this, "Passphrases do not match; nothing was exported.",
                        "Passphrase", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return null;
                }
                if (confirm && box.Text.Length < 10)
                {
                    FluentMessageBox.Show(this, "Passphrase must be at least 10 characters.",
                        "Passphrase", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return null;
                }
                return box.Text;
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
            foreach (TabPage tp in new[] { _tabDevices, _tabDrivers, _tabWifi, _tabHealth, _tabPrinter })
            {
                if (tp == null) continue;
                tp.BackColor = palette.WindowBg;
                tp.ForeColor = palette.TextPrimary;
            }

            _errorsOnlyChk.ForeColor = palette.TextPrimary;
            _showPassChk.ForeColor = palette.TextPrimary;
            _wifiIncludePassChk.ForeColor = palette.TextPrimary;
            _wifiDpapiChk.ForeColor = palette.TextPrimary;
            _drvLogBox.BackColor = palette.InputFill;
            _drvLogBox.ForeColor = palette.TextSecondary;

            foreach (var lv in new[] { _lvDevices, _lvDrivers, _lvVendorLinks, _lvWifi, _lvHealth })
            {
                lv.BackColor = palette.Layer1;
                lv.ForeColor = palette.TextPrimary;
                ThemeManager.ThemeScrollbars(lv);
                lv.Invalidate();
            }

            foreach (var btn in new[] { _refreshDevBtn, _scanHwBtn, _openDevMgmtBtn, _refreshDrvBtn, _backupDrvBtn, _installDrvBtn, _removeDrvBtn, _catalogBtn, _vendorBtn, _guidanceBtn, _rollbackBtn, _verifyInstallerBtn, _runInstallerBtn, _refreshWifiBtn, _exportEncWifiBtn, _importEncWifiBtn, _backupWifiBtn, _restoreWifiBtn, _refreshHealthBtn })
            {
                btn.ApplyTheme(palette);
            }
            foreach (var btn in _toolButtons) btn.ApplyTheme(palette);

            Invalidate();
        }
    }
}
