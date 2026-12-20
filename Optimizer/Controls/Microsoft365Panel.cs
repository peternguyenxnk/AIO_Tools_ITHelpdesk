using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Microsoft 365 Repair Center panel (1.1). Diagnostics are read-only
    /// and load on first open. Backup/restore and cache cleanup confirm
    /// first, run off the UI thread, and show the verified result from
    /// Microsoft365Helper (which audit-logs every change).
    /// </summary>
    public sealed class Microsoft365Panel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        PanelUi.BufferedListView _list;
        TextBox _output;
        Label _status;
        bool _busy;
        bool _loadedOnce;

        public Microsoft365Panel()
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
                L("APPS & MAINTENANCE", "ỨNG DỤNG & BẢO TRÌ"),
                L("Microsoft 365 Repair Center", "Trung tâm sửa Microsoft 365"),
                L("Office, Outlook, Teams and OneDrive diagnostics, " +
                  "signature/rules backup and reversible Excel/Word/" +
                  "Outlook/Teams cache reset. Mail and document " +
                  "content is never read.",
                  "Chẩn đoán Office, Outlook, Teams và OneDrive, backup " +
                  "chữ ký/rules và reset cache Excel/Word/Outlook/Teams " +
                  "có thể khôi phục. Không đọc nội dung thư hay tài liệu."),
                ModuleKind.Maintenance),
                0, 0);

            FlowLayoutPanel toolbar = PanelUi.Toolbar();
            FluentButton scanBtn = PanelUi.Button(
                L("Scan", "Quét chẩn đoán"), 150, ButtonKind.Primary, Scan);
            FluentButton backupBtn = PanelUi.Button(
                L("\u2193 Backup Signatures + Rules", "\u2193 Backup chữ ký + rules"),
                250, ButtonKind.Standard, Backup);
            FluentButton restoreBtn = PanelUi.Button(
                L("\u21A9 Restore Signatures", "\u21A9 Khôi phục chữ ký"), 200,
                ButtonKind.Standard, Restore);
            FluentButton rulesBtn = PanelUi.Button(
                L("? Rules Export Guide", "? Hướng dẫn export rules"), 210,
                ButtonKind.Standard, ListRules);
            FluentButton clearCacheBtn = PanelUi.Button(
                L("\u267B Clear Teams Cache", "\u267B Dọn cache Teams"), 190,
                ButtonKind.Standard, ClearTeamsCache);
            FluentButton restoreCacheBtn = PanelUi.Button(
                L("\u21A9 Restore Teams Cache", "\u21A9 Khôi phục cache Teams"), 220,
                ButtonKind.Standard, RestoreTeamsCache);
            FluentButton clearOfficeBtn = PanelUi.Button(
                L("\u267B Clear Office Cache", "\u267B Dọn cache Office"), 200,
                ButtonKind.Standard, ClearOfficeCache);
            FluentButton restoreOfficeBtn = PanelUi.Button(
                L("\u21A9 Restore Office Cache", "\u21A9 Khôi phục cache Office"), 230,
                ButtonKind.Standard, RestoreOfficeCache);
            FluentButton profilesBtn = PanelUi.Button(
                L("\u2709 Mail Profiles", "\u2709 Profile thư"), 150,
                ButtonKind.Standard,
                () => ShowResult(Microsoft365Helper.OpenMailProfiles()));
            FluentButton repairBtn = PanelUi.Button(
                L("\u2692 Office Repair", "\u2692 Sửa Office"), 150,
                ButtonKind.Standard,
                () => ShowResult(Microsoft365Helper.OpenOfficeRepair()));
            FluentButton exportBtn = PanelUi.Button(
                L("\u2193 Export Report", "\u2193 Xuất báo cáo"), 160,
                ButtonKind.Standard, ExportReport);
            FluentButton signInBtn = PanelUi.Button(
                L("\u2713 Check Mail Sign-in",
                  "\u2713 Kiểm tra đăng nhập mail"), 270,
                ButtonKind.Standard,
                () => ShowResult(Microsoft365Helper.CheckMailSignIn()));
            FluentButton credentialBtn = PanelUi.Button(
                L("\u2699 Credential Manager",
                  "\u2699 Quản lý credential"), 250,
                ButtonKind.Standard,
                () => ShowResult(
                    Microsoft365Helper.OpenCredentialManager()));
            Hover(signInBtn,
                "What it does: lists Outlook profiles/accounts found on this PC and shows the password-prompt checklist. Stored passwords are never read or displayed; Microsoft 365 modern sign-in uses OAuth/MFA tokens.",
                "Liệt kê profile/tài khoản Outlook trên máy và hiện checklist xử lý vòng lặp hỏi mật khẩu. Không đọc hay hiển thị mật khẩu đã lưu; Microsoft 365 đăng nhập hiện đại dùng token OAuth/MFA.");
            Hover(backupBtn,
                "What it does: zips classic Outlook signature files with a SHA-256 manifest, and packs a rules .rwz file you exported in Outlook yourself. This app never automates Outlook or reads mailbox data.\nCaution: new Outlook signatures/rules live in the cloud; Exchange rules mostly live server-side with the mailbox.",
                "Đóng gói chữ ký Outlook classic kèm manifest SHA-256, và đóng kèm file rules .rwz do chính bạn export trong Outlook. App không tự động hóa Outlook và không đọc dữ liệu hộp thư. Chữ ký/rules của new Outlook nằm trên cloud; rules Exchange phần lớn nằm phía server theo hộp thư.");
            Hover(clearCacheBtn,
                "What it does: renames classic Teams cache folders to timestamped backups. Nothing is deleted.\nCaution: Teams must be fully closed first.",
                "Đổi tên thư mục cache Teams classic thành bản backup có dấu thời gian. Không xóa gì cả. Phải đóng hẳn Teams trước.");
            Hover(restoreBtn,
                "What it does: restores signature files from a backup ZIP, keeping current signatures as a timestamped backup folder.\nCaution: restart classic Outlook afterwards.",
                "Khôi phục chữ ký từ file ZIP backup, giữ chữ ký hiện tại thành thư mục backup. Khởi động lại Outlook classic sau khi khôi phục.");
            Hover(clearOfficeBtn,
                "What it does: resets Excel/Word/Outlook caches (Office document cache, Offline Address Book, attachment temp) by renaming them to timestamped backups.\nCaution: close all Office apps first. OST/PST and AutoRecover are never touched.",
                "Reset cache Excel/Word/Outlook (document cache, sổ địa chỉ offline, temp đính kèm) bằng cách đổi tên thành backup. Đóng hết ứng dụng Office trước. Không đụng OST/PST và AutoRecover.");
            toolbar.Dock = DockStyle.None;
            toolbar.AutoSize = true;
            toolbar.WrapContents = true;
            toolbar.Controls.AddRange(new Control[] { scanBtn, exportBtn });

            TableLayoutPanel actions = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            actions.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 52f));
            actions.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 48f));
            actions.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            actions.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            actions.Controls.Add(GroupedPanelUi.Group(
                L("1 \u00B7 SIGNATURES & RULES BACKUP",
                  "1 \u00B7 BACKUP CHỮ KÝ & RULES"),
                L("\u2193 saves a ZIP, \u21A9 restores it. Rules .rwz " +
                  "is exported by you inside Outlook.",
                  "\u2193 lưu file ZIP, \u21A9 khôi phục từ ZIP. " +
                  "File rules .rwz do bạn tự export trong Outlook."),
                Color.FromArgb(0, 103, 192),
                backupBtn, restoreBtn, rulesBtn), 0, 0);
            actions.Controls.Add(GroupedPanelUi.Group(
                L("2 \u00B7 CACHE RESET (REVERSIBLE)",
                  "2 \u00B7 RESET CACHE (KHÔI PHỤC ĐƯỢC)"),
                L("\u267B renames cache to a backup, never deletes. " +
                  "Close Teams/Office first.",
                  "\u267B đổi tên cache thành backup, không xóa. " +
                  "Đóng Teams/Office trước."),
                Color.FromArgb(202, 112, 0),
                clearOfficeBtn, restoreOfficeBtn,
                clearCacheBtn, restoreCacheBtn), 1, 0);
            actions.Controls.Add(GroupedPanelUi.Group(
                L("3 \u00B7 MAIL SIGN-IN & REPAIR",
                  "3 \u00B7 ĐĂNG NHẬP MAIL & SỬA OFFICE"),
                L("Password-prompt checklist, saved credentials, " +
                  "mail profiles and Office repair.",
                  "Checklist vòng lặp hỏi mật khẩu, credential đã " +
                  "lưu, profile thư và sửa Office."),
                Color.FromArgb(196, 43, 28),
                signInBtn, credentialBtn, profilesBtn, repairBtn), 0, 1);
            actions.Controls.Add(GroupedPanelUi.Group(
                L("4 \u00B7 CHECK & REPORT",
                  "4 \u00B7 KIỂM TRA & BÁO CÁO"),
                L("Scan first, then act. Export the diagnostic " +
                  "report for the ticket.",
                  "Quét chẩn đoán trước, rồi mới xử lý. Xuất báo " +
                  "cáo để đính kèm ticket."),
                Color.FromArgb(16, 124, 16),
                toolbar), 1, 1);
            root.Controls.Add(actions, 0, 1);

            _list = PanelUi.ListView(
                new[]
                {
                    L("Component", "Thành phần"), L("Status", "Trạng thái"),
                    L("Detail", "Chi tiết")
                },
                new[] { 240, 220, 520 });
            root.Controls.Add(_list, 0, 2);

            _output = PanelUi.LogBox(L(
                "Fix order for Outlook/Teams trouble: Scan first, back up " +
                "signatures + rules, then clear cache or repair. " +
                "Nothing here deletes profiles, OST/PST files or credentials.",
                "Thứ tự xử lý lỗi Outlook/Teams: Quét chẩn đoán trước, " +
                "backup chữ ký + rules, rồi mới dọn cache hoặc sửa Office. " +
                "Module này không xóa profile, file OST/PST hay credential."));
            root.Controls.Add(_output, 0, 3);

            _status = PanelUi.Label(
                L("Not scanned yet. Press Scan.", "Chưa quét. Bấm Quét chẩn đoán."),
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

        // ---------- actions ----------


        static Color StatusColor(string status)
        {
            string value = status ?? string.Empty;
            if (value.IndexOf("None found",
                    StringComparison.OrdinalIgnoreCase) >= 0 ||
                value.IndexOf("No account",
                    StringComparison.OrdinalIgnoreCase) >= 0 ||
                value.IndexOf("not running",
                    StringComparison.OrdinalIgnoreCase) >= 0)
                return Color.FromArgb(202, 112, 0);
            if (value.IndexOf("Warning",
                    StringComparison.OrdinalIgnoreCase) >= 0 ||
                value.IndexOf("over 72",
                    StringComparison.OrdinalIgnoreCase) >= 0)
                return Color.FromArgb(196, 43, 28);
            if (value.IndexOf("account(s)",
                    StringComparison.OrdinalIgnoreCase) >= 0 ||
                value.IndexOf("profile(s)",
                    StringComparison.OrdinalIgnoreCase) >= 0 ||
                value.IndexOf("running",
                    StringComparison.OrdinalIgnoreCase) >= 0)
                return Color.FromArgb(16, 124, 16);
            return Color.FromArgb(96, 96, 96);
        }

        void Scan()
        {
            RunBusy(L("Scanning Microsoft 365 components...",
                    "Đang quét các thành phần Microsoft 365..."),
                Microsoft365Helper.Diagnose,
                items =>
                {
                    _list.BeginUpdate();
                    try
                    {
                        _list.Items.Clear();
                        foreach (Microsoft365Helper.DiagnosticItem item in items)
                        {
                            ListViewItem row = new ListViewItem(new[]
                            {
                                item.Component,
                                item.Status,
                                item.Detail.Replace(Environment.NewLine, " | ")
                            });
                            row.UseItemStyleForSubItems = false;
                            row.SubItems[1].ForeColor =
                                StatusColor(item.Status);
                            row.SubItems[1].Font = new Font(
                                _list.Font, FontStyle.Bold);
                            _list.Items.Add(row);
                        }
                    }
                    finally { _list.EndUpdate(); }
                    _status.Text = string.Format(
                        L("Scan complete: {0} component(s) checked.",
                          "Quét xong: đã kiểm tra {0} thành phần."),
                        items.Count);
                });
        }

        void Backup()
        {
            if (_busy) return;
            string defaultName = "OutlookBackup_" + Environment.MachineName +
                "_" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".zip";
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "ZIP backup (*.zip)|*.zip",
                FileName = defaultName,
                Title = L("Save Outlook signature + rules backup",
                    "Lưu backup chữ ký + rules Outlook")
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string path = dialog.FileName;
                string rulesPath = null;
                DialogResult include = FluentMessageBox.Show(this,
                    L("Also pack an Outlook rules file (.rwz) that you " +
                      "exported in Outlook?\n\nYes: choose the .rwz " +
                      "file. No: back up signatures only.",
                      "Đóng gói kèm file rules Outlook (.rwz) bạn đã " +
                      "export trong Outlook?\n\nYes: chọn file .rwz. " +
                      "No: chỉ backup chữ ký."),
                    L("Microsoft 365 Repair Center",
                        "Trung tâm sửa Microsoft 365"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (include == DialogResult.Yes)
                {
                    using (OpenFileDialog rulesDialog = new OpenFileDialog
                    {
                        Filter = "Outlook rules (*.rwz)|*.rwz|All files (*.*)|*.*",
                        Title = L("Select exported Outlook rules file",
                            "Chọn file rules Outlook đã export")
                    })
                    {
                        if (rulesDialog.ShowDialog(this) != DialogResult.OK)
                            return;
                        rulesPath = rulesDialog.FileName;
                    }
                }
                RunAction(() =>
                    Microsoft365Helper.BackupSignaturesAndRules(path,
                        rulesPath), false);
            }
        }

        void Restore()
        {
            if (_busy) return;
            using (OpenFileDialog dialog = new OpenFileDialog
            {
                Filter = "ZIP backup (*.zip)|*.zip|All files (*.*)|*.*",
                Title = L("Select Outlook backup ZIP",
                    "Chọn file ZIP backup Outlook")
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string path = dialog.FileName;
                if (!Confirm(L(
                        "Restore signatures from this backup?\n\n" +
                        "Current signatures are kept as a timestamped " +
                        "backup folder first. Rules are not auto-restored: " +
                        "they mostly live server-side with the mailbox.",
                        "Khôi phục chữ ký từ bản backup này?\n\n" +
                        "Chữ ký hiện tại được giữ thành thư mục backup " +
                        "trước. Rules không tự khôi phục vì phần lớn nằm " +
                        "phía server theo hộp thư.")))
                    return;
                RunAction(() =>
                    Microsoft365Helper.RestoreSignatures(path), true);
            }
        }

        void ListRules()
        {
            RunAction(Microsoft365Helper.RulesGuidance, false);
        }

        void ClearTeamsCache()
        {
            if (!Confirm(L(
                    "Clear classic Teams cache?\n\n" +
                    "Cache folders are renamed to timestamped backups, " +
                    "not deleted. Teams must be fully closed first.",
                    "Dọn cache Teams classic?\n\n" +
                    "Thư mục cache được đổi tên thành bản backup, không " +
                    "bị xóa. Phải đóng hẳn Teams trước.")))
                return;
            RunAction(Microsoft365Helper.ClearTeamsCache, true);
        }

        void RestoreTeamsCache()
        {
            if (!Confirm(L(
                    "Restore the latest Teams cache backup?\n\n" +
                    "Teams must be fully closed first.",
                    "Khôi phục bản backup cache Teams gần nhất?\n\n" +
                    "Phải đóng hẳn Teams trước.")))
                return;
            RunAction(Microsoft365Helper.RestoreTeamsCache, true);
        }

        void ClearOfficeCache()
        {
            if (!Confirm(L(
                    "Reset Excel / Word / Outlook cache?\n\n" +
                    "Save your work and close all Office apps first. " +
                    "Cache folders are renamed to timestamped backups, " +
                    "not deleted. OST/PST mail files and AutoRecover " +
                    "are never touched. Outlook will re-download the " +
                    "address book on next start.",
                    "Reset cache Excel / Word / Outlook?\n\n" +
                    "Lưu công việc và đóng hết ứng dụng Office trước. " +
                    "Thư mục cache được đổi tên thành bản backup, không " +
                    "bị xóa. File thư OST/PST và AutoRecover không bị " +
                    "đụng tới. Outlook sẽ tải lại sổ địa chỉ ở lần " +
                    "mở sau.")))
                return;
            RunAction(Microsoft365Helper.ClearOfficeCache, true);
        }

        void RestoreOfficeCache()
        {
            if (!Confirm(L(
                    "Restore the latest Office cache backup?\n\n" +
                    "Close all Office apps first.",
                    "Khôi phục bản backup cache Office gần nhất?\n\n" +
                    "Đóng hết ứng dụng Office trước.")))
                return;
            RunAction(Microsoft365Helper.RestoreOfficeCache, true);
        }

        void ExportReport()
        {
            if (_busy) return;
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "Text report (*.txt)|*.txt",
                FileName = "Microsoft365Report_" + Environment.MachineName +
                    "_" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".txt",
                Title = L("Save Microsoft 365 diagnostic report",
                    "Lưu báo cáo chẩn đoán Microsoft 365")
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string path = dialog.FileName;
                RunAction(() =>
                {
                    try
                    {
                        File.WriteAllText(path,
                            Microsoft365Helper.BuildDiagnosticReport());
                        return Microsoft365Helper.Result.Success(
                            L("Report written to ", "Đã ghi báo cáo vào ") +
                            path);
                    }
                    catch (Exception ex)
                    {
                        return Microsoft365Helper.Result.Failure(
                            "Could not write report: " + ex.Message);
                    }
                }, false);
            }
        }

        // ---------- plumbing ----------

        bool Confirm(string text)
        {
            return FluentMessageBox.Show(this, text,
                L("Microsoft 365 Repair Center", "Trung tâm sửa Microsoft 365"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) ==
                DialogResult.Yes;
        }

        void RunAction(Func<Microsoft365Helper.Result> action, bool scanAfter)
        {
            RunBusy(L("Working...", "Đang xử lý..."), action, result =>
            {
                ShowResult(result);
                if (scanAfter) Scan();
            });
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

        void ShowResult(Microsoft365Helper.Result result)
        {
            if (result == null) return;
            _status.Text = result.Ok
                ? L("Done.", "Xong.")
                : L("Not completed. See details below.",
                    "Chưa hoàn thành. Xem chi tiết bên dưới.");
            Log(result.Message);
            if (!result.Ok)
                FluentMessageBox.Show(this, result.Message,
                    L("Microsoft 365 Repair Center",
                        "Trung tâm sửa Microsoft 365"),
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
