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
        Label _liveDot;
        Label _liveStatus;
        FluentButton _warningBtn;
        FluentButton _helpBtn;
        FlowLayoutPanel _chipBar;
        FluentButton _activityBtn;
        TextBox _liveLog;
        bool _logExpanded;
        int _warningCount;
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
            HandleCreated += (s, e) => { UpdateGaugeLayout(); RefreshLiveStrings(); SampleLive(); LoadSensorChips(); };
            VisibleChanged += (s, e) =>
            {
                if (Visible) { RefreshLiveStrings(); SampleLive(); }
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

        // EN/VN for the Live tab (other app languages fall back to
        // English, same documented rule as the HTML report). Read
        // live so a language switch + tab revisit retexts the tab.
        static bool Vn
        {
            get
            {
                try
                {
                    return OptionsHelper.CurrentOptions != null &&
                           OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
                }
                catch { return false; }
            }
        }

        static string L(string en, string vn) { return Vn ? vn : en; }

        TabPage BuildLiveTab()
        {
            TabPage page = new TabPage("1 \u00b7 Live Monitor");
            // Compact dashboard (owner screenshot fix): bounded equal
            // gauge cards, one wrapping chip row, and the Activity log
            // COLLAPSED by default so it cannot take half the tab.
            // Rows: header / toolbar / gauges / chips / activity bar /
            // log (percent only while expanded; 0 while collapsed).
            TableLayoutPanel root = PanelUi.Rows(74, 42, 208, 46, 38, 0);
            _liveRoot = root;
            root.MinimumSize = new Size(0, Draw.SI(420));
            root.Controls.Add(PanelUi.Header(
                "MONITORING / OBSERVABILITY",
                L("Real-Time System Dashboard", "B\u1ea3ng \u0111i\u1ec1u khi\u1ec3n h\u1ec7 th\u1ed1ng th\u1eddi gian th\u1ef1c"),
                L("Live CPU, memory, disk and network load \u2014 sampled locally, nothing leaves this machine.",
                  "T\u1ea3i CPU, b\u1ed9 nh\u1edb, \u0111\u0129a v\u00e0 m\u1ea1ng tr\u1ef1c ti\u1ebfp \u2014 \u0111o t\u1ea1i m\u00e1y, kh\u00f4ng g\u1eedi \u0111i \u0111\u00e2u.")), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            _pauseBtn = PanelUi.Button(L("Pause", "T\u1ea1m d\u1eebng"), 90, ButtonKind.Standard, TogglePause);
            _intervalCombo = PanelUi.Combo(
                new[] { L("Every 1 s", "M\u1ed7i 1 gi\u00e2y"), L("Every 2 s", "M\u1ed7i 2 gi\u00e2y"), L("Every 5 s", "M\u1ed7i 5 gi\u00e2y") }, 0, 110);
            _intervalCombo.SelectedIndexChanged += (s, e) =>
            {
                _timer.Interval = _intervalCombo.SelectedIndex == 2 ? 5000
                    : _intervalCombo.SelectedIndex == 1 ? 2000 : 1000;
                if (!_paused)
                {
                    _timer.Stop();
                    _timer.Start();
                    _liveStatus.Text = L("Refresh every ", "L\u00e0m m\u1edbi m\u1ed7i ") +
                        (_timer.Interval / 1000) + " s \u2014 " +
                        L("sampling\u2026", "\u0111ang \u0111o\u2026");
                    SampleLive();
                }
            };
            FeatureDescriptions.AttachTip(_pauseBtn,
                L("Pause freezes the gauges (sampling stops). Resume re-baselines and takes a fresh sample immediately.",
                  "T\u1ea1m d\u1eebng \u0111\u00f3ng b\u0103ng \u0111\u1ed3ng h\u1ed3 (ng\u1eebng \u0111o). Ti\u1ebfp t\u1ee5c s\u1ebd \u0111o m\u1edbi ngay."));
            FeatureDescriptions.AttachTip(_intervalCombo,
                L("How often CPU / RAM / Disk / Network are sampled. 1 s is best while watching a problem; 5 s is gentler for leaving the dashboard open.",
                  "T\u1ea7n su\u1ea5t \u0111o CPU / RAM / \u0110\u0129a / M\u1ea1ng. 1 gi\u00e2y khi theo d\u00f5i s\u1ef1 c\u1ed1; 5 gi\u00e2y nh\u1eb9 h\u01a1n khi \u0111\u1ec3 m\u1edf l\u00e2u."));
            _liveDot = PanelUi.Label("\u25cf " + L("Live", "Tr\u1ef1c ti\u1ebfp"),
                Typography.LabelPt, Typography.Weight.Semibold, false);
            _liveStatus = PanelUi.Label(
                L("Warming up \u2014 taking first sample\u2026", "\u0110ang kh\u1edfi \u0111\u1ed9ng \u2014 \u0111o m\u1eabu \u0111\u1ea7u ti\u00ean\u2026"),
                Typography.DescPt, Typography.Weight.Regular, true);
            _warningBtn = PanelUi.Button("\u26a0 0", 64, ButtonKind.Standard,
                () => SetLogExpanded(true));
            FeatureDescriptions.AttachTip(_warningBtn,
                L("Warning count. Click to open Activity & Warnings.",
                  "S\u1ed1 c\u1ea3nh b\u00e1o. B\u1ea5m \u0111\u1ec3 m\u1edf Ho\u1ea1t \u0111\u1ed9ng & C\u1ea3nh b\u00e1o."));
            _helpBtn = PanelUi.Button("?", 40, ButtonKind.Standard, ShowHelp);
            FeatureDescriptions.AttachTip(_helpBtn,
                L("How to read this dashboard.", "C\u00e1ch \u0111\u1ecdc b\u1ea3ng n\u00e0y."));
            bar.Controls.AddRange(new Control[]
            {
                _pauseBtn,
                PanelUi.Label(L("Refresh", "L\u00e0m m\u1edbi"),
                    Typography.LabelPt, Typography.Weight.Regular, true),
                _intervalCombo,
                _liveDot,
                _liveStatus,
                _warningBtn,
                _helpBtn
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
            // Four EQUAL cards: title, big value, exactly one subline,
            // sparkline (enforced in MetricGauge.SetValue/Paint).
            _cpuGauge = new MetricGauge("CPU", Color.FromArgb(167, 139, 250)) { Dock = DockStyle.Fill };
            _ramGauge = new MetricGauge(L("Memory (RAM)", "B\u1ed9 nh\u1edb (RAM)"), Color.FromArgb(34, 211, 238)) { Dock = DockStyle.Fill };
            _diskGauge = new MetricGauge(L("Disk", "\u0110\u0129a"), Color.FromArgb(251, 146, 60)) { Dock = DockStyle.Fill };
            _netGauge = new MetricGauge(L("Network", "M\u1ea1ng"), Color.FromArgb(74, 222, 128)) { Dock = DockStyle.Fill };
            FeatureDescriptions.AttachTip(_cpuGauge,
                L("CPU: how busy all logical processors are. Brief spikes are normal; sustained 90%+ means something is saturating the machine \u2014 check Task Manager > Processes.",
                  "CPU: m\u1ee9c b\u1eadn c\u1ee7a c\u00e1c b\u1ed9 x\u1eed l\u00fd logic. T\u0103ng ng\u1eafn l\u00e0 b\u00ecnh th\u01b0\u1eddng; tr\u00ean 90% k\u00e9o d\u00e0i ngh\u0129a l\u00e0 m\u00e1y \u0111ang qu\u00e1 t\u1ea3i \u2014 ki\u1ec3m tra Task Manager > Processes."));
            FeatureDescriptions.AttachTip(_ramGauge,
                L("Memory (RAM): physical memory in use. Sustained 90%+ causes paging to disk and general slowness; close apps or add RAM.",
                  "B\u1ed9 nh\u1edb (RAM): RAM v\u1eadt l\u00fd \u0111ang d\u00f9ng. Tr\u00ean 90% k\u00e9o d\u00e0i g\u00e2y ph\u00e2n trang ra \u0111\u0129a v\u00e0 ch\u1eadm m\u00e1y; \u0111\u00f3ng \u1ee9ng d\u1ee5ng ho\u1eb7c th\u00eam RAM."));
            FeatureDescriptions.AttachTip(_diskGauge,
                L("Disk: busy % plus total read+write throughput. Sustained 90%+ busy with low throughput can mean a failing/slow drive or heavy antivirus scanning.",
                  "\u0110\u0129a: % b\u1eadn v\u00e0 t\u1ed5ng th\u00f4ng l\u01b0\u1ee3ng \u0111\u1ecdc+ghi. B\u1eadn tr\u00ean 90% k\u00e9o d\u00e0i m\u00e0 th\u00f4ng l\u01b0\u1ee3ng th\u1ea5p c\u00f3 th\u1ec3 do \u1ed5 ch\u1eadm/h\u1ecfng ho\u1eb7c qu\u00e9t di\u1ec7t virus n\u1eb7ng."));
            FeatureDescriptions.AttachTip(_netGauge,
                L("Network: link utilization plus download (\u2193) / upload (\u2191) rates across active adapters. Near 100% means the link itself is the bottleneck.",
                  "M\u1ea1ng: m\u1ee9c d\u00f9ng \u0111\u01b0\u1eddng truy\u1ec1n v\u00e0 t\u1ed1c \u0111\u1ed9 t\u1ea3i xu\u1ed1ng (\u2193) / t\u1ea3i l\u00ean (\u2191). G\u1ea7n 100% ngh\u0129a l\u00e0 \u0111\u01b0\u1eddng truy\u1ec1n l\u00e0 \u0111i\u1ec3m ngh\u1ebdn."));
            _gauges.Controls.Add(_cpuGauge, 0, 0);
            _gauges.Controls.Add(_ramGauge, 1, 0);
            _gauges.Controls.Add(_diskGauge, 2, 0);
            _gauges.Controls.Add(_netGauge, 3, 0);
            root.Controls.Add(_gauges, 0, 2);

            // Compact hardware chips: one wrapping row, short values;
            // technical explanations are tooltip-only.
            _chipBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Margin = new Padding(0),
                Padding = new Padding(0, Draw.SI(4), 0, Draw.SI(2))
            };
            root.Controls.Add(_chipBar, 0, 3);
            RenderChips(null);

            _activityBtn = PanelUi.Button(ActivityText(), 260, ButtonKind.Standard,
                () => SetLogExpanded(!_logExpanded));
            FeatureDescriptions.AttachTip(_activityBtn,
                L("Show or hide the activity log. It opens automatically when a new warning or error arrives.",
                  "Hi\u1ec7n/\u1ea9n nh\u1eadt k\u00fd ho\u1ea1t \u0111\u1ed9ng. T\u1ef1 m\u1edf khi c\u00f3 c\u1ea3nh b\u00e1o/l\u1ed7i m\u1edbi."));
            FlowLayoutPanel activityBar = PanelUi.Toolbar();
            activityBar.Controls.Add(_activityBtn);
            root.Controls.Add(activityBar, 0, 4);

            _liveLog = PanelUi.LogBox(
                L("Activity log \u2014 warnings and errors appear here.",
                  "Nh\u1eadt k\u00fd ho\u1ea1t \u0111\u1ed9ng \u2014 c\u1ea3nh b\u00e1o v\u00e0 l\u1ed7i hi\u1ec3n th\u1ecb \u1edf \u0111\u00e2y."));
            _liveLog.Visible = false;
            root.Controls.Add(_liveLog, 0, 5);
            if (root.RowStyles.Count > 5)
                root.RowStyles[5] = new RowStyle(SizeType.Absolute, 0);

            page.Controls.Add(root);
            return page;
        }

        string ActivityText()
        {
            return (_logExpanded ? "\u25bc " : "\u25b6 ") +
                L("Activity & Warnings", "Ho\u1ea1t \u0111\u1ed9ng & C\u1ea3nh b\u00e1o") +
                " (" + _warningCount + ")";
        }

        void SetLogExpanded(bool expanded)
        {
            _logExpanded = expanded;
            if (_liveLog != null) _liveLog.Visible = expanded;
            if (_liveRoot != null && _liveRoot.RowStyles.Count > 5)
                _liveRoot.RowStyles[5] = expanded
                    ? new RowStyle(SizeType.Percent, 100f)
                    : new RowStyle(SizeType.Absolute, 0);
            if (_activityBtn != null)
            {
                _activityBtn.Text = ActivityText();
                Size size = PanelUi.MeasuredButtonSize(
                    _activityBtn.Text, _activityBtn.Font, 260, 34);
                _activityBtn.Width = size.Width;
                _activityBtn.Height = size.Height;
            }
            if (expanded && _liveLog != null)
            {
                _liveLog.SelectionStart = _liveLog.TextLength;
                _liveLog.ScrollToCaret();
            }
        }

        void AddActivity(string line, bool isWarningOrError)
        {
            PanelUi.AppendLog(_liveLog, line);
            if (!isWarningOrError) return;
            _warningCount++;
            if (_warningBtn != null) _warningBtn.Text = "\u26a0 " + _warningCount;
            if (_activityBtn != null) _activityBtn.Text = ActivityText();
            // New error/warning auto-expands the log so it is seen,
            // instead of hiding behind a collapsed header.
            SetLogExpanded(true);
        }

        void ShowHelp()
        {
            MessageBox.Show(this,
                L("How to read this dashboard\n\n" +
                  "CPU / RAM / Disk / Network cards show the current load, one detail line, and a 60-sample sparkline. Amber from 75%, red from 90% \u2014 sustained values above 90% deserve investigation.\n\n" +
                  "Network big value is link utilization; the line below is download \u2193 / upload \u2191. RAM shows used / total physical memory. N/A means the value could not be measured on this machine \u2014 it is never estimated.\n\n" +
                  "GPU / Battery / Temp / Fan chips show short real values or N/A; hover a chip for the technical explanation. Activity & Warnings opens automatically on a new warning or error.",
                  "C\u00e1ch \u0111\u1ecdc b\u1ea3ng n\u00e0y\n\n" +
                  "Th\u1ebb CPU / RAM / \u0110\u0129a / M\u1ea1ng hi\u1ec7n t\u1ea3i hi\u1ec7n t\u1ea1i, m\u1ed9t d\u00f2ng chi ti\u1ebft v\u00e0 bi\u1ec3u \u0111\u1ed3 60 m\u1eabu. V\u00e0ng t\u1eeb 75%, \u0111\u1ecf t\u1eeb 90% \u2014 tr\u00ean 90% k\u00e9o d\u00e0i c\u1ea7n ki\u1ec3m tra.\n\n" +
                  "S\u1ed1 l\u1edbn c\u1ee7a M\u1ea1ng l\u00e0 m\u1ee9c d\u00f9ng \u0111\u01b0\u1eddng truy\u1ec1n; d\u00f2ng d\u01b0\u1edbi l\u00e0 t\u1ea3i xu\u1ed1ng \u2193 / t\u1ea3i l\u00ean \u2191. RAM hi\u1ec7n \u0111\u00e3 d\u00f9ng / t\u1ed5ng. N/A ngh\u0129a l\u00e0 kh\u00f4ng \u0111o \u0111\u01b0\u1ee3c tr\u00ean m\u00e1y n\u00e0y \u2014 kh\u00f4ng bao gi\u1edd \u01b0\u1edbc l\u01b0\u1ee3ng.\n\n" +
                  "Chip GPU / Pin / Nhi\u1ec7t \u0111\u1ed9 / Qu\u1ea1t hi\u1ec7n gi\u00e1 tr\u1ecb th\u1eadt ng\u1eafn g\u1ecdn ho\u1eb7c N/A; di chu\u1ed9t l\u00ean chip \u0111\u1ec3 xem gi\u1ea3i th\u00edch k\u1ef9 thu\u1eadt. Ho\u1ea1t \u0111\u1ed9ng & C\u1ea3nh b\u00e1o t\u1ef1 m\u1edf khi c\u00f3 c\u1ea3nh b\u00e1o/l\u1ed7i m\u1edbi."),
                L("How to read", "C\u00e1ch \u0111\u1ecdc"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void RenderChips(List<GpuPeripheralDiagnosticsHelper.SensorChip> chips)
        {
            if (_chipBar == null) return;
            _chipBar.SuspendLayout();
            try
            {
                _chipBar.Controls.Clear();
                if (chips == null)
                {
                    chips = new List<GpuPeripheralDiagnosticsHelper.SensorChip>
                    {
                        new GpuPeripheralDiagnosticsHelper.SensorChip
                            { Label = "GPU", Value = "\u2026", Tooltip = "Loading\u2026" },
                        new GpuPeripheralDiagnosticsHelper.SensorChip
                            { Label = L("Battery", "Pin"), Value = "\u2026", Tooltip = "Loading\u2026" },
                        new GpuPeripheralDiagnosticsHelper.SensorChip
                            { Label = L("Temp", "Nhi\u1ec7t \u0111\u1ed9"), Value = "N/A", Tooltip = "N/A" },
                        new GpuPeripheralDiagnosticsHelper.SensorChip
                            { Label = L("Fan", "Qu\u1ea1t"), Value = "N/A", Tooltip = "N/A" }
                    };
                }
                foreach (GpuPeripheralDiagnosticsHelper.SensorChip chip in chips)
                {
                    string label = chip.Label;
                    if (Vn && label == "Battery") label = "Pin";
                    if (Vn && label == "Temp") label = "Nhi\u1ec7t \u0111\u1ed9";
                    if (Vn && label == "Fan") label = "Qu\u1ea1t";
                    Label chipLabel = PanelUi.Label(
                        label + ": " + chip.Value,
                        Typography.DescPt, Typography.Weight.Semibold, false);
                    chipLabel.BorderStyle = BorderStyle.FixedSingle;
                    chipLabel.Padding = new Padding(
                        Draw.SI(8), Draw.SI(3), Draw.SI(8), Draw.SI(3));
                    chipLabel.Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(4));
                    _tips.SetToolTip(chipLabel, chip.Tooltip ?? string.Empty);
                    _chipBar.Controls.Add(chipLabel);
                }
            }
            finally { _chipBar.ResumeLayout(true); }
        }

        void RefreshLiveStrings()
        {
            if (_pauseBtn == null) return;
            _pauseBtn.Text = _paused
                ? L("Resume", "Ti\u1ebfp t\u1ee5c")
                : L("Pause", "T\u1ea1m d\u1eebng");
            if (_ramGauge != null) _ramGauge.Title = L("Memory (RAM)", "B\u1ed9 nh\u1edb (RAM)");
            if (_diskGauge != null) _diskGauge.Title = L("Disk", "\u0110\u0129a");
            if (_netGauge != null) _netGauge.Title = L("Network", "M\u1ea1ng");
            if (_activityBtn != null) _activityBtn.Text = ActivityText();
            UpdateLiveDot();
            PinLiveFonts();
            Invalidate(true);
        }

        void UpdateLiveDot()
        {
            if (_liveDot == null) return;
            _liveDot.Text = _paused
                ? "\u25cb " + L("Paused", "T\u1ea1m d\u1eebng")
                : "\u25cf " + L("Live", "Tr\u1ef1c ti\u1ebfp");
            Palette palette = ThemeManager.Current;
            _liveDot.ForeColor = _paused ? palette.Warning : palette.Success;
        }

        // Standard ramp pin 18/13/10/9 for Live-tab controls, so
        // AutoScale cannot inflate them between theme/language passes.
        void PinLiveFonts()
        {
            Typography.Pin(_pauseBtn, Typography.ButtonPt, Typography.Weight.Semibold);
            Typography.Pin(_warningBtn, Typography.ButtonPt, Typography.Weight.Semibold);
            Typography.Pin(_helpBtn, Typography.ButtonPt, Typography.Weight.Semibold);
            Typography.Pin(_activityBtn, Typography.ButtonPt, Typography.Weight.Semibold);
            Typography.Pin(_liveDot, Typography.LabelPt, Typography.Weight.Semibold);
            Typography.Pin(_liveStatus, Typography.DescPt, Typography.Weight.Regular);
            Typography.Pin(_intervalCombo, Typography.LabelPt, Typography.Weight.Regular);
            if (_chipBar != null)
                foreach (Control chip in _chipBar.Controls)
                    Typography.Pin(chip, Typography.DescPt, Typography.Weight.Semibold);
        }

        protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
        {
            base.ScaleControl(factor, specified);
            PinLiveFonts();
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
                    _liveRoot.RowStyles[2].Height = Draw.SI(208);
                    _liveRoot.MinimumSize = new Size(0, Draw.SI(420));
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
                    _liveRoot.RowStyles[2].Height = Draw.SI(416);
                    _liveRoot.MinimumSize = new Size(0, Draw.SI(628));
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
                PanelUi.Label("Range", 10f, Typography.Weight.Regular, true), _daysCombo,
                PanelUi.Label("Category", 10f, Typography.Weight.Regular, true), _categoryCombo,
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
            _pauseBtn.Text = _paused
                ? L("Resume", "Ti\u1ebfp t\u1ee5c")
                : L("Pause", "T\u1ea1m d\u1eebng");
            UpdateLiveDot();
            if (_paused)
            {
                _timer.Stop();
                _liveStatus.Text = L("Paused \u2014 gauges frozen.",
                    "T\u1ea1m d\u1eebng \u2014 \u0111\u1ed3ng h\u1ed3 \u0111\u00e3 \u0111\u00f3ng b\u0103ng.");
            }
            else
            {
                _needsWarmup = true;
                _timer.Start();
                _liveStatus.Text = L("Warming up \u2014 taking first sample\u2026",
                    "\u0110ang kh\u1edfi \u0111\u1ed9ng \u2014 \u0111o m\u1eabu \u0111\u1ea7u ti\u00ean\u2026");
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
                _liveStatus.Text = L("Warming up \u2014 taking first sample\u2026", "\u0110ang kh\u1edfi \u0111\u1ed9ng \u2014 \u0111o m\u1eabu \u0111\u1ea7u ti\u00ean\u2026");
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
                            _liveStatus.Text = L("Sampling failed: ", "\u0110o th\u1ea5t b\u1ea1i: ") +
                                error.Message + L(" (retrying\u2026)", " (\u0111ang th\u1eed l\u1ea1i\u2026)");
                        AddActivity("Sampling failed: " + error.GetType().Name +
                            ": " + error.Message, true);
                        return;
                    }
                    if (snap != null) RenderSnapshot(snap);
                });
            });
        }

        void RenderSnapshot(SystemDashboardHelper.LiveSnapshot snap)
        {
            string warming = snap.WarmingUp ? "\u2026" : "N/A";
            string seeActivity = L("unavailable \u2014 see Activity",
                "kh\u00f4ng \u0111o \u0111\u01b0\u1ee3c \u2014 xem Ho\u1ea1t \u0111\u1ed9ng");
            // Each card: title + big value + EXACTLY one subline +
            // sparkline. Adapter names / explanations go to tooltip
            // and Activity, never as extra card lines.
            _cpuGauge.SetValue(snap.CpuPercent,
                snap.CpuPercent.HasValue ? Percent(snap.CpuPercent.Value) : warming,
                snap.CpuPercent.HasValue
                    ? Environment.ProcessorCount + L(" logical processors", " b\u1ed9 x\u1eed l\u00fd logic")
                    : snap.WarmingUp ? L("warming up\u2026", "\u0111ang kh\u1edfi \u0111\u1ed9ng\u2026")
                    : L("CPU ", "CPU ") + seeActivity);
            _ramGauge.SetValue(snap.MemoryUsedPercent,
                snap.MemoryUsedPercent.HasValue ? Percent(snap.MemoryUsedPercent.Value) : "N/A",
                snap.MemoryTotalBytes > 0
                    ? PanelUi.FormatBytes(snap.MemoryUsedBytes) + " / " +
                      PanelUi.FormatBytes(snap.MemoryTotalBytes)
                    : L("RAM ", "RAM ") + seeActivity);
            _diskGauge.SetValue(
                snap.DiskBusyPercent.HasValue ? Math.Min(100, snap.DiskBusyPercent.Value) : (double?)null,
                snap.DiskBusyPercent.HasValue ? Percent(Math.Min(100, snap.DiskBusyPercent.Value)) : warming,
                snap.DiskBytesPerSecond >= 0
                    ? PanelUi.FormatRate(snap.DiskBytesPerSecond) + L(" total I/O", " t\u1ed5ng I/O")
                    : L("Disk ", "\u0110\u0129a ") + seeActivity);
            bool netKnown = snap.NetworkReceivedPerSecond >= 0 &&
                            snap.NetworkSentPerSecond >= 0 &&
                            !double.IsNaN(snap.NetworkReceivedPerSecond) &&
                            !double.IsNaN(snap.NetworkSentPerSecond) &&
                            !double.IsInfinity(snap.NetworkReceivedPerSecond) &&
                            !double.IsInfinity(snap.NetworkSentPerSecond);
            double netTotal = netKnown
                ? snap.NetworkReceivedPerSecond + snap.NetworkSentPerSecond : 0;
            _netGauge.SetValue(snap.NetworkUtilizationPercent,
                snap.NetworkUtilizationPercent.HasValue
                    ? Percent(snap.NetworkUtilizationPercent.Value)
                    : netKnown ? PanelUi.FormatRate(netTotal) : warming,
                netKnown
                    ? "\u2193 " + PanelUi.FormatRate(snap.NetworkReceivedPerSecond) +
                      "  \u2191 " + PanelUi.FormatRate(snap.NetworkSentPerSecond)
                    : snap.WarmingUp ? L("warming up\u2026", "\u0111ang kh\u1edfi \u0111\u1ed9ng\u2026")
                    : L("Network ", "M\u1ea1ng ") + seeActivity);
            if (!string.IsNullOrEmpty(snap.AdapterSummary))
                _tips.SetToolTip(_netGauge,
                    L("Adapters: ", "Card m\u1ea1ng: ") + snap.AdapterSummary +
                    L("\nLink utilization plus download/upload rates. Near 100% means the link is the bottleneck.",
                      "\nM\u1ee9c d\u00f9ng \u0111\u01b0\u1eddng truy\u1ec1n v\u00e0 t\u1ed1c \u0111\u1ed9 t\u1ea3i xu\u1ed1ng/l\u00ean. G\u1ea7n 100% l\u00e0 \u0111i\u1ec3m ngh\u1ebdn."));

            if (!_paused)
            {
                _liveStatus.Text = L("Updated ", "C\u1eadp nh\u1eadt ") +
                    snap.TimestampLocal.ToString("HH:mm:ss", CultureInfo.InvariantCulture) +
                    " \u00b7 " + L("every ", "m\u1ed7i ") + (_timer.Interval / 1000) + " s" +
                    (snap.Warnings.Count > 0
                        ? " \u00b7 " + snap.Warnings.Count +
                          L(" warning(s)", " c\u1ea3nh b\u00e1o")
                        : string.Empty);
            }
            UpdateLiveDot();

            string warningKey = string.Join("|", snap.Warnings.ToArray());
            if (warningKey.Length > 0 && warningKey != _lastWarningKey)
            {
                _lastWarningKey = warningKey;
                foreach (string warning in snap.Warnings)
                    AddActivity("Warning: " + warning, true);
            }
            else if (warningKey.Length == 0)
            {
                _lastWarningKey = string.Empty;
            }
        }

        static string Percent(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return "N/A";
            return Math.Max(0, Math.Min(100, value))
                .ToString("0", CultureInfo.InvariantCulture) + "%";
        }

        void LoadSensorChips()
        {
            // WMI probes off the UI thread; chips are informational
            // only and a failure leaves honest N/A chips in place.
            Task.Run(() =>
            {
                List<GpuPeripheralDiagnosticsHelper.SensorChip> chips;
                try { chips = GpuPeripheralDiagnosticsHelper.SensorChips(); }
                catch
                {
                    chips = new List<GpuPeripheralDiagnosticsHelper.SensorChip>
                    {
                        new GpuPeripheralDiagnosticsHelper.SensorChip
                            { Label = "GPU", Value = "N/A", Tooltip = "GPU query failed." },
                        new GpuPeripheralDiagnosticsHelper.SensorChip
                            { Label = "Battery", Value = "N/A", Tooltip = "Battery query failed." },
                        new GpuPeripheralDiagnosticsHelper.SensorChip
                            { Label = "Temp", Value = "N/A", Tooltip = "N/A - never estimated." },
                        new GpuPeripheralDiagnosticsHelper.SensorChip
                            { Label = "Fan", Value = "N/A", Tooltip = "N/A - never estimated." }
                    };
                }
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    RenderChips(chips);
                    PinLiveFonts();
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
                PanelUi.Label("Type", 10f, Typography.Weight.Regular, true), _scanKindCombo,
                PanelUi.Label("Range", 10f, Typography.Weight.Regular, true), _scanDaysCombo,
                PanelUi.Button("Refresh Timeline", 155, ButtonKind.Primary, RefreshScanHistory),
                PanelUi.Button("Export CSV", 110, ButtonKind.Standard, ExportScanHistoryCsv)
            });
            root.Controls.Add(bar, 0, 1);
            _lvScanHistory = PanelUi.ListView(
                new[] { "Time (local)", "Type", "Title", "Status", "Detail" },
                new[] { 145, 110, 240, 220, 520 });
            root.Controls.Add(_lvScanHistory, 0, 2);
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
            PinLiveFonts();
            UpdateLiveDot();
            Invalidate(true);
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
