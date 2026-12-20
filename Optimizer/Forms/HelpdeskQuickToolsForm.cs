using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Enterprise IT Helpdesk Workbench (v1.0.2, 100% additive &amp; safe):
    /// Tab 1: Quick Tools &amp; 1-Click Support Ticket Bundle (.zip, read-only)
    /// Tab 2: Golden Profile (Export / Dry-Run Preview / Safe Apply with Restore Point)
    /// Tab 3: Baseline Drift Check (Save Baseline &amp; Detect Configuration Drift)
    /// </summary>
    internal sealed class HelpdeskQuickToolsForm : Form {
        readonly TextBox _console;
        readonly Label _statusLabel;
        readonly List<FluentButton> _actionButtons = new List<FluentButton>();
        readonly FluentButton _applyProfileBtn;
        readonly Label _baselineMetaLabel;
        GoldenProfileHelper.DryRunReport _lastDryRun;
        bool _busy;

        static bool IsVn
        {
            get { return OptionsHelper.CurrentOptions != null && OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN; }
        }

        static string L(string en, string vn) { return I18n.Pick(en, vn); }

        static string BaselineFilePath
        {
            get { return Path.Combine(SnapshotDiffHelper.SnapshotFolder, "_golden_baseline.json"); }
        }

        public HelpdeskQuickToolsForm()
        {
            Text = L("IT Helpdesk Workbench — Quick Tools, Golden Profile & Drift Check",
                     "Bộ Công cụ IT Helpdesk — Tiện ích Nhanh, Hồ sơ Chuẩn & Kiểm tra Lệch chuẩn");
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(Draw.SI(760), Draw.SI(580));
            Size = new Size(Draw.SI(860), Draw.SI(640));
            ShowInTaskbar = false;
            DoubleBuffered = true;

            Palette p = ThemeManager.Current;
            BackColor = p.WindowBg;
            ForeColor = p.TextPrimary;
            Padding = new Padding(Draw.SI(16));

            // Header strip
            Label header = new Label
            {
                Dock = DockStyle.Top,
                Height = Draw.SI(42),
                Text = L(
                    "Safe IT Helpdesk Workbench — Read-only diagnostics, reversible repairs, Dry-Run profiles & Baseline drift.",
                    "Bộ công cụ IT Helpdesk an toàn — Chẩn đoán chỉ đọc, sửa lỗi có xác nhận, hồ sơ Dry-Run & kiểm tra lệch chuẩn."),
                Font = Typography.Get(10.5f, Typography.Weight.Semibold),
                ForeColor = p.TextPrimary,
                BackColor = p.WindowBg,
                TextAlign = ContentAlignment.MiddleLeft
            };

            // Tabs host (top half)
            MoonTabs tabs = new MoonTabs
            {
                Dock = DockStyle.Top,
                Height = Draw.SI(250)
            };

            // --- TAB 1: Quick Tools & Support Bundle ---
            TabPage quickTab = new TabPage(L("Quick Tools & Support Bundle", "Tiện ích Nhanh & Gói Hỗ trợ"))
            {
                BackColor = p.WindowBg,
                Padding = new Padding(Draw.SI(8))
            };
            TableLayoutPanel quickGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 3,
                BackColor = p.WindowBg
            };
            quickGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            quickGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            quickGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3f));
            quickGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3f));
            quickGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3f));

            quickGrid.Controls.Add(BuildActionCard(
                L("1-Click Support Bundle (.zip)", "Xuất Gói Hỗ trợ (.zip)"),
                L("Read-only ZIP: system info, ipconfig, 48h errors, drivers & app logs.",
                  "Chỉ đọc: thông tin máy, ipconfig, Event Log 48h, driver & log ứng dụng."),
                L("Export ZIP", "Xuất ZIP"), ButtonKind.Primary, (s, e) => RunSupportBundle()), 0, 0);

            quickGrid.Controls.Add(BuildActionCard(
                L("Reset Print Spooler", "Sửa kẹt máy in (Spooler)"),
                L("Stops Spooler, clears stuck print jobs in PRINTERS, restarts service.",
                  "Dừng Spooler, xóa các lệnh in bị treo và khởi động lại dịch vụ."),
                L("Reset", "Chạy"), ButtonKind.Standard, (s, e) => RunRepairWithConfirm(
                    L("Stop Print Spooler, clear stuck print queue files, and restart Spooler?",
                      "Dừng Print Spooler, xóa các lệnh in bị kẹt và khởi động lại Spooler?"),
                    () => HelpdeskRepairHelper.ResetPrintSpooler())), 1, 0);

            quickGrid.Controls.Add(BuildActionCard(
                L("Flush & Register DNS", "Làm mới DNS (Flush/Register)"),
                L("Non-destructive ipconfig /flushdns + /registerdns.",
                  "Làm mới bộ đệm DNS an toàn (flushdns + registerdns)."),
                L("Run DNS", "Chạy DNS"), ButtonKind.Standard, (s, e) => RunRepairAsync(
                    L("Flushing and re-registering DNS...", "Đang làm mới DNS..."),
                    () => HelpdeskRepairHelper.FlushDnsAndRegister())), 0, 1);

            quickGrid.Controls.Add(BuildActionCard(
                L("Domain / Time & GPO Refresh", "Kiểm tra Domain & GPO"),
                L("Checks NTP clock status (w32tm) and refreshes Group Policy.",
                  "Kiểm tra đồng bộ giờ NTP (w32tm) và chạy gpupdate /force."),
                L("Check & Refresh", "Kiểm tra"), ButtonKind.Standard, (s, e) => RunRepairWithConfirm(
                    L("Check Domain / NTP time status and run 'gpupdate /force'?",
                      "Kiểm tra trạng thái Domain / đồng bộ giờ NTP và chạy 'gpupdate /force'?"),
                    () => HelpdeskRepairHelper.CheckDomainAndRefreshGpo(true))), 1, 1);

            quickGrid.Controls.Add(BuildActionCard(
                L("Clear MS Teams Cache", "Dọn Cache MS Teams"),
                L("Safely clears New & Classic Teams cache (keeps chats & files).",
                  "Xóa cache Teams mới & cũ an toàn (không mất tin nhắn/tài liệu)."),
                L("Clean Cache", "Dọn Cache"), ButtonKind.Standard, (s, e) => RunRepairWithConfirm(
                    L("Clear Microsoft Teams local cache folders? (Does not remove documents or chats.)",
                      "Dọn thư mục cache của Microsoft Teams? (Không ảnh hưởng tài liệu hay tin nhắn.)"),
                    () => HelpdeskRepairHelper.ClearTeamsCache())), 0, 2);

            quickTab.Controls.Add(quickGrid);

            // --- TAB 2: Golden Profile (Export / Dry-Run / Apply) ---
            TabPage profileTab = new TabPage(L("Golden Profile (Deploy)", "Hồ sơ Chuẩn (Triển khai)"))
            {
                BackColor = p.WindowBg,
                Padding = new Padding(Draw.SI(12))
            };
            Label profileDesc = new Label
            {
                Dock = DockStyle.Top,
                Height = Draw.SI(42),
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                ForeColor = p.TextSecondary,
                BackColor = p.WindowBg,
                Text = L(
                    "Export live Windows toggle settings from a reference machine (.json), run a read-only Dry-Run Preview on a target PC, then safely apply differing items with an automatic System Restore Point.",
                    "Xuất trạng thái cấu hình chuẩn từ máy mẫu (.json), chạy xem trước Dry-Run trên máy đích, sau đó áp dụng an toàn các mục khác biệt kèm điểm khôi phục tự động.")
            };
            FlowLayoutPanel profileActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = Draw.SI(54),
                WrapContents = true,
                BackColor = p.WindowBg,
                Padding = new Padding(0, Draw.SI(8), 0, 0)
            };
            FluentButton exportProfileBtn = MakeBtn(L("1. Export Machine Profile (.json)", "1. Xuất Hồ sơ Máy (.json)"), ButtonKind.Primary, 240);
            FluentButton dryRunBtn = MakeBtn(L("2. Load & Dry-Run Preview", "2. Nạp & Xem trước Dry-Run"), ButtonKind.Standard, 220);
            _applyProfileBtn = MakeBtn(L("3. Apply Changes (Safe)", "3. Áp dụng Thay đổi (An toàn)"), ButtonKind.Standard, 210);
            _applyProfileBtn.Enabled = false;

            exportProfileBtn.Click += (s, e) => RunExportGoldenProfile();
            dryRunBtn.Click += (s, e) => RunDryRunGoldenProfile();
            _applyProfileBtn.Click += (s, e) => RunApplyGoldenProfile();

            profileActions.Controls.Add(exportProfileBtn);
            profileActions.Controls.Add(dryRunBtn);
            profileActions.Controls.Add(_applyProfileBtn);
            profileTab.Controls.Add(profileActions);
            profileTab.Controls.Add(profileDesc);

            // --- TAB 3: Baseline Drift Check ---
            TabPage driftTab = new TabPage(L("Baseline Drift Check", "Kiểm tra Lệch chuẩn"))
            {
                BackColor = p.WindowBg,
                Padding = new Padding(Draw.SI(12))
            };
            Label driftDesc = new Label
            {
                Dock = DockStyle.Top,
                Height = Draw.SI(42),
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                ForeColor = p.TextSecondary,
                BackColor = p.WindowBg,
                Text = L(
                    "Save a read-only Baseline snapshot (Health, Services, Startup, Apps, Network & Toggles), then compare anytime to detect unauthorized or unexpected configuration drift.",
                    "Lưu ảnh chụp Baseline chuẩn (Sức khỏe, Dịch vụ, Startup, Ứng dụng, Mạng & Toggles), sau đó so sánh bất kỳ lúc nào để phát hiện thay đổi bất thường.")
            };
            _baselineMetaLabel = new Label
            {
                Dock = DockStyle.Top,
                Height = Draw.SI(26),
                Font = Typography.GetMono(9f),
                ForeColor = p.ToggleOnText,
                BackColor = p.WindowBg,
                TextAlign = ContentAlignment.MiddleLeft
            };
            FlowLayoutPanel driftActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = Draw.SI(54),
                WrapContents = true,
                BackColor = p.WindowBg,
                Padding = new Padding(0, Draw.SI(8), 0, 0)
            };
            FluentButton saveBaselineBtn = MakeBtn(L("Save Current State as Baseline", "Lưu Trạng thái Làm Baseline"), ButtonKind.Primary, 240);
            FluentButton checkDriftBtn = MakeBtn(L("Check Drift vs. Baseline", "So sánh Lệch chuẩn ngay"), ButtonKind.Standard, 220);

            saveBaselineBtn.Click += (s, e) => RunSaveBaseline();
            checkDriftBtn.Click += (s, e) => RunCheckDrift();

            driftActions.Controls.Add(saveBaselineBtn);
            driftActions.Controls.Add(checkDriftBtn);
            driftTab.Controls.Add(driftActions);
            driftTab.Controls.Add(_baselineMetaLabel);
            driftTab.Controls.Add(driftDesc);

            tabs.TabPages.Add(quickTab);
            tabs.TabPages.Add(profileTab);
            tabs.TabPages.Add(driftTab);

            // Console Toolbar + Live Output Console
            Panel consoleBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = Draw.SI(32),
                BackColor = p.WindowBg,
                Padding = new Padding(0, Draw.SI(4), 0, Draw.SI(2))
            };
            Label consoleTitle = new Label
            {
                Dock = DockStyle.Left,
                Width = Draw.SI(260),
                Font = Typography.Get(9f, Typography.Weight.Semibold),
                ForeColor = p.TextSecondary,
                BackColor = p.WindowBg,
                TextAlign = ContentAlignment.MiddleLeft,
                Text = L("Execution & Diagnostic Output", "Nhật ký Chẩn đoán & Thực thi")
            };
            FluentButton copyLogBtn = new FluentButton
            {
                Dock = DockStyle.Right,
                Width = Draw.SI(96),
                Kind = ButtonKind.Subtle,
                Font = Typography.Get(8.5f, Typography.Weight.Semibold),
                Text = L("Copy Log", "Sao chép")
            };
            FluentButton clearLogBtn = new FluentButton
            {
                Dock = DockStyle.Right,
                Width = Draw.SI(80),
                Kind = ButtonKind.Subtle,
                Font = Typography.Get(8.5f, Typography.Weight.Semibold),
                Text = L("Clear", "Xóa")
            };
            copyLogBtn.Click += (s, e) =>
            {
                if (!string.IsNullOrEmpty(_console.Text))
                {
                    try { Clipboard.SetText(_console.Text); _statusLabel.Text = L("Copied log to clipboard.", "Đã sao chép nhật ký."); } catch { }
                }
            };
            clearLogBtn.Click += (s, e) => _console.Clear();

            consoleBar.Controls.Add(consoleTitle);
            consoleBar.Controls.Add(clearLogBtn);
            consoleBar.Controls.Add(copyLogBtn);

            _statusLabel = new Label
            {
                Dock = DockStyle.Bottom,
                Height = Draw.SI(26),
                Font = Typography.GetMono(8.5f),
                ForeColor = p.TextSecondary,
                BackColor = p.WindowBg,
                TextAlign = ContentAlignment.MiddleLeft,
                Text = L("Ready.", "Sẵn sàng.")
            };

            _console = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Typography.GetMono(9.2f),
                BackColor = p.InputFill,
                ForeColor = p.TextPrimary,
                Text = L(
                    "Select a tab and action above. All operations run asynchronously without freezing the UI.\r\n",
                    "Chọn tab và tiện ích bên trên. Mọi tác vụ đều chạy nền an toàn không làm treo giao diện.\r\n")
            };

            Controls.Add(_console);
            Controls.Add(consoleBar);
            Controls.Add(tabs);
            Controls.Add(header);
            Controls.Add(_statusLabel);

            RefreshBaselineMeta();
            ThemeManager.Apply(this);
        }

        CardPanel BuildActionCard(string title, string desc, string btnText, ButtonKind kind, EventHandler onClick)
        {
            Palette p = ThemeManager.Current;
            CardPanel card = new CardPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(Draw.SI(4)),
                Padding = new Padding(Draw.SI(12), Draw.SI(8), Draw.SI(12), Draw.SI(8))
            };

            FluentButton btn = new FluentButton
            {
                Dock = DockStyle.Right,
                Width = Draw.SI(106),
                Kind = kind,
                Font = Typography.Get(9f, Typography.Weight.Semibold),
                Text = btnText
            };
            btn.Click += onClick;
            _actionButtons.Add(btn);

            Panel textWrap = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = p.Layer1,
                Padding = new Padding(0, 0, Draw.SI(8), 0)
            };
            Label lblTitle = new Label
            {
                Dock = DockStyle.Top,
                Height = Draw.SI(20),
                Font = Typography.Get(9.5f, Typography.Weight.Semibold),
                ForeColor = p.TextPrimary,
                BackColor = p.Layer1,
                AutoEllipsis = true,
                Text = title
            };
            Label lblDesc = new Label
            {
                Dock = DockStyle.Fill,
                Font = Typography.Get(8.5f, Typography.Weight.Regular),
                ForeColor = p.TextSecondary,
                BackColor = p.Layer1,
                AutoEllipsis = true,
                Text = desc
            };
            textWrap.Controls.Add(lblDesc);
            textWrap.Controls.Add(lblTitle);

            card.Controls.Add(textWrap);
            card.Controls.Add(btn);
            return card;
        }

        FluentButton MakeBtn(string text, ButtonKind kind, int width)
        {
            FluentButton b = new FluentButton
            {
                Text = text,
                Kind = kind,
                Height = Draw.SI(34),
                Width = Draw.SI(width),
                Font = Typography.Get(9.5f, Typography.Weight.Semibold),
                Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(8))
            };
            _actionButtons.Add(b);
            return b;
        }

        void SetBusy(bool busy, string status)
        {
            _busy = busy;
            _statusLabel.Text = status ?? string.Empty;
            Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
            foreach (FluentButton b in _actionButtons)
            {
                if (b == _applyProfileBtn)
                    b.Enabled = !busy && _lastDryRun != null && _lastDryRun.Success && _lastDryRun.ChangeCount > 0;
                else
                    b.Enabled = !busy;
            }
        }

        void AppendLog(string text)
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action<string>(AppendLog), text);
                return;
            }
            _console.AppendText(text + Environment.NewLine);
        }

        void RefreshBaselineMeta()
        {
            if (_baselineMetaLabel == null) return;
            try
            {
                if (File.Exists(BaselineFilePath))
                {
                    SnapshotDiffHelper.Snapshot snap = SnapshotDiffHelper.Load(BaselineFilePath);
                    if (snap != null)
                    {
                        _baselineMetaLabel.Text = L("Active Baseline: ", "Baseline hiện tại: ") + snap.CreatedLocal + "  (v" + snap.AppVersion + ")";
                        return;
                    }
                }
            }
            catch { }
            _baselineMetaLabel.Text = L("No Baseline saved yet. Click 'Save Current State as Baseline' first.",
                                        "Chưa có Baseline nào. Bấm 'Lưu Trạng thái Làm Baseline' trước.");
        }

        // ---------------- TAB 1: Support Bundle & Quick Repairs ----------------

        void RunSupportBundle()
        {
            if (_busy) return;
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = L("Save IT Support Ticket Bundle", "Lưu Gói Chẩn đoán Hỗ trợ IT");
                dlg.Filter = "ZIP Archive (*.zip)|*.zip";
                dlg.FileName = SupportBundleHelper.DefaultFileName();
                dlg.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                string path = dlg.FileName;
                SetBusy(true, L("Creating diagnostic bundle...", "Đang thu thập và đóng gói chẩn đoán..."));
                _console.Clear();
                AppendLog("=== 1-Click IT Support Ticket Bundle ===");

                Task.Run(() => SupportBundleHelper.CreateBundle(path, msg => AppendLog("  • " + msg)))
                    .ContinueWith(t =>
                    {
                        if (IsDisposed || Disposing) return;
                        SupportBundleHelper.BundleResult res = t.IsFaulted ? null : t.Result;
                        if (res != null && res.Success)
                        {
                            AppendLog(Environment.NewLine + res.Summary);
                            SetBusy(false, L("Bundle exported successfully.", "Xuất gói hỗ trợ thành công."));
                            try { Process.Start("explorer.exe", "/select,\"" + res.ZipPath + "\""); } catch { }
                        }
                        else
                        {
                            string err = res != null ? res.Error : (t.Exception != null ? t.Exception.GetBaseException().Message : "Unknown error");
                            AppendLog("ERROR: " + err);
                            SetBusy(false, L("Bundle export failed.", "Xuất gói hỗ trợ thất bại."));
                        }
                    }, TaskScheduler.FromCurrentSynchronizationContext());
            }
        }

        void RunRepairWithConfirm(string prompt, Func<HelpdeskRepairHelper.RepairResult> work)
        {
            if (_busy) return;
            DialogResult confirm = FluentMessageBox.Show(prompt, Constants.APP_NAME, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;
            RunRepairAsync(L("Running repair...", "Đang thực thi..."), work);
        }

        void RunRepairAsync(string status, Func<HelpdeskRepairHelper.RepairResult> work)
        {
            if (_busy) return;
            SetBusy(true, status);
            _console.Clear();
            Task.Run(work).ContinueWith(t =>
            {
                if (IsDisposed || Disposing) return;
                HelpdeskRepairHelper.RepairResult res = t.IsFaulted ? null : t.Result;
                if (res != null)
                {
                    AppendLog(res.Output);
                    SetBusy(false, res.Success ? L("Completed.", "Hoàn tất.") : L("Completed with errors.", "Hoàn tất (có lỗi)."));
                }
                else
                {
                    AppendLog("ERROR: " + (t.Exception != null ? t.Exception.GetBaseException().Message : "Unknown error"));
                    SetBusy(false, L("Failed.", "Thất bại."));
                }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        // ---------------- TAB 2: Golden Profile ----------------

        void RunExportGoldenProfile()
        {
            if (_busy) return;
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = L("Export Golden Profile (.json)", "Xuất Hồ sơ Chuẩn (.json)");
                dlg.Filter = "JSON Profile (*.json)|*.json";
                dlg.FileName = GoldenProfileHelper.DefaultFileName();
                dlg.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                string path = dlg.FileName;
                SetBusy(true, L("Reading live Windows toggles...", "Đang đọc trạng thái Windows thực tế..."));
                _console.Clear();
                AppendLog("=== Golden Profile Export ===");

                Task.Run(() =>
                {
                    int count;
                    string err;
                    bool ok = GoldenProfileHelper.Export(path, out count, out err, msg => AppendLog("  • " + msg));
                    return new object[] { ok, count, err };
                }).ContinueWith(t =>
                {
                    if (IsDisposed || Disposing) return;
                    object[] r = t.IsFaulted ? null : t.Result;
                    if (r != null && (bool)r[0])
                    {
                        AppendLog(string.Format(CultureInfo.InvariantCulture,
                            "Exported {0} live toggle states to:\r\n{1}", (int)r[1], path));
                        SetBusy(false, L("Golden Profile exported.", "Đã xuất Hồ sơ Chuẩn."));
                    }
                    else
                    {
                        AppendLog("ERROR: " + (r != null ? (string)r[2] : "Export failed"));
                        SetBusy(false, L("Export failed.", "Xuất hồ sơ thất bại."));
                    }
                }, TaskScheduler.FromCurrentSynchronizationContext());
            }
        }

        void RunDryRunGoldenProfile()
        {
            if (_busy) return;
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = L("Select Golden Profile (.json) for Dry-Run Preview", "Chọn Hồ sơ Chuẩn (.json) để xem trước Dry-Run");
                dlg.Filter = "JSON Profile (*.json)|*.json";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                string path = dlg.FileName;
                bool vn = IsVn;
                _lastDryRun = null;
                SetBusy(true, L("Running read-only Dry-Run preview...", "Đang chạy so sánh Dry-Run (chỉ đọc)..."));
                _console.Clear();
                AppendLog("=== Golden Profile Dry-Run Preview (READ-ONLY) ===");

                Task.Run(() => GoldenProfileHelper.DryRun(path, vn, msg => AppendLog("  • " + msg)))
                    .ContinueWith(t =>
                    {
                        if (IsDisposed || Disposing) return;
                        GoldenProfileHelper.DryRunReport rep = t.IsFaulted ? null : t.Result;
                        _lastDryRun = rep;
                        if (rep != null && rep.Success)
                        {
                            AppendLog(string.Format(CultureInfo.InvariantCulture,
                                "Source: {0} ({1}) | Created: {2}",
                                rep.Profile.SourceHost, rep.Profile.SourceOs, rep.Profile.CreatedLocal));
                            AppendLog(string.Format(CultureInfo.InvariantCulture,
                                "Summary: {0} Will Change  •  {1} Already Match  •  {2} Skipped/Read-Only",
                                rep.ChangeCount, rep.MatchCount, rep.SkippedCount));
                            AppendLog(string.Empty);
                            foreach (GoldenProfileHelper.DryRunItem item in rep.Items)
                            {
                                if (item.Status == GoldenProfileHelper.DiffStatus.WillChange)
                                    AppendLog("  [CHANGE] " + item.Name + "  (" + item.Note + ")");
                            }
                            if (rep.ChangeCount == 0)
                                AppendLog("  (This machine already matches the Golden Profile — 0 changes needed.)");
                            SetBusy(false, L("Dry-Run complete. Review above before applying.", "Hoàn tất Dry-Run. Kiểm tra kỹ trước khi áp dụng."));
                        }
                        else
                        {
                            AppendLog("ERROR: " + (rep != null ? rep.Error : "Dry-Run failed"));
                            SetBusy(false, L("Dry-Run failed.", "Dry-Run thất bại."));
                        }
                    }, TaskScheduler.FromCurrentSynchronizationContext());
            }
        }

        void RunApplyGoldenProfile()
        {
            if (_busy || _lastDryRun == null || !_lastDryRun.Success || _lastDryRun.ChangeCount <= 0) return;
            DialogResult confirm = FluentMessageBox.Show(
                string.Format(CultureInfo.InvariantCulture,
                    L("Apply {0} differing toggle(s) from this Golden Profile?\n\nA verified System Restore Point will be created first, and every change is logged in Undo History.",
                      "Áp dụng {0} thay đổi khác biệt từ Hồ sơ Chuẩn này?\n\nHệ thống sẽ tự tạo Điểm khôi phục trước và ghi toàn bộ vào Lịch sử hoàn tác."),
                    _lastDryRun.ChangeCount),
                Constants.APP_NAME, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            bool vn = IsVn;
            GoldenProfileHelper.DryRunReport target = _lastDryRun;
            SetBusy(true, L("Applying Golden Profile safely...", "Đang áp dụng Hồ sơ Chuẩn an toàn..."));
            _console.Clear();
            AppendLog("=== Golden Profile Safe Apply ===");

            Task.Run(() => GoldenProfileHelper.ApplyDiff(target, vn, msg => AppendLog("  • " + msg)))
                .ContinueWith(t =>
                {
                    if (IsDisposed || Disposing) return;
                    GoldenProfileHelper.ApplyReport rep = t.IsFaulted ? null : t.Result;
                    if (rep != null)
                    {
                        foreach (string line in rep.Lines) AppendLog(line);
                        AppendLog(string.Format(CultureInfo.InvariantCulture,
                            "\r\nDone: {0} applied, {1} failed.", rep.AppliedCount, rep.FailedCount));
                        _lastDryRun = null;
                        SetBusy(false, L("Golden Profile apply complete.", "Đã áp dụng xong Hồ sơ Chuẩn."));
                    }
                    else
                    {
                        AppendLog("ERROR: Apply failed.");
                        SetBusy(false, L("Apply failed.", "Áp dụng thất bại."));
                    }
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        // ---------------- TAB 3: Baseline Drift Check ----------------

        void RunSaveBaseline()
        {
            if (_busy) return;
            SetBusy(true, L("Capturing system Baseline snapshot...", "Đang chụp ảnh Baseline hệ thống..."));
            _console.Clear();
            AppendLog("=== Save Baseline Snapshot (READ-ONLY) ===");

            Task.Run(() =>
            {
                SnapshotDiffHelper.Snapshot snap = SnapshotDiffHelper.Capture("Baseline", CancellationToken.None, msg => AppendLog("  • " + msg));
                string dir = Path.GetDirectoryName(BaselineFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(BaselineFilePath, JsonConvert.SerializeObject(snap, Formatting.Indented), new UTF8Encoding(false));
                AuditChainHelper.Append("BaselineSaved", "Saved configuration Baseline snapshot.");
                return snap;
            }).ContinueWith(t =>
            {
                if (IsDisposed || Disposing) return;
                if (!t.IsFaulted && t.Result != null)
                {
                    AppendLog("Baseline saved successfully at " + t.Result.CreatedLocal);
                    RefreshBaselineMeta();
                    SetBusy(false, L("Baseline saved.", "Đã lưu Baseline chuẩn."));
                }
                else
                {
                    AppendLog("ERROR: " + (t.Exception != null ? t.Exception.GetBaseException().Message : "Save failed"));
                    SetBusy(false, L("Baseline save failed.", "Lưu Baseline thất bại."));
                }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        void RunCheckDrift()
        {
            if (_busy) return;
            if (!File.Exists(BaselineFilePath))
            {
                FluentMessageBox.Show(
                    L("No Baseline found yet. Please click 'Save Current State as Baseline' first.",
                      "Chưa có Baseline nào. Hãy bấm 'Lưu Trạng thái Làm Baseline' trước."),
                    Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            SetBusy(true, L("Capturing current state & comparing against Baseline...", "Đang so sánh trạng thái hiện tại với Baseline..."));
            _console.Clear();
            AppendLog("=== Baseline Configuration Drift Check ===");

            Task.Run(() =>
            {
                SnapshotDiffHelper.Snapshot baseline = SnapshotDiffHelper.Load(BaselineFilePath);
                SnapshotDiffHelper.Snapshot current = SnapshotDiffHelper.Capture("LiveCheck", CancellationToken.None, msg => AppendLog("  • " + msg));
                List<SnapshotDiffHelper.DiffLine> diffs = SnapshotDiffHelper.Diff(baseline, current);
                return new object[] { baseline, diffs };
            }).ContinueWith(t =>
            {
                if (IsDisposed || Disposing) return;
                if (!t.IsFaulted && t.Result != null)
                {
                    SnapshotDiffHelper.Snapshot baseline = (SnapshotDiffHelper.Snapshot)t.Result[0];
                    List<SnapshotDiffHelper.DiffLine> diffs = (List<SnapshotDiffHelper.DiffLine>)t.Result[1];
                    AppendLog("Compared against Baseline from: " + (baseline != null ? baseline.CreatedLocal : "?"));
                    AppendLog("Total drift items detected: " + diffs.Count + Environment.NewLine);
                    if (diffs.Count == 0)
                    {
                        AppendLog("  [OK] Zero configuration drift detected — system matches Baseline.");
                    }
                    else
                    {
                        foreach (SnapshotDiffHelper.DiffLine d in diffs)
                        {
                            AppendLog(string.Format(CultureInfo.InvariantCulture,
                                "  [{0}] ({1}) {2}: '{3}' -> '{4}'",
                                d.Kind.ToUpperInvariant(), d.Category, d.Key, d.Before ?? "-", d.After ?? "-"));
                        }
                    }
                    SetBusy(false, L("Drift check completed.", "Kiểm tra lệch chuẩn hoàn tất."));
                }
                else
                {
                    AppendLog("ERROR: " + (t.Exception != null ? t.Exception.GetBaseException().Message : "Drift check failed"));
                    SetBusy(false, L("Drift check failed.", "Kiểm tra lệch chuẩn thất bại."));
                }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }
    }
}
