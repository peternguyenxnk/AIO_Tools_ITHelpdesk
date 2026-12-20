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
    ///  3 License Commands — curated Check/Manage/KMS cards (Windows
    ///    CMD slmgr.vbs, PowerShell CIM checks, Office CMD ospp.vbs).
    ///    COPY-ONLY: the [Copy] button beside each title copies the
    ///    exact command (top-field values validated + substituted
    ///    live into a selectable read-only command box) and NEVER
    ///    runs it; the owner pastes into their own elevated
    ///    CMD/PowerShell. Row-click copy was removed (owner,
    ///    2026-12-19). UI text is app-language only (EN or VN).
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

        Label _activationSummary;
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
        readonly List<Label> _statusBadges = new List<Label>();
        readonly List<Label> _commandBodyLabels = new List<Label>();
        readonly List<Label> _commandHeaders = new List<Label>();
        readonly List<CommandRowUi> _commandRows = new List<CommandRowUi>();
        readonly List<Label> _wrapLabels = new List<Label>();

        // One License Commands card's live controls, so top-field
        // edits can refresh substitution / Copy enablement in place
        // without rebuilding (and losing scroll position).
        sealed class CommandRowUi {
            public LicenseAdminHelper.CommandDef Def;
            public Panel Card;
            public FluentButton CopyButton;
            public FluentButton DetailsButton;
            public Label Detail;
            public TextBox CommandBox;
            public Label Reason;
        }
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
                    // Command-card body labels get their wrap width
                    // from the scroll host (card inner width), not
                    // the whole panel, or text could run under the
                    // Copy button/badges.
                    if (!_commandBodyLabels.Contains(label) &&
                        label.MaximumSize.Width != w)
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
            _status = PanelUi.Label(I18n.T("Open this tab to load inventory."), 9f,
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
            return I18n.Pick(english, vietnamese);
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
            TabPage page = new TabPage(I18n.T("1 · Installed Software"));
            TableLayoutPanel root = PanelUi.Rows(58, 42, 0, 72);
            root.Controls.Add(Explain(L(
                "From the Windows Uninstall registry (HKLM/HKCU, 64-bit + 32-bit views). " +
                "Size is the installer's EstimatedSize and can be missing/wrong - treat as a hint. " +
                "CSV export contains NO license keys.",
                "Từ registry gỡ cài đặt của Windows (HKLM/HKCU, bản 64-bit + 32-bit). " +
                "Dung lượng là EstimatedSize của trình cài đặt, có thể thiếu/sai - chỉ là gợi ý. " +
                "Xuất CSV không chứa khóa bản quyền.")), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton refreshBtn = PanelUi.Button(I18n.T("Refresh Inventory"), 170,
                ButtonKind.Primary, RefreshAll);
            FluentButton csvBtn = PanelUi.Button(I18n.T("Export CSV (no keys)"), 190,
                ButtonKind.Standard, ExportCsv);
            _searchBox = new TextBox
            {
                Width = Draw.SI(240),
                Font = Typography.Get(Typography.LabelPt, Typography.Weight.Regular),
                Margin = new Padding(Draw.SI(8), Draw.SI(4), Draw.SI(8), Draw.SI(4))
            };
            _searchBox.TextChanged += (s, e) => RenderSoftware();
            Label searchLabel = PanelUi.Label(I18n.T("Search:"), Typography.LabelPt,
                Typography.Weight.Regular, false);
            Hover(csvBtn,
                "What it does: saves name/version/publisher/date/size CSV.\nCaution: no keys are ever included.",
                "Xuất CSV phần mềm, không bao giờ chứa khóa bản quyền.");
            bar.Controls.AddRange(new Control[]
                { refreshBtn, csvBtn, searchLabel, _searchBox });
            root.Controls.Add(bar, 0, 1);

            _softwareList = PanelUi.ListView(
                new[] { I18n.T("Name"), I18n.T("Version"), I18n.T("Publisher"), I18n.T("Installed"), I18n.T("Size"), I18n.T("Source") },
                new[] { 340, 140, 220, 110, 110, 150 });
            _softwareList.SelectedIndexChanged += (s, e) => UpdateSoftwareDetail();
            root.Controls.Add(_softwareList, 0, 2);

            _softwareDetail = PanelUi.LogBox(I18n.T("Select a row for detail and observation."));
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
            FluentButton revealBtn = PanelUi.Button(I18n.T("Show / Hide Keys"), 170,
                ButtonKind.Primary, ToggleReveal);
            FluentButton copyBtn = PanelUi.Button(I18n.T("Copy Selected Key"), 180,
                ButtonKind.Standard, CopyRevealedKey);
            Hover(revealBtn,
                "What it does: shows/hides own-machine keys on this tab.\nCaution: anyone seeing your screen can read revealed keys.",
                "Hiện/ẩn khóa của máy này. Cẩn thận người nhìn màn hình.");
            Hover(copyBtn,
                "What it does: copies the selected shown key to clipboard.\nCaution: clipboard is readable by other apps; clear it after use.",
                "Sao chép khóa đã chọn vào clipboard; hãy xóa clipboard sau khi dùng.");
            bar.Controls.AddRange(new Control[] { revealBtn, copyBtn });
            root.Controls.Add(BuildActivationCard(), 0, 1);
            root.Controls.Add(bar, 0, 2);

            _licenseList = PanelUi.ListView(
                new[] { I18n.T("Product"), I18n.T("Status"), I18n.T("Key (own machine)") },
                new[] { 360, 220, 360 });
            _licenseList.SelectedIndexChanged += (s, e) => UpdateLicenseDetail();
            root.Controls.Add(_licenseList, 0, 3);

            _licenseDetail = PanelUi.LogBox(L(
                "Select a license row. Admin commands are on the '3 · License Commands' " +
                "subtab: click a command row to copy it (copy-only, never auto-run), then " +
                "paste it into your own elevated CMD/PowerShell.",
                "Chọn một dòng bản quyền. Lệnh quản trị ở tab con '3 · Lệnh bản quyền': " +
                "nhấp một dòng lệnh để sao chép (chỉ sao chép, không bao giờ tự chạy), " +
                "rồi dán vào CMD/PowerShell nâng quyền của bạn."));
            root.Controls.Add(_licenseDetail, 0, 4);

            root.Controls.Add(BuildVaultSection(), 0, 5);
            page.Controls.Add(root);
            return page;
        }


        // Windows activation summary card: edition, license channel,
        // status, masked partial key and grace/evaluation end, read
        // from the documented SoftwareLicensingProduct WMI class.
        // Legitimate status reporting only - no key is installed,
        // changed or bypassed here, and the full installed key is
        // never shown (Windows only exposes the last five characters).
        Control BuildActivationCard()
        {
            TableLayoutPanel box = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Margin = new Padding(0, Draw.SI(2), 0, Draw.SI(6)),
                Padding = new Padding(0)
            };
            box.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            box.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            box.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            box.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label title = PanelUi.Label(I18n.T("Windows activation"),
                Typography.SectionPt, Typography.Weight.Semibold, false);
            title.Margin = new Padding(0, 0, 0, Draw.SI(2));
            box.Controls.Add(title, 0, 0);

            _activationSummary = Explain(L(
                "Reading Windows activation status...",
                "Đang đọc trạng thái kích hoạt Windows..."));
            box.Controls.Add(_activationSummary, 0, 1);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton refresh = PanelUi.Button(
                I18n.T("Refresh Activation"), 190, ButtonKind.Standard,
                RefreshAll);
            Hover(refresh,
                "Re-reads edition, channel, status and masked partial key (read-only).",
                "Đọc lại phiên bản, kênh, trạng thái và khóa một phần đã che (chỉ đọc).");
            FluentButton settings = PanelUi.Button(
                I18n.T("Open Activation Settings"), 230, ButtonKind.Standard,
                () => OpenExternal("ms-settings:activation"));
            Hover(settings,
                "Opens Settings > System > Activation, the authoritative place to " +
                "activate or troubleshoot with a legitimate key or digital license.",
                "Mở Settings > System > Activation, nơi chính thức để kích hoạt hoặc xử lý sự cố bằng khóa hợp lệ hay giấy phép số.");
            FluentButton help = PanelUi.Button(
                I18n.T("Microsoft Activation Help"), 240, ButtonKind.Standard,
                () => OpenExternal(
                    "https://support.microsoft.com/en-in/help/12440/windows-10-activate"));
            Hover(help,
                "Opens the official Microsoft support article about activating Windows.",
                "Mở bài hỗ trợ chính thức của Microsoft về kích hoạt Windows.");
            bar.Controls.AddRange(new Control[] { refresh, settings, help });
            box.Controls.Add(bar, 0, 2);
            return box;
        }

        void OpenExternal(string target)
        {
            try
            {
                System.Diagnostics.Process.Start(
                    new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = target,
                        UseShellExecute = true
                    });
            }
            catch (Exception ex)
            {
                SetStatus(L("Could not open: ", "Không mở được: ") + ex.Message);
            }
        }

        static string ActivationStatusLabel(int code)
        {
            switch (code)
            {
                case 0: return AboutContent.Pick("Not activated (unlicensed)",
                    "Chưa kích hoạt (chưa có giấy phép)", "未激活（无许可证）");
                case 1: return AboutContent.Pick("Activated (licensed)",
                    "Đã kích hoạt (có giấy phép)", "已激活（有许可证）");
                case 2: return AboutContent.Pick("Initial grace period",
                    "Thời gian ân hạn ban đầu", "初始宽限期");
                case 3: return AboutContent.Pick("Additional grace period",
                    "Thời gian ân hạn bổ sung", "附加宽限期");
                case 4: return AboutContent.Pick("Non-genuine grace period",
                    "Ân hạn không chính hãng", "非正版宽限期");
                case 5: return AboutContent.Pick("Notification (action needed)",
                    "Thông báo (cần xử lý)", "通知（需要处理）");
                case 6: return AboutContent.Pick("Extended grace period",
                    "Ân hạn mở rộng", "延长宽限期");
                default: return AboutContent.Pick("Unknown",
                    "Không rõ", "未知") + " (" + code + ")";
            }
        }

        void RenderActivation(WindowsActivationInfo info)
        {
            if (_activationSummary == null || info == null) return;
            if (info.Error.Length > 0 && info.StatusCode < 0)
            {
                _activationSummary.Text =
                    AboutContent.Pick(
                        "Activation status is not available from Windows licensing (",
                        "Không đọc được trạng thái kích hoạt từ dịch vụ bản quyền Windows (",
                        "无法从 Windows 许可服务读取激活状态（") +
                    info.Error + "). " +
                    AboutContent.Pick(
                        "Check Settings > System > Activation for the authoritative state.",
                        "Xem Settings > System > Activation để biết trạng thái chính thức.",
                        "请查看“设置 > 系统 > 激活”以获取权威状态。") +
                    (info.Edition.Length > 0
                        ? "\n" + AboutContent.Pick("Edition: ", "Phiên bản: ", "版本：") +
                          info.Edition
                        : string.Empty);
                return;
            }
            string text =
                AboutContent.Pick("Edition: ", "Phiên bản: ", "版本：") +
                (info.Edition.Length > 0 ? info.Edition
                    : info.ProductName.Length > 0 ? info.ProductName : "N/A") +
                "\n" +
                AboutContent.Pick("Status: ", "Trạng thái: ", "状态：") +
                ActivationStatusLabel(info.StatusCode) +
                "   ·   " +
                AboutContent.Pick("Channel: ", "Kênh: ", "渠道：") +
                (info.Channel.Length > 0 ? info.Channel : "Unknown") +
                "\n" +
                AboutContent.Pick("Installed key (masked): ",
                    "Khóa đang cài (đã che): ", "已安装密钥（已掩码）：") +
                (info.MaskedKey.Length > 0 ? info.MaskedKey
                    : AboutContent.Pick(
                        "not reported (digital license may have no key)",
                        "không được báo (giấy phép số có thể không có khóa)",
                        "未报告（数字许可证可能没有密钥）"));
            if (info.GraceMinutes > 0 &&
                (info.StatusCode != 1 || info.Channel.Contains("KMS")))
            {
                // Unlicensed/grace: time left to activate. Licensed
                // volume KMS client: time until it must renew with
                // the organization KMS host again.
                long days = (info.GraceMinutes + 1439) / 1440;
                text += "\n" + (info.StatusCode == 1
                    ? AboutContent.Pick(
                        "KMS renewal remaining: about ",
                        "Thời gian gia hạn KMS còn lại: khoảng ",
                        "KMS 续订剩余时间：约 ")
                    : AboutContent.Pick(
                        "Grace time remaining: about ",
                        "Thời gian ân hạn còn lại: khoảng ",
                        "剩余宽限时间：约 ")) + days +
                    AboutContent.Pick(" day(s).", " ngày.", " 天。") +
                    (info.StatusCode == 1
                        ? string.Empty
                        : AboutContent.Pick(
                            " Activate with a legitimate key or digital license " +
                            "before it runs out.",
                            " Hãy kích hoạt bằng khóa hợp lệ hoặc giấy phép số " +
                            "trước khi hết hạn.",
                            " 请在到期前用合法密钥或数字许可证激活。"));
            }
            if (info.EvaluationEnd.Length > 0)
                text += "\n" + AboutContent.Pick(
                    "Evaluation ends: ", "Bản dùng thử kết thúc: ", "评估版结束：") +
                    info.EvaluationEnd;
            _activationSummary.Text = text;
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
            FluentButton saveBtn = PanelUi.Button(I18n.T("Save to Vault"), 140,
                ButtonKind.Primary, SaveVaultEntry);
            FluentButton showBtn = PanelUi.Button(I18n.T("Show"), 90,
                ButtonKind.Standard, ShowVaultEntry);
            FluentButton copyVaultBtn = PanelUi.Button(I18n.T("Copy"), 90,
                ButtonKind.Standard, CopyVaultEntry);
            FluentButton deleteBtn = PanelUi.Button(I18n.T("Delete"), 90,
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
            label.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            label.AutoSize = true;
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
                RowCount = 5,
                Margin = new Padding(0),
                Padding = new Padding(Draw.SI(20), Draw.SI(12), Draw.SI(20), Draw.SI(12))
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            // Auto-height wrapped intro: MaximumSize follows the
            // available width on resize, so EN/VN text is measured,
            // never squeezed into a fixed-height row.
            _commandIntro = Explain(L(
                "COPY-ONLY: [Copy] copies the exact command in its box - this app never runs it. " +
                "Paste it into your own CMD/PowerShell (elevated when the card says Admin) and press Enter yourself. " +
                "Hover any card, or press Details, for purpose / when / result / risk / undo.",
                "CHỈ SAO CHÉP: [Sao chép] sao chép đúng lệnh trong ô - ứng dụng không bao giờ chạy lệnh. " +
                "Bạn dán vào CMD/PowerShell của mình (nâng quyền khi thẻ ghi Admin) rồi tự nhấn Enter. " +
                "Di chuột lên thẻ hoặc bấm Chi tiết để xem mục đích / khi dùng / kết quả / rủi ro / hoàn tác."));
            Hover(_commandIntro,
                "Values below are validated and substituted live; a missing/invalid value disables Copy and shows why. A command containing your product key shows it on screen - the key field is cleared after copying; clear the clipboard after use. KMS host is only your organization server that you type - never a public KMS.",
                "Giá trị bên dưới được kiểm tra và thay trực tiếp; thiếu/sai sẽ vô hiệu hóa Sao chép và hiển thị lý do. Lệnh chứa khóa sẽ hiển thị khóa trên màn hình - ô khóa được xóa sau khi sao chép; hãy xóa clipboard sau khi dùng. Máy chủ KMS chỉ là máy chủ tổ chức bạn tự nhập - không bao giờ dùng KMS công cộng.");
            _commandIntro.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            _commandIntro.AutoSize = true;
            root.Controls.Add(_commandIntro, 0, 0);
            root.Resize += (s, e) =>
            {
                int w = Math.Max(Draw.SI(280),
                    root.ClientSize.Width - root.Padding.Horizontal);
                if (_commandIntro.MaximumSize.Width != w)
                    _commandIntro.MaximumSize = new Size(w, 0);
            };

            // Top fields: substituted live into each command box
            // after validation (no prompt dialog, no auto-run).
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
                "What it is: 5x5 key substituted live into Install Key commands. Masked here, shown in the command box; validated first; never logged; cleared after copying. Clear the clipboard after pasting a command that contains it.",
                "Là gì: khóa 5x5 được thay trực tiếp vào lệnh Cài khóa. Che tại đây, hiển thị trong ô lệnh; kiểm tra trước; không ghi log; xóa sau khi sao chép. Xóa clipboard sau khi dán lệnh có chứa khóa.", true);
            _kmsHostInput = LabeledInput(inputs, 1,
                L("Organization KMS host", "Máy chủ KMS của tổ chức"),
                "What it is: your organization KMS server name/IP, substituted live into Set KMS host commands. No public KMS is suggested or bundled.",
                "Là gì: tên/IP máy chủ KMS của tổ chức bạn, thay trực tiếp vào lệnh Đặt máy chủ KMS. Không gợi ý/kèm KMS công cộng.", false);
            _kmsPortInput = LabeledInput(inputs, 2,
                L("KMS port", "Cổng KMS"),
                "What it is: KMS TCP port, default 1688, valid 1-65535. Substituted live into Set KMS commands.",
                "Là gì: cổng TCP KMS, mặc định 1688, hợp lệ 1-65535. Thay trực tiếp vào lệnh Đặt KMS.", false);
            _kmsPortInput.Text = "1688";
            _officeLast5Input = LabeledInput(inputs, 3,
                L("Office last 5", "5 ký tự cuối Office"),
                "What it is: last 5 characters of the Office key to uninstall (see Office Status first).",
                "Là gì: 5 ký tự cuối khóa Office cần gỡ (xem Trạng thái Office trước).", false);
            foreach (TextBox field in new[]
                { _keyInput, _kmsHostInput, _kmsPortInput, _officeLast5Input })
                field.TextChanged += (s, e) => RefreshCommandRows();
            Label inputsHeading = PanelUi.Label(
                L("Command values (validated, substituted live)",
                  "Giá trị lệnh (kiểm tra, thay trực tiếp)"),
                Typography.SectionPt, Typography.Weight.Semibold, false);
            inputsHeading.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            inputsHeading.AutoSize = true;
            inputsHeading.Margin = new Padding(0, Draw.SI(8), 0, Draw.SI(2));
            _commandHeaders.Add(inputsHeading);
            root.Controls.Add(inputsHeading, 0, 1);
            root.Controls.Add(inputs, 0, 2);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton refreshBtn = PanelUi.Button(
                L("Re-check ospp.vbs", "Kiểm tra lại ospp.vbs"), 200,
                ButtonKind.Standard, () => { BuildCommandRows(); SetStatus(OsppStatusText()); });
            Hover(refreshBtn,
                "What it does: re-checks the documented ospp.vbs locations and rebuilds the command cards.\nClick: refresh only; nothing is copied or run.\nCaution: none - read-only check.",
                "Là gì: kiểm tra lại các vị trí ospp.vbs theo tài liệu và dựng lại các thẻ lệnh.\nKhi bấm: chỉ làm mới; không sao chép/chạy gì.\nLưu ý: không có - chỉ kiểm tra đọc.");
            _osppStatus = PanelUi.Label(OsppStatusText(), Typography.DescPt,
                Typography.Weight.Regular, true);
            bar.Controls.AddRange(new Control[] { refreshBtn, _osppStatus });
            root.Controls.Add(bar, 0, 3);

            // Vertical scroll only; right inset keeps cards clear
            // of the scrollbar so nothing is covered/clipped.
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
                Padding = new Padding(0, 0, Draw.SI(12), 0)
            };
            _commandRowsHost.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            scroll.Controls.Add(_commandRowsHost);
            scroll.Resize += (s, e) =>
            {
                int w = Math.Max(Draw.SI(280),
                    scroll.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - Draw.SI(4));
                if (_commandRowsHost.Width != w) _commandRowsHost.Width = w;
                UpdateWrapWidths(Math.Max(Draw.SI(240),
                    w - _commandRowsHost.Padding.Horizontal - Draw.SI(24)));
                LogCommandGeometry("resize");
            };
            root.Controls.Add(scroll, 0, 4);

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
            _commandRows.Clear();
            _commandHeaders.Clear();
            _commandBodyLabels.Clear();
            _wrapLabels.Clear();
            _riskBadges.Clear();
            _statusBadges.Clear();
            int row = 0;
            string currentGroup = string.Empty;
            List<LicenseAdminHelper.CommandDef> catalog =
                LicenseAdminHelper.Catalog();
            int winCount = 0, psCount = 0, officeCount = 0;
            int verified = 0, conditional = 0, deprecated = 0;
            foreach (LicenseAdminHelper.CommandDef item in catalog)
            {
                if (item.Group == "Windows") winCount++;
                else if (item.Group == "PowerShell") psCount++;
                else if (item.Group == "Office") officeCount++;
                if (item.Status == "Verified") verified++;
                else if (item.Status == "Conditional") conditional++;
                else if (item.Status == "Deprecated") deprecated++;
            }
            AppLog.Info("license", "command catalog count=" + catalog.Count +
                " windows=" + winCount + " powershell=" + psCount +
                " office=" + officeCount + " verified=" + verified +
                " conditional=" + conditional + " deprecated=" + deprecated +
                " first=" + (catalog.Count > 0 ? catalog[0].Id : "none") +
                " last=" + (catalog.Count > 0 ? catalog[catalog.Count - 1].Id : "none"));
            foreach (LicenseAdminHelper.CommandDef def in catalog)
            {
                string groupKey = def.Group + "|" + def.Category;
                if (groupKey != currentGroup)
                {
                    currentGroup = groupKey;
                    int groupCount = 0;
                    foreach (LicenseAdminHelper.CommandDef item2 in catalog)
                        if (item2.Group == def.Group &&
                            item2.Category == def.Category) groupCount++;
                    Label header = PanelUi.Label(
                        GroupHeaderText(def.Group, def.Category) +
                        "  ·  " + groupCount,
                        Typography.SectionPt, Typography.Weight.Semibold, false);
                    header.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                    header.AutoSize = true;
                    header.Margin = new Padding(0, Draw.SI(14), 0, Draw.SI(6));
                    _commandHeaders.Add(header);
                    AddCommandRow(header, row++);
                    if (def.Group == "Office" && def.Category == "Check" &&
                        LicenseAdminHelper.FindOspp().Length == 0)
                    {
                        Label missing = Explain(
                            LicenseAdminHelper.OsppNotFoundText(Vn));
                        _commandBodyLabels.Add(missing);
                        _wrapLabels.Add(missing);
                        AddCommandRow(missing, row++);
                    }
                }
                AddCommandRow(BuildCommandRow(def), row++);
            }
            _commandRowsHost.RowCount = row;
            _commandRowCount = _commandRowPanels.Count;
            _commandRowsHost.ResumeLayout(true);
            _commandRowsHost.PerformLayout();
            RefreshCommandRows();
            LogCommandGeometry("build");
            if (_osppStatus != null) _osppStatus.Text = OsppStatusText();
            ApplyTheme(ThemeManager.Current);
        }

        void AddCommandRow(Control control, int row)
        {
            // AutoSize row: height is measured from the actual
            // wrapped text/font/DPI. No fixed text height and no
            // Dock=Fill child inside an AutoSize row (both caused
            // clipped/invisible rows in earlier screenshots).
            control.Anchor = AnchorStyles.Top | AnchorStyles.Left |
                AnchorStyles.Right;
            _commandRowsHost.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _commandRowsHost.Controls.Add(control, 0, row);
        }

        void LogCommandGeometry(string stage)
        {
            try
            {
                int firstHeight = _commandRowPanels.Count > 0
                    ? _commandRowPanels[0].Height : 0;
                int visibleRows = 0, copyEnabled = 0, minHeight = 0;
                foreach (Panel rowPanel in _commandRowPanels)
                {
                    if (rowPanel.Visible && rowPanel.Height > 0 &&
                        rowPanel.Width > 0)
                        visibleRows++;
                    if (minHeight == 0 || rowPanel.Height < minHeight)
                        minHeight = rowPanel.Height;
                }
                foreach (CommandRowUi ui in _commandRows)
                    if (ui.CopyButton != null && ui.CopyButton.Enabled)
                        copyEnabled++;
                int geometryIssues = _commandRowsHost != null &&
                    _commandRowsHost.Width > 0
                    ? PanelUi.AuditGeometry(_commandRowsHost,
                        "License.Commands") : -1;
                AppLog.Info("license", "command geometry " + stage +
                    " geometryIssues=" + geometryIssues +
                    " rows=" + _commandRowCount +
                    " host=" + (_commandRowsHost == null ? "null"
                        : _commandRowsHost.Width + "x" + _commandRowsHost.Height) +
                    " scroll=" + (_commandScroll == null ? "null"
                        : _commandScroll.ClientSize.Width + "x" +
                          _commandScroll.ClientSize.Height) +
                    " firstRowHeight=" + firstHeight +
                    " minRowHeight=" + minHeight +
                    " visibleRows=" + visibleRows +
                    " copyEnabled=" + copyEnabled);
            }
            catch (Exception) { /* geometry log must never break UI */ }
        }

        static string StatusText(LicenseAdminHelper.CommandDef def)
        {
            if (def.Status == "Conditional")
                return L("Conditional", "Có điều kiện");
            if (def.Status == "Deprecated")
                return L("Deprecated", "Đã lỗi thời");
            return L("Verified", "Đã xác minh");
        }

        static string DetailText(LicenseAdminHelper.CommandDef def)
        {
            // Detailed description, app language only: purpose /
            // when / result / admin / risk / undo (+ condition).
            string admin = def.RequiresAdmin
                ? L("required - paste into an elevated " + def.Shell,
                    "bắt buộc - dán vào " + def.Shell + " nâng quyền")
                : L("not required", "không bắt buộc");
            string text =
                L("Purpose: ", "Mục đích: ") + L(def.DescEn, def.DescVn) + "\n" +
                L("When: ", "Khi nào dùng: ") + L(def.WhenEn, def.WhenVn) + "\n" +
                L("Result: ", "Kết quả: ") + L(def.ResultEn, def.ResultVn) + "\n" +
                L("Admin: ", "Quyền admin: ") + admin +
                L("   ·   Risk: ", "   ·   Rủi ro: ") + def.Risk + "\n" +
                L("Undo: ", "Hoàn tác: ") + L(def.UndoEn, def.UndoVn);
            string note = L(def.StatusNoteEn, def.StatusNoteVn);
            if (note.Length > 0)
                text += "\n" + L("Condition: ", "Điều kiện: ") + note;
            return text;
        }

        static string OneLinePurpose(LicenseAdminHelper.CommandDef def)
        {
            string text = (L(def.DescEn, def.DescVn) ?? string.Empty)
                .Replace("\r", " ").Replace("\n", " ").Trim();
            int dot = text.IndexOf(". ", StringComparison.Ordinal);
            if (dot > 40) text = text.Substring(0, dot + 1);
            if (text.Length > 160)
                text = text.Substring(0, 157).TrimEnd() + "…";
            return text;
        }

        void ToggleCommandDetail(CommandRowUi ui)
        {
            if (ui == null || ui.Detail == null) return;
            ui.Detail.Visible = !ui.Detail.Visible;
            if (ui.DetailsButton != null)
                ui.DetailsButton.Text = ui.Detail.Visible
                    ? L("Hide", "Ẩn") : L("Details", "Chi tiết");
            if (ui.Card != null) ui.Card.PerformLayout();
            if (_commandRowsHost != null)
            {
                _commandRowsHost.PerformLayout();
                LogCommandGeometry(ui.Detail.Visible
                    ? "detail-open" : "detail-close");
            }
        }

        Control BuildCommandRow(LicenseAdminHelper.CommandDef def)
        {
            string nameText = L(def.NameEn, def.NameVn);

            Panel panel = new Panel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 0, 0, Draw.SI(10)),
                Padding = new Padding(Draw.SI(16), Draw.SI(12), Draw.SI(16), Draw.SI(12)),
                AccessibleName = nameText
            };
            panel.Paint += (s, e) =>
            {
                Palette p = ThemeManager.Current;
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                RectangleF r = new RectangleF(0.5f, 0.5f, Math.Max(2, panel.Width - 1.5f), Math.Max(2, panel.Height - 1.5f));
                using (System.Drawing.Drawing2D.GraphicsPath path = Draw.RoundedRect(r, Draw.S(10)))
                using (Pen borderPen = new Pen(p.Stroke, 1f))
                {
                    e.Graphics.DrawPath(borderPen, path);
                }
            };

            TableLayoutPanel grid = new TableLayoutPanel
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 4,
                RowCount = 5,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            for (int i = 0; i < 5; i++)
                grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // Row 0: Title (left) + Status badge + Risk badge + [Details] (right)
            Label name = PanelUi.Label(
                nameText + (def.Template.Length == 0 ? "  (/" + def.Option + ")" : string.Empty),
                Typography.LabelPt, Typography.Weight.Semibold, false);
            ThemeManager.SetRole(name, TextRole.Primary);
            name.Anchor = AnchorStyles.Left;
            name.AutoSize = true;
            name.Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(2));
            grid.Controls.Add(name, 0, 0);

            CommandRowUi ui = new CommandRowUi { Def = def, Card = panel };

            Label statusBadge = new Label
            {
                Text = StatusText(def),
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Font = Typography.Get(Typography.DescPt, Typography.Weight.Semibold),
                Padding = new Padding(Draw.SI(8), Draw.SI(2), Draw.SI(8), Draw.SI(2)),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(6), Draw.SI(2)),
                Tag = "status:" + def.Status
            };
            grid.Controls.Add(statusBadge, 1, 0);

            Label badge = new Label
            {
                Text = def.Risk,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Font = Typography.GetMono(8.5f, FontStyle.Bold),
                Padding = new Padding(Draw.SI(8), Draw.SI(2), Draw.SI(8), Draw.SI(2)),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(2)),
                Tag = "risk:" + def.Risk
            };
            grid.Controls.Add(badge, 2, 0);

            FluentButton detailsBtn = PanelUi.Button(
                L("Details", "Chi tiết"), 88, ButtonKind.Subtle,
                () => ToggleCommandDetail(ui));
            detailsBtn.Anchor = AnchorStyles.Right;
            detailsBtn.Margin = new Padding(0, 0, 0, Draw.SI(2));
            detailsBtn.AccessibleName = L("Details: ", "Chi tiết: ") + nameText;
            ui.DetailsButton = detailsBtn;
            grid.Controls.Add(detailsBtn, 3, 0);

            // Row 1: Clean muted one-line description
            Label desc = Explain(OneLinePurpose(def));
            ThemeManager.SetRole(desc, TextRole.Secondary);
            desc.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            desc.AutoSize = true;
            desc.AutoEllipsis = true;
            desc.Margin = new Padding(0, Draw.SI(2), 0, Draw.SI(8));
            grid.Controls.Add(desc, 0, 1);
            grid.SetColumnSpan(desc, 4);

            // Row 2: Monospace Command Box + [Copy] button right beside it!
            TextBox commandBox = new TextBox
            {
                ReadOnly = true,
                Multiline = false,
                WordWrap = false,
                TabStop = true,
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Font = Typography.GetMono(9.5f),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(10), Draw.SI(2)),
                AccessibleName = L("Command: ", "Lệnh: ") + nameText
            };
            ui.CommandBox = commandBox;
            grid.Controls.Add(commandBox, 0, 2);
            grid.SetColumnSpan(commandBox, 3);

            FluentButton copyBtn = PanelUi.Button(
                L("Copy", "Sao chép"), 96, ButtonKind.Primary,
                () => OnCopyCommand(ui));
            copyBtn.Anchor = AnchorStyles.Right;
            copyBtn.Margin = new Padding(0, 0, 0, Draw.SI(2));
            copyBtn.AccessibleName = L("Copy command: ", "Sao chép lệnh: ") + nameText;
            ui.CopyButton = copyBtn;
            grid.Controls.Add(copyBtn, 3, 2);

            // Row 3: Collapsible full details
            Label detail = Explain(DetailText(def));
            ThemeManager.SetRole(detail, TextRole.Secondary);
            detail.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            detail.AutoSize = true;
            detail.Visible = false;
            detail.Margin = new Padding(0, Draw.SI(8), 0, Draw.SI(4));
            ui.Detail = detail;
            grid.Controls.Add(detail, 0, 3);
            grid.SetColumnSpan(detail, 4);

            // Row 4: Validation note when Copy is disabled
            Label reason = PanelUi.Label(string.Empty, Typography.DescPt,
                Typography.Weight.Regular, true);
            ThemeManager.SetRole(reason, TextRole.Secondary);
            reason.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            reason.AutoSize = true;
            reason.Margin = new Padding(0, Draw.SI(4), 0, Draw.SI(2));
            reason.Visible = false;
            ui.Reason = reason;
            grid.Controls.Add(reason, 0, 4);
            grid.SetColumnSpan(reason, 4);

            _riskBadges.Add(badge);
            _statusBadges.Add(statusBadge);
            _commandBodyLabels.Add(desc);
            _commandBodyLabels.Add(detail);
            _commandBodyLabels.Add(reason);
            _wrapLabels.Add(name);
            _wrapLabels.Add(desc);
            _wrapLabels.Add(detail);
            _wrapLabels.Add(reason);
            _commandRowPanels.Add(panel);
            _commandRows.Add(ui);

            // Hover on title/detail/status: same detail + copy
            // semantics, app language only. No row-click anywhere.
            string hover =
                DetailText(def) + "\n\n" +
                L("Copy button: copies the exact command in the box ONLY - this app never runs it. Paste it into your own " +
                  (def.RequiresAdmin ? "elevated " : string.Empty) + def.Shell +
                  " and press Enter yourself.",
                  "Nút Sao chép: chỉ sao chép đúng lệnh trong ô - ứng dụng này không bao giờ chạy lệnh. Bạn dán vào " +
                  def.Shell + (def.RequiresAdmin ? " nâng quyền" : string.Empty) +
                  " của mình rồi tự nhấn Enter.") +
                (def.Input == LicenseAdminHelper.InputKind.ProductKey
                    ? L("\nThe copied command contains the full key - clear the clipboard after use.",
                        "\nLệnh đã sao chép chứa khóa đầy đủ - xóa clipboard sau khi dùng.")
                    : string.Empty);
            _toolTip.SetToolTip(name, hover);
            _toolTip.SetToolTip(desc, hover);
            _toolTip.SetToolTip(statusBadge, hover);
            _toolTip.SetToolTip(badge, hover);

            // Title wraps within its own column only, so a long
            // EN/VN title can never run under Copy/status/risk.
            grid.Resize += (s, e) =>
            {
                int[] widths = grid.GetColumnWidths();
                if (widths.Length > 0 && widths[0] > Draw.SI(80) &&
                    name.MaximumSize.Width != widths[0])
                    name.MaximumSize = new Size(widths[0], 0);
            };
            panel.Controls.Add(grid);
            return panel;
        }

        void UpdateWrapWidths(int width)
        {
            if (width <= 0) return;
            foreach (Label label in _wrapLabels)
                // Titles (Tag primary) wrap to their grid column
                // via the card grid Resize handler, not full width.
                if (label.Tag as string == "secondary" &&
                    label.MaximumSize.Width != width)
                    label.MaximumSize = new Size(width, 0);
            foreach (Label header in _commandHeaders)
                if (header.MaximumSize.Width != width)
                    header.MaximumSize = new Size(width, 0);
        }

        // Validates the top field for this command without side
        // effects. Returns false with an app-language reason when
        // the value is missing/invalid: Copy stays disabled and
        // no placeholder can be copied as a runnable command.
        bool TryFieldArgument(LicenseAdminHelper.CommandDef def,
            out string argument, out string problem, out Control focus)
        {
            argument = null;
            problem = null;
            focus = null;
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
                        problem = L("Copy disabled: enter a valid 5x5 product key in the Product key field above.",
                                    "Sao chép bị vô hiệu hóa: nhập khóa 5x5 hợp lệ vào ô Khóa sản phẩm ở trên.");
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
                        problem = L("Copy disabled: enter your organization KMS host in the field above.",
                                    "Sao chép bị vô hiệu hóa: nhập máy chủ KMS của tổ chức vào ô ở trên.");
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
                        problem = L("Copy disabled: enter a KMS port 1-65535 (default 1688) in the Port field above.",
                                    "Sao chép bị vô hiệu hóa: nhập cổng KMS 1-65535 (mặc định 1688) vào ô Cổng ở trên.");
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
                        problem = L("Copy disabled: enter your organization KMS host in the field above.",
                                    "Sao chép bị vô hiệu hóa: nhập máy chủ KMS của tổ chức vào ô ở trên.");
                        focus = _kmsHostInput;
                    }
                    else if (!LicenseAdminHelper.IsValidPort(_kmsPortInput.Text, out port))
                    {
                        problem = L("Copy disabled: KMS port must be 1-65535 (default 1688).",
                                    "Sao chép bị vô hiệu hóa: cổng KMS phải từ 1-65535 (mặc định 1688).");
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
                        problem = L("Copy disabled: enter exactly the last 5 characters of the Office key in the field above.",
                                    "Sao chép bị vô hiệu hóa: nhập đúng 5 ký tự cuối khóa Office vào ô ở trên.");
                        focus = _officeLast5Input;
                    }
                    break;
                }
            }
            return problem == null;
        }

        // Live refresh: substitute validated top-field values into
        // each command box; disable Copy with a visible reason
        // (also on hover) when a value is missing/invalid or the
        // script does not exist on this machine.
        void RefreshCommandRows()
        {
            if (_commandRows.Count == 0 || _keyInput == null) return;
            foreach (CommandRowUi ui in _commandRows)
            {
                LicenseAdminHelper.CommandDef def = ui.Def;
                string reason = null;
                string boxText;
                if (def.Group == "Office" &&
                    LicenseAdminHelper.FindOspp().Length == 0)
                {
                    reason = L("Copy disabled: ospp.vbs not found (volume Office not detected; Microsoft 365 does not use ospp.vbs). No fake command is copied.",
                               "Sao chép bị vô hiệu hóa: không tìm thấy ospp.vbs (không phát hiện Office volume; Microsoft 365 không dùng ospp.vbs). Không sao chép lệnh giả.");
                    boxText = L("ospp.vbs not found - see the checked locations above",
                                "Không tìm thấy ospp.vbs - xem các vị trí đã kiểm tra ở trên");
                }
                else if (def.Group == "Windows" && def.Template.Length == 0 &&
                    !System.IO.File.Exists(LicenseAdminHelper.SlmgrPath))
                {
                    reason = L("Copy disabled: slmgr.vbs not found at ",
                               "Sao chép bị vô hiệu hóa: không tìm thấy slmgr.vbs tại ") +
                        LicenseAdminHelper.SlmgrPath + ".";
                    boxText = reason;
                }
                else
                {
                    string argument, problem;
                    Control focus;
                    if (TryFieldArgument(def, out argument, out problem, out focus))
                    {
                        boxText = LicenseAdminHelper.BuildCommand(def, argument);
                        if (boxText.Length == 0)
                            reason = L("Copy disabled: command unavailable on this machine.",
                                       "Sao chép bị vô hiệu hóa: lệnh không khả dụng trên máy này.");
                    }
                    else
                    {
                        reason = problem;
                        // Placeholder shape only; Copy is disabled
                        // so it can never be copied as runnable.
                        boxText = LicenseAdminHelper.BuildCommand(def, null);
                    }
                }
                if (ui.CommandBox.Text != boxText)
                    ui.CommandBox.Text = boxText;
                ui.CopyButton.Enabled = reason == null;
                ui.Reason.Text = reason ?? string.Empty;
                ui.Reason.Visible = reason != null;
                string tip = reason ?? L(
                    "Copy the exact command in the box. Nothing is run by this app.",
                    "Sao chép đúng lệnh trong ô. Ứng dụng này không chạy gì cả.");
                _toolTip.SetToolTip(ui.CopyButton, tip);
                _toolTip.SetToolTip(ui.Reason, tip);
            }
        }

        void OnCopyCommand(CommandRowUi ui)
        {
            LicenseAdminHelper.CommandDef def = ui.Def;
            // Re-validate at click time (defense in depth; the
            // button is already disabled when invalid).
            string argument, problem;
            Control focus;
            if (!TryFieldArgument(def, out argument, out problem, out focus))
            {
                SetStatus(problem);
                if (focus != null) focus.Focus();
                RefreshCommandRows();
                return;
            }
            string command = LicenseAdminHelper.BuildCommand(def, argument);
            if (command.Length == 0)
            {
                SetStatus(L("Command unavailable on this machine; nothing copied.",
                            "Lệnh không khả dụng trên máy này; chưa sao chép gì."));
                RefreshCommandRows();
                return;
            }

            try
            {
                // Exact substituted command, identical to the box.
                Clipboard.SetText(command);
            }
            catch (Exception ex)
            {
                SetStatus(L("Clipboard copy failed safely: ",
                            "Sao chép clipboard thất bại an toàn: ") + ex.GetType().Name);
                return;
            }
            // The key field is single-use: clear it once copied so
            // a full key does not sit in the UI; this also refreshes
            // every command box back to its placeholder.
            if (def.Input == LicenseAdminHelper.InputKind.ProductKey && _keyInput != null)
                _keyInput.Clear();
            RefreshCommandRows();

            string toast = L("Copied - paste into ", "Đã sao chép - dán vào ") +
                (def.RequiresAdmin ? L("elevated ", "nâng quyền ") : string.Empty) +
                def.Shell + L(" and press Enter yourself. Nothing was run.",
                              " rồi tự nhấn Enter. Chưa chạy gì cả.");
            SetStatus("✓ " + L(def.NameEn, def.NameVn) + ": " + toast +
                (def.Input == LicenseAdminHelper.InputKind.ProductKey
                    ? L(" Clear the clipboard after use.", " Xóa clipboard sau khi dùng.")
                    : string.Empty));
            try { TipBubble.ShowHover(ui.CopyButton, L("Copied", "Đã sao chép"), toast); }
            catch (Exception) { /* status line already reported it */ }
            // Log the command ID only - never the command text,
            // which may contain a product key.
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
                RowCount = 6,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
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
            TabPage page = new TabPage(I18n.T("4 · Unused Candidates (>180d)"));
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
                new[] { I18n.T("Name"), I18n.T("Version"), I18n.T("Publisher"), I18n.T("Installed"), I18n.T("Age / observation") },
                new[] { 340, 130, 210, 110, 420 });
            _unusedList.SelectedIndexChanged += (s, e) => UpdateUnusedDetail();
            root.Controls.Add(_unusedList, 0, 1);

            _unusedDetail = PanelUi.LogBox(
                I18n.T("Select a candidate. Before uninstalling: confirm you recognize it, check " +
                "whether other apps depend on it (runtimes!), and note license/account details."));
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
                    _unusedDetail.Text = I18n.T("No programs installed >180 days ago were found " +
                        "(or install dates are unknown).");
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
                WindowsActivationInfo activation =
                    TinyToolsHelper.CollectWindowsActivation();
                PanelUi.Ui(this, () =>
                {
                    _busy = false;
                    _loaded = true;
                    _software = software;
                    _licenses = licenses;
                    RenderSoftware();
                    RenderActivation(activation);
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
            // Command cards: uniform elevated card surface (Layer1) + soft pastel semantic chips
            for (int i = 0; i < _commandRowPanels.Count; i++)
            {
                Panel cardPanel = _commandRowPanels[i];
                cardPanel.BackColor = palette.Layer1;
                foreach (Control child in cardPanel.Controls)
                {
                    if (child is TableLayoutPanel) child.BackColor = palette.Layer1;
                }
                cardPanel.Invalidate();
            }
            foreach (Label badge in _riskBadges)
            {
                string risk = badge.Tag as string ?? string.Empty;
                bool isHigh = risk.EndsWith("HIGH-ATTENTION", StringComparison.Ordinal);
                bool isMed = risk.EndsWith("REVIEW", StringComparison.Ordinal);
                Color bg, fg;
                if (palette.IsDark)
                {
                    bg = isHigh ? Color.FromArgb(49, 23, 32) : (isMed ? Color.FromArgb(46, 35, 18) : Color.FromArgb(16, 43, 34));
                    fg = isHigh ? palette.Danger : (isMed ? palette.Warning : palette.Success);
                }
                else
                {
                    bg = isHigh ? Color.FromArgb(254, 226, 226) : (isMed ? Color.FromArgb(254, 243, 199) : Color.FromArgb(220, 252, 231));
                    fg = isHigh ? Color.FromArgb(153, 27, 27) : (isMed ? Color.FromArgb(146, 64, 14) : Color.FromArgb(22, 101, 52));
                }
                badge.BackColor = bg;
                badge.ForeColor = fg;
                badge.Font = Typography.GetMono(8.5f, FontStyle.Bold);
            }
            foreach (Label badge in _statusBadges)
            {
                string status = badge.Tag as string ?? string.Empty;
                bool isDep = status.EndsWith("Deprecated", StringComparison.Ordinal);
                bool isCond = status.EndsWith("Conditional", StringComparison.Ordinal);
                Color bg, fg;
                if (palette.IsDark)
                {
                    bg = isDep ? Color.FromArgb(49, 23, 32) : (isCond ? Color.FromArgb(46, 35, 18) : Color.FromArgb(19, 37, 58));
                    fg = isDep ? palette.Danger : (isCond ? palette.Warning : palette.ToggleOnText);
                }
                else
                {
                    bg = isDep ? Color.FromArgb(254, 226, 226) : (isCond ? Color.FromArgb(254, 243, 199) : Color.FromArgb(239, 246, 255));
                    fg = isDep ? Color.FromArgb(153, 27, 27) : (isCond ? Color.FromArgb(146, 64, 14) : Color.FromArgb(37, 99, 235));
                }
                badge.BackColor = bg;
                badge.ForeColor = fg;
                Typography.Pin(badge, Typography.DescPt, Typography.Weight.Semibold);
            }
            foreach (CommandRowUi ui in _commandRows)
            {
                if (ui.CommandBox != null)
                {
                    ui.CommandBox.BackColor = palette.InputFill;
                    ui.CommandBox.ForeColor = palette.TextPrimary;
                }
            }
            // Card body/detail/reason text stays dark/muted in
            // both themes - never red; only badges carry color.
            foreach (Label body in _commandBodyLabels)
            {
                body.ForeColor = palette.TextSecondary;
                body.BackColor = Color.Transparent;
                Typography.Pin(body, Typography.DescPt,
                    Typography.Weight.Regular);
            }
            foreach (Label header in _commandHeaders)
            {
                header.ForeColor = palette.TextPrimary;
                header.BackColor = Color.Transparent;
                Typography.Pin(header, Typography.SectionPt,
                    Typography.Weight.Semibold);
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
