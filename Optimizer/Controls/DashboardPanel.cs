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
    /// DashboardPanel — Monitoring / Observability category.
    /// Tab 1: live CPU / RAM / Disk / Network gauges (SystemDashboardHelper.LiveMonitor)
    ///        plus an honest sensor strip (GPU/battery probed; fan/GPU-util N/A with reasons).
    /// Tab 2: system history timeline (reliability records, crashes, unexpected shutdowns).
    /// Tab 3: unified scan-history timeline (diagnostic runs, YARA scans, report
    ///        generations recorded locally by ScanHistoryStore; filter + CSV export).
    /// UI only: all data access lives in SystemDashboardHelper.
    /// </summary>
    public sealed class DashboardPanel : UserControl, IThemeable {
        MoonTabs _tabs;
        TabPage _tabLive, _tabHistory, _tabScanHistory;

        // Live tab
        TableLayoutPanel _liveRoot, _gauges;
        MetricGauge _cpuGauge, _ramGauge, _diskGauge, _netGauge;
        bool _gaugesWide = true;
        readonly ToolTip _tips = new ToolTip();
        FluentButton _pauseBtn;
        ComboBox _intervalCombo;
        Label _liveStatus;
        Label _sensorStrip;
        TextBox _liveLog;
        readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer();
        SystemDashboardHelper.LiveMonitor _monitor;
        bool _paused;
        bool _sampling;
        // CPU / network / disk rates are deltas between two samples. After the tab
        // is shown (or resumed) the first sample must re-baseline and take a quick
        // second sample, otherwise the gauges sit on N/A for a whole interval.
        bool _needsWarmup = true;
        string _lastWarningKey = string.Empty;

        // History tab
        ComboBox _daysCombo, _categoryCombo;
        FluentButton _refreshHistoryBtn, _exportHistoryBtn;
        PanelUi.BufferedListView _lvHistory;
        Label _historyStatus;
        List<SystemDashboardHelper.HistoryEvent> _history = new List<SystemDashboardHelper.HistoryEvent>();

        // Scan-history tab
        ComboBox _scanKindCombo, _scanDaysCombo;
        PanelUi.BufferedListView _lvScanHistory;
        Label _scanEmptyLbl;
        Label _scanHistoryStatus;
        List<ScanHistoryEntry> _scanHistory = new List<ScanHistoryEntry>();

        public DashboardPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            BuildUi();
            ApplyTheme(ThemeManager.Current);

            _monitor = new SystemDashboardHelper.LiveMonitor();
            _timer.Interval = 1000;
            // The timer keeps ticking while hidden (a 1-5 s tick that does nothing
            // is free) and each tick checks effective visibility itself. Stopping
            // the timer on hide and relying on VisibleChanged to restart it left
            // the dashboard stuck on "Sampling..." when the panel was created
            // before its handle existed / inside a not-yet-selected tab: the
            // first SampleLive() callback was dropped by PanelUi.Ui (no handle),
            // so _sampling never reset and every later sample was refused.
            _timer.Tick += (s, e) => SampleLive();
            _timer.Start();
            // Sampling actually starts as soon as the tab can be seen, whichever
            // lifecycle event fires first; SampleLive() itself re-checks handle,
            // visibility, selected tab and pause state, so extra calls are safe.
            HandleCreated += (s, e) => { UpdateGaugeLayout(); SampleLive(); LoadSensorStrip(); };
            VisibleChanged += (s, e) =>
            {
                if (Visible) SampleLive();
                else _needsWarmup = true; // deltas would span the hidden period
            };
            ParentChanged += (s, e) => SampleLive();
            Resize += (s, e) => UpdateGaugeLayout();
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));
            _tabLive = BuildLiveTab();
            _tabHistory = BuildHistoryTab();
            _tabScanHistory = BuildScanHistoryTab();
            _tabs = PanelUi.Tabs(_tabLive, _tabHistory, _tabScanHistory);
            _tabs.SelectedIndexChanged += (s, e) =>
            {
                if (_tabs.SelectedTab == _tabLive) SampleLive();
                else _needsWarmup = true;
                if (_tabs.SelectedTab == _tabHistory && _history.Count == 0)
                    RefreshHistory();
                if (_tabs.SelectedTab == _tabScanHistory)
                    RefreshScanHistory();
            };
            Controls.Add(_tabs);
        }

        TabPage BuildLiveTab()
        {
            TabPage page = new TabPage("1 · Live Monitor");
            // Gauge row is BOUNDED (~300 px cards); the guidance log takes the
            // remaining height. A percent gauge row stretched the cards to the
            // full window height and the rings filled them (owner screenshot).
            TableLayoutPanel root = PanelUi.Rows(74, 42, 302, 58, 0);
            _liveRoot = root;
            root.MinimumSize = new Size(0, Draw.SI(540));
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
                if (!_paused)
                {
                    // Restart so the new interval applies from now, and sample at
                    // once so the user sees the change took effect.
                    _timer.Stop();
                    _timer.Start();
                    _liveStatus.Text = "Refresh every " + (_timer.Interval / 1000) + " s \u2014 sampling\u2026";
                    SampleLive();
                }
            };
            FeatureDescriptions.AttachTip(_pauseBtn,
                "Pause freezes the gauges (sampling stops). Resume re-baselines and takes a fresh sample immediately.");
            FeatureDescriptions.AttachTip(_intervalCombo,
                "How often CPU / RAM / Disk / Network are sampled. 1 s is best while watching a problem; 5 s is gentler for leaving the dashboard open.");
            _liveStatus = PanelUi.Label("Warming up \u2014 taking first sample\u2026", 9.5f, Typography.Weight.Regular, true);
            bar.Controls.AddRange(new Control[]
            {
                _pauseBtn,
                PanelUi.Label("Refresh", 9.5f, Typography.Weight.Regular, true),
                _intervalCombo,
                _liveStatus
            });
            root.Controls.Add(bar, 0, 1);

            _gauges = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            for (int i = 0; i < 4; i++)
                _gauges.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            _gauges.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            // Per-metric accents (classified by color, Obsidian Dark coherent):
            // CPU violet, RAM cyan, Disk amber/orange, Network green. The gauge
            // itself shifts to amber >=75% and red >=90% regardless of accent.
            _cpuGauge = new MetricGauge("CPU", Color.FromArgb(167, 139, 250)) { Dock = DockStyle.Fill };
            _ramGauge = new MetricGauge("Memory (RAM)", Color.FromArgb(34, 211, 238)) { Dock = DockStyle.Fill };
            _diskGauge = new MetricGauge("Disk", Color.FromArgb(251, 146, 60)) { Dock = DockStyle.Fill };
            _netGauge = new MetricGauge("Network", Color.FromArgb(74, 222, 128)) { Dock = DockStyle.Fill };
            FeatureDescriptions.AttachTip(_cpuGauge,
                "CPU: how busy all logical processors are. Brief spikes are normal; sustained 90%+ means something is saturating the machine \u2014 check Task Manager > Processes.");
            FeatureDescriptions.AttachTip(_ramGauge,
                "Memory (RAM): physical memory in use. Sustained 90%+ causes paging to disk and general slowness; close apps or add RAM.");
            FeatureDescriptions.AttachTip(_diskGauge,
                "Disk: busy % plus total read+write throughput. Sustained 90%+ busy with low throughput can mean a failing/slow drive or heavy antivirus scanning.");
            FeatureDescriptions.AttachTip(_netGauge,
                "Network: link utilization plus download (\u2193) / upload (\u2191) rates across active adapters. Near 100% means the link itself is the bottleneck.");
            _gauges.Controls.Add(_cpuGauge, 0, 0);
            _gauges.Controls.Add(_ramGauge, 1, 0);
            _gauges.Controls.Add(_diskGauge, 2, 0);
            _gauges.Controls.Add(_netGauge, 3, 0);
            root.Controls.Add(_gauges, 0, 2);

            _sensorStrip = PanelUi.Label(
                "Sensors: loading GPU / battery summary (fan and GPU utilization are N/A - no documented interface, never estimated)...",
                9f, Typography.Weight.Regular, true);
            _sensorStrip.AutoSize = false;
            _sensorStrip.Dock = DockStyle.Fill;
            root.Controls.Add(_sensorStrip, 0, 3);
            LoadSensorStrip();

            _liveLog = PanelUi.LogBox(
                "How to read this tab: CPU/RAM gauges show utilization; Disk shows busy % plus throughput; " +
                "Network shows link utilization plus download/upload rates. Sustained values above 90% deserve investigation.");
            root.Controls.Add(_liveLog, 0, 4);

            page.Controls.Add(root);
            return page;
        }

        /// <summary>
        /// 4-across on wide windows, 2x2 wrap on narrow ones, with the gauge row
        /// height bounded either way so cards stay ~260-302 px tall and nothing
        /// (title / value / detail / sparkline) is clipped.
        /// </summary>
        void UpdateGaugeLayout()
        {
            if (_gauges == null || _liveRoot == null || IsDisposed) return;
            int width = ClientSize.Width;
            if (width <= 0) return;
            bool wide = width >= Draw.SI(860);
            if (wide == _gaugesWide && _gauges.Controls.Count == 4) return;
            _gaugesWide = wide;

            _liveRoot.SuspendLayout();
            _gauges.SuspendLayout();
            try
            {
                _gauges.Controls.Clear();
                _gauges.ColumnStyles.Clear();
                _gauges.RowStyles.Clear();
                if (wide)
                {
                    _gauges.ColumnCount = 4;
                    _gauges.RowCount = 1;
                    for (int i = 0; i < 4; i++)
                        _gauges.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
                    _gauges.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
                    _gauges.Controls.Add(_cpuGauge, 0, 0);
                    _gauges.Controls.Add(_ramGauge, 1, 0);
                    _gauges.Controls.Add(_diskGauge, 2, 0);
                    _gauges.Controls.Add(_netGauge, 3, 0);
                    _liveRoot.RowStyles[2].Height = Draw.SI(302);
                    _liveRoot.MinimumSize = new Size(0, Draw.SI(540));
                }
                else
                {
                    _gauges.ColumnCount = 2;
                    _gauges.RowCount = 2;
                    for (int i = 0; i < 2; i++)
                        _gauges.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
                    for (int i = 0; i < 2; i++)
                        _gauges.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
                    _gauges.Controls.Add(_cpuGauge, 0, 0);
                    _gauges.Controls.Add(_ramGauge, 1, 0);
                    _gauges.Controls.Add(_diskGauge, 0, 1);
                    _gauges.Controls.Add(_netGauge, 1, 1);
                    _liveRoot.RowStyles[2].Height = Draw.SI(524);
                    _liveRoot.MinimumSize = new Size(0, Draw.SI(760));
                }
            }
            finally
            {
                _gauges.ResumeLayout(true);
                _liveRoot.ResumeLayout(true);
            }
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
            _daysCombo.SelectedIndexChanged += (s, e) =>
            {
                if (_history.Count > 0) RefreshHistory();
            };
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
            if (_paused)
            {
                _timer.Stop();
                _liveStatus.Text = "Paused \u2014 gauges frozen. Press Resume to sample again.";
            }
            else
            {
                _needsWarmup = true; // deltas must not span the paused period
                _timer.Start();
                _liveStatus.Text = "Warming up \u2014 taking first sample\u2026";
                SampleLive();
            }
        }

        void SampleLive()
        {
            // Every guard returns WITHOUT latching _sampling: sampling before the
            // handle exists, while hidden, or on the History tab must not block
            // the first real sample when the Live tab is shown.
            if (_paused || _sampling || IsDisposed || !IsHandleCreated || !Visible) return;
            if (_tabs != null && _tabs.SelectedTab != _tabLive) return;
            _sampling = true;
            bool warmup = _needsWarmup;
            _needsWarmup = false;
            if (warmup)
                _liveStatus.Text = "Warming up \u2014 taking first sample\u2026";
            // Sampling touches WMI-free Win32 APIs but network enumeration can still stall
            // briefly, so it runs off the UI thread and marshals the result back.
            Task.Run(() =>
            {
                SystemDashboardHelper.LiveSnapshot snap = null;
                Exception error = null;
                try
                {
                    if (warmup)
                    {
                        // Rates are deltas: baseline now, brief wait, then a real
                        // sample - values appear within ~0.5 s, not after a full
                        // refresh interval of N/A / "\u2014".
                        _monitor.ResetBaselines();
                        Thread.Sleep(450);
                    }
                    snap = _monitor.Sample();
                }
                catch (Exception ex) { error = ex; }
                PanelUi.Ui(this, () =>
                {
                    // Always reset first: a failed/dropped callback must never
                    // latch sampling off (the original stuck-"Sampling..." bug).
                    _sampling = false;
                    if (IsDisposed) return;
                    if (error != null)
                    {
                        _needsWarmup = true;
                        if (!_paused)
                            _liveStatus.Text = "Sampling failed: " + error.Message + " (retrying\u2026)";
                        PanelUi.AppendLog(_liveLog, "Sampling failed: " + error.GetType().Name +
                            ": " + error.Message);
                        return;
                    }
                    if (snap != null) RenderSnapshot(snap);
                });
            });
        }

        void RenderSnapshot(SystemDashboardHelper.LiveSnapshot snap)
        {
            string warming = snap.WarmingUp ? "\u2026" : "N/A";
            _cpuGauge.SetValue(snap.CpuPercent,
                snap.CpuPercent.HasValue ? Percent(snap.CpuPercent.Value) : warming,
                snap.CpuPercent.HasValue
                    ? Environment.ProcessorCount + " logical processors"
                    : snap.WarmingUp ? "warming up \u2014 first delta sample"
                    : "CPU sampling unavailable \u2014 see log below");
            _ramGauge.SetValue(snap.MemoryUsedPercent,
                snap.MemoryUsedPercent.HasValue ? Percent(snap.MemoryUsedPercent.Value) : "N/A",
                snap.MemoryTotalBytes > 0
                    ? PanelUi.FormatBytes(snap.MemoryUsedBytes) + " / " + PanelUi.FormatBytes(snap.MemoryTotalBytes)
                    : "memory sampling unavailable \u2014 see log below");
            _diskGauge.SetValue(
                snap.DiskBusyPercent.HasValue ? Math.Min(100, snap.DiskBusyPercent.Value) : (double?)null,
                snap.DiskBusyPercent.HasValue ? Percent(Math.Min(100, snap.DiskBusyPercent.Value)) : warming,
                snap.DiskBytesPerSecond >= 0
                    ? PanelUi.FormatRate(snap.DiskBytesPerSecond) + " total I/O"
                    : "disk counters unavailable \u2014 see log below");
            bool netKnown = snap.NetworkReceivedPerSecond >= 0 && snap.NetworkSentPerSecond >= 0;
            double netTotal = (snap.NetworkReceivedPerSecond >= 0 ? snap.NetworkReceivedPerSecond : 0) +
                              (snap.NetworkSentPerSecond >= 0 ? snap.NetworkSentPerSecond : 0);
            _netGauge.SetValue(snap.NetworkUtilizationPercent,
                snap.NetworkUtilizationPercent.HasValue ? Percent(snap.NetworkUtilizationPercent.Value)
                    : netKnown ? PanelUi.FormatRate(netTotal) : warming,
                netKnown
                    ? "\u2193 " + PanelUi.FormatRate(snap.NetworkReceivedPerSecond) +
                      "  \u2191 " + PanelUi.FormatRate(snap.NetworkSentPerSecond) +
                      (string.IsNullOrEmpty(snap.AdapterSummary) ? string.Empty : "\n" + snap.AdapterSummary)
                    : snap.WarmingUp ? "warming up \u2014 first delta sample"
                    : "network sampling unavailable \u2014 see log below");

            if (!_paused)
            {
                _liveStatus.Text = "Updated " + snap.TimestampLocal.ToString("HH:mm:ss", CultureInfo.InvariantCulture) +
                                   " \u00b7 " + Environment.MachineName +
                                   " \u00b7 every " + (_timer.Interval / 1000) + " s" +
                                   (snap.Warnings.Count > 0
                                       ? " \u00b7 " + snap.Warnings.Count + " warning(s) \u2014 see log below"
                                       : string.Empty);
            }

            string warningKey = string.Join("|", snap.Warnings.ToArray());
            if (warningKey.Length > 0 && warningKey != _lastWarningKey)
            {
                _lastWarningKey = warningKey;
                foreach (string warning in snap.Warnings)
                    PanelUi.AppendLog(_liveLog, "Warning: " + warning);
            }
            else if (warningKey.Length == 0)
            {
                _lastWarningKey = string.Empty;
            }
        }

        static string Percent(double value)
        {
            return value.ToString("0", CultureInfo.InvariantCulture) + "%";
        }

        void LoadSensorStrip()
        {
            // WMI probes off the UI thread; strip is informational only and
            // a failure leaves the honest N/A wording in place.
            Task.Run(() =>
            {
                string summary;
                try { summary = GpuPeripheralDiagnosticsHelper.SensorSummary(); }
                catch { summary = "Sensors: GPU/battery query failed; fan/GPU utilization N/A (no documented interface)."; }
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed || _sensorStrip == null) return;
                    _sensorStrip.Text = summary;
                });
            });
        }

        // ------------------------------------------------------------------ scan history

        TabPage BuildScanHistoryTab()
        {
            TabPage page = new TabPage("3 · Scan History Timeline");
            TableLayoutPanel root = PanelUi.Rows(74, 42, 0, 28);
            root.Controls.Add(PanelUi.Header(
                "MONITORING / OBSERVABILITY",
                "Scan History Timeline",
                "Diagnostic runs, YARA scans and report generations recorded locally on this machine " +
                "(%APPDATA%\\AIO_Tools_ITHelpdesk\\scan-history.json). Titles and counts only - no file contents or secrets."),
                0, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            _scanKindCombo = PanelUi.Combo(
                new[] { "All types", "Diagnostic", "YARA", "Report" }, 0, 140);
            _scanDaysCombo = PanelUi.Combo(
                new[] { "Last 7 days", "Last 30 days", "Last 90 days", "All time" }, 3, 120);
            _scanKindCombo.SelectedIndexChanged += (sender, e) => RenderScanHistory();
            _scanDaysCombo.SelectedIndexChanged += (sender, e) => RenderScanHistory();
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Label("Type", 9.5f, Typography.Weight.Regular, true), _scanKindCombo,
                PanelUi.Label("Range", 9.5f, Typography.Weight.Regular, true), _scanDaysCombo,
                PanelUi.Button("Refresh Timeline", 155, ButtonKind.Primary, RefreshScanHistory),
                PanelUi.Button("Export CSV", 110, ButtonKind.Standard, ExportScanHistoryCsv)
            });
            root.Controls.Add(bar, 0, 1);
            _lvScanHistory = PanelUi.ListView(
                new[] { "Time (local)", "Type", "Title", "Status", "Detail" },
                new[] { 145, 110, 240, 220, 520 });
            root.Controls.Add(PanelUi.HostWithEmptyState(_lvScanHistory,
                "No scan-history events match this filter yet.\nRun a diagnostic, YARA scan or report and it will appear here; or widen Type/Range above.\nChưa có sự kiện lịch sử quét khớp bộ lọc - hãy chạy chẩn đoán/quét YARA/báo cáo hoặc mở rộng bộ lọc.",
                out _scanEmptyLbl), 0, 2);
            _scanHistoryStatus = PanelUi.Label(
                "Open this tab or press Refresh Timeline. New diagnostic/YARA/report events appear here after they finish.",
                9f, Typography.Weight.Regular, true);
            root.Controls.Add(_scanHistoryStatus, 0, 3);
            page.Controls.Add(root);
            return page;
        }

        void RefreshScanHistory()
        {
            Task.Run(() =>
            {
                List<ScanHistoryEntry> entries = ScanHistoryStore.LoadAll();
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    _scanHistory = entries;
                    RenderScanHistory();
                });
            });
        }

        List<ScanHistoryEntry> FilteredScanHistory()
        {
            string kind = _scanKindCombo.SelectedIndex <= 0
                ? null
                : _scanKindCombo.Items[_scanKindCombo.SelectedIndex].ToString();
            int days = _scanDaysCombo.SelectedIndex == 0 ? 7
                : _scanDaysCombo.SelectedIndex == 1 ? 30
                : _scanDaysCombo.SelectedIndex == 2 ? 90 : 0;
            DateTime cutoffUtc = days > 0 ? DateTime.UtcNow.AddDays(-days) : DateTime.MinValue;
            List<ScanHistoryEntry> filtered = new List<ScanHistoryEntry>();
            foreach (ScanHistoryEntry entry in _scanHistory)
            {
                if (kind != null &&
                    !entry.Kind.Equals(kind, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (entry.CreatedUtc < cutoffUtc) continue;
                filtered.Add(entry);
            }
            return filtered;
        }

        void RenderScanHistory()
        {
            if (_lvScanHistory == null) return;
            List<ScanHistoryEntry> filtered = FilteredScanHistory();
            _lvScanHistory.BeginUpdate();
            try
            {
                _lvScanHistory.Items.Clear();
                foreach (ScanHistoryEntry entry in filtered)
                {
                    ListViewItem item = new ListViewItem(
                        entry.CreatedUtc.ToLocalTime().ToString(
                            "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)) { Tag = entry };
                    item.SubItems.Add(entry.Kind);
                    item.SubItems.Add(entry.Title);
                    item.SubItems.Add(entry.Status);
                    item.SubItems.Add(entry.Detail);
                    _lvScanHistory.Items.Add(item);
                }
            }
            finally { _lvScanHistory.EndUpdate(); }
            if (_scanEmptyLbl != null)
                _scanEmptyLbl.Visible = _lvScanHistory.Items.Count == 0;
            _scanHistoryStatus.Text = filtered.Count + " event(s) shown of " +
                _scanHistory.Count + " recorded. Store: " + ScanHistoryStore.StorePath;
        }

        void ExportScanHistoryCsv()
        {
            List<ScanHistoryEntry> filtered = FilteredScanHistory();
            if (filtered.Count == 0)
            {
                MessageBox.Show(this, "No scan-history events match the current filter.",
                    "Scan History", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "CSV file (*.csv)|*.csv",
                FileName = "scan-history-" + Environment.MachineName + "-" +
                           DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture) + ".csv"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("TimeLocal,TimeUtc,Kind,Title,Status,Detail");
                foreach (ScanHistoryEntry entry in filtered)
                {
                    sb.AppendLine(string.Join(",", new[]
                    {
                        PanelUi.CsvEscape(entry.CreatedUtc.ToLocalTime().ToString(
                            "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
                        PanelUi.CsvEscape(entry.CreatedUtc.ToString(
                            "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
                        PanelUi.CsvEscape(entry.Kind),
                        PanelUi.CsvEscape(entry.Title),
                        PanelUi.CsvEscape(entry.Status),
                        PanelUi.CsvEscape(entry.Detail)
                    }));
                }
                try
                {
                    File.WriteAllText(dialog.FileName, sb.ToString(), new UTF8Encoding(true));
                    _scanHistoryStatus.Text = "Exported " + filtered.Count +
                        " event(s) to " + dialog.FileName;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Export failed: " + ex.Message, "Scan History",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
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
                List<SystemDashboardHelper.HistoryEvent> events = null;
                Exception error = null;
                try { events = SystemDashboardHelper.GetHistory(days, 500, warnings); }
                catch (Exception ex) { error = ex; }
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    _refreshHistoryBtn.Enabled = true;
                    if (error != null)
                    {
                        _historyStatus.Text = "History failed: " + error.Message;
                        return;
                    }
                    _history = events;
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
                _tips.Dispose();
                if (_monitor != null) _monitor.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
