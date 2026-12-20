using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// BrowserAccountSecurityPanel — Security / Browser &amp; Account Security
    /// category (v1.0.3 Batch 3). Classified tabs:
    ///  1 Browsers &amp; Extensions — read-only extension audit with LOW / REVIEW /
    ///    HIGH-ATTENTION review prompts (observations, never malware verdicts).
    ///  2 Accounts &amp; Sign-in — local users/administrators, password &amp; lockout
    ///    policy, honest limits for Microsoft-account and Windows Hello checks.
    ///  3 Guidance — MFA/account posture recommendations in the app language only.
    ///  4 BitLocker — read-only volume/protection/key-protector-type status;
    ///    recovery key values only via explicit confirmed masked dialog.
    ///  5 Certificates — read-only certificate expiry inventory for the
    ///    CurrentUser/LocalMachine stores; private keys never accessed.
    ///  6 Quick Inspection — lazy history domains/downloads/startup-search
    ///    hijack checks, cookie metadata counts and selective deletion,
    ///    URL heuristics with local allow/block policy, bookmark
    ///    export/import preview. Saved passwords are never extracted or
    ///    restored; cookie values/session tokens are never read.
    /// UI only: collection/parsing lives in BrowserAccountPostureHelper,
    /// BitLockerStatusHelper and CertificateExpiryHelper.
    /// Quick Inspection copies databases read-only; its only writes are
    /// confirmed, backup-first cookie deletion and bookmark merge.
    /// </summary>
    public sealed class BrowserAccountSecurityPanel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        MoonTabs _tabs;
        Label _status;
        bool _busy;
        bool _loadedOnce;
        BrowserAccountPostureResult _result;

        PanelUi.BufferedListView _browserList;
        PanelUi.BufferedListView _extensionList;
        TextBox _extensionDetail;
        TextBox _searchBox;
        ComboBox _riskCombo;
        FluentButton _refreshBtn;
        FluentButton _exportBtn;

        PanelUi.BufferedListView _accountList;
        TextBox _accountDetail;
        TextBox _policyBox;

        PanelUi.BufferedListView _bitLockerList;
        TextBox _bitLockerDetail;
        FluentButton _bitLockerRefreshBtn;
        FluentButton _viewRecoveryKeyBtn;
        BitLockerStatusResult _bitLockerResult;
        bool _bitLockerBusy;
        bool _bitLockerLoadedOnce;

        PanelUi.BufferedListView _certList;
        TextBox _certDetail;
        TextBox _certSearchBox;
        ComboBox _certFilterCombo;
        FluentButton _certRefreshBtn;
        CertificateExpiryResult _certResult;
        bool _certBusy;
        bool _certLoadedOnce;

        public BrowserAccountSecurityPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            _toolTip.InitialDelay = 450;
            _toolTip.AutoPopDelay = 12000;
            BuildUi();
            ApplyTheme(ThemeManager.Current);
            // Start collecting only once the handle exists (Batch 0 lesson:
            // constructor async work before HandleCreated can latch busy state).
            HandleCreated += (s, e) =>
            {
                if (_loadedOnce) return;
                _loadedOnce = true;
                RefreshAll();
            };
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));
            TableLayoutPanel root = PanelUi.Rows(74, 0, 30);
            root.Controls.Add(PanelUi.Header(
                I18n.T("SECURITY / BROWSER & ACCOUNT SECURITY"),
                I18n.T("Browser & Account Security"),
                I18n.T("Read-only extension audit + local account/MFA posture. Badges are review prompts, not accusations.")), 0, 0);

            TabPage bitLockerPage = _bitLockerPage = BuildBitLockerTab();
            TabPage certPage = _certPage = BuildCertificatesTab();
            TabPage quickPage = _quickPage = BuildQuickInspectionTab();
            _tabs = PanelUi.Tabs(BuildBrowsersTab(), BuildAccountsTab(), BuildGuidanceTab(),
                bitLockerPage, certPage, quickPage);
            _tabs.SelectedIndexChanged += (s, e) =>
            {
                // Page references, not indices: the workspace About
                // tab is injected first into this strip, shifting
                // indices.
                // BitLocker WMI can be slow / need elevation: collect lazily
                // the first time its tab is opened, never at panel startup.
                if (_tabs.SelectedTab == bitLockerPage && !_bitLockerLoadedOnce)
                {
                    _bitLockerLoadedOnce = true;
                    RefreshBitLocker();
                }
                // Certificate stores are read lazily too: the LocalMachine
                // Root store alone can hold hundreds of certificates.
                if (_tabs.SelectedTab == certPage && !_certLoadedOnce)
                {
                    _certLoadedOnce = true;
                    RefreshCertificates();
                }
                // Quick Inspection is constructed lazily on first
                // open; profile databases are only copied then.
                if (_tabs.SelectedTab == quickPage && !_quickLoadedOnce)
                {
                    _quickLoadedOnce = true;
                    quickPage.Controls.Clear();
                    BrowserQuickInspectionPanel panel =
                        new BrowserQuickInspectionPanel();
                    panel.Dock = DockStyle.Fill;
                    quickPage.Controls.Add(panel);
                }
            };
            root.Controls.Add(_tabs, 0, 1);

            _status = PanelUi.Label(I18n.T("Ready. Open this tab to collect (read-only)."),
                9f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 2);
            Controls.Add(root);
        }

        static Label Explain(string text)
        {
            return new Label {
                Text = text,
                Dock = DockStyle.Fill,
                AutoSize = false,
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Tag = "secondary",
                ForeColor = ThemeManager.Current.TextSecondary,
                TextAlign = ContentAlignment.TopLeft,
                Margin = new Padding(0, Draw.SI(4), 0, Draw.SI(4))
            };
        }


        // App-language only (owner rule, 2026-12-19): EN or VN, never both.
        static bool Vn { get { return OptionsHelper.CurrentOptions != null &&
            OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN; } }
        static string L(string en, string vn) { return I18n.Pick(en, vn); }

        void Hover(Control control, string english, string vietnamese)
        {
            _toolTip.SetToolTip(control, L(english, vietnamese));
        }

        // Ctrl+K deep links: 3 = BitLocker, 4 = Certificates
        // (page references, About injection shifts indices).
        TabPage _bitLockerPage;
        TabPage _certPage;
        TabPage _quickPage;
        bool _quickLoadedOnce;
        internal void SelectQuickInspectionTab()
        {
            if (_tabs != null && _quickPage != null &&
                _tabs.TabPages.Contains(_quickPage))
                _tabs.SelectedTab = _quickPage;
        }
        internal void SelectSecuritySubTab(bool certificates)
        {
            TabPage page = certificates ? _certPage : _bitLockerPage;
            if (_tabs != null && page != null && _tabs.TabPages.Contains(page))
                _tabs.SelectedTab = page;
        }

        TabPage BuildQuickInspectionTab()
        {
            TabPage page = new TabPage(AboutContent.Pick(
                "6 · Quick Inspection", "6 · Kiểm tra nhanh",
                "6 · 快速检查"));
            Label placeholder = new Label {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Text = AboutContent.Pick("Loading...",
                    "Đang tải...", "正在加载...")
            };
            page.Controls.Add(placeholder);
            return page;
        }

        TabPage BuildBrowsersTab()
        {
            TabPage page = new TabPage(I18n.T("1 · Browsers & Extensions"));
            TableLayoutPanel root = PanelUi.Rows(64, 42, 110, 0, 96);
            root.Controls.Add(Explain(L(
                "Chrome/Edge extensions are read from each profile's Extensions folder manifest.json; " +
                "Firefox from extensions.json. Nothing is changed and cookies, passwords and history are " +
                "never read. LOW = nothing broad observed, REVIEW = check it, HIGH-ATTENTION = broad access " +
                "plus sensitive permissions. Many legitimate tools (ad blockers, password managers) score REVIEW.",
                "Extension Chrome/Edge được đọc từ manifest.json trong thư mục Extensions của từng profile; Firefox từ " +
                "extensions.json. Không bao giờ trích xuất mật khẩu đã lưu; không bao giờ đọc giá trị cookie. LOW = không thấy quyền " +
                "rộng, REVIEW = cần kiểm tra, HIGH-ATTENTION = truy cập rộng kèm quyền nhạy cảm. Nhiều công cụ hợp lệ " +
                "(chặn quảng cáo, quản lý mật khẩu) cũng bị REVIEW.")), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            _refreshBtn = PanelUi.Button(I18n.T("Refresh (read-only)"), 180, ButtonKind.Primary, RefreshAll);
            _exportBtn = PanelUi.Button(I18n.T("Export CSV…"), 140, ButtonKind.Standard, ExportCsv);
            Hover(_refreshBtn,
                "Re-reads browser extension metadata and local accounts. It never modifies a profile.",
                "Đọc lại metadata extension và tài khoản cục bộ. Không bao giờ sửa profile.");
            Hover(_exportBtn,
                "Saves the extension/account table as CSV for a ticket or audit note.",
                "Lưu bảng extension/tài khoản thành CSV để đính kèm ticket/biên bản.");
            bar.Controls.Add(_refreshBtn);
            bar.Controls.Add(_exportBtn);
            bar.Controls.Add(PanelUi.Label(I18n.T("Search:"), 9.5f, Typography.Weight.Regular, true));
            _searchBox = new TextBox {
                Width = Draw.SI(220),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4))
            };
            _searchBox.TextChanged += (s, e) => ApplyExtensionFilter();
            bar.Controls.Add(_searchBox);
            bar.Controls.Add(PanelUi.Label(I18n.T("Risk:"), 9.5f, Typography.Weight.Regular, true));
            _riskCombo = PanelUi.Combo(
                new[] { I18n.T("All badges"), I18n.T("LOW"), I18n.T("REVIEW"), I18n.T("HIGH-ATTENTION") }, 0, 170);
            _riskCombo.SelectedIndexChanged += (s, e) => ApplyExtensionFilter();
            bar.Controls.Add(_riskCombo);
            root.Controls.Add(bar, 0, 1);

            _browserList = PanelUi.ListView(
                new[] { I18n.T("Browser"), I18n.T("Version"), I18n.T("Profiles"), I18n.T("Extensions"), I18n.T("Executable / note") },
                new[] { 170, 130, 80, 95, 420 });
            root.Controls.Add(_browserList, 0, 2);

            _extensionList = PanelUi.ListView(
                new[] { I18n.T("Badge"), I18n.T("Browser / Profile"), I18n.T("Extension"), I18n.T("Version"), I18n.T("State"), I18n.T("Source"), L("Why flagged", "Lý do gắn cờ") },
                new[] { 130, 190, 240, 90, 110, 160, 420 });
            _extensionList.SelectedIndexChanged += (s, e) => ShowSelectedExtension();
            root.Controls.Add(_extensionList, 0, 3);

            _extensionDetail = PanelUi.LogBox(
                L("Select an extension to see permissions, host access and the explanation.", "Chọn một extension để xem quyền, truy cập host và giải thích."));
            root.Controls.Add(_extensionDetail, 0, 4);
            page.Controls.Add(root);
            return page;
        }

        TabPage BuildAccountsTab()
        {
            TabPage page = new TabPage(I18n.T("2 · Accounts & Sign-in"));
            TableLayoutPanel root = PanelUi.Rows(64, 0, 150, 110);
            root.Controls.Add(Explain(L(
                "Local users and Administrators members from WMI (Win32_UserAccount / Win32_GroupUser), plus " +
                "password & lockout policy from NetUserModalsGet. Windows Hello/PIN/biometric enrolment and cloud " +
                "MFA cannot be verified by this local app — see Guidance.",
                "Người dùng cục bộ và thành viên Administrators từ WMI (Win32_UserAccount / Win32_GroupUser), kèm policy " +
                "mật khẩu & khóa tài khoản từ NetUserModalsGet. Đăng ký Windows Hello/PIN/sinh trắc và MFA đám mây không " +
                "xác minh được từ ứng dụng cục bộ này — xem tab Hướng dẫn.")), 0, 0);

            _accountList = PanelUi.ListView(
                new[] { I18n.T("Account"), I18n.T("Kind"), I18n.T("Admin?"), I18n.T("State"), I18n.T("Password"), L("Observation", "Quan sát") },
                new[] { 200, 190, 90, 130, 170, 520 });
            _accountList.SelectedIndexChanged += (s, e) => ShowSelectedAccount();
            root.Controls.Add(_accountList, 0, 1);

            _policyBox = PanelUi.LogBox(I18n.T("Password & lockout policy will appear after Refresh."));
            root.Controls.Add(_policyBox, 0, 2);

            _accountDetail = PanelUi.LogBox(
                I18n.T("Select an account for details. Administrator members and collection notes appear here after Refresh."));
            root.Controls.Add(_accountDetail, 0, 3);
            page.Controls.Add(root);
            return page;
        }

        TabPage BuildGuidanceTab()
        {
            TabPage page = new TabPage(I18n.T("3 · Guidance"));
            TableLayoutPanel root = PanelUi.Rows(0);
            TextBox guidance = PanelUi.LogBox(GuidanceText());
            guidance.Font = Typography.Get(10f, Typography.Weight.Regular);
            root.Controls.Add(guidance, 0, 0);
            page.Controls.Add(root);
            return page;
        }

        static string GuidanceText()
        {
            // App-language only: full EN or full VN, never both.
            string en =
"MFA & ACCOUNT POSTURE GUIDANCE\r\n" +
"==============================\r\n\r\n" +
"What this app can and cannot verify\r\n" +
"- CAN: local accounts, Administrators membership, disabled/locked state,\r\n" +
"  password-required/expires flags, local password & lockout policy.\r\n" +
"- CANNOT: whether your Microsoft/Entra/Google account has MFA turned on,\r\n" +
"  or whether Windows Hello PIN/face/fingerprint is enrolled. The documented\r\n" +
"  Windows Hello probe is a WinRT/UWP API not available to this desktop app,\r\n" +
"  and cloud MFA lives on the identity provider, not on this PC. Anything\r\n" +
"  not directly probeable is labelled not verifiable — never guessed.\r\n\r\n" +
"Recommended checks (2 minutes)\r\n" +
"1. Microsoft account MFA: account.microsoft.com > Security > Advanced\r\n" +
"   security options — turn on two-step verification / Microsoft Authenticator.\r\n" +
"2. Windows Hello: Settings > Accounts > Sign-in options — set a PIN and,\r\n" +
"   if hardware supports it, face/fingerprint. PIN/biometric data stays on\r\n" +
"   this device (TPM-backed) and is not readable by apps.\r\n" +
"3. Separate admin: daily work in a standard account; keep one named\r\n" +
"   administrator account for elevation. Disable built-in Administrator\r\n" +
"   and Guest unless deliberately needed.\r\n" +
"4. Extensions: remove any REVIEW/HIGH-ATTENTION extension you do not\r\n" +
"   recognize, prefer store installs (they update), and re-check after\r\n" +
"   installing new software that may bundle extensions.\r\n" +
"5. Lockout policy: a threshold (e.g. 10 failed sign-ins) slows guessing;\r\n" +
"   0 means accounts never lock out.\r\n\r\n" +
"HƯỚNG DẪN MFA & TƯ THẾ TÀI KHOẢN\r\n" +
"================================\r\n\r\n" +
"Ứng dụng xác minh được / không xác minh được\r\n" +
"- ĐƯỢC: tài khoản cục bộ, thành viên Administrators, trạng thái tắt/khóa,\r\n" +
"  cờ bắt buộc/hết hạn mật khẩu, policy mật khẩu & khóa cục bộ.\r\n" +
"- KHÔNG: tài khoản Microsoft/Entra/Google đã bật MFA hay chưa, Windows\r\n" +
"  Hello PIN/khuôn mặt/vân tay đã đăng ký hay chưa. API kiểm tra Windows\r\n" +
"  Hello là WinRT/UWP, không dùng được trong ứng dụng desktop này; MFA đám\r\n" +
"  mây nằm ở nhà cung cấp danh tính, không nằm trên máy này. Phần không\r\n" +
"  kiểm chứng trực tiếp được sẽ ghi rõ là không xác minh được.\r\n\r\n" +
"Kiểm tra khuyến nghị (2 phút)\r\n" +
"1. MFA tài khoản Microsoft: account.microsoft.com > Security > Advanced\r\n" +
"   security options — bật xác minh hai bước / Microsoft Authenticator.\r\n" +
"2. Windows Hello: Settings > Accounts > Sign-in options — đặt PIN và\r\n" +
"   khuôn mặt/vân tay nếu phần cứng hỗ trợ.\r\n" +
"3. Tách tài khoản admin: làm việc hằng ngày bằng tài khoản thường, giữ\r\n" +
"   một tài khoản quản trị có tên riêng; tắt Administrator tích hợp và\r\n" +
"   Guest trừ khi thật sự cần.\r\n" +
"4. Extension: gỡ extension REVIEW/HIGH-ATTENTION mà bạn không nhận ra,\r\n" +
"   ưu tiên cài từ store để được cập nhật.\r\n" +
"5. Policy khóa tài khoản: đặt ngưỡng (ví dụ 10 lần sai) để làm chậm dò\r\n" +
"   mật khẩu; 0 nghĩa là không bao giờ khóa.";
            // The VN half starts at its heading inside the combined
            // literal above; split it out so only one language shows.
            int split = en.IndexOf("HƯỚNG DẪN MFA", StringComparison.Ordinal);
            if (split < 0) return en;
            string vn = en.Substring(split);
            en = en.Substring(0, split).TrimEnd();
            return I18n.Pick(en, vn);
        }

        TabPage BuildBitLockerTab()
        {
            TabPage page = new TabPage(I18n.T("4 · BitLocker"));
            TableLayoutPanel root = PanelUi.Rows(64, 42, 0, 170);
            root.Controls.Add(Explain(L(
                "Read-only BitLocker status per volume (WMI Win32_EncryptableVolume): protection on/off, " +
                "encryption %, conversion status and key protector TYPES only. Recovery key values are " +
                "never shown, exported or logged by default — viewing one needs administrator rights, an " +
                "explicit confirmation, and opens a masked dialog that hides itself. Nothing here enables, " +
                "disables or re-keys BitLocker.",
                "Trạng thái BitLocker chỉ đọc theo từng ổ (WMI Win32_EncryptableVolume): bảo vệ bật/tắt, % mã " +
                "hóa, trạng thái chuyển đổi và chỉ LOẠI key protector. Giá trị recovery key không bao giờ " +
                "hiển thị, xuất hay ghi log mặc định — xem key cần quyền administrator, xác nhận rõ ràng, và " +
                "mở hộp thoại che key tự ẩn. Tại đây không bật, tắt hay đổi key BitLocker.")), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            _bitLockerRefreshBtn = PanelUi.Button(I18n.T("Refresh BitLocker (read-only)"),
                240, ButtonKind.Primary, RefreshBitLocker);
            _viewRecoveryKeyBtn = PanelUi.Button(I18n.T("View recovery key…"),
                200, ButtonKind.Standard, ViewRecoveryKey);
            _viewRecoveryKeyBtn.Enabled = false;
            Hover(_bitLockerRefreshBtn,
                "Re-reads BitLocker volume status. Read-only; administrator rights give the full view.",
                "Đọc lại trạng thái ổ BitLocker. Chỉ đọc; quyền administrator cho xem đầy đủ.");
            Hover(_viewRecoveryKeyBtn,
                "Shows the selected volume's recovery password in a masked, auto-hiding dialog. " +
                "Requires administrator rights and explicit confirmation; never copied or logged.",
                "Hiện recovery password của ổ đã chọn trong hộp thoại che key, tự ẩn. Cần quyền " +
                "administrator và xác nhận rõ ràng; không sao chép hay ghi log.");
            bar.Controls.Add(_bitLockerRefreshBtn);
            bar.Controls.Add(_viewRecoveryKeyBtn);
            root.Controls.Add(bar, 0, 1);

            _bitLockerList = PanelUi.ListView(
                new[] { I18n.T("Volume"), I18n.T("Protection"), I18n.T("Encrypted"),
                    I18n.T("Conversion"), I18n.T("Key protectors (types only)"),
                    I18n.T("Recovery password") },
                new[] { 110, 110, 100, 190, 380, 170 });
            _bitLockerList.SelectedIndexChanged += (s, e) => ShowSelectedVolume();
            root.Controls.Add(_bitLockerList, 0, 2);

            _bitLockerDetail = PanelUi.LogBox(L(
                "Open this tab or press Refresh BitLocker to collect (read-only).",
                "Mở tab này hoặc bấm Làm mới BitLocker để thu thập (chỉ đọc)."));
            root.Controls.Add(_bitLockerDetail, 0, 3);
            page.Controls.Add(root);
            return page;
        }

        void RefreshBitLocker()
        {
            if (_bitLockerBusy) return;
            _bitLockerBusy = true;
            _bitLockerRefreshBtn.Enabled = false;
            SetStatus(L("Collecting BitLocker status (read-only)…",
                "Đang thu thập trạng thái BitLocker (chỉ đọc)…"));
            Task.Run(() =>
            {
                BitLockerStatusResult result = null;
                string error = null;
                try { result = BitLockerStatusHelper.Collect(); }
                catch (Exception ex) { error = ex.GetType().Name + ": " + ex.Message; }
                PanelUi.Ui(this, () =>
                {
                    _bitLockerBusy = false;
                    if (IsDisposed) return;
                    _bitLockerRefreshBtn.Enabled = true;
                    if (error != null)
                    {
                        _bitLockerDetail.Text = L("BitLocker status N/A: ",
                            "Trạng thái BitLocker không khả dụng: ") + error;
                        SetStatus(_bitLockerDetail.Text);
                        return;
                    }
                    _bitLockerResult = result;
                    RenderBitLocker();
                    SetStatus(result.Available
                        ? L("BitLocker: ", "BitLocker: ") + result.Volumes.Count +
                          L(" volume(s) collected ", " ổ đã thu thập ") +
                          result.CollectedAt.ToString("HH:mm:ss") +
                          (result.IsAdministrator ? "." :
                              L(" (not administrator — view may be partial).",
                                " (không phải administrator — có thể thiếu thông tin)."))
                        : result.Note);
                });
            });
        }

        void RenderBitLocker()
        {
            _bitLockerList.BeginUpdate();
            try
            {
                _bitLockerList.Items.Clear();
                if (_bitLockerResult != null)
                {
                    foreach (BitLockerVolumeInfo volume in _bitLockerResult.Volumes)
                    {
                        ListViewItem item = new ListViewItem(volume.DisplayName);
                        item.SubItems.Add(I18n.T(
                            BitLockerStatusHelper.ProtectionText(volume.ProtectionStatus)));
                        item.SubItems.Add(volume.EncryptionPercentage.HasValue
                            ? volume.EncryptionPercentage.Value + "%" : "—");
                        item.SubItems.Add(I18n.T(
                            BitLockerStatusHelper.ConversionText(volume.ConversionStatus)));
                        item.SubItems.Add(ProtectorSummary(volume));
                        item.SubItems.Add(!volume.KeyProtectorsKnown ? "N/A"
                            : volume.HasRecoveryPassword
                                ? I18n.T("Yes — back it up")
                                : I18n.T("No — add one"));
                        item.Tag = volume;
                        _bitLockerList.Items.Add(item);
                    }
                }
            }
            finally { _bitLockerList.EndUpdate(); }
            _viewRecoveryKeyBtn.Enabled = false;
            StringBuilder sb = new StringBuilder();
            if (_bitLockerResult != null && _bitLockerResult.Note.Length > 0)
                sb.AppendLine(_bitLockerResult.Note).AppendLine();
            sb.Append(BitLockerGuidanceText());
            _bitLockerDetail.Text = sb.ToString();
        }

        static string ProtectorSummary(BitLockerVolumeInfo volume)
        {
            if (!volume.KeyProtectorsKnown) return "N/A";
            if (volume.KeyProtectorTypes.Count == 0)
                return I18n.T("None returned");
            StringBuilder sb = new StringBuilder();
            foreach (int type in volume.KeyProtectorTypes)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(I18n.T(BitLockerStatusHelper.ProtectorTypeText(type)));
            }
            return sb.ToString();
        }

        BitLockerVolumeInfo SelectedVolume()
        {
            if (_bitLockerList == null || _bitLockerList.SelectedItems.Count == 0)
                return null;
            return _bitLockerList.SelectedItems[0].Tag as BitLockerVolumeInfo;
        }

        void ShowSelectedVolume()
        {
            BitLockerVolumeInfo volume = SelectedVolume();
            _viewRecoveryKeyBtn.Enabled = volume != null &&
                volume.KeyProtectorsKnown && volume.HasRecoveryPassword;
            if (volume == null) return;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(I18n.T("Volume") + ": " + volume.DisplayName +
                " · " + I18n.T("Protection") + ": " + I18n.T(
                    BitLockerStatusHelper.ProtectionText(volume.ProtectionStatus)) +
                " · " + I18n.T("Encrypted") + ": " +
                (volume.EncryptionPercentage.HasValue
                    ? volume.EncryptionPercentage.Value + "%" : "—") +
                " · " + I18n.T(
                    BitLockerStatusHelper.ConversionText(volume.ConversionStatus)) +
                " · " + I18n.T(
                    BitLockerStatusHelper.EncryptionMethodText(volume.EncryptionMethod)));
            sb.AppendLine(I18n.T("Key protectors (types only)") + ": " +
                ProtectorSummary(volume));
            if (volume.Note.Length > 0) sb.AppendLine(volume.Note);
            if (volume.KeyProtectorsKnown && !volume.HasRecoveryPassword &&
                volume.ProtectionStatus == 1)
                sb.AppendLine(L(
                    "REMINDER: protection is ON but no recovery-password protector exists. " +
                    "If the TPM/PIN path fails you may lose access to this volume — add a " +
                    "recovery password (Windows Settings / manage-bde) and back it up.",
                    "NHẮC NHỞ: bảo vệ đang BẬT nhưng không có recovery-password protector. " +
                    "Nếu đường TPM/PIN hỏng, bạn có thể mất quyền truy cập ổ này — hãy thêm " +
                    "recovery password (Windows Settings / manage-bde) và sao lưu."));
            sb.AppendLine();
            sb.Append(BitLockerGuidanceText());
            _bitLockerDetail.Text = sb.ToString();
        }

        static string BitLockerGuidanceText()
        {
            return L(
                "Recovery-key backup guidance (do this in Windows, not here):\r\n" +
                "- Microsoft account: save to your Microsoft account (account.microsoft.com/devices/recoverykey).\r\n" +
                "- Work/school PC: escrow to Active Directory or Microsoft Entra ID per your IT policy.\r\n" +
                "- Print it or save to a USB drive stored separately from the PC. Never store the only copy on the encrypted volume itself, in email, or in a ticket.\r\n" +
                "- One recovery password per volume; re-check after re-keying or motherboard/TPM changes.\r\n" +
                "Retiring or transferring this PC? See Secure Erase > Purge/Destroy Guidance: removing key protectors / crypto-erase is a Purge-class step only when every copy of the key is destroyed.",
                "Hướng dẫn sao lưu recovery key (thực hiện trong Windows, không phải tại đây):\r\n" +
                "- Tài khoản Microsoft: lưu vào tài khoản Microsoft (account.microsoft.com/devices/recoverykey).\r\n" +
                "- Máy công ty/trường: lưu vào Active Directory hoặc Microsoft Entra ID theo chính sách IT.\r\n" +
                "- In ra giấy hoặc lưu vào USB cất riêng khỏi máy. Không bao giờ để bản duy nhất trên chính ổ đã mã hóa, trong email hay ticket.\r\n" +
                "- Mỗi ổ một recovery password; kiểm tra lại sau khi đổi key hoặc thay mainboard/TPM.\r\n" +
                "Thanh lý/chuyển giao máy này? Xem Secure Erase > Hướng dẫn Purge/Destroy: xóa key protector / crypto-erase chỉ là bước Purge khi mọi bản sao của key đều bị hủy.");
        }

        void ViewRecoveryKey()
        {
            BitLockerVolumeInfo volume = SelectedVolume();
            if (volume == null) return;
            if (!BitLockerStatusHelper.IsAdministrator())
            {
                FluentMessageBox.Show(this, L(
                    "Viewing a recovery key requires administrator rights. " +
                    "Re-run this app elevated, then try again.",
                    "Xem recovery key cần quyền administrator. " +
                    "Hãy chạy lại ứng dụng với quyền nâng cao rồi thử lại."),
                    I18n.T("View recovery key…"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult confirm = FluentMessageBox.Show(this,
                L("Show the BitLocker recovery password for ",
                    "Hiện recovery password BitLocker cho ") + volume.DisplayName +
                L("?\r\n\r\nAnyone who sees or copies this key can unlock the volume. " +
                  "Make sure nobody is watching or screen-sharing. The key opens masked, " +
                  "is never copied to the clipboard or logged, and the dialog hides itself " +
                  "after 30 seconds.",
                  "?\r\n\r\nBất kỳ ai thấy hoặc sao chép key này đều mở được ổ. Hãy chắc chắn không ai " +
                  "đang nhìn hay chia sẻ màn hình. Key mở ở dạng che, không sao chép vào " +
                  "clipboard hay ghi log, và hộp thoại tự ẩn sau 30 giây."),
                I18n.T("View recovery key…"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes) return;

            _viewRecoveryKeyBtn.Enabled = false;
            string deviceId = volume.DeviceId;
            string displayName = volume.DisplayName;
            Task.Run(() =>
            {
                System.Collections.Generic.List<string> keys = null;
                string error = null;
                try { keys = BitLockerStatusHelper.GetRecoveryPasswords(deviceId); }
                catch (Exception ex) { error = ex.GetType().Name + ": " + ex.Message; }
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    ShowSelectedVolume(); // re-enable button state
                    if (error != null)
                    {
                        SetStatus(L("Recovery key N/A: ", "Recovery key không khả dụng: ") + error);
                        return;
                    }
                    if (keys == null || keys.Count == 0)
                    {
                        SetStatus(L("No recovery password returned for ",
                            "Không nhận được recovery password cho ") + displayName + ".");
                        return;
                    }
                    using (RecoveryKeyDialog dialog =
                        new RecoveryKeyDialog(displayName, keys))
                    {
                        dialog.ShowDialog(this);
                    }
                    // Keys go out of scope here; nothing was logged or stored.
                });
            });
        }

        /// <summary>Masked recovery-key viewer: starts hidden, reveal is an
        /// explicit toggle, auto-hides (clears + closes) after 30 s, and
        /// offers no copy path (shortcuts disabled, no clipboard use).</summary>
        sealed class RecoveryKeyDialog : Form {
            readonly TextBox _keyBox;
            readonly CheckBox _reveal;
            readonly Timer _autoHide;

            internal RecoveryKeyDialog(string volumeName,
                System.Collections.Generic.List<string> keys)
            {
                Text = I18n.T("View recovery key…") + " " + volumeName;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                StartPosition = FormStartPosition.CenterParent;
                MaximizeBox = false;
                MinimizeBox = false;
                ShowInTaskbar = false;
                AutoScaleMode = AutoScaleMode.Dpi;
                ClientSize = new Size(Draw.SI(560), Draw.SI(230));
                MinimumSize = new Size(Draw.SI(420), Draw.SI(200));

                TableLayoutPanel root = PanelUi.Rows(64, 42, 42, 42);
                root.Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));
                Label warning = new Label {
                    Text = L(
                        "Keep this key private. It is not copied or logged, and this dialog clears and closes itself after 30 seconds.",
                        "Hãy giữ key này bí mật. Key không được sao chép hay ghi log, và hộp thoại tự xóa và đóng sau 30 giây."),
                    Dock = DockStyle.Fill,
                    AutoSize = false,
                    Font = Typography.Get(9.5f, Typography.Weight.Regular),
                    Tag = "secondary",
                    TextAlign = ContentAlignment.TopLeft
                };
                root.Controls.Add(warning, 0, 0);

                // Single-line on purpose: UseSystemPasswordChar is ignored
                // by a multiline TextBox, which would show the key.
                _keyBox = new TextBox {
                    Dock = DockStyle.Fill,
                    Multiline = false,
                    ReadOnly = true,
                    ShortcutsEnabled = false, // no Ctrl+C path by default
                    Font = Typography.GetMono(11f, FontStyle.Regular),
                    BorderStyle = BorderStyle.FixedSingle,
                    Text = string.Join("   |   ", keys.ToArray()),
                    UseSystemPasswordChar = true
                };
                root.Controls.Add(_keyBox, 0, 1);

                _reveal = PanelUi.Check(I18n.T("Show key"), false);
                _reveal.CheckedChanged += (s, e) =>
                    _keyBox.UseSystemPasswordChar = !_reveal.Checked;
                root.Controls.Add(_reveal, 0, 2);

                FlowLayoutPanel bar = PanelUi.Toolbar();
                FluentButton close = PanelUi.Button(I18n.T("Close"), 140,
                    ButtonKind.Primary, Close);
                bar.Controls.Add(close);
                root.Controls.Add(bar, 0, 3);
                Controls.Add(root);
                PanelUi.ApplyTheme(this, ThemeManager.Current);

                _autoHide = new Timer { Interval = 30000 };
                _autoHide.Tick += (s, e) => { HideKey(); Close(); };
                _autoHide.Start();
                FormClosed += (s, e) => { _autoHide.Stop(); HideKey(); };
            }

            void HideKey()
            {
                _reveal.Checked = false;
                _keyBox.UseSystemPasswordChar = true;
                _keyBox.Clear();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) _autoHide.Dispose();
                base.Dispose(disposing);
            }
        }


        TabPage BuildCertificatesTab()
        {
            TabPage page = new TabPage(I18n.T("5 · Certificates"));
            TableLayoutPanel root = PanelUi.Rows(64, 42, 0, 140);
            root.Controls.Add(Explain(L(
                "Read-only certificate expiry list from the CurrentUser and LocalMachine stores " +
                "(My/Personal, Root, CA/Intermediate, TrustedPublisher, TrustedPeople), soonest expiry first. " +
                "Rows are highlighted when expired or expiring within 30/60/90 days. Nothing is added, " +
                "removed or changed, and private keys are never read, shown or exported.",
                "Danh sách chứng chỉ sắp hết hạn, chỉ đọc, từ kho CurrentUser và LocalMachine " +
                "(My/Personal, Root, CA/Intermediate, TrustedPublisher, TrustedPeople), hết hạn sớm nhất ở trên. " +
                "Dòng được tô màu khi đã hết hạn hoặc sắp hết hạn trong 30/60/90 ngày. Không thêm, xóa hay " +
                "thay đổi gì, và khóa riêng không bao giờ bị đọc, hiển thị hay xuất ra.")), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            _certRefreshBtn = PanelUi.Button(I18n.T("Refresh certificates (read-only)"),
                250, ButtonKind.Primary, RefreshCertificates);
            Hover(_certRefreshBtn,
                "Re-reads the certificate stores (read-only). Private keys are never accessed.",
                "Đọc lại các kho chứng chỉ (chỉ đọc). Không bao giờ truy cập khóa riêng.");
            bar.Controls.Add(_certRefreshBtn);
            bar.Controls.Add(PanelUi.Label(I18n.T("Search:"), 9.5f, Typography.Weight.Regular, true));
            _certSearchBox = new TextBox {
                Width = Draw.SI(220),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4))
            };
            _certSearchBox.TextChanged += (s, e) => ApplyCertificateFilter();
            bar.Controls.Add(_certSearchBox);
            bar.Controls.Add(PanelUi.Label(I18n.T("Expiry:"), 9.5f, Typography.Weight.Regular, true));
            _certFilterCombo = PanelUi.Combo(new[] {
                I18n.T("All certificates"),
                I18n.T("Needs attention (expired or ≤90 days)"),
                I18n.T("Expired"),
                I18n.T("Expires in ≤30 days"),
                I18n.T("Expires in ≤60 days"),
                I18n.T("Expires in ≤90 days"),
                I18n.T("Not yet valid")
            }, 0, 280);
            _certFilterCombo.SelectedIndexChanged += (s, e) => ApplyCertificateFilter();
            bar.Controls.Add(_certFilterCombo);
            root.Controls.Add(bar, 0, 1);

            _certList = PanelUi.ListView(
                new[] { I18n.T("State"), I18n.T("Subject"), I18n.T("Issuer"),
                    I18n.T("Store"), I18n.T("Expires"), I18n.T("Days left"),
                    I18n.T("Thumbprint") },
                new[] { 120, 300, 260, 230, 120, 90, 150 });
            _certList.SelectedIndexChanged += (s, e) => ShowSelectedCertificate();
            // Second DrawSubItem handler (runs after PanelUi's): tints
            // expired / expiring rows so warnings are visible at a glance
            // without changing the shared list renderer.
            _certList.DrawSubItem += CertListDrawSubItem;
            root.Controls.Add(_certList, 0, 2);

            _certDetail = PanelUi.LogBox(L(
                "Open this tab or press Refresh certificates to collect (read-only).",
                "Mở tab này hoặc bấm Làm mới chứng chỉ để thu thập (chỉ đọc)."));
            root.Controls.Add(_certDetail, 0, 3);
            page.Controls.Add(root);
            return page;
        }

        static string CertStateText(CertificateExpiryState state)
        {
            switch (state)
            {
                case CertificateExpiryState.Expired: return I18n.T("Expired");
                case CertificateExpiryState.Within30Days: return I18n.T("≤30 days");
                case CertificateExpiryState.Within60Days: return I18n.T("≤60 days");
                case CertificateExpiryState.Within90Days: return I18n.T("≤90 days");
                case CertificateExpiryState.NotYetValid: return I18n.T("Not yet valid");
                default: return I18n.T("OK");
            }
        }

        void CertListDrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            CertificateInfo cert = e.Item.Tag as CertificateInfo;
            if (cert == null || e.Item.Selected) return;
            Palette p = ThemeManager.Current;
            Color tint;
            Color fg = p.TextPrimary;
            switch (cert.State)
            {
                case CertificateExpiryState.Expired:
                    tint = Color.FromArgb(56, p.Danger); fg = p.Danger; break;
                case CertificateExpiryState.Within30Days:
                    tint = Color.FromArgb(64, p.Warning); fg = p.Warning; break;
                case CertificateExpiryState.Within60Days:
                    tint = Color.FromArgb(38, p.Warning); break;
                case CertificateExpiryState.Within90Days:
                    tint = Color.FromArgb(34, p.Info); break;
                case CertificateExpiryState.NotYetValid:
                    tint = Color.FromArgb(22, p.Info); break;
                default:
                    return; // OK rows keep the standard rendering.
            }
            // PanelUi already painted the alternating row background and
            // text; repaint with an opaque-enough tint over the same
            // bounds, then redraw the text in the warning color.
            Color baseBg = e.ItemIndex % 2 == 0 ? p.Layer1 : p.WindowBg;
            using (SolidBrush b = new SolidBrush(baseBg))
                e.Graphics.FillRectangle(b, e.Bounds);
            using (SolidBrush b = new SolidBrush(tint))
                e.Graphics.FillRectangle(b, e.Bounds);
            Rectangle r = new Rectangle(e.Bounds.X + Draw.SI(8), e.Bounds.Y,
                Math.Max(0, e.Bounds.Width - Draw.SI(10)), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text,
                Typography.Get(10f, e.ColumnIndex == 0
                    ? Typography.Weight.Semibold : Typography.Weight.Regular),
                r, fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix);
        }

        void RefreshCertificates()
        {
            if (_certBusy) return;
            _certBusy = true;
            _certRefreshBtn.Enabled = false;
            SetStatus(L("Collecting certificates (read-only)…",
                "Đang thu thập chứng chỉ (chỉ đọc)…"));
            Task.Run(() =>
            {
                CertificateExpiryResult result = null;
                string error = null;
                try { result = CertificateExpiryHelper.Collect(); }
                catch (Exception ex) { error = ex.GetType().Name + ": " + ex.Message; }
                PanelUi.Ui(this, () =>
                {
                    _certBusy = false;
                    if (IsDisposed) return;
                    _certRefreshBtn.Enabled = true;
                    if (error != null)
                    {
                        _certDetail.Text = L("Certificates N/A: ",
                            "Chứng chỉ không khả dụng: ") + error;
                        SetStatus(_certDetail.Text);
                        return;
                    }
                    _certResult = result;
                    ApplyCertificateFilter();
                    int expired = 0, attention = 0;
                    foreach (CertificateInfo cert in result.Certificates)
                    {
                        if (cert.State == CertificateExpiryState.Expired) expired++;
                        if (CertificateExpiryHelper.NeedsAttention(cert.State)) attention++;
                    }
                    SetStatus(L("Certificates: ", "Chứng chỉ: ") +
                        result.Certificates.Count +
                        L(" collected ", " đã thu thập ") +
                        result.CollectedAt.ToString("HH:mm:ss") + " · " +
                        expired + L(" expired", " đã hết hạn") + " · " +
                        attention + L(" expired or expiring within 90 days", " đã/sắp hết hạn trong 90 ngày") +
                        (result.StoresFailed > 0
                            ? " · " + result.StoresFailed +
                              L(" store(s) N/A (see detail).", " kho không khả dụng (xem chi tiết).")
                            : "."));
                });
            });
        }

        bool CertMatchesFilter(CertificateInfo cert)
        {
            int filter = _certFilterCombo == null ? 0 : _certFilterCombo.SelectedIndex;
            switch (filter)
            {
                case 1: return CertificateExpiryHelper.NeedsAttention(cert.State);
                case 2: return cert.State == CertificateExpiryState.Expired;
                case 3: return cert.State == CertificateExpiryState.Within30Days;
                case 4: return cert.State == CertificateExpiryState.Within60Days;
                case 5: return cert.State == CertificateExpiryState.Within90Days;
                case 6: return cert.State == CertificateExpiryState.NotYetValid;
                default: return true;
            }
        }

        void ApplyCertificateFilter()
        {
            if (_certList == null) return;
            string search = _certSearchBox == null ? string.Empty
                : (_certSearchBox.Text ?? string.Empty).Trim();
            int shown = 0;
            _certList.BeginUpdate();
            try
            {
                _certList.Items.Clear();
                if (_certResult != null)
                {
                    foreach (CertificateInfo cert in _certResult.Certificates)
                    {
                        if (!CertMatchesFilter(cert)) continue;
                        if (search.Length > 0 &&
                            (cert.Subject + " " + cert.SubjectSimpleName + " " +
                             cert.Issuer + " " + cert.IssuerSimpleName + " " +
                             cert.FriendlyName + " " + cert.Thumbprint + " " +
                             cert.StoreDisplay)
                                .IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0)
                            continue;
                        ListViewItem item = new ListViewItem(CertStateText(cert.State));
                        item.SubItems.Add(cert.SubjectSimpleName.Length > 0
                            ? cert.SubjectSimpleName : cert.Subject);
                        item.SubItems.Add(cert.IssuerSimpleName.Length > 0
                            ? cert.IssuerSimpleName : cert.Issuer);
                        item.SubItems.Add(cert.StoreDisplay);
                        item.SubItems.Add(cert.NotAfter.ToString("yyyy-MM-dd"));
                        item.SubItems.Add(cert.DaysLeft.ToString());
                        item.SubItems.Add(cert.ThumbprintPrefix);
                        item.Tag = cert;
                        _certList.Items.Add(item);
                        shown++;
                    }
                }
            }
            finally { _certList.EndUpdate(); }
            if (_certResult == null) return;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(L("Showing ", "Đang hiển thị ") + shown + " / " +
                _certResult.Certificates.Count +
                L(" certificate(s), soonest expiry first. Select one for full details.",
                  " chứng chỉ, hết hạn sớm nhất ở trên. Chọn một chứng chỉ để xem chi tiết."));
            if (_certResult.Notes.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine(L("Store notes (honest N/A — these stores could not be read):",
                    "Ghi chú kho (không khả dụng — không đọc được các kho này):"));
                foreach (string note in _certResult.Notes)
                    sb.AppendLine("- " + note);
            }
            sb.AppendLine();
            sb.Append(CertGuidanceText());
            _certDetail.Text = sb.ToString();
        }

        void ShowSelectedCertificate()
        {
            if (_certList.SelectedItems.Count == 0) return;
            CertificateInfo cert = _certList.SelectedItems[0].Tag as CertificateInfo;
            if (cert == null) return;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(CertStateText(cert.State) + " · " +
                (cert.SubjectSimpleName.Length > 0 ? cert.SubjectSimpleName : cert.Subject));
            sb.AppendLine(I18n.T("Subject") + ": " + cert.Subject);
            sb.AppendLine(I18n.T("Issuer") + ": " + cert.Issuer);
            if (cert.FriendlyName.Length > 0)
                sb.AppendLine(I18n.T("Friendly name") + ": " + cert.FriendlyName);
            sb.AppendLine(I18n.T("Store") + ": " + cert.StoreDisplay);
            sb.AppendLine(I18n.T("Valid from") + ": " +
                cert.NotBefore.ToString("yyyy-MM-dd HH:mm") + " · " +
                I18n.T("Expires") + ": " + cert.NotAfter.ToString("yyyy-MM-dd HH:mm") +
                " · " + I18n.T("Days left") + ": " + cert.DaysLeft);
            // Thumbprint/serial are public identifiers, not key material.
            sb.AppendLine(I18n.T("Thumbprint") + ": " + cert.Thumbprint);
            if (cert.SerialNumber.Length > 0)
                sb.AppendLine(I18n.T("Serial number") + ": " + cert.SerialNumber);
            sb.AppendLine();
            sb.Append(CertGuidanceText());
            _certDetail.Text = sb.ToString();
        }

        static string CertGuidanceText()
        {
            return L(
                "Guidance: renew expiring My (Personal) certificates through your CA/IT process before the " +
                "expiry date (VPN, Wi-Fi and code-signing break when they lapse). Expired Root/CA entries are " +
                "common and usually harmless — do not delete trust-store certificates just because they expired; " +
                "removal is a deliberate trust decision for IT, done in certmgr, not here. This tab is read-only " +
                "and never accesses private keys.",
                "Hướng dẫn: gia hạn chứng chỉ My (Personal) sắp hết hạn qua quy trình CA/IT trước ngày hết hạn " +
                "(VPN, Wi-Fi và ký số sẽ hỏng khi hết hạn). Chứng chỉ Root/CA đã hết hạn là bình thường và thường " +
                "vô hại — đừng xóa chứng chỉ kho tin cậy chỉ vì hết hạn; việc gỡ bỏ là quyết định tin cậy của IT, " +
                "thực hiện trong certmgr, không phải tại đây. Tab này chỉ đọc và không bao giờ truy cập khóa riêng.");
        }

        void RefreshAll()
        {
            if (_busy) return;
            _busy = true;
            SetStatus("Collecting (read-only)…");
            _refreshBtn.Enabled = false;
            Task.Run(() =>
            {
                BrowserAccountPostureResult result = null;
                string error = null;
                try { result = BrowserAccountPostureHelper.Collect(); }
                catch (Exception ex) { error = ex.GetType().Name + ": " + ex.Message; }
                PanelUi.Ui(this, () =>
                {
                    _busy = false;
                    if (IsDisposed) return;
                    _refreshBtn.Enabled = true;
                    if (error != null)
                    {
                        SetStatus("Collection failed: " + error);
                        return;
                    }
                    _result = result;
                    RenderBrowsers();
                    ApplyExtensionFilter();
                    RenderAccounts();
                    int review = 0, high = 0;
                    foreach (ExtensionInfo ext in result.Extensions)
                    {
                        if (ext.Badge == "REVIEW") review++;
                        else if (ext.Badge == "HIGH-ATTENTION") high++;
                    }
                    SetStatus("Collected " + result.CollectedAt.ToString("HH:mm:ss") + ": " +
                        result.Extensions.Count + " extension(s) (" + review + " REVIEW, " + high +
                        " HIGH-ATTENTION), " + result.Accounts.Count + " local account(s), " +
                        result.AdministratorMembers.Count + " administrator member(s)." +
                        (result.Notes.Count > 0 ? " " + result.Notes.Count + " note(s) in Accounts tab." : string.Empty));
                });
            });
        }

        void RenderBrowsers()
        {
            _browserList.BeginUpdate();
            try
            {
                _browserList.Items.Clear();
                if (_result == null) return;
                foreach (BrowserInfo browser in _result.Browsers)
                {
                    ListViewItem item = new ListViewItem(browser.Name);
                    item.SubItems.Add(browser.Version.Length > 0 ? browser.Version : "—");
                    item.SubItems.Add(browser.ProfileRootFound
                        ? browser.ProfileCount.ToString() : "not found");
                    item.SubItems.Add(browser.ExtensionCount.ToString());
                    item.SubItems.Add(browser.Note.Length > 0 ? browser.Note
                        : browser.ExecutablePath);
                    item.Tag = browser;
                    _browserList.Items.Add(item);
                }
            }
            finally { _browserList.EndUpdate(); }
        }

        void ApplyExtensionFilter()
        {
            if (_extensionList == null) return;
            string search = _searchBox == null ? string.Empty : (_searchBox.Text ?? string.Empty).Trim();
            string risk = _riskCombo == null || _riskCombo.SelectedIndex <= 0
                ? null : _riskCombo.SelectedItem.ToString();
            _extensionList.BeginUpdate();
            try
            {
                _extensionList.Items.Clear();
                if (_result == null) return;
                foreach (ExtensionInfo ext in _result.Extensions)
                {
                    if (risk != null && ext.Badge != risk) continue;
                    if (search.Length > 0 &&
                        (ext.Name + " " + ext.Browser + " " + ext.Profile + " " + ext.Id + " " +
                         ext.Permissions + " " + ext.HostAccess)
                            .IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    ListViewItem item = new ListViewItem(ext.Badge);
                    item.SubItems.Add(ext.Browser + " / " + ext.Profile);
                    item.SubItems.Add(ext.Name);
                    item.SubItems.Add(ext.Version.Length > 0 ? ext.Version : "—");
                    item.SubItems.Add(ext.State);
                    item.SubItems.Add(ext.Source);
                    item.SubItems.Add(L(ext.ExplanationEn, ext.ExplanationVn));
                    item.Tag = ext;
                    _extensionList.Items.Add(item);
                }
            }
            finally { _extensionList.EndUpdate(); }
        }

        void ShowSelectedExtension()
        {
            if (_extensionList.SelectedItems.Count == 0) return;
            ExtensionInfo ext = _extensionList.SelectedItems[0].Tag as ExtensionInfo;
            if (ext == null) return;
            _extensionDetail.Text =
                ext.Badge + " · " + ext.Name + " " + ext.Version + " (" + ext.Browser +
                " / " + ext.Profile + ")\r\n" +
                L(ext.ExplanationEn, ext.ExplanationVn) + "\r\n\r\n" + ext.Detail;
        }

        void RenderAccounts()
        {
            _accountList.BeginUpdate();
            try
            {
                _accountList.Items.Clear();
                if (_result == null) return;
                foreach (LocalAccountInfo account in _result.Accounts)
                {
                    ListViewItem item = new ListViewItem(account.Name);
                    item.SubItems.Add(account.Kind);
                    item.SubItems.Add(account.IsAdministrator ? "Yes" : "No");
                    item.SubItems.Add(account.Disabled ? "Disabled"
                        : account.Lockout ? "Locked out" : "Enabled");
                    item.SubItems.Add(PasswordSummary(account));
                    item.SubItems.Add(L(account.ObservationEn, account.ObservationVn));
                    item.Tag = account;
                    _accountList.Items.Add(item);
                }
            }
            finally { _accountList.EndUpdate(); }
            if (_result == null) return;
            _policyBox.Text = _result.PasswordPolicyText + "\r\n" + _result.CurrentUserText;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Administrators group members (" + _result.AdministratorMembers.Count + "): " +
                (_result.AdministratorMembers.Count > 0
                    ? string.Join(", ", _result.AdministratorMembers.ToArray())
                    : "none returned by WMI"));
            sb.AppendLine("Windows Hello / PIN / biometric: not verifiable from this app " +
                "(documented probe is WinRT/UWP only) — check Settings > Accounts > Sign-in options.");
            sb.AppendLine("Cloud MFA: cannot be verified locally — see Guidance tab.");
            if (_result.Notes.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Collection notes:");
                foreach (string note in _result.Notes) sb.AppendLine("- " + note);
            }
            _accountDetail.Text = sb.ToString();
        }

        static string PasswordSummary(LocalAccountInfo account)
        {
            string required = account.PasswordRequired == true ? "required"
                : account.PasswordRequired == false ? "NOT required" : "unknown";
            string expires = account.PasswordExpires == true ? "expires"
                : account.PasswordExpires == false ? "never expires" : "expiry unknown";
            return required + ", " + expires;
        }

        void ShowSelectedAccount()
        {
            if (_accountList.SelectedItems.Count == 0) return;
            LocalAccountInfo account = _accountList.SelectedItems[0].Tag as LocalAccountInfo;
            if (account == null) return;
            _accountDetail.Text =
                account.Name + (account.FullName.Length > 0 ? " (" + account.FullName + ")" : string.Empty) +
                " · " + account.Kind + (account.IsAdministrator ? " · Administrator" : " · Standard") + "\r\n" +
                "SID: " + account.Sid + "\r\n" +
                "State: " + (account.Disabled ? "Disabled" : "Enabled") +
                (account.Lockout ? ", locked out" : string.Empty) + "\r\n" +
                "Password: " + PasswordSummary(account) +
                ", changeable: " + (account.PasswordChangeable == true ? "yes"
                    : account.PasswordChangeable == false ? "no" : "unknown") + "\r\n" +
                L(account.ObservationEn, account.ObservationVn);
        }

        void ExportCsv()
        {
            if (_result == null)
            {
                SetStatus("Nothing to export yet — Refresh first.");
                return;
            }
            using (SaveFileDialog dialog = new SaveFileDialog {
                Filter = "CSV file (*.csv)|*.csv",
                FileName = "browser-account-security-" +
                    DateTime.Now.ToString("yyyyMMdd-HHmm") + ".csv"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string path = dialog.FileName;
                string csv = BrowserAccountPostureHelper.BuildCsv(_result);
                Task.Run(() =>
                {
                    string message;
                    try
                    {
                        File.WriteAllText(path, csv, new UTF8Encoding(true));
                        message = "Exported CSV: " + path;
                    }
                    catch (Exception ex)
                    {
                        message = "CSV export failed: " + ex.GetType().Name + ": " + ex.Message;
                    }
                    PanelUi.Ui(this, () => { if (!IsDisposed) SetStatus(message); });
                });
            }
        }

        void SetStatus(string text)
        {
            if (_status != null) _status.Text = text;
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _toolTip.Dispose();
            base.Dispose(disposing);
        }
    }
}
