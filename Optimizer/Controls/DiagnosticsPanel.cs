using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// DiagnosticsPanel — Hardware / Core Diagnostics category.
    /// Tabs classify the tests so a technician can jump straight to the failing subsystem:
    ///  1 Quick Test (all subsystems, short) · 2 CPU &amp; RAM Stress ·
    ///  3 Disk &amp; SMART · 4 Network &amp; Battery.
    /// Results land in one shared, classified results table. UI only: every test lives in
    /// HardwareDiagnosticsHelper and is bounded + cancellable.
    /// </summary>
    public sealed class DiagnosticsPanel : UserControl, IThemeable {
        MoonTabs _tabs;
        PanelUi.BufferedListView _lvResults;
        TextBox _log;
        Label _status;
        FluentButton _cancelBtn;
        CancellationTokenSource _cancellation;
        bool _running;

        // Stress tab inputs
        ComboBox _stressDurationCombo;
        NumericUpDown _ramSizeNum;

        // Disk tab inputs
        TextBox _diskFolderBox;
        NumericUpDown _diskSizeNum;

        readonly List<HardwareDiagnosticsHelper.DiagnosticResult> _results =
            new List<HardwareDiagnosticsHelper.DiagnosticResult>();

        public DiagnosticsPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            BuildUi();
            ApplyTheme(ThemeManager.Current);
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));
            TableLayoutPanel root = PanelUi.Rows(64, 0, 34, 0, 84);
            root.Controls.Add(PanelUi.Header(
                "HARDWARE / CORE DIAGNOSTICS",
                "Core Hardware Diagnostics",
                "Quick and stress tests for CPU, RAM, disk SMART + speed, network latency and laptop battery wear."), 0, 0);

            _tabs = PanelUi.Tabs(BuildQuickTab(), BuildStressTab(), BuildDiskTab(), BuildNetworkBatteryTab());
            root.Controls.Add(_tabs, 0, 1);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            _cancelBtn = PanelUi.Button("Cancel Running Test", 170, ButtonKind.Standard, CancelRunning);
            _cancelBtn.Enabled = false;
            bar.Controls.AddRange(new Control[]
            {
                _cancelBtn,
                PanelUi.Button("Export Results CSV…", 175, ButtonKind.Standard, ExportCsv),
                PanelUi.Button("Clear Results", 125, ButtonKind.Subtle, ClearResults)
            });
            root.Controls.Add(bar, 0, 2);

            _lvResults = PanelUi.ListView(
                new[] { "Category", "Test", "Status", "Metric", "Detail" },
                new[] { 110, 220, 90, 210, 560 });
            root.Controls.Add(_lvResults, 0, 3);

            TableLayoutPanel logArea = PanelUi.Rows(56, 28);
            _log = PanelUi.LogBox(
                "Start with Quick Test for a 1-minute health sweep. Stress tests load the machine on purpose — " +
                "run them only when the user is not working, and watch temperatures on laptops.");
            _status = PanelUi.Label("Ready.", 9f, Typography.Weight.Regular, true);
            logArea.Controls.Add(_log, 0, 0);
            logArea.Controls.Add(_status, 0, 1);
            root.Controls.Add(logArea, 0, 4);

            Controls.Add(root);
        }

        TabPage BuildQuickTab()
        {
            TabPage page = new TabPage("1 · Quick Test");
            TableLayoutPanel root = PanelUi.Rows(28, 40, 0);
            root.Controls.Add(PanelUi.Label(
                "One sweep across every subsystem: CPU compute, RAM pattern, disk SMART + speed, network latency, battery wear.",
                9.5f, Typography.Weight.Regular, true), 0, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Button("Run Quick Test (All Subsystems)", 270, ButtonKind.Primary, RunQuickTest)
            });
            root.Controls.Add(bar, 0, 1);
            page.Controls.Add(root);
            return page;
        }

        TabPage BuildStressTab()
        {
            TabPage page = new TabPage("2 · CPU & RAM Stress");
            TableLayoutPanel root = PanelUi.Rows(28, 40, 0);
            root.Controls.Add(PanelUi.Label(
                "Sustained load with result verification. A verified pass under stress is strong evidence the CPU/RAM path is stable.",
                9.5f, Typography.Weight.Regular, true), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            _stressDurationCombo = PanelUi.Combo(new[] { "30 seconds", "60 seconds", "120 seconds" }, 1, 130);
            _ramSizeNum = MakeNumeric(256, 8192, 1024);
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Label("CPU stress", 9.5f, Typography.Weight.Regular, true), _stressDurationCombo,
                PanelUi.Button("Run CPU Stress", 145, ButtonKind.Primary, RunCpuStress),
                PanelUi.Label("RAM test MB", 9.5f, Typography.Weight.Regular, true), _ramSizeNum,
                PanelUi.Button("Run RAM Test", 135, ButtonKind.Primary, RunRamTest)
            });
            root.Controls.Add(bar, 0, 1);
            page.Controls.Add(root);
            return page;
        }

        TabPage BuildDiskTab()
        {
            TabPage page = new TabPage("3 · Disk & SMART");
            TableLayoutPanel root = PanelUi.Rows(28, 40, 0);
            root.Controls.Add(PanelUi.Label(
                "SMART/health is read-only WMI. The speed test writes one temp file in the chosen folder, verifies it, then deletes it.",
                9.5f, Typography.Weight.Regular, true), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            _diskFolderBox = new TextBox
            {
                Text = Path.GetTempPath(),
                Width = Draw.SI(300),
                Font = Typography.GetMono(9f, FontStyle.Regular),
                Margin = new Padding(0, Draw.SI(3), Draw.SI(8), Draw.SI(4))
            };
            _diskSizeNum = MakeNumeric(16, 2048, 256);
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Button("Check SMART / Health", 185, ButtonKind.Primary, RunDiskSmart),
                PanelUi.Label("Test folder", 9.5f, Typography.Weight.Regular, true), _diskFolderBox,
                PanelUi.Button("Browse…", 90, ButtonKind.Standard, BrowseDiskFolder),
                PanelUi.Label("Size MB", 9.5f, Typography.Weight.Regular, true), _diskSizeNum,
                PanelUi.Button("Run Speed Test", 145, ButtonKind.Primary, RunDiskSpeed)
            });
            root.Controls.Add(bar, 0, 1);
            page.Controls.Add(root);
            return page;
        }

        TabPage BuildNetworkBatteryTab()
        {
            TabPage page = new TabPage("4 · Network & Battery");
            TableLayoutPanel root = PanelUi.Rows(28, 40, 0);
            root.Controls.Add(PanelUi.Label(
                "Gateway + internet latency and DNS timing separate local NIC faults from WAN/DNS faults. Battery wear compares design vs full-charge capacity.",
                9.5f, Typography.Weight.Regular, true), 0, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Button("Run Network Latency Test", 225, ButtonKind.Primary, RunNetwork),
                PanelUi.Button("Check Battery Wear", 175, ButtonKind.Primary, RunBattery)
            });
            root.Controls.Add(bar, 0, 1);
            page.Controls.Add(root);
            return page;
        }

        static NumericUpDown MakeNumeric(int min, int max, int value)
        {
            return new NumericUpDown
            {
                Minimum = min,
                Maximum = max,
                Value = value,
                Width = Draw.SI(84),
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(12), Draw.SI(4))
            };
        }

        // ------------------------------------------------------------------ test runners

        void RunQuickTest()
        {
            string diskFolder = _diskFolderBox.Text;
            RunSuite("Quick Test", token =>
            {
                List<HardwareDiagnosticsHelper.DiagnosticResult> results =
                    new List<HardwareDiagnosticsHelper.DiagnosticResult>();
                results.Add(HardwareDiagnosticsHelper.CpuTest(3, Environment.ProcessorCount, token));
                results.Add(HardwareDiagnosticsHelper.RamTest(512, 1, token));
                results.AddRange(HardwareDiagnosticsHelper.DiskSmart());
                results.Add(HardwareDiagnosticsHelper.DiskSpeed(diskFolder, 128, token));
                results.AddRange(HardwareDiagnosticsHelper.NetworkLatency(token));
                results.AddRange(HardwareDiagnosticsHelper.BatteryHealth());
                return results;
            });
        }

        void RunCpuStress()
        {
            int seconds = _stressDurationCombo.SelectedIndex == 0 ? 30
                : _stressDurationCombo.SelectedIndex == 2 ? 120 : 60;
            if (MessageBox.Show(this,
                "CPU stress will load all " + Environment.ProcessorCount + " logical processors for " +
                seconds + " seconds. Fans will spin up; on a laptop keep it plugged in and ventilated.\n\nContinue?",
                "CPU Stress Test", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            RunSuite("CPU Stress", token => new List<HardwareDiagnosticsHelper.DiagnosticResult>
            {
                HardwareDiagnosticsHelper.CpuTest(seconds, Environment.ProcessorCount, token)
            });
        }

        void RunRamTest()
        {
            int megabytes = (int)_ramSizeNum.Value;
            RunSuite("RAM Test", token => new List<HardwareDiagnosticsHelper.DiagnosticResult>
            {
                HardwareDiagnosticsHelper.RamTest(megabytes, 2, token)
            });
        }

        void RunDiskSmart()
        {
            RunSuite("Disk SMART / Health", token => HardwareDiagnosticsHelper.DiskSmart());
        }

        void RunDiskSpeed()
        {
            string folder = _diskFolderBox.Text;
            int megabytes = (int)_diskSizeNum.Value;
            RunSuite("Disk Speed", token => new List<HardwareDiagnosticsHelper.DiagnosticResult>
            {
                HardwareDiagnosticsHelper.DiskSpeed(folder, megabytes, token)
            });
        }

        void RunNetwork()
        {
            RunSuite("Network Latency", token => HardwareDiagnosticsHelper.NetworkLatency(token));
        }

        void RunBattery()
        {
            RunSuite("Battery Wear", token => HardwareDiagnosticsHelper.BatteryHealth());
        }

        void BrowseDiskFolder()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog
            {
                Description = "Folder for the disk speed test temp file (choose the drive you want to measure)"
            })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    _diskFolderBox.Text = dialog.SelectedPath;
            }
        }

        /// <summary>Runs one suite off the UI thread; only one suite at a time, always cancellable.</summary>
        void RunSuite(string suiteName,
            Func<CancellationToken, List<HardwareDiagnosticsHelper.DiagnosticResult>> work)
        {
            if (_running)
            {
                MessageBox.Show(this, "A diagnostic suite is already running. Cancel it or wait for it to finish.",
                    "Diagnostics", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            _running = true;
            _cancellation = new CancellationTokenSource();
            CancellationToken token = _cancellation.Token;
            _cancelBtn.Enabled = true;
            _status.Text = "Running " + suiteName + "…";
            PanelUi.AppendLog(_log, suiteName + " started.");

            Task.Run(() =>
            {
                List<HardwareDiagnosticsHelper.DiagnosticResult> results;
                try { results = work(token); }
                catch (Exception ex)
                {
                    results = new List<HardwareDiagnosticsHelper.DiagnosticResult>
                    {
                        new HardwareDiagnosticsHelper.DiagnosticResult
                        {
                            Category = suiteName,
                            TestName = suiteName,
                            ResultStatus = HardwareDiagnosticsHelper.Status.Fail,
                            Metric = ex.GetType().Name,
                            Detail = ex.Message
                        }
                    };
                }
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    _running = false;
                    _cancelBtn.Enabled = false;
                    AddResults(results);
                    int pass = 0, warn = 0, fail = 0;
                    foreach (HardwareDiagnosticsHelper.DiagnosticResult r in results)
                    {
                        if (r.ResultStatus == HardwareDiagnosticsHelper.Status.Pass) pass++;
                        else if (r.ResultStatus == HardwareDiagnosticsHelper.Status.Warn) warn++;
                        else if (r.ResultStatus == HardwareDiagnosticsHelper.Status.Fail) fail++;
                    }
                    _status.Text = suiteName + " finished: " + pass + " pass · " + warn +
                                   " warn · " + fail + " fail.";
                    PanelUi.AppendLog(_log, _status.Text);
                });
            });
        }

        void CancelRunning()
        {
            if (_cancellation != null) _cancellation.Cancel();
            _status.Text = "Cancelling…";
        }

        void AddResults(List<HardwareDiagnosticsHelper.DiagnosticResult> results)
        {
            _lvResults.BeginUpdate();
            try
            {
                foreach (HardwareDiagnosticsHelper.DiagnosticResult result in results)
                {
                    _results.Add(result);
                    ListViewItem item = new ListViewItem(result.Category) { Tag = result };
                    item.SubItems.Add(result.TestName);
                    item.SubItems.Add(result.StatusText);
                    item.SubItems.Add(result.Metric);
                    item.SubItems.Add(result.Detail);
                    _lvResults.Items.Add(item);
                }
            }
            finally { _lvResults.EndUpdate(); }
            if (_lvResults.Items.Count > 0)
                _lvResults.EnsureVisible(_lvResults.Items.Count - 1);
        }

        void ClearResults()
        {
            _results.Clear();
            _lvResults.Items.Clear();
            _status.Text = "Results cleared.";
        }

        void ExportCsv()
        {
            if (_results.Count == 0)
            {
                MessageBox.Show(this, "Run a diagnostic first, then export its results.",
                    "Diagnostics", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "CSV file (*.csv)|*.csv",
                FileName = "diagnostics-" + Environment.MachineName + "-" +
                           DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture) + ".csv"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Category,Test,Status,Metric,Detail,DurationSeconds");
                foreach (HardwareDiagnosticsHelper.DiagnosticResult r in _results)
                {
                    sb.AppendLine(string.Join(",", new[]
                    {
                        PanelUi.CsvEscape(r.Category),
                        PanelUi.CsvEscape(r.TestName),
                        PanelUi.CsvEscape(r.StatusText),
                        PanelUi.CsvEscape(r.Metric),
                        PanelUi.CsvEscape(r.Detail),
                        r.Duration.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture)
                    }));
                }
                try
                {
                    File.WriteAllText(dialog.FileName, sb.ToString(), new UTF8Encoding(true));
                    _status.Text = "Exported " + _results.Count + " result(s) to " + dialog.FileName;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Export failed: " + ex.Message, "Diagnostics",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _cancellation != null)
            {
                _cancellation.Cancel();
                _cancellation.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
