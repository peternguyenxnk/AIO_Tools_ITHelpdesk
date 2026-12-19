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
    /// Diagnostics &amp; Snapshots tab (hosted in Reports, Alerts &amp; Audit):
    ///  1 Diagnostic Bundle — one-click redacted ZIP for a support ticket,
    ///    with an explicit include-list shown before generating.
    ///  2 Snapshots — capture named before/after state, compare two
    ///    snapshots or a snapshot vs now, export the diff. Read-only;
    ///    no restore/apply.
    /// UI only: collection in DiagnosticBundleHelper / SnapshotDiffHelper.
    /// </summary>
    public sealed class DiagnosticSnapshotPanel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        CancellationTokenSource _cts;
        bool _busy;

        CheckBox _optHealth, _optEvents, _optDevices, _optUpdate,
            _optNetwork, _optProcesses, _optSoftware;
        FluentButton _bundleBtn, _bundleCancelBtn;
        TextBox _bundleLog;

        TextBox _snapName;
        PanelUi.BufferedListView _snapList;
        FluentButton _captureBtn, _compareBtn, _compareNowBtn,
            _exportBtn, _deleteBtn, _snapCancelBtn;
        TextBox _snapLog;
        SnapshotDiffHelper.Snapshot _lastBefore, _lastAfter;
        readonly List<Control> _wrapControls = new List<Control>();
        List<SnapshotDiffHelper.DiffLine> _lastDiff;

        public DiagnosticSnapshotPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            _toolTip.InitialDelay = 450;
            _toolTip.AutoPopDelay = 12000;
            MoonTabs tabs = PanelUi.Tabs(BuildBundleTab(), BuildSnapshotTab());
            Controls.Add(tabs);
            Resize += (sender, e) => ApplyWrapWidths();
            ApplyWrapWidths();
            ApplyTheme(ThemeManager.Current);
            RefreshSnapshots();
        }

        static string L(string en, string vn) { return I18n.Pick(en, vn); }

        void Hover(Control control, string english, string vietnamese)
        {
            _toolTip.SetToolTip(control, L(english, vietnamese));
        }

        Label Explain(string text)
        {
            Label label = new Label
            {
                Text = text,
                AutoSize = true,
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Tag = "secondary",
                TextAlign = ContentAlignment.TopLeft,
                Margin = new Padding(0, Draw.SI(4), 0, Draw.SI(4))
            };
            _wrapControls.Add(label);
            return label;
        }

        // Keep long labels/checkboxes wrapped inside the visible width
        // at 100/125/150% DPI and narrow window sizes: cap their width
        // to the panel width so text wraps instead of clipping or
        // forcing horizontal scrolling.
        void ApplyWrapWidths()
        {
            int width = Math.Max(Draw.SI(240), ClientSize.Width - Draw.SI(56));
            foreach (Control control in _wrapControls)
                control.MaximumSize = new Size(width, 0);
        }

        CheckBox WrapCheck(CheckBox check)
        {
            _wrapControls.Add(check);
            return check;
        }

        // ---------------------------------------------------------- bundle

        TabPage BuildBundleTab()
        {
            TabPage page = new TabPage(I18n.T("Diagnostic Bundle"));
            TableLayoutPanel root = PanelUi.Rows(104, 0, 42, 110);
            root.Controls.Add(Explain(L(
                "One click builds a redacted ZIP (HTML summary + text sections) to attach to a " +
                "support ticket. Tick exactly what to include - nothing else is collected. " +
                "Never included: passwords, tokens, license/product keys, browser data, Wi-Fi " +
                "keys, file contents, process command lines. IPs, usernames/hostname, serials " +
                "and MACs follow your report redaction settings (masked by default). " +
                "Review the ZIP before sending it anywhere.",
                "Một cú bấm tạo ZIP đã che dữ liệu (tóm tắt HTML + mục văn bản) để đính kèm ticket " +
                "hỗ trợ. Tick đúng những gì muốn gồm - ngoài ra không thu thập gì khác. Không bao " +
                "giờ gồm: mật khẩu, token, khóa bản quyền, dữ liệu trình duyệt, khóa Wi-Fi, nội " +
                "dung file, dòng lệnh tiến trình. IP, tên người dùng/máy, số sê-ri và MAC theo " +
                "cài đặt che dữ liệu báo cáo (mặc định đã che). Hãy xem lại ZIP trước khi gửi.")), 0, 0);

            FlowLayoutPanel form = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                Margin = new Padding(0)
            };
            _optHealth = WrapCheck(PanelUi.Check(I18n.T(
                "Health summary, OS/build, CPU/RAM/disk free"), true));
            _optEvents = WrapCheck(PanelUi.Check(I18n.T(
                "Recent Event Log errors/warnings (7 days, max 100)"), true));
            _optDevices = WrapCheck(PanelUi.Check(I18n.T(
                "Problem devices / drivers"), true));
            _optUpdate = WrapCheck(PanelUi.Check(I18n.T(
                "Windows Update status / last search & install / pending reboot"), true));
            _optNetwork = WrapCheck(PanelUi.Check(I18n.T(
                "Network adapters, IP/gateway/DNS (masked per settings)"), true));
            _optProcesses = WrapCheck(PanelUi.Check(I18n.T(
                "Top 20 processes by memory (no command lines)"), true));
            _optSoftware = WrapCheck(PanelUi.Check(I18n.T(
                "Installed software names/versions + count (no license keys)"), true));
            form.Controls.AddRange(new Control[]
            {
                _optHealth, _optEvents, _optDevices, _optUpdate,
                _optNetwork, _optProcesses, _optSoftware
            });
            root.Controls.Add(form, 0, 1);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            _bundleBtn = PanelUi.Button(I18n.T("Create Diagnostic Bundle..."), 300,
                ButtonKind.Primary, CreateBundle);
            _bundleCancelBtn = PanelUi.Button(I18n.T("Cancel"), 110,
                ButtonKind.Subtle, CancelWork);
            _bundleCancelBtn.Enabled = false;
            Hover(_bundleBtn,
                "What it does: collects only the ticked sections (read-only), redacts them, " +
                "and saves a ZIP where you choose.\nCaution: review before sharing - it " +
                "describes this machine.",
                "Thu thập chỉ các mục đã tick (chỉ đọc), che dữ liệu và lưu ZIP ở nơi bạn chọn. " +
                "Xem lại trước khi chia sẻ.");
            bar.Controls.AddRange(new Control[] { _bundleBtn, _bundleCancelBtn });
            root.Controls.Add(bar, 0, 2);

            _bundleLog = PanelUi.LogBox(I18n.T(
                "Ready. The bundle is created locally; nothing is sent anywhere."));
            root.Controls.Add(_bundleLog, 0, 3);
            page.Controls.Add(root);
            return page;
        }

        void CreateBundle()
        {
            if (_busy) return;
            DiagnosticBundleHelper.BundleOptions options =
                new DiagnosticBundleHelper.BundleOptions
                {
                    Health = _optHealth.Checked,
                    EventLog = _optEvents.Checked,
                    Devices = _optDevices.Checked,
                    WindowsUpdate = _optUpdate.Checked,
                    Network = _optNetwork.Checked,
                    Processes = _optProcesses.Checked,
                    Software = _optSoftware.Checked
                };
            if (!options.Health && !options.EventLog && !options.Devices &&
                !options.WindowsUpdate && !options.Network && !options.Processes &&
                !options.Software)
            {
                _bundleLog.Text = I18n.T("Tick at least one section first.");
                return;
            }
            string zipPath;
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Title = I18n.T("Save diagnostic bundle"),
                Filter = "ZIP (*.zip)|*.zip",
                FileName = "diagnostic-bundle-" +
                    DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture) +
                    ".zip"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                zipPath = dialog.FileName;
            }
            SetBusy(true);
            _bundleLog.Text = I18n.T("Collecting diagnostics (read-only)...");
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            Task.Run(() =>
            {
                DiagnosticBundleHelper.BundleResult result =
                    DiagnosticBundleHelper.Create(zipPath, options, token,
                        text => PanelUi.Ui(this, () => _bundleLog.Text = text));
                PanelUi.Ui(this, () =>
                {
                    SetBusy(false);
                    if (result.Ok)
                    {
                        _bundleLog.Text = I18n.T("Bundle created:") + "\r\n" + zipPath +
                            "\r\n" + I18n.T("Sections:") + " " +
                            string.Join(", ", result.Sections.ToArray()) +
                            "\r\n" + I18n.T(
                                "Review it before attaching to a ticket or sending.");
                        OpenFolder(zipPath);
                    }
                    else
                    {
                        _bundleLog.Text = I18n.T("Bundle failed:") + " " + result.Error;
                    }
                });
            });
        }

        // ---------------------------------------------------------- snapshots

        TabPage BuildSnapshotTab()
        {
            TabPage page = new TabPage(I18n.T("Snapshots (before / after)"));
            TableLayoutPanel root = PanelUi.Rows(104, 42, 0, 42, 130);
            root.Controls.Add(Explain(L(
                "Capture the machine state before a fix, then compare afterwards to see exactly " +
                "what changed: health, curated services, startup entries, installed apps, disk " +
                "free space, network, toggle states. Snapshots are local JSON (no secrets, no " +
                "file contents) and capture is read-only - there is no restore/apply. " +
                "Select one snapshot and Compare with Now, or select two to compare them.",
                "Chụp trạng thái máy trước khi sửa, rồi so sánh sau đó để thấy đúng những gì đã " +
                "thay đổi: sức khỏe, dịch vụ chọn lọc, mục khởi động, ứng dụng đã cài, dung lượng " +
                "trống, mạng, trạng thái công tắc. Snapshot là JSON cục bộ (không bí mật, không " +
                "nội dung file) và chụp chỉ đọc - không có khôi phục/áp dụng. Chọn một snapshot " +
                "rồi So sánh với hiện tại, hoặc chọn hai để so sánh với nhau.")), 0, 0);

            FlowLayoutPanel nameBar = PanelUi.Toolbar();
            Label nameLabel = PanelUi.Label(I18n.T("Snapshot name:"), 9.5f,
                Typography.Weight.Regular, false);
            _snapName = new TextBox
            {
                Width = Draw.SI(280),
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(Draw.SI(4), Draw.SI(6), Draw.SI(8), Draw.SI(4)),
                Text = I18n.T("Before fix")
            };
            _captureBtn = PanelUi.Button(I18n.T("Capture Snapshot"), 210,
                ButtonKind.Primary, CaptureSnapshot);
            _snapCancelBtn = PanelUi.Button(I18n.T("Cancel"), 110,
                ButtonKind.Subtle, CancelWork);
            _snapCancelBtn.Enabled = false;
            Hover(_captureBtn,
                "What it does: records current state (read-only) under the name above.\n" +
                "Caution: none - nothing on the machine is changed.",
                "Ghi trạng thái hiện tại (chỉ đọc) với tên ở trên. Không thay đổi gì trên máy.");
            nameBar.Controls.AddRange(new Control[]
                { nameLabel, _snapName, _captureBtn, _snapCancelBtn });
            root.Controls.Add(nameBar, 0, 1);

            _snapList = PanelUi.ListView(
                new[]
                {
                    I18n.T("Snapshot"), I18n.T("Captured (local)"), I18n.T("Size")
                },
                new[] { 360, 200, 120 });
            _snapList.MultiSelect = true;
            root.Controls.Add(_snapList, 0, 2);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            _compareNowBtn = PanelUi.Button(I18n.T("Compare with Now"), 210,
                ButtonKind.Primary, () => Compare(false));
            _compareBtn = PanelUi.Button(I18n.T("Compare Selected Two"), 240,
                ButtonKind.Standard, () => Compare(true));
            _exportBtn = PanelUi.Button(I18n.T("Export Diff..."), 170,
                ButtonKind.Standard, ExportDiff);
            _exportBtn.Enabled = false;
            _deleteBtn = PanelUi.Button(I18n.T("Delete Snapshot"), 200,
                ButtonKind.Subtle, DeleteSnapshot);
            Hover(_deleteBtn,
                "What it does: deletes the selected snapshot file(s) after confirmation.\n" +
                "Caution: the machine itself is not changed; only the record is removed.",
                "Xóa file snapshot đã chọn sau khi xác nhận. Máy không bị thay đổi.");
            bar.Controls.AddRange(new Control[]
                { _compareNowBtn, _compareBtn, _exportBtn, _deleteBtn });
            root.Controls.Add(bar, 0, 3);

            _snapLog = PanelUi.LogBox(I18n.T(
                "No snapshot captured yet. Capture one before a fix, then compare after."));
            root.Controls.Add(_snapLog, 0, 4);
            page.Controls.Add(root);
            return page;
        }

        void RefreshSnapshots()
        {
            if (_snapList == null) return;
            List<SnapshotDiffHelper.SnapshotFile> files = SnapshotDiffHelper.List();
            PanelUi.Ui(this, () =>
            {
                _snapList.BeginUpdate();
                _snapList.Items.Clear();
                foreach (SnapshotDiffHelper.SnapshotFile f in files)
                {
                    ListViewItem item = new ListViewItem(new[]
                    {
                        f.Name,
                        f.CreatedLocal,
                        PanelUi.FormatBytes(f.SizeBytes)
                    });
                    item.Tag = f;
                    _snapList.Items.Add(item);
                }
                _snapList.EndUpdate();
            });
        }

        List<SnapshotDiffHelper.SnapshotFile> SelectedSnapshots()
        {
            List<SnapshotDiffHelper.SnapshotFile> selected =
                new List<SnapshotDiffHelper.SnapshotFile>();
            foreach (ListViewItem item in _snapList.SelectedItems)
            {
                SnapshotDiffHelper.SnapshotFile f =
                    item.Tag as SnapshotDiffHelper.SnapshotFile;
                if (f != null) selected.Add(f);
            }
            return selected;
        }

        void CaptureSnapshot()
        {
            if (_busy) return;
            string name = _snapName.Text.Trim();
            SetBusy(true);
            _snapLog.Text = I18n.T("Capturing snapshot (read-only)...");
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            Task.Run(() =>
            {
                string message;
                try
                {
                    SnapshotDiffHelper.Snapshot snap = SnapshotDiffHelper.Capture(
                        name, token,
                        text => PanelUi.Ui(this, () => _snapLog.Text = text));
                    string error;
                    string path = SnapshotDiffHelper.Save(snap, out error);
                    message = path != null
                        ? I18n.T("Snapshot captured:") + " " + snap.Name +
                          "\r\n" + path
                        : I18n.T("Snapshot failed:") + " " + error;
                }
                catch (OperationCanceledException)
                {
                    message = I18n.T("Cancelled.");
                }
                catch (Exception ex)
                {
                    message = I18n.T("Snapshot failed:") + " " +
                        ex.GetType().Name + ": " + ex.Message;
                }
                PanelUi.Ui(this, () =>
                {
                    SetBusy(false);
                    _snapLog.Text = message;
                    RefreshSnapshots();
                });
            });
        }

        void Compare(bool twoSelected)
        {
            if (_busy) return;
            List<SnapshotDiffHelper.SnapshotFile> selected = SelectedSnapshots();
            if (twoSelected && selected.Count != 2)
            {
                _snapLog.Text = I18n.T(
                    "Select exactly two snapshots (Ctrl+click), older first is not required.");
                return;
            }
            if (!twoSelected && selected.Count != 1)
            {
                _snapLog.Text = I18n.T("Select one snapshot to compare with now.");
                return;
            }
            SetBusy(true);
            _snapLog.Text = I18n.T("Comparing...");
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            Task.Run(() =>
            {
                string message;
                try
                {
                    SnapshotDiffHelper.Snapshot before, after;
                    if (twoSelected)
                    {
                        SnapshotDiffHelper.Snapshot a =
                            SnapshotDiffHelper.Load(selected[0].Path);
                        SnapshotDiffHelper.Snapshot b =
                            SnapshotDiffHelper.Load(selected[1].Path);
                        if (a == null || b == null)
                            throw new InvalidOperationException(
                                "A selected snapshot could not be read.");
                        // Older first, regardless of click order.
                        if (string.Compare(a.CreatedLocal, b.CreatedLocal,
                                StringComparison.Ordinal) <= 0)
                        { before = a; after = b; }
                        else { before = b; after = a; }
                    }
                    else
                    {
                        before = SnapshotDiffHelper.Load(selected[0].Path);
                        if (before == null)
                            throw new InvalidOperationException(
                                "The selected snapshot could not be read.");
                        after = SnapshotDiffHelper.Capture(
                            I18n.T("Now"), token,
                            text => PanelUi.Ui(this, () => _snapLog.Text = text));
                    }
                    List<SnapshotDiffHelper.DiffLine> diff =
                        SnapshotDiffHelper.Diff(before, after);
                    _lastBefore = before;
                    _lastAfter = after;
                    _lastDiff = diff;
                    message = SnapshotDiffHelper.DiffText(before, after, diff);
                }
                catch (OperationCanceledException)
                {
                    message = I18n.T("Cancelled.");
                }
                catch (Exception ex)
                {
                    message = I18n.T("Compare failed:") + " " + ex.Message;
                }
                PanelUi.Ui(this, () =>
                {
                    SetBusy(false);
                    _snapLog.Text = message;
                    _exportBtn.Enabled = _lastDiff != null;
                });
            });
        }

        void ExportDiff()
        {
            if (_lastBefore == null || _lastAfter == null || _lastDiff == null)
            {
                _snapLog.Text = I18n.T("Run a comparison first.");
                return;
            }
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Title = I18n.T("Export snapshot diff"),
                Filter = "HTML (*.html)|*.html|Text (*.txt)|*.txt",
                FileName = "snapshot-diff-" +
                    DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture) +
                    ".html"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string content = dialog.FileName.EndsWith(".txt",
                            StringComparison.OrdinalIgnoreCase)
                        ? SnapshotDiffHelper.DiffText(_lastBefore, _lastAfter, _lastDiff)
                        : SnapshotDiffHelper.DiffHtml(_lastBefore, _lastAfter, _lastDiff);
                    File.WriteAllText(dialog.FileName, content, new UTF8Encoding(false));
                    _snapLog.Text = I18n.T("Diff exported:") + "\r\n" + dialog.FileName;
                    OpenFolder(dialog.FileName);
                }
                catch (Exception ex)
                {
                    _snapLog.Text = I18n.T("Export failed:") + " " + ex.Message;
                }
            }
        }

        void DeleteSnapshot()
        {
            if (_busy) return;
            List<SnapshotDiffHelper.SnapshotFile> selected = SelectedSnapshots();
            if (selected.Count == 0)
            {
                _snapLog.Text = I18n.T("Select snapshot(s) to delete first.");
                return;
            }
            DialogResult answer = MessageBox.Show(this,
                I18n.T("Delete the selected snapshot record(s)? The machine itself is not changed."),
                I18n.T("Delete Snapshot"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes) return;
            int deleted = 0;
            string lastError = string.Empty;
            foreach (SnapshotDiffHelper.SnapshotFile f in selected)
            {
                string error;
                if (SnapshotDiffHelper.Delete(f.Path, out error)) deleted++;
                else lastError = error;
            }
            _snapLog.Text = I18n.T("Deleted snapshot(s):") + " " + deleted +
                (lastError.Length > 0 ? "\r\n" + lastError : string.Empty);
            RefreshSnapshots();
        }

        // ---------------------------------------------------------- shared

        void SetBusy(bool busy)
        {
            _busy = busy;
            PanelUi.Ui(this, () =>
            {
                if (_bundleBtn != null) _bundleBtn.Enabled = !busy;
                if (_bundleCancelBtn != null) _bundleCancelBtn.Enabled = busy;
                if (_captureBtn != null) _captureBtn.Enabled = !busy;
                if (_snapCancelBtn != null) _snapCancelBtn.Enabled = busy;
                if (_compareBtn != null) _compareBtn.Enabled = !busy;
                if (_compareNowBtn != null) _compareNowBtn.Enabled = !busy;
                if (_deleteBtn != null) _deleteBtn.Enabled = !busy;
            });
        }

        void CancelWork()
        {
            if (_cts != null) _cts.Cancel();
        }

        static void OpenFolder(string filePath)
        {
            try
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(filePath));
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    Process.Start("explorer.exe", "\"" + dir + "\"");
            }
            catch { }
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }
    }
}
