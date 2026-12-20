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
    ///  4 Purge/Destroy (read-only disk enumeration + hard blocks; guided
    ///    BitLocker crypto-erase for eligible secondary drives behind
    ///    /unsafe + typed ENABLE PURGE + admin; this app never issues a
    ///    drive sanitize command and never erases a disk/partition;
    ///    operator-attested records document external work)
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
        ComboBox _legalHoldCombo;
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

        PanelUi.BufferedListView _diskList;
        FluentButton _refreshDisksBtn;
        Label _purgeGateLabel;
        TextBox _enablePurgeBox;
        FluentButton _enablePurgeBtn;
        TextBox _diskPreviewBox;
        CheckBox _encryptedBeforeCheck;
        CheckBox _bridgeAckCheck;
        TextBox _purgeSerialBox;
        TextBox _purgeWordBox;
        FluentButton _showStepsBtn;
        TextBox _purgeStepsBox;
        ComboBox _purgeOutcomeCombo;
        FluentButton _createPurgeRecordBtn;
        List<PurgeDiskInfo> _disks = new List<PurgeDiskInfo>();
        PurgeDiskInfo _selectedDisk;
        bool _purgeEnabledThisSession; // default OFF; never persisted
        string _stepsRevealedSerial = string.Empty;

        ComboBox _attestClassCombo;
        TextBox _attestMediaBox;
        TextBox _attestSerialBox;
        TextBox _attestMethodBox;
        TextBox _attestVerifyBox;
        TextBox _attestOperatorBox;
        TextBox _attestWitnessBox;
        TextBox _attestVendorBox;
        TextBox _attestCertBox;
        TextBox _attestChainBox;
        TextBox _attestDateBox;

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
                I18n.T("Clear is implemented for files/free space. Purge is guided only and Destroy is attested - never one-click.")), 0, 0);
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
                "GUIDED (tab 4) - enumeration + BitLocker guided record; no sanitize command is executed here");
            AddClassRow(list, "Destroy",
                "Laboratory-resistant AND media unusable afterwards: shred, disintegrate, incinerate.",
                "Chống phòng lab VÀ media không dùng được nữa: hủy cắt, nghiền, đốt.",
                "GUIDANCE + ATTESTED RECORD (tab 4) - never executed here");
            root.Controls.Add(list, 0, 1);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.Add(PanelUi.Label(I18n.T("Media:"), 9.5f, Typography.Weight.Regular, true));
            _mediaCombo = PanelUi.Combo(new[] { I18n.T("HDD"), I18n.T("SSD"), I18n.T("NVMe"), I18n.T("USB"), I18n.T("SD card"), I18n.T("Optical"), I18n.T("Tape") }, 0, 110);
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
            bar.Controls.Add(PanelUi.Label(I18n.T("Legal hold?"), 9.5f, Typography.Weight.Regular, true));
            _legalHoldCombo = PanelUi.Combo(new[] { I18n.T("No legal hold"), I18n.T("Yes - legal hold") }, 0, 170);
            bar.Controls.Add(_legalHoldCombo);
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
            bool reuse = _reuseCombo.SelectedIndex == 0;
            bool sensitive = _sensitiveCombo.SelectedIndex == 1;
            bool working = _workingCombo.SelectedIndex == 0;
            bool legalHold = _legalHoldCombo.SelectedIndex == 1;
            _recommendBox.Text = SecureEraseHelper.RecommendDecision(
                _mediaCombo.SelectedIndex, reuse, sensitive, working, legalHold);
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
        // Tab 4: Purge/Destroy - read-only enumeration, hard blocks, gated
        // guided BitLocker crypto-erase, guidance/checklist, attested form.
        // This app never issues a sanitize command and never erases a
        // disk/partition; guided steps are executed by the operator in
        // Windows tools and documented as attested (not app-executed).
        // ------------------------------------------------------------------
        TabPage BuildGuidanceTab()
        {
            TabPage page = new TabPage(I18n.T("4 · Purge/Destroy"));
            page.AutoScroll = true;
            TableLayoutPanel root = PanelUi.Rows(
                46, 180, 100, 46, 200, 46, 46, 220, 46, 250, 54, 42, 42, 42, 42, 42, 42);
            root.Dock = DockStyle.Top;
            root.AutoSize = true;
            root.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            page.Resize += (s, e) =>
            {
                int w = page.ClientSize.Width - SystemInformation.VerticalScrollBarWidth;
                if (w > Draw.SI(320) && root.Width != w) root.Width = w;
            };

            // (a) Read-only physical disk enumeration (always visible).
            FlowLayoutPanel diskBar = PanelUi.Toolbar();
            _refreshDisksBtn = PanelUi.Button(I18n.T("Refresh disks (read-only)"), 240,
                ButtonKind.Primary, RefreshDisks);
            Hover(_refreshDisksBtn,
                "Re-reads physical disks, volumes and BitLocker status. Read-only; erases nothing.",
                "Đọc lại ổ vật lý, volume và trạng thái BitLocker. Chỉ đọc; không xóa gì.");
            diskBar.Controls.Add(_refreshDisksBtn);
            diskBar.Controls.Add(PanelUi.Label(
                I18n.T("Physical disks (read-only). Blocked disks stay visible with the reason - there is no override."),
                9.5f, Typography.Weight.Regular, true));
            root.Controls.Add(diskBar, 0, 0);

            _diskList = PanelUi.ListView(
                new[] { I18n.T("Disk"), I18n.T("Model"), I18n.T("Serial"), I18n.T("Size"),
                        I18n.T("Bus"), I18n.T("Media"), I18n.T("Volumes"),
                        I18n.T("BitLocker"), I18n.T("Status") },
                new[] { 60, 240, 200, 110, 110, 90, 170, 170, 200 });
            _diskList.SelectedIndexChanged += (s, e) => OnDiskSelected();
            root.Controls.Add(_diskList, 0, 1);

            // (b) Gated guided-Purge section / locked explanation.
            _purgeGateLabel = Explain(string.Empty);
            root.Controls.Add(_purgeGateLabel, 0, 2);

            FlowLayoutPanel enableBar = PanelUi.Toolbar();
            enableBar.Controls.Add(PanelUi.Label(
                I18n.T("Type ENABLE PURGE to enable guided Purge for this session:"),
                9.5f, Typography.Weight.Regular, true));
            _enablePurgeBox = PathBox(200);
            _enablePurgeBox.TextChanged += (s, e) => UpdatePurgeGate();
            enableBar.Controls.Add(_enablePurgeBox);
            _enablePurgeBtn = PanelUi.Button(I18n.T("Enable guided Purge"), 220,
                ButtonKind.Standard, EnablePurge);
            Hover(_enablePurgeBtn,
                "Enables the guided BitLocker crypto-erase section for this session only. Nothing is erased by enabling.",
                "Bật phần crypto-erase BitLocker có hướng dẫn cho phiên này. Bật không xóa gì cả.");
            enableBar.Controls.Add(_enablePurgeBtn);
            root.Controls.Add(enableBar, 0, 3);

            _diskPreviewBox = PanelUi.LogBox(I18n.T(
                "Select a disk above to see its partitions, hard-block reasons and capability guidance."));
            root.Controls.Add(_diskPreviewBox, 0, 4);

            FlowLayoutPanel attestBar = PanelUi.Toolbar();
            _encryptedBeforeCheck = PanelUi.Check(I18n.T(
                "I attest this volume was BitLocker-encrypted BEFORE sensitive data was written to it"), false);
            _encryptedBeforeCheck.CheckedChanged += (s, e) => UpdatePurgeGate();
            attestBar.Controls.Add(_encryptedBeforeCheck);
            _bridgeAckCheck = PanelUi.Check(I18n.T(
                "I understand this USB enclosure may not pass sanitize commands"), false);
            _bridgeAckCheck.CheckedChanged += (s, e) => UpdatePurgeGate();
            attestBar.Controls.Add(_bridgeAckCheck);
            root.Controls.Add(attestBar, 0, 5);

            FlowLayoutPanel confirmBar = PanelUi.Toolbar();
            confirmBar.Controls.Add(PanelUi.Label(I18n.T("Type the full serial:"),
                9.5f, Typography.Weight.Regular, true));
            _purgeSerialBox = PathBox(240);
            _purgeSerialBox.TextChanged += (s, e) => UpdatePurgeGate();
            confirmBar.Controls.Add(_purgeSerialBox);
            confirmBar.Controls.Add(PanelUi.Label(I18n.T("Type PURGE:"),
                9.5f, Typography.Weight.Regular, true));
            _purgeWordBox = PathBox(120);
            _purgeWordBox.TextChanged += (s, e) => UpdatePurgeGate();
            confirmBar.Controls.Add(_purgeWordBox);
            _showStepsBtn = PanelUi.Button(I18n.T("Show guided steps…"), 220,
                ButtonKind.Primary, ShowGuidedSteps);
            Hover(_showStepsBtn,
                "Re-verifies the disk identity, then shows the exact operator steps. This app executes none of them.",
                "Xác minh lại danh tính ổ, rồi hiện các bước chính xác cho người thực hiện. Ứng dụng không thực thi bước nào.");
            confirmBar.Controls.Add(_showStepsBtn);
            root.Controls.Add(confirmBar, 0, 6);

            _purgeStepsBox = PanelUi.LogBox(I18n.T(
                "Guided steps appear here only after gating, attestation, typed serial and typed PURGE. " +
                "There is no cancel once you delete key protectors outside this app - closing this app does not stop external steps."));
            root.Controls.Add(_purgeStepsBox, 0, 7);

            FlowLayoutPanel outcomeBar = PanelUi.Toolbar();
            outcomeBar.Controls.Add(PanelUi.Label(I18n.T("Outcome:"),
                9.5f, Typography.Weight.Regular, true));
            _purgeOutcomeCombo = PanelUi.Combo(new[] {
                I18n.T("Completed and verified empty"),
                I18n.T("Failed - steps failed or data still readable"),
                I18n.T("Aborted before deleting key protectors") }, 0, 420);
            outcomeBar.Controls.Add(_purgeOutcomeCombo);
            _createPurgeRecordBtn = PanelUi.Button(I18n.T("Create Purge record…"), 240,
                ButtonKind.Primary, CreateGuidedPurgeRecord);
            Hover(_createPurgeRecordBtn,
                "Saves a hash-chained Purge record stating YOU executed the steps outside this app.",
                "Lưu biên bản Purge nối chuỗi hash ghi rõ BẠN đã thực hiện các bước ngoài ứng dụng.");
            outcomeBar.Controls.Add(_createPurgeRecordBtn);
            root.Controls.Add(outcomeBar, 0, 8);

            // (c) Guidance + Destroy checklist.
            TextBox guidance = PanelUi.LogBox(GuidanceText());
            guidance.Font = Typography.Get(10f, Typography.Weight.Regular);
            root.Controls.Add(guidance, 0, 9);

            // (d) Attested-record form (Phase C fields).
            root.Controls.Add(Explain(I18n.T(
                "Operator-attested record (for Purge/Destroy done OUTSIDE this app): saved as a certificate " +
                "clearly marked NOT executed/verified by this app. Serial is required for Destroy.")), 0, 10);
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
            root.Controls.Add(row1, 0, 11);
            FlowLayoutPanel row2 = PanelUi.Toolbar();
            row2.Controls.Add(PanelUi.Label(I18n.T("Method/tool:"), 9.5f, Typography.Weight.Regular, true));
            _attestMethodBox = PathBox(520);
            row2.Controls.Add(_attestMethodBox);
            root.Controls.Add(row2, 0, 12);
            FlowLayoutPanel row3 = PanelUi.Toolbar();
            row3.Controls.Add(PanelUi.Label(I18n.T("Verification:"), 9.5f, Typography.Weight.Regular, true));
            _attestVerifyBox = PathBox(520);
            row3.Controls.Add(_attestVerifyBox);
            root.Controls.Add(row3, 0, 13);
            FlowLayoutPanel row4 = PanelUi.Toolbar();
            row4.Controls.Add(PanelUi.Label(I18n.T("Operator:"), 9.5f, Typography.Weight.Regular, true));
            _attestOperatorBox = PathBox(200);
            _attestOperatorBox.Text = Environment.UserName;
            row4.Controls.Add(_attestOperatorBox);
            row4.Controls.Add(PanelUi.Label(I18n.T("Witness (optional):"), 9.5f, Typography.Weight.Regular, true));
            _attestWitnessBox = PathBox(200);
            row4.Controls.Add(_attestWitnessBox);
            row4.Controls.Add(PanelUi.Label(I18n.T("Date performed (yyyy-MM-dd):"), 9.5f, Typography.Weight.Regular, true));
            _attestDateBox = PathBox(140);
            row4.Controls.Add(_attestDateBox);
            root.Controls.Add(row4, 0, 14);
            FlowLayoutPanel row5 = PanelUi.Toolbar();
            row5.Controls.Add(PanelUi.Label(I18n.T("Vendor:"), 9.5f, Typography.Weight.Regular, true));
            _attestVendorBox = PathBox(220);
            row5.Controls.Add(_attestVendorBox);
            row5.Controls.Add(PanelUi.Label(I18n.T("Certificate no.:"), 9.5f, Typography.Weight.Regular, true));
            _attestCertBox = PathBox(180);
            row5.Controls.Add(_attestCertBox);
            row5.Controls.Add(PanelUi.Label(I18n.T("Chain of custody:"), 9.5f, Typography.Weight.Regular, true));
            _attestChainBox = PathBox(220);
            row5.Controls.Add(_attestChainBox);
            root.Controls.Add(row5, 0, 15);
            FlowLayoutPanel row6 = PanelUi.Toolbar();
            FluentButton createBtn = PanelUi.Button(I18n.T("Create attested record…"), 260, ButtonKind.Primary, CreateAttested);
            Hover(createBtn,
                "Saves a certificate stating YOU performed this outside the app. It does not erase anything.",
                "Lưu chứng nhận ghi rõ BẠN đã thực hiện ngoài ứng dụng. Không xóa gì cả.");
            row6.Controls.Add(createBtn);
            root.Controls.Add(row6, 0, 16);

            page.Controls.Add(root);
            UpdatePurgeGate();
            RefreshDisks();
            return page;
        }

        bool PurgeUnlocked
        {
            get {
                return _purgeEnabledThisSession &&
                    PurgeHelper.LaunchedWithUnsafeSwitch() &&
                    PurgeHelper.IsAdministrator();
            }
        }

        void UpdatePurgeGate()
        {
            if (_purgeGateLabel == null || _showStepsBtn == null ||
                _createPurgeRecordBtn == null) return;
            bool unsafeMode = PurgeHelper.LaunchedWithUnsafeSwitch();
            bool admin = PurgeHelper.IsAdministrator();
            if (!unsafeMode || !admin)
            {
                _purgeGateLabel.Text = I18n.T(
                    "Drive Purge is disabled. It can erase an entire secondary drive and is available only with /unsafe and the experimental Purge setting. The Windows system drive can never be purged from inside Windows - use the manufacturer/BIOS guidance below.") +
                    (!unsafeMode
                        ? " " + I18n.T("This session was not launched with /unsafe.")
                        : " " + I18n.T("This session is not running as administrator."));
            }
            else if (!_purgeEnabledThisSession)
            {
                _purgeGateLabel.Text = I18n.T(
                    "Guided Purge is locked for this session. Type ENABLE PURGE below to enable it (this session only, default OFF). " +
                    "Even when enabled, this app never issues ATA/NVMe sanitize commands: it guides an operator-executed BitLocker crypto-erase on eligible secondary drives and records it as attested. " +
                    "The Windows system drive can never be purged from inside Windows.");
            }
            else
            {
                _purgeGateLabel.Text = I18n.T(
                    "Guided Purge is ENABLED for this session. Select an eligible (not blocked) BitLocker-protected secondary disk, attest the encryption precondition, " +
                    "type its full serial and PURGE, then follow the guided steps in Windows tools. Hard-blocked disks have no override.");
            }
            bool canEnable = unsafeMode && admin && !_purgeEnabledThisSession;
            _enablePurgeBox.Enabled = canEnable;
            _enablePurgeBtn.Enabled = canEnable &&
                string.Equals((_enablePurgeBox.Text ?? string.Empty).Trim(), "ENABLE PURGE",
                    StringComparison.Ordinal);
            bool unlocked = PurgeUnlocked;
            bool eligible = unlocked && _selectedDisk != null && _selectedDisk.GuidedEligible;
            _encryptedBeforeCheck.Enabled = eligible;
            _bridgeAckCheck.Enabled = eligible && _selectedDisk.IsUsbEnclosure;
            if (_selectedDisk == null || !_selectedDisk.IsUsbEnclosure)
                _bridgeAckCheck.Checked = false;
            _purgeSerialBox.Enabled = eligible;
            _purgeWordBox.Enabled = eligible;
            _showStepsBtn.Enabled = PurgeConfirmReady();
            _purgeOutcomeCombo.Enabled = unlocked && _stepsRevealedSerial.Length > 0;
            _createPurgeRecordBtn.Enabled = unlocked && _stepsRevealedSerial.Length > 0 &&
                _selectedDisk != null &&
                string.Equals(_stepsRevealedSerial, _selectedDisk.Serial,
                    StringComparison.OrdinalIgnoreCase);
        }

        bool PurgeConfirmReady()
        {
            if (!PurgeUnlocked || _selectedDisk == null || !_selectedDisk.GuidedEligible)
                return false;
            if (!_encryptedBeforeCheck.Checked) return false;
            if (_selectedDisk.IsUsbEnclosure && !_bridgeAckCheck.Checked) return false;
            if (!string.Equals((_purgeSerialBox.Text ?? string.Empty).Trim(),
                    _selectedDisk.Serial, StringComparison.OrdinalIgnoreCase))
                return false;
            return string.Equals((_purgeWordBox.Text ?? string.Empty).Trim(), "PURGE",
                StringComparison.Ordinal);
        }

        void EnablePurge()
        {
            if (!PurgeHelper.LaunchedWithUnsafeSwitch() || !PurgeHelper.IsAdministrator())
            {
                UpdatePurgeGate();
                return;
            }
            if (!string.Equals((_enablePurgeBox.Text ?? string.Empty).Trim(), "ENABLE PURGE",
                    StringComparison.Ordinal))
                return;
            _purgeEnabledThisSession = true;
            _enablePurgeBox.Text = string.Empty;
            SetStatus("Guided Purge enabled for this session. Nothing was erased.");
            UpdatePurgeGate();
        }

        void RefreshDisks()
        {
            if (_diskList == null) return;
            _refreshDisksBtn.Enabled = false;
            SetStatus("Reading physical disks (read-only)…");
            Task.Run(() =>
            {
                List<PurgeDiskInfo> disks = PurgeHelper.Enumerate();
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    _disks = disks;
                    _selectedDisk = null;
                    _stepsRevealedSerial = string.Empty;
                    _diskList.BeginUpdate();
                    try
                    {
                        _diskList.Items.Clear();
                        foreach (PurgeDiskInfo disk in _disks)
                        {
                            ListViewItem item = new ListViewItem(
                                disk.Index.ToString(CultureInfo.InvariantCulture));
                            item.SubItems.Add(disk.Model.Length > 0 ? disk.Model : "N/A");
                            item.SubItems.Add(disk.Serial.Length > 0 ? disk.Serial : "N/A");
                            item.SubItems.Add(disk.SizeBytes >= 0
                                ? SecureEraseHelper.FormatBytes(disk.SizeBytes) : "N/A");
                            item.SubItems.Add(disk.Bus);
                            item.SubItems.Add(disk.MediaType);
                            item.SubItems.Add(VolumesSummary(disk));
                            item.SubItems.Add(BitLockerSummary(disk));
                            item.SubItems.Add(disk.IsBlocked
                                ? I18n.T("BLOCKED")
                                : disk.GuidedEligible
                                    ? I18n.T("Eligible (guided)")
                                    : I18n.T("Guidance only"));
                            item.Tag = disk;
                            _diskList.Items.Add(item);
                        }
                    }
                    finally { _diskList.EndUpdate(); }
                    _refreshDisksBtn.Enabled = true;
                    _diskPreviewBox.Text = _disks.Count == 0
                        ? I18n.T("No physical disks were reported. Enumeration is read-only; check that the drive is connected and refresh.")
                        : I18n.T("Select a disk above to see its partitions, hard-block reasons and capability guidance.");
                    SetStatus("Physical disks listed (read-only). Nothing was erased.");
                    UpdatePurgeGate();
                });
            });
        }

        static string VolumesSummary(PurgeDiskInfo disk)
        {
            List<string> parts = new List<string>();
            foreach (PurgeVolumeInfo volume in disk.Volumes)
                if (volume.Letter.Length > 0) parts.Add(volume.Letter);
            return parts.Count > 0 ? string.Join(" ", parts.ToArray()) : "N/A";
        }

        static string BitLockerSummary(PurgeDiskInfo disk)
        {
            bool anyKnown = false;
            foreach (PurgeVolumeInfo volume in disk.Volumes)
            {
                if (volume.BitLockerEligible)
                    return volume.Letter + " " + I18n.T("Protection on");
                if (volume.BitLockerProtection >= 0) anyKnown = true;
            }
            return anyKnown ? I18n.T("Not protected") : "N/A";
        }

        void OnDiskSelected()
        {
            _selectedDisk = _diskList.SelectedItems.Count > 0
                ? _diskList.SelectedItems[0].Tag as PurgeDiskInfo
                : null;
            _stepsRevealedSerial = string.Empty;
            _purgeSerialBox.Text = string.Empty;
            _purgeWordBox.Text = string.Empty;
            _encryptedBeforeCheck.Checked = false;
            _bridgeAckCheck.Checked = false;
            if (_selectedDisk != null)
                _diskPreviewBox.Text = DiskPreviewText(_selectedDisk);
            UpdatePurgeGate();
        }

        static string DiskPreviewText(PurgeDiskInfo disk)
        {
            List<string> lines = new List<string>();
            lines.Add(string.Format(CultureInfo.InvariantCulture,
                I18n.T("Disk {0}: {1}  serial {2}  {3}  bus {4}  media {5}  health {6}  removable {7}"),
                disk.Index,
                disk.Model.Length > 0 ? disk.Model : "N/A",
                disk.Serial.Length > 0 ? disk.Serial : "N/A",
                disk.SizeBytes >= 0 ? SecureEraseHelper.FormatBytes(disk.SizeBytes) : "N/A",
                disk.Bus, disk.MediaType, disk.Health,
                disk.Removable.HasValue
                    ? (disk.Removable.Value ? I18n.T("Yes") : I18n.T("No"))
                    : "N/A"));
            lines.Add(I18n.T("Partitions/volumes that would be lost:"));
            if (disk.Volumes.Count == 0)
                lines.Add("  " + I18n.T("(none reported)"));
            foreach (PurgeVolumeInfo volume in disk.Volumes)
            {
                string bitLocker = volume.BitLockerProtection < 0
                    ? "BitLocker N/A"
                    : volume.BitLockerEligible
                        ? "BitLocker " + I18n.T("Protection on") + " (" +
                          PurgeHelper.BitLockerMethodText(volume.BitLockerMethod) + ")"
                        : volume.BitLockerMethod > 0
                            ? "BitLocker " + I18n.T("Protection off/suspended") + " (" +
                              PurgeHelper.BitLockerMethodText(volume.BitLockerMethod) + ")"
                            : "BitLocker " + I18n.T("Not protected");
                lines.Add("  " + (volume.Letter.Length > 0 ? volume.Letter : I18n.T("(no letter)")) +
                    "  " + (volume.Label.Length > 0 ? "'" + volume.Label + "'  " : string.Empty) +
                    (volume.FileSystem.Length > 0 ? volume.FileSystem + "  " : string.Empty) +
                    (volume.SizeBytes >= 0 ? SecureEraseHelper.FormatBytes(volume.SizeBytes) + "  " : string.Empty) +
                    (volume.PartitionType.Length > 0 ? "[" + volume.PartitionType + "]  " : string.Empty) +
                    bitLocker);
            }
            if (disk.IsBlocked)
            {
                lines.Add(I18n.T("HARD-BLOCKED - no override exists:"));
                foreach (PurgeBlock block in disk.Blocks)
                    lines.Add("  - " + (block.Arg.Length > 0
                        ? string.Format(CultureInfo.InvariantCulture, I18n.T(block.Template), block.Arg)
                        : I18n.T(block.Template)));
            }
            else if (disk.GuidedEligible)
            {
                lines.Add(I18n.T("Eligible for guided BitLocker crypto-erase after gating, attestation and typed confirmation."));
            }
            else
            {
                lines.Add(I18n.T("Not hard-blocked, but no BitLocker-protected volume was found, so guided crypto-erase is not offered. Use manufacturer/BIOS guidance below and an attested record."));
            }
            lines.Add(I18n.T("Capability guidance (read-only probing):"));
            foreach (string key in disk.CapabilityKeys)
                lines.Add("  - " + I18n.T(key));
            lines.Add(I18n.T("All partitions and data on this drive will be permanently lost if you purge it. This cannot be undone."));
            return string.Join("\r\n", lines.ToArray());
        }

        void ShowGuidedSteps()
        {
            if (!PurgeConfirmReady() || _busy) return;
            PurgeDiskInfo expected = _selectedDisk;
            string confirm = string.Format(CultureInfo.InvariantCulture,
                I18n.T("Purge {0} (serial {1}, {2}) using {3}? All partitions and data on this drive will be permanently lost. This cannot be undone."),
                expected.Model, expected.Serial,
                expected.SizeBytes >= 0 ? SecureEraseHelper.FormatBytes(expected.SizeBytes) : "N/A",
                I18n.T("guided BitLocker crypto-erase (executed by you in Windows tools, not by this app)"));
            if (FluentMessageBox.Show(confirm + "\r\n\r\n" +
                    I18n.T("Sanitizing… do not power off, disconnect, or close this app. Closing the app does not stop the drive."),
                    I18n.T("Guided Purge"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning)
                != DialogResult.Yes)
                return;
            _showStepsBtn.Enabled = false;
            SetStatus("Re-verifying disk identity (read-only)…");
            Task.Run(() =>
            {
                string errorKey;
                PurgeDiskInfo fresh = PurgeHelper.Reverify(expected, out errorKey);
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    if (fresh == null || !fresh.GuidedEligible)
                    {
                        _stepsRevealedSerial = string.Empty;
                        _purgeStepsBox.Text = I18n.T(fresh == null ? errorKey :
                            "This disk no longer has a BitLocker-protected volume. Aborted - refresh the disk list.");
                        SetStatus("Guided Purge aborted before any step was shown. Nothing was erased by this app.");
                        UpdatePurgeGate();
                        return;
                    }
                    _selectedDisk = fresh;
                    _stepsRevealedSerial = fresh.Serial;
                    _purgeStepsBox.Text = GuidedStepsText(fresh);
                    SetStatus("Guided steps shown. This app executes none of them.");
                    UpdatePurgeGate();
                });
            });
        }

        static string GuidedStepsText(PurgeDiskInfo disk)
        {
            List<string> lines = new List<string>();
            lines.Add(string.Format(CultureInfo.InvariantCulture,
                I18n.T("Guided BitLocker crypto-erase for {0} (serial {1}). You execute these steps in Windows tools; this app does not."),
                disk.Model, disk.Serial));
            lines.Add(I18n.T("Before you start: verified backup, no legal hold, recovery key saved to your vault (never into this app), correct drive letter(s) below re-checked against the serial above."));
            int step = 1;
            foreach (PurgeVolumeInfo volume in disk.BitLockerVolumes)
            {
                lines.Add(string.Format(CultureInfo.InvariantCulture,
                    I18n.T("Step {0}: open an elevated terminal and run:  manage-bde -status {1}   Confirm 'Fully Encrypted' and 'Protection On' for this exact letter."),
                    step++, volume.Letter));
                lines.Add(string.Format(CultureInfo.InvariantCulture,
                    I18n.T("Step {0}: destroy the key protectors for that volume:  manage-bde -protectors -delete {1}   After this the volume cannot be unlocked again - there is no undo and no cancel."),
                    step++, volume.Letter));
            }
            lines.Add(string.Format(CultureInfo.InvariantCulture,
                I18n.T("Step {0}: in Disk Management, format each listed volume (or delete its partition and create a new simple volume) so the drive is reusable and empty."),
                step++));
            lines.Add(string.Format(CultureInfo.InvariantCulture,
                I18n.T("Step {0}: verify - the volume opens empty, manage-bde -status shows no BitLocker protection on the new volume, and a sampled look at the drive shows no old files/partitions. Sampled verification sees user-addressable space only."),
                step++));
            lines.Add(I18n.T("If any step fails or old data is still readable, stop: choose the Failed outcome below and create the record - it will honestly say NOT sanitized. Use the manufacturer tool or Destroy, and keep the record with the drive."));
            lines.Add(I18n.T("Verification found readable data after Purge. Treat this drive as NOT sanitized. Use the manufacturer tool or Destroy, and keep this record with the drive."));
            lines.Add(I18n.T("When done, choose the outcome below and create the Purge record. Closing this app does not stop steps you already started outside it."));
            return string.Join("\r\n", lines.ToArray());
        }

        void CreateGuidedPurgeRecord()
        {
            if (_busy || _selectedDisk == null || _stepsRevealedSerial.Length == 0) return;
            PurgeDiskInfo expected = _selectedDisk;
            int outcome = _purgeOutcomeCombo.SelectedIndex;
            bool completed = outcome == 0;
            if (FluentMessageBox.Show(
                    I18n.T("Create a hash-chained Purge record for this drive stating YOU executed the guided steps outside this app?"),
                    I18n.T("Guided Purge"), MessageBoxButtons.YesNo, MessageBoxIcon.Question)
                != DialogResult.Yes)
                return;
            SetBusy(true);
            SetStatus("Re-verifying disk identity before recording (read-only)…");
            Task.Run(() =>
            {
                string errorKey;
                PurgeDiskInfo fresh = PurgeHelper.Reverify(expected, out errorKey);
                PanelUi.Ui(this, () =>
                {
                    SetBusy(false);
                    if (IsDisposed) return;
                    if (fresh == null)
                    {
                        FluentMessageBox.Show(I18n.T(errorKey) + "\r\n\r\n" +
                            I18n.T("No record was created. If you already executed steps, document them with the attested-record form below."),
                            I18n.T("Guided Purge"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        UpdatePurgeGate();
                        return;
                    }
                    List<string> letters = new List<string>();
                    foreach (PurgeVolumeInfo volume in expected.BitLockerVolumes)
                        letters.Add(volume.Letter);
                    string media = fresh.Model + " (" +
                        (fresh.SizeBytes >= 0 ? SecureEraseHelper.FormatBytes(fresh.SizeBytes) : "N/A") +
                        ", " + fresh.Bus + ", " + fresh.MediaType + ", disk " +
                        fresh.Index.ToString(CultureInfo.InvariantCulture) + ")";
                    string method = "Guided BitLocker crypto-erase (operator-executed manage-bde -protectors -delete + format) on " +
                        string.Join(", ", letters.ToArray());
                    string verification = completed
                        ? "Operator-attested: volume(s) formatted empty, manage-bde shows no protection on the new volume, sampled check found no old files. Sampled verification of user-addressable space only."
                        : outcome == 1
                            ? "Operator-reported failure / readable data after guided steps. Treat as NOT sanitized."
                            : "Operator aborted before deleting key protectors; no crypto-erase was performed.";
                    string notes = "Gating: /unsafe + typed ENABLE PURGE (session) + administrator. " +
                        "Attested: volume encrypted before sensitive data was written. " +
                        "Typed full serial and PURGE confirmed at " +
                        DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " UTC. " +
                        (fresh.IsUsbEnclosure
                            ? "USB enclosure bridge warning acknowledged. "
                            : string.Empty) +
                        "Disk identity re-verified immediately before steps and before recording. " +
                        "Executed by operator in Windows tools, not by this app.";
                    SecureEraseResult result = SecureEraseHelper.CreateGuidedPurgeRecord(
                        media, fresh.Serial, method, verification, completed, notes);
                    _stepsRevealedSerial = string.Empty;
                    _purgeSerialBox.Text = string.Empty;
                    _purgeWordBox.Text = string.Empty;
                    SetStatus((completed
                        ? "Guided Purge record saved: "
                        : "FAILED guided Purge record saved (drive NOT sanitized): ") +
                        result.RecordTextPath);
                    RefreshRecords();
                    UpdatePurgeGate();
                    _tabs.SelectedIndex = 4;
                });
            });
        }

        static string GuidanceText()
        {
            return
"GUIDANCE - THIS APP NEVER ISSUES ATA/NVMe SANITIZE COMMANDS\r\n" +
"===========================================================\r\n\r\n" +
"Why: sanitize commands from a running Windows helpdesk app are high-risk\r\n" +
"(wrong target = irreversible loss; USB bridges/RAID/virtual disks can block\r\n" +
"or mistranslate commands; the system disk cannot sanitize itself while\r\n" +
"Windows runs). This tab enumerates disks read-only, hard-blocks unsafe\r\n" +
"targets with reasons, guides an operator-executed BitLocker crypto-erase\r\n" +
"for eligible secondary drives, and documents everything else with an\r\n" +
"attested record (form below).\r\n\r\n" +
"PURGE - SSD / NVMe / HDD to be reused or transferred\r\n" +
"1. Back up, verify backup, check legal hold. Record model + serial + size\r\n" +
"   from the label/disk list above and photograph it for the ticket.\r\n" +
"2. Preferred for system drives and blocked disks: manufacturer tool\r\n" +
"   (Samsung Magician, WD Dashboard, Crucial Storage Executive,\r\n" +
"   Micron/Seagate/Kioxia tools) Secure Erase / Sanitize, or BIOS/UEFI\r\n" +
"   'Secure Erase' / 'NVMe Sanitize' if offered. Boot from the vendor/USB\r\n" +
"   environment when sanitizing the system disk - never from the disk being\r\n" +
"   erased. A frozen/locked drive may need the vendor's documented\r\n" +
"   power-cycle procedure; never attempt freeze-bypass tricks.\r\n" +
"3. BitLocker crypto-erase (guided section above) is only a valid Purge if\r\n" +
"   the volume was BitLocker-encrypted BEFORE sensitive data was written.\r\n" +
"   Encrypting later leaves possible plaintext in free space/over-\r\n" +
"   provisioned cells - prefer manufacturer Purge then.\r\n" +
"4. Verify: vendor success message + drive re-detected empty/unallocated,\r\n" +
"   sampled read shows zeros/no partitions. Sampled verification sees\r\n" +
"   user-addressable space only, never over-provisioned cells or HPA/DCO.\r\n" +
"   Document serial, tool+version, method, verification, operator, date.\r\n\r\n" +
"DESTROY CHECKLIST - dead drives, sensitive media leaving control, no reuse\r\n" +
"[ ] Record model + serial + size; photograph the label for the ticket.\r\n" +
"[ ] Chain of custody: who held it, when, seal/bag number (form below).\r\n" +
"[ ] Certified destruction vendor, or in-house shredder/disintegrator rated\r\n" +
"    for this media type and your policy particle size. For SSD/NVMe/USB/SD\r\n" +
"    the flash chips must be destroyed, not just the case.\r\n" +
"[ ] Degauss only magnetic media (HDD/tape) and only per policy; a\r\n" +
"    degaussed HDD is unusable afterwards.\r\n" +
"[ ] Witness present if policy requires it; record operator + witness.\r\n" +
"[ ] Obtain the destruction certificate listing serials; enter vendor +\r\n" +
"    certificate number in the attested record below and attach the scan\r\n" +
"    to the ticket. Serial is required for a Destroy record.\r\n" +
"[ ] Never burn, bend, drill, microwave or hammer drives as a substitute,\r\n" +
"    and never put media in general waste.\r\n\r\n" +
"HƯỚNG DẪN - ỨNG DỤNG KHÔNG BAO GIỜ GỬI LỆNH SANITIZE ATA/NVMe\r\n" +
"==============================================================\r\n" +
"Tab này liệt kê ổ chỉ-đọc, chặn cứng các mục tiêu không an toàn kèm lý do,\r\n" +
"hướng dẫn crypto-erase BitLocker do người thực hiện trên ổ phụ đủ điều\r\n" +
"kiện, và lập biên bản attested cho các trường hợp còn lại. Purge ổ hệ\r\n" +
"thống/bị chặn: dùng công cụ hãng hoặc BIOS/UEFI Secure Erase/NVMe Sanitize\r\n" +
"từ môi trường ngoài. Crypto-erase BitLocker chỉ tin cậy khi volume đã mã\r\n" +
"hóa TRƯỚC khi ghi dữ liệu nhạy cảm. Destroy: ghi model/serial, chụp nhãn,\r\n" +
"chuỗi bàn giao, nhà cung cấp hủy chứng nhận/máy hủy đúng loại media (phải\r\n" +
"hủy chip flash, không chỉ vỏ), người chứng kiến nếu quy định yêu cầu,\r\n" +
"chứng nhận hủy kèm serial. Không đốt/bẻ/khoan/đập ổ thay cho hủy đúng chuẩn.";
        }

        void CreateAttested()
        {
            if (_busy) return;
            string media = (_attestMediaBox.Text ?? string.Empty).Trim();
            string serial = (_attestSerialBox.Text ?? string.Empty).Trim();
            string method = (_attestMethodBox.Text ?? string.Empty).Trim();
            string verify = (_attestVerifyBox.Text ?? string.Empty).Trim();
            string cls = _attestClassCombo.SelectedIndex == 1 ? "Destroy" : "Purge";
            if (media.Length == 0 || method.Length == 0)
            {
                FluentMessageBox.Show(I18n.T("Enter at least the media (model/size) and the method/tool used."),
                    "Attested record", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (cls == "Destroy" && serial.Length == 0)
            {
                FluentMessageBox.Show(I18n.T("A serial number is required for a Destroy record. Enter the serial from the media label."),
                    "Attested record", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string datePerformed = (_attestDateBox.Text ?? string.Empty).Trim();
            DateTime parsedDate;
            if (datePerformed.Length > 0 &&
                !DateTime.TryParseExact(datePerformed, "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedDate))
            {
                FluentMessageBox.Show(I18n.T("Date performed must use yyyy-MM-dd, or be left empty."),
                    "Attested record", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (FluentMessageBox.Show(
                    "Create an operator-attested " + cls + " record for '" + media + "'?\r\n\r\n" +
                    "It will state this was NOT executed or verified by this app.",
                    "Attested record", MessageBoxButtons.YesNo, MessageBoxIcon.Question)
                != DialogResult.Yes)
                return;
            SecureEraseResult result = SecureEraseHelper.CreateAttestedRecord(
                cls, media, serial, method, verify, "Attested in Secure Erase tab 4.",
                (_attestOperatorBox.Text ?? string.Empty).Trim(),
                (_attestWitnessBox.Text ?? string.Empty).Trim(),
                (_attestVendorBox.Text ?? string.Empty).Trim(),
                (_attestCertBox.Text ?? string.Empty).Trim(),
                (_attestChainBox.Text ?? string.Empty).Trim(),
                datePerformed);
            if (result.Status != "Completed")
            {
                FluentMessageBox.Show(string.Join("\r\n", result.Messages.ToArray()),
                    "Attested record", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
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
            if (_refreshDisksBtn != null) _refreshDisksBtn.Enabled = !busy;
            if (busy && _showStepsBtn != null) _showStepsBtn.Enabled = false;
            if (busy && _createPurgeRecordBtn != null) _createPurgeRecordBtn.Enabled = false;
            if (!busy) UpdatePurgeGate();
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
