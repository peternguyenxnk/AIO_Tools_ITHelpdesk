using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// SecureErasePanel - Security / Secure Erase (NIST SP 800-88) category
    /// (v1.0.3 Batch 4). Classified tabs:
    ///  1 Decide (Clear/Purge/Destroy + decision helper, executes nothing)
    ///  2 File/Folder Clear (IMPLEMENTED: overwrite + verify + rename/delete)
    ///  3 Free-Space Wipe (IMPLEMENTED, bounded, non-system drive only)
    ///  4 Purge/Destroy Guidance (GUIDANCE ONLY - this app never issues a
    ///    drive sanitize command and never erases a disk/partition; an
    ///    operator-attested record can document external work)
    ///  5 Records (sanitization records stored in %APPDATA%)
    /// UI only: all logic lives in SecureEraseHelper. Never one-click:
    /// preview + acknowledgement + typed confirmation + double confirm.
    /// </summary>
    public sealed class SecureErasePanel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        MoonTabs _tabs;
        Label _status;
        bool _busy;
        CancellationTokenSource _cts;
        int _lastPercent = -1;
        int _lastProgressTick;

        ComboBox _mediaCombo;
        ComboBox _reuseCombo;
        ComboBox _sensitiveCombo;
        ComboBox _workingCombo;
        TextBox _recommendBox;

        TextBox _targetPathBox;
        ComboBox _passesCombo;
        ComboBox _patternCombo;
        ComboBox _verifyCombo;
        TextBox _previewBox;
        CheckBox _ackCheck;
        TextBox _typedBox;
        Label _typedHint;
        ProgressBar _progress;
        FluentButton _eraseBtn;
        FluentButton _cancelBtn;
        TextBox _eraseLog;
        SecureErasePreview _preview;

        TextBox _freeFolderBox;
        ComboBox _freePatternCombo;
        TextBox _freePreviewBox;
        CheckBox _freeAckCheck;
        TextBox _freeTypedBox;
        Label _freeTypedHint;
        ProgressBar _freeProgress;
        FluentButton _wipeBtn;
        FluentButton _freeCancelBtn;
        TextBox _freeLog;
        FreeSpacePreview _freePreview;

        ComboBox _attestClassCombo;
        TextBox _attestMediaBox;
        TextBox _attestSerialBox;
        TextBox _attestMethodBox;
        TextBox _attestVerifyBox;

        PanelUi.BufferedListView _recordList;
        TextBox _recordPreview;

        public SecureErasePanel()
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
            TableLayoutPanel root = PanelUi.Rows(74, 0, 30);
            root.Controls.Add(PanelUi.Header(
                I18n.T("SECURITY / SECURE ERASE (NIST SP 800-88)"),
                I18n.T("Secure Erase / Media Sanitization"),
                I18n.T("Clear is implemented for files/free space. Purge and Destroy are guidance only - never one-click.")), 0, 0);
            _tabs = PanelUi.Tabs(BuildDecideTab(), BuildFileTab(), BuildFreeSpaceTab(),
                BuildGuidanceTab(), BuildCertificatesTab());
            root.Controls.Add(_tabs, 0, 1);
            _status = PanelUi.Label(I18n.T("Ready. Start with tab 1 (Decide). Nothing is erased without preview + typed confirmation."),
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

        static TextBox PathBox(int width)
        {
            return new TextBox {
                Width = Draw.SI(width),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4))
            };
        }

        // ------------------------------------------------------------------
        // Tab 1: Decide
        // ------------------------------------------------------------------
        TabPage BuildDecideTab()
        {
            TabPage page = new TabPage(I18n.T("1 · Decide"));
            TableLayoutPanel root = PanelUi.Rows(92, 150, 46, 0);
            root.Controls.Add(Explain(L(
                "BEGINNER WARNINGS: back up first and verify the backup; erased data cannot be recovered; " +
                "do NOT erase anything under legal hold / investigation / retention policy; overwriting flash " +
                "(SSD/NVMe/USB) adds wear and may miss hidden cells. This panel follows NIST SP 800-88 Rev. 2 " +
                "(Rev. 1 was withdrawn 2025-09-26) - the Clear/Purge/Destroy categories carry over.",
                "CẢNH BÁO CHO NGƯỜI MỚI: sao lưu trước và kiểm tra bản sao lưu; dữ liệu đã xóa không khôi phục được; " +
                "không xóa bất cứ thứ gì đang bị giữ pháp lý/điều tra/chính sách lưu trữ; ghi đè flash (SSD/NVMe/USB) " +
                "gây mòn và có thể sót ô ẩn. Panel này theo NIST SP 800-88 Rev. 2 (Rev. 1 đã bị rút ngày " +
                "2025-09-26) - các nhóm Clear/Purge/Destroy vẫn giữ nguyên.")), 0, 0);

            PanelUi.BufferedListView list = PanelUi.ListView(
                new[] { I18n.T("Class"), L("Meaning", "Ý nghĩa"), L("In this app", "Trong ứng dụng này") },
                new[] { 110, 760, 300 });
            AddClassRow(list, "Clear",
                "Logical overwrite via standard read/write; protects against simple recovery tools. Media stays usable.",
                "Ghi đè logic qua đọc/ghi thông thường; chống công cụ khôi phục đơn giản. Media dùng tiếp được.",
                "IMPLEMENTED: file/folder + free-space (tabs 2-3)");
            AddClassRow(list, "Purge",
                "Laboratory-resistant: ATA/NVMe Secure Erase/Sanitize, cryptographic erase, degauss (magnetic only). Media usually reusable.",
                "Chống phòng lab: Secure Erase/Sanitize ATA/NVMe, xóa mật mã, khử từ (chỉ từ tính). Thường dùng tiếp được.",
                "GUIDANCE ONLY (tab 4) - never executed here");
            AddClassRow(list, "Destroy",
                "Laboratory-resistant AND media unusable afterwards: shred, disintegrate, incinerate.",
                "Chống phòng lab VÀ media không dùng được nữa: hủy cắt, nghiền, đốt.",
                "GUIDANCE ONLY (tab 4) - never executed here");
            root.Controls.Add(list, 0, 1);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.Add(PanelUi.Label(I18n.T("Media:"), 9.5f, Typography.Weight.Regular, true));
            _mediaCombo = PanelUi.Combo(new[] { I18n.T("HDD"), I18n.T("SSD"), I18n.T("NVMe"), I18n.T("USB") }, 0, 110);
            bar.Controls.Add(_mediaCombo);
            bar.Controls.Add(PanelUi.Label(I18n.T("Reuse/transfer?"), 9.5f, Typography.Weight.Regular, true));
            _reuseCombo = PanelUi.Combo(new[] { I18n.T("Yes - reuse/transfer"), I18n.T("No - dispose") }, 0, 190);
            bar.Controls.Add(_reuseCombo);
            bar.Controls.Add(PanelUi.Label(I18n.T("Sensitive?"), 9.5f, Typography.Weight.Regular, true));
            _sensitiveCombo = PanelUi.Combo(new[] { I18n.T("Low sensitivity"), I18n.T("Sensitive") }, 0, 160);
            bar.Controls.Add(_sensitiveCombo);
            bar.Controls.Add(PanelUi.Label(I18n.T("Drive works?"), 9.5f, Typography.Weight.Regular, true));
            _workingCombo = PanelUi.Combo(new[] { I18n.T("Yes - detected"), I18n.T("No - dead/undetected") }, 0, 190);
            bar.Controls.Add(_workingCombo);
            FluentButton recommendBtn = PanelUi.Button(I18n.T("Recommend"), 150, ButtonKind.Primary, Recommend);
            Hover(recommendBtn,
                "Shows a Clear/Purge/Destroy recommendation from your four answers. It erases nothing.",
                "Hiển thị khuyến nghị Clear/Purge/Destroy từ 4 lựa chọn. Không xóa gì cả.");
            bar.Controls.Add(recommendBtn);
            root.Controls.Add(bar, 0, 2);

            _recommendBox = PanelUi.LogBox(
                I18n.T("Answer the four questions, then Recommend.\r\n" +
                "Media advice: HDD - Clear overwrite is meaningful, Purge for sensitive transfer. " +
                "SSD/NVMe - prefer manufacturer/BIOS Purge; file overwrite is weakened by wear-leveling. " +
                "USB flash - Purge support varies; Destroy is often the honest option for sensitive sticks."));
            root.Controls.Add(_recommendBox, 0, 3);
            page.Controls.Add(root);
            return page;
        }

        static void AddClassRow(PanelUi.BufferedListView list, string cls, string en, string vn, string app)
        {
            ListViewItem item = new ListViewItem(cls);
            item.SubItems.Add(L(en, vn));
            item.SubItems.Add(app);
            list.Items.Add(item);
        }

        void Recommend()
        {
            string media = _mediaCombo.SelectedItem.ToString();
            bool reuse = _reuseCombo.SelectedIndex == 0;
            bool sensitive = _sensitiveCombo.SelectedIndex == 1;
            bool working = _workingCombo.SelectedIndex == 0;
            _recommendBox.Text = SecureEraseHelper.Recommend(media, reuse, sensitive, working);
            SetStatus("Recommendation shown. Nothing was erased.");
        }

        // ------------------------------------------------------------------
        // Tab 2: File/folder Clear (implemented)
        // ------------------------------------------------------------------
        TabPage BuildFileTab()
        {
            TabPage page = new TabPage(I18n.T("2 · File/Folder Clear"));
            TableLayoutPanel root = PanelUi.Rows(84, 46, 46, 92, 84, 26, 46, 0);
            root.Controls.Add(Explain(L(
                "IMPLEMENTED (Clear, SP 800-88 Rev. 2): overwrite file content and alternate data streams " +
                "(1 pass is the NIST-documented Clear technique for modern HDDs; 3 passes adds time/wear, not " +
                "NIST assurance), flush to disk, sampled or full read-back verification, then rename + truncate + " +
                "delete. Windows/Program Files/this app/drive roots/links are refused; locked files are reported " +
                "with the holding app when Windows can identify it, never force-closed. Preview warns about " +
                "shadow copies, cloud sync and SSD limits. Does NOT clean free space, metadata, shadow copies, " +
                "cloud copies, or SSD hidden cells.",
                "ĐÃ TRIỂN KHAI (Clear, SP 800-88 Rev. 2): ghi đè nội dung file và alternate data stream (1 lượt là " +
                "kỹ thuật Clear NIST ghi nhận cho HDD hiện đại; 3 lượt chỉ thêm thời gian/mòn, không thêm bảo đảm " +
                "NIST), flush xuống đĩa, kiểm chứng đọc lại lấy mẫu hoặc toàn bộ, rồi đổi tên + cắt + xóa. Từ chối " +
                "Windows/Program Files/ứng dụng này/gốc ổ/link; file đang khóa sẽ báo kèm ứng dụng đang giữ nếu " +
                "Windows xác định được, không ép đóng. Preview cảnh báo shadow copy, đồng bộ cloud và giới hạn SSD. " +
                "Không làm sạch dung lượng trống, metadata, shadow copy, bản cloud hay ô ẩn SSD.")), 0, 0);

            FlowLayoutPanel pathBar = PanelUi.Toolbar();
            _targetPathBox = PathBox(520);
            pathBar.Controls.Add(_targetPathBox);
            FluentButton browseFile = PanelUi.Button(I18n.T("Browse file…"), 140, ButtonKind.Standard, BrowseFile);
            FluentButton browseFolder = PanelUi.Button(I18n.T("Browse folder…"), 160, ButtonKind.Standard, BrowseFolder);
            FluentButton previewBtn = PanelUi.Button(I18n.T("Preview (read-only)"), 190, ButtonKind.Primary, PreviewTarget);
            Hover(previewBtn,
                "Counts files/bytes and checks protected paths. Read-only; erases nothing.",
                "Đếm file/dung lượng và kiểm tra đường dẫn bảo vệ. Chỉ đọc; không xóa gì.");
            pathBar.Controls.Add(browseFile);
            pathBar.Controls.Add(browseFolder);
            pathBar.Controls.Add(previewBtn);
            root.Controls.Add(pathBar, 0, 1);

            FlowLayoutPanel optBar = PanelUi.Toolbar();
            optBar.Controls.Add(PanelUi.Label(I18n.T("Passes:"), 9.5f, Typography.Weight.Regular, true));
            _passesCombo = PanelUi.Combo(new[] { I18n.T("1 pass (NIST Clear)"), I18n.T("3 passes (slower, more wear)") }, 0, 280);
            optBar.Controls.Add(_passesCombo);
            optBar.Controls.Add(PanelUi.Label(I18n.T("Pattern:"), 9.5f, Typography.Weight.Regular, true));
            _patternCombo = PanelUi.Combo(new[] { I18n.T("Fixed zeros"), I18n.T("Random") }, 0, 160);
            optBar.Controls.Add(_patternCombo);
            optBar.Controls.Add(PanelUi.Label(I18n.T("Verification:"), 9.5f, Typography.Weight.Regular, true));
            _verifyCombo = PanelUi.Combo(new[]
            {
                I18n.T("Sampled read-back (faster)"),
                I18n.T("Full read-back (every byte)")
            }, 0, 280);
            Hover(_verifyCombo,
                "Sampled checks representative blocks incl. start/middle/end. Full reads back and compares every byte - slower on large files, strongest Clear verification.",
                "Lấy mẫu kiểm tra các khối đại diện gồm đầu/giữa/cuối. Toàn bộ đọc lại và so từng byte - chậm hơn với file lớn, kiểm chứng Clear mạnh nhất.");
            optBar.Controls.Add(_verifyCombo);
            root.Controls.Add(optBar, 0, 2);

            _previewBox = PanelUi.LogBox(I18n.T("Preview will show exact file count and total size before anything can be erased."));
            root.Controls.Add(_previewBox, 0, 3);

            FlowLayoutPanel confirmBar = PanelUi.Toolbar();
            _ackCheck = PanelUi.Check(
                I18n.T("I backed up what I need, this is not under legal hold, and recovery will be impossible."), false);
            _ackCheck.CheckedChanged += (s, e) => UpdateEraseEnabled();
            confirmBar.Controls.Add(_ackCheck);
            _typedHint = PanelUi.Label(I18n.T("Type confirmation after Preview."), 9.5f, Typography.Weight.Regular, true);
            confirmBar.Controls.Add(_typedHint);
            _typedBox = PathBox(180);
            _typedBox.TextChanged += (s, e) => UpdateEraseEnabled();
            confirmBar.Controls.Add(_typedBox);
            root.Controls.Add(confirmBar, 0, 4);

            _progress = new ProgressBar { Dock = DockStyle.Fill, Minimum = 0, Maximum = 100, Value = 0 };
            root.Controls.Add(_progress, 0, 5);

            FlowLayoutPanel actionBar = PanelUi.Toolbar();
            _eraseBtn = PanelUi.Button(I18n.T("Erase previewed files…"), 240, ButtonKind.Primary, ErasePreviewed);
            _eraseBtn.Enabled = false;
            Hover(_eraseBtn,
                "Overwrites then deletes ONLY the previewed files, after two more confirmations. Irreversible.",
                "Ghi đè rồi xóa CHỈ các file đã preview, sau hai lần xác nhận nữa. Không thể hoàn tác.");
            _cancelBtn = PanelUi.Button(I18n.T("Cancel"), 120, ButtonKind.Standard, CancelCurrent);
            _cancelBtn.Enabled = false;
            actionBar.Controls.Add(_eraseBtn);
            actionBar.Controls.Add(_cancelBtn);
            root.Controls.Add(actionBar, 0, 6);

            _eraseLog = PanelUi.LogBox(I18n.T("Erase log and certificate paths will appear here."));
            root.Controls.Add(_eraseLog, 0, 7);
            page.Controls.Add(root);
            return page;
        }

        void BrowseFile()
        {
            using (OpenFileDialog dialog = new OpenFileDialog { Title = "Select ONE file to Clear-erase" })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    _targetPathBox.Text = dialog.FileName;
                    _preview = null;
                    UpdateEraseEnabled();
                }
            }
        }

        void BrowseFolder()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog
            {
                Description = "Select a folder to Clear-erase (all files inside). Protected folders are refused."
            })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    _targetPathBox.Text = dialog.SelectedPath;
                    _preview = null;
                    UpdateEraseEnabled();
                }
            }
        }

        string ExpectedTyped()
        {
            return _preview == null ? string.Empty
                : "ERASE " + _preview.Files.Count.ToString(CultureInfo.InvariantCulture);
        }

        void UpdateEraseEnabled()
        {
            bool ok = !_busy && _preview != null && _preview.IsComplete && _ackCheck.Checked &&
                      string.Equals((_typedBox.Text ?? string.Empty).Trim(), ExpectedTyped(),
                          StringComparison.Ordinal);
            _eraseBtn.Enabled = ok;
            _typedHint.Text = _preview == null
                ? "Type confirmation after Preview."
                : "Type exactly: " + ExpectedTyped();
        }

        void PreviewTarget()
        {
            if (_busy) return;
            string target = (_targetPathBox.Text ?? string.Empty).Trim();
            SetBusy(true);
            SetStatus("Previewing (read-only)…");
            Task.Run(() =>
            {
                SecureErasePreview preview;
                string error;
                bool ok = SecureEraseHelper.TryPreview(target, out preview, out error);
                PanelUi.Ui(this, () =>
                {
                    SetBusy(false);
                    if (IsDisposed) return;
                    if (!ok)
                    {
                        _preview = null;
                        _previewBox.Text = "REFUSED / NOT READY: " + error;
                        SetStatus("Preview refused. Nothing was erased.");
                    }
                    else
                    {
                        _preview = preview;
                        _previewBox.Text =
                            "Target: " + preview.TargetPath + "\r\n" +
                            "Files: " + preview.Files.Count.ToString("N0", CultureInfo.InvariantCulture) +
                            "  Total: " + SecureEraseHelper.FormatBytes(preview.TotalBytes) +
                            " (" + preview.TotalBytes.ToString("N0", CultureInfo.InvariantCulture) + " bytes)" +
                            (preview.AlternateStreams > 0
                                ? "  Alternate streams: " + preview.AlternateStreams.ToString("N0", CultureInfo.InvariantCulture)
                                : string.Empty) + "\r\n" +
                            "Complete preview: " + (preview.IsComplete ? "yes" : "NO - erase blocked") + "\r\n" +
                            (preview.Notes.Count > 0
                                ? string.Join("\r\n", preview.Notes.ToArray()) + "\r\n" : string.Empty) +
                            (preview.Warnings.Count > 0
                                ? "WARNINGS:\r\n" + string.Join("\r\n", preview.Warnings.ToArray())
                                : string.Empty);
                        SetStatus("Preview ready: " + preview.Files.Count + " file(s), " +
                                  SecureEraseHelper.FormatBytes(preview.TotalBytes) + ".");
                    }
                    _typedBox.Text = string.Empty;
                    UpdateEraseEnabled();
                });
            });
        }

        void ErasePreviewed()
        {
            if (_busy || _preview == null) return;
            string summary = _preview.Files.Count + " file(s), " +
                             SecureEraseHelper.FormatBytes(_preview.TotalBytes) +
                             " in " + _preview.TargetPath;
            if (FluentMessageBox.Show(
                    "Clear-erase " + summary + "?\r\n\r\nFiles (and alternate data streams) will be overwritten, verified, " +
                    "renamed and deleted. Recovery will be impossible. Locked files will be reported, not forced.",
                    "Secure Erase - confirm 1 of 2", MessageBoxButtons.YesNo, MessageBoxIcon.Warning)
                != DialogResult.Yes)
                return;
            if (FluentMessageBox.Show(
                    "Final confirmation: erase " + summary + " now?\r\n\r\n" +
                    "A sanitization record/certificate will be saved in %APPDATA%.",
                    "Secure Erase - confirm 2 of 2", MessageBoxButtons.YesNo, MessageBoxIcon.Warning)
                != DialogResult.Yes)
                return;
            int passes = _passesCombo.SelectedIndex == 1 ? 3 : 1;
            bool random = _patternCombo.SelectedIndex == 1;
            bool fullVerification = _verifyCombo.SelectedIndex == 1;
            SecureErasePreview preview = _preview;
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            _lastPercent = -1;
            SetBusy(true);
            _progress.Value = 0;
            Task.Run(() =>
            {
                SecureEraseResult result = SecureEraseHelper.EraseFiles(preview, passes, random,
                    fullVerification,
                    (percent, message) => ReportProgress(_progress, percent, message), token);
                PanelUi.Ui(this, () =>
                {
                    SetBusy(false);
                    if (IsDisposed) return;
                    _preview = null;
                    _typedBox.Text = string.Empty;
                    _ackCheck.Checked = false;
                    ShowResult(_eraseLog, result);
                    SetStatus("File Clear finished: " + result.Status + ".");
                    UpdateEraseEnabled();
                    RefreshRecords();
                });
            });
        }

        // ------------------------------------------------------------------
        // Tab 3: Free-space wipe (implemented, bounded)
        // ------------------------------------------------------------------
        TabPage BuildFreeSpaceTab()
        {
            TabPage page = new TabPage(I18n.T("3 · Free-Space Wipe"));
            TableLayoutPanel root = PanelUi.Rows(84, 46, 92, 84, 26, 46, 0);
            root.Controls.Add(Explain(L(
                "IMPLEMENTED with bounds: fills a new private subfolder on a NON-system drive with pattern files " +
                "until a reserve (at least 1 GiB or 5%) remains, then deletes the filler files - cleanup runs " +
                "even on cancel/failure. The running Windows system drive is refused. On SSD/NVMe this adds wear " +
                "and cannot reach over-provisioned cells; Purge is preferred.",
                "ĐÃ TRIỂN KHAI có giới hạn: lấp thư mục con riêng mới trên ổ KHÔNG phải ổ hệ thống bằng file mẫu cho đến " +
                "khi còn dự trữ (ít nhất 1 GiB hoặc 5%), rồi xóa file lấp - dọn dẹp chạy cả khi hủy/lỗi. Ổ hệ thống " +
                "Windows đang chạy bị từ chối. Trên SSD/NVMe việc này gây mòn và không tới được ô over-provisioned; " +
                "nên ưu tiên Purge.")), 0, 0);

            FlowLayoutPanel pathBar = PanelUi.Toolbar();
            _freeFolderBox = PathBox(520);
            pathBar.Controls.Add(_freeFolderBox);
            FluentButton browse = PanelUi.Button(I18n.T("Browse folder…"), 160, ButtonKind.Standard, BrowseFreeFolder);
            FluentButton previewBtn = PanelUi.Button(I18n.T("Preview (read-only)"), 190, ButtonKind.Primary, PreviewFreeSpace);
            pathBar.Controls.Add(browse);
            pathBar.Controls.Add(previewBtn);
            pathBar.Controls.Add(PanelUi.Label(I18n.T("Pattern:"), 9.5f, Typography.Weight.Regular, true));
            _freePatternCombo = PanelUi.Combo(new[] { I18n.T("Fixed zeros"), I18n.T("Random") }, 0, 160);
            pathBar.Controls.Add(_freePatternCombo);
            root.Controls.Add(pathBar, 0, 1);

            _freePreviewBox = PanelUi.LogBox(
                I18n.T("Pick a folder on a non-system drive, then Preview. Preview shows available space, reserve kept free, and bytes to write."));
            root.Controls.Add(_freePreviewBox, 0, 2);

            FlowLayoutPanel confirmBar = PanelUi.Toolbar();
            _freeAckCheck = PanelUi.Check(
                I18n.T("I understand this fills free space, adds SSD wear, and is Clear-level only."), false);
            _freeAckCheck.CheckedChanged += (s, e) => UpdateWipeEnabled();
            confirmBar.Controls.Add(_freeAckCheck);
            _freeTypedHint = PanelUi.Label(I18n.T("Type confirmation after Preview."), 9.5f, Typography.Weight.Regular, true);
            confirmBar.Controls.Add(_freeTypedHint);
            _freeTypedBox = PathBox(180);
            _freeTypedBox.TextChanged += (s, e) => UpdateWipeEnabled();
            confirmBar.Controls.Add(_freeTypedBox);
            root.Controls.Add(confirmBar, 0, 3);

            _freeProgress = new ProgressBar { Dock = DockStyle.Fill, Minimum = 0, Maximum = 100, Value = 0 };
            root.Controls.Add(_freeProgress, 0, 4);

            FlowLayoutPanel actionBar = PanelUi.Toolbar();
            _wipeBtn = PanelUi.Button(I18n.T("Wipe free space…"), 220, ButtonKind.Primary, WipeFreeSpace);
            _wipeBtn.Enabled = false;
            Hover(_wipeBtn,
                "Writes pattern filler files up to the previewed target, then deletes them. Two confirmations follow.",
                "Ghi file lấp theo mẫu tới mức đã preview rồi xóa chúng. Sẽ có hai lần xác nhận.");
            _freeCancelBtn = PanelUi.Button(I18n.T("Cancel"), 120, ButtonKind.Standard, CancelCurrent);
            _freeCancelBtn.Enabled = false;
            actionBar.Controls.Add(_wipeBtn);
            actionBar.Controls.Add(_freeCancelBtn);
            root.Controls.Add(actionBar, 0, 5);

            _freeLog = PanelUi.LogBox(I18n.T("Free-space wipe log and certificate paths will appear here."));
            root.Controls.Add(_freeLog, 0, 6);
            page.Controls.Add(root);
            return page;
        }

        void BrowseFreeFolder()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog
            {
                Description = "Select a folder on a NON-system drive for the bounded free-space wipe."
            })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    _freeFolderBox.Text = dialog.SelectedPath;
                    _freePreview = null;
                    UpdateWipeEnabled();
                }
            }
        }

        string ExpectedFreeTyped()
        {
            return _freePreview == null ? string.Empty
                : "WIPE " + _freePreview.DriveRoot.TrimEnd('\\');
        }

        void UpdateWipeEnabled()
        {
            bool ok = !_busy && _freePreview != null && _freeAckCheck.Checked &&
                      string.Equals((_freeTypedBox.Text ?? string.Empty).Trim(), ExpectedFreeTyped(),
                          StringComparison.Ordinal);
            _wipeBtn.Enabled = ok;
            _freeTypedHint.Text = _freePreview == null
                ? "Type confirmation after Preview."
                : "Type exactly: " + ExpectedFreeTyped();
        }

        void PreviewFreeSpace()
        {
            string folder = (_freeFolderBox.Text ?? string.Empty).Trim();
            FreeSpacePreview preview;
            string error;
            if (!SecureEraseHelper.TryPreviewFreeSpace(folder, out preview, out error))
            {
                _freePreview = null;
                _freePreviewBox.Text = "REFUSED / NOT READY: " + error;
                SetStatus("Free-space preview refused. Nothing was written.");
            }
            else
            {
                _freePreview = preview;
                _freePreviewBox.Text =
                    "Drive: " + preview.DriveRoot + " '" + preview.DriveLabel + "' " + preview.DriveFormat + "\r\n" +
                    "Folder: " + preview.FolderPath + "\r\n" +
                    "Available: " + SecureEraseHelper.FormatBytes(preview.AvailableBytes) +
                    "  Reserve kept free: " + SecureEraseHelper.FormatBytes(preview.ReserveBytes) +
                    "  To write: " + SecureEraseHelper.FormatBytes(preview.TargetBytes) + "\r\n" +
                    "Filler files are created in a new AIO_FreeSpaceWipe_* subfolder and deleted afterwards.";
                SetStatus("Free-space preview ready for " + preview.DriveRoot + ".");
            }
            _freeTypedBox.Text = string.Empty;
            UpdateWipeEnabled();
        }

        void WipeFreeSpace()
        {
            if (_busy || _freePreview == null) return;
            string summary = SecureEraseHelper.FormatBytes(_freePreview.TargetBytes) +
                             " of free space on " + _freePreview.DriveRoot +
                             " (reserve " + SecureEraseHelper.FormatBytes(_freePreview.ReserveBytes) + " kept free)";
            if (FluentMessageBox.Show(
                    "Wipe " + summary + "?\r\n\r\nOther apps may slow down or fail to save while space is filled. " +
                    "Filler files are deleted afterwards, including on cancel.",
                    "Free-Space Wipe - confirm 1 of 2", MessageBoxButtons.YesNo, MessageBoxIcon.Warning)
                != DialogResult.Yes)
                return;
            if (FluentMessageBox.Show(
                    "Final confirmation: start the free-space wipe on " + _freePreview.DriveRoot + " now?",
                    "Free-Space Wipe - confirm 2 of 2", MessageBoxButtons.YesNo, MessageBoxIcon.Warning)
                != DialogResult.Yes)
                return;
            bool random = _freePatternCombo.SelectedIndex == 1;
            FreeSpacePreview preview = _freePreview;
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            _lastPercent = -1;
            SetBusy(true);
            _freeProgress.Value = 0;
            Task.Run(() =>
            {
                SecureEraseResult result = SecureEraseHelper.WipeFreeSpace(preview, random,
                    (percent, message) => ReportProgress(_freeProgress, percent, message), token);
                PanelUi.Ui(this, () =>
                {
                    SetBusy(false);
                    if (IsDisposed) return;
                    _freePreview = null;
                    _freeTypedBox.Text = string.Empty;
                    _freeAckCheck.Checked = false;
                    ShowResult(_freeLog, result);
                    SetStatus("Free-space wipe finished: " + result.Status + ".");
                    UpdateWipeEnabled();
                    RefreshRecords();
                });
            });
        }

        // ------------------------------------------------------------------
        // Tab 4: Purge/Destroy guidance only + attested record
        // ------------------------------------------------------------------
        TabPage BuildGuidanceTab()
        {
            TabPage page = new TabPage(I18n.T("4 · Purge/Destroy Guidance"));
            TableLayoutPanel root = PanelUi.Rows(0, 210);
            TextBox guidance = PanelUi.LogBox(GuidanceText());
            guidance.Font = Typography.Get(10f, Typography.Weight.Regular);
            root.Controls.Add(guidance, 0, 0);

            TableLayoutPanel attest = PanelUi.Rows(44, 42, 42, 42, 38);
            attest.Controls.Add(Explain(
                "Operator-attested record (for Purge/Destroy done OUTSIDE this app): saved as a certificate " +
                "clearly marked NOT executed/verified by this app."), 0, 0);
            FlowLayoutPanel row1 = PanelUi.Toolbar();
            row1.Controls.Add(PanelUi.Label(I18n.T("Class:"), 9.5f, Typography.Weight.Regular, true));
            _attestClassCombo = PanelUi.Combo(new[] { I18n.T("Purge"), I18n.T("Destroy") }, 0, 130);
            row1.Controls.Add(_attestClassCombo);
            row1.Controls.Add(PanelUi.Label(I18n.T("Media (model/size):"), 9.5f, Typography.Weight.Regular, true));
            _attestMediaBox = PathBox(300);
            row1.Controls.Add(_attestMediaBox);
            row1.Controls.Add(PanelUi.Label(I18n.T("Serial:"), 9.5f, Typography.Weight.Regular, true));
            _attestSerialBox = PathBox(220);
            row1.Controls.Add(_attestSerialBox);
            attest.Controls.Add(row1, 0, 1);
            FlowLayoutPanel row2 = PanelUi.Toolbar();
            row2.Controls.Add(PanelUi.Label(I18n.T("Method/tool:"), 9.5f, Typography.Weight.Regular, true));
            _attestMethodBox = PathBox(520);
            row2.Controls.Add(_attestMethodBox);
            attest.Controls.Add(row2, 0, 2);
            FlowLayoutPanel row3 = PanelUi.Toolbar();
            row3.Controls.Add(PanelUi.Label(I18n.T("Verification:"), 9.5f, Typography.Weight.Regular, true));
            _attestVerifyBox = PathBox(520);
            row3.Controls.Add(_attestVerifyBox);
            attest.Controls.Add(row3, 0, 3);
            FlowLayoutPanel row4 = PanelUi.Toolbar();
            FluentButton createBtn = PanelUi.Button(I18n.T("Create attested record…"), 260, ButtonKind.Primary, CreateAttested);
            Hover(createBtn,
                "Saves a certificate stating YOU performed this outside the app. It does not erase anything.",
                "Lưu chứng nhận ghi rõ BẠN đã thực hiện ngoài ứng dụng. Không xóa gì cả.");
            row4.Controls.Add(createBtn);
            attest.Controls.Add(row4, 0, 4);
            root.Controls.Add(attest, 0, 1);
            page.Controls.Add(root);
            return page;
        }

        static string GuidanceText()
        {
            return
"GUIDANCE ONLY - THIS APP DOES NOT EXECUTE PURGE OR DESTROY\r\n" +
"==========================================================\r\n\r\n" +
"Why: issuing ATA/NVMe sanitize commands or erasing a disk/partition from a\r\n" +
"running Windows helpdesk app is high-risk (wrong target = irreversible loss,\r\n" +
"system disk cannot sanitize itself while Windows runs). Use the verified\r\n" +
"paths below, then document with an attested record (form below).\r\n\r\n" +
"PURGE - SSD / NVMe / HDD to be reused or transferred\r\n" +
"1. Back up, verify backup, check legal hold. Record model + serial + size\r\n" +
"   from the label/Hardware tab and photograph it for the ticket.\r\n" +
"2. Preferred: manufacturer tool (Samsung Magician, WD Dashboard, Crucial\r\n" +
"   Storage Executive, Micron/Seagate/Kioxia tools) Secure Erase / Sanitize,\r\n" +
"   or BIOS/UEFI setup 'Secure Erase' / 'NVMe Sanitize' if offered. Boot from\r\n" +
"   the vendor/USB environment when sanitizing the system disk - never from\r\n" +
"   the disk being erased. Follow the vendor steps exactly; a frozen/locked\r\n" +
"   drive may need the vendor's documented power-cycle procedure.\r\n" +
"3. BitLocker crypto-erase (only if the volume was BitLocker-encrypted BEFORE\r\n" +
"   sensitive data was written): confirm encryption + protectors in Manage\r\n" +
"   BitLocker, save the recovery key to your vault, then remove protectors /\r\n" +
"   format per your policy so keys are destroyed. If it was encrypted later,\r\n" +
"   plaintext may remain in free space - prefer manufacturer Purge.\r\n" +
"4. Verify: vendor tool success message + drive re-detected empty/unallocated,\r\n" +
"   sampled read shows zeros/no partitions. Document serial, tool+version,\r\n" +
"   method, verification, operator, date (attested record below).\r\n\r\n" +
"DESTROY - dead drives, sensitive media leaving control, no reuse\r\n" +
"Use a certified destruction vendor or a shredder/disintegrator rated for the\r\n" +
"media type and particle size your policy requires (flash chips must be\r\n" +
"destroyed, not just the case). Keep chain-of-custody + destruction\r\n" +
"certificate with serials. Do not burn/bend/drill drives as a substitute.\r\n\r\n" +
"REFUSAL EXPLAINED: partition/disk erase buttons are deliberately absent.\r\n" +
"File Clear (tab 2) and bounded free-space wipe (tab 3) are the only erase\r\n" +
"actions this app executes, and both refuse system/protected targets.\r\n\r\n" +
"HƯỚNG DẪN - ỨNG DỤNG KHÔNG THỰC THI PURGE/DESTROY\r\n" +
"==================================================\r\n" +
"Purge SSD/NVMe/HDD tái sử dụng/chuyển giao: sao lưu + kiểm tra, ghi model/\r\n" +
"serial/size, dùng công cụ hãng hoặc BIOS/UEFI Secure Erase/NVMe Sanitize,\r\n" +
"khởi động từ môi trường ngoài khi xóa ổ hệ thống. Crypto-erase BitLocker chỉ\r\n" +
"tin cậy khi volume đã mã hóa TRƯỚC khi ghi dữ liệu nhạy cảm. Kiểm chứng bằng\r\n" +
"thông báo hãng + ổ trống, rồi lập biên bản attested bên dưới.\r\n" +
"Destroy: dùng nhà cung cấp hủy chứng nhận/máy hủy đúng loại media (phải hủy\r\n" +
"chip flash, không chỉ vỏ), giữ chuỗi bàn giao + chứng nhận hủy kèm serial.\r\n" +
"Không có nút xóa phân vùng/ổ đĩa trong ứng dụng - đó là chủ ý an toàn.";
        }

        void CreateAttested()
        {
            if (_busy) return;
            string media = (_attestMediaBox.Text ?? string.Empty).Trim();
            string serial = (_attestSerialBox.Text ?? string.Empty).Trim();
            string method = (_attestMethodBox.Text ?? string.Empty).Trim();
            string verify = (_attestVerifyBox.Text ?? string.Empty).Trim();
            if (media.Length == 0 || method.Length == 0)
            {
                FluentMessageBox.Show(I18n.T("Enter at least the media (model/size) and the method/tool used."),
                    "Attested record", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string cls = _attestClassCombo.SelectedItem.ToString();
            if (FluentMessageBox.Show(
                    "Create an operator-attested " + cls + " record for '" + media + "'?\r\n\r\n" +
                    "It will state this was NOT executed or verified by this app.",
                    "Attested record", MessageBoxButtons.YesNo, MessageBoxIcon.Question)
                != DialogResult.Yes)
                return;
            SecureEraseResult result = SecureEraseHelper.CreateAttestedRecord(
                cls, media, serial, method, verify, "Attested in Secure Erase tab 4.");
            SetStatus("Attested " + cls + " record saved: " + result.RecordTextPath);
            RefreshRecords();
            _tabs.SelectedIndex = 4;
        }

        // ------------------------------------------------------------------
        // Tab 5: Records (self-issued sanitization records, not independent certificates)
        // ------------------------------------------------------------------
        TabPage BuildCertificatesTab()
        {
            TabPage page = new TabPage(I18n.T("5 · Records"));
            TableLayoutPanel root = PanelUi.Rows(64, 46, 0, 0);
            root.Controls.Add(Explain(L(
                "Every executed Clear/free-space wipe and every attested Purge/Destroy saves a sanitization " +
                "record (JSON + TXT + HTML) in %APPDATA%\\AIO_Tools_ITHelpdesk\\secure-erase, plus an audit " +
                "entry in Restore & Undo history. Records are hash-chained: each record hash covers the previous " +
                "record hash, so editing/deleting an earlier record is detectable with Verify record chain. " +
                "Export copies for the ticket.",
                "Mỗi lần Clear/wipe dung lượng trống đã thực thi và mỗi biên bản Purge/Destroy attested đều lưu hồ sơ " +
                "sanitization (JSON + TXT + HTML) trong %APPDATA%\\AIO_Tools_ITHelpdesk\\secure-erase, cộng một " +
                "dòng audit trong lịch sử Restore & Undo. Hồ sơ được nối chuỗi hash: hash mỗi hồ sơ bao gồm hash hồ " +
                "sơ trước, nên sửa/xóa hồ sơ cũ sẽ bị phát hiện bằng Xác minh chuỗi hồ sơ. Xuất bản sao cho ticket.")), 0, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton refreshBtn = PanelUi.Button(I18n.T("Refresh"), 130, ButtonKind.Primary, RefreshRecords);
            FluentButton openBtn = PanelUi.Button(I18n.T("Open folder"), 150, ButtonKind.Standard, OpenRecordFolder);
            FluentButton exportHtml = PanelUi.Button(I18n.T("Export HTML…"), 160, ButtonKind.Standard,
                () => ExportSelected(".html"));
            FluentButton exportTxt = PanelUi.Button(I18n.T("Export TXT…"), 150, ButtonKind.Standard,
                () => ExportSelected(".txt"));
            FluentButton exportJson = PanelUi.Button(I18n.T("Export JSON…"), 160, ButtonKind.Standard,
                () => ExportSelected(".json"));
            bar.Controls.Add(refreshBtn);
            bar.Controls.Add(openBtn);
            bar.Controls.Add(exportHtml);
            bar.Controls.Add(exportTxt);
            bar.Controls.Add(exportJson);
            FluentButton verifyChainBtn = PanelUi.Button(I18n.T("Verify record chain"), 200,
                ButtonKind.Standard, VerifyRecordChain);
            Hover(verifyChainBtn,
                "Recomputes every record hash and checks the chain links. Read-only; modifies nothing.",
                "Tính lại hash mọi hồ sơ và kiểm tra liên kết chuỗi. Chỉ đọc; không sửa gì.");
            bar.Controls.Add(verifyChainBtn);
            root.Controls.Add(bar, 0, 1);
            _recordList = PanelUi.ListView(new[] { I18n.T("Record file"), I18n.T("Full path") }, new[] { 420, 760 });
            _recordList.SelectedIndexChanged += (s, e) => ShowSelectedRecord();
            root.Controls.Add(_recordList, 0, 2);
            _recordPreview = PanelUi.LogBox(I18n.T("Select a record to preview it. Refresh after an erase/wipe/attested record."));
            root.Controls.Add(_recordPreview, 0, 3);
            page.Controls.Add(root);
            return page;
        }

        void VerifyRecordChain()
        {
            if (_busy) return;
            SetBusy(true);
            SetStatus("Verifying record chain (read-only)…");
            Task.Run(() =>
            {
                string report = SecureEraseHelper.VerifyRecordChain();
                PanelUi.Ui(this, () =>
                {
                    SetBusy(false);
                    if (IsDisposed) return;
                    _recordPreview.Text = report;
                    SetStatus("Record chain verification finished.");
                });
            });
        }

        void RefreshRecords()
        {
            if (_recordList == null) return;
            List<string> files = SecureEraseHelper.ListRecordTextFiles();
            _recordList.BeginUpdate();
            try
            {
                _recordList.Items.Clear();
                foreach (string file in files)
                {
                    ListViewItem item = new ListViewItem(Path.GetFileName(file));
                    item.SubItems.Add(file);
                    item.Tag = file;
                    _recordList.Items.Add(item);
                }
            }
            finally { _recordList.EndUpdate(); }
        }

        string SelectedRecordPath()
        {
            if (_recordList.SelectedItems.Count == 0) return null;
            return _recordList.SelectedItems[0].Tag as string;
        }

        void ShowSelectedRecord()
        {
            string path = SelectedRecordPath();
            if (path == null) return;
            try { _recordPreview.Text = File.ReadAllText(path); }
            catch (Exception ex) { _recordPreview.Text = "Could not read record: " + ex.Message; }
        }

        void OpenRecordFolder()
        {
            try
            {
                Directory.CreateDirectory(SecureEraseHelper.RecordFolder);
                Process.Start(new ProcessStartInfo
                {
                    FileName = SecureEraseHelper.RecordFolder,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                SetStatus("Could not open record folder: " + ex.Message);
            }
        }

        void ExportSelected(string extension)
        {
            string txtPath = SelectedRecordPath();
            if (txtPath == null)
            {
                FluentMessageBox.Show(I18n.T("Select a record first."), "Records",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string source = Path.ChangeExtension(txtPath, extension);
            if (!File.Exists(source))
            {
                FluentMessageBox.Show("That format is missing for the selected record: " + source,
                    "Records", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Title = "Export sanitization record",
                FileName = Path.GetFileName(source),
                Filter = "Record (*" + extension + ")|*" + extension + "|All files (*.*)|*.*"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.Copy(source, dialog.FileName, true);
                    SetStatus("Exported record: " + dialog.FileName);
                }
                catch (Exception ex)
                {
                    SetStatus("Export failed: " + ex.GetType().Name + ": " + ex.Message);
                }
            }
        }

        // ------------------------------------------------------------------
        // Shared busy/progress/result handling
        // ------------------------------------------------------------------
        void SetBusy(bool busy)
        {
            _busy = busy;
            _cancelBtn.Enabled = busy;
            _freeCancelBtn.Enabled = busy;
            if (busy)
            {
                _eraseBtn.Enabled = false;
                _wipeBtn.Enabled = false;
            }
            else
            {
                UpdateEraseEnabled();
                UpdateWipeEnabled();
            }
        }

        void CancelCurrent()
        {
            if (_cts != null) _cts.Cancel();
            SetStatus("Cancelling… current file/filler cleanup will finish safely.");
        }

        void ReportProgress(ProgressBar bar, int percent, string message)
        {
            int tick = Environment.TickCount;
            if (percent == _lastPercent && tick - _lastProgressTick < 250 && percent < 100) return;
            _lastPercent = percent;
            _lastProgressTick = tick;
            PanelUi.Ui(this, () =>
            {
                if (IsDisposed) return;
                bar.Value = Math.Max(0, Math.Min(100, percent));
                SetStatus(message + " (" + percent.ToString(CultureInfo.InvariantCulture) + "%)");
            });
        }

        void ShowResult(TextBox log, SecureEraseResult result)
        {
            List<string> lines = new List<string>();
            lines.Add("Result: " + result.Status);
            lines.Add("Verification: " + result.VerificationText);
            lines.Add("Bytes overwritten/written: " +
                      result.BytesOverwritten.ToString("N0", CultureInfo.InvariantCulture));
            foreach (string message in result.Messages) lines.Add("- " + message);
            if (result.RecordTextPath.Length > 0)
            {
                lines.Add("Record TXT: " + result.RecordTextPath);
                lines.Add("Record HTML: " + result.RecordHtmlPath);
                lines.Add("Record JSON: " + result.RecordJsonPath);
                if (result.Record != null)
                    lines.Add("Record SHA-256: " + result.Record.RecordSha256);
            }
            log.Text = string.Join("\r\n", lines.ToArray());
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
            if (disposing)
            {
                _toolTip.Dispose();
                if (_cts != null) _cts.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
