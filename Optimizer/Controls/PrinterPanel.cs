using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Printer &amp; Print Spooler panel (1.1). Inventory is read-only and
    /// loaded on demand (first open / Refresh) so startup stays fast.
    /// Destructive actions (cancel jobs, restart spooler) confirm first;
    /// every action result shown here is the verified result returned by
    /// PrinterHelper, and change actions are audit-logged there.
    /// </summary>
    public sealed class PrinterPanel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        PanelUi.BufferedListView _printerList;
        PanelUi.BufferedListView _jobList;
        TextBox _output;
        Label _status;
        bool _busy;
        bool _loadedOnce;

        public PrinterPanel()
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
            TableLayoutPanel root = PanelUi.Rows(74, 42, 0, 150, 110, 30);
            root.Controls.Add(PanelUi.Header(
                L("APPS & MAINTENANCE", "ỨNG DỤNG & BẢO TRÌ"),
                L("Printer & Print Spooler", "Máy in & Print Spooler"),
                L("Real printer, queue and spooler state from Windows. " +
                  "Changes ask first and are written to the audit log.",
                  "Trạng thái máy in, hàng đợi và spooler thật từ Windows. " +
                  "Thay đổi đều hỏi trước và ghi audit log."),
                ModuleKind.Maintenance),
                0, 0);

            FlowLayoutPanel toolbar = PanelUi.Toolbar();
            FluentButton refreshBtn = PanelUi.Button(
                L("Refresh", "Làm mới"), 120, ButtonKind.Primary, RefreshAll);
            FluentButton defaultBtn = PanelUi.Button(
                L("Set as Default", "Đặt làm mặc định"), 170,
                ButtonKind.Standard, SetDefault);
            FluentButton testBtn = PanelUi.Button(
                L("Print Test Page", "In trang test"), 170,
                ButtonKind.Standard, PrintTestPage);
            FluentButton cancelBtn = PanelUi.Button(
                L("Cancel All Jobs", "Hủy mọi job"), 170,
                ButtonKind.Standard, CancelAllJobs);
            FluentButton spoolerBtn = PanelUi.Button(
                L("Restart Spooler", "Khởi động lại Spooler"), 200,
                ButtonKind.Standard, RestartSpooler);
            FluentButton networkBtn = PanelUi.Button(
                L("Test Network Printer", "Kiểm tra máy in mạng"), 210,
                ButtonKind.Standard, TestNetwork);
            FluentButton settingsBtn = PanelUi.Button(
                L("Printer Settings", "Cài đặt máy in"), 170,
                ButtonKind.Standard,
                () => ShowResult(PrinterHelper.OpenPrinterSettings()));
            FluentButton managementBtn = PanelUi.Button(
                L("Print Management", "Quản lý in ấn"), 180,
                ButtonKind.Standard,
                () => ShowResult(PrinterHelper.OpenPrintManagement()));
            Hover(refreshBtn,
                "What it does: re-reads printers, jobs and spooler state from Windows.\nCaution: none, read-only.",
                "Đọc lại máy in, job và trạng thái spooler từ Windows. Chỉ đọc, an toàn.");
            Hover(cancelBtn,
                "What it does: cancels every queued job of the selected printer.\nCaution: a job already sent to the physical printer may still print.",
                "Hủy mọi job đang chờ của máy in đã chọn. Job đã gửi tới máy in vật lý có thể vẫn in.");
            Hover(spoolerBtn,
                "What it does: stops and starts the Print Spooler service.\nCaution: affects every printer on this PC; queued jobs may be lost.",
                "Dừng và chạy lại dịch vụ Print Spooler. Ảnh hưởng mọi máy in trên máy; job đang chờ có thể mất.");
            Hover(networkBtn,
                "What it does: pings the printer host from its port and probes TCP 9100/631/515.\nCaution: USB/WSD/shared queues expose no host to probe.",
                "Ping máy in theo port và kiểm tra cổng TCP 9100/631/515. Máy in USB/WSD/chia sẻ không kiểm tra được cách này.");
            toolbar.Controls.AddRange(new Control[]
            {
                refreshBtn, defaultBtn, testBtn, cancelBtn,
                spoolerBtn, networkBtn, settingsBtn, managementBtn
            });
            root.Controls.Add(toolbar, 0, 1);

            _printerList = PanelUi.ListView(
                new[]
                {
                    L("Printer", "Máy in"), L("Default", "Mặc định"),
                    L("Status", "Trạng thái"), L("Jobs", "Job"),
                    L("Driver", "Driver"), L("Port", "Cổng"),
                    L("Location", "Vị trí")
                },
                new[] { 260, 80, 170, 60, 220, 170, 160 });
            _printerList.SelectedIndexChanged += (s, e) => LoadJobsForSelection();
            root.Controls.Add(_printerList, 0, 2);

            _jobList = PanelUi.ListView(
                new[]
                {
                    L("Job", "Job"), L("Document", "Tài liệu"),
                    L("Owner", "Người gửi"), L("Status", "Trạng thái"),
                    L("Size", "Dung lượng"), L("Submitted", "Thời gian gửi")
                },
                new[] { 70, 320, 140, 160, 110, 150 });
            root.Controls.Add(_jobList, 0, 3);

            _output = PanelUi.LogBox(L(
                "Select a printer to see its queue. " +
                "Stuck queue fix order: Cancel All Jobs first, " +
                "then Restart Spooler only if jobs remain.",
                "Chọn một máy in để xem hàng đợi. Thứ tự xử lý kẹt hàng đợi: " +
                "Hủy mọi job trước, chỉ khởi động lại Spooler khi job vẫn còn."));
            root.Controls.Add(_output, 0, 4);

            _status = PanelUi.Label(
                L("Not loaded yet. Press Refresh.", "Chưa tải. Bấm Làm mới."),
                9f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 5);
            Controls.Add(root);

            // Load once when the panel first becomes visible so opening
            // the app never pays the WMI cost up front.
            VisibleChanged += (s, e) =>
            {
                if (Visible && !_loadedOnce)
                {
                    _loadedOnce = true;
                    RefreshAll();
                }
            };
        }

        // ---------- actions ----------

        void RefreshAll()
        {
            RunBusy(L("Reading printers from Windows...", "Đang đọc máy in từ Windows..."),
                () =>
                {
                    string error;
                    List<PrinterHelper.PrinterInfo> printers =
                        PrinterHelper.GetPrinters(out error);
                    PrinterHelper.SpoolerInfo spooler = PrinterHelper.GetSpooler();
                    return new RefreshData
                    {
                        Printers = printers,
                        Spooler = spooler,
                        Error = error
                    };
                },
                data =>
                {
                    _printerList.BeginUpdate();
                    try
                    {
                        _printerList.Items.Clear();
                        foreach (PrinterHelper.PrinterInfo printer in data.Printers)
                        {
                            ListViewItem item = new ListViewItem(new[]
                            {
                                printer.Name,
                                printer.IsDefault ? L("Yes", "Có") : string.Empty,
                                printer.StatusText,
                                printer.JobCount.ToString(),
                                printer.DriverName,
                                printer.PortName,
                                printer.Location
                            });
                            item.Tag = printer;
                            _printerList.Items.Add(item);
                        }
                    }
                    finally { _printerList.EndUpdate(); }

                    _jobList.Items.Clear();
                    if (data.Error != null)
                    {
                        _status.Text = L("Could not read printers: ",
                            "Không đọc được máy in: ") + data.Error;
                        Log(_status.Text);
                    }
                    else
                    {
                        _status.Text = string.Format(
                            L("{0} printer(s). Print Spooler: {1} (start mode {2}).",
                              "{0} máy in. Print Spooler: {1} (chế độ khởi động {2})."),
                            data.Printers.Count, data.Spooler.StatusText,
                            data.Spooler.StartMode);
                    }
                    if (_printerList.Items.Count > 0)
                        _printerList.Items[0].Selected = true;
                });
        }

        void LoadJobsForSelection()
        {
            PrinterHelper.PrinterInfo printer = SelectedPrinter();
            if (printer == null || _busy) return;
            string printerName = printer.Name;
            Task.Run(() =>
            {
                string error;
                List<PrinterHelper.PrintJobInfo> jobs =
                    PrinterHelper.GetJobs(printerName, out error);
                PanelUi.Ui(this, () =>
                {
                    _jobList.BeginUpdate();
                    try
                    {
                        _jobList.Items.Clear();
                        foreach (PrinterHelper.PrintJobInfo job in jobs)
                        {
                            _jobList.Items.Add(new ListViewItem(new[]
                            {
                                job.JobId, job.Document, job.Owner,
                                job.StatusText,
                                PanelUi.FormatBytes(job.SizeBytes),
                                job.SubmittedText
                            }));
                        }
                    }
                    finally { _jobList.EndUpdate(); }
                    if (error != null)
                        Log(L("Could not read print jobs: ",
                            "Không đọc được print job: ") + error);
                });
            });
        }

        void SetDefault()
        {
            PrinterHelper.PrinterInfo printer = RequireSelection();
            if (printer == null) return;
            RunAction(() => PrinterHelper.SetDefaultPrinter(printer.Name), true);
        }

        void PrintTestPage()
        {
            PrinterHelper.PrinterInfo printer = RequireSelection();
            if (printer == null) return;
            RunAction(() => PrinterHelper.PrintTestPage(printer.Name), false);
        }

        void CancelAllJobs()
        {
            PrinterHelper.PrinterInfo printer = RequireSelection();
            if (printer == null) return;
            if (!Confirm(L(
                    "Cancel every queued job of '" + printer.Name + "'?\n\n" +
                    "A job already sent to the physical printer may still print.",
                    "Hủy mọi job đang chờ của '" + printer.Name + "'?\n\n" +
                    "Job đã gửi tới máy in vật lý có thể vẫn in.")))
                return;
            RunAction(() => PrinterHelper.CancelAllJobs(printer.Name), true);
        }

        void RestartSpooler()
        {
            if (!Confirm(L(
                    "Restart the Print Spooler service?\n\n" +
                    "This affects every printer on this PC and queued jobs may be lost.",
                    "Khởi động lại dịch vụ Print Spooler?\n\n" +
                    "Việc này ảnh hưởng mọi máy in trên máy và job đang chờ có thể mất.")))
                return;
            RunAction(PrinterHelper.RestartSpooler, true);
        }

        void TestNetwork()
        {
            PrinterHelper.PrinterInfo printer = RequireSelection();
            if (printer == null) return;
            RunAction(() => PrinterHelper.TestNetworkPrinter(printer), false);
        }

        // ---------- plumbing ----------

        sealed class RefreshData {
            public List<PrinterHelper.PrinterInfo> Printers;
            public PrinterHelper.SpoolerInfo Spooler;
            public string Error;
        }

        PrinterHelper.PrinterInfo SelectedPrinter()
        {
            if (_printerList.SelectedItems.Count == 0) return null;
            return _printerList.SelectedItems[0].Tag as PrinterHelper.PrinterInfo;
        }

        PrinterHelper.PrinterInfo RequireSelection()
        {
            PrinterHelper.PrinterInfo printer = SelectedPrinter();
            if (printer == null)
                FluentMessageBox.Show(this,
                    L("Select a printer first.", "Hãy chọn một máy in trước."),
                    L("Printer & Print Spooler", "Máy in & Print Spooler"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            return printer;
        }

        bool Confirm(string text)
        {
            return FluentMessageBox.Show(this, text,
                L("Printer & Print Spooler", "Máy in & Print Spooler"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }

        void RunAction(Func<PrinterHelper.ActionResult> action, bool refreshAfter)
        {
            RunBusy(L("Working...", "Đang xử lý..."), action, result =>
            {
                ShowResult(result);
                if (refreshAfter) RefreshAll();
                else LoadJobsForSelection();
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

        void ShowResult(PrinterHelper.ActionResult result)
        {
            if (result == null) return;
            _status.Text = result.Ok
                ? L("Done.", "Xong.")
                : L("Not completed. See details below.",
                    "Chưa hoàn thành. Xem chi tiết bên dưới.");
            Log(result.Message);
            if (!result.Ok)
                FluentMessageBox.Show(this, result.Message,
                    L("Printer & Print Spooler", "Máy in & Print Spooler"),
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
