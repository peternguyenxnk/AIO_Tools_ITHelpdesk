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
    ///  3 License Commands — curated Check/Manage/KMS rows (Windows
    ///    CMD slmgr.vbs, PowerShell CIM checks, Office CMD ospp.vbs).
    ///    COPY-ONLY: left-click copies the exact command (top-field
    ///    values validated + substituted first) and NEVER runs it;
    ///    the owner pastes into their own elevated CMD/PowerShell.
    ///    UI text is app-language only (EN or VN, never both).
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
        Panel _commandScroll;
        Label _commandIntro;
        int _commandRowCount;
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
                L("SOFTWARE & LICENSE", "PHẦN MỀM & BẢN QUYỀN"),
                L("Software & License", "Phần mềm & Bản quyền"),
                L("Installed-software inventory, activation state, and old-software review hints.",
                  "Danh sách phần mềm đã cài, trạng thái kích hoạt và gợi ý rà soát phần mềm cũ.")), 0, 0);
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

        // App-language only (owner rule, 2026-12-19): every label,
        // description, hover and status shows EN or VN, never both
        // side by side. VN app language -> VN; anything else -> EN
        // (documented fallback, same as the HTML report).
        static bool Vn
        {
            get
            {
                return OptionsHelper.CurrentOptions != null &&
                    OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
            }
        }
        static string L(string english, string vietnamese)
        {
            return Vn ? vietnamese : english;
        }

        void Hover(Control control, string english, string vietnamese)
        {
            _toolTip.SetToolTip(control, L(english, vietnamese));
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
            root.Controls.Add(Explain(L(
                "From the Windows Uninstall registry (HKLM/HKCU, 64-bit + 32-bit views). " +
                "Size is the installer's EstimatedSize and can be missing/wrong - treat as a hint. " +
                "CSV export contains NO license keys.",
                "Từ registry gỡ cài đặt của Windows (HKLM/HKCU, bản 64-bit + 32-bit). " +
                "Dung lượng là EstimatedSize của trình cài đặt, có thể thiếu/sai - chỉ là gợi ý. " +
                "Xuất CSV không chứa khóa bản quyền.")), 0, 0);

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
            TabPage page = new TabPage(L("2 · License & Activation", "2 · Bản quyền & Kích hoạt"));
            TableLayoutPanel root = AutoRows();
            root.Controls.Add(Explain(L(
                "FULL KEY - what Windows actually exposes: the OA3 firmware key (embedded by the " +
                "manufacturer) is shown in full when present. The installed Windows key and the " +
                "Office key are exposed by Microsoft as partial last-5 only, so only the last 5 " +
                "can be shown - the full installed key is not readable through any documented " +
                "interface and this app never decodes DigitalProductId. A digital license linked " +
                "to your Microsoft account may have no full key at all; activation then lives in " +
                "Settings > System > Activation. If you know a full key (retail box, volume " +
                "agreement), save it in the encrypted vault below. Keys are never logged, " +
                "exported or reported; copy is always an explicit click.",
                "KHÓA ĐẦY ĐỦ - Windows thực sự cho xem gì: khóa OA3 trong firmware (nhà sản xuất " +
                "nhúng sẵn) hiện đầy đủ nếu có. Khóa Windows đang cài và khóa Office, Microsoft " +
                "chỉ cho xem 5 ký tự cuối nên chỉ hiện được 5 ký tự cuối - không có giao diện " +
                "chính thức nào đọc được khóa đầy đủ đang cài và ứng dụng này không bao giờ giải " +
                "mã DigitalProductId. Bản quyền số gắn với tài khoản Microsoft có thể không có " +
                "khóa đầy đủ nào; khi đó xem tại Settings > System > Activation. Nếu bạn biết " +
                "khóa đầy đủ (hộp bán lẻ, hợp đồng volume), hãy lưu vào kho mã hóa bên dưới. " +
                "Khóa không bao giờ bị ghi log, xuất file hay đưa vào báo cáo.")), 0, 0);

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

            _licenseDetail = PanelUi.LogBox(L(
                "Select a license row. Admin commands are on the '3 · License Commands' " +
                "subtab: click a command row to copy it (copy-only, never auto-run), then " +
                "paste it into your own elevated CMD/PowerShell.",
                "Chọn một dòng bản quyền. Lệnh quản trị ở tab con '3 · Lệnh bản quyền': " +
                "nhấp một dòng lệnh để sao chép (chỉ sao chép, không bao giờ tự chạy), " +
                "rồi dán vào CMD/PowerShell nâng quyền của bạn."));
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
                L("My key vault (optional, DPAPI-encrypted)", "Kho khóa của tôi (tùy chọn, mã hóa DPAPI)"),
                Typography.SectionPt, Typography.Weight.Semibold, false);
            title.Margin = new Padding(0, 0, 0, Draw.SI(2));
            box.Controls.Add(title, 0, 0);
            box.Controls.Add(Explain(L(
                "Only for full keys you type yourself. Encrypted with Windows DPAPI for your " +
                "user account on this machine only; never logged/exported/reported.",
                "Chỉ dành cho khóa đầy đủ bạn tự nhập. Mã hóa DPAPI cho tài khoản của bạn " +
                "trên máy này; không ghi log/xuất/báo cáo.")), 0, 1);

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
                L("Label (e.g. Windows Pro retail)", "Nhãn (vd. Windows Pro retail)"),
                "A name you recognize. Stored encrypted with the key.",
                "Tên dễ nhớ. Lưu mã hóa cùng khóa.", false);
            _vaultKeyInput = LabeledInput(grid, 1,
                L("Full product key (XXXXX-…)", "Khóa đầy đủ (XXXXX-…)"),
                "5 groups of 5 characters. Masked while typing; validated before saving.",
                "5 nhóm, mỗi nhóm 5 ký tự. Che khi gõ; kiểm tra trước khi lưu.", true);

            TableLayoutPanel savedCell = LabeledCell(
                L("Saved keys (masked)", "Khóa đã lưu (đã che)"));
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
            label.Dock = DockStyle.Fill;
            label.AutoSize = false;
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
                SetStatus(L("Enter a short label for the vault key first.", "Nhập nhãn ngắn cho khóa trước."));
                return;
            }
            if (!LicenseAdminHelper.IsValidKey(key))
            {
                SetStatus(L("Enter a valid 5x5 product key (XXXXX-XXXXX-XXXXX-XXXXX-XXXXX).", "Nhập khóa 5x5 hợp lệ (XXXXX-XXXXX-XXXXX-XXXXX-XXXXX)."));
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
            SetStatus(L("Key saved to DPAPI vault (masked, ending ",
                    "Đã lưu khóa vào kho DPAPI (đã che, đuôi ") +
                key.Substring(key.Length - 5) + ").");
        }

        void ShowVaultEntry()
        {
            LicenseKeyVault.Entry entry = SelectedVaultEntry();
            if (entry == null)
            {
                SetStatus(L("Select a saved vault key first.", "Chọn khóa đã lưu trước."));
                return;
            }
            _licenseDetail.Text = entry.Label + "\r\n\r\n" + entry.Key +
                L("\r\n\r\nVault key REVEALED on screen (explicit Show). ",
                  "\r\n\r\nKhóa trong kho ĐANG HIỆN trên màn hình (bạn bấm Hiện). ") +
                L("Hide it by selecting a license row.", "Ẩn bằng cách chọn một dòng bản quyền.");
            SetStatus(L("Vault key shown on explicit request.", "Đã hiện khóa theo yêu cầu."));
        }

        void CopyVaultEntry()
        {
            LicenseKeyVault.Entry entry = SelectedVaultEntry();
            if (entry == null)
            {
                SetStatus(L("Select a saved vault key first.", "Chọn khóa đã lưu trước."));
                return;
            }
            try
            {
                Clipboard.SetText(entry.Key);
                SetStatus(L("Vault key copied. Clear clipboard after use.", "Đã sao chép khóa; xóa clipboard sau khi dùng."));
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
                SetStatus(L("Select a saved vault key first.", "Chọn khóa đã lưu trước."));
                return;
            }
            DialogResult result = MessageBox.Show(this,
                L("Delete vault entry '", "Xóa khóa '") + entry.Label +
                L("' (ending ", "' (đuôi ") + entry.Last5 +
                L(")? This cannot be undone.", ")? Không hoàn tác được."),
                L("License key vault", "Kho khóa bản quyền"),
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
            SetStatus(L("Vault entry deleted.", "Đã xóa khóa khỏi kho."));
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
            TabPage page = new TabPage(L("3 · License Commands", "3 · Lệnh bản quyền"));
            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Margin = new Padding(0),
                Padding = new Padding(Draw.SI(20), Draw.SI(12), Draw.SI(20), Draw.SI(12))
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _commandIntro = Explain(L(
                "COPY-ONLY: left-click a command row to copy the exact command to the " +
                "clipboard. This app never runs it and never opens CMD/PowerShell for you - " +
                "paste it into your own elevated CMD (Windows/Office rows) or PowerShell " +
                "(PowerShell rows) and press Enter yourself. Values in the fields below are " +
                "validated and substituted into the copied command; a missing/invalid value " +
                "blocks the copy. KMS host is only your organization server that you type - " +
                "never a public KMS.",
                "CHỈ SAO CHÉP: nhấp chuột trái vào một dòng lệnh để sao chép lệnh chính xác " +
                "vào clipboard. Ứng dụng này không bao giờ chạy lệnh và không tự mở " +
                "CMD/PowerShell - bạn dán vào CMD nâng quyền (dòng Windows/Office) hoặc " +
                "PowerShell (dòng PowerShell) của mình rồi tự nhấn Enter. Giá trị trong các ô " +
                "bên dưới được kiểm tra và thay vào lệnh đã sao chép; giá trị thiếu/sai sẽ " +
                "chặn sao chép. Máy chủ KMS chỉ là máy chủ của tổ chức bạn tự nhập - không " +
                "bao giờ dùng KMS công cộng."));
            _commandIntro.Dock = DockStyle.Fill;
            _commandIntro.AutoSize = false;
            _commandIntro.Height = Draw.SI(54);
            root.Controls.Add(_commandIntro, 0, 0);

            // Top fields: substituted into the copied command after
            // validation (no prompt dialog, no auto-run).
            TableLayoutPanel inputs = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 2,
                Margin = new Padding(0, Draw.SI(4), 0, Draw.SI(2)),
                Padding = new Padding(0)
            };
            inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34f));
            inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34f));
            inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 14f));
            inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18f));
            inputs.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            inputs.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _keyInput = LabeledInput(inputs, 0,
                L("Product key (XXXXX-…)", "Khóa sản phẩm (XXXXX-…)"),
                "What it is: 5x5 key substituted into Install/Change Key commands when copied. Masked; validated first; never logged. Clear the clipboard after pasting a command that contains it.",
                "Là gì: khóa 5x5 được thay vào lệnh Cài/Đổi khóa khi sao chép. Che khi gõ; kiểm tra trước; không ghi log. Xóa clipboard sau khi dán lệnh có chứa khóa.", true);
            _kmsHostInput = LabeledInput(inputs, 1,
                L("Organization KMS host", "Máy chủ KMS của tổ chức"),
                "What it is: your organization KMS server name/IP, substituted into Set KMS host commands. No public KMS is suggested or bundled.",
                "Là gì: tên/IP máy chủ KMS của tổ chức bạn, thay vào lệnh Đặt máy chủ KMS. Không gợi ý/kèm KMS công cộng.", false);
            _kmsPortInput = LabeledInput(inputs, 2,
                L("KMS port", "Cổng KMS"),
                "What it is: KMS TCP port, default 1688, valid 1-65535. Substituted into Set KMS commands.",
                "Là gì: cổng TCP KMS, mặc định 1688, hợp lệ 1-65535. Thay vào lệnh Đặt KMS.", false);
            _kmsPortInput.Text = "1688";
            _officeLast5Input = LabeledInput(inputs, 3,
                L("Office last 5", "5 ký tự cuối Office"),
                "What it is: last 5 characters of the Office key to uninstall (see Office Status first).",
                "Là gì: 5 ký tự cuối khóa Office cần gỡ (xem Trạng thái Office trước).", false);
            root.Controls.Add(inputs, 0, 1);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton refreshBtn = PanelUi.Button(
                L("Re-check ospp.vbs", "Kiểm tra lại ospp.vbs"), 200,
                ButtonKind.Standard, () => { BuildCommandRows(); SetStatus(OsppStatusText()); });
            Hover(refreshBtn,
                "What it does: re-checks the documented ospp.vbs locations and rebuilds the command rows.\nClick: refresh only; nothing is copied or run.\nCaution: none - read-only check.",
                "Là gì: kiểm tra lại các vị trí ospp.vbs theo tài liệu và dựng lại các dòng lệnh.\nKhi bấm: chỉ làm mới; không sao chép/chạy gì.\nLưu ý: không có - chỉ kiểm tra đọc.");
            _osppStatus = PanelUi.Label(OsppStatusText(), Typography.DescPt,
                Typography.Weight.Regular, true);
            bar.Controls.AddRange(new Control[] { refreshBtn, _osppStatus });
            root.Controls.Add(bar, 0, 2);

            Panel scroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            _commandScroll = scroll;
            _commandRowsHost = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            _commandRowsHost.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            scroll.Controls.Add(_commandRowsHost);
            scroll.Resize += (s, e) =>
            {
                int w = Math.Max(Draw.SI(280),
                    scroll.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - Draw.SI(4));
                if (_commandRowsHost.Width != w) _commandRowsHost.Width = w;
                if (_commandIntro != null)
                    _commandIntro.MaximumSize = new Size(Math.Max(Draw.SI(280), w), 0);
                UpdateWrapWidths(Math.Max(Draw.SI(240), w - Draw.SI(36)));
                LogCommandGeometry("resize");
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
                ? L("ospp.vbs found: ", "Đã tìm thấy ospp.vbs: ") + ospp
                : L("ospp.vbs NOT found - Office rows explain why; no fake command is copied.",
                    "Không tìm thấy ospp.vbs - dòng Office sẽ giải thích; không sao chép lệnh giả.");
        }

        static string GroupHeaderText(string group, string category)
        {
            string cat = category == "Check" ? L("Check", "Kiểm tra")
                : category == "Manage" ? L("Manage", "Quản lý") : "KMS";
            string tool = group == "Windows" ? "Windows — slmgr.vbs (CMD)"
                : group == "Office" ? "Office — ospp.vbs (CMD)"
                : "PowerShell";
            return tool + " · " + cat;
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
            List<LicenseAdminHelper.CommandDef> catalog =
                LicenseAdminHelper.Catalog();
            int winCount = 0, psCount = 0, officeCount = 0;
            foreach (LicenseAdminHelper.CommandDef item in catalog)
            {
                if (item.Group == "Windows") winCount++;
                else if (item.Group == "PowerShell") psCount++;
                else if (item.Group == "Office") officeCount++;
            }
            AppLog.Info("license", "command catalog count=" + catalog.Count +
                " windows=" + winCount + " powershell=" + psCount +
                " office=" + officeCount + " first=" +
                (catalog.Count > 0 ? catalog[0].Id : "none") + " last=" +
                (catalog.Count > 0 ? catalog[catalog.Count - 1].Id : "none"));
            foreach (LicenseAdminHelper.CommandDef def in catalog)
            {
                string groupKey = def.Group + "|" + def.Category;
                if (groupKey != currentGroup)
                {
                    currentGroup = groupKey;
                    Label header = PanelUi.Label(
                        GroupHeaderText(def.Group, def.Category),
                        Typography.SectionPt, Typography.Weight.Semibold, false);
                    header.Dock = DockStyle.Fill;
                    header.AutoSize = false;
                    header.TextAlign = ContentAlignment.BottomLeft;
                    header.Margin = new Padding(0, Draw.SI(6), 0, Draw.SI(4));
                    AddCommandRow(header, row++);
                    if (def.Group == "Office" && def.Category == "Check" &&
                        LicenseAdminHelper.FindOspp().Length == 0)
                    {
                        Label missing = Explain(
                            LicenseAdminHelper.OsppNotFoundText(Vn));
                        AddCommandRow(missing, row++);
                    }
                }
                AddCommandRow(BuildCommandRow(def), row++);
            }
            _commandRowsHost.RowCount = row;
            _commandRowCount = _commandRowPanels.Count;
            _commandRowsHost.ResumeLayout(true);
            _commandRowsHost.PerformLayout();
            LogCommandGeometry("build");
            if (_osppStatus != null) _osppStatus.Text = OsppStatusText();
            ApplyTheme(ThemeManager.Current);
        }

        void AddCommandRow(Control control, int row)
        {
            // Explicit heights: a Dock=Fill panel inside an AutoSize
            // table row collapses to zero height (owner screenshot
            // b20261219.0924.52: heading visible, rows invisible).
            int height = control is Panel ? Draw.SI(64) : Draw.SI(34);
            control.Height = height;
            control.MinimumSize = new Size(0, height);
            _commandRowsHost.RowStyles.Add(
                new RowStyle(SizeType.Absolute, height));
            _commandRowsHost.Controls.Add(control, 0, row);
        }

        void LogCommandGeometry(string stage)
        {
            try
            {
                int firstHeight = _commandRowPanels.Count > 0
                    ? _commandRowPanels[0].Height : 0;
                int visibleRows = 0;
                foreach (Panel rowPanel in _commandRowPanels)
                    if (rowPanel.Visible && rowPanel.Enabled &&
                        rowPanel.Height > 0 && rowPanel.Width > 0)
                        visibleRows++;
                AppLog.Info("license", "command geometry " + stage +
                    " rows=" + _commandRowCount +
                    " host=" + (_commandRowsHost == null ? "null"
                        : _commandRowsHost.Width + "x" + _commandRowsHost.Height) +
                    " scroll=" + (_commandScroll == null ? "null"
                        : _commandScroll.ClientSize.Width + "x" +
                          _commandScroll.ClientSize.Height) +
                    " firstRowHeight=" + firstHeight +
                    " visibleEnabledRows=" + visibleRows);
            }
            catch (Exception) { /* geometry log must never break UI */ }
        }

        Control BuildCommandRow(LicenseAdminHelper.CommandDef def)
        {
            string command = LicenseAdminHelper.BuildCommand(def, null);
            bool available = command.Length > 0;
            string nameText = L(def.NameEn, def.NameVn);

            Panel panel = new Panel
            {
                Dock = DockStyle.Fill,
                Height = Draw.SI(64),
                MinimumSize = new Size(0, Draw.SI(64)),
                Margin = new Padding(0, 0, 0, Draw.SI(6)),
                Padding = new Padding(Draw.SI(10), Draw.SI(8), Draw.SI(10), Draw.SI(8)),
                Cursor = Cursors.Hand,
                AccessibleName = nameText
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
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(20)));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(16)));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(18)));

            Label name = PanelUi.Label(
                nameText + (def.Template.Length == 0 ? "  (/" + def.Option + ")" : string.Empty),
                Typography.LabelPt, Typography.Weight.Semibold, false);
            name.Dock = DockStyle.Fill;
            name.AutoSize = false;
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

            Label desc = Explain(L(def.DescEn, def.DescVn));
            desc.Dock = DockStyle.Fill;
            desc.AutoSize = false;
            desc.Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(2));
            grid.Controls.Add(desc, 0, 1);
            grid.SetColumnSpan(desc, 2);

            Label commandLabel = new Label
            {
                Text = available ? command
                    : L("ospp.vbs not found - click for the checked locations",
                        "Không tìm thấy ospp.vbs - nhấp để xem các vị trí đã kiểm tra"),
                AutoSize = false,
                Dock = DockStyle.Fill,
                Font = Typography.GetMono(Typography.DescPt),
                Tag = "primary",
                Margin = new Padding(0),
                Cursor = Cursors.Hand
            };
            grid.Controls.Add(commandLabel, 0, 2);
            Label copyHint = PanelUi.Label(
                L("Click to copy", "Nhấp để sao chép"),
                Typography.DescPt, Typography.Weight.Semibold, true);
            copyHint.AutoSize = true;
            copyHint.Margin = new Padding(Draw.SI(8), 0, 0, 0);
            copyHint.Cursor = Cursors.Hand;
            grid.Controls.Add(copyHint, 1, 2);

            _riskBadges.Add(badge);
            _wrapLabels.Add(name);
            _wrapLabels.Add(desc);
            _wrapLabels.Add(commandLabel);
            _commandRowPanels.Add(panel);

            EventHandler click = (s, e) => OnCommandRowClicked(def, panel);
            panel.Click += click;
            grid.Click += click;
            name.Click += click;
            desc.Click += click;
            commandLabel.Click += click;
            badge.Click += click;
            copyHint.Click += click;
            // Hover: What / Click / Don't / Caution, app language only.
            string hoverEn =
                "What it does: " + def.DescEn +
                "\n\nClick: copies the exact command to the clipboard ONLY - this app never runs it. Paste it into your own elevated " + def.Shell + " and press Enter yourself." +
                (def.Input != LicenseAdminHelper.InputKind.None
                    ? "\nThe value from the field above is validated and substituted into the copied command; missing/invalid blocks the copy."
                    : string.Empty) +
                "\n\nDon't: " + (def.Destructive
                    ? "do not paste/run it until you are sure - it changes licensing state and may need a restart or a valid key to recover."
                    : "nothing to avoid - read-only check; it changes no licensing state.") +
                "\n\nCaution: risk " + def.Risk + ". " +
                (def.Input == LicenseAdminHelper.InputKind.ProductKey
                    ? "The copied command contains the full key - clear the clipboard after use."
                    : "Review the copied command before pressing Enter.");
            string hoverVn =
                "Là gì: " + def.DescVn +
                "\n\nKhi bấm: chỉ sao chép lệnh chính xác vào clipboard - ứng dụng này không bao giờ chạy lệnh. Bạn dán vào " + def.Shell + " nâng quyền của mình rồi tự nhấn Enter." +
                (def.Input != LicenseAdminHelper.InputKind.None
                    ? "\nGiá trị trong ô nhập ở trên được kiểm tra và thay vào lệnh đã sao chép; thiếu/sai sẽ chặn sao chép."
                    : string.Empty) +
                "\n\nĐừng: " + (def.Destructive
                    ? "đừng dán/chạy cho đến khi chắc chắn - lệnh thay đổi trạng thái bản quyền, có thể cần khởi động lại hoặc khóa hợp lệ để khôi phục."
                    : "không có gì phải tránh - chỉ kiểm tra đọc; không thay đổi trạng thái bản quyền.") +
                "\n\nLưu ý: mức rủi ro " + def.Risk + ". " +
                (def.Input == LicenseAdminHelper.InputKind.ProductKey
                    ? "Lệnh đã sao chép chứa khóa đầy đủ - xóa clipboard sau khi dùng."
                    : "Xem lại lệnh đã sao chép trước khi nhấn Enter.");
            Hover(panel, hoverEn, hoverVn);
            Hover(commandLabel, hoverEn, hoverVn);
            Hover(name, hoverEn, hoverVn);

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

        // Reads + validates the top field for this command. Returns
        // false (with a status message + focus) when the value is
        // missing/invalid: the copy is blocked, never a placeholder.
        bool TryTopFieldArgument(LicenseAdminHelper.CommandDef def,
            out string argument)
        {
            argument = null;
            string problem = null;
            Control focus = null;
            switch (def.Input)
            {
                case LicenseAdminHelper.InputKind.None:
                    return true;
                case LicenseAdminHelper.InputKind.ProductKey:
                {
                    string value = (_keyInput.Text ?? string.Empty)
                        .Trim().ToUpperInvariant();
                    if (LicenseAdminHelper.IsValidKey(value)) argument = value;
                    else
                    {
                        problem = L("Not copied: enter a valid 5x5 product key in the Product key field above first.",
                                    "Chưa sao chép: nhập khóa 5x5 hợp lệ vào ô Khóa sản phẩm ở trên trước.");
                        focus = _keyInput;
                    }
                    break;
                }
                case LicenseAdminHelper.InputKind.KmsHost:
                {
                    string value = (_kmsHostInput.Text ?? string.Empty).Trim();
                    if (LicenseAdminHelper.IsValidHost(value)) argument = value;
                    else
                    {
                        problem = L("Not copied: enter your organization KMS host in the field above first.",
                                    "Chưa sao chép: nhập máy chủ KMS của tổ chức vào ô ở trên trước.");
                        focus = _kmsHostInput;
                    }
                    break;
                }
                case LicenseAdminHelper.InputKind.KmsPort:
                {
                    int port;
                    if (LicenseAdminHelper.IsValidPort(_kmsPortInput.Text, out port) &&
                        !string.IsNullOrWhiteSpace(_kmsPortInput.Text))
                        argument = port.ToString(CultureInfo.InvariantCulture);
                    else
                    {
                        problem = L("Not copied: enter a KMS port 1-65535 (default 1688) in the Port field above.",
                                    "Chưa sao chép: nhập cổng KMS 1-65535 (mặc định 1688) vào ô Cổng ở trên.");
                        focus = _kmsPortInput;
                    }
                    break;
                }
                case LicenseAdminHelper.InputKind.KmsHostPort:
                {
                    string host = (_kmsHostInput.Text ?? string.Empty).Trim();
                    int port;
                    if (!LicenseAdminHelper.IsValidHost(host))
                    {
                        problem = L("Not copied: enter your organization KMS host in the field above first.",
                                    "Chưa sao chép: nhập máy chủ KMS của tổ chức vào ô ở trên trước.");
                        focus = _kmsHostInput;
                    }
                    else if (!LicenseAdminHelper.IsValidPort(_kmsPortInput.Text, out port))
                    {
                        problem = L("Not copied: KMS port must be 1-65535 (default 1688).",
                                    "Chưa sao chép: cổng KMS phải từ 1-65535 (mặc định 1688).");
                        focus = _kmsPortInput;
                    }
                    else argument = host + ":" +
                        port.ToString(CultureInfo.InvariantCulture);
                    break;
                }
                case LicenseAdminHelper.InputKind.OfficeLast5:
                {
                    string value = (_officeLast5Input.Text ?? string.Empty)
                        .Trim().ToUpperInvariant();
                    if (LicenseAdminHelper.IsValidLast5(value)) argument = value;
                    else
                    {
                        problem = L("Not copied: enter exactly the last 5 characters of the Office key in the field above.",
                                    "Chưa sao chép: nhập đúng 5 ký tự cuối khóa Office vào ô ở trên.");
                        focus = _officeLast5Input;
                    }
                    break;
                }
            }
            if (problem != null)
            {
                SetStatus(problem);
                if (focus != null) focus.Focus();
                return false;
            }
            return true;
        }

        void OnCommandRowClicked(LicenseAdminHelper.CommandDef def, Control anchor)
        {
            // Honest not-found: never copy a command pointing at a
            // script that does not exist on this machine.
            if (def.Group == "Office" && LicenseAdminHelper.FindOspp().Length == 0)
            {
                MessageBox.Show(this, LicenseAdminHelper.OsppNotFoundText(Vn),
                    "Office ospp.vbs", MessageBoxButtons.OK, MessageBoxIcon.Information);
                SetStatus(L("ospp.vbs not found; nothing copied.",
                            "Không tìm thấy ospp.vbs; chưa sao chép gì."));
                return;
            }
            if (def.Group == "Windows" && def.Template.Length == 0 &&
                !System.IO.File.Exists(LicenseAdminHelper.SlmgrPath))
            {
                MessageBox.Show(this,
                    L("slmgr.vbs not found at ", "Không tìm thấy slmgr.vbs tại ") +
                    LicenseAdminHelper.SlmgrPath +
                    L(". Nothing was copied.", ". Chưa sao chép gì."),
                    "Windows slmgr.vbs", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string argument;
            if (!TryTopFieldArgument(def, out argument)) return;

            string command = LicenseAdminHelper.BuildCommand(def, argument);
            if (command.Length == 0)
            {
                SetStatus(L("Command unavailable on this machine; nothing copied.",
                            "Lệnh không khả dụng trên máy này; chưa sao chép gì."));
                return;
            }

            try
            {
                Clipboard.SetText(command);
            }
            catch (Exception ex)
            {
                SetStatus(L("Clipboard copy failed safely: ",
                            "Sao chép clipboard thất bại an toàn: ") + ex.GetType().Name);
                return;
            }
            // The key field is single-use: clear it once copied so a
            // full key does not sit in the UI.
            if (def.Input == LicenseAdminHelper.InputKind.ProductKey && _keyInput != null)
                _keyInput.Clear();

            string toast = L("Copied - paste into elevated ", "Đã sao chép - dán vào ") +
                def.Shell + L(" and press Enter yourself. Nothing was run.",
                              " nâng quyền rồi tự nhấn Enter. Chưa chạy gì cả.");
            SetStatus("✓ " + L(def.NameEn, def.NameVn) + ": " + toast +
                (def.Input == LicenseAdminHelper.InputKind.ProductKey
                    ? L(" Clear the clipboard after use.", " Xóa clipboard sau khi dùng.")
                    : string.Empty));
            // Toast-style teaching tip anchored at the row (status
            // line above carries the same text persistently).
            try { TipBubble.ShowHover(anchor, L("Copied", "Đã sao chép"), toast); }
            catch (Exception) { /* status line already reported it */ }
            AppLog.Info("license", "command copied (not run): " + def.Id);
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
            root.Controls.Add(Explain(L(
                "Review hints ONLY: programs installed more than 180 days ago. Windows does not " +
                "expose a documented per-app last-used time, and this app does not read usage " +
                "traces (UserAssist etc.), so last-used is honestly UNKNOWN. Old does not mean " +
                "unused - drivers, runtimes and rarely-opened tools belong here too. Nothing is " +
                "auto-uninstalled; use Windows Settings after checking.",
                "Chỉ là gợi ý rà soát: chương trình cài hơn 180 ngày trước. Windows không " +
                "công khai thời gian dùng lần cuối của từng ứng dụng và ứng dụng này không đọc " +
                "dấu vết sử dụng (UserAssist...), nên lần dùng cuối là KHÔNG RÕ. Cũ không có " +
                "nghĩa là không dùng - driver, runtime và công cụ ít mở cũng nằm ở đây. Không " +
                "tự gỡ gì cả; kiểm tra rồi dùng Windows Settings.")), 0, 0);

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
            if (_commandIntro != null)
                _commandIntro.ForeColor = palette.TextSecondary;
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
