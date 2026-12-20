using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Safe IT Helpdesk Quick Tools dialog:
    /// 1) 1-Click Support Ticket Diagnostic Bundle (.zip, strictly read-only)
    /// 2) Print Spooler Queue Reset
    /// 3) Flush & Register DNS
    /// 4) Domain / Time Sync Check & GPO Refresh
    /// 5) Safe Microsoft Teams Cache Cleanup
    /// </summary>
    internal sealed class HelpdeskQuickToolsForm : Form {
        readonly TextBox _console;
        readonly Label _statusLabel;
        readonly FluentButton[] _actionButtons;
        bool _busy;

        static bool IsVn
        {
            get { return OptionsHelper.CurrentOptions != null && OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN; }
        }

        static string L(string en, string vn) { return IsVn ? vn : en; }

        public HelpdeskQuickToolsForm()
        {
            Text = L("IT Helpdesk Quick Tools & Support Bundle", "Tiện ích Nhanh IT Helpdesk & Gói Hỗ trợ");
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(Draw.SI(680), Draw.SI(520));
            Size = new Size(Draw.SI(760), Draw.SI(560));
            ShowInTaskbar = false;
            DoubleBuffered = true;

            Palette p = ThemeManager.Current;
            BackColor = p.WindowBg;
            ForeColor = p.TextPrimary;
            Padding = new Padding(Draw.SI(16));

            Label header = new Label
            {
                Dock = DockStyle.Top,
                Height = Draw.SI(48),
                Text = L(
                    "Safe IT Helpdesk Utilities — all actions are reversible or strictly read-only.",
                    "Bộ tiện ích IT Helpdesk an toàn — mọi thao tác đều có xác nhận hoặc chỉ đọc (Read-Only)."),
                Font = Typography.Get(10.5f, Typography.Weight.Semibold),
                ForeColor = p.TextPrimary,
                BackColor = p.WindowBg,
                TextAlign = ContentAlignment.MiddleLeft
            };

            FlowLayoutPanel buttonsPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                WrapContents = true,
                BackColor = p.WindowBg,
                Padding = new Padding(0, Draw.SI(4), 0, Draw.SI(10))
            };

            FluentButton btnBundle = MakeBtn(L("1-Click Support Bundle (.zip)", "Xuất Gói Hỗ trợ (.zip)"), ButtonKind.Primary, 230);
            FluentButton btnSpooler = MakeBtn(L("Reset Print Spooler", "Sửa kẹt máy in (Spooler)"), ButtonKind.Standard, 200);
            FluentButton btnDns = MakeBtn(L("Flush & Register DNS", "Làm mới DNS (Flush/Register)"), ButtonKind.Standard, 210);
            FluentButton btnGpo = MakeBtn(L("Domain / Time & GPO Refresh", "Kiểm tra Domain & GPO"), ButtonKind.Standard, 220);
            FluentButton btnTeams = MakeBtn(L("Clear Teams Cache", "Dọn Cache MS Teams"), ButtonKind.Standard, 180);

            btnBundle.Click += (s, e) => RunSupportBundle();
            btnSpooler.Click += (s, e) => RunRepairWithConfirm(
                L("Stop Print Spooler, clear stuck print queue files, and restart Spooler?",
                  "Dừng dịch vụ Print Spooler, xóa các lệnh in bị kẹt và khởi động lại Spooler?"),
                () => HelpdeskRepairHelper.ResetPrintSpooler());
            btnDns.Click += (s, e) => RunRepairAsync(
                L("Flushing and re-registering DNS...", "Đang làm mới DNS..."),
                () => HelpdeskRepairHelper.FlushDnsAndRegister());
            btnGpo.Click += (s, e) => RunRepairWithConfirm(
                L("Check Domain / NTP time status and run 'gpupdate /force'?",
                  "Kiểm tra trạng thái Domain / đồng bộ giờ NTP và chạy 'gpupdate /force'?"),
                () => HelpdeskRepairHelper.CheckDomainAndRefreshGpo(true));
            btnTeams.Click += (s, e) => RunRepairWithConfirm(
                L("Clear Microsoft Teams local cache folders? (Does not remove documents or chats.)",
                  "Dọn thư mục cache của Microsoft Teams? (Không ảnh hưởng tài liệu hay tin nhắn.)"),
                () => HelpdeskRepairHelper.ClearTeamsCache());

            _actionButtons = new[] { btnBundle, btnSpooler, btnDns, btnGpo, btnTeams };
            foreach (FluentButton b in _actionButtons)
                buttonsPanel.Controls.Add(b);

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
                Font = Typography.GetMono(9.5f),
                BackColor = p.InputFill,
                ForeColor = p.TextPrimary,
                Text = L(
                    "Select a tool above to run safe IT Helpdesk diagnostics or repairs.\r\n",
                    "Chọn một tiện ích bên trên để chạy chẩn đoán hoặc sửa lỗi nhanh an toàn.\r\n")
            };

            Controls.Add(_console);
            Controls.Add(buttonsPanel);
            Controls.Add(header);
            Controls.Add(_statusLabel);

            ThemeManager.Apply(this);
        }

        FluentButton MakeBtn(string text, ButtonKind kind, int width)
        {
            return new FluentButton
            {
                Text = text,
                Kind = kind,
                Height = Draw.SI(34),
                Width = Draw.SI(width),
                Font = Typography.Get(9.5f, Typography.Weight.Semibold),
                Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(8))
            };
        }

        void SetBusy(bool busy, string status)
        {
            _busy = busy;
            _statusLabel.Text = status ?? string.Empty;
            Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
            foreach (FluentButton b in _actionButtons) b.Enabled = !busy;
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
                            try
                            {
                                Process.Start("explorer.exe", "/select,\"" + res.ZipPath + "\"");
                            }
                            catch { }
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
    }
}
