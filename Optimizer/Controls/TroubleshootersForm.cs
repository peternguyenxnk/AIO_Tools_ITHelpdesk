using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Printer / Windows Update troubleshooters + BSOD minidump
    /// viewer, opened from Playbooks. Layout: tabbed, every tab is
    /// header (auto-height) -> wrapping toolbar -> list (fills) ->
    /// detail log -> status, all through PanelUi so text wraps and
    /// buttons measure their labels at any DPI; nothing overlaps
    /// at narrow widths (toolbar wraps, list columns scroll).
    /// Read-only checks first; fixes ask for confirmation and are
    /// audit-logged. Minidump tab is read-only triage.
    /// </summary>
    public sealed class TroubleshootersForm : Form {
        readonly ToolTip _toolTip = new ToolTip();
        bool _busy;

        PanelUi.BufferedListView _printerList;
        PanelUi.BufferedListView _updateList;
        PanelUi.BufferedListView _dumpList;
        TextBox _printerLog;
        TextBox _updateLog;
        TextBox _dumpLog;
        Label _printerStatus;
        Label _updateStatus;
        Label _dumpStatus;
        List<TroubleshooterHelper.DumpInfo> _dumps =
            new List<TroubleshooterHelper.DumpInfo>();

        public TroubleshootersForm(int startTab)
        {
            Text = I18n.T("Troubleshooters");
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(Draw.SI(720), Draw.SI(520));
            Size = new Size(Draw.SI(980), Draw.SI(680));
            DoubleBuffered = true;
            _toolTip.InitialDelay = 450;
            _toolTip.AutoPopDelay = 12000;

            MoonTabs tabs = PanelUi.Tabs(
                BuildPrinterTab(), BuildUpdateTab(), BuildDumpTab());
            tabs.SelectedIndex = Math.Max(0, Math.Min(2, startTab));
            Controls.Add(tabs);
            PanelUi.ApplyTheme(this, ThemeManager.Current);
        }

        static string L(string en, string vn) { return I18n.Pick(en, vn); }

        void Hover(Control c, string en, string vn)
        {
            _toolTip.SetToolTip(c, L(en, vn));
        }

        TabPage Page(string title)
        {
            return new TabPage(I18n.T(title)) { Padding = new Padding(Draw.SI(10)) };
        }

        TableLayoutPanel Root(string category, string title, string subtitle,
            FlowLayoutPanel bar, PanelUi.BufferedListView list,
            TextBox log, Label status)
        {
            TableLayoutPanel root = PanelUi.Rows(74, 42, 0, 150, 30);
            root.Controls.Add(PanelUi.Header(category, title, subtitle), 0, 0);
            root.Controls.Add(bar, 0, 1);
            root.Controls.Add(list, 0, 2);
            root.Controls.Add(log, 0, 3);
            root.Controls.Add(status, 0, 4);
            return root;
        }

        PanelUi.BufferedListView CheckList()
        {
            return PanelUi.ListView(
                new[] { I18n.T("Check"), I18n.T("Result"), I18n.T("Detail") },
                new[] { 300, 260, 560 });
        }

        void FillChecks(PanelUi.BufferedListView list,
            List<TroubleshooterHelper.CheckLine> lines)
        {
            PanelUi.Ui(this, () =>
            {
                list.BeginUpdate();
                list.Items.Clear();
                foreach (TroubleshooterHelper.CheckLine line in lines)
                {
                    ListViewItem item = new ListViewItem(new[]
                        { line.Item, line.Result, line.Detail });
                    item.ToolTipText = line.Detail;
                    list.Items.Add(item);
                }
                list.EndUpdate();
            });
        }

        void RunAsync(Label status, string working, Func<string> work,
            Action after)
        {
            if (_busy) return;
            _busy = true;
            status.Text = working;
            Task.Run(() =>
            {
                string result;
                try { result = work(); }
                catch (Exception ex) { result = "Failed: " + ex.Message; }
                PanelUi.Ui(this, () =>
                {
                    _busy = false;
                    if (IsDisposed) return;
                    status.Text = result;
                    if (after != null) after();
                });
            });
        }

        bool Confirm(string en, string vn, string titleEn, string titleVn)
        {
            return FluentMessageBox.Show(this, L(en, vn), L(titleEn, titleVn),
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }

        // ---------------- Printer tab ----------------
        TabPage BuildPrinterTab()
        {
            TabPage page = Page("Printer");
            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton check = PanelUi.Button(I18n.T("Run checks (read-only)"),
                220, ButtonKind.Primary, () => RunAsync(_printerStatus,
                    I18n.T("Checking printer..."),
                    () =>
                    {
                        FillChecks(_printerList, TroubleshooterHelper.PrinterChecks());
                        return I18n.T("Printer checks done (read-only).");
                    }, null));
            FluentButton clear = PanelUi.Button(I18n.T("Clear print queue"),
                180, ButtonKind.Standard, ClearQueue);
            FluentButton restart = PanelUi.Button(I18n.T("Restart spooler"),
                170, ButtonKind.Standard, RestartSpooler);
            FluentButton test = PanelUi.Button(I18n.T("Print test page"),
                170, ButtonKind.Standard, TestPage);
            Hover(clear,
                "Stops the spooler, deletes stuck spool files, restarts the spooler. Queued jobs are lost.",
                "Dừng spooler, xóa file in bị kẹt, khởi động lại spooler. Lệnh in đang chờ sẽ mất.");
            Hover(restart,
                "Restarts the Print Spooler service. Jobs in progress may be interrupted.",
                "Khởi động lại dịch vụ Print Spooler. Lệnh in đang chạy có thể bị gián đoạn.");
            bar.Controls.AddRange(new Control[] { check, clear, restart, test });
            _printerList = CheckList();
            _printerLog = PanelUi.LogBox(L(
                "Read-only checks first. Fixes ask for confirmation; clearing the queue discards waiting jobs.",
                "Kiểm tra chỉ đọc trước. Sửa chữa sẽ hỏi xác nhận; xóa hàng đợi sẽ bỏ các lệnh in đang chờ."));
            _printerStatus = PanelUi.Label(I18n.T("Ready."), 9f,
                Typography.Weight.Regular, true);
            page.Controls.Add(Root(
                L("TROUBLESHOOTER", "KHẮC PHỤC SỰ CỐ"),
                L("Printer troubleshooter", "Khắc phục máy in"),
                L("Spooler, default printer, offline state and stuck queue - checks first, confirmed fixes after.",
                  "Spooler, máy in mặc định, trạng thái offline và hàng đợi kẹt - kiểm tra trước, sửa có xác nhận sau."),
                bar, _printerList, _printerLog, _printerStatus));
            return page;
        }

        void ClearQueue()
        {
            if (!Confirm(
                "Clear the print queue?\r\n\r\nThe spooler stops, stuck spool files are deleted, then the spooler restarts. Waiting print jobs are lost and cannot be recovered.",
                "Xóa hàng đợi in?\r\n\r\nSpooler sẽ dừng, file in bị kẹt bị xóa, rồi spooler khởi động lại. Lệnh in đang chờ sẽ mất và không khôi phục được.",
                "Clear print queue", "Xóa hàng đợi in")) return;
            RunAsync(_printerStatus, I18n.T("Clearing print queue..."), () =>
            {
                string msg;
                bool ok = TroubleshooterHelper.ClearPrintQueue(out msg);
                AuditChainHelper.Append("PrinterQueueCleared", msg);
                PanelUi.AppendLog(_printerLog, msg);
                FillChecks(_printerList, TroubleshooterHelper.PrinterChecks());
                return ok ? I18n.T("Print queue cleared.") : msg;
            }, null);
        }

        void RestartSpooler()
        {
            if (!Confirm(
                "Restart the Print Spooler service?\r\n\r\nJobs currently printing may be interrupted.",
                "Khởi động lại dịch vụ Print Spooler?\r\n\r\nLệnh in đang chạy có thể bị gián đoạn.",
                "Restart spooler", "Khởi động lại spooler")) return;
            RunAsync(_printerStatus, I18n.T("Restarting spooler..."), () =>
            {
                string msg;
                bool ok = TroubleshooterHelper.RestartSpooler(out msg);
                AuditChainHelper.Append("PrinterSpoolerRestarted", msg);
                PanelUi.AppendLog(_printerLog, msg);
                FillChecks(_printerList, TroubleshooterHelper.PrinterChecks());
                return ok ? I18n.T("Spooler restarted.") : msg;
            }, null);
        }

        void TestPage()
        {
            RunAsync(_printerStatus, I18n.T("Sending test page..."), () =>
            {
                string msg;
                TroubleshooterHelper.PrintTestPage(null, out msg);
                AuditChainHelper.Append("PrinterTestPage", msg);
                PanelUi.AppendLog(_printerLog, msg);
                return msg;
            }, null);
        }

        // ---------------- Windows Update tab ----------------
        TabPage BuildUpdateTab()
        {
            TabPage page = Page("Windows Update");
            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton check = PanelUi.Button(I18n.T("Run checks (read-only)"),
                220, ButtonKind.Primary, () => RunAsync(_updateStatus,
                    I18n.T("Checking Windows Update..."),
                    () =>
                    {
                        FillChecks(_updateList, TroubleshooterHelper.UpdateChecks());
                        return I18n.T("Windows Update checks done (read-only).");
                    }, null));
            FluentButton reset = PanelUi.Button(I18n.T("Reset update cache"),
                200, ButtonKind.Standard, ResetCache);
            FluentButton scan = PanelUi.Button(I18n.T("Check for updates now"),
                220, ButtonKind.Standard, ScanNow);
            Hover(reset,
                "Stops update services and renames SoftwareDistribution (reversible), then restarts services. Consider a restore point first.",
                "Dừng dịch vụ cập nhật và đổi tên SoftwareDistribution (hoàn tác được), rồi khởi động lại dịch vụ. Cân nhắc tạo điểm khôi phục trước.");
            bar.Controls.AddRange(new Control[] { check, reset, scan });
            _updateList = CheckList();
            _updateLog = PanelUi.LogBox(L(
                "Read-only checks first. Resetting the cache renames it instead of deleting, so it can be undone.",
                "Kiểm tra chỉ đọc trước. Đặt lại bộ nhớ đệm bằng cách đổi tên thay vì xóa, nên hoàn tác được."));
            _updateStatus = PanelUi.Label(I18n.T("Ready."), 9f,
                Typography.Weight.Regular, true);
            page.Controls.Add(Root(
                L("TROUBLESHOOTER", "KHẮC PHỤC SỰ CỐ"),
                L("Windows Update troubleshooter", "Khắc phục Windows Update"),
                L("Services, pending reboot, free space and cache - checks first, confirmed fixes after.",
                  "Dịch vụ, chờ khởi động lại, dung lượng trống và bộ nhớ đệm - kiểm tra trước, sửa có xác nhận sau."),
                bar, _updateList, _updateLog, _updateStatus));
            return page;
        }

        void ResetCache()
        {
            if (!Confirm(
                "Reset the Windows Update cache?\r\n\r\nUpdate services stop, SoftwareDistribution is renamed (not deleted, so this is reversible), then services restart. A restore point first is recommended (History & Recovery).",
                "Đặt lại bộ nhớ đệm Windows Update?\r\n\r\nDịch vụ cập nhật sẽ dừng, SoftwareDistribution được đổi tên (không xóa, hoàn tác được), rồi dịch vụ khởi động lại. Khuyên tạo điểm khôi phục trước (Lịch sử & Khôi phục).",
                "Reset update cache", "Đặt lại bộ nhớ đệm cập nhật")) return;
            RunAsync(_updateStatus, I18n.T("Resetting update cache..."), () =>
            {
                string msg;
                bool ok = TroubleshooterHelper.ResetUpdateCache(out msg);
                AuditChainHelper.Append("UpdateCacheReset", msg);
                PanelUi.AppendLog(_updateLog, msg);
                FillChecks(_updateList, TroubleshooterHelper.UpdateChecks());
                return ok ? I18n.T("Update cache reset (renamed, reversible).") : msg;
            }, null);
        }

        void ScanNow()
        {
            RunAsync(_updateStatus, I18n.T("Requesting update scan..."), () =>
            {
                string msg;
                TroubleshooterHelper.TriggerUpdateCheck(out msg);
                AuditChainHelper.Append("UpdateScanRequested", msg);
                PanelUi.AppendLog(_updateLog, msg);
                return msg;
            }, null);
        }

        // ---------------- BSOD tab ----------------
        TabPage BuildDumpTab()
        {
            TabPage page = Page("Crash dumps (BSOD)");
            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton refresh = PanelUi.Button(I18n.T("List crash dumps"),
                190, ButtonKind.Primary, RefreshDumps);
            FluentButton copy = PanelUi.Button(I18n.T("Copy dump path"),
                170, ButtonKind.Standard, CopyDumpPath);
            FluentButton open = PanelUi.Button(I18n.T("Open dump folder"),
                190, ButtonKind.Standard, OpenDumpFolder);
            FluentButton export = PanelUi.Button(I18n.T("Export summary..."),
                190, ButtonKind.Standard, ExportSummary);
            bar.Controls.AddRange(new Control[] { refresh, copy, open, export });
            _dumpList = PanelUi.ListView(
                new[] { I18n.T("Crash dump"), I18n.T("When"), I18n.T("Size"),
                        I18n.T("Bugcheck"), I18n.T("Name") },
                new[] { 260, 170, 110, 130, 420 });
            _dumpList.SelectedIndexChanged += (s, e) => ShowDumpDetail();
            _dumpLog = PanelUi.LogBox(L(
                "Read-only triage of C:\\Windows\\Minidump and MEMORY.DMP. This explains the bugcheck; it does not prove the root cause - WinDbg !analyze is authoritative.",
                "Phân tích chỉ đọc C:\\Windows\\Minidump và MEMORY.DMP. Phần này giải thích mã lỗi; không chứng minh nguyên nhân gốc - WinDbg !analyze mới là chuẩn."));
            _dumpStatus = PanelUi.Label(I18n.T("Ready."), 9f,
                Typography.Weight.Regular, true);
            page.Controls.Add(Root(
                L("DIAGNOSTICS", "CHẨN ĐOÁN"),
                L("Crash dump analysis (BSOD)", "Phân tích crash dump (màn hình xanh)"),
                L("Bugcheck code, plain-language meaning and next steps - read-only, no certain root-cause claims.",
                  "Mã bugcheck, ý nghĩa dễ hiểu và bước tiếp theo - chỉ đọc, không khẳng định chắc nguyên nhân."),
                bar, _dumpList, _dumpLog, _dumpStatus));
            return page;
        }

        void RefreshDumps()
        {
            RunAsync(_dumpStatus, I18n.T("Reading crash dumps..."), () =>
            {
                _dumps = TroubleshooterHelper.ListDumps();
                PanelUi.Ui(this, () =>
                {
                    _dumpList.BeginUpdate();
                    _dumpList.Items.Clear();
                    foreach (TroubleshooterHelper.DumpInfo d in _dumps)
                    {
                        ListViewItem item = new ListViewItem(new[]
                        {
                            Path.GetFileName(d.Path),
                            d.Modified.ToString("yyyy-MM-dd HH:mm"),
                            PanelUi.FormatBytes(d.Size),
                            d.BugCheck.Length > 0 ? d.BugCheck : "unknown",
                            d.BugCheckName
                        });
                        item.Tag = d;
                        item.ToolTipText = d.Path;
                        _dumpList.Items.Add(item);
                    }
                    _dumpList.EndUpdate();
                    if (_dumpList.Items.Count > 0)
                        _dumpList.Items[0].Selected = true;
                });
                AuditChainHelper.Append("CrashDumpsListed",
                    _dumps.Count + " dump(s) listed (read-only).");
                return _dumps.Count == 0
                    ? I18n.T("No crash dumps found.")
                    : _dumps.Count + " " + I18n.T("crash dump(s) found.");
            }, null);
        }

        TroubleshooterHelper.DumpInfo SelectedDump()
        {
            if (_dumpList.SelectedItems.Count != 1) return null;
            return _dumpList.SelectedItems[0].Tag as TroubleshooterHelper.DumpInfo;
        }

        void ShowDumpDetail()
        {
            TroubleshooterHelper.DumpInfo d = SelectedDump();
            if (d == null) return;
            _dumpLog.Text = TroubleshooterHelper.DumpSummary(d);
        }

        void CopyDumpPath()
        {
            TroubleshooterHelper.DumpInfo d = SelectedDump();
            if (d == null) { _dumpStatus.Text = I18n.T("Select a crash dump first."); return; }
            try { Clipboard.SetText(d.Path); _dumpStatus.Text = I18n.T("Dump path copied."); }
            catch (Exception ex) { _dumpStatus.Text = ex.Message; }
        }

        void OpenDumpFolder()
        {
            TroubleshooterHelper.DumpInfo d = SelectedDump();
            string folder = d != null ? Path.GetDirectoryName(d.Path)
                : Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.Windows), "Minidump");
            try
            {
                System.Diagnostics.Process.Start("explorer.exe",
                    d != null ? "/select,\"" + d.Path + "\"" : "\"" + folder + "\"");
            }
            catch (Exception ex) { _dumpStatus.Text = ex.Message; }
        }

        void ExportSummary()
        {
            TroubleshooterHelper.DumpInfo d = SelectedDump();
            if (d == null) { _dumpStatus.Text = I18n.T("Select a crash dump first."); return; }
            using (SaveFileDialog dlg = new SaveFileDialog
            {
                Filter = "Text (*.txt)|*.txt",
                FileName = Path.GetFileNameWithoutExtension(d.Path) + "-summary.txt"
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(dlg.FileName,
                        TroubleshooterHelper.DumpSummary(d));
                    _dumpStatus.Text = I18n.T("Summary exported.");
                    AuditChainHelper.Append("CrashDumpSummaryExported", d.Path);
                }
                catch (Exception ex) { _dumpStatus.Text = ex.Message; }
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            PanelUi.AuditGeometry(this, "Troubleshooters");
        }
    }
}
