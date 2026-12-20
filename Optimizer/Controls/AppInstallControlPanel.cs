using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// App Install Control panel (1.1). Diagnostics are read-only.
    /// Policy toggles confirm first, require administrator rights,
    /// back up previous values and verify by reading back.
    /// AppLocker is exported AuditOnly for IT review, never enforced
    /// from here.
    /// </summary>
    public sealed class AppInstallControlPanel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        PanelUi.BufferedListView _list;
        TextBox _output;
        Label _status;
        bool _busy;
        bool _loadedOnce;

        public AppInstallControlPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            _toolTip.InitialDelay = 450;
            _toolTip.AutoPopDelay = 12000;
            BuildUi();
            ApplyTheme(ThemeManager.Current);
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));
            TableLayoutPanel root = PanelUi.Rows(74, 318, 0, 104, 30);
            root.Controls.Add(PanelUi.Header(
                L("SECURITY", "BẢO MẬT"),
                L("App Install Control", "Kiểm soát cài ứng dụng"),
                L("Block unapproved installs with Windows policy: MSI, " +
                  "Microsoft Store, winget and packaged apps, plus an " +
                  "AppLocker AuditOnly starter policy for IT review. " +
                  "Works only when daily users are standard accounts.",
                  "Chặn cài ứng dụng chưa được duyệt bằng policy " +
                  "Windows: MSI, Microsoft Store, winget và app đóng " +
                  "gói, kèm policy AppLocker AuditOnly để IT duyệt. " +
                  "Chỉ hiệu quả khi user hằng ngày là tài khoản thường."),
                ModuleKind.Security),
                0, 0);

            FlowLayoutPanel toolbar = PanelUi.Toolbar();
            FluentButton scanBtn = PanelUi.Button(
                L("Scan", "Quét trạng thái"), 150, ButtonKind.Primary, Scan);
            FluentButton msiBlockBtn = PanelUi.Button(
                L("\u26D4 Block MSI (unmanaged)", "\u26D4 Chặn MSI chưa duyệt"), 240,
                ButtonKind.Standard,
                () => SetMsi(1));
            FluentButton msiBlockAllBtn = PanelUi.Button(
                L("\u26D4 Block All MSI", "\u26D4 Chặn mọi MSI"), 170,
                ButtonKind.Standard,
                () => SetMsi(2));
            FluentButton msiAllowBtn = PanelUi.Button(
                L("\u2713 Allow MSI", "\u2713 Cho phép MSI"), 150,
                ButtonKind.Standard,
                () => SetMsi(0));
            FluentButton storeBtn = PanelUi.Button(
                L("\u26D4 Block Store", "\u26D4 Chặn Store"), 150,
                ButtonKind.Standard,
                () => Toggle(
                    L("Block Microsoft Store on this PC?",
                        "Chặn Microsoft Store trên máy này?"),
                    () => AppInstallControlHelper.SetStoreBlocked(true)));
            FluentButton storeAllowBtn = PanelUi.Button(
                L("\u2713 Allow Store", "\u2713 Cho phép Store"), 150,
                ButtonKind.Standard,
                () => Toggle(
                    L("Allow Microsoft Store again?",
                        "Cho phép Microsoft Store lại?"),
                    () => AppInstallControlHelper.SetStoreBlocked(false)));
            FluentButton wingetBtn = PanelUi.Button(
                L("\u26D4 Block winget", "\u26D4 Chặn winget"), 150,
                ButtonKind.Standard,
                () => Toggle(
                    L("Block winget / App Installer on this PC?",
                        "Chặn winget / App Installer trên máy này?"),
                    () => AppInstallControlHelper.SetWingetBlocked(true)));
            FluentButton wingetAllowBtn = PanelUi.Button(
                L("\u2713 Allow winget", "\u2713 Cho phép winget"), 160,
                ButtonKind.Standard,
                () => Toggle(
                    L("Allow winget / App Installer again?",
                        "Cho phép winget / App Installer lại?"),
                    () => AppInstallControlHelper.SetWingetBlocked(false)));
            FluentButton appxBtn = PanelUi.Button(
                L("\u26D4 Block MSIX for Users", "\u26D4 Chặn MSIX cho user"), 220,
                ButtonKind.Standard,
                () => Toggle(
                    L("Block non-admin MSIX/AppX installs?",
                        "Chặn user thường cài MSIX/AppX?"),
                    () => AppInstallControlHelper
                        .SetPackagedAppBlock(true)));
            FluentButton blockUpdateBtn = PanelUi.Button(
                L("\u26D4 Block Windows Update", "\u26D4 Chặn Windows Update"), 240,
                ButtonKind.Standard,
                () => Toggle(
                    L("Block Windows Update on this PC?\n\n" +
                      "Automatic updates and the Settings update " +
                      "page will be off for all users, including " +
                      "administrators, until reopened here. Leaving " +
                      "this on is a security risk.",
                      "Chặn Windows Update trên máy này?\n\n" +
                      "Cập nhật tự động và trang update trong " +
                      "Settings sẽ tắt cho mọi user, kể cả " +
                      "administrator, cho đến khi mở lại tại đây. " +
                      "Để lâu là rủi ro bảo mật."),
                    () => AppInstallControlHelper
                        .SetWindowsUpdateBlocked(true)));
            FluentButton allowUpdateBtn = PanelUi.Button(
                L("\u2713 Allow Windows Update", "\u2713 Mở Windows Update"), 230,
                ButtonKind.Standard,
                () => Toggle(
                    L("Reopen Windows Update on this PC?",
                        "Mở lại Windows Update trên máy này?"),
                    () => AppInstallControlHelper
                        .SetWindowsUpdateBlocked(false)));
            FluentButton openUpdateBtn = PanelUi.Button(
                L("\u2197 Open Windows Update", "\u2197 Mở trang Update"), 210,
                ButtonKind.Standard,
                () => ShowResult(AppInstallControlHelper
                    .OpenWindowsUpdate()));
            FluentButton exportBtn = PanelUi.Button(
                L("\u2193 Export AppLocker Audit Policy",
                    "\u2193 Xuất policy AppLocker Audit"), 290,
                ButtonKind.Standard, ExportAppLocker);
            FluentButton secpolBtn = PanelUi.Button(
                L("Local Security Policy", "Local Security Policy"), 230,
                ButtonKind.Standard,
                () => ShowResult(AppInstallControlHelper
                    .OpenLocalSecurityPolicy()));
            FluentButton usersBtn = PanelUi.Button(
                L("Local Users", "User cục bộ"), 150,
                ButtonKind.Standard,
                () => ShowResult(AppInstallControlHelper
                    .OpenLocalUsers()));
            FluentButton restoreBtn = PanelUi.Button(
                L("\u21A9 Restore Previous Policy", "\u21A9 Khôi phục policy cũ"), 240,
                ButtonKind.Standard,
                () => Toggle(
                    L("Restore install policy values from before " +
                      "this tab first changed them?",
                        "Khôi phục giá trị policy trước khi tab này " +
                      "thay đổi lần đầu?"),
                    AppInstallControlHelper.RestorePreviousPolicy));
            Hover(msiBlockBtn,
                "What it does: sets DisableMSI=1. Standard users cannot install unmanaged MSI packages; IT-managed/elevated installs still work.\nCaution: does not block .exe installers or portable apps; use AppLocker for those.",
                "Đặt DisableMSI=1. User thường không cài được MSI chưa duyệt; IT cài có quản trị vẫn được. Không chặn installer .exe hay app portable; phần đó dùng AppLocker.");
            Hover(exportBtn,
                "What it does: writes an AppLocker starter policy XML in AuditOnly mode (logs only, blocks nothing) for IT to review and import on a pilot PC.\nCaution: never enforce before an audit period; a wrong allowlist locks out legitimate apps.",
                "Xuất file XML policy AppLocker khởi đầu ở chế độ AuditOnly (chỉ ghi log, không chặn) để IT duyệt và import trên máy pilot. Không Enforce trước thời gian audit; allowlist sai sẽ khóa cả app hợp lệ.");
            toolbar.Dock = DockStyle.None;
            toolbar.AutoSize = true;
            toolbar.WrapContents = true;
            toolbar.Controls.AddRange(new Control[]
            {
                scanBtn, restoreBtn
            });

            TableLayoutPanel actions = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            actions.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 56f));
            actions.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 44f));
            actions.RowStyles.Add(
                new RowStyle(SizeType.Percent, 58f));
            actions.RowStyles.Add(
                new RowStyle(SizeType.Percent, 42f));
            actions.Controls.Add(GroupedPanelUi.Group(
                L("1 \u00B7 BLOCK APP INSTALLS",
                  "1 \u00B7 CHẶN CÀI ỨNG DỤNG"),
                L("Red \u26D4 blocks, green \u2713 allows. MSI, Store, " +
                  "winget and MSIX are separate doors; close each one.",
                  "Đỏ \u26D4 là chặn, xanh \u2713 là cho phép. MSI, " +
                  "Store, winget, MSIX là các cửa riêng, chặn từng cửa."),
                Color.FromArgb(196, 43, 28),
                msiBlockBtn, msiAllowBtn, msiBlockAllBtn,
                storeBtn, storeAllowBtn, wingetBtn, wingetAllowBtn,
                appxBtn), 0, 0);
            actions.Controls.Add(GroupedPanelUi.Group(
                L("2 \u00B7 WINDOWS UPDATE",
                  "2 \u00B7 WINDOWS UPDATE"),
                L("Block only for maintenance windows; reopen for " +
                  "monthly security patching.",
                  "Chỉ chặn trong cửa sổ bảo trì; mở lại để vá bảo " +
                  "mật hàng tháng."),
                Color.FromArgb(0, 103, 192),
                blockUpdateBtn, allowUpdateBtn, openUpdateBtn), 1, 0);
            actions.Controls.Add(GroupedPanelUi.Group(
                L("3 \u00B7 APPLOCKER & ADMIN TOOLS",
                  "3 \u00B7 APPLOCKER & CÔNG CỤ QUẢN TRỊ"),
                L("AppLocker export is AuditOnly: it logs, it does " +
                  "not block anything yet.",
                  "Policy AppLocker xuất ra là AuditOnly: chỉ ghi " +
                  "log, chưa chặn gì cả."),
                Color.FromArgb(135, 100, 184),
                exportBtn, secpolBtn, usersBtn), 0, 1);
            Panel scanGroup = GroupedPanelUi.Group(
                L("4 \u00B7 CHECK & UNDO",
                  "4 \u00B7 KIỂM TRA & HOÀN TÁC"),
                L("Scan shows the real policy state. Restore puts " +
                  "back values from before this tab first changed them.",
                  "Quét để xem trạng thái policy thật. Khôi phục đưa " +
                  "về giá trị trước lần đầu tab này thay đổi."),
                Color.FromArgb(16, 124, 16),
                toolbar);
            actions.Controls.Add(scanGroup, 1, 1);
            root.Controls.Add(actions, 0, 1);

            _list = PanelUi.ListView(
                new[]
                {
                    L("Control", "Kiểm soát"), L("Status", "Trạng thái"),
                    L("Detail", "Chi tiết")
                },
                new[] { 240, 220, 520 });
            root.Controls.Add(_list, 0, 2);

            _output = PanelUi.LogBox(L(
                "Recommended rollout: standard user accounts first, " +
                "then Block MSI (unmanaged) + Block Store + Block " +
                "winget, then AppLocker AuditOnly on a pilot PC for " +
                "1-2 weeks before enforcing. Approved installs are " +
                "done by IT with the separate admin account.",
                "Lộ trình khuyến nghị: chuyển user sang tài khoản " +
                "thường trước, rồi Chặn MSI chưa duyệt + Chặn Store " +
                "+ Chặn winget, sau đó AppLocker AuditOnly trên máy " +
                "pilot 1-2 tuần rồi mới Enforce. App được duyệt do " +
                "IT cài bằng tài khoản admin riêng."));
            root.Controls.Add(_output, 0, 3);

            _status = PanelUi.Label(
                L("Not scanned yet. Press Scan.",
                    "Chưa quét. Bấm Quét trạng thái."),
                9f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 4);
            Controls.Add(root);

            VisibleChanged += (s, e) =>
            {
                if (Visible && !_loadedOnce)
                {
                    _loadedOnce = true;
                    Scan();
                }
            };
        }


        void Scan()
        {
            RunBusy(L("Scanning install controls...",
                    "Đang quét kiểm soát cài ứng dụng..."),
                AppInstallControlHelper.Diagnose,
                items =>
                {
                    _list.BeginUpdate();
                    try
                    {
                        _list.Items.Clear();
                        foreach (AppInstallControlHelper.DiagnosticItem
                            item in items)
                        {
                            ListViewItem row = new ListViewItem(new[]
                            {
                                item.Component,
                                item.Status,
                                item.Detail.Replace(
                                    Environment.NewLine, " | ")
                            });
                            row.UseItemStyleForSubItems = false;
                            Color statusColor = StatusColor(item.Status);
                            row.SubItems[1].ForeColor = statusColor;
                            row.SubItems[1].Font = new Font(
                                _list.Font, FontStyle.Bold);
                            _list.Items.Add(row);
                        }
                    }
                    finally { _list.EndUpdate(); }
                    _status.Text = string.Format(
                        L("Scan complete: {0} control(s) checked.",
                          "Quét xong: đã kiểm tra {0} kiểm soát."),
                        items.Count);
                });
        }

        static Color StatusColor(string status)
        {
            string value = status ?? string.Empty;
            if (value.IndexOf("may ignore",
                    StringComparison.OrdinalIgnoreCase) >= 0 ||
                value.IndexOf("restart pending",
                    StringComparison.OrdinalIgnoreCase) >= 0 ||
                value.IndexOf("AuditOnly",
                    StringComparison.OrdinalIgnoreCase) >= 0)
                return Color.FromArgb(202, 112, 0);
            if (value.IndexOf("Blocked",
                    StringComparison.OrdinalIgnoreCase) >= 0 ||
                value.IndexOf("Enforce",
                    StringComparison.OrdinalIgnoreCase) >= 0)
                return Color.FromArgb(196, 43, 28);
            if (value.IndexOf("Allowed",
                    StringComparison.OrdinalIgnoreCase) >= 0 ||
                value.IndexOf("standard user",
                    StringComparison.OrdinalIgnoreCase) >= 0)
                return Color.FromArgb(16, 124, 16);
            return Color.FromArgb(96, 96, 96);
        }

        void SetMsi(int mode)
        {
            string text = mode == 1
                ? L("Block unmanaged MSI installs?\n\nStandard users " +
                    "will not be able to install MSI packages. " +
                    "IT-managed/elevated installs still work.",
                    "Chặn cài MSI chưa duyệt?\n\nUser thường sẽ " +
                    "không cài được gói MSI. IT cài có quản trị " +
                    "vẫn được.")
                : mode == 2
                    ? L("Block ALL MSI installs?\n\nThis also blocks " +
                        "repair and reinstall of existing MSI apps " +
                        "until you allow MSI again.",
                        "Chặn MỌI cài đặt MSI?\n\nViệc này cũng chặn " +
                        "sửa chữa/cài lại app MSI hiện có cho đến khi " +
                        "bạn cho phép MSI lại.")
                    : L("Allow MSI installs again?",
                        "Cho phép cài MSI lại?");
            Toggle(text, () => AppInstallControlHelper.SetMsiMode(mode));
        }

        void Toggle(string confirmText,
            Func<AppInstallControlHelper.Result> action)
        {
            if (_busy) return;
            if (!Confirm(confirmText)) return;
            RunBusy(L("Applying policy...", "Đang áp policy..."),
                action,
                result =>
                {
                    ShowResult(result);
                    Scan();
                });
        }

        void ExportAppLocker()
        {
            if (_busy) return;
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "AppLocker policy XML (*.xml)|*.xml",
                FileName = "AppLocker-AuditOnly-" +
                    Environment.MachineName + ".xml",
                Title = L("Save AppLocker AuditOnly starter policy",
                    "Lưu policy AppLocker AuditOnly khởi đầu")
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string path = dialog.FileName;
                RunBusy(L("Writing policy file...",
                        "Đang ghi file policy..."),
                    () => AppInstallControlHelper
                        .ExportAppLockerAuditPolicy(path),
                    ShowResult);
            }
        }

        bool Confirm(string text)
        {
            return FluentMessageBox.Show(this, text,
                L("App Install Control", "Kiểm soát cài ứng dụng"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) ==
                DialogResult.Yes;
        }

        void RunBusy<T>(string busyText, Func<T> work, Action<T> done)
        {
            if (_busy) return;
            _busy = true;
            _status.Text = busyText;
            Task.Run(() =>
            {
                T result = work();
                PanelUi.Ui(this, () =>
                {
                    _busy = false;
                    done(result);
                });
            });
        }

        void ShowResult(AppInstallControlHelper.Result result)
        {
            if (result == null) return;
            _status.Text = result.Ok
                ? L("Done.", "Xong.")
                : L("Not completed. See details below.",
                    "Chưa hoàn thành. Xem chi tiết bên dưới.");
            Log(result.Message);
            if (!result.Ok)
                FluentMessageBox.Show(this, result.Message,
                    L("App Install Control", "Kiểm soát cài ứng dụng"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        void Log(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            foreach (string line in text.Split(
                new[] { "\r\n", "\n" }, StringSplitOptions.None))
                PanelUi.AppendLog(_output, line);
        }

        void Hover(Control control, string english, string vietnamese)
        {
            _toolTip.SetToolTip(control, I18n.Pick(english, vietnamese));
        }

        static string L(string en, string vn) { return I18n.Pick(en, vn); }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }
    }
}
