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
    ///    OA3 OEM firmware key full when present (installed Windows/
    ///    Office keys are partial last-5 only; digital license may
    ///    have no full key; DigitalProductId never decoded), Office
    ///    Click-to-Run info, optional DPAPI owner-key vault.
    ///  3 License Commands — slmgr.vbs/ospp.vbs command rows grouped
    ///    Windows/Office; left-click copies the exact command and
    ///    runs it in a visible elevated PowerShell (-NoExit,
    ///    EncodedCommand). Input/destructive commands prompt +
    ///    validate + confirm (default No) first. Labeled inputs.
    ///  4 Unused Candidates (&gt;180 days) — age observation only.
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
        TextBox _keyInput;
        TextBox _kmsHostInput;
        TextBox _kmsPortInput;
        TextBox _officeLast5Input;
        TextBox _vaultLabelInput;
        TextBox _vaultKeyInput;
        ListBox _vaultList;
        List<LicenseKeyVault.Entry> _vaultEntries = new List<LicenseKeyVault.Entry>();
        TableLayoutPanel _commandRowsHost;
        Label _osppStatus;
        readonly List<Panel> _commandRowPanels = new List<Panel>();
        readonly List<Label> _riskBadges = new List<Label>();
        readonly List<Label> _wrapLabels = new List<Label>();
        readonly List<Label> _explainLabels = new List<Label>();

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
            Resize += (s, e) =>
            {
                int w = Math.Max(Draw.SI(200),
                    ClientSize.Width - Padding.Horizontal - Draw.SI(8));
                foreach (Label label in _explainLabels)
                    if (label.MaximumSize.Width != w)
                        label.MaximumSize = new Size(w, 0);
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
            _tabs = PanelUi.Tabs(BuildSoftwareTab(), BuildLicenseTab(),
                BuildLicenseCommandsTab(), BuildUnusedTab());
            root.Controls.Add(_tabs, 0, 1);
            _status = PanelUi.Label("Open this tab to load inventory.", 9f,
                Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 2);
            Controls.Add(root);
        }

        Label Explain(string text)
        {
            // Standard desc size (9pt), auto-height with wrapping:
            // MaximumSize is pinned to the panel width on resize so
            // long EN/VN text wraps instead of clipping in a fixed
            // row (the old fixed-height explain/admin rows clipped).
            Label label = new Label
            {
                Text = text,
                AutoSize = true,
                Font = Typography.Get(Typography.DescPt, Typography.Weight.Regular),
                Tag = "secondary",
                TextAlign = ContentAlignment.TopLeft,
                Margin = new Padding(0, Draw.SI(4), 0, Draw.SI(4))
            };
            _explainLabels.Add(label);
            return label;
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
                Font = Typography.Get(Typography.LabelPt, Typography.Weight.Regular),
                Margin = new Padding(Draw.SI(8), Draw.SI(4), Draw.SI(8), Draw.SI(4))
            };
            _searchBox.TextChanged += (s, e) => RenderSoftware();
            Label searchLabel = PanelUi.Label("Search:", Typography.LabelPt,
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
            TabPage page = new TabPage("2 · License & Activation / Bản quyền");
            TableLayoutPanel root = AutoRows();
            root.Controls.Add(Explain(
                "FULL KEY - what Windows actually exposes: the OA3 firmware key (embedded by the " +
                "manufacturer) is shown in full when present. The installed Windows key and the " +
                "Office key are exposed by Microsoft as partial last-5 only, so only the last 5 " +
                "can be shown - the full installed key is not readable through any documented " +
                "interface and this app never decodes DigitalProductId. A digital license linked " +
                "to your Microsoft account may have no full key at all; activation then lives in " +
                "Settings > System > Activation. If you know a full key (retail box, volume " +
                "agreement), save it in the encrypted vault below. Keys are never logged, " +
                "exported or reported; copy is always an explicit click.\r\n" +
                "KHÓA ĐẦY ĐỦ - Windows thực sự cho xem gì: khóa OA3 trong firmware (nhà sản xuất " +
                "nhúng sẵn) hiện đầy đủ nếu có. Khóa Windows đang cài và khóa Office, Microsoft " +
                "chỉ cho xem 5 ký tự cuối nên chỉ hiện được 5 ký tự cuối - không có giao diện " +
                "chính thức nào đọc được khóa đầy đủ đang cài và ứng dụng này không bao giờ giải " +
                "mã DigitalProductId. Bản quyền số gắn với tài khoản Microsoft có thể không có " +
                "khóa đầy đủ nào; khi đó xem tại Settings > System > Activation. Nếu bạn biết " +
                "khóa đầy đủ (hộp bán lẻ, hợp đồng volume), hãy lưu vào kho mã hóa bên dưới. " +
                "Khóa không bao giờ bị ghi log, xuất file hay đưa vào báo cáo."), 0, 0);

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

            _licenseList = PanelUi.ListView(
                new[] { "Product", "Status", "Key (own machine)" },
                new[] { 360, 220, 360 });
            _licenseList.SelectedIndexChanged += (s, e) => UpdateLicenseDetail();
            root.Controls.Add(_licenseList, 0, 2);

            _licenseDetail = PanelUi.LogBox(
                "Select a license row. Admin commands moved to the " +
                "'3 · License Commands' subtab: click a command row to copy it " +
                "and run it in a visible elevated PowerShell window. / " +
                "Lệnh quản trị đã chuyển sang tab con '3 · License Commands'.");
            root.Controls.Add(_licenseDetail, 0, 3);

            root.Controls.Add(BuildVaultSection(), 0, 4);
            page.Controls.Add(root);
            return page;
        }

        // Optional owner-entered full-key vault (DPAPI CurrentUser).
        // Every input has a visible EN/VN label - the previous admin
        // inputs were unlabeled (placeholder only in the tooltip),
        // which is why the owner could not tell what to type.
        Control BuildVaultSection()
        {
            TableLayoutPanel box = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Margin = new Padding(0, Draw.SI(6), 0, 0),
                Padding = new Padding(0)
            };
            box.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            box.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            box.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            box.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label title = PanelUi.Label(
                "My key vault (optional, DPAPI-encrypted) / Kho khóa của tôi (tùy chọn, mã hóa DPAPI)",
                Typography.SectionPt, Typography.Weight.Semibold, false);
            title.Margin = new Padding(0, 0, 0, Draw.SI(2));
            box.Controls.Add(title, 0, 0);
            box.Controls.Add(Explain(
                "Only for full keys you type yourself. Encrypted with Windows DPAPI for your " +
                "user account on this machine only; never logged/exported/reported. / " +
                "Chỉ dành cho khóa đầy đủ bạn tự nhập. Mã hóa DPAPI cho tài khoản của bạn " +
                "trên máy này; không ghi log/xuất/báo cáo."), 0, 1);

            TableLayoutPanel grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 2,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 26f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18f));
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _vaultLabelInput = LabeledInput(grid, 0,
                "Label / Nhãn (e.g. Windows Pro retail)",
                "A name you recognize. Stored encrypted with the key.",
                "Tên dễ nhớ. Lưu mã hóa cùng khóa.", false);
            _vaultKeyInput = LabeledInput(grid, 1,
                "Full product key / Khóa đầy đủ (XXXXX-…)",
                "5 groups of 5 characters. Masked while typing; validated before saving.",
                "5 nhóm, mỗi nhóm 5 ký tự. Che khi gõ; kiểm tra trước khi lưu.", true);

            TableLayoutPanel savedCell = LabeledCell(
                "Saved keys / Khóa đã lưu (masked)");
            _vaultList = new ListBox
            {
                Dock = DockStyle.Fill,
                Height = Draw.SI(52),
                Font = Typography.GetMono(Typography.DescPt),
                Margin = new Padding(0, 0, Draw.SI(8), 0)
            };
            Hover(_vaultList,
                "Saved vault entries, masked to last 5. Select one, then Show / Copy / Delete.",
                "Khóa đã lưu, che còn 5 ký tự cuối. Chọn một khóa rồi Hiện / Sao chép / Xóa.");
            savedCell.Controls.Add(_vaultList, 0, 1);
            grid.Controls.Add(savedCell, 2, 0);
            grid.SetRowSpan(savedCell, 2);

            FlowLayoutPanel actions = PanelUi.Toolbar();
            FluentButton saveBtn = PanelUi.Button("Save to Vault", 140,
                ButtonKind.Primary, SaveVaultEntry);
            FluentButton showBtn = PanelUi.Button("Show", 90,
                ButtonKind.Standard, ShowVaultEntry);
            FluentButton copyVaultBtn = PanelUi.Button("Copy", 90,
                ButtonKind.Standard, CopyVaultEntry);
            FluentButton deleteBtn = PanelUi.Button("Delete", 90,
                ButtonKind.Standard, DeleteVaultEntry);
            Hover(saveBtn,
                "What it does: encrypts label + key with DPAPI (your Windows user, this machine).\nCaution: another user/machine cannot read it; keep your original record too.",
                "Mã hóa nhãn + khóa bằng DPAPI (tài khoản của bạn, máy này). Người/máy khác không đọc được.");
            Hover(showBtn,
                "What it does: reveals the selected vault key in the detail box.\nCaution: anyone seeing your screen can read it.",
                "Hiện khóa đã chọn trong hộp chi tiết. Cẩn thận người nhìn màn hình.");
            Hover(copyVaultBtn,
                "What it does: copies the selected vault key to clipboard.\nCaution: clear the clipboard after use.",
                "Sao chép khóa đã chọn vào clipboard; xóa clipboard sau khi dùng.");
            Hover(deleteBtn,
                "What it does: deletes the selected vault entry after confirmation (default No).",
                "Xóa khóa đã chọn sau khi xác nhận (mặc định Không).");
            actions.Controls.AddRange(new Control[]
                { saveBtn, showBtn, copyVaultBtn, deleteBtn });
            grid.Controls.Add(actions, 3, 0);
            grid.SetRowSpan(actions, 2);

            box.Controls.Add(grid, 0, 2);
            RefreshVaultList();
            return box;
        }

        TableLayoutPanel LabeledCell(string labelText)
        {
            TableLayoutPanel cell = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            cell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            cell.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            cell.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Label label = PanelUi.Label(labelText, Typography.LabelPt,
                Typography.Weight.Semibold, false);
            label.Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(2));
            cell.Controls.Add(label, 0, 0);
            return cell;
        }

        TextBox LabeledInput(TableLayoutPanel grid, int column, string labelText,
            string hoverEn, string hoverVn, bool masked)
        {
            TableLayoutPanel cell = LabeledCell(labelText);
            TextBox box = new TextBox
            {
                Dock = DockStyle.Fill,
                Font = Typography.GetMono(Typography.LabelPt),
                Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(4)),
                UseSystemPasswordChar = masked,
                AccessibleName = labelText
            };
            Hover(box, hoverEn, hoverVn);
            cell.Controls.Add(box, 0, 1);
            grid.Controls.Add(cell, column, 0);
            grid.SetRowSpan(cell, 2);
            return box;
        }

        void RefreshVaultList()
        {
            _vaultEntries = LicenseKeyVault.Load();
            if (_vaultList == null) return;
            _vaultList.Items.Clear();
            foreach (LicenseKeyVault.Entry entry in _vaultEntries)
                _vaultList.Items.Add(entry.Label + "  ·  XXXXX-…-" + entry.Last5);
        }

        LicenseKeyVault.Entry SelectedVaultEntry()
        {
            int index = _vaultList == null ? -1 : _vaultList.SelectedIndex;
            return index >= 0 && index < _vaultEntries.Count
                ? _vaultEntries[index] : null;
        }

        void SaveVaultEntry()
        {
            string label = (_vaultLabelInput.Text ?? string.Empty).Trim();
            string key = (_vaultKeyInput.Text ?? string.Empty).Trim().ToUpperInvariant();
            if (!LicenseKeyVault.IsValidLabel(label))
            {
                SetStatus("Enter a short label for the vault key first. / Nhập nhãn ngắn cho khóa trước.");
                return;
            }
            if (!LicenseAdminHelper.IsValidKey(key))
            {
                SetStatus("Enter a valid 5x5 product key (XXXXX-XXXXX-XXXXX-XXXXX-XXXXX). / Nhập khóa 5x5 hợp lệ.");
                return;
            }
            List<LicenseKeyVault.Entry> entries = LicenseKeyVault.Load();
            entries.RemoveAll(e => string.Equals(e.Label, label,
                StringComparison.OrdinalIgnoreCase));
            entries.Add(new LicenseKeyVault.Entry { Label = label, Key = key });
            try
            {
                LicenseKeyVault.Save(entries);
            }
            catch (Exception ex)
            {
                SetStatus("Vault save failed safely: " + ex.GetType().Name);
                return;
            }
            _vaultKeyInput.Clear();
            RefreshVaultList();
            SetStatus("Key saved to DPAPI vault (masked, ending " +
                key.Substring(key.Length - 5) + "). / Đã lưu vào kho DPAPI.");
        }

        void ShowVaultEntry()
        {
            LicenseKeyVault.Entry entry = SelectedVaultEntry();
            if (entry == null)
            {
                SetStatus("Select a saved vault key first. / Chọn khóa đã lưu trước.");
                return;
            }
            _licenseDetail.Text = entry.Label + "\r\n\r\n" + entry.Key +
                "\r\n\r\nVault key REVEALED on screen (explicit Show). " +
                "Hide it by selecting a license row. / Khóa đang hiện trên màn hình.";
            SetStatus("Vault key shown on explicit request. / Đã hiện khóa theo yêu cầu.");
        }

        void CopyVaultEntry()
        {
            LicenseKeyVault.Entry entry = SelectedVaultEntry();
            if (entry == null)
            {
                SetStatus("Select a saved vault key first. / Chọn khóa đã lưu trước.");
                return;
            }
            try
            {
                Clipboard.SetText(entry.Key);
                SetStatus("Vault key copied. Clear clipboard after use. / Đã sao chép; xóa clipboard sau khi dùng.");
            }
            catch (Exception ex)
            {
                SetStatus("Clipboard copy failed safely: " + ex.GetType().Name);
            }
        }

        void DeleteVaultEntry()
        {
            LicenseKeyVault.Entry entry = SelectedVaultEntry();
            if (entry == null)
            {
                SetStatus("Select a saved vault key first. / Chọn khóa đã lưu trước.");
                return;
            }
            DialogResult result = MessageBox.Show(this,
                "Delete vault entry '" + entry.Label + "' (ending " + entry.Last5 +
                ")? This cannot be undone.\r\nXóa khóa '" + entry.Label +
                "' khỏi kho? Không hoàn tác được.",
                "License key vault / Kho khóa",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (result != DialogResult.Yes) return;
            List<LicenseKeyVault.Entry> entries = LicenseKeyVault.Load();
            entries.RemoveAll(e => string.Equals(e.Label, entry.Label,
                StringComparison.OrdinalIgnoreCase));
            try
            {
                LicenseKeyVault.Save(entries);
            }
            catch (Exception ex)
            {
                SetStatus("Vault delete failed safely: " + ex.GetType().Name);
                return;
            }
            RefreshVaultList();
            SetStatus("Vault entry deleted. / Đã xóa khóa khỏi kho.");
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

        // ---------------------------------------------------------- license commands

        TabPage BuildLicenseCommandsTab()
        {
            TabPage page = new TabPage("3 · License Commands / Lệnh bản quyền");
            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            root.Controls.Add(Explain(
                "Left-click a command row: the exact command is copied to the clipboard AND run " +
                "in a visible elevated PowerShell window (-NoExit) so you see the output. " +
                "Commands that need a value prompt first and validate it; destructive commands " +
                "ask for confirmation (default No) before anything is copied or run. KMS host is " +
                "only your organization server that you type - never a public KMS. / " +
                "Nhấp chuột trái vào một dòng lệnh: lệnh chính xác được sao chép vào clipboard " +
                "VÀ chạy trong cửa sổ PowerShell nâng quyền hiện rõ (-NoExit) để bạn thấy kết " +
                "quả. Lệnh cần giá trị sẽ hỏi và kiểm tra trước; lệnh nguy hiểm hỏi xác nhận " +
                "(mặc định Không) trước khi sao chép/chạy. Máy chủ KMS chỉ là máy chủ của tổ " +
                "chức bạn tự nhập - không bao giờ dùng KMS công cộng."), 0, 0);

            // Labeled inputs (visible EN/VN labels, standard type
            // ramp). Values here prefill the prompt dialog; the
            // prompt + validation still happen on every click.
            TableLayoutPanel inputs = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 2,
                Margin = new Padding(0, Draw.SI(4), 0, Draw.SI(2)),
                Padding = new Padding(0)
            };
            inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
            inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
            inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12f));
            inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18f));
            inputs.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            inputs.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _keyInput = LabeledInput(inputs, 0,
                "Product key / Khóa sản phẩm (XXXXX-…)",
                "5x5 key for Install Key commands. Masked; prompted + validated again on click, never logged.",
                "Khóa 5x5 cho lệnh cài khóa. Che khi gõ; khi nhấp sẽ hỏi + kiểm tra lại, không ghi log.", true);
            _kmsHostInput = LabeledInput(inputs, 1,
                "Organization KMS host / Máy chủ KMS của tổ chức",
                "Your organization KMS server name/IP only. No public KMS is suggested or bundled.",
                "Chỉ tên/IP máy chủ KMS của tổ chức bạn. Không gợi ý/kèm KMS công cộng.", false);
            _kmsPortInput = LabeledInput(inputs, 2,
                "KMS port / Cổng",
                "KMS TCP port, default 1688. Valid range 1-65535.",
                "Cổng TCP KMS, mặc định 1688. Hợp lệ 1-65535.", false);
            _kmsPortInput.Text = "1688";
            _officeLast5Input = LabeledInput(inputs, 3,
                "Office last 5 / 5 ký tự cuối Office",
                "Last 5 characters of the Office key to uninstall (see Office Status first).",
                "5 ký tự cuối khóa Office cần gỡ (xem Office Status trước).", false);
            root.Controls.Add(inputs, 0, 1);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton refreshBtn = PanelUi.Button("Re-check ospp.vbs", 180,
                ButtonKind.Standard, () => { BuildCommandRows(); SetStatus(OsppStatusText()); });
            Hover(refreshBtn,
                "What it does: re-checks the documented ospp.vbs locations and rebuilds the command rows.",
                "Kiểm tra lại các vị trí ospp.vbs theo tài liệu và dựng lại các dòng lệnh.");
            _osppStatus = PanelUi.Label(OsppStatusText(), Typography.DescPt,
                Typography.Weight.Regular, true);
            bar.Controls.AddRange(new Control[] { refreshBtn, _osppStatus });
            root.Controls.Add(bar, 0, 2);

            Panel scroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Margin = new Padding(0)
            };
            _commandRowsHost = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                ColumnCount = 1,
                Margin = new Padding(0),
                Padding = new Padding(0, 0, Draw.SI(4), 0)
            };
            _commandRowsHost.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            scroll.Controls.Add(_commandRowsHost);
            scroll.Resize += (s, e) =>
            {
                int w = Math.Max(Draw.SI(320),
                    scroll.ClientSize.Width - SystemInformation.VerticalScrollBarWidth);
                if (_commandRowsHost.Width != w) _commandRowsHost.Width = w;
                UpdateWrapWidths(w - Draw.SI(24));
            };
            root.Controls.Add(scroll, 0, 3);

            BuildCommandRows();
            page.Controls.Add(root);
            return page;
        }

        string OsppStatusText()
        {
            string ospp = LicenseAdminHelper.FindOspp();
            return ospp.Length > 0
                ? "ospp.vbs found: " + ospp
                : "ospp.vbs NOT found - Office rows explain why; nothing fake is run. / Không tìm thấy ospp.vbs.";
        }

        void BuildCommandRows()
        {
            if (_commandRowsHost == null) return;
            _commandRowsHost.SuspendLayout();
            _commandRowsHost.Controls.Clear();
            _commandRowsHost.RowStyles.Clear();
            _commandRowPanels.Clear();
            _wrapLabels.Clear();
            _riskBadges.Clear();
            int row = 0;
            string currentGroup = string.Empty;
            foreach (LicenseAdminHelper.CommandDef def in LicenseAdminHelper.Catalog())
            {
                if (def.Group != currentGroup)
                {
                    currentGroup = def.Group;
                    Label header = PanelUi.Label(
                        currentGroup == "Windows"
                            ? "Windows — slmgr.vbs"
                            : "Office — ospp.vbs",
                        Typography.SectionPt, Typography.Weight.Semibold, false);
                    header.Margin = new Padding(0, Draw.SI(10), 0, Draw.SI(4));
                    AddCommandRow(header, row++);
                    if (currentGroup == "Office" &&
                        LicenseAdminHelper.FindOspp().Length == 0)
                    {
                        Label missing = Explain(LicenseAdminHelper.OsppNotFoundText());
                        AddCommandRow(missing, row++);
                    }
                }
                AddCommandRow(BuildCommandRow(def), row++);
            }
            _commandRowsHost.RowCount = row;
            _commandRowsHost.ResumeLayout();
            if (_osppStatus != null) _osppStatus.Text = OsppStatusText();
            ApplyTheme(ThemeManager.Current);
        }

        void AddCommandRow(Control control, int row)
        {
            _commandRowsHost.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _commandRowsHost.Controls.Add(control, 0, row);
        }

        Control BuildCommandRow(LicenseAdminHelper.CommandDef def)
        {
            string command = LicenseAdminHelper.BuildCommand(def, null);
            bool available = command.Length > 0;

            Panel panel = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, Draw.SI(6)),
                Padding = new Padding(Draw.SI(10), Draw.SI(8), Draw.SI(10), Draw.SI(8)),
                Cursor = Cursors.Hand,
                AccessibleName = def.NameEn + " / " + def.NameVn
            };
            TableLayoutPanel grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 3,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label name = PanelUi.Label(
                def.NameEn + "  ·  " + def.NameVn + "  (/" + def.Option + ")",
                Typography.LabelPt, Typography.Weight.Semibold, false);
            name.Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(2));
            grid.Controls.Add(name, 0, 0);

            Label badge = new Label
            {
                Text = def.Risk,
                AutoSize = true,
                Font = Typography.Get(Typography.DescPt, Typography.Weight.Semibold),
                Padding = new Padding(Draw.SI(8), Draw.SI(2), Draw.SI(8), Draw.SI(2)),
                Margin = new Padding(0),
                Tag = "risk:" + def.Risk
            };
            grid.Controls.Add(badge, 1, 0);
            grid.SetRowSpan(badge, 1);

            Label desc = Explain(def.DescEn + " / " + def.DescVn);
            desc.Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(2));
            grid.Controls.Add(desc, 0, 1);
            grid.SetColumnSpan(desc, 2);

            Label commandLabel = new Label
            {
                Text = available ? command
                    : "ospp.vbs not found - click for the checked locations / Không tìm thấy ospp.vbs - nhấp để xem các vị trí đã kiểm tra",
                AutoSize = true,
                Font = Typography.GetMono(Typography.DescPt),
                Tag = "primary",
                Margin = new Padding(0),
                Cursor = Cursors.Hand
            };
            grid.Controls.Add(commandLabel, 0, 2);
            grid.SetColumnSpan(commandLabel, 2);

            _riskBadges.Add(badge);
            _wrapLabels.Add(name);
            _wrapLabels.Add(desc);
            _wrapLabels.Add(commandLabel);
            _commandRowPanels.Add(panel);

            EventHandler click = (s, e) => OnCommandRowClicked(def);
            panel.Click += click;
            grid.Click += click;
            name.Click += click;
            desc.Click += click;
            commandLabel.Click += click;
            badge.Click += click;
            string hover =
                "Left-click: copy the exact command and run it in a visible elevated " +
                "PowerShell window (-NoExit)." +
                (def.Input != LicenseAdminHelper.InputKind.None
                    ? "\nYou will be prompted for the value; it is validated before substitution."
                    : string.Empty) +
                (def.Destructive
                    ? "\nDestructive/change command: confirmation first (default No)."
                    : "\nRead-only command.") +
                "\nRisk: " + def.Risk + ".";
            string hoverVn =
                "Nhấp chuột trái: sao chép lệnh chính xác và chạy trong cửa sổ PowerShell " +
                "nâng quyền hiện rõ (-NoExit)." +
                (def.Input != LicenseAdminHelper.InputKind.None
                    ? "\nSẽ hỏi giá trị; kiểm tra hợp lệ trước khi thay vào lệnh."
                    : string.Empty) +
                (def.Destructive
                    ? "\nLệnh nguy hiểm/thay đổi: xác nhận trước (mặc định Không)."
                    : "\nLệnh chỉ đọc.") +
                "\nMức rủi ro: " + def.Risk + ".";
            Hover(panel, hover, hoverVn);
            Hover(commandLabel, hover, hoverVn);
            Hover(name, hover, hoverVn);

            panel.Controls.Add(grid);
            return panel;
        }

        void UpdateWrapWidths(int width)
        {
            if (width <= 0) return;
            foreach (Label label in _wrapLabels)
                if (label.MaximumSize.Width != width)
                    label.MaximumSize = new Size(width, 0);
        }

        void OnCommandRowClicked(LicenseAdminHelper.CommandDef def)
        {
            // Honest not-found: never copy/run a command pointing at
            // a script that does not exist on this machine.
            if (def.Group == "Office" && LicenseAdminHelper.FindOspp().Length == 0)
            {
                MessageBox.Show(this, LicenseAdminHelper.OsppNotFoundText(),
                    "Office ospp.vbs", MessageBoxButtons.OK, MessageBoxIcon.Information);
                SetStatus("ospp.vbs not found; no command copied or run. / Không tìm thấy ospp.vbs; chưa sao chép/chạy lệnh nào.");
                return;
            }
            if (def.Group == "Windows" &&
                !System.IO.File.Exists(LicenseAdminHelper.SlmgrPath))
            {
                MessageBox.Show(this,
                    "slmgr.vbs not found at " + LicenseAdminHelper.SlmgrPath +
                    ". No command was copied or run.",
                    "Windows slmgr.vbs", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string argument = null;
            if (def.Input != LicenseAdminHelper.InputKind.None)
            {
                if (!PromptForArgument(def, out argument)) return; // cancelled/invalid: nothing copied or run
            }

            string command = LicenseAdminHelper.BuildCommand(def, argument);
            if (command.Length == 0)
            {
                SetStatus("Command unavailable on this machine; nothing copied or run.");
                return;
            }

            if (def.Destructive || def.Input != LicenseAdminHelper.InputKind.None)
            {
                string shown = LicenseAdminHelper.Redact(command);
                DialogResult confirm = MessageBox.Show(this,
                    def.NameEn + " / " + def.NameVn + "\r\n\r\n" +
                    def.DescEn + "\r\n" + def.DescVn + "\r\n\r\n" +
                    "Exact command (key redacted here):\r\n" + shown + "\r\n\r\n" +
                    "Risk: " + def.Risk + ". The exact command will be copied to " +
                    "the clipboard" +
                    (def.Input == LicenseAdminHelper.InputKind.ProductKey
                        ? " (including the key - clear the clipboard after use)"
                        : string.Empty) +
                    " and run in a visible elevated PowerShell window. Continue?",
                    "License Commands / Lệnh bản quyền",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2);
                if (confirm != DialogResult.Yes)
                {
                    SetStatus("Cancelled before copy/run. / Đã hủy trước khi sao chép/chạy.");
                    return;
                }
            }

            try
            {
                Clipboard.SetText(command);
            }
            catch (Exception ex)
            {
                SetStatus("Clipboard copy failed safely: " + ex.GetType().Name +
                    " - command not run.");
                return;
            }
            // The key input is single-use: clear it once copied/run.
            if (def.Input == LicenseAdminHelper.InputKind.ProductKey && _keyInput != null)
                _keyInput.Clear();

            try
            {
                LicenseAdminHelper.RunInElevatedPowerShell(
                    def.Group + " /" + def.Option + " - " + def.NameEn, command);
                SetStatus("Copied + elevated PowerShell opened for /" + def.Option +
                    " (approve UAC; output stays in that window). / Đã sao chép + mở PowerShell nâng quyền.");
            }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                SetStatus("UAC declined - command is on the clipboard; paste it into an " +
                    "elevated PowerShell yourself. / Đã từ chối UAC; lệnh đã ở clipboard.");
            }
            catch (Exception ex)
            {
                SetStatus("PowerShell launch failed safely (" + ex.GetType().Name +
                    "); exact command is on the clipboard.");
            }
        }

        // Modal prompt for input commands. Prefilled from the labeled
        // inputs above; OK validates (XXXXX-… key, KMS host/port,
        // Office last-5) and only then may the caller substitute the
        // value into the command. Cancel = nothing copied or run.
        bool PromptForArgument(LicenseAdminHelper.CommandDef def, out string argument)
        {
            argument = null;
            using (Form dialog = new Form
            {
                Text = def.NameEn + " / " + def.NameVn,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false,
                MaximizeBox = false,
                ShowInTaskbar = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(Draw.SI(14)),
                Font = Typography.Get(Typography.LabelPt, Typography.Weight.Regular)
            })
            {
                TableLayoutPanel root = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 1,
                    Margin = new Padding(0),
                    Padding = new Padding(0)
                };
                root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

                Label explain = Explain(def.DescEn + "\r\n" + def.DescVn);
                explain.MaximumSize = new Size(Draw.SI(460), 0);
                root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                root.Controls.Add(explain, 0, 0);

                int row = 1;
                TextBox primary = null;
                TextBox secondary = null;
                if (def.Input == LicenseAdminHelper.InputKind.ProductKey)
                {
                    primary = PromptField(root, ref row,
                        "Product key / Khóa sản phẩm (XXXXX-XXXXX-XXXXX-XXXXX-XXXXX)",
                        _keyInput.Text, true);
                }
                else if (def.Input == LicenseAdminHelper.InputKind.KmsHostPort ||
                         def.Input == LicenseAdminHelper.InputKind.KmsHost)
                {
                    primary = PromptField(root, ref row,
                        "Organization KMS host / Máy chủ KMS của tổ chức (your server only)",
                        _kmsHostInput.Text, false);
                    if (def.Input == LicenseAdminHelper.InputKind.KmsHostPort)
                        secondary = PromptField(root, ref row,
                            "KMS port / Cổng (default 1688)",
                            _kmsPortInput.Text, false);
                }
                else if (def.Input == LicenseAdminHelper.InputKind.OfficeLast5)
                {
                    primary = PromptField(root, ref row,
                        "Office key last 5 / 5 ký tự cuối khóa Office",
                        _officeLast5Input.Text, false);
                }

                Label error = PanelUi.Label(string.Empty, Typography.DescPt,
                    Typography.Weight.Semibold, false);
                error.Tag = "accent";
                root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                root.Controls.Add(error, 0, row++);

                FlowLayoutPanel buttons = PanelUi.Toolbar();
                FluentButton okBtn = PanelUi.Button("Validate & Continue", 190,
                    ButtonKind.Primary, null);
                FluentButton cancelBtn = PanelUi.Button("Cancel / Hủy", 130,
                    ButtonKind.Standard, null);
                cancelBtn.DialogResult = DialogResult.Cancel;
                buttons.Controls.AddRange(new Control[] { okBtn, cancelBtn });
                root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                root.Controls.Add(buttons, 0, row);

                string validated = null;
                okBtn.Click += (s, e) =>
                {
                    string value = (primary.Text ?? string.Empty).Trim();
                    string problem = null;
                    string result = null;
                    switch (def.Input)
                    {
                        case LicenseAdminHelper.InputKind.ProductKey:
                            value = value.ToUpperInvariant();
                            if (LicenseAdminHelper.IsValidKey(value)) result = value;
                            else problem = "Enter a valid 5x5 key: XXXXX-XXXXX-XXXXX-XXXXX-XXXXX. / Nhập khóa 5x5 hợp lệ.";
                            break;
                        case LicenseAdminHelper.InputKind.KmsHost:
                            if (LicenseAdminHelper.IsValidHost(value)) result = value;
                            else problem = "Enter your organization KMS host name/IP (letters, digits, . _ - only). / Nhập máy chủ KMS của tổ chức.";
                            break;
                        case LicenseAdminHelper.InputKind.KmsHostPort:
                            int port;
                            if (!LicenseAdminHelper.IsValidHost(value))
                                problem = "Enter your organization KMS host name/IP (letters, digits, . _ - only). / Nhập máy chủ KMS của tổ chức.";
                            else if (!LicenseAdminHelper.IsValidPort(secondary.Text, out port))
                                problem = "Port must be 1-65535 (default 1688). / Cổng phải từ 1-65535.";
                            else result = value + ":" + port;
                            break;
                        case LicenseAdminHelper.InputKind.OfficeLast5:
                            value = value.ToUpperInvariant();
                            if (LicenseAdminHelper.IsValidLast5(value)) result = value;
                            else problem = "Enter exactly the last 5 characters of the Office key. / Nhập đúng 5 ký tự cuối khóa Office.";
                            break;
                    }
                    if (problem != null)
                    {
                        error.Text = problem;
                        primary.Focus();
                        primary.SelectAll();
                        return;
                    }
                    validated = result;
                    dialog.DialogResult = DialogResult.OK;
                    dialog.Close();
                };
                dialog.CancelButton = cancelBtn;
                dialog.Controls.Add(root);
                PanelUi.ApplyTheme(dialog, ThemeManager.Current);
                if (dialog.ShowDialog(this) != DialogResult.OK || validated == null)
                    return false;
                argument = validated;
                return true;
            }
        }

        TextBox PromptField(TableLayoutPanel root, ref int row, string labelText,
            string initial, bool masked)
        {
            Label label = PanelUi.Label(labelText, Typography.LabelPt,
                Typography.Weight.Semibold, false);
            label.Margin = new Padding(0, Draw.SI(8), 0, Draw.SI(2));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(label, 0, row++);
            TextBox box = new TextBox
            {
                Width = Draw.SI(460),
                Font = Typography.GetMono(Typography.LabelPt),
                Text = initial ?? string.Empty,
                UseSystemPasswordChar = masked,
                AccessibleName = labelText,
                Margin = new Padding(0, 0, 0, Draw.SI(4))
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(box, 0, row++);
            return box;
        }

        // Auto-height rows (explain/toolbar/vault) + percent list row
        // + fixed detail row: nothing fixed-height can clip wrapped
        // EN/VN text at any DPI.
        static TableLayoutPanel AutoRows()
        {
            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(104)));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Resize += (s, e) =>
            {
                int w = Math.Max(Draw.SI(200), root.ClientSize.Width);
                foreach (Control child in root.Controls)
                {
                    Label label = child as Label;
                    if (label != null && label.MaximumSize.Width != w)
                        label.MaximumSize = new Size(w, 0);
                }
            };
            return root;
        }

        // ---------------------------------------------------------- unused

        TabPage BuildUnusedTab()
        {
            TabPage page = new TabPage("4 · Unused Candidates (>180d)");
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
            // Command rows: alternating card background + risk badge
            // chips (PanelUi.ApplyTheme flattens Panel/Label colors,
            // so re-apply these after it, light and dark alike).
            for (int i = 0; i < _commandRowPanels.Count; i++)
                _commandRowPanels[i].BackColor =
                    i % 2 == 0 ? palette.Layer1 : palette.WindowBg;
            foreach (Label badge in _riskBadges)
            {
                string risk = badge.Tag as string ?? string.Empty;
                Color chip = risk.EndsWith("HIGH-ATTENTION", StringComparison.Ordinal)
                    ? palette.Danger
                    : risk.EndsWith("REVIEW", StringComparison.Ordinal)
                        ? palette.Warning
                        : palette.Success;
                badge.BackColor = chip;
                // Contrast text on the chip in both themes.
                double luminance = 0.299 * chip.R + 0.587 * chip.G + 0.114 * chip.B;
                badge.ForeColor = luminance > 150 ? Color.Black : Color.White;
                Typography.Pin(badge, Typography.DescPt, Typography.Weight.Semibold);
            }
            if (_vaultList != null)
            {
                _vaultList.BackColor = palette.InputFill;
                _vaultList.ForeColor = palette.TextPrimary;
            }
            // Re-pin standard type ramp (AutoScale must never inflate).
            foreach (Label label in _wrapLabels)
            {
                if (label.Font != null &&
                    label.Font.FontFamily.Name.IndexOf("Mono", StringComparison.OrdinalIgnoreCase) < 0 &&
                    label.Font.FontFamily.Name.IndexOf("Consolas", StringComparison.OrdinalIgnoreCase) < 0)
                    Typography.Pin(label,
                        label.Tag as string == "secondary" ? Typography.DescPt : Typography.LabelPt,
                        label.Tag as string == "secondary"
                            ? Typography.Weight.Regular : Typography.Weight.Semibold);
            }
        }
    }
}
