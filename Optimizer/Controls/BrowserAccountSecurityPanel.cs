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
    /// UI only: all collection/parsing lives in BrowserAccountPostureHelper.
    /// Profiles are never modified; cookies/passwords/history are never read.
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

            _tabs = PanelUi.Tabs(BuildBrowsersTab(), BuildAccountsTab(), BuildGuidanceTab());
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
                "extensions.json. Không thay đổi gì và không bao giờ đọc cookie, mật khẩu, lịch sử. LOW = không thấy quyền " +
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
