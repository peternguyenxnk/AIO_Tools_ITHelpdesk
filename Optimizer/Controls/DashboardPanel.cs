using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// DashboardPanel — Monitoring / Observability category.
    /// Tab 1: live CPU / RAM / Disk / Network gauges (SystemDashboardHelper.LiveMonitor).
    /// Tab 2: system history timeline (reliability records, crashes, unexpected shutdowns).
    /// UI only: all data access lives in SystemDashboardHelper.
    /// </summary>
    public sealed class DashboardPanel : UserControl, IThemeable {
        MoonTabs _tabs;
        TabPage _tabLive, _tabHistory;

        // Live tab
        MetricGauge _cpuGauge, _ramGauge, _diskGauge, _netGauge;
        FluentButton _pauseBtn;
        ComboBox _intervalCombo;
        Label _liveStatus;
        TextBox _liveLog;
        readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer();
        SystemDashboardHelper.LiveMonitor _monitor;
        bool _paused;
        bool _sampling;
        string _lastWarningKey = string.Empty;

        // History tab
        ComboBox _daysCombo, _categoryCombo;
        FluentButton _refreshHistoryBtn, _exportHistoryBtn;
        PanelUi.BufferedListView _lvHistory;
        Label _historyStatus;
        List<SystemDashboardHelper.HistoryEvent> _history = new List<SystemDashboardHelper.HistoryEvent>();

        public DashboardPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            BuildUi();
            ApplyTheme(ThemeManager.Current);

            _monitor = new SystemDashboardHelper.LiveMonitor();
            _timer.Interval = 1000;
            _timer.Tick += (s, e) => SampleLive();
            _timer.Start();
            SampleLive();
            // Do not burn CPU sampling gauges nobody can see.
            VisibleChanged += (s, e) =>
            {
                if (_paused) return;
                if (Visible) { _timer.Start(); SampleLive(); }
                else _timer.Stop();
            };
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));
            _tabLive = BuildLiveTab();
            _tabHistory = BuildHistoryTab();
            _tabs = PanelUi.Tabs(_tabLive, _tabHistory);
            _tabs.SelectedIndexChanged += (s, e) =>
            {
                if (_tabs.SelectedTab == _tabHistory && _history.Count == 0)
                    RefreshHistory();
            };
            Controls.Add(_tabs);
        }

        TabPage BuildLiveTab()
        {
            TabPage page = new TabPage("1 · Live Monitor");
            TableLayoutPanel root = PanelUi.Rows(74, 42, 0, 92);
            root.Controls.Add(PanelUi.Header(
                "MONITORING / OBSERVABILITY",
                "Real-Time System Dashboard",
                "Live CPU, memory, disk and network load — sampled locally, nothing leaves this machine."), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            _pauseBtn = PanelUi.Button("Pause", 90, ButtonKind.Standard, TogglePause);
            _intervalCombo = PanelUi.Combo(new[] { "Every 1 s", "Every 2 s", "Every 5 s" }, 0, 110);
            _intervalCombo.SelectedIndexChanged += (s, e) =>
            {
                _timer.Interval = _intervalCombo.SelectedIndex == 2 ? 5000
                    : _intervalCombo.SelectedIndex == 1 ? 2000 : 1000;
            };
            _liveStatus = PanelUi.Label("Sampling…", 9.5f, Typography.Weight.Regular, true);
            bar.Controls.AddRange(new Control[]
            {
                _pauseBtn,
                PanelUi.Label("Refresh", 9.5f, Typography.Weight.Regular, true),
                _intervalCombo,
                _liveStatus
            });
            root.Controls.Add(bar, 0, 1);

            TableLayoutPanel gauges = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            for (int i = 0; i < 4; i++)
                gauges.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            gauges.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            _cpuGauge = new MetricGauge("CPU") { Dock = DockStyle.Fill };
            _ramGauge = new MetricGauge("Memory (RAM)") { Dock = DockStyle.Fill };
            _diskGauge = new MetricGauge("Disk") { Dock = DockStyle.Fill };
            _netGauge = new MetricGauge("Network") { Dock = DockStyle.Fill };
            gauges.Controls.Add(_cpuGauge, 0, 0);
            gauges.Controls.Add(_ramGauge, 1, 0);
            gauges.Controls.Add(_diskGauge, 2, 0);
            gauges.Controls.Add(_netGauge, 3, 0);
            root.Controls.Add(gauges, 0, 2);

            _liveLog = PanelUi.LogBox(
                "How to read this tab: CPU/RAM gauges show utilization; Disk shows busy % plus throughput; " +
                "Network shows link utilization plus download/upload rates. Sustained values above 90% deserve investigation.");
            root.Controls.Add(_liveLog, 0, 3);

            page.Controls.Add(root);
            return page;
        }

        TabPage BuildHistoryTab()
        {
            TabPage page = new TabPage("2 · System History");
            TableLayoutPanel root = PanelUi.Rows(74, 42, 0, 28);
            root.Controls.Add(PanelUi.Header(
                "MONITORING / OBSERVABILITY",
                "System History & Reliability Timeline",
                "Application crashes, hangs, bugchecks (BSOD) and unexpected shutdowns from Windows Reliability records + Event Log."), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            _daysCombo = PanelUi.Combo(new[] { "Last 7 days", "Last 30 days", "Last 90 days" }, 1, 120);
            _categoryCombo = PanelUi.Combo(new[]
            {
                "All categories", "Crash", "Hang", "BSOD", "Unexpected Shutdown", "Update", "Reliability"
            }, 0, 170);
            _categoryCombo.SelectedIndexChanged += (s, e) => RenderHistory();
            _refreshHistoryBtn = PanelUi.Button("Refresh History", 140, ButtonKind.Primary, RefreshHistory);
            _exportHistoryBtn = PanelUi.Button("Export CSV", 110, ButtonKind.Standard, ExportHistoryCsv);
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Label("Range", 9.5f, Typography.Weight.Regular, true), _daysCombo,
                PanelUi.Label("Category", 9.5f, Typography.Weight.Regular, true), _categoryCombo,
                _refreshHistoryBtn, _exportHistoryBtn
            });
            root.Controls.Add(bar, 0, 1);

            _lvHistory = PanelUi.ListView(
                new[] { "Time", "Category", "Source", "Product / Event ID", "Message" },
                new[] { 140, 150, 190, 170, 520 });
            root.Controls.Add(_lvHistory, 0, 2);

            _historyStatus = PanelUi.Label("Open this tab or press Refresh History to load the timeline.",
                9f, Typography.Weight.Regular, true);
            root.Controls.Add(_historyStatus, 0, 3);

            page.Controls.Add(root);
            return page;
        }

        // ------------------------------------------------------------------ live sampling

        void TogglePause()
        {
            _paused = !_paused;
            _pauseBtn.Text = _paused ? "Resume" : "Pause";
            if (_paused) _timer.Stop();
            else { _timer.Start(); SampleLive(); }
            _liveStatus.Text = _paused ? "Paused." : "Sampling…";
        }

        void SampleLive()
        {
            if (_paused || _sampling || IsDisposed) return;
            _sampling = true;
            // Sampling touches WMI-free Win32 APIs but network enumeration can still stall
            // briefly, so it runs off the UI thread and marshals the result back.
            Task.Run(() =>
            {
                SystemDashboardHelper.LiveSnapshot snap = null;
                try { snap = _monitor.Sample(); }
                catch { /* a failed sample simply keeps the previous gauges */ }
                PanelUi.Ui(this, () =>
                {
                    _sampling = false;
                    if (snap != null && !IsDisposed) RenderSnapshot(snap);
                });
            });
        }

        void RenderSnapshot(SystemDashboardHelper.LiveSnapshot snap)
        {
            _cpuGauge.SetValue(snap.CpuPercent,
                snap.CpuPercent.HasValue ? Percent(snap.CpuPercent.Value) : "N/A",
                Environment.ProcessorCount + " logical processors");
            _ramGauge.SetValue(snap.MemoryUsedPercent,
                snap.MemoryUsedPercent.HasValue ? Percent(snap.MemoryUsedPercent.Value) : "N/A",
                PanelUi.FormatBytes(snap.MemoryUsedBytes) + " / " + PanelUi.FormatBytes(snap.MemoryTotalBytes));
            _diskGauge.SetValue(
                snap.DiskBusyPercent.HasValue ? Math.Min(100, snap.DiskBusyPercent.Value) : (double?)null,
                snap.DiskBusyPercent.HasValue ? Percent(Math.Min(100, snap.DiskBusyPercent.Value)) : "N/A",
                snap.DiskBytesPerSecond >= 0
                    ? PanelUi.FormatRate(snap.DiskBytesPerSecond) + " total I/O"
                    : "disk counters unavailable");
            double netTotal = (snap.NetworkReceivedPerSecond >= 0 ? snap.NetworkReceivedPerSecond : 0) +
                              (snap.NetworkSentPerSecond >= 0 ? snap.NetworkSentPerSecond : 0);
            _netGauge.SetValue(snap.NetworkUtilizationPercent,
                snap.NetworkUtilizationPercent.HasValue ? Percent(snap.NetworkUtilizationPercent.Value)
                    : PanelUi.FormatRate(netTotal),
                "↓ " + PanelUi.FormatRate(snap.NetworkReceivedPerSecond) +
                "  ↑ " + PanelUi.FormatRate(snap.NetworkSentPerSecond) +
                (string.IsNullOrEmpty(snap.AdapterSummary) ? string.Empty : "\n" + snap.AdapterSummary));

            _liveStatus.Text = "Updated " + snap.TimestampLocal.ToString("HH:mm:ss", CultureInfo.InvariantCulture) +
                               " · " + Environment.MachineName;

            string warningKey = string.Join("|", snap.Warnings.ToArray());
            if (warningKey.Length > 0 && warningKey != _lastWarningKey)
            {
                _lastWarningKey = warningKey;
                foreach (string warning in snap.Warnings)
                    PanelUi.AppendLog(_liveLog, "Warning: " + warning);
            }
        }

        static string Percent(double value)
        {
            return value.ToString("0", CultureInfo.InvariantCulture) + "%";
        }

        // ------------------------------------------------------------------ history

        void RefreshHistory()
        {
            int days = _daysCombo.SelectedIndex == 0 ? 7 : _daysCombo.SelectedIndex == 2 ? 90 : 30;
            _refreshHistoryBtn.Enabled = false;
            _historyStatus.Text = "Reading reliability records and event logs…";
            Task.Run(() =>
            {
                List<string> warnings = new List<string>();
                List<SystemDashboardHelper.HistoryEvent> events =
                    SystemDashboardHelper.GetHistory(days, 500, warnings);
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    _history = events;
                    _refreshHistoryBtn.Enabled = true;
                    RenderHistory();
                    _historyStatus.Text = events.Count + " event(s) in the last " + days + " day(s)." +
                        (warnings.Count > 0 ? " " + string.Join(" ", warnings.ToArray()) : string.Empty);
                });
            });
        }

        void RenderHistory()
        {
            string filter = _categoryCombo.SelectedIndex <= 0
                ? null
                : _categoryCombo.Items[_categoryCombo.SelectedIndex].ToString();
            _lvHistory.BeginUpdate();
            try
            {
                _lvHistory.Items.Clear();
                foreach (SystemDashboardHelper.HistoryEvent ev in _history)
                {
                    if (filter != null && !ev.Category.Equals(filter, StringComparison.OrdinalIgnoreCase))
                        continue;
                    ListViewItem item = new ListViewItem(
                        ev.TimeLocal.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)) { Tag = ev };
                    item.SubItems.Add(ev.Category);
                    item.SubItems.Add(ev.Source);
                    item.SubItems.Add(string.IsNullOrEmpty(ev.Product)
                        ? "Event " + ev.EventId
                        : ev.Product + " · " + ev.EventId);
                    item.SubItems.Add(ev.Message);
                    _lvHistory.Items.Add(item);
                }
            }
            finally { _lvHistory.EndUpdate(); }
        }

        void ExportHistoryCsv()
        {
            if (_history.Count == 0)
            {
                MessageBox.Show(this, "Load the history first, then export.", "System History",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "CSV file (*.csv)|*.csv",
                FileName = "system-history-" + Environment.MachineName + "-" +
                           DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture) + ".csv"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Time,Category,Source,Product,EventId,Message");
                foreach (SystemDashboardHelper.HistoryEvent ev in _history)
                {
                    sb.AppendLine(string.Join(",", new[]
                    {
                        PanelUi.CsvEscape(ev.TimeLocal.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
                        PanelUi.CsvEscape(ev.Category),
                        PanelUi.CsvEscape(ev.Source),
                        PanelUi.CsvEscape(ev.Product),
                        PanelUi.CsvEscape(ev.EventId),
                        PanelUi.CsvEscape(ev.Message)
                    }));
                }
                try
                {
                    File.WriteAllText(dialog.FileName, sb.ToString(), new UTF8Encoding(true));
                    _historyStatus.Text = "Exported " + _history.Count + " event(s) to " + dialog.FileName;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Export failed: " + ex.Message, "System History",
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
            if (disposing)
            {
                _timer.Stop();
                _timer.Dispose();
                if (_monitor != null) _monitor.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
