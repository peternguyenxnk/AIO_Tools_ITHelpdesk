using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// SoftwareLicensePanel — Software &amp; License category (R2).
    /// Classified tabs:
    ///  1 Installed Software — Uninstall-registry inventory (name,
    ///    version, publisher, install date, size, source), search,
    ///    CSV export WITHOUT any license keys.
    ///  2 License &amp; Activation — Windows activation + partial key,
    ///    OA3 OEM firmware key masked with explicit reveal, Office
    ///    Click-to-Run info. Keys: masked default, reveal on click,
    ///    in-memory only, never exported/logged/audited.
    ///  3 Unused Candidates (&gt;180 days) — age observation only.
    ///    Last-used is honestly "unknown" (no UserAssist/usage tracing);
    ///    nothing is auto-uninstalled.
    /// UI only: collectors in SoftwareLicenseHelper.
    /// </summary>
    public sealed class SoftwareLicensePanel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        MoonTabs _tabs;
        Label _status;
        bool _busy;
        bool _loaded;

        TextBox _searchBox;
        PanelUi.BufferedListView _softwareList;
        TextBox _softwareDetail;
        List<InstalledSoftwareItem> _software = new List<InstalledSoftwareItem>();

        PanelUi.BufferedListView _licenseList;
        TextBox _licenseDetail;
        List<LicenseInfoItem> _licenses = new List<LicenseInfoItem>();
        bool _keyRevealed = true;
        bool _renderingLicense;
        bool _adminBusy;
        TextBox _keyInput;
        TextBox _kmsHostInput;
        TextBox _kmsPortInput;
        TextBox _officeLast5Input;

        PanelUi.BufferedListView _unusedList;
        TextBox _unusedDetail;

        public SoftwareLicensePanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            _toolTip.InitialDelay = 450;
            _toolTip.AutoPopDelay = 12000;
            BuildUi();
            ApplyTheme(ThemeManager.Current);
            // Load lazily on first show so app start stays fast; the
            // registry/WMI sweep runs on a background thread.
            VisibleChanged += (s, e) =>
            {
                if (Visible && !_loaded) RefreshAll();
            };
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));
            TableLayoutPanel root = PanelUi.Rows(74, 0, 30);
            root.Controls.Add(PanelUi.Header(
                "SOFTWARE & LICENSE / PHẦN MỀM & BẢN QUYỀN",
                "Software & License",
                "Installed-software inventory, activation state, and old-software review hints."), 0, 0);
            _tabs = PanelUi.Tabs(BuildSoftwareTab(), BuildLicenseTab(), BuildUnusedTab());
            root.Controls.Add(_tabs, 0, 1);
            _status = PanelUi.Label("Open this tab to load inventory.", 9f,
                Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 2);
            Controls.Add(root);
        }

        static Label Explain(string text)
        {
            return new Label
            {
                Text = text,
                Dock = DockStyle.Fill,
                AutoSize = false,
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Tag = "secondary",
                TextAlign = ContentAlignment.TopLeft,
                Margin = new Padding(0, Draw.SI(4), 0, Draw.SI(4))
            };
        }

        void Hover(Control control, string english, string vietnamese)
        {
            _toolTip.SetToolTip(control, english + "\r\n\r\n" + vietnamese);
        }

        void SetStatus(string text)
        {
            PanelUi.Ui(this, () => { _status.Text = text; });
        }

        // ---------------------------------------------------------- software

        TabPage BuildSoftwareTab()
        {
            TabPage page = new TabPage("1 · Installed Software");
            TableLayoutPanel root = PanelUi.Rows(58, 42, 0, 72);
            root.Controls.Add(Explain(
                "From the Windows Uninstall registry (HKLM/HKCU, 64-bit + 32-bit views). " +
                "Size is the installer's EstimatedSize and can be missing/wrong - treat as a hint. " +
                "CSV export contains NO license keys. | Danh sách phần mềm từ registry gỡ cài đặt."), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton refreshBtn = PanelUi.Button("Refresh Inventory", 170,
                ButtonKind.Primary, RefreshAll);
            FluentButton csvBtn = PanelUi.Button("Export CSV (no keys)", 190,
                ButtonKind.Standard, ExportCsv);
            _searchBox = new TextBox
            {
                Width = Draw.SI(240),
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(Draw.SI(8), Draw.SI(4), Draw.SI(8), Draw.SI(4))
            };
            _searchBox.TextChanged += (s, e) => RenderSoftware();
            Label searchLabel = PanelUi.Label("Search:", 9.5f,
                Typography.Weight.Regular, false);
            Hover(csvBtn,
                "What it does: saves name/version/publisher/date/size CSV.\nCaution: no keys are ever included.",
                "Xuất CSV phần mềm, không bao giờ chứa khóa bản quyền.");
            bar.Controls.AddRange(new Control[]
                { refreshBtn, csvBtn, searchLabel, _searchBox });
            root.Controls.Add(bar, 0, 1);

            _softwareList = PanelUi.ListView(
                new[] { "Name", "Version", "Publisher", "Installed", "Size", "Source" },
                new[] { 340, 140, 220, 110, 110, 150 });
            _softwareList.SelectedIndexChanged += (s, e) => UpdateSoftwareDetail();
            root.Controls.Add(_softwareList, 0, 2);

            _softwareDetail = PanelUi.LogBox("Select a row for detail and observation.");
            root.Controls.Add(_softwareDetail, 0, 3);
            page.Controls.Add(root);
            return page;
        }

        void RenderSoftware()
        {
            if (_softwareList == null) return;
            string query = (_searchBox.Text ?? string.Empty).Trim();
            PanelUi.Ui(this, () =>
            {
                _softwareList.BeginUpdate();
                _softwareList.Items.Clear();
                int shown = 0;
                foreach (InstalledSoftwareItem item in _software)
                {
                    if (query.Length > 0 &&
                        item.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                        item.Publisher.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    ListViewItem row = new ListViewItem(new[]
                    {
                        item.Name,
                        item.Version,
                        item.Publisher,
                        item.InstallDateText,
                        item.SizeKb > 0 ? PanelUi.FormatBytes(item.SizeKb * 1024) : "unknown",
                        item.Source
                    });
                    row.Tag = item;
                    _softwareList.Items.Add(row);
                    shown++;
                }
                _softwareList.EndUpdate();
                SetStatus(shown + " of " + _software.Count + " installed program(s) shown.");
            });
        }

        void UpdateSoftwareDetail()
        {
            if (_softwareList.SelectedItems.Count != 1) return;
            InstalledSoftwareItem item =
                _softwareList.SelectedItems[0].Tag as InstalledSoftwareItem;
            if (item == null) return;
            _softwareDetail.Text =
                item.Name + " " + item.Version + "\r\n" +
                "Publisher: " + (item.Publisher.Length > 0 ? item.Publisher : "unknown") +
                " · Installed: " + item.InstallDateText +
                " · Size: " + (item.SizeKb > 0
                    ? PanelUi.FormatBytes(item.SizeKb * 1024) + " (EstimatedSize)"
                    : "unknown") + "\r\n" +
                (item.InstallLocation.Length > 0
                    ? "Location: " + item.InstallLocation + "\r\n" : string.Empty) +
                "Observation: " + item.Observation;
        }

        void ExportCsv()
        {
            if (_software.Count == 0)
            {
                SetStatus("Nothing to export yet - refresh inventory first.");
                return;
            }
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Title = "Export installed software CSV (no license keys)",
                Filter = "CSV (*.csv)|*.csv|All files (*.*)|*.*",
                FileName = "installed-software-" +
                    DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture) +
                    ".csv"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("Name,Version,Publisher,InstallDate,SizeKB,Source,Observation");
                    foreach (InstalledSoftwareItem item in _software)
                    {
                        sb.AppendLine(string.Join(",", new[]
                        {
                            PanelUi.CsvEscape(item.Name),
                            PanelUi.CsvEscape(item.Version),
                            PanelUi.CsvEscape(item.Publisher),
                            PanelUi.CsvEscape(item.InstallDateText),
                            item.SizeKb > 0
                                ? item.SizeKb.ToString(CultureInfo.InvariantCulture)
                                : string.Empty,
                            PanelUi.CsvEscape(item.Source),
                            PanelUi.CsvEscape(item.Observation)
                        }));
                    }
                    File.WriteAllText(dialog.FileName, sb.ToString(),
                        new UTF8Encoding(true));
                    AuditChainHelper.Append("SoftwareInventoryExported",
                        _software.Count + " program(s) exported to CSV (no keys).");
                    SetStatus("CSV exported (no license keys included).");
                }
                catch (Exception ex)
                {
                    SetStatus("CSV export failed: " + ex.Message);
                }
            }
        }

        // ---------------------------------------------------------- license

        TabPage BuildLicenseTab()
        {
            TabPage page = new TabPage("2 · License & Activation");
            TableLayoutPanel root = PanelUi.Rows(58, 42, 150, 0, 120);
            root.Controls.Add(Explain(
                "Own-machine keys auto-show on load: OA3 firmware key in full when present; " +
                "Windows/Office installed keys are partial (last 5) because Microsoft only " +
                "exposes that documented value. No DigitalProductId decoding. Keys are never " +
                "logged/exported/reported; copy is explicit. Admin buttons use documented " +
                "slmgr.vbs/ospp.vbs; KMS host is only your organization server that you type. " +
                "| Khóa máy này tự hiện; Windows/Office chỉ hiện 5 ký tự cuối theo tài liệu Microsoft."), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton revealBtn = PanelUi.Button("Show / Hide Keys", 170,
                ButtonKind.Primary, ToggleReveal);
            FluentButton copyBtn = PanelUi.Button("Copy Selected Key", 180,
                ButtonKind.Standard, CopyRevealedKey);
            Hover(revealBtn,
                "What it does: shows/hides own-machine keys on this tab.\nCaution: anyone seeing your screen can read revealed keys.",
                "Hiện/ẩn khóa của máy này. Cẩn thận người nhìn màn hình.");
            Hover(copyBtn,
                "What it does: copies the selected shown key to clipboard.\nCaution: clipboard is readable by other apps; clear it after use.",
                "Sao chép khóa đã chọn vào clipboard; hãy xóa clipboard sau khi dùng.");
            bar.Controls.AddRange(new Control[] { revealBtn, copyBtn });
            root.Controls.Add(bar, 0, 1);

            FlowLayoutPanel admin = PanelUi.Toolbar();
            _keyInput = AdminInput("Product key XXXXX-XXXXX-XXXXX-XXXXX-XXXXX", 300, true);
            _kmsHostInput = AdminInput("Organization KMS host", 190, false);
            _kmsPortInput = AdminInput("1688", 64, false);
            _officeLast5Input = AdminInput("Office last 5", 100, false);
            admin.Controls.AddRange(new Control[]
            {
                PanelUi.Label("Windows:", 9.5f, Typography.Weight.Semibold, false),
                AdminButton("View /dli", () => RunAdmin("Windows license info", () => LicenseAdminHelper.RunWindowsAsync("dli", null), false)),
                AdminButton("Detailed /dlv", () => RunAdmin("Windows detailed license", () => LicenseAdminHelper.RunWindowsAsync("dlv", null), false)),
                AdminButton("Expiry /xpr", () => RunAdmin("Windows activation expiry", () => LicenseAdminHelper.RunWindowsAsync("xpr", null), false)),
                AdminButton("Install Key", InstallWindowsKey),
                AdminButton("Activate", () => ConfirmAdmin("Activate Windows now? This contacts Microsoft/your KMS host.", () => RunAdmin("Windows activation", () => LicenseAdminHelper.RunWindowsAsync("ato", null), true))),
                AdminButton("Uninstall Key", () => ConfirmAdmin("Uninstall the Windows product key? After restart Windows is Unlicensed until a valid key is installed.", () => RunAdmin("Windows uninstall key", () => LicenseAdminHelper.RunWindowsAsync("upk", null), true))),
                AdminButton("Clear Registry Key", () => ConfirmAdmin("Clear the product key from the registry (/cpky)? This prevents key theft but cannot be undone here.", () => RunAdmin("Windows clear registry key", () => LicenseAdminHelper.RunWindowsAsync("cpky", null), true))),
                AdminButton("Rearm", () => ConfirmAdmin("Rearm Windows activation timers? Use only for legitimate troubleshooting.", () => RunAdmin("Windows rearm", () => LicenseAdminHelper.RunWindowsAsync("rearm", null), true))),
                AdminButton("Set KMS", SetWindowsKms),
                AdminButton("Clear KMS", () => ConfirmAdmin("Clear Windows KMS host and restore auto-discovery?", () => RunAdmin("Windows clear KMS", () => LicenseAdminHelper.RunWindowsAsync("ckms", null), true))),
                PanelUi.Label("Office:", 9.5f, Typography.Weight.Semibold, false),
                AdminButton("Status /dstatus", () => RunAdmin("Office license status", () => LicenseAdminHelper.RunOfficeAsync("dstatus", null), false)),
                AdminButton("Install Key", InstallOfficeKey),
                AdminButton("Uninstall Last 5", UninstallOfficeKey),
                AdminButton("Activate", () => ConfirmAdmin("Activate Office now? This contacts Microsoft/your KMS host.", () => RunAdmin("Office activation", () => LicenseAdminHelper.RunOfficeAsync("act", null), true))),
                AdminButton("Set KMS", SetOfficeKms),
                AdminButton("Remove KMS", () => ConfirmAdmin("Remove Office KMS host and reset port to 1688?", () => RunAdmin("Office remove KMS", () => LicenseAdminHelper.RunOfficeAsync("remhst", null), true))),
                _keyInput, _kmsHostInput, _kmsPortInput, _officeLast5Input
            });
            root.Controls.Add(admin, 0, 2);

            _licenseList = PanelUi.ListView(
                new[] { "Product", "Status", "Key (own machine)" },
                new[] { 360, 220, 360 });
            _licenseList.SelectedIndexChanged += (s, e) => UpdateLicenseDetail();
            root.Controls.Add(_licenseList, 0, 3);

            _licenseDetail = PanelUi.LogBox("License detail / admin output (keys redacted in output).");
            root.Controls.Add(_licenseDetail, 0, 4);
            page.Controls.Add(root);
            return page;
        }

        TextBox AdminInput(string placeholder, int width, bool masked)
        {
            TextBox box = new TextBox
            {
                Width = Draw.SI(width),
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(Draw.SI(4), Draw.SI(4), Draw.SI(4), Draw.SI(4)),
                UseSystemPasswordChar = masked
            };
            Hover(box, placeholder, placeholder);
            box.AccessibleName = placeholder;
            return box;
        }

        FluentButton AdminButton(string text, Action action)
        {
            FluentButton button = PanelUi.Button(text, 132, ButtonKind.Standard, action);
            Hover(button,
                "What it does: runs the documented Microsoft licensing action shown.\nCaution: destructive/network actions ask for confirmation; output keys are redacted.",
                "Chạy lệnh bản quyền Microsoft theo tài liệu; hành động nguy hiểm/mạng sẽ hỏi xác nhận.");
            return button;
        }

        void ConfirmAdmin(string message, Action action)
        {
            DialogResult result = MessageBox.Show(this, message, "License administration",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (result == DialogResult.Yes) action();
        }

        string TakeKeyInput()
        {
            string key = (_keyInput.Text ?? string.Empty).Trim().ToUpperInvariant();
            _keyInput.Clear();
            return key;
        }

        void InstallWindowsKey()
        {
            string key = TakeKeyInput();
            if (!LicenseAdminHelper.IsValidKey(key))
            {
                SetStatus("Enter a valid 5x5 Windows product key first.");
                return;
            }
            ConfirmAdmin("Install this Windows key (ending " + key.Substring(key.Length - 5) +
                ")? It replaces the current key.",
                () => RunAdmin("Windows install key",
                    () => LicenseAdminHelper.RunWindowsAsync("ipk", key), true));
        }

        void InstallOfficeKey()
        {
            string key = TakeKeyInput();
            if (!LicenseAdminHelper.IsValidKey(key))
            {
                SetStatus("Enter a valid 5x5 Office product key first.");
                return;
            }
            ConfirmAdmin("Install this Office key (ending " + key.Substring(key.Length - 5) +
                ")? It replaces the existing Office key.",
                () => RunAdmin("Office install key",
                    () => LicenseAdminHelper.RunOfficeAsync("inpkey", key), true));
        }

        void UninstallOfficeKey()
        {
            string last5 = (_officeLast5Input.Text ?? string.Empty).Trim().ToUpperInvariant();
            if (!LicenseAdminHelper.IsValidLast5(last5))
            {
                SetStatus("Enter the Office key last 5 characters from Status first.");
                return;
            }
            ConfirmAdmin("Uninstall the Office key ending " + last5 + "?",
                () => RunAdmin("Office uninstall key",
                    () => LicenseAdminHelper.RunOfficeAsync("unpkey", last5), true));
        }

        bool TryKmsHost(out string host, out int port)
        {
            host = (_kmsHostInput.Text ?? string.Empty).Trim();
            port = 1688;
            string portText = (_kmsPortInput.Text ?? string.Empty).Trim();
            if (!LicenseAdminHelper.IsValidHost(host) ||
                (portText.Length > 0 && (!int.TryParse(portText, out port) || port < 1 || port > 65535)))
            {
                SetStatus("Enter your organization KMS host and a valid port (1-65535).");
                return false;
            }
            return true;
        }

        void SetWindowsKms()
        {
            string host; int port;
            if (!TryKmsHost(out host, out port)) return;
            ConfirmAdmin("Set Windows KMS host to " + host + ":" + port +
                "? Auto-discovery will be disabled.",
                () => RunAdmin("Windows set KMS",
                    () => LicenseAdminHelper.RunWindowsAsync("skms", host + ":" + port), true));
        }

        void SetOfficeKms()
        {
            string host; int port;
            if (!TryKmsHost(out host, out port)) return;
            ConfirmAdmin("Set Office KMS host to " + host + "?",
                () => RunAdmin("Office set KMS",
                    () => LicenseAdminHelper.RunOfficeAsync("sethst", host), true));
        }

        async void RunAdmin(string title, Func<Task<LicenseAdminHelper.Result>> run, bool refreshAfter)
        {
            if (_adminBusy)
            {
                SetStatus("A license command is already running.");
                return;
            }
            _adminBusy = true;
            SetStatus(title + " running...");
            try
            {
                LicenseAdminHelper.Result result = await run();
                _licenseDetail.Text = title + (result.Success ? " - completed" : " - check output") +
                    "\r\n\r\n" + LicenseAdminHelper.Redact(result.Output);
                SetStatus(title + (result.Success ? " completed." : " finished with an error; see output."));
                if (refreshAfter) RefreshAll();
            }
            catch (Exception ex)
            {
                _licenseDetail.Text = title + " failed safely: " + ex.GetType().Name;
                SetStatus(title + " failed safely; app remains running.");
            }
            finally
            {
                _adminBusy = false;
            }
        }

        void RenderLicense()
        {
            if (_licenseList == null || _renderingLicense) return;
            int selected = _licenseList.SelectedIndices.Count == 1
                ? _licenseList.SelectedIndices[0] : -1;
            PanelUi.Ui(this, () =>
            {
                if (_renderingLicense) return;
                _renderingLicense = true;
                try {
                _licenseList.BeginUpdate();
                _licenseList.Items.Clear();
                for (int i = 0; i < _licenses.Count; i++)
                {
                    LicenseInfoItem item = _licenses[i];
                    string keyText = _keyRevealed &&
                        item.FullKeyInMemoryOnly.Length > 0
                        ? item.FullKeyInMemoryOnly
                        : item.MaskedKey;
                    ListViewItem row = new ListViewItem(new[]
                        { item.Product, item.Status, keyText });
                    row.Tag = item;
                    _licenseList.Items.Add(row);
                }
                if (selected >= 0 && selected < _licenseList.Items.Count)
                    _licenseList.Items[selected].Selected = true;
                _licenseList.EndUpdate();
                } finally { _renderingLicense = false; }
            });
        }

        LicenseInfoItem SelectedLicense()
        {
            if (_licenseList.SelectedItems.Count != 1) return null;
            return _licenseList.SelectedItems[0].Tag as LicenseInfoItem;
        }

        void UpdateLicenseDetail()
        {
            LicenseInfoItem item = SelectedLicense();
            if (item == null) return;
            _licenseDetail.Text = item.Product + " - " + item.Status + "\r\n\r\n" +
                item.Detail +
                (_keyRevealed && item.FullKeyInMemoryOnly.Length > 0
                    ? "\r\n\r\nKey is REVEALED on screen. Hide it when done."
                    : string.Empty);
        }

        void ToggleReveal()
        {
            _keyRevealed = !_keyRevealed;
            RenderLicense();
            UpdateLicenseDetail();
            SetStatus(_keyRevealed
                ? "Own-machine keys shown on this tab only."
                : "Keys hidden again.");
        }

        void CopyRevealedKey()
        {
            LicenseInfoItem item = SelectedLicense();
            string shown = item == null ? string.Empty :
                (item.FullKeyInMemoryOnly.Length > 0
                    ? item.FullKeyInMemoryOnly
                    : (item.PartialKey.Length > 0 ? item.MaskedKey : string.Empty));
            if (shown.Length == 0)
            {
                SetStatus("Select a license row with an exposed key first.");
                return;
            }
            try
            {
                Clipboard.SetText(shown);
                SetStatus("Selected key copied. Clear clipboard after use.");
            }
            catch (Exception ex)
            {
                SetStatus("Clipboard copy failed safely: " + ex.GetType().Name);
            }
        }

        // ---------------------------------------------------------- unused

        TabPage BuildUnusedTab()
        {
            TabPage page = new TabPage("3 · Unused Candidates (>180d)");
            TableLayoutPanel root = PanelUi.Rows(72, 0, 84);
            root.Controls.Add(Explain(
                "Review hints ONLY: programs installed more than 180 days ago. Windows does not " +
                "expose a documented per-app last-used time, and this app does not read usage " +
                "traces (UserAssist etc.), so last-used is honestly UNKNOWN. Old does not mean " +
                "unused - drivers, runtimes and rarely-opened tools belong here too. Nothing is " +
                "auto-uninstalled; use Windows Settings after checking. " +
                "| Chỉ là gợi ý rà soát; cũ không có nghĩa là không dùng."), 0, 0);

            _unusedList = PanelUi.ListView(
                new[] { "Name", "Version", "Publisher", "Installed", "Age / observation" },
                new[] { 340, 130, 210, 110, 420 });
            _unusedList.SelectedIndexChanged += (s, e) => UpdateUnusedDetail();
            root.Controls.Add(_unusedList, 0, 1);

            _unusedDetail = PanelUi.LogBox(
                "Select a candidate. Before uninstalling: confirm you recognize it, check " +
                "whether other apps depend on it (runtimes!), and note license/account details.");
            root.Controls.Add(_unusedDetail, 0, 2);
            page.Controls.Add(root);
            return page;
        }

        void RenderUnused()
        {
            if (_unusedList == null) return;
            PanelUi.Ui(this, () =>
            {
                _unusedList.BeginUpdate();
                _unusedList.Items.Clear();
                int count = 0;
                foreach (InstalledSoftwareItem item in _software)
                {
                    if (!item.IsUnusedCandidate) continue;
                    ListViewItem row = new ListViewItem(new[]
                    {
                        item.Name, item.Version, item.Publisher,
                        item.InstallDateText, item.Observation
                    });
                    row.Tag = item;
                    _unusedList.Items.Add(row);
                    count++;
                }
                _unusedList.EndUpdate();
                if (count == 0 && _loaded)
                    _unusedDetail.Text = "No programs installed >180 days ago were found " +
                        "(or install dates are unknown).";
            });
        }

        void UpdateUnusedDetail()
        {
            if (_unusedList.SelectedItems.Count != 1) return;
            InstalledSoftwareItem item =
                _unusedList.SelectedItems[0].Tag as InstalledSoftwareItem;
            if (item == null) return;
            _unusedDetail.Text = item.Name + " " + item.Version + " (" +
                item.Publisher + ")\r\n" + item.Observation +
                "\r\nBefore uninstalling: recognize it? dependency of other apps? " +
                "license/account saved? Uninstall via Windows Settings > Apps.";
        }

        // ---------------------------------------------------------- load

        void RefreshAll()
        {
            if (_busy) return;
            _busy = true;
            SetStatus("Loading installed software + license state (read-only)...");
            Task.Run(() =>
            {
              try {
                List<InstalledSoftwareItem> software =
                    SoftwareLicenseHelper.CollectInstalledSoftware();
                List<LicenseInfoItem> licenses =
                    SoftwareLicenseHelper.CollectLicenseInfo();
                PanelUi.Ui(this, () =>
                {
                    _busy = false;
                    _loaded = true;
                    _software = software;
                    _licenses = licenses;
                    RenderSoftware();
                    RenderLicense();
                    RenderUnused();
                    SetStatus(software.Count + " program(s), " + licenses.Count +
                        " license row(s). Own-machine keys shown; nothing exported.");
                });
              } catch (Exception ex) {
                PanelUi.Ui(this, () => { _busy = false; SetStatus("License load failed safely: " + ex.GetType().Name); });
              }
            });
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }
    }
}
