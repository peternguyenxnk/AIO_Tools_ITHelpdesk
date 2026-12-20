using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// OverviewPanel - Home / Overview category (v1.0.3 Batch 5, Modern
    /// Overview dashboard). First tab of the app: machine summary strip,
    /// health score with printed deductions + not-counted list, PASS/WARN/
    /// CRIT health cards, live severity bars with hatched warn/crit zones,
    /// and 60-second dual charts. Dashboard &amp; History stays as its own tab.
    ///
    /// UI only: collection + scoring live in OverviewHealthHelper, live
    /// sampling reuses SystemDashboardHelper.LiveMonitor through
    /// OverviewHealthHelper.LiveSampler. Painting reads ThemeManager.Current
    /// on every paint, so the Obsidian dark theme and the light theme are
    /// both respected; severity colors are green/cyan when healthy and an
    /// amber-to-red gradient plus badge when near-full/overloaded.
    /// </summary>
    public sealed class OverviewPanel : UserControl, IThemeable {
        /// <summary>Raised with a navigation target when Quick Cleanup
        /// ("cleaner") or a widget card/button is clicked. Targets:
        /// cleaner, diagnostics, yara, cis, restore, network, security.
        /// MainForm maps each target to its existing tab; tab order is
        /// never changed by navigation.</summary>
        public event Action<string> NavigateRequested;

        readonly ToolTip _tips = new ToolTip();
        readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer();
        readonly OverviewHealthHelper.LiveSampler _sampler =
            new OverviewHealthHelper.LiveSampler();

        Label _plainHeader;
        TableLayoutPanel _root;
        TableLayoutPanel _header;
        Label _titleLabel;
        Label _subtitleLabel;
        Label _adminBadge;
        FluentButton _cleanupBtn;
        FluentButton _refreshBtn;
        FluentButton _pauseBtn;
        Label _statusLabel;

        TableLayoutPanel _summaryGrid;
        TableLayoutPanel _scoreHealth;
        TableLayoutPanel _healthGrid;
        TableLayoutPanel _widgetsGrid;
        TableLayoutPanel _barsGrid;
        TableLayoutPanel _chartsGrid;

        OverviewCard[] _summaryCards;
        OverviewCard[] _healthCards;
        OverviewCard[] _widgetCards;
        FluentButton[] _widgetButtons;
        Panel[] _widgetHosts;
        LiveBar[] _bars;
        ScoreCard _scoreCard;
        DualChart _chartCpu;
        DualChart _chartEnv;

        OverviewHealthHelper.OverviewSnapshot _snapshot;
        OverviewHealthHelper.WidgetData _widgets;
        bool _collecting;
        bool _sampling;
        bool _paused;
        bool _needsWarmup = true;
        bool _staticLoaded;
        double? _lastRamPercent;
        int _lastScore = -1;
        int _layoutMode = -1; // 0 narrow, 1 medium, 2 wide
        double _diskScaleMbps = 100;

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

        public OverviewPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            // The panel itself scrolls; the host tab must not. Dock=Fill
            // inside an AutoScroll TabPage plus a huge MinimumSize made
            // the whole Overview render blank/off-screen on the owner
            // build. Root is docked Top with an explicit height below.
            AutoScroll = true;
            BackColor = ThemeManager.Current.WindowBg;
            _tips.InitialDelay = 450;
            _tips.AutoPopDelay = 14000;
            BuildUi();
            ApplyLayout();
            ApplyTheme(ThemeManager.Current);
            RefreshLanguage();

            _timer.Interval = 1000;
            _timer.Tick += (s, e) => SampleLive();
            // Realtime 1 s sampling runs only while Overview is the
            // visible tab: the timer itself stops when hidden (not
            // just guarded in SampleLive), so a background tab costs
            // no wake-ups, WMI queries or chart churn.
            if (Visible) _timer.Start();
            // No async work in the constructor before the handle exists
            // (Dashboard stuck-"Sampling..." lesson): start on handle /
            // visibility, and every entry point re-checks its guards.
            HandleCreated += (s, e) => { ApplyLayout(); EnsureStatic(); SampleLive(); };
            VisibleChanged += (s, e) =>
            {
                if (Visible)
                {
                    if (!_timer.Enabled) _timer.Start();
                    EnsureStatic();
                    SampleLive();
                }
                else
                {
                    _timer.Stop();
                    _needsWarmup = true;
                }
            };
            Resize += (s, e) => ApplyLayout();
        }

        // ---------------------------------------------------------- build

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));
            // Plain standard header, always visible with explicit
            // colors in both themes, docked top above the card root.
            // Even if card layout ever collapses, Overview is never a
            // blank page (owner report 2026-12-19).
            // High-contrast diagnostic header: light background + dark
            // text in BOTH themes, explicit height, docked top, always
            // in front. If Overview content ever fails, this bar (with
            // size/control diagnostic + log path on error) is what the
            // owner screenshots - the tab can never look silently blank.
            _plainHeader = new Label
            {
                Name = "overviewPlainHeader",
                Dock = DockStyle.Top,
                Height = Draw.SI(42),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = Typography.Get(13f, Typography.Weight.Semibold),
                ForeColor = Color.FromArgb(15, 23, 42),
                BackColor = Color.FromArgb(224, 242, 254),
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(Draw.SI(14), 0, 0, 0),
                Text = L("Overview - machine health at a glance",
                    "Tổng quan - sức khỏe máy trong một màn hình")
            };
            Controls.Add(_plainHeader);
            _root = new TableLayoutPanel
            {
                // Explicit bounds in ApplyLayout, not Dock=Top inside an
                // AutoScroll container (dock sizing there depends on the
                // scroll display rectangle and collapsed the root).
                Dock = DockStyle.None,
                ColumnCount = 1,
                RowCount = 7,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < 7; i++)
                _root.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(60)));

            _header = BuildHeader();
            _root.Controls.Add(_header, 0, 0);

            _summaryGrid = Grid();
            _summaryCards = new OverviewCard[8];
            Color[] summaryAccents =
            {
                Color.FromArgb(56, 189, 248), Color.FromArgb(167, 139, 250),
                Color.FromArgb(167, 139, 250), Color.FromArgb(34, 211, 238),
                Color.FromArgb(251, 146, 60), Color.FromArgb(244, 114, 182),
                Color.FromArgb(74, 222, 128), Color.FromArgb(251, 191, 36)
            };
            for (int i = 0; i < _summaryCards.Length; i++)
            {
                _summaryCards[i] = new OverviewCard(summaryAccents[i], true)
                { Dock = DockStyle.Fill };
            }
            _root.Controls.Add(_summaryGrid, 0, 1);

            _scoreCard = new ScoreCard { Dock = DockStyle.Fill };
            Hover(_scoreCard,
                "Health score: starts at 100 and subtracts only for probed problems (shutdowns, nearly-full system drive, disk SMART/health, battery wear, driver errors, RAM pressure, high temperature, disabled TPM). Anything the hardware does not expose is listed as not counted, never guessed.",
                "Điểm sức khỏe: bắt đầu từ 100 và chỉ trừ khi có bằng chứng đo được (tắt máy bất ngờ, ổ hệ thống gần đầy, SMART/sức khỏe ổ đĩa, chai pin, lỗi driver, RAM quá tải, nhiệt độ cao, TPM bị tắt). Phần cứng không cung cấp thông tin sẽ ghi là không tính, không đoán.");
            _scoreCard.Cursor = Cursors.Hand;
            _scoreCard.Click += (sender, e) =>
            {
                string body = L(
                    "Score starts at 100 and subtracts only for measured problems. Unavailable readings are not counted, never guessed.",
                    "Điểm bắt đầu từ 100 và chỉ trừ khi có vấn đề đo được. Thông tin không đọc được sẽ không tính, không đoán.");
                if (_snapshot != null && _snapshot.Deductions.Count > 0)
                {
                    body += "\r\n\r\n" + L("Deductions:", "Khoản trừ điểm:");
                    foreach (OverviewHealthHelper.Deduction d in _snapshot.Deductions)
                        body += "\r\n-" + d.Points + "  " +
                            (Vn ? d.TitleVn : d.TitleEn) + " - " +
                            (Vn ? d.DetailVn : d.DetailEn);
                }
                MessageBox.Show(body,
                    L("Health score", "Điểm sức khỏe"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            _healthGrid = Grid();
            _healthCards = new OverviewCard[6];
            for (int i = 0; i < _healthCards.Length; i++)
                _healthCards[i] = new OverviewCard(Color.FromArgb(74, 222, 128), false)
                { Dock = DockStyle.Fill };
            _scoreHealth = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            _root.Controls.Add(_scoreHealth, 0, 2);

            // Widget row: Benchmark/Diagnostics, YARA, CIS, Restore/
            // Undo, Network, Security posture. Real data only (see
            // OverviewHealthHelper.CollectWidgets); click card or its
            // button to open the owning tab. Classified separately
            // from the health cards so each widget is easy to trace.
            _widgetsGrid = Grid();
            _widgetCards = new OverviewCard[6];
            _widgetButtons = new FluentButton[6];
            _widgetHosts = new Panel[6];
            Color[] widgetAccents =
            {
                Color.FromArgb(167, 139, 250), Color.FromArgb(244, 114, 182),
                Color.FromArgb(56, 189, 248), Color.FromArgb(74, 222, 128),
                Color.FromArgb(34, 211, 238), Color.FromArgb(251, 191, 36)
            };
            string[] widgetTargets =
                { "diagnostics", "yara", "cis", "restore", "network", "security" };
            for (int i = 0; i < _widgetCards.Length; i++)
            {
                string target = widgetTargets[i];
                _widgetCards[i] = new OverviewCard(widgetAccents[i], false)
                { Dock = DockStyle.Fill, Cursor = Cursors.Hand };
                _widgetCards[i].Click += (sender, e) => Navigate(target);
                _widgetButtons[i] = PanelUi.Button(
                    WidgetButtonText(i), 150, ButtonKind.Subtle,
                    () => Navigate(target));
                _widgetButtons[i].Dock = DockStyle.Bottom;
                // Keep PanelUi.Button's measured height: forcing 30px
                // clipped two-line VN labels at high DPI.
                _widgetButtons[i].Margin = new Padding(Draw.SI(5), 0, Draw.SI(5), Draw.SI(5));
                _widgetHosts[i] = new Panel
                {
                    Dock = DockStyle.Fill,
                    Margin = new Padding(0),
                    Padding = new Padding(0)
                };
                _widgetHosts[i].Controls.Add(_widgetCards[i]);
                _widgetHosts[i].Controls.Add(_widgetButtons[i]);
            }
            _root.Controls.Add(_widgetsGrid, 0, 3);

            _barsGrid = Grid();
            _bars = new LiveBar[6];
            for (int i = 0; i < _bars.Length; i++)
                _bars[i] = new LiveBar { Dock = DockStyle.Fill };
            _root.Controls.Add(_barsGrid, 0, 4);

            _chartsGrid = Grid();
            _chartCpu = new DualChart { Dock = DockStyle.Fill };
            _chartEnv = new DualChart { Dock = DockStyle.Fill };
            Hover(_chartCpu,
                "Last 60 seconds: CPU load (%) and reported CPU clock (GHz). Hatched bands mark the warning (75-90%) and critical (90%+) zones.",
                "60 giây gần nhất: tải CPU (%) và xung nhịp CPU được báo cáo (GHz). Vùng gạch chéo là vùng cảnh báo (75-90%) và nghiêm trọng (90%+).");
            Hover(_chartEnv,
                "Last 60 seconds: temperature (disk sensor or ACPI thermal zone when exposed, otherwise no line), RAM load (%) and disk throughput (MB/s). A missing temperature line means no sensor is exposed - it is never estimated.",
                "60 giây gần nhất: nhiệt độ (cảm biến ổ đĩa hoặc vùng nhiệt ACPI nếu có, không có thì không vẽ đường), tải RAM (%) và thông lượng ổ đĩa (MB/s). Thiếu đường nhiệt độ nghĩa là không có cảm biến - không bao giờ ước lượng.");
            _root.Controls.Add(_chartsGrid, 0, 5);

            _statusLabel = PanelUi.Label(L("Loading overview…", "Đang tải tổng quan…"), 9f, Typography.Weight.Regular, true);
            _statusLabel.AutoSize = false;
            _statusLabel.Dock = DockStyle.Fill;
            _statusLabel.AutoEllipsis = true;
            _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            _root.Controls.Add(_statusLabel, 0, 6);

            Controls.Add(_root);
            _root.BringToFront();
            _plainHeader.BringToFront();
            SetPlaceholderCards();
        }

        static TableLayoutPanel Grid()
        {
            return new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
        }

        TableLayoutPanel BuildHeader()
        {
            TableLayoutPanel header = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            TableLayoutPanel titles = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Margin = new Padding(0),
                Padding = new Padding(Draw.SI(2), Draw.SI(2), 0, 0)
            };
            titles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            titles.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            titles.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            titles.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Label chip = PanelUi.Label("HOME / OVERVIEW", 8.5f, Typography.Weight.Semibold, false);
            chip.Tag = "accent";
            chip.Margin = new Padding(0);
            _titleLabel = PanelUi.Label("Overview", 17f, Typography.Weight.Display, false);
            _titleLabel.Margin = new Padding(0);
            _subtitleLabel = PanelUi.Label(string.Empty, 10f, Typography.Weight.Regular, true);
            _subtitleLabel.Margin = new Padding(0);
            _subtitleLabel.AutoSize = false;
            _subtitleLabel.Dock = DockStyle.Fill;
            _subtitleLabel.AutoEllipsis = true;
            titles.Controls.Add(chip, 0, 0);
            titles.Controls.Add(_titleLabel, 0, 1);
            titles.Controls.Add(_subtitleLabel, 0, 2);

            FlowLayoutPanel actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Margin = new Padding(0),
                Padding = new Padding(Draw.SI(8), Draw.SI(10), 0, 0)
            };
            _adminBadge = new Label
            {
                AutoSize = false,
                Width = Draw.SI(150),
                Height = Draw.SI(34),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = Typography.Get(9.5f, Typography.Weight.Semibold),
                Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(4)),
                BorderStyle = BorderStyle.FixedSingle
            };
            Hover(_adminBadge,
                "Whether this app is running with administrator rights (checked with WindowsPrincipal). Some readings and fixes need admin; this app normally runs elevated.",
                "Ứng dụng có đang chạy với quyền quản trị hay không (kiểm tra bằng WindowsPrincipal). Một số thông tin và sửa chữa cần quyền admin; ứng dụng này thường chạy nâng quyền.");
            _cleanupBtn = PanelUi.Button("Quick Cleanup", 150, ButtonKind.Primary,
                () => Navigate("cleaner"));
            Hover(_cleanupBtn,
                "Open the Cleaner tab to free space (temp files, browser caches, recycle bin). Nothing is deleted by this button itself.",
                "Mở tab Cleaner để giải phóng dung lượng (file tạm, cache trình duyệt, thùng rác). Nút này tự nó không xóa gì cả.");
            _refreshBtn = PanelUi.Button("Refresh", 100, ButtonKind.Standard, () => RefreshStatic(true));
            Hover(_refreshBtn,
                "Re-read machine summary, health score and cards now. Live bars/charts keep sampling every second.",
                "Đọc lại tóm tắt máy, điểm sức khỏe và các thẻ ngay bây giờ. Thanh/biểu đồ trực tiếp vẫn lấy mẫu mỗi giây.");
            _pauseBtn = PanelUi.Button("Pause", 90, ButtonKind.Standard, TogglePause);
            Hover(_pauseBtn,
                "Pause freezes the live bars and charts. Resume re-baselines so rates never span the paused period.",
                "Tạm dừng sẽ đóng băng thanh và biểu đồ trực tiếp. Tiếp tục sẽ lấy mốc mới để tốc độ không tính qua thời gian tạm dừng.");
            actions.Controls.Add(_adminBadge);
            // Overview supplements (approved): shortcuts only,
            // existing layout/cards unchanged.
            actions.Controls.Add(PanelUi.Button(L("Useful Commands", "Lệnh hữu ích"), 150, ButtonKind.Subtle, () => Navigate("useful-commands")));
            actions.Controls.Add(PanelUi.Button(L("Restore Point", "Điểm khôi phục"), 140, ButtonKind.Subtle, () => Navigate("restore")));
            actions.Controls.Add(PanelUi.Button(L("Security", "Bảo mật"), 110, ButtonKind.Subtle, () => Navigate("security")));
            actions.Controls.Add(_cleanupBtn);
            actions.Controls.Add(_refreshBtn);
            actions.Controls.Add(_pauseBtn);

            header.Tag = new Control[] { titles, actions };
            return header;
        }

        void Navigate(string target)
        {
            Action<string> handler = NavigateRequested;
            if (handler != null) handler(target);
        }

        static string WidgetButtonText(int index)
        {
            switch (index)
            {
                case 0: return L("Open Diagnostics", "Mở Chẩn đoán");
                case 1: return L("Open YARA Scanner", "Mở Máy quét YARA");
                case 2: return L("Open CIS Checklist", "Mở Danh sách CIS");
                case 3: return L("Open Restore & Undo", "Mở Khôi phục & Hoàn tác");
                case 4: return L("Open Network > Monitor", "Mở Mạng > Giám sát");
                default: return L("Open Account Security", "Mở Bảo mật tài khoản");
            }
        }

        void Hover(Control control, string en, string vn)
        {
            _tips.SetToolTip(control, L(en, vn));
        }

        // ---------------------------------------------------------- layout

        /// <summary>
        /// Responsive wrap: wide 8/6/6/2 columns, medium 4/3/3/2, narrow
        /// 2/2/2/1 with taller bounded rows and page scrolling (MinimumSize),
        /// so cards never stretch or clip at either extreme.
        /// </summary>
        void ApplyLayout()
        {
            if (_root == null || IsDisposed) return;
            int width = ClientSize.Width;
            // Blank Overview fix: before hosting/layout the panel can
            // report width 0 or the UserControl default 200x100 (owner
            // log: EnsureReady size=200x100, root 1200x4916). Treat
            // anything under a real content width as not laid out and
            // fall back to a medium width; the real Resize re-runs.
            if (width < Draw.SI(400)) width = Draw.SI(1100);
            int mode = width >= Draw.SI(1150) ? 2 : width >= Draw.SI(780) ? 1 : 0;
            bool modeChanged = mode != _layoutMode;
            _layoutMode = mode;
            if (!modeChanged)
            {
                // Same breakpoint: keep the populated grids, but still
                // refresh root height + scroll range for this width.
                int[] same = RowHeights(mode);
                int sameTotal = 0;
                for (int i = 0; i < same.Length; i++)
                {
                    _root.RowStyles[i].Height = Draw.SI(same[i]);
                    sameTotal += same[i];
                }
                PlaceRoot(sameTotal);
                return;
            }

            _root.SuspendLayout();
            try
            {
                Control[] headerParts = (Control[])_header.Tag;
                _header.Controls.Clear();
                _header.ColumnStyles.Clear();
                _header.RowStyles.Clear();
                int headerH, summaryH, scoreHealthH, widgetsH, barsH, chartsH;
                if (mode == 0)
                {
                    _header.ColumnCount = 1;
                    _header.RowCount = 2;
                    _header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                    _header.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    _header.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    _header.Controls.Add(headerParts[0], 0, 0);
                    _header.Controls.Add(headerParts[1], 0, 1);
                    // Titles + up to two wrapped action-button rows.
                    headerH = 156;
                    FillGrid(_summaryGrid, _summaryCards, 2);
                    summaryH = 4 * 98;
                    FillScoreHealth(1);
                    scoreHealthH = 258 + 3 * 132;
                    FillGrid(_healthGrid, _healthCards, 2);
                    FillGrid(_widgetsGrid, _widgetHosts, 2);
                    widgetsH = 3 * 150;
                    FillGrid(_barsGrid, _bars, 2);
                    barsH = 3 * 104;
                    FillGrid(_chartsGrid, new Control[] { _chartCpu, _chartEnv }, 1);
                    chartsH = 2 * 232;
                }
                else
                {
                    _header.ColumnCount = 2;
                    _header.RowCount = 1;
                    _header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                    _header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Draw.SI(560)));
                    _header.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
                    _header.Controls.Add(headerParts[0], 0, 0);
                    _header.Controls.Add(headerParts[1], 1, 0);
                    // Room for titles plus a second wrapped action row
                    // (measured buttons / VN labels at high DPI).
                    headerH = 96;
                    if (mode == 2)
                    {
                        FillGrid(_summaryGrid, _summaryCards, 8);
                        summaryH = 118;
                        FillScoreHealth(2);
                        scoreHealthH = 272;
                        FillGrid(_healthGrid, _healthCards, 3);
                        FillGrid(_widgetsGrid, _widgetHosts, 6);
                        widgetsH = 158;
                        FillGrid(_barsGrid, _bars, 6);
                        barsH = 118;
                        FillGrid(_chartsGrid, new Control[] { _chartCpu, _chartEnv }, 2);
                        chartsH = 248;
                    }
                    else
                    {
                        FillGrid(_summaryGrid, _summaryCards, 4);
                        summaryH = 2 * 104;
                        FillScoreHealth(2);
                        scoreHealthH = 288;
                        FillGrid(_healthGrid, _healthCards, 3);
                        FillGrid(_widgetsGrid, _widgetHosts, 3);
                        widgetsH = 2 * 150;
                        FillGrid(_barsGrid, _bars, 3);
                        barsH = 2 * 108;
                        FillGrid(_chartsGrid, new Control[] { _chartCpu, _chartEnv }, 2);
                        chartsH = 248;
                    }
                }
                int[] heights = { headerH, summaryH, scoreHealthH, widgetsH, barsH, chartsH, 30 };
                int total = 0;
                for (int i = 0; i < heights.Length; i++)
                {
                    _root.RowStyles[i].Height = Draw.SI(heights[i]);
                    total += heights[i];
                }
                // No MinimumSize on the panel/root: that fought the
                // host tab's scrolling. Explicit root height + the
                // panel's own AutoScrollMinSize is the whole contract.
                MinimumSize = Size.Empty;
                _root.MinimumSize = Size.Empty;
                PlaceRoot(total);
            }
            finally { _root.ResumeLayout(true); }
        }

        // Explicit root bounds below the plain header; width from the
        // real client width (fallback 1100 at first handle creation).
        void PlaceRoot(int totalLogical)
        {
            int width = ClientSize.Width;
            if (width < Draw.SI(400)) width = Draw.SI(1100);
            int rootWidth = Math.Max(Draw.SI(600),
                width - Padding.Horizontal);
            _root.Location = new Point(Padding.Left,
                Padding.Top + Draw.SI(42));
            _root.Size = new Size(rootWidth, Draw.SI(totalLogical));
            _root.Visible = true;
            AutoScrollMinSize = new Size(0,
                Draw.SI(totalLogical + 24) + Draw.SI(42));
        }

        static int[] RowHeights(int mode)
        {
            if (mode == 0) return new[] { 156, 4 * 98, 258 + 3 * 132, 3 * 150, 3 * 104, 2 * 232, 30 };
            if (mode == 2) return new[] { 96, 118, 272, 158, 118, 248, 30 };
            return new[] { 96, 2 * 104, 288, 2 * 150, 2 * 108, 248, 30 };
        }

        void FillScoreHealth(int columns)
        {
            _scoreHealth.Controls.Clear();
            _scoreHealth.ColumnStyles.Clear();
            _scoreHealth.RowStyles.Clear();
            if (columns == 2)
            {
                _scoreHealth.ColumnCount = 2;
                _scoreHealth.RowCount = 1;
                _scoreHealth.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36f));
                _scoreHealth.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64f));
                _scoreHealth.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
                _scoreHealth.Controls.Add(_scoreCard, 0, 0);
                _scoreHealth.Controls.Add(_healthGrid, 1, 0);
            }
            else
            {
                _scoreHealth.ColumnCount = 1;
                _scoreHealth.RowCount = 2;
                _scoreHealth.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                _scoreHealth.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(238)));
                _scoreHealth.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
                _scoreHealth.Controls.Add(_scoreCard, 0, 0);
                _scoreHealth.Controls.Add(_healthGrid, 0, 1);
            }
        }

        static void FillGrid(TableLayoutPanel grid, Control[] controls, int columns)
        {
            grid.SuspendLayout();
            try
            {
                grid.Controls.Clear();
                grid.ColumnStyles.Clear();
                grid.RowStyles.Clear();
                int rows = (controls.Length + columns - 1) / columns;
                grid.ColumnCount = columns;
                grid.RowCount = rows;
                for (int c = 0; c < columns; c++)
                    grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));
                for (int r = 0; r < rows; r++)
                    grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));
                for (int i = 0; i < controls.Length; i++)
                    grid.Controls.Add(controls[i], i % columns, i / columns);
            }
            finally { grid.ResumeLayout(true); }
        }

        // ---------------------------------------------------------- language

        /// <summary>Called by MainForm when the UI language changes.</summary>
        public void RefreshLanguage()
        {
            if (IsDisposed) return;
            _titleLabel.Text = L("Overview", "Tổng quan");
            if (_plainHeader != null)
                _plainHeader.Text = L("Overview - machine health at a glance",
                    "Tổng quan - sức khỏe máy trong một màn hình");
            _subtitleLabel.Text = L(
                "Machine health at a glance - score, live load and what needs attention.",
                "Sức khỏe máy trong một màn hình - điểm, tải trực tiếp và việc cần chú ý.");
            _cleanupBtn.Text = L("Quick Cleanup", "Dọn dẹp nhanh");
            _refreshBtn.Text = L("Refresh", "Làm mới");
            _pauseBtn.Text = _paused ? L("Resume", "Tiếp tục") : L("Pause", "Tạm dừng");
            UpdateAdminBadge(_snapshot != null
                ? _snapshot.IsAdministrator
                : OverviewHealthHelper.IsAdministrator());
            for (int i = 0; i < _widgetButtons.Length; i++)
                _widgetButtons[i].Text = WidgetButtonText(i);
            if (_snapshot != null) RenderSnapshot();
            else SetPlaceholderCards();
            RenderWidgets();
            _chartCpu.SetTitle(L("CPU load + reported clock - last 60 s",
                "Tải CPU + xung nhịp báo cáo - 60 giây gần nhất"));
            _chartEnv.SetTitle(L("Temperature + RAM + disk throughput - last 60 s",
                "Nhiệt độ + RAM + thông lượng ổ đĩa - 60 giây gần nhất"));
        }

        void UpdateAdminBadge(bool isAdmin)
        {
            Palette p = ThemeManager.Current;
            _adminBadge.Text = isAdmin
                ? L("Administrator", "Quản trị viên")
                : L("Standard user", "Người dùng thường");
            Color color = isAdmin
                ? (p.IsDark ? Color.FromArgb(74, 222, 128) : Color.FromArgb(22, 101, 52))
                : (p.IsDark ? Color.FromArgb(251, 191, 36) : Color.FromArgb(146, 64, 14));
            _adminBadge.Width = Math.Max(Draw.SI(150),
                TextRenderer.MeasureText(_adminBadge.Text, _adminBadge.Font).Width + Draw.SI(24));
            _adminBadge.Height = Math.Max(Draw.SI(34), _adminBadge.Font.Height + Draw.SI(14));
            _adminBadge.ForeColor = color;
            _adminBadge.BackColor = ColorMath.Blend(p.Layer1, color, p.IsDark ? 0.16 : 0.10);
        }

        void SetPlaceholderCards()
        {
            string[] titles =
            {
                L("Machine", "Máy"), "OS", "CPU", "RAM",
                L("Disk", "Ổ đĩa"), "GPU", L("Battery", "Pin"),
                L("System drive", "Ổ hệ thống")
            };
            for (int i = 0; i < _summaryCards.Length; i++)
                _summaryCards[i].SetData(titles[i], "—",
                    L("Reading…", "Đang đọc…"), string.Empty, 3, null);
            string[] health =
            {
                "CPU", "RAM", L("Disk health", "Sức khỏe ổ đĩa"),
                "C:", L("Battery", "Pin"), L("Drivers", "Driver")
            };
            for (int i = 0; i < _healthCards.Length; i++)
                _healthCards[i].SetData(health[i], "—",
                    L("Reading…", "Đang đọc…"), "INFO", 3, null);
            _scoreCard.SetData(-1, L("Reading machine…", "Đang đọc thông tin máy…"),
                new string[0], string.Empty);
            string[] widgetTitles =
            {
                L("Benchmark / Diagnostics", "Benchmark / Chẩn đoán"),
                "YARA", L("CIS Score", "Điểm CIS"),
                L("Restore / Undo", "Khôi phục / Hoàn tác"),
                L("Network", "Mạng"),
                L("Security Posture", "Tư thế bảo mật")
            };
            for (int i = 0; i < _widgetCards.Length; i++)
                _widgetCards[i].SetData(widgetTitles[i], "—",
                    L("Reading…", "Đang đọc…"), "INFO", 3, null);
            SetBarPlaceholders();
        }

        void SetBarPlaceholders()
        {
            string[] titles =
            {
                "CPU", L("Temperature", "Nhiệt độ"), "RAM",
                L("CPU clock", "Xung nhịp CPU"), L("Disk I/O", "Đọc/ghi ổ đĩa"),
                L("Battery", "Pin")
            };
            bool[] invert = { false, false, false, false, false, true };
            double[] warn = { 0.75, 0.70, 0.75, 1.01, 0.75, 0.20 };
            double[] crit = { 0.90, 0.85, 0.90, 1.01, 0.90, 0.10 };
            string[] hoverEn =
            {
                "CPU load across all logical processors. Brief spikes are normal; sustained 90%+ (red hatched zone) means something is saturating the machine.",
                "Disk sensor temperature, or ACPI thermal-zone temperature when that is all firmware exposes. '—' means no sensor is exposed; the value is never estimated.",
                "Physical memory in use. Sustained 90%+ causes paging to disk and general slowness.",
                "Reported CPU clock from Win32_Processor. Many firmwares report a fixed base clock here, so treat it as reported, not guaranteed boost.",
                "Total disk read+write throughput; the bar shows disk busy %. Sustained 90%+ busy with low throughput can mean a slow/failing drive or heavy scanning.",
                "Battery charge remaining. Low charge is the warning direction here (hatched zones on the left)."
            };
            string[] hoverVn =
            {
                "Tải CPU trên mọi bộ xử lý logic. Tăng vọt ngắn là bình thường; duy trì 90%+ (vùng gạch đỏ) nghĩa là có thứ đang làm máy quá tải.",
                "Nhiệt độ cảm biến ổ đĩa, hoặc vùng nhiệt ACPI nếu firmware chỉ cung cấp vậy. '—' nghĩa là không có cảm biến; giá trị không bao giờ được ước lượng.",
                "RAM vật lý đang dùng. Duy trì 90%+ gây tràn sang ổ đĩa và máy chậm nói chung.",
                "Xung nhịp CPU được báo cáo từ Win32_Processor. Nhiều firmware báo xung cơ bản cố định, hãy coi là giá trị báo cáo, không phải boost đảm bảo.",
                "Tổng thông lượng đọc+ghi ổ đĩa; thanh hiển thị % ổ bận. Bận 90%+ kéo dài mà thông lượng thấp có thể là ổ chậm/sắp hỏng hoặc đang quét nặng.",
                "Mức pin còn lại. Pin thấp là hướng cảnh báo ở đây (vùng gạch chéo bên trái)."
            };
            for (int i = 0; i < _bars.Length; i++)
            {
                _bars[i].Configure(titles[i], warn[i], crit[i], invert[i]);
                Hover(_bars[i], hoverEn[i], hoverVn[i]);
                _bars[i].SetValue(null, "—", L("warming up…", "đang khởi động…"));
            }
        }

        // ---------------------------------------------------------- static collect

        /// <summary>Called by MainForm on Shown / tab selection:
        /// force layout + theme + data so Overview is never blank.</summary>
        public void EnsureReady()
        {
            if (IsDisposed) return;
            try
            {
                BackColor = ThemeManager.Current.WindowBg;
                ForeColor = ThemeManager.Current.TextPrimary;
                ApplyTheme(ThemeManager.Current);
                _layoutMode = -1;
                ApplyLayout();
                AutoScrollPosition = Point.Empty;
                _root.Visible = true;
                _root.BringToFront();
                if (_plainHeader != null)
                {
                    _plainHeader.ForeColor = Color.FromArgb(15, 23, 42);
                    _plainHeader.BackColor = Color.FromArgb(224, 242, 254);
                    _plainHeader.Visible = true;
                    _plainHeader.BringToFront();
                    _plainHeader.Text = L(
                        "Overview - machine health at a glance",
                        "Tổng quan - sức khỏe máy trong một màn hình") +
                        "  |  " + ClientSize.Width + "x" + ClientSize.Height +
                        "  ·  " + CountControls(this) +
                        L(" controls  ·  ", " điều khiển  ·  ") +
                        (Visible ? L("visible", "đang hiển thị")
                                 : L("hidden - send logs: ", "đang ẩn - gửi log: ") +
                                   AppLog.LogDirectory);
                }
                if (Visible && !_timer.Enabled) _timer.Start();
                EnsureStatic();
                SampleLive();
                Invalidate(true);
                AppLog.Info("overview", "EnsureReady size=" + ClientSize.Width + "x" +
                    ClientSize.Height + " bounds=" + Bounds +
                    " parent=" + (Parent == null ? "null" : Parent.Name) +
                    " root=" + _root.Width + "x" + _root.Height +
                    " rootBounds=" + _root.Bounds +
                    " rootControls=" + _root.Controls.Count +
                    " controls=" + CountControls(this) +
                    " visible=" + Visible + " rootVisible=" + _root.Visible +
                    " headerVisible=" + (_plainHeader != null && _plainHeader.Visible) +
                    " headerBounds=" + (_plainHeader == null ? "null" : _plainHeader.Bounds.ToString()) +
                    " fore=" + ForeColor + " back=" + BackColor +
                    " scrollMin=" + AutoScrollMinSize.Height +
                    " scrollPos=" + AutoScrollPosition.X + "," + AutoScrollPosition.Y +
                    " staticLoaded=" + _staticLoaded);
            }
            catch (Exception ex)
            {
                AppLog.Error("OverviewPanel.EnsureReady", ex);
                if (_plainHeader != null)
                {
                    _plainHeader.BackColor = Color.FromArgb(254, 226, 226);
                    _plainHeader.ForeColor = Color.FromArgb(127, 29, 29);
                    _plainHeader.Visible = true;
                    _plainHeader.BringToFront();
                    _plainHeader.Text = L("Overview failed to load: ",
                        "Tổng quan tải thất bại: ") + ex.Message +
                        L("  |  Logs: ", "  |  Log: ") + AppLog.LogDirectory;
                }
                if (_statusLabel != null)
                    _statusLabel.Text = L("Overview failed to load: ", "Tổng quan tải thất bại: ") + ex.Message;
            }
        }

        static int CountControls(Control root)
        {
            int count = 0;
            foreach (Control child in root.Controls)
                count += 1 + CountControls(child);
            return count;
        }

        void EnsureStatic()
        {
            if (!_staticLoaded && !_collecting && IsHandleCreated)
                RefreshStatic(false);
        }

        void RefreshStatic(bool manual)
        {
            if (_collecting || IsDisposed) return;
            _collecting = true;
            _refreshBtn.Enabled = false;
            _statusLabel.Text = L("Reading machine summary and health…",
                "Đang đọc tóm tắt máy và sức khỏe…");
            Task.Run(() =>
            {
                OverviewHealthHelper.OverviewSnapshot snap = null;
                OverviewHealthHelper.WidgetData widgets = null;
                Exception error = null;
                Exception widgetError = null;
                // Independent sections: a widget-collect failure must
                // not lose the machine summary/health snapshot, and
                // vice versa. Each section keeps its placeholder /
                // error text instead of blanking the whole tab.
                try { snap = OverviewHealthHelper.Collect(); }
                catch (Exception ex) { error = ex; }
                try { widgets = OverviewHealthHelper.CollectWidgets(); }
                catch (Exception ex) { widgetError = ex; }
                PanelUi.Ui(this, () =>
                {
                    _collecting = false;
                    if (IsDisposed) return;
                    _refreshBtn.Enabled = true;
                    if (widgetError != null)
                    {
                        AppLog.Error("OverviewPanel.CollectWidgets", widgetError);
                        _widgets = null;
                        RenderWidgets();
                    }
                    else
                    {
                        _widgets = widgets;
                    }
                    if (error != null)
                    {
                        AppLog.Error("OverviewPanel.RefreshStatic", error);
                        _statusLabel.Text = L("Overview summary read failed (widgets/live sections still shown): ",
                            "Đọc tóm tắt tổng quan thất bại (phần widget/trực tiếp vẫn hiển thị): ") +
                            error.Message;
                        if (_widgets != null) RenderWidgets();
                        return;
                    }
                    _snapshot = snap;
                    _staticLoaded = true;
                    OverviewHealthHelper.Score(_snapshot, _lastRamPercent);
                    _lastScore = -1;
                    try { RenderSnapshot(); }
                    catch (Exception ex)
                    {
                        AppLog.Error("OverviewPanel.RenderSnapshot", ex);
                        _statusLabel.Text = L("Overview summary render failed: ",
                            "Hiển thị tóm tắt tổng quan thất bại: ") + ex.Message;
                    }
                    try { RenderWidgets(); }
                    catch (Exception ex)
                    {
                        AppLog.Error("OverviewPanel.RenderWidgets", ex);
                    }
                    _statusLabel.Text = L("Data updated ", "Dữ liệu cập nhật ") +
                            snap.CollectedLocal.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                });
            });
        }

        void RenderSnapshot()
        {
            OverviewHealthHelper.OverviewSnapshot s = _snapshot;
            if (s == null) return;
            UpdateAdminBadge(s.IsAdministrator);
            string giB = " GiB";

            SetSummary(0, L("Machine", "Máy"),
                s.MachineModel.Length > 0 ? s.MachineModel : s.MachineName,
                s.MachineModel.Length > 0 ? s.MachineName : L("computer name", "tên máy"));
            SetSummary(1, "OS", s.OsCaption, s.OsDetail);
            SetSummary(2, "CPU",
                s.CpuName.Length > 0 ? s.CpuName : L("Not exposed", "Không đọc được"),
                s.PhysicalCores > 0
                    ? s.PhysicalCores + L(" physical cores / ", " lõi vật lý / ") +
                      s.LogicalProcessors + L(" logical threads", " luồng logic") +
                      (s.MaxClockMhz > 0
                          ? " · " + L("reported max ", "tối đa báo cáo ") +
                            (s.MaxClockMhz / 1000.0).ToString("0.00", CultureInfo.InvariantCulture) + " GHz"
                          : string.Empty)
                    : s.LogicalProcessors + L(" logical threads", " luồng logic"));
            SetSummary(3, "RAM",
                s.RamTotalBytes > 0 ? GiB(s.RamTotalBytes) + giB : L("Not exposed", "Không đọc được"),
                s.RamModules > 0
                    ? s.RamModules + L(" stick(s)", " thanh") +
                      (s.RamType.Length > 0 ? " · " + s.RamType : string.Empty) +
                      (s.RamSpeedMhz > 0 ? " @ " + s.RamSpeedMhz + " MHz" : string.Empty)
                    : L("module detail not exposed", "không đọc được chi tiết thanh RAM"));
            SetSummary(4, s.DiskMedia.Length > 0 ? s.DiskMedia : L("Disk", "Ổ đĩa"),
                s.DiskModel.Length > 0 ? s.DiskModel : L("Not exposed", "Không đọc được"),
                (s.DiskInterface.Length > 0 ? s.DiskInterface + " · " : string.Empty) +
                (s.DiskCapacityBytes > 0
                    ? GiB(s.DiskCapacityBytes) + giB + " (" +
                      (s.DiskCapacityBytes / 1000000000.0).ToString("0.0", CultureInfo.InvariantCulture) +
                      L(" GB decimal - same disk)", " GB thập phân - cùng một ổ)")
                    : L("capacity not exposed", "không đọc được dung lượng")));
            SetSummary(5, "GPU",
                s.GpuName.Length > 0 ? s.GpuName : L("Not exposed", "Không đọc được"),
                s.GpuName.Length == 0
                    ? L("adapter not exposed by WMI (VM/basic display?) - not estimated",
                        "WMI không cung cấp card (VM/màn hình cơ bản?) - không ước lượng")
                    : (s.GpuDriver.Length > 0
                          ? L("driver ", "driver ") + s.GpuDriver
                          : L("driver not exposed", "không đọc được driver")) +
                      (s.GpuMemoryBytes > 0
                          ? " · " + L("reported memory ", "bộ nhớ báo cáo ") +
                            GiB(s.GpuMemoryBytes) + giB +
                            L(" (shared on integrated)", " (chia sẻ nếu tích hợp)")
                          : string.Empty));
            SetSummary(6, L("Battery", "Pin"),
                !s.BatteryPresent ? L("No battery", "Không có pin")
                    : s.BatteryPercent >= 0 ? s.BatteryPercent + "%" : "—",
                !s.BatteryPresent
                    ? L("desktop / VM - normal", "máy bàn / VM - bình thường")
                    : (Vn ? OverviewHealthHelper.BatteryStateVn(s.BatteryStatusCode)
                          : OverviewHealthHelper.BatteryStateEn(s.BatteryStatusCode)) +
                      (s.BatteryWearPercent >= 0
                          ? " · " + L("wear ", "chai ") +
                            s.BatteryWearPercent.ToString("0", CultureInfo.InvariantCulture) + "%"
                          : " · " + L("wear not exposed", "không đọc được độ chai")));
            double freePct = s.SystemDriveTotalBytes > 0
                ? 100.0 * s.SystemDriveFreeBytes / s.SystemDriveTotalBytes : -1;
            SetSummary(7, L("System drive", "Ổ hệ thống") + " " + s.SystemDriveLetter,
                freePct >= 0
                    ? GiB(s.SystemDriveFreeBytes) + giB + L(" free", " trống")
                    : L("Not exposed", "Không đọc được"),
                s.SystemDriveTotalBytes > 0
                    ? L("of ", "trên ") + GiB(s.SystemDriveTotalBytes) + giB + " · " +
                      freePct.ToString("0.0", CultureInfo.InvariantCulture) + L("% free", "% trống")
                    : string.Empty);

            RenderHealthCards(s, freePct);
            RenderScore(s);
        }

        void SetSummary(int index, string title, string value, string detail)
        {
            _summaryCards[index].SetData(title, value, detail, string.Empty, 3, null);
            _tips.SetToolTip(_summaryCards[index], title + "\r\n" + value + "\r\n" + detail);
        }

        void RenderHealthCards(OverviewHealthHelper.OverviewSnapshot s, double freePct)
        {
            // CPU / RAM cards show identity here; live % is in the bars below.
            _healthCards[0].SetData("CPU",
                s.PhysicalCores > 0
                    ? s.PhysicalCores + " / " + s.LogicalProcessors
                    : s.LogicalProcessors.ToString(CultureInfo.InvariantCulture),
                L("physical cores / logical threads. Identity only - not a health verdict; live load in the bar below.",
                  "lõi vật lý / luồng logic. Chỉ là thông tin - không phải kết luận sức khỏe; tải trực tiếp ở thanh bên dưới."),
                "INFO", 3, null);
            _healthCards[1].SetData("RAM",
                s.RamTotalBytes > 0 ? GiB(s.RamTotalBytes) + " GiB" : "—",
                (s.RamModules > 0 ? s.RamModules + L(" stick(s). ", " thanh. ") : string.Empty) +
                L("Live use in the bar below.", "Mức dùng trực tiếp ở thanh bên dưới."),
                !_lastRamPercent.HasValue ? "INFO"
                    : _lastRamPercent.Value >= 95 ? "CRIT"
                    : _lastRamPercent.Value >= 90 ? "WARN" : "PASS",
                !_lastRamPercent.HasValue ? 3
                    : _lastRamPercent.Value >= 95 ? 2
                    : _lastRamPercent.Value >= 90 ? 1 : 0,
                _lastRamPercent.HasValue ? (double?)(_lastRamPercent.Value / 100.0) : null);

            string diskBadge; int diskSeverity;
            if (s.SmartFailurePredicted || s.DiskHealthStatus == 2)
            { diskBadge = "CRIT"; diskSeverity = 2; }
            else if (s.DiskHealthStatus == 1) { diskBadge = "WARN"; diskSeverity = 1; }
            else if (s.DiskHealthStatus == 0)
            { diskBadge = "PASS"; diskSeverity = 0; }
            else if (s.SmartExposed)
            { diskBadge = "INFO"; diskSeverity = 3; }
            else { diskBadge = "INFO"; diskSeverity = 3; }
            _healthCards[2].SetData(L("Disk health", "Sức khỏe ổ đĩa"),
                diskBadge == "PASS" ? L("Healthy", "Khỏe")
                    : diskBadge == "WARN" ? L("Warning", "Cảnh báo")
                    : diskBadge == "CRIT" ? L("Failure risk", "Nguy cơ hỏng")
                    : L("Not exposed", "Không đọc được"),
                diskBadge == "INFO"
                    ? L("SMART/health not exposed by this disk/bus (common in VMs/USB). Not a failure sign by itself.",
                        "SMART/sức khỏe không được ổ/bus này cung cấp (thường gặp ở VM/USB). Tự nó không phải dấu hiệu hỏng.")
                    : (s.SmartExposed
                        ? L("SMART prediction + Windows Storage health checked.",
                            "Đã kiểm tra dự báo SMART + sức khỏe Windows Storage.")
                        : L("Windows Storage health checked; SMART prediction not exposed.",
                            "Đã kiểm tra sức khỏe Windows Storage; dự báo SMART không được cung cấp.")),
                diskBadge, diskSeverity, null);

            string cBadge = freePct < 0 ? "INFO" : freePct < 10 ? "CRIT" : freePct < 15 ? "WARN" : "PASS";
            int cSeverity = cBadge == "CRIT" ? 2 : cBadge == "WARN" ? 1 : cBadge == "PASS" ? 0 : 3;
            _healthCards[3].SetData(s.SystemDriveLetter,
                freePct >= 0
                    ? GiB(s.SystemDriveFreeBytes) + " / " + GiB(s.SystemDriveTotalBytes) + " GiB"
                    : "—",
                freePct >= 0
                    ? freePct.ToString("0.0", CultureInfo.InvariantCulture) +
                      L("% free. Below 15% warns, below 10% is critical - Quick Cleanup helps.",
                        "% trống. Dưới 15% cảnh báo, dưới 10% nghiêm trọng - Dọn dẹp nhanh sẽ giúp.")
                    : L("Free space not readable.", "Không đọc được dung lượng trống."),
                cBadge, cSeverity,
                freePct >= 0 ? (double?)(1.0 - freePct / 100.0) : null);

            string battBadge; int battSeverity; string battValue; string battDetail;
            if (!s.BatteryPresent)
            {
                battBadge = "INFO"; battSeverity = 3;
                battValue = L("No battery", "Không có pin");
                battDetail = L("Desktop/VM: battery health does not apply and is not counted in the score.",
                    "Máy bàn/VM: sức khỏe pin không áp dụng và không tính vào điểm.");
            }
            else if (s.BatteryHealthPercent < 0)
            {
                battBadge = "INFO"; battSeverity = 3;
                battValue = s.BatteryPercent >= 0 ? s.BatteryPercent + "%" : "—";
                battDetail = L("Charge shown; wear capacity not exposed by firmware, so wear is not counted.",
                    "Hiển thị mức sạc; firmware không cung cấp dung lượng chai nên không tính độ chai.");
            }
            else
            {
                battSeverity = s.BatteryHealthPercent < 60 ? 2
                    : s.BatteryHealthPercent < 80 ? 1 : 0;
                battBadge = battSeverity == 2 ? "CRIT" : battSeverity == 1 ? "WARN" : "PASS";
                battValue = L("health ", "sức khỏe ") +
                    s.BatteryHealthPercent.ToString("0", CultureInfo.InvariantCulture) + "%";
                battDetail = L("Wear ", "Chai ") +
                    s.BatteryWearPercent.ToString("0", CultureInfo.InvariantCulture) +
                    L("% (full-charge vs design). Below 80% health usually means plan replacement.",
                      "% (sạc đầy so với thiết kế). Dưới 80% thường nên lên kế hoạch thay pin.");
            }
            _healthCards[4].SetData(L("Battery", "Pin"), battValue, battDetail,
                battBadge, battSeverity,
                s.BatteryPresent && s.BatteryPercent >= 0
                    ? (double?)(s.BatteryPercent / 100.0) : null);

            string drvBadge = !s.DriverProbeOk ? "INFO"
                : s.DriverProblemCount >= 3 ? "CRIT"
                : s.DriverProblemCount > 0 ? "WARN" : "PASS";
            int drvSeverity = drvBadge == "CRIT" ? 2 : drvBadge == "WARN" ? 1 : drvBadge == "INFO" ? 3 : 0;
            _healthCards[5].SetData(L("Drivers", "Driver"),
                !s.DriverProbeOk
                    ? L("Probe failed", "Kiểm tra thất bại")
                    : s.DriverProblemCount == 0
                    ? L("No errors", "Không có lỗi")
                    : s.DriverProblemCount + L(" problem(s)", " lỗi"),
                (s.DriverProblemNames.Count > 0
                    ? string.Join(", ", s.DriverProblemNames.ToArray()) + ". "
                    : string.Empty) +
                L("Disabled/not-connected devices (", "Thiết bị bị tắt/không kết nối (") +
                s.DriverDisabledOrAbsentCount +
                L(") are normal and excluded. Detail: Devices & Drivers tab.",
                  ") là bình thường và đã loại trừ. Chi tiết: tab Devices & Drivers."),
                drvBadge, drvSeverity, null);

            for (int i = 0; i < _healthCards.Length; i++)
            {
                OverviewCard card = _healthCards[i];
                _tips.SetToolTip(card, card.CardTitle + " [" + card.Badge + "]\r\n" +
                    card.CardValue + "\r\n" + card.CardDetail);
            }
        }

        void RenderScore(OverviewHealthHelper.OverviewSnapshot s)
        {
            List<string> lines = new List<string>();
            if (s.Deductions.Count == 0)
            {
                lines.Add(L("No deductions - every probed check passed.",
                    "Không bị trừ điểm - mọi kiểm tra đo được đều đạt."));
            }
            else
            {
                foreach (OverviewHealthHelper.Deduction d in s.Deductions)
                {
                    lines.Add("-" + d.Points + "  " + (Vn ? d.TitleVn : d.TitleEn) +
                        " - " + (Vn ? d.DetailVn : d.DetailEn));
                }
            }
            List<string> notCounted = Vn ? s.NotCountedVn : s.NotCountedEn;
            string notText = notCounted.Count == 0 ? string.Empty
                : L("Not counted: ", "Không tính: ") + string.Join("; ", notCounted.ToArray()) + ".";
            _scoreCard.SetData(s.Score,
                (Vn ? OverviewHealthHelper.GradeVn(s.Score)
                    : OverviewHealthHelper.GradeEn(s.Score)) +
                L("  ·  starts at 100, minus probed problems only",
                  "  ·  bắt đầu 100, chỉ trừ vấn đề đo được"),
                lines.ToArray(), notText);
            _lastScore = s.Score;
            _subtitleLabel.Text = L(
                "Machine health at a glance - score, live load and what needs attention.",
                "Sức khỏe máy trong một màn hình - điểm, tải trực tiếp và việc cần chú ý.") +
                (s.Deductions.Count > 0
                    ? "  ·  " + s.Deductions.Count +
                      L(" item(s) need attention", " mục cần chú ý")
                    : L("  ·  no probed issues", "  ·  không có vấn đề đo được"));
        }


        // ---------------------------------------------------------- widgets
        // One card per widget, classified in the same order as the
        // buttons/targets in BuildUi. Every value comes from
        // OverviewHealthHelper.CollectWidgets / the snapshot; unknown
        // renders as INFO + "Not run yet"/N/A, never a guessed score.

        void RenderWidgets()
        {
            if (_widgetCards == null) return;
            OverviewHealthHelper.WidgetData w = _widgets;
            OverviewHealthHelper.OverviewSnapshot s = _snapshot;
            if (w == null)
            {
                // Placeholders already set; keep titles in current language.
                if (s == null) return;
                w = new OverviewHealthHelper.WidgetData();
            }

            // 0 Benchmark / Diagnostics: last stored suite result.
            if (!w.DiagHasRun)
            {
                SetWidget(0, L("Benchmark / Diagnostics", "Benchmark / Chẩn đoán"),
                    L("Not run yet", "Chưa chạy"),
                    L("No diagnostics suite recorded. Open Diagnostics and run a suite; the last result will appear here.",
                      "Chưa ghi nhận bộ chẩn đoán nào. Mở Chẩn đoán và chạy một bộ; kết quả gần nhất sẽ hiện ở đây."),
                    "INFO", 3, null);
            }
            else
            {
                int total = (w.DiagPass > 0 ? w.DiagPass : 0) +
                    (w.DiagWarn > 0 ? w.DiagWarn : 0) +
                    (w.DiagFail > 0 ? w.DiagFail : 0);
                int sev = total == 0 ? 3 : w.DiagFail > 0 ? 2 : w.DiagWarn > 0 ? 1 : 0;
                SetWidget(0, L("Benchmark / Diagnostics", "Benchmark / Chẩn đoán"),
                    w.DiagStatus.Length > 0 ? w.DiagStatus : w.DiagTitle,
                    w.DiagTitle + " · " +
                    w.DiagLocal.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) +
                    L(". Pass rate is shown, not an invented benchmark score.",
                      ". Hiển thị tỉ lệ đạt, không phải điểm benchmark bịa."),
                    sev == 2 ? "CRIT" : sev == 1 ? "WARN" : sev == 3 ? "INFO" : "PASS", sev,
                    total > 0 && w.DiagPass >= 0
                        ? (double?)(w.DiagPass / (double)total) : null);
            }

            // 1 YARA: engine, rules, last recorded findings.
            if (!w.YaraEngineFound)
            {
                SetWidget(1, "YARA",
                    L("Engine not found", "Không tìm thấy engine"),
                    L("yara64.exe not found in tools\\ or PATH. Rules found: ",
                      "Không thấy yara64.exe trong tools\\ hoặc PATH. Số rule: ") +
                    (w.YaraRuleCount >= 0 ? w.YaraRuleCount.ToString(CultureInfo.InvariantCulture) : "—") +
                    L(". Open the scanner to set it up.", ". Mở máy quét để thiết lập."),
                    "WARN", 1, null);
            }
            else if (!w.YaraHasLast)
            {
                SetWidget(1, "YARA",
                    L("Not scanned yet", "Chưa quét"),
                    (w.YaraEngineVersion.Length > 0 ? w.YaraEngineVersion + " · " : string.Empty) +
                    w.YaraRuleCount + L(" rule file(s). No scan recorded yet.",
                        " file rule. Chưa ghi nhận lần quét nào."),
                    "INFO", 3, null);
            }
            else
            {
                int sev = w.YaraLastFindings > 0 ? 2 : w.YaraLastFindings == 0 ? 0 : 3;
                SetWidget(1, "YARA",
                    w.YaraLastFindings >= 0
                        ? w.YaraLastFindings + L(" match(es)", " kết quả khớp")
                        : L("Last scan recorded", "Đã ghi nhận lần quét"),
                    (w.YaraEngineVersion.Length > 0 ? w.YaraEngineVersion + " · " : string.Empty) +
                    w.YaraRuleCount + L(" rule file(s) · last ", " file rule · lần cuối ") +
                    w.YaraLastLocal.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                    sev == 2 ? "CRIT" : sev == 0 ? "PASS" : "INFO", sev, null);
            }

            // 2 CIS app score (existing helper probe, equal weights).
            if (!w.CisProbed || w.CisPercent < 0)
            {
                SetWidget(2, L("CIS Score", "Điểm CIS"), "N/A",
                    L("CIS probe returned no applicable controls. Open the checklist to see why.",
                      "Kiểm tra CIS không có mục áp dụng nào. Mở danh sách để xem lý do."),
                    "INFO", 3, null);
            }
            else
            {
                int sev = w.CisPercent >= 80 ? 0 : w.CisPercent >= 60 ? 1 : 2;
                SetWidget(2, L("CIS Score", "Điểm CIS"),
                    w.CisPercent + " / 100",
                    w.CisPass + L(" pass · ", " đạt · ") + w.CisFail +
                    L(" fail · ", " không đạt · ") + w.CisNotApplicable +
                    L(" N/A (excluded). App score over probed controls, not a CIS compliance claim.",
                      " N/A (đã loại). Điểm ứng dụng trên các mục đã kiểm, không phải tuyên bố tuân thủ CIS."),
                    sev == 0 ? "PASS" : sev == 1 ? "WARN" : "CRIT", sev,
                    w.CisPercent / 100.0);
            }

            // 3 Restore points + undoable changes.
            if (w.RestorePointCount < 0 && w.UndoableCount < 0)
            {
                SetWidget(3, L("Restore / Undo", "Khôi phục / Hoàn tác"), "N/A",
                    L("Restore-point list could not be read. Open Restore & Undo for detail.",
                      "Không đọc được danh sách điểm khôi phục. Mở Khôi phục & Hoàn tác để xem chi tiết."),
                    "INFO", 3, null);
            }
            else
            {
                bool restoreStale = w.RestoreHasLatest &&
                    (DateTime.Now - w.RestoreLatestLocal).TotalDays > 30;
                int sev = w.RestorePointCount == 0 || restoreStale ? 1 : 0;
                SetWidget(3, L("Restore / Undo", "Khôi phục / Hoàn tác"),
                    w.RestorePointCount >= 0
                        ? w.RestorePointCount + L(" restore point(s)", " điểm khôi phục")
                        : L("Points unknown", "Không rõ điểm khôi phục"),
                    (w.RestoreHasLatest
                        ? L("Latest ", "Mới nhất ") +
                          w.RestoreLatestLocal.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " · "
                        : string.Empty) +
                    (w.UndoableCount >= 0
                        ? w.UndoableCount + L(" undoable tweak change(s).",
                              " thay đổi tweak có thể hoàn tác.")
                        : L("Undo history unknown.", "Không rõ lịch sử hoàn tác.")) +
                    (w.RecentHas
                        ? L(" Recent: ", " Gần đây: ") + w.RecentTitle +
                          " · " + w.RecentLocal.ToString(
                              "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "."
                        : L(" No recorded activity yet.",
                            " Chưa có hoạt động ghi nhận.")),
                    sev == 1 ? "WARN" : "PASS", sev, null);
            }

            // 4 Network: primary adapter IP/gateway/gateway latency.
            if (w.NetIp.Length == 0)
            {
                SetWidget(4, L("Network", "Mạng"),
                    L("No active adapter", "Không có adapter hoạt động"),
                    L("No up adapter with IPv4 + gateway was found. Open Network > Monitor for detail.",
                      "Không thấy adapter đang hoạt động có IPv4 + gateway. Mở Giám sát mạng để xem chi tiết."),
                    "WARN", 1, null);
            }
            else
            {
                SetWidget(4, L("Network", "Mạng"), w.NetIp,
                    w.NetAdapter + L(" · gateway ", " · gateway ") + w.NetGateway +
                    (w.NetLatencyMs >= 0
                        ? " · " + w.NetLatencyMs + L(" ms to gateway", " ms tới gateway")
                        : L(" · gateway latency unknown", " · không rõ độ trễ gateway")) +
                    (w.NetSpeedBps > 0
                        ? " · " + (w.NetSpeedBps / 1000000) + " Mbps"
                        : string.Empty),
                    w.NetLatencyMs < 0 ? "INFO" : w.NetLatencyMs > 100 ? "WARN" : "PASS",
                    w.NetLatencyMs < 0 ? 3 : w.NetLatencyMs > 100 ? 1 : 0, null);
            }

            // 5 Security posture summary from probed snapshot + widgets.
            if (s == null)
            {
                SetWidget(5, L("Security Posture", "Tư thế bảo mật"), "—",
                    L("Reading…", "Đang đọc…"), "INFO", 3, null);
            }
            else
            {
                int issues = 0;
                List<string> notes = new List<string>();
                notes.Add(s.IsAdministrator
                    ? L("running as administrator", "đang chạy quyền quản trị")
                    : L("standard user", "người dùng thường"));
                if (s.TpmEnabled.HasValue && s.TpmActivated.HasValue)
                {
                    bool tpmOk = s.TpmEnabled.Value && s.TpmActivated.Value;
                    if (!tpmOk) issues++;
                    notes.Add(tpmOk ? L("TPM on", "TPM bật")
                        : L("TPM off/not activated", "TPM tắt/chưa kích hoạt"));
                }
                else notes.Add(L("TPM not counted", "TPM không tính"));
                if (s.DriverProblemCount > 0)
                {
                    issues++;
                    notes.Add(s.DriverProblemCount +
                        L(" driver problem(s)", " lỗi driver"));
                }
                if (w.CisProbed && w.CisFail > 0)
                {
                    // CIS fails must count toward the posture verdict;
                    // previously they were noted but severity stayed PASS.
                    issues++;
                    notes.Add(w.CisFail + L(" CIS fail(s)", " mục CIS không đạt"));
                }
                if (!s.DriverProbeOk)
                    notes.Add(L("driver probe failed (not counted)", "kiểm tra driver thất bại (không tính)"));
                if (w.YaraLastFindings > 0)
                {
                    issues++;
                    notes.Add(w.YaraLastFindings + L(" YARA match(es)", " kết quả YARA khớp"));
                }
                // Devices + Windows updates (real probed data only):
                if (s.DriverProbeOk && s.DriverProblemCount == 0)
                    notes.Add(L("devices OK", "thiết bị OK"));
                if (w.HotfixCount >= 0)
                {
                    notes.Add(w.HotfixCount +
                        L(" Windows update(s) listed", " bản cập nhật Windows") +
                        (w.HotfixHasLatest
                            ? L(", latest ", ", mới nhất ") +
                              (w.HotfixLatestId.Length > 0
                                  ? w.HotfixLatestId + " " : string.Empty) +
                              w.HotfixLatestLocal.ToString("yyyy-MM-dd",
                                  CultureInfo.InvariantCulture)
                            : string.Empty));
                    if (w.HotfixHasLatest &&
                        (DateTime.Now - w.HotfixLatestLocal).TotalDays > 60)
                    {
                        issues++;
                        notes.Add(L("no update installed in 60+ days - check Windows Update",
                            "60+ ngày chưa cài cập nhật - kiểm tra Windows Update"));
                    }
                }
                else notes.Add(L("updates not counted", "cập nhật không tính"));
                int sev = issues >= 2 ? 2 : issues == 1 ? 1 : 0;
                SetWidget(5, L("Security Posture", "Tư thế bảo mật"),
                    sev == 0 ? L("No probed issues", "Không có vấn đề đo được")
                        : issues + L(" issue(s) to review", " vấn đề cần xem"),
                    string.Join(" · ", notes.ToArray()) +
                    L(". Summary of probed signals only - open Account Security / CIS / YARA for detail.",
                      ". Chỉ tóm tắt tín hiệu đo được - mở Bảo mật tài khoản / CIS / YARA để xem chi tiết."),
                    sev == 0 ? "PASS" : sev == 1 ? "WARN" : "CRIT", sev, null);
            }
        }

        void SetWidget(int index, string title, string value, string detail,
            string badge, int severity, double? fraction)
        {
            _widgetCards[index].SetData(title, value, detail, badge, severity, fraction);
            _tips.SetToolTip(_widgetCards[index],
                title + " [" + badge + "]\r\n" + value + "\r\n" + detail +
                L("\r\nClick to open the owning tab.",
                  "\r\nBấm để mở tab tương ứng."));
        }

        static string GiB(long bytes)
        {
            if (bytes < 0) return "—";
            double gib = bytes / 1073741824.0;
            return gib.ToString(gib >= 100 ? "0" : "0.0", CultureInfo.InvariantCulture);
        }

        // ---------------------------------------------------------- live sampling

        void TogglePause()
        {
            _paused = !_paused;
            _pauseBtn.Text = _paused ? L("Resume", "Tiếp tục") : L("Pause", "Tạm dừng");
            if (_paused)
            {
                _statusLabel.Text = L("Paused - live bars/charts frozen. Press Resume to sample again.",
                    "Đã tạm dừng - thanh/biểu đồ trực tiếp đóng băng. Nhấn Tiếp tục để lấy mẫu lại.");
            }
            else
            {
                _needsWarmup = true;
                SampleLive();
            }
        }

        void SampleLive()
        {
            if (_paused || _sampling || IsDisposed || !IsHandleCreated || !Visible) return;
            _sampling = true;
            bool warmup = _needsWarmup;
            _needsWarmup = false;
            Task.Run(() =>
            {
                SystemDashboardHelper.LiveSnapshot snap = null;
                OverviewHealthHelper.LiveExtras extras = null;
                Exception error = null;
                try
                {
                    if (warmup)
                    {
                        _sampler.ResetBaselines();
                        Thread.Sleep(450);
                    }
                    snap = _sampler.Sample(out extras);
                }
                catch (Exception ex) { error = ex; }
                PanelUi.Ui(this, () =>
                {
                    _sampling = false;
                    if (IsDisposed) return;
                    if (error != null)
                    {
                        _needsWarmup = true;
                        if (!_paused)
                            _statusLabel.Text = L("Live sampling failed: ", "Lấy mẫu trực tiếp thất bại: ") +
                                error.Message + L(" (retrying…)", " (đang thử lại…)");
                        return;
                    }
                    if (snap != null && extras != null) RenderLive(snap, extras);
                });
            });
        }

        void RenderLive(SystemDashboardHelper.LiveSnapshot snap,
            OverviewHealthHelper.LiveExtras extras)
        {
            _lastRamPercent = snap.MemoryUsedPercent;

            _bars[0].SetValue(
                snap.CpuPercent.HasValue ? (double?)(snap.CpuPercent.Value / 100.0) : null,
                snap.CpuPercent.HasValue ? Pct(snap.CpuPercent.Value) : "—",
                snap.CpuPercent.HasValue
                    ? (_snapshot != null && _snapshot.LogicalProcessors > 0
                          ? _snapshot.LogicalProcessors
                          : Environment.ProcessorCount) +
                      L(" logical threads", " luồng logic")
                    : L("warming up / unavailable", "đang khởi động / không đọc được"));

            _bars[1].SetValue(
                extras.TemperatureC.HasValue
                    ? (double?)Math.Max(0, Math.Min(1, extras.TemperatureC.Value / 100.0)) : null,
                extras.TemperatureC.HasValue
                    ? extras.TemperatureC.Value.ToString("0", CultureInfo.InvariantCulture) + " °C"
                    : "—",
                extras.TemperatureC.HasValue
                    ? (Vn ? extras.TemperatureSourceVn : extras.TemperatureSourceEn) +
                      (extras.TemperatureMaxC.HasValue
                          ? " · max " + extras.TemperatureMaxC.Value.ToString("0", CultureInfo.InvariantCulture) + " °C"
                          : string.Empty)
                    : L("no disk/ACPI sensor exposed - not estimated",
                        "không có cảm biến ổ đĩa/ACPI - không ước lượng"));

            _bars[2].SetValue(
                snap.MemoryUsedPercent.HasValue
                    ? (double?)(snap.MemoryUsedPercent.Value / 100.0) : null,
                snap.MemoryUsedPercent.HasValue ? Pct(snap.MemoryUsedPercent.Value) : "—",
                snap.MemoryTotalBytes > 0
                    ? GiB(snap.MemoryUsedBytes) + " / " + GiB(snap.MemoryTotalBytes) + " GiB"
                    : L("memory sampling unavailable", "không lấy mẫu được RAM"));

            double? clockGhz = extras.ClockMhz.HasValue
                ? (double?)(extras.ClockMhz.Value / 1000.0) : null;
            double clockScale = _snapshot != null && _snapshot.MaxClockMhz > 0
                ? _snapshot.MaxClockMhz / 1000.0 : 5.0;
            _bars[3].SetValue(
                clockGhz.HasValue
                    ? (double?)Math.Max(0, Math.Min(1, clockGhz.Value / clockScale)) : null,
                clockGhz.HasValue
                    ? clockGhz.Value.ToString("0.00", CultureInfo.InvariantCulture) + " GHz"
                    : "—",
                clockGhz.HasValue
                    ? L("reported clock (may be fixed base)", "xung báo cáo (có thể là xung cơ bản cố định)")
                    : L("clock not exposed by firmware", "firmware không cung cấp xung nhịp"));

            double mbps = snap.DiskBytesPerSecond >= 0
                ? snap.DiskBytesPerSecond / 1048576.0 : -1;
            if (mbps > _diskScaleMbps) _diskScaleMbps = mbps;
            _bars[4].SetValue(
                snap.DiskBusyPercent.HasValue
                    ? (double?)(Math.Min(100, snap.DiskBusyPercent.Value) / 100.0) : null,
                mbps >= 0
                    ? mbps.ToString(mbps >= 100 ? "0" : "0.0", CultureInfo.InvariantCulture) + " MB/s"
                    : "—",
                snap.DiskBusyPercent.HasValue
                    ? L("busy ", "bận ") + Pct(Math.Min(100, snap.DiskBusyPercent.Value)) +
                      L(" (bar = busy %)", " (thanh = % bận)")
                    : L("disk counters unavailable (localized Windows?)",
                        "không có bộ đếm ổ đĩa (Windows bản địa hóa?)"));

            bool hasBattery = _snapshot != null && _snapshot.BatteryPresent;
            _bars[5].SetValue(
                extras.BatteryPercent.HasValue
                    ? (double?)(extras.BatteryPercent.Value / 100.0) : null,
                extras.BatteryPercent.HasValue ? extras.BatteryPercent.Value + "%" : "—",
                extras.BatteryPercent.HasValue
                    ? (Vn ? OverviewHealthHelper.BatteryStateVn(extras.BatteryStatusCode)
                          : OverviewHealthHelper.BatteryStateEn(extras.BatteryStatusCode))
                    : hasBattery
                        ? L("charge not exposed", "không đọc được mức sạc")
                        : L("no battery (desktop/VM)", "không có pin (máy bàn/VM)"));

            // 60-sample charts. Missing values stay missing (gap), never 0.
            _chartCpu.Push(0, snap.CpuPercent);
            _chartCpu.Push(1, clockGhz);
            _chartCpu.SetSeries(0, "CPU %", Color.FromArgb(167, 139, 250), 100,
                snap.CpuPercent.HasValue ? Pct(snap.CpuPercent.Value) : "—");
            _chartCpu.SetSeries(1, "GHz", Color.FromArgb(56, 189, 248), clockScale,
                clockGhz.HasValue
                    ? clockGhz.Value.ToString("0.00", CultureInfo.InvariantCulture) + " GHz" : "—");

            _chartEnv.Push(0, extras.TemperatureC);
            _chartEnv.Push(1, snap.MemoryUsedPercent);
            _chartEnv.Push(2, mbps >= 0 ? (double?)mbps : null);
            _chartEnv.SetSeries(0, "°C", Color.FromArgb(251, 146, 60), 100,
                extras.TemperatureC.HasValue
                    ? extras.TemperatureC.Value.ToString("0", CultureInfo.InvariantCulture) + " °C" : "—");
            _chartEnv.SetSeries(1, "RAM %", Color.FromArgb(34, 211, 238), 100,
                snap.MemoryUsedPercent.HasValue ? Pct(snap.MemoryUsedPercent.Value) : "—");
            _chartEnv.SetSeries(2, "MB/s", Color.FromArgb(74, 222, 128),
                Math.Max(50, _diskScaleMbps),
                mbps >= 0
                    ? mbps.ToString(mbps >= 100 ? "0" : "0.0", CultureInfo.InvariantCulture) + " MB/s"
                    : "—");

            // RAM pressure / temperature feed the score; re-render only on change.
            if (_snapshot != null)
            {
                if (extras.TemperatureC.HasValue)
                {
                    _snapshot.TemperatureC = extras.TemperatureC;
                    _snapshot.TemperatureMaxC = extras.TemperatureMaxC;
                    _snapshot.TemperatureIsDisk = extras.TemperatureIsDisk;
                    _snapshot.TemperatureSourceEn = extras.TemperatureSourceEn;
                    _snapshot.TemperatureSourceVn = extras.TemperatureSourceVn;
                }
                OverviewHealthHelper.Score(_snapshot, _lastRamPercent);
                if (_snapshot.Score != _lastScore) RenderSnapshot();
            }

            if (!_paused && !_collecting)
            {
                _statusLabel.Text = L("Live updated ", "Trực tiếp cập nhật ") +
                    snap.TimestampLocal.ToString("HH:mm:ss", CultureInfo.InvariantCulture) +
                    " · " + Environment.MachineName +
                    (_snapshot != null
                        ? L(" · summary read ", " · tóm tắt đọc lúc ") +
                          _snapshot.CollectedLocal.ToString("HH:mm:ss", CultureInfo.InvariantCulture)
                        : string.Empty) +
                    (snap.Warnings.Count > 0
                        ? " · " + snap.Warnings.Count + L(" sampling warning(s)", " cảnh báo lấy mẫu")
                        : string.Empty);
                _tips.SetToolTip(_statusLabel, _statusLabel.Text);
            }
        }

        static string Pct(double value)
        {
            return value.ToString("0", CultureInfo.InvariantCulture) + "%";
        }

        public void ApplyTheme(Palette palette)
        {
            if (palette == null) return;
            PanelUi.ApplyTheme(this, palette);
            if (_plainHeader != null)
            {
                // Diagnostic header keeps fixed high contrast in both
                // themes (never recolored into invisibility).
                _plainHeader.ForeColor = Color.FromArgb(15, 23, 42);
                _plainHeader.BackColor = Color.FromArgb(224, 242, 254);
                _plainHeader.Visible = true;
                _plainHeader.BringToFront();
            }
            UpdateAdminBadge(_snapshot != null
                ? _snapshot.IsAdministrator
                : OverviewHealthHelper.IsAdministrator());
            Invalidate(true);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Stop();
                _timer.Dispose();
                _tips.Dispose();
                _sampler.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>Shared owner-draw helpers for the Overview cards/bars/charts.
    /// Every brush/pen/path created here is disposed by its caller via using;
    /// fonts come from the shared Typography cache and are never disposed.</summary>
    internal static class OverviewPaint {
        internal static Color SeverityColor(Palette p, int severity)
        {
            if (severity == 0)
                return p.IsDark ? Color.FromArgb(74, 222, 128) : Color.FromArgb(22, 101, 52);
            if (severity == 1)
                return p.IsDark ? Color.FromArgb(251, 191, 36) : Color.FromArgb(180, 83, 9);
            if (severity == 2) return p.Danger;
            return p.IsDark ? Color.FromArgb(56, 189, 248) : Color.FromArgb(2, 132, 199);
        }

        internal static Color EffectiveAccent(Palette p, Color accent)
        {
            Color a = accent.IsEmpty ? p.Accent : accent;
            return p.IsDark ? a : ColorMath.Blend(a, Color.Black, 0.28);
        }

        internal static GraphicsPath Rounded(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = Math.Max(2, Math.Min(radius * 2, Math.Min(rect.Width, rect.Height)));
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        internal static void CardBackground(Graphics g, Rectangle bounds, Palette p, Color accent)
        {
            Rectangle card = new Rectangle(bounds.X, bounds.Y,
                Math.Max(1, bounds.Width - 1), Math.Max(1, bounds.Height - 1));
            using (GraphicsPath path = Rounded(card, Draw.SI(12)))
            using (LinearGradientBrush fill = new LinearGradientBrush(card,
                ColorMath.Blend(p.Layer1, accent, p.IsDark ? 0.13 : 0.07), p.Layer1, 90f))
            using (Pen border = new Pen(Color.FromArgb(120, accent), 1.2f))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }
            // Focal accent rail on the left edge.
            using (SolidBrush rail = new SolidBrush(Color.FromArgb(200, accent)))
            {
                g.FillRectangle(rail, bounds.X + Draw.SI(1), bounds.Y + Draw.SI(12),
                    Math.Max(2, Draw.SI(3)), Math.Max(0, bounds.Height - Draw.SI(24)));
            }
        }

        internal static int Badge(Graphics g, Rectangle area, Palette p, string text, int severity)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            Color color = SeverityColor(p, severity);
            Font font = Typography.Get(8.5f, Typography.Weight.Semibold);
            int w = TextRenderer.MeasureText(text, font, Size.Empty,
                TextFormatFlags.NoPrefix).Width + Draw.SI(16);
            int h = Draw.SI(20);
            Rectangle chip = new Rectangle(area.Right - w, area.Y, w, h);
            using (GraphicsPath path = Rounded(chip, Draw.SI(10)))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(p.IsDark ? 52 : 34, color)))
            using (Pen edge = new Pen(Color.FromArgb(170, color)))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }
            TextRenderer.DrawText(g, text, font, chip, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            return w + Draw.SI(6);
        }

        internal static void Text(Graphics g, string text, Font font, Rectangle rect,
            Color color, TextFormatFlags flags)
        {
            if (rect.Width <= 0 || rect.Height <= 0) return;
            TextRenderer.DrawText(g, text ?? string.Empty, font, rect, color,
                flags | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>Summary/health card: title + badge, focal value, detail, optional severity bar.</summary>
    internal sealed class OverviewCard : Control, IThemeable {
        readonly Color _accent;
        readonly bool _compact;
        internal string CardTitle { get; private set; }
        internal string CardValue { get; private set; }
        internal string CardDetail { get; private set; }
        internal string Badge { get; private set; }
        int _severity = 3;
        double? _fraction;

        internal OverviewCard(Color accent, bool compact)
        {
            _accent = accent;
            _compact = compact;
            CardTitle = string.Empty;
            CardValue = "—";
            CardDetail = string.Empty;
            Badge = string.Empty;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            Margin = new Padding(Draw.SI(5));
            MinimumSize = new Size(Draw.SI(120), Draw.SI(72));
        }

        internal void SetData(string title, string value, string detail,
            string badge, int severity, double? fraction)
        {
            CardTitle = title ?? string.Empty;
            CardValue = string.IsNullOrEmpty(value) ? "—" : value;
            CardDetail = detail ?? string.Empty;
            Badge = badge ?? string.Empty;
            _severity = severity;
            _fraction = fraction.HasValue
                ? (double?)Math.Max(0, Math.Min(1, fraction.Value)) : null;
            Invalidate();
        }

        public void ApplyTheme(Palette palette)
        {
            if (palette != null) BackColor = palette.WindowBg;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Palette p = ThemeManager.Current;
            Rectangle b = ClientRectangle;
            if (b.Width < Draw.SI(50) || b.Height < Draw.SI(44)) return;
            Color accent = Badge.Length > 0
                ? OverviewPaint.SeverityColor(p, _severity)
                : OverviewPaint.EffectiveAccent(p, _accent);
            OverviewPaint.CardBackground(g, b, p, accent);

            int pad = Draw.SI(12);
            int x = b.X + pad + Draw.SI(4);
            int w = Math.Max(0, b.Width - pad * 2 - Draw.SI(4));
            Rectangle titleRect = new Rectangle(x, b.Y + Draw.SI(8), w, Draw.SI(20));
            int badgeW = OverviewPaint.Badge(g, titleRect, p, Badge, _severity);
            OverviewPaint.Text(g, CardTitle.ToUpperInvariant(),
                Typography.Get(9f, Typography.Weight.Semibold),
                new Rectangle(x, titleRect.Y, Math.Max(0, w - badgeW), titleRect.Height),
                accent,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

            int barH = _fraction.HasValue ? Draw.SI(8) : 0;
            // Value wraps to two lines (long machine/GPU/disk names were
            // ellipsised to "Parallels Internationa..." on one line) and
            // the font shrinks one step when the value is long, so the
            // full name stays readable; tooltip still carries full text.
            float valueSize = _compact ? 12.5f : 15f;
            if (CardValue.Length > 34) valueSize -= 2f;
            else if (CardValue.Length > 24) valueSize -= 1f;
            int detailY = b.Y + Draw.SI(66);
            int detailH = Math.Max(Draw.SI(22),
                b.Height - Draw.SI(74) - barH);
            OverviewPaint.Text(g, CardValue,
                Typography.Get(valueSize, Typography.Weight.Display),
                new Rectangle(x, b.Y + Draw.SI(28), w, Draw.SI(38)),
                _severity == 2 && Badge.Length > 0 ? p.Danger : p.TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.Top |
                TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
            OverviewPaint.Text(g, CardDetail,
                Typography.Get(9f, Typography.Weight.Regular),
                new Rectangle(x, detailY, w, detailH),
                p.TextSecondary,
                TextFormatFlags.Left | TextFormatFlags.Top |
                TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);

            if (_fraction.HasValue)
            {
                Rectangle track = new Rectangle(x, b.Bottom - Draw.SI(16), w, barH);
                using (GraphicsPath path = OverviewPaint.Rounded(track, Draw.SI(4)))
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(p.IsDark ? 90 : 60, p.TextSecondary)))
                    g.FillPath(bg, path);
                int fillW = (int)Math.Round(track.Width * _fraction.Value);
                if (fillW > 2)
                {
                    Rectangle fillRect = new Rectangle(track.X, track.Y, fillW, track.Height);
                    Color from = _severity >= 1 && _severity <= 2
                        ? OverviewPaint.SeverityColor(p, 1)
                        : Color.FromArgb(52, 211, 153);
                    Color to = _severity == 2 ? p.Danger
                        : _severity == 1 ? OverviewPaint.SeverityColor(p, 1)
                        : Color.FromArgb(34, 211, 238);
                    using (GraphicsPath path = OverviewPaint.Rounded(fillRect, Draw.SI(4)))
                    using (LinearGradientBrush fill = new LinearGradientBrush(
                        new Rectangle(track.X, track.Y, Math.Max(2, track.Width), track.Height),
                        from, to, 0f))
                        g.FillPath(fill, path);
                }
            }
        }
    }

    /// <summary>Health-score card: score ring + grade + deductions + not-counted.</summary>
    internal sealed class ScoreCard : Control, IThemeable {
        int _score = -1;
        string _grade = string.Empty;
        string[] _lines = new string[0];
        string _notCounted = string.Empty;

        internal ScoreCard()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            Margin = new Padding(Draw.SI(5));
            MinimumSize = new Size(Draw.SI(260), Draw.SI(200));
        }

        internal void SetData(int score, string grade, string[] lines, string notCounted)
        {
            _score = score;
            _grade = grade ?? string.Empty;
            _lines = lines ?? new string[0];
            _notCounted = notCounted ?? string.Empty;
            Invalidate();
        }

        public void ApplyTheme(Palette palette)
        {
            if (palette != null) BackColor = palette.WindowBg;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Palette p = ThemeManager.Current;
            Rectangle b = ClientRectangle;
            if (b.Width < Draw.SI(120) || b.Height < Draw.SI(90)) return;
            int severity = _score < 0 ? 3 : _score >= 75 ? 0 : _score >= 60 ? 1 : 2;
            Color accent = OverviewPaint.SeverityColor(p, severity);
            OverviewPaint.CardBackground(g, b, p, accent);

            int pad = Draw.SI(14);
            int ringSize = Math.Min(Draw.SI(132), Math.Max(Draw.SI(84), b.Height - Draw.SI(70)));
            Rectangle ring = new Rectangle(b.X + pad, b.Y + Draw.SI(34), ringSize, ringSize);
            float penW = Math.Max(8f, ringSize / 11f);
            int inset = (int)Math.Ceiling(penW / 2f) + 1;
            Rectangle arc = new Rectangle(ring.X + inset, ring.Y + inset,
                ring.Width - inset * 2, ring.Height - inset * 2);
            using (Pen track = new Pen(Color.FromArgb(p.IsDark ? 130 : 90, p.TextSecondary), penW)
                { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(track, arc, 135f, 270f);
            if (_score > 0)
            {
                using (LinearGradientBrush grad = new LinearGradientBrush(arc,
                    ColorMath.Blend(accent, Color.White, 0.35), accent, 45f))
                using (Pen value = new Pen(grad, penW)
                    { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(value, arc, 135f, (float)(270.0 * _score / 100.0));
            }
            OverviewPaint.Text(g, _score < 0 ? "—" : _score.ToString(CultureInfo.InvariantCulture),
                Typography.Get(30f, Typography.Weight.Display),
                new Rectangle(ring.X, ring.Y + ring.Height / 2 - Draw.SI(30), ring.Width, Draw.SI(42)),
                p.TextPrimary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            OverviewPaint.Text(g, "/ 100",
                Typography.Get(10f, Typography.Weight.Semibold),
                new Rectangle(ring.X, ring.Y + ring.Height / 2 + Draw.SI(12), ring.Width, Draw.SI(20)),
                p.TextSecondary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            int textX = ring.Right + Draw.SI(14);
            int textW = Math.Max(0, b.Right - pad - textX);
            if (textW < Draw.SI(90))
            {
                // Very narrow: text under the ring instead of squeezed beside it.
                textX = b.X + pad;
                textW = Math.Max(0, b.Width - pad * 2);
            }
            int textY = textW < Draw.SI(90) || textX == b.X + pad
                ? ring.Bottom + Draw.SI(6) : b.Y + Draw.SI(12);
            OverviewPaint.Text(g,
                OverviewPanelScoreTitle(),
                Typography.Get(9f, Typography.Weight.Semibold),
                new Rectangle(textX, textY, textW, Draw.SI(18)), accent,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            OverviewPaint.Text(g, _grade,
                Typography.Get(13f, Typography.Weight.Display),
                new Rectangle(textX, textY + Draw.SI(19), textW, Draw.SI(42)),
                p.TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.Top |
                TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);

            int lineY = textY + Draw.SI(64);
            int linesBottom = b.Bottom - Draw.SI(46);
            Font lineFont = Typography.Get(9.5f, Typography.Weight.Regular);
            for (int i = 0; i < _lines.Length; i++)
            {
                if (lineY >= linesBottom) break;
                string text = _lines[i];
                int remaining = _lines.Length - i;
                Size measured = TextRenderer.MeasureText(text, lineFont,
                    new Size(Math.Max(1, textW), int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                int lineH = Math.Max(Draw.SI(18), measured.Height + Draw.SI(3));
                bool last = lineY + lineH > linesBottom && remaining > 1;
                if (last)
                    text = text + "  (+" + (remaining - 1) + " more)";
                OverviewPaint.Text(g, text, lineFont,
                    new Rectangle(textX, lineY, textW,
                        Math.Min(lineH, Math.Max(0, linesBottom - lineY))),
                    p.TextSecondary,
                    TextFormatFlags.Left | TextFormatFlags.Top |
                    TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
                lineY += lineH;
                if (last) break;
            }
            if (_notCounted.Length > 0)
            {
                OverviewPaint.Text(g, _notCounted,
                    Typography.Get(8.5f, Typography.Weight.Regular),
                    new Rectangle(b.X + pad, b.Bottom - Draw.SI(40),
                        Math.Max(0, b.Width - pad * 2), Draw.SI(34)),
                    // TextSecondary, not TextDisabled: not-counted must
                    // stay readable on the light theme.
                    p.TextSecondary,
                    TextFormatFlags.Left | TextFormatFlags.Top |
                    TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
            }
        }

        static string OverviewPanelScoreTitle()
        {
            try
            {
                return OptionsHelper.CurrentOptions != null &&
                    OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN
                    ? "ĐIỂM SỨC KHỎE" : "HEALTH SCORE";
            }
            catch { return "HEALTH SCORE"; }
        }
    }

    /// <summary>
    /// Live severity bar: healthy green-to-cyan gradient, amber-to-red when
    /// in/near the hatched warn/crit zones, plus a PASS/WARN/CRIT badge.
    /// Hatched zones are owner-drawn with HatchBrush so thresholds read even
    /// before the fill reaches them.
    /// </summary>
    internal sealed class LiveBar : Control, IThemeable {
        string _title = string.Empty;
        string _value = "—";
        string _detail = string.Empty;
        double? _fraction;
        double _warnAt = 0.75;
        double _critAt = 0.90;
        bool _invert;

        internal LiveBar()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            Margin = new Padding(Draw.SI(5));
            MinimumSize = new Size(Draw.SI(140), Draw.SI(92));
        }

        internal void Configure(string title, double warnAt, double critAt, bool invert)
        {
            _title = title ?? string.Empty;
            _warnAt = warnAt;
            _critAt = critAt;
            _invert = invert;
            Invalidate();
        }

        internal void SetValue(double? fraction, string value, string detail)
        {
            _fraction = fraction.HasValue
                ? (double?)Math.Max(0, Math.Min(1, fraction.Value)) : null;
            _value = string.IsNullOrEmpty(value) ? "—" : value;
            _detail = detail ?? string.Empty;
            Invalidate();
        }

        int Severity
        {
            get
            {
                if (!_fraction.HasValue) return 3;
                if (_invert)
                    return _fraction.Value <= _critAt ? 2
                        : _fraction.Value <= _warnAt ? 1 : 0;
                return _fraction.Value >= _critAt ? 2
                    : _fraction.Value >= _warnAt ? 1 : 0;
            }
        }

        public void ApplyTheme(Palette palette)
        {
            if (palette != null) BackColor = palette.WindowBg;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Palette p = ThemeManager.Current;
            Rectangle b = ClientRectangle;
            if (b.Width < Draw.SI(70) || b.Height < Draw.SI(54)) return;
            int severity = Severity;
            Color accent = OverviewPaint.SeverityColor(p, severity);
            OverviewPaint.CardBackground(g, b, p, accent);

            int pad = Draw.SI(12);
            int x = b.X + pad + Draw.SI(4);
            int w = Math.Max(0, b.Width - pad * 2 - Draw.SI(4));
            Rectangle head = new Rectangle(x, b.Y + Draw.SI(8), w, Draw.SI(20));
            string badge = !_fraction.HasValue ? "INFO"
                : severity == 2 ? "CRIT" : severity == 1 ? "WARN" : "PASS";
            int badgeW = OverviewPaint.Badge(g, head, p, badge, severity);
            OverviewPaint.Text(g, _title.ToUpperInvariant(),
                Typography.Get(9f, Typography.Weight.Semibold),
                new Rectangle(x, head.Y, Math.Max(0, w - badgeW), head.Height),
                accent,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            OverviewPaint.Text(g, _value,
                Typography.Get(16f, Typography.Weight.Display),
                new Rectangle(x, b.Y + Draw.SI(29), w, Draw.SI(28)),
                severity == 2 ? p.Danger : p.TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

            Rectangle track = new Rectangle(x, b.Y + Draw.SI(62), w, Draw.SI(14));
            using (GraphicsPath path = OverviewPaint.Rounded(track, Draw.SI(7)))
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(p.IsDark ? 80 : 55, p.TextSecondary)))
                g.FillPath(bg, path);

            // Hatched threshold zones under the fill.
            if (_warnAt <= 1.0 && _critAt <= 1.0)
            {
                Color warn = OverviewPaint.SeverityColor(p, 1);
                Color crit = OverviewPaint.SeverityColor(p, 2);
                Rectangle warnZone, critZone;
                if (_invert)
                {
                    critZone = Zone(track, 0, _critAt);
                    warnZone = Zone(track, _critAt, _warnAt);
                }
                else
                {
                    warnZone = Zone(track, _warnAt, _critAt);
                    critZone = Zone(track, _critAt, 1.0);
                }
                Hatch(g, warnZone, warn, p);
                Hatch(g, critZone, crit, p);
            }

            if (_fraction.HasValue && _fraction.Value > 0)
            {
                int fillW = Math.Max(3, (int)Math.Round(track.Width * _fraction.Value));
                Rectangle fillRect = new Rectangle(track.X, track.Y, fillW, track.Height);
                Color from = severity == 0 ? Color.FromArgb(52, 211, 153)
                    : OverviewPaint.SeverityColor(p, 1);
                Color to = severity == 0 ? Color.FromArgb(34, 211, 238)
                    : severity == 1 ? Color.FromArgb(249, 115, 22)
                    : p.Danger;
                using (GraphicsPath path = OverviewPaint.Rounded(fillRect, Draw.SI(7)))
                using (LinearGradientBrush fill = new LinearGradientBrush(
                    new Rectangle(track.X, track.Y, Math.Max(2, track.Width), track.Height),
                    from, to, 0f))
                    g.FillPath(fill, path);
            }
            using (GraphicsPath path = OverviewPaint.Rounded(track, Draw.SI(7)))
            using (Pen edge = new Pen(Color.FromArgb(110, p.TextSecondary)))
                g.DrawPath(edge, path);

            OverviewPaint.Text(g, _detail,
                Typography.Get(9f, Typography.Weight.Regular),
                new Rectangle(x, track.Bottom + Draw.SI(4), w,
                    Math.Max(0, b.Bottom - track.Bottom - Draw.SI(8))),
                p.TextSecondary,
                TextFormatFlags.Left | TextFormatFlags.Top |
                TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
        }

        static Rectangle Zone(Rectangle track, double from, double to)
        {
            int x1 = track.X + (int)Math.Round(track.Width * Math.Max(0, Math.Min(1, from)));
            int x2 = track.X + (int)Math.Round(track.Width * Math.Max(0, Math.Min(1, to)));
            return new Rectangle(x1, track.Y, Math.Max(0, x2 - x1), track.Height);
        }

        static void Hatch(Graphics g, Rectangle zone, Color color, Palette p)
        {
            if (zone.Width <= 1 || zone.Height <= 1) return;
            using (HatchBrush hatch = new HatchBrush(HatchStyle.ForwardDiagonal,
                Color.FromArgb(p.IsDark ? 190 : 170, color),
                Color.FromArgb(p.IsDark ? 46 : 34, color)))
                g.FillRectangle(hatch, zone);
        }
    }

    /// <summary>
    /// 60-sample multi-series chart (dual/triple), owner-drawn: hatched
    /// warn/crit bands at 75/90% of scale, gridlines, legend with current
    /// values, gaps where a sensor value was missing (never plotted as 0).
    /// </summary>
    internal sealed class DualChart : Control, IThemeable {
        sealed class Series {
            public string Name = string.Empty;
            public Color Color = Color.Gray;
            public double Max = 100;
            public string Current = "—";
            public readonly Queue<double?> Values = new Queue<double?>();
        }

        readonly List<Series> _series = new List<Series>();
        string _title = string.Empty;

        internal DualChart()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            Margin = new Padding(Draw.SI(5));
            MinimumSize = new Size(Draw.SI(260), Draw.SI(180));
        }

        internal void SetTitle(string title)
        {
            _title = title ?? string.Empty;
            Invalidate();
        }

        Series Ensure(int index)
        {
            while (_series.Count <= index) _series.Add(new Series());
            return _series[index];
        }

        internal void Push(int index, double? value)
        {
            Series s = Ensure(index);
            s.Values.Enqueue(value);
            while (s.Values.Count > 60) s.Values.Dequeue();
        }

        internal void SetSeries(int index, string name, Color color, double max, string current)
        {
            Series s = Ensure(index);
            s.Name = name ?? string.Empty;
            s.Color = color;
            s.Max = max > 0 ? max : 100;
            s.Current = current ?? "—";
            Invalidate();
        }

        public void ApplyTheme(Palette palette)
        {
            if (palette != null) BackColor = palette.WindowBg;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Palette p = ThemeManager.Current;
            Rectangle b = ClientRectangle;
            if (b.Width < Draw.SI(120) || b.Height < Draw.SI(90)) return;
            OverviewPaint.CardBackground(g, b, p, p.Accent);

            int pad = Draw.SI(14);
            int x = b.X + pad + Draw.SI(4);
            int w = Math.Max(0, b.Width - pad * 2 - Draw.SI(4));
            OverviewPaint.Text(g, _title,
                Typography.Get(10f, Typography.Weight.Semibold),
                new Rectangle(x, b.Y + Draw.SI(9), w, Draw.SI(22)),
                p.TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

            // Legend with current values.
            int legendX = x;
            int legendY = b.Y + Draw.SI(34);
            foreach (Series s in _series)
            {
                Color color = OverviewPaint.EffectiveAccent(p, s.Color);
                using (SolidBrush dot = new SolidBrush(color))
                    g.FillEllipse(dot, legendX, legendY + Draw.SI(5), Draw.SI(9), Draw.SI(9));
                string text = s.Name + "  " + s.Current;
                Font font = Typography.Get(9.5f, Typography.Weight.Semibold);
                int textW = TextRenderer.MeasureText(text, font, Size.Empty,
                    TextFormatFlags.NoPrefix).Width;
                OverviewPaint.Text(g, text, font,
                    new Rectangle(legendX + Draw.SI(14), legendY,
                        Math.Max(0, b.Right - pad - legendX - Draw.SI(14)), Draw.SI(20)),
                    color,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                legendX += Draw.SI(14) + textW + Draw.SI(20);
                if (legendX > b.Right - Draw.SI(90)) break;
            }

            Rectangle plot = new Rectangle(x, legendY + Draw.SI(28), w,
                Math.Max(Draw.SI(40), b.Bottom - legendY - Draw.SI(52)));
            // Hatched warn (75-90%) and crit (90-100%) bands.
            HatchBand(g, plot, 0.75, 0.90, OverviewPaint.SeverityColor(p, 1), p);
            HatchBand(g, plot, 0.90, 1.0, OverviewPaint.SeverityColor(p, 2), p);
            using (Pen grid = new Pen(Color.FromArgb(p.IsDark ? 56 : 44, p.TextSecondary)))
            {
                for (int i = 0; i <= 4; i++)
                {
                    int y = plot.Bottom - (int)Math.Round(plot.Height * i / 4.0);
                    g.DrawLine(grid, plot.X, y, plot.Right, y);
                }
            }
            OverviewPaint.Text(g, "60 s",
                Typography.Get(8.5f, Typography.Weight.Regular),
                new Rectangle(plot.X, plot.Bottom + Draw.SI(3), Draw.SI(60), Draw.SI(16)),
                p.TextDisabled,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            OverviewPaint.Text(g, "now",
                Typography.Get(8.5f, Typography.Weight.Regular),
                new Rectangle(plot.Right - Draw.SI(60), plot.Bottom + Draw.SI(3),
                    Draw.SI(60), Draw.SI(16)),
                p.TextDisabled,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            foreach (Series s in _series)
            {
                if (s.Values.Count < 2) continue;
                double?[] values = s.Values.ToArray();
                Color color = OverviewPaint.EffectiveAccent(p, s.Color);
                // Right-aligned: newest sample at the right edge, older
                // samples enter from the left as the 60 s window fills.
                List<PointF> segment = new List<PointF>();
                for (int i = 0; i < values.Length; i++)
                {
                    if (!values[i].HasValue)
                    {
                        DrawSegment(g, segment, color);
                        segment.Clear();
                        continue;
                    }
                    float px = plot.Right - plot.Width *
                        (values.Length - 1 - i) / 59f;
                    double frac = Math.Max(0, Math.Min(1, values[i].Value / s.Max));
                    float py = plot.Bottom - (float)(plot.Height * frac);
                    segment.Add(new PointF(px, py));
                }
                DrawSegment(g, segment, color);
            }
        }

        static void DrawSegment(Graphics g, List<PointF> segment, Color color)
        {
            if (segment.Count == 0) return;
            if (segment.Count == 1)
            {
                using (SolidBrush dot = new SolidBrush(color))
                    g.FillEllipse(dot, segment[0].X - 2.5f, segment[0].Y - 2.5f, 5f, 5f);
                return;
            }
            using (Pen line = new Pen(color, 2f) { LineJoin = LineJoin.Round })
                g.DrawLines(line, segment.ToArray());
            PointF last = segment[segment.Count - 1];
            using (SolidBrush dot = new SolidBrush(color))
                g.FillEllipse(dot, last.X - 3f, last.Y - 3f, 6f, 6f);
        }

        static void HatchBand(Graphics g, Rectangle plot, double from, double to,
            Color color, Palette p)
        {
            int yTop = plot.Bottom - (int)Math.Round(plot.Height * to);
            int yBottom = plot.Bottom - (int)Math.Round(plot.Height * from);
            Rectangle band = new Rectangle(plot.X, yTop, plot.Width,
                Math.Max(0, yBottom - yTop));
            if (band.Width <= 1 || band.Height <= 1) return;
            using (HatchBrush hatch = new HatchBrush(HatchStyle.ForwardDiagonal,
                Color.FromArgb(p.IsDark ? 74 : 60, color),
                Color.FromArgb(p.IsDark ? 22 : 16, color)))
                g.FillRectangle(hatch, band);
        }
    }
}
