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
    /// YaraScannerPanel — Security / Threat Triage category.
    /// Tab 1: choose scan targets (folder, Downloads/Temp, Startup, running process).
    /// Tab 2: engine + rules\*.yar management (locate, import, validate).
    /// Tab 3: findings, hashes, ISO/IEC 27001 report export, quarantine action.
    /// Tab 4: quarantine list (restore / permanent delete) - Batch D item 11.
    /// Tab 5: versioned rule-pack update + weekly scheduled scan - items 12-13.
    /// Tab 6: offline URL/file check (lazy): heuristics, hash/signature/
    /// disguise, bundled YARA, targeted Defender, manual VirusTotal link.
    /// UI only: logic lives in YaraScannerHelper / YaraQuarantineHelper /
    /// YaraRulePackHelper / ScheduledYaraScanHelper.
    /// </summary>
    public sealed class YaraScannerPanel : UserControl, IThemeable {
        MoonTabs _tabs;
        TabPage _tabScan, _tabRules, _tabFindings, _tabQuarantine, _tabPackSchedule, _tabUrlFile;
        bool _urlFileLoadedOnce;
        internal void SelectUrlFileCheckTab()
        {
            if (_tabs != null && _tabUrlFile != null &&
                _tabs.TabPages.Contains(_tabUrlFile))
                _tabs.SelectedTab = _tabUrlFile;
        }
        readonly ToolTip _toolTip = new ToolTip();

        // Scan tab
        TextBox _targetPathBox;
        CheckBox _recursiveChk;
        NumericUpDown _timeoutNum, _maxSizeNum;
        FluentButton _scanBtn, _cancelBtn;
        PanelUi.BufferedListView _lvProcesses;
        TextBox _scanLog;
        Label _scanStatus;
        // Scan Targets layout (redesigned 2026-12-19): section cards
        // recolored after PanelUi.ApplyTheme (which resets every
        // container to WindowBg), wrapped muted labels whose
        // MaximumSize follows the card width, and a geometry-audit
        // size guard so the audit runs once per distinct size.
        TableLayoutPanel _scanRoot;
        readonly List<TableLayoutPanel> _scanSections =
            new List<TableLayoutPanel>();
        readonly List<Label> _scanWrapLabels = new List<Label>();
        Size _scanGeometrySize = Size.Empty;
        // Measured-layout state (2026-12-19 card-controls fix):
        // flow bars whose wrapped height is computed explicitly,
        // the path-row siblings used to size the textbox, and a
        // reentrancy guard (setting MinimumSize triggers layout).
        readonly List<FlowLayoutPanel> _scanFlowBars =
            new List<FlowLayoutPanel>();
        Label _pathLabel;
        FluentButton _browseFolderBtn, _browseFileBtn;
        bool _scanMeasuring;

        // Rules & engine tab
        TextBox _enginePathBox;
        Label _engineStatus;
        PanelUi.BufferedListView _lvRules;
        TextBox _rulesLog;

        // Findings tab
        PanelUi.BufferedListView _lvFindings;
        Label _findingsStatus;

        // Quarantine tab (item 11)
        PanelUi.BufferedListView _lvQuarantine;
        Label _quarantineStatus;

        // Rule pack & weekly scan tab (items 12-13, Task C catalog)
        Label _packStatus;
        ComboBox _catalogCombo;
        PanelUi.BufferedListView _lvPacks;
        TextBox _packUrlBox, _packHashBox;
        TextBox _packLog;
        ComboBox _scanDayCombo;
        DateTimePicker _scanTimePicker;
        Label _scheduleStatus;

        string _enginePath;
        CancellationTokenSource _scanCancellation;
        YaraScannerHelper.ScanResult _lastResult;
        // One scan at a time: double-click / quick-target / Startup
        // entry points stay clickable while _scanBtn is disabled, and
        // concurrent scans used to overwrite _scanCancellation and
        // _lastResult so Cancel and the verdict raced each other.
        bool _scanRunning;
        // Current verdict shown on BOTH status bars (scan tab +
        // findings tab). Stored so ApplyTheme can re-apply the verdict
        // colour after PanelUi.ApplyTheme resets every label colour.
        YaraScannerHelper.ScanVerdict _verdict = YaraScannerHelper.ScanVerdict.NotScanned;
        YaraScannerHelper.ScanVerdict _scheduleVerdict = YaraScannerHelper.ScanVerdict.NotScanned;
        bool _scheduleVerdictKnown;
        // Per-process YARA status (identity -> status/action), kept
        // across process-list refreshes. Identity is PID + name +
        // start time, so a recycled PID never inherits a verdict.
        // A process is only "No match" after a completed scan of that
        // process; never by default.
        readonly Dictionary<string, string[]> _processStatus =
            new Dictionary<string, string[]>();

        static string ProcessKey(YaraScannerHelper.ProcessInfo process)
        {
            return process.Id.ToString(CultureInfo.InvariantCulture) + "|" +
                   (process.Name ?? string.Empty) + "|" +
                   process.StartTimeUtcTicks.ToString(CultureInfo.InvariantCulture);
        }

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

        static string L(string en, string vn) { return I18n.Pick(en, vn); }

        static string StatusNoMatch { get { return L("\u2713 No match", "\u2713 Không khớp"); } }
        static string StatusMatch { get { return L("\u2715 Match \u2014 investigate", "\u2715 Khớp \u2014 cần điều tra"); } }
        static string StatusIncomplete { get { return L("\u26a0 Incomplete / error", "\u26a0 Chưa hoàn tất / lỗi"); } }
        static string StatusNotScanned { get { return L("\u25cb Not scanned yet", "\u25cb Chưa quét"); } }
        // Running is amber: the text deliberately carries the
        // Incomplete token PanelUi.StatusColor maps to Warning, in
        // both languages, because a running scan has no verdict yet
        // and must never look clean/green or stay grey.
        static string StatusRunning { get { return L("\u25d0 Scanning \u2014 incomplete until finished", "\u25d0 Đang quét \u2014 chưa hoàn tất"); } }

        static string StatusTextFor(YaraScannerHelper.ScanVerdict verdict)
        {
            switch (verdict)
            {
                case YaraScannerHelper.ScanVerdict.NoMatch: return StatusNoMatch;
                case YaraScannerHelper.ScanVerdict.Match: return StatusMatch;
                case YaraScannerHelper.ScanVerdict.Incomplete: return StatusIncomplete;
                case YaraScannerHelper.ScanVerdict.Running: return StatusRunning;
                default: return StatusNotScanned;
            }
        }

        static Color VerdictColor(YaraScannerHelper.ScanVerdict verdict, Palette palette)
        {
            switch (verdict)
            {
                case YaraScannerHelper.ScanVerdict.NoMatch: return palette.Success;
                case YaraScannerHelper.ScanVerdict.Match: return palette.Danger;
                case YaraScannerHelper.ScanVerdict.Incomplete:
                case YaraScannerHelper.ScanVerdict.Running: return palette.Warning;
                default: return palette.TextSecondary;
            }
        }

        /// <summary>
        /// Sets the verdict text + colour on both status bars at once.
        /// The bars are plain Labels (not owner-drawn list cells), so
        /// without this they stayed theme-grey for every verdict -
        /// the owner's "YARA status does not work" report.
        /// </summary>
        void SetVerdictBars(YaraScannerHelper.ScanVerdict verdict, string scanText, string findingsText)
        {
            _verdict = verdict;
            if (_scanStatus != null && scanText != null) _scanStatus.Text = scanText;
            // Longer verdict text wraps taller: re-measure the cards
            // so the status row is never allocated yesterday's height.
            if (scanText != null) MeasureScanLayout();
            if (_findingsStatus != null && findingsText != null) _findingsStatus.Text = findingsText;
            ApplyStatusColors(ThemeManager.Current);
            AppLog.Info("yara", "status verdict=" + YaraScannerHelper.VerdictToken(verdict));
        }

        void ApplyStatusColors(Palette palette)
        {
            if (palette == null) return;
            Color color = VerdictColor(_verdict, palette);
            if (_scanStatus != null) _scanStatus.ForeColor = color;
            if (_findingsStatus != null) _findingsStatus.ForeColor = color;
            if (_scheduleStatus != null && _scheduleVerdictKnown)
                _scheduleStatus.ForeColor = VerdictColor(_scheduleVerdict, palette);
        }

        public YaraScannerPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            BuildUi();
            ApplyTheme(ThemeManager.Current);
            RefreshEngine();
            RefreshRules();
            RefreshProcesses();
            // Async results that finish before the handle exists are dropped by PanelUi.Ui,
            // so refresh once the panel is actually shown.
            HandleCreated += (s, e) => { RefreshEngine(); RefreshProcesses(); RefreshQuarantine(); RefreshPackStatus(); RefreshScheduleVerdict(); };
            // Status bars carry long verdict sentences: wrap them to
            // the panel width instead of clipping off the right edge.
            Resize += (s, e) => WrapStatusLabels();
            SetVerdictBars(YaraScannerHelper.ScanVerdict.NotScanned, null, null);
            RefreshScheduleVerdict();
        }

        void WrapStatusLabels()
        {
            int width = Math.Max(Draw.SI(200), ClientSize.Width - Padding.Horizontal - Draw.SI(16));
            // _scanStatus lives in a section card: WrapScanLabels caps
            // it to the card content width, not the whole panel width.
            foreach (Label label in new[] { _findingsStatus, _scheduleStatus })
            {
                if (label != null && label.MaximumSize.Width != width)
                    label.MaximumSize = new Size(width, 0);
            }
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));
            _tabScan = BuildScanTab();
            _tabRules = BuildRulesTab();
            _tabFindings = BuildFindingsTab();
            _tabQuarantine = BuildQuarantineTab();
            _tabPackSchedule = BuildPackScheduleTab();
            _tabUrlFile = BuildUrlFileCheckTab();
            _tabs = PanelUi.Tabs(_tabScan, _tabRules, _tabFindings, _tabQuarantine, _tabPackSchedule, _tabUrlFile);
            _tabs.SelectedIndexChanged += (s, e) =>
            {
                if (_tabs.SelectedTab == _tabUrlFile && !_urlFileLoadedOnce)
                {
                    _urlFileLoadedOnce = true;
                    _tabUrlFile.Controls.Clear();
                    UrlFileCheckPanel panel = new UrlFileCheckPanel();
                    panel.Dock = DockStyle.Fill;
                    _tabUrlFile.Controls.Add(panel);
                }
            };
            Controls.Add(_tabs);
        }

        // ------------------------------------------------------------------ tab 1: scan

        TabPage BuildUrlFileCheckTab()
        {
            TabPage page = new TabPage(AboutContent.Pick(
                "6 · URL / File Check", "6 · Kiểm tra URL / Tệp",
                "6 · URL / 文件检查"));
            Label placeholder = new Label {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Text = AboutContent.Pick("Loading...",
                    "Đang tải...", "正在加载...")
            };
            page.Controls.Add(placeholder);
            return page;
        }

        TabPage BuildScanTab()
        {
            TabPage page = new TabPage(L("1 · Scan Targets", "1 · Mục tiêu quét"));
            // Root cause of the messy screenshot: the old root gave the
            // target area a fixed 80px row and the log/status a fixed
            // 104px row, while the wrapping toolbars inside them needed
            // more height at DPI / with long text, so buttons wrapped
            // under the next row and the verdict text clipped. Every
            // row below is AutoSize (measured) except the process list,
            // which takes the remaining height; nothing is allocated a
            // fixed text/button height. Standard padding 20, section
            // 13pt, label/button 10pt, description 9pt muted; only the
            // primary Scan button carries the accent colour.
            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                // Vertical scroll only: at short heights / high DPI
                // the measured cards + process minimum scroll
                // instead of clipping; horizontal never scrolls
                // because every row wraps or shrinks to the width.
                AutoScroll = true,
                ColumnCount = 1,
                RowCount = 4,
                Margin = new Padding(0),
                Padding = new Padding(Draw.SI(20), Draw.SI(12), Draw.SI(20), Draw.SI(12)),
                AccessibleName = L("YARA scan targets", "Mục tiêu quét YARA")
            };
            root.HorizontalScroll.Enabled = false;
            root.HorizontalScroll.Visible = false;
            _scanRoot = root;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // header
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // target + quick
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // options + scan + status
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));  // processes
            Panel scanHeader = PanelUi.Header(
                L("SECURITY / THREAT TRIAGE", "BẢO MẬT / PHÂN LOẠI MỐI ĐE DỌA"),
                L("YARA Malware & IOC Scanner", "Quét mã độc & IOC bằng YARA"),
                L("Scan a suspicious folder, Downloads/Temp, Startup items or a running process with your rules\\*.yar rule pack.",
                  "Quét thư mục đáng ngờ, Downloads/Temp, mục Startup hoặc tiến trình đang chạy bằng gói quy tắc rules\\*.yar của bạn."),
                ModuleKind.Security);
            // Header is Dock=Fill by factory default; in an AutoSize
            // root row that reports ~no preferred height (the card
            // collapse below), so anchor + AutoSize it instead.
            scanHeader.Dock = DockStyle.None;
            scanHeader.Anchor = AnchorStyles.Top | AnchorStyles.Left |
                AnchorStyles.Right;
            scanHeader.AutoSize = true;
            scanHeader.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            root.Controls.Add(scanHeader, 0, 0);

            // ---- Section 1: target path + quick targets ----
            TableLayoutPanel targetSection = ScanSection("YaraTargetSection",
                L("1 · Target path", "1 · Đường dẫn mục tiêu"),
                L("Type or browse to one folder/file, then press Scan Selected Target below. Quick targets start scanning immediately.",
                  "Gõ hoặc duyệt tới một thư mục/tệp, rồi bấm Quét mục tiêu đã chọn ở dưới. Mục tiêu nhanh bắt đầu quét ngay."),
                2);
            // Wrapping flow row, not a 4-column grid: at narrow
            // widths / high DPI the Browse buttons wrap below the
            // textbox instead of pushing it (or themselves) off the
            // card. MeasureScanLayout sizes the textbox to the
            // remaining width on wide cards.
            FlowLayoutPanel pathGrid = ScanFlowBar("YaraTargetPathRow");
            pathGrid.Margin = new Padding(0, 0, 0, Draw.SI(8));
            Label pathLabel = PanelUi.Label(
                L("Folder / file", "Thư mục / tệp"),
                Typography.LabelPt, Typography.Weight.Semibold, false);
            pathLabel.Margin = new Padding(0, Draw.SI(8), Draw.SI(10), Draw.SI(4));
            _pathLabel = pathLabel;
            _targetPathBox = new TextBox
            {
                Name = "YaraTargetPath",
                Width = Draw.SI(320),
                Height = Draw.SI(30),
                MinimumSize = new Size(Draw.SI(160), Draw.SI(30)),
                Font = Typography.GetMono(Typography.LabelPt, FontStyle.Regular),
                Margin = new Padding(0, Draw.SI(3), Draw.SI(8), 0),
                AccessibleName = L("Target folder or file path",
                                   "Đường dẫn thư mục hoặc tệp mục tiêu")
            };
            TipL(_targetPathBox,
                "What it is: the folder or file Scan Selected Target will scan.\nCaution: a match is an indicator to investigate, not proof of malware.",
                "Là gì: thư mục hoặc tệp mà Quét mục tiêu đã chọn sẽ quét.\nLưu ý: khớp là dấu hiệu cần điều tra, không phải bằng chứng mã độc.");
            FluentButton browseFolderBtn = PanelUi.Button(
                L("Browse Folder…", "Chọn thư mục…"), 140,
                ButtonKind.Standard, BrowseTargetFolder);
            browseFolderBtn.Name = "YaraBrowseFolder";
            browseFolderBtn.Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(4));
            _browseFolderBtn = browseFolderBtn;
            TipL(browseFolderBtn,
                "What it does: opens a folder picker and fills the target path.\nClick: nothing is scanned until you press Scan Selected Target.",
                "Là gì: mở hộp chọn thư mục và điền đường dẫn mục tiêu.\nKhi bấm: chưa quét gì đến khi bạn bấm Quét mục tiêu đã chọn.");
            FluentButton browseFileBtn = PanelUi.Button(
                L("Browse File…", "Chọn tệp…"), 125,
                ButtonKind.Standard, BrowseTargetFile);
            browseFileBtn.Name = "YaraBrowseFile";
            browseFileBtn.Margin = new Padding(0, 0, 0, Draw.SI(4));
            _browseFileBtn = browseFileBtn;
            TipL(browseFileBtn,
                "What it does: opens a file picker and fills the target path.\nClick: nothing is scanned until you press Scan Selected Target.",
                "Là gì: mở hộp chọn tệp và điền đường dẫn mục tiêu.\nKhi bấm: chưa quét gì đến khi bạn bấm Quét mục tiêu đã chọn.");
            pathGrid.Controls.AddRange(new Control[]
            {
                pathLabel, _targetPathBox, browseFolderBtn, browseFileBtn
            });
            targetSection.Controls.Add(pathGrid, 0, 2);

            // Segmented quick targets: equal-width neutral buttons in a
            // wrapping row (never accent/red; only Scan is primary).
            FlowLayoutPanel quickBar = ScanFlowBar("YaraQuickTargets");
            quickBar.Margin = new Padding(0);
            quickBar.Padding = new Padding(0);
            Label quickLabel = PanelUi.Label(
                L("Quick targets", "Mục tiêu nhanh"),
                Typography.LabelPt, Typography.Weight.Semibold, false);
            quickLabel.Margin = new Padding(0, Draw.SI(8), Draw.SI(12), Draw.SI(4));
            // Quick targets scan immediately (like Startup folders
            // already did). Only filling the path box left the
            // status grey and looked like the button did nothing.
            FluentButton downloadsBtn = SegmentButton("YaraQuickDownloads",
                "Downloads",
                () => { SetTarget(YaraScannerHelper.DownloadsFolder); ScanSelectedTarget(); });
            TipL(downloadsBtn,
                "What it does: fills the target path with your Downloads folder and scans it immediately.\nCaution: a match is an indicator to investigate, not proof of malware.",
                "Là gì: điền thư mục Downloads vào đường dẫn mục tiêu và quét ngay.\nLưu ý: khớp là dấu hiệu cần điều tra, không phải bằng chứng mã độc.");
            FluentButton tempBtn = SegmentButton("YaraQuickTemp", "Temp",
                () => { SetTarget(Path.GetTempPath()); ScanSelectedTarget(); });
            TipL(tempBtn,
                "What it does: fills the target path with the Windows Temp folder and scans it immediately.\nCaution: a match is an indicator to investigate, not proof of malware.",
                "Là gì: điền thư mục Temp của Windows vào đường dẫn mục tiêu và quét ngay.\nLưu ý: khớp là dấu hiệu cần điều tra, không phải bằng chứng mã độc.");
            FluentButton startupBtn = SegmentButton("YaraQuickStartup",
                L("Startup folders", "Thư mục Startup"), ScanStartup);
            TipL(startupBtn,
                "What it does: immediately scans the folders whose programs auto-run at logon.\nCaution: a match is an indicator to investigate, not proof of malware.",
                "Là gì: quét ngay các thư mục chương trình tự chạy khi đăng nhập.\nLưu ý: khớp là dấu hiệu cần điều tra, không phải bằng chứng mã độc.");
            FluentButton refreshBtn = SegmentButton("YaraRefreshProcesses",
                L("Refresh Processes", "Làm mới tiến trình"), RefreshProcesses);
            TipL(refreshBtn,
                "What it does: reloads the running-process list below.\nClick: nothing is scanned; double-click a process row to scan it.",
                "Là gì: tải lại danh sách tiến trình đang chạy ở dưới.\nKhi bấm: không quét gì; bấm đúp một dòng tiến trình để quét.");
            quickBar.Controls.AddRange(new Control[]
            {
                quickLabel, downloadsBtn, tempBtn, startupBtn, refreshBtn
            });
            targetSection.Controls.Add(quickBar, 0, 3);
            root.Controls.Add(targetSection, 0, 1);

            // ---- Section 2: options + primary action + status/verdict ----
            TableLayoutPanel scanSection = ScanSection("YaraScanSection",
                L("2 · Scan options", "2 · Tùy chọn quét"),
                L("Options apply to folder/file, quick-target and Startup scans. A process scan checks that process memory.",
                  "Tùy chọn áp dụng cho quét thư mục/tệp, mục tiêu nhanh và Startup. Quét tiến trình kiểm tra bộ nhớ của tiến trình đó."),
                4);
            FlowLayoutPanel optionsBar = ScanFlowBar("YaraScanOptions");
            optionsBar.Margin = new Padding(0, 0, 0, Draw.SI(6));
            optionsBar.Padding = new Padding(0);
            _recursiveChk = PanelUi.Check(
                L("Recursive (include subfolders)", "Quét thư mục con (đệ quy)"), true);
            _recursiveChk.Name = "YaraRecursive";
            _recursiveChk.Margin = new Padding(0, Draw.SI(7), Draw.SI(18), Draw.SI(4));
            TipL(_recursiveChk,
                "What it does: when ticked (default), a folder scan also checks every subfolder.\nCaution: unticking is faster but can miss files in subfolders.",
                "Là gì: khi được tick (mặc định), quét thư mục kiểm tra cả mọi thư mục con.\nLưu ý: bỏ tick nhanh hơn nhưng có thể sót tệp trong thư mục con.");
            _timeoutNum = MakeNumeric(20, 3600, 300);
            _timeoutNum.Name = "YaraTimeoutSeconds";
            _timeoutNum.AccessibleName = L("Timeout in seconds", "Thời gian chờ tính bằng giây");
            TipL(_timeoutNum,
                "What it is: engine timeout (-a) in seconds for each target, minimum 20. A single-path scan defaults to -a 20; folder scans default to 300 because -a aborts the whole directory scan. After it, the engine is killed cleanly and the verdict is Incomplete.",
                "Là gì: thời gian chờ engine (-a) theo giây cho mỗi mục tiêu, tối thiểu 20. Quét một đường dẫn mặc định -a 20; quét thư mục mặc định 300 vì -a hủy toàn bộ lần quét thư mục. Sau đó engine bị dừng sạch và kết luận là Chưa hoàn tất.");
            _maxSizeNum = MakeNumeric(1, 2048, 256);
            _maxSizeNum.Name = "YaraSkipFilesMb";
            _maxSizeNum.AccessibleName = L("Skip files larger than megabytes",
                                           "Bỏ qua tệp lớn hơn số megabyte");
            TipL(_maxSizeNum,
                "What it is: files larger than this size are skipped and reported as notes, never silently treated as clean.",
                "Là gì: tệp lớn hơn kích thước này bị bỏ qua và được báo thành ghi chú, không bao giờ âm thầm coi là sạch.");
            optionsBar.Controls.AddRange(new Control[]
            {
                _recursiveChk,
                OptionGroup(L("Timeout (seconds)", "Thời gian chờ (giây)"), _timeoutNum),
                OptionGroup(L("Skip files larger than (MB)", "Bỏ qua tệp lớn hơn (MB)"), _maxSizeNum)
            });
            scanSection.Controls.Add(optionsBar, 0, 2);

            FlowLayoutPanel actionBar = ScanFlowBar("YaraScanActions");
            actionBar.Margin = new Padding(0, 0, 0, Draw.SI(6));
            actionBar.Padding = new Padding(0);
            _scanBtn = PanelUi.Button(
                L("Scan Selected Target", "Quét mục tiêu đã chọn"), 220,
                ButtonKind.Primary, ScanSelectedTarget);
            _scanBtn.Name = "YaraScanSelectedTarget";
            _scanBtn.Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(4));
            TipL(_scanBtn,
                "What it does: scans the target path above with every ticked rule.\nCaution: no match means no rule matched, not a guarantee of safety.",
                "Là gì: quét đường dẫn mục tiêu ở trên bằng mọi quy tắc được tick.\nLưu ý: không khớp nghĩa là không quy tắc nào khớp, không đảm bảo an toàn tuyệt đối.");
            _cancelBtn = PanelUi.Button(
                L("Cancel", "Hủy"), 110, ButtonKind.Standard, CancelScan);
            _cancelBtn.Name = "YaraCancelScan";
            _cancelBtn.Margin = new Padding(0, 0, Draw.SI(12), Draw.SI(4));
            _cancelBtn.Enabled = false;
            TipL(_cancelBtn,
                "What it does: stops the running scan.\nCaution: a cancelled scan verdict is Incomplete, never clean.",
                "Là gì: dừng lần quét đang chạy.\nLưu ý: kết luận của lần quét bị hủy là Chưa hoàn tất, không bao giờ là sạch.");
            Label actionHint = PanelUi.Label(
                L("Quick targets and double-clicking a process also start a scan.",
                  "Mục tiêu nhanh và bấm đúp một tiến trình cũng bắt đầu quét."),
                Typography.DescPt, Typography.Weight.Regular, true);
            actionHint.Margin = new Padding(0, Draw.SI(9), 0, Draw.SI(4));
            _scanWrapLabels.Add(actionHint);
            actionBar.Controls.AddRange(new Control[]
            {
                _scanBtn, _cancelBtn, actionHint
            });
            scanSection.Controls.Add(actionBar, 0, 3);

            // Status / verdict: its own measured row, coloured by the
            // honest verdict model (grey/amber/green/red), then the log.
            TableLayoutPanel statusGrid = new TableLayoutPanel
            {
                // Anchored + AutoSize, never Dock=Fill in the
                // section's AutoSize row (collapse root cause).
                Dock = DockStyle.None,
                Anchor = AnchorStyles.Top | AnchorStyles.Left |
                    AnchorStyles.Right,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, Draw.SI(4)),
                Padding = new Padding(0)
            };
            statusGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            statusGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            statusGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Label statusTitle = PanelUi.Label(
                L("Status & verdict", "Trạng thái & kết luận"),
                Typography.LabelPt, Typography.Weight.Semibold, false);
            statusTitle.Margin = new Padding(0, Draw.SI(2), Draw.SI(10), 0);
            _scanStatus = PanelUi.Label(
                StatusNotScanned + L(" \u2014 ready. Choose a target and press Scan Selected Target, a quick target, or double-click a process.",
                                     " \u2014 sẵn sàng. Chọn mục tiêu và bấm Quét mục tiêu đã chọn, mục tiêu nhanh, hoặc bấm đúp một tiến trình."),
                Typography.LabelPt, Typography.Weight.Semibold, false);
            _scanStatus.Name = "YaraScanStatus";
            _scanStatus.Margin = new Padding(0, Draw.SI(2), 0, 0);
            _scanWrapLabels.Add(_scanStatus);
            statusGrid.Controls.Add(statusTitle, 0, 0);
            statusGrid.Controls.Add(_scanStatus, 1, 0);
            scanSection.Controls.Add(statusGrid, 0, 4);

            _scanLog = PanelUi.LogBox(L(
                "Select a folder/file above, or double-click a running process to scan its memory. " +
                "Green means a completed scan with no match; amber means incomplete; red means a match to investigate. " +
                "A YARA match is an indicator for investigation, not proof of compromise.",
                "Chọn thư mục/tệp ở trên, hoặc bấm đúp một tiến trình đang chạy để quét bộ nhớ của nó. " +
                "Xanh lá nghĩa là quét hoàn tất và không khớp; vàng nghĩa là chưa hoàn tất; đỏ nghĩa là có khớp cần điều tra. " +
                "Khớp YARA là dấu hiệu để điều tra, không phải bằng chứng đã bị xâm nhập."));
            _scanLog.Name = "YaraScanLog";
            _scanLog.Dock = DockStyle.None;
            _scanLog.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _scanLog.Height = Draw.SI(48);
            _scanLog.Margin = new Padding(0);
            scanSection.Controls.Add(_scanLog, 0, 5);
            root.Controls.Add(scanSection, 0, 2);

            // ---- Section 3: running processes (fills remaining height) ----
            TableLayoutPanel processSection = ScanSection("YaraProcessSection",
                L("3 · Running processes", "3 · Tiến trình đang chạy"),
                L("Double-click a process to scan its memory. Status is per process and only green after that process completed a scan with no match.",
                  "Bấm đúp một tiến trình để quét bộ nhớ của nó. Trạng thái theo từng tiến trình và chỉ xanh lá sau khi tiến trình đó quét hoàn tất mà không khớp."),
                1);
            processSection.RowStyles[2] = new RowStyle(SizeType.Percent, 100f);
            // Only this card fills: its root row is Percent, so the
            // list gets real height (why it alone stayed visible).
            processSection.Dock = DockStyle.Fill;
            processSection.AutoSize = false;
            processSection.Margin = new Padding(0);
            _lvProcesses = PanelUi.ListView(
                new[] { "PID", L("Process", "Tiến trình"), L("Status", "Trạng thái"),
                        L("Working Set", "Bộ nhớ làm việc"),
                        L("Executable Path", "Đường dẫn tệp chạy"),
                        L("Recommended Action", "Hành động đề xuất") },
                new[] { 70, 170, 190, 110, 380, 340 });
            _lvProcesses.Name = "YaraProcessList";
            _lvProcesses.MinimumSize = new Size(0, Draw.SI(140));
            _lvProcesses.Margin = new Padding(0);
            _lvProcesses.DoubleClick += (s, e) => ScanSelectedProcess();
            TipL(_lvProcesses,
                "What it does: lists running processes with their own YARA status.\nClick: double-click a row to scan that process memory after confirmation.",
                "Là gì: liệt kê tiến trình đang chạy kèm trạng thái YARA riêng của từng tiến trình.\nKhi bấm: bấm đúp một dòng để quét bộ nhớ tiến trình đó sau khi xác nhận.");
            processSection.Controls.Add(_lvProcesses, 0, 2);
            root.Controls.Add(processSection, 0, 3);

            root.Resize += (s, e) =>
            {
                WrapScanLabels();
                MeasureScanLayout();
                AuditScanGeometry();
            };
            page.Controls.Add(root);
            WrapScanLabels();
            MeasureScanLayout();
            return page;
        }

        // One section card: 13pt title + 9pt muted wrapped description
        // + caller content rows starting at row 2. All rows AutoSize
        // (measured); the process section swaps its content row to
        // Percent so the list fills the remaining height.
        TableLayoutPanel ScanSection(string name, string title, string desc,
            int contentRows)
        {
            TableLayoutPanel section = new TableLayoutPanel
            {
                Name = name,
                // Root cause of the owner screenshot (headings +
                // descriptions visible, every control in cards 1/2
                // missing, process table fine): the cards and their
                // content containers were Dock=Fill inside AutoSize
                // TableLayout rows. A Dock=Fill child reports ~zero
                // preferred height to an AutoSize row, so each card
                // was allocated only title+description+padding and
                // its controls were clipped inside; card 3 survived
                // only because its root row is Percent. Same defect
                // as License Commands rows (PROJECT_INSTRUCTIONS).
                // Fix: anchored AutoSize cards + explicit measured
                // MinimumSize per card/content row
                // (MeasureScanLayout), never Dock=Fill here.
                Dock = DockStyle.None,
                Anchor = AnchorStyles.Top | AnchorStyles.Left |
                    AnchorStyles.Right,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 2 + contentRows,
                Margin = new Padding(0, 0, 0, Draw.SI(10)),
                Padding = new Padding(Draw.SI(16), Draw.SI(10), Draw.SI(16), Draw.SI(10)),
                BackColor = ThemeManager.Current.Layer1,
                AccessibleName = title
            };
            section.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < section.RowCount; i++)
                section.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Label titleLabel = PanelUi.Label(title,
                Typography.SectionPt, Typography.Weight.Semibold, false);
            titleLabel.Margin = new Padding(0, 0, 0, Draw.SI(2));
            Label descLabel = PanelUi.Label(desc,
                Typography.DescPt, Typography.Weight.Regular, true);
            descLabel.Margin = new Padding(0, 0, 0, Draw.SI(8));
            _scanWrapLabels.Add(descLabel);
            section.Controls.Add(titleLabel, 0, 0);
            section.Controls.Add(descLabel, 0, 1);
            section.Paint += (s, e) =>
            {
                using (Pen pen = new Pen(ThemeManager.Current.Stroke))
                    e.Graphics.DrawRectangle(pen, 0, 0,
                        Math.Max(0, section.Width - 1),
                        Math.Max(0, section.Height - 1));
            };
            _scanSections.Add(section);
            return section;
        }

        // Equal-width neutral segment; wrapping flow moves whole
        // segments to the next line instead of clipping text.
        static FluentButton SegmentButton(string name, string text, Action onClick)
        {
            FluentButton button = PanelUi.Button(text, 168,
                ButtonKind.Standard, onClick);
            button.Name = name;
            button.Margin = new Padding(0, 0, Draw.SI(1), Draw.SI(4));
            return button;
        }

        // Label + input kept together so a wrapping options row never
        // splits a label from its numeric box.
        static TableLayoutPanel OptionGroup(string labelText, Control input)
        {
            TableLayoutPanel group = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0, 0, Draw.SI(18), Draw.SI(4)),
                Padding = new Padding(0)
            };
            group.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            group.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            group.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Label label = PanelUi.Label(labelText,
                Typography.LabelPt, Typography.Weight.Regular, true);
            label.Margin = new Padding(0, Draw.SI(7), Draw.SI(8), 0);
            input.Margin = new Padding(0, Draw.SI(3), 0, 0);
            group.Controls.Add(label, 0, 0);
            group.Controls.Add(input, 1, 0);
            return group;
        }


        // One wrapping content row inside a section card: anchored
        // + AutoSize (PanelUi.Toolbar defaults to Dock=Fill, which
        // collapses inside an AutoSize row), registered so
        // MeasureScanLayout can allocate its real wrapped height.
        FlowLayoutPanel ScanFlowBar(string name)
        {
            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Name = name;
            bar.Dock = DockStyle.None;
            bar.Anchor = AnchorStyles.Top | AnchorStyles.Left |
                AnchorStyles.Right;
            bar.AutoSize = true;
            bar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _scanFlowBars.Add(bar);
            return bar;
        }

        // Preferred size of one control at a width cap: AutoSize
        // controls measure their text, fixed controls keep their
        // measured-at-creation size (buttons/numerics/textbox/log).
        static Size PreferredAt(Control control, int widthCap)
        {
            if (control.AutoSize)
                return control.GetPreferredSize(new Size(
                    Math.Max(1, widthCap), 0));
            return control.Size;
        }

        // Height a wrapping flow bar needs at this content width,
        // simulating LeftToRight wrap with real child sizes and
        // margins. This is the allocation the old AutoSize row
        // failed to make for Dock=Fill bars.
        static int FlowWrappedHeight(FlowLayoutPanel bar, int width)
        {
            int x = 0, rowHeight = 0, total = bar.Padding.Vertical;
            foreach (Control child in bar.Controls)
            {
                if (!child.Visible) continue;
                Size size = PreferredAt(child, width);
                int w = size.Width + child.Margin.Horizontal;
                int h = size.Height + child.Margin.Vertical;
                if (x > 0 && x + w > width)
                {
                    total += rowHeight;
                    x = 0;
                    rowHeight = 0;
                }
                x += w;
                if (h > rowHeight) rowHeight = h;
            }
            return total + rowHeight;
        }

        // Height one section content row needs at this width.
        int ScanRowHeight(Control row, int width)
        {
            FlowLayoutPanel bar = row as FlowLayoutPanel;
            if (bar != null) return FlowWrappedHeight(bar, width);
            TableLayoutPanel grid = row as TableLayoutPanel;
            if (grid != null)
            {
                int height = grid.Padding.Vertical;
                foreach (Control child in grid.Controls)
                {
                    if (!child.Visible) continue;
                    int cap = child == _scanStatus
                        ? Math.Max(Draw.SI(200), width - Draw.SI(160))
                        : width;
                    int h = PreferredAt(child, cap).Height +
                        child.Margin.Vertical;
                    if (h + grid.Padding.Vertical > height)
                        height = h + grid.Padding.Vertical;
                }
                return height;
            }
            return PreferredAt(row, width).Height;
        }

        // Allocate every card its measured height: content rows get
        // an explicit MinimumSize (wrapped flow height / grid row /
        // log height) and each card's MinimumSize is padding +
        // title + wrapped description + content rows + margins.
        // Runs on resize and on verdict-text change, so narrow,
        // wide and DPI-scaled layouts all re-measure; the root
        // AutoScrollMinSize makes short windows scroll vertically
        // instead of clipping the process card.
        void MeasureScanLayout()
        {
            if (_scanRoot == null || _scanMeasuring ||
                _scanRoot.ClientSize.Width <= 0)
                return;
            _scanMeasuring = true;
            try
            {
                // Reserve the vertical scrollbar so card content
                // never slides under it (ColumnsPanel precedent).
                int contentWidth = _scanRoot.ClientSize.Width -
                    _scanRoot.Padding.Horizontal -
                    SystemInformation.VerticalScrollBarWidth -
                    Draw.SI(32);
                if (contentWidth < Draw.SI(240))
                    contentWidth = Draw.SI(240);

                // Path textbox fills the wide-card remainder; when
                // that remainder is too small the Browse buttons
                // wrap below it instead of clipping.
                if (_targetPathBox != null && _pathLabel != null &&
                    _browseFolderBtn != null && _browseFileBtn != null)
                {
                    int siblings =
                        PreferredAt(_pathLabel, contentWidth).Width +
                        _pathLabel.Margin.Horizontal +
                        _browseFolderBtn.Width +
                        _browseFolderBtn.Margin.Horizontal +
                        _browseFileBtn.Width +
                        _browseFileBtn.Margin.Horizontal +
                        _targetPathBox.Margin.Horizontal;
                    int boxWidth = contentWidth - siblings;
                    if (boxWidth < Draw.SI(160))
                        boxWidth = Math.Max(Draw.SI(160),
                            contentWidth -
                            PreferredAt(_pathLabel, contentWidth).Width -
                            _pathLabel.Margin.Horizontal -
                            _targetPathBox.Margin.Horizontal);
                    if (_targetPathBox.Width != boxWidth)
                        _targetPathBox.Width = boxWidth;
                }

                int rootMinHeight = _scanRoot.Padding.Vertical;
                foreach (TableLayoutPanel section in _scanSections)
                {
                    int cardHeight = section.Padding.Vertical;
                    foreach (Control row in section.Controls)
                    {
                        if (!row.Visible) continue;
                        int rowHeight;
                        if (row == _lvProcesses)
                        {
                            rowHeight = Math.Max(
                                _lvProcesses.MinimumSize.Height,
                                Draw.SI(140));
                        }
                        else
                        {
                            rowHeight = ScanRowHeight(row, contentWidth);
                            // Content containers (not title/desc
                            // labels) also get the explicit minimum
                            // so no AutoSize row can re-collapse.
                            if (row is FlowLayoutPanel ||
                                row is TableLayoutPanel ||
                                row == _scanLog)
                            {
                                Size min = new Size(0, rowHeight);
                                if (row.MinimumSize != min)
                                    row.MinimumSize = min;
                                if (row is FlowLayoutPanel)
                                {
                                    Size max = new Size(contentWidth, 0);
                                    if (row.MaximumSize != max)
                                        row.MaximumSize = max;
                                }
                            }
                        }
                        cardHeight += rowHeight + row.Margin.Vertical;
                    }
                    if (section.Dock != DockStyle.Fill)
                    {
                        Size min = new Size(0, cardHeight);
                        if (section.MinimumSize != min)
                            section.MinimumSize = min;
                    }
                    rootMinHeight += cardHeight + section.Margin.Vertical;
                }
                // Header row (first root child) measured, not assumed.
                if (_scanRoot.Controls.Count > 0)
                    rootMinHeight += PreferredAt(
                        _scanRoot.Controls[0],
                        contentWidth + Draw.SI(32)).Height +
                        _scanRoot.Controls[0].Margin.Vertical;
                Size scrollMin = new Size(0, rootMinHeight);
                if (_scanRoot.AutoScrollMinSize != scrollMin)
                    _scanRoot.AutoScrollMinSize = scrollMin;
            }
            finally { _scanMeasuring = false; }
        }

        // Cap every wrapped scan label to the section-card content
        // width so AutoSize rows measure the real wrapped height.
        void WrapScanLabels()
        {
            if (_scanRoot == null) return;
            int width = _scanRoot.ClientSize.Width - _scanRoot.Padding.Horizontal -
                Draw.SI(32);
            if (width < Draw.SI(200)) width = Draw.SI(200);
            foreach (Label label in _scanWrapLabels)
            {
                if (label == null) continue;
                // The status label shares its row with the
                // "Status & verdict" title column, so its cap is
                // narrower than a full-card description label.
                int cap = label == _scanStatus
                    ? Math.Max(Draw.SI(200), width - Draw.SI(160)) : width;
                if (label.MaximumSize.Width != cap)
                    label.MaximumSize = new Size(cap, 0);
            }
        }

        // Log-only geometry guard (PanelUi.AuditGeometry): flags any
        // child outside its parent, overlapping siblings, or wrapped
        // text taller than its allocation, once per distinct size.
        void AuditScanGeometry()
        {
            if (_scanRoot == null || _scanRoot.ClientSize.Width <= 0 ||
                _scanRoot.ClientSize.Height <= 0 ||
                _scanRoot.ClientSize == _scanGeometrySize)
                return;
            _scanGeometrySize = _scanRoot.ClientSize;
            int issues = PanelUi.AuditGeometry(_scanRoot, "Yara.ScanTargets",
                line => AppLog.Warn("geometry", line));
            // Per-control proof for the card-controls defect: every
            // named card control with its visible bounds, plus
            // visible/clipped counts (clipped = zero height or
            // extending below its card). A regression to collapsed
            // cards shows up here without needing a screenshot.
            string[] names =
            {
                "YaraTargetPath", "YaraBrowseFolder", "YaraBrowseFile",
                "YaraQuickDownloads", "YaraQuickTemp",
                "YaraQuickStartup", "YaraRefreshProcesses",
                "YaraRecursive", "YaraTimeoutSeconds",
                "YaraSkipFilesMb", "YaraScanSelectedTarget",
                "YaraCancelScan", "YaraScanStatus", "YaraScanLog",
                "YaraProcessList"
            };
            int visible = 0, clipped = 0;
            StringBuilder detail = new StringBuilder();
            foreach (string name in names)
            {
                Control[] found = _scanRoot.Controls.Find(name, true);
                if (found.Length == 0)
                {
                    clipped++;
                    detail.Append(name).Append("=missing ");
                    continue;
                }
                Control control = found[0];
                bool shown = control.Visible && control.Height > 0 &&
                    control.Width > 0;
                bool inside = control.Parent == null ||
                    control.Bottom <= control.Parent.ClientSize.Height +
                        Math.Max(2, Draw.SI(2));
                if (shown && inside) visible++; else clipped++;
                detail.Append(name).Append("=")
                    .Append(control.Bounds.ToString())
                    .Append(shown && inside ? " " : " CLIPPED ");
            }
            AppLog.Info("yara", "scan-targets geometry size=" +
                _scanRoot.ClientSize.Width + "x" + _scanRoot.ClientSize.Height +
                " sections=" + _scanSections.Count + " issues=" + issues +
                " cardControls=" + names.Length +
                " visible=" + visible + " clipped=" + clipped +
                " " + detail.ToString().TrimEnd());
        }

        // PanelUi.ApplyTheme resets containers to WindowBg; restore
        // the section-card surface (and button parent surfaces) after.
        void RecolorScanSections(Palette palette)
        {
            if (palette == null) return;
            foreach (TableLayoutPanel section in _scanSections)
            {
                RecolorScanContainers(section, palette);
                section.Invalidate();
            }
        }

        static void RecolorScanContainers(Control control, Palette palette)
        {
            if (control is TableLayoutPanel || control is FlowLayoutPanel ||
                control is Panel)
                control.BackColor = palette.Layer1;
            foreach (Control child in control.Controls)
                RecolorScanContainers(child, palette);
        }

        // ------------------------------------------------------------------ tab 2: rules & engine

        TabPage BuildRulesTab()
        {
            TabPage page = new TabPage(I18n.T("2 · Rules & Engine"));
            TableLayoutPanel root = PanelUi.Rows(74, 80, 42, 0, 104);
            root.Controls.Add(PanelUi.Header(
                I18n.T("SECURITY / THREAT TRIAGE"),
                I18n.T("YARA Engine & Rule Pack"),
                I18n.T("The official yara64.exe is never downloaded automatically — place it next to the app, in tools\\, or browse to it.")), 0, 0);

            TableLayoutPanel engineArea = PanelUi.Rows(38, 38);
            FlowLayoutPanel engineBar = PanelUi.Toolbar();
            _enginePathBox = new TextBox
            {
                Width = Draw.SI(430),
                Font = Typography.GetMono(9f, FontStyle.Regular),
                Margin = new Padding(0, Draw.SI(3), Draw.SI(8), Draw.SI(4))
            };
            engineBar.Controls.AddRange(new Control[]
            {
                PanelUi.Label("yara64.exe", 9.5f, Typography.Weight.Regular, true),
                _enginePathBox,
                PanelUi.Button(I18n.T("Browse…"), 95, ButtonKind.Standard, BrowseEngine),
                PanelUi.Button(I18n.T("Auto-Locate"), 110, ButtonKind.Standard, RefreshEngine),
                PanelUi.Button(I18n.T("Official Downloads"), 150, ButtonKind.Subtle,
                    () => OpenExternal(YaraScannerHelper.OfficialReleasesUrl))
            });
            engineArea.Controls.Add(engineBar, 0, 0);
            _engineStatus = PanelUi.Label(I18n.T("Checking for yara64.exe…"), 9f, Typography.Weight.Regular, true);
            engineArea.Controls.Add(_engineStatus, 0, 1);
            root.Controls.Add(engineArea, 0, 1);

            FlowLayoutPanel rulesBar = PanelUi.Toolbar();
            rulesBar.Controls.AddRange(new Control[]
            {
                PanelUi.Button(I18n.T("Refresh Rules"), 125, ButtonKind.Standard, RefreshRules),
                PanelUi.Button(I18n.T("Import Rule (.yar)…"), 165, ButtonKind.Standard, ImportRule),
                PanelUi.Button(I18n.T("Validate Selected Rules"), 185, ButtonKind.Primary, ValidateSelectedRules),
                PanelUi.Button(I18n.T("Open rules\\ Folder"), 150, ButtonKind.Subtle, OpenRulesFolder),
                PanelUi.Label(I18n.T("Ticked rules are used for scanning."), 9f, Typography.Weight.Regular, true)
            });
            root.Controls.Add(rulesBar, 0, 2);

            _lvRules = PanelUi.ListView(
                new[] { I18n.T("Use"), I18n.T("Rule File"), I18n.T("Category"), I18n.T("Size"), I18n.T("Modified") },
                new[] { 60, 300, 180, 100, 160 });
            _lvRules.CheckBoxes = true;
            root.Controls.Add(_lvRules, 0, 3);

            _rulesLog = PanelUi.LogBox(
                I18n.T("Rules live in ") + YaraScannerHelper.RulesDirectory + " (*.yar / *.yara, subfolders = categories). " +
                "Only import rules from sources you trust and verify their hashes; rule files are code-like input to the engine.");
            root.Controls.Add(_rulesLog, 0, 4);

            page.Controls.Add(root);
            return page;
        }

        // ------------------------------------------------------------------ tab 3: findings

        TabPage BuildFindingsTab()
        {
            TabPage page = new TabPage(I18n.T("3 · Findings & Report"));
            TableLayoutPanel root = PanelUi.Rows(74, 42, 28, 0, 28);
            root.Controls.Add(PanelUi.Header(
                I18n.T("SECURITY / THREAT TRIAGE"),
                I18n.T("Findings & ISO/IEC 27001 Report"),
                I18n.T("Matches with SHA-256 hashes. Results attach automatically to the next ISO 27001 audit report you generate.")), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Button(I18n.T("Export HTML Report…"), 175, ButtonKind.Primary, ExportHtmlReport),
                PanelUi.Button(I18n.T("Copy SHA-256 of Selected"), 205, ButtonKind.Standard, CopySelectedHash),
                PanelUi.Button(I18n.T("Open Matched Folder"), 170, ButtonKind.Standard, OpenSelectedFolder),
                Tip(PanelUi.Button(I18n.T("Quarantine Selected File…"), 205, ButtonKind.Standard, QuarantineSelected),
                    "Moves the matched file into a safe quarantine folder and renames it so it cannot run. " +
                    "A YARA match is an indicator, not proof of malware - you can restore the file later " +
                    "from the Quarantine tab. System files are refused.")
            });
            root.Controls.Add(bar, 0, 1);

            Label legend = PanelUi.Label(
                L("Status legend: \u2713 No match (green, completed scan only) \u00b7 \u2715 Match \u2014 investigate (red) \u00b7 \u25d0 Scanning (amber, no verdict yet) \u00b7 \u26a0 Incomplete / error / cancelled (amber, not safe to conclude) \u00b7 \u25cb Not scanned yet (grey)",
                  "Chú thích trạng thái: \u2713 Không khớp (xanh lá, chỉ khi quét hoàn tất) \u00b7 \u2715 Khớp \u2014 cần điều tra (đỏ) \u00b7 \u25d0 Đang quét (vàng, chưa có kết luận) \u00b7 \u26a0 Chưa hoàn tất / lỗi / đã hủy (vàng, chưa kết luận được) \u00b7 \u25cb Chưa quét (xám)"),
                9f, Typography.Weight.Regular, true);
            root.Controls.Add(legend, 0, 2);

            _lvFindings = PanelUi.ListView(
                new[] { L("Status", "Trạng thái"), I18n.T("Rule"), I18n.T("Matched Target"), "SHA-256", I18n.T("Size"),
                        L("Recommended Action", "Hành động đề xuất") },
                new[] { 200, 200, 360, 260, 90, 380 });
            root.Controls.Add(_lvFindings, 0, 3);

            _findingsStatus = PanelUi.Label(
                StatusNotScanned + L(" \u2014 no scan has run yet in this session. Run a scan on tab 1 first.",
                                     " \u2014 chưa có lần quét nào trong phiên này. Hãy quét ở tab 1 trước."),
                9.5f, Typography.Weight.Semibold, false);
            root.Controls.Add(_findingsStatus, 0, 4);
            RenderNotScannedRow();

            page.Controls.Add(root);
            return page;
        }


        // ------------------------------------------------------------------ tab 4: quarantine (item 11)

        TabPage BuildQuarantineTab()
        {
            TabPage page = new TabPage(I18n.T("4 · Quarantine"));
            TableLayoutPanel root = PanelUi.Rows(74, 42, 0, 28);
            root.Controls.Add(PanelUi.Header(
                I18n.T("SECURITY / THREAT TRIAGE"),
                I18n.T("Quarantine - Isolated Matched Files"),
                "Matched files moved here cannot run (renamed .quarantine). Restore puts a file back exactly " +
                "where it was; permanent delete cannot be undone. A match is an indicator, not proof."), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.AddRange(new Control[]
            {
                Tip(PanelUi.Button(I18n.T("Refresh List"), 120, ButtonKind.Standard, RefreshQuarantine),
                    "Reloads the quarantine list from disk."),
                Tip(PanelUi.Button(I18n.T("Restore Selected…"), 160, ButtonKind.Primary, RestoreSelectedQuarantine),
                    "Puts the file back at its original location after verifying its SHA-256. " +
                    "Restore never overwrites a file that is already there."),
                Tip(PanelUi.Button(I18n.T("Delete Permanently…"), 185, ButtonKind.Standard, DeleteSelectedQuarantine),
                    "Permanently deletes the quarantined file. This cannot be undone - only do this " +
                    "when you are sure the file is harmful or not needed."),
                Tip(PanelUi.Button(I18n.T("Open Quarantine Folder"), 195, ButtonKind.Subtle, OpenQuarantineFolder),
                    "Opens the quarantine folder in Explorer. Do not rename or run files in there.")
            });
            root.Controls.Add(bar, 0, 1);

            _lvQuarantine = PanelUi.ListView(
                new[] { I18n.T("Original File"), I18n.T("Rule"), I18n.T("Size"), I18n.T("Quarantined (UTC)"), "SHA-256" },
                new[] { 420, 200, 100, 160, 300 });
            root.Controls.Add(_lvQuarantine, 0, 2);

            _quarantineStatus = PanelUi.Label(I18n.T("Quarantine folder: ") + YaraQuarantineHelper.QuarantineFolder,
                9f, Typography.Weight.Regular, true);
            root.Controls.Add(_quarantineStatus, 0, 3);
            page.Controls.Add(root);
            return page;
        }

        // ------------------------------------------------------------------ tab 5: rule pack & schedule (items 12-13)

        TabPage BuildPackScheduleTab()
        {
            TabPage page = new TabPage(I18n.T("5 · Rule Pack & Weekly Scan"));
            TableLayoutPanel root = PanelUi.Rows(74, 62, 42, 118, 42, 42, 42, 0, 42, 28);
            root.Controls.Add(PanelUi.Header(
                I18n.T("SECURITY / THREAT TRIAGE"),
                I18n.T("Rule Pack Catalog, Import & Weekly Scheduled Scan"),
                "YARA Forge Core is bundled for offline scanning. Download a newer curated pack (SHA-256 verified, compile-checked, previous version backed up), " +
                "import a local pack, enable/disable packs, and schedule a weekly Downloads + Startup scan."), 0, 0);

            _packStatus = PanelUi.Label(PackStatusText(),
                9.5f, Typography.Weight.Regular, false);
            root.Controls.Add(_packStatus, 0, 1);

            FlowLayoutPanel catalogBar = PanelUi.Toolbar();
            string[] catalogNames = new string[YaraRulePackHelper.Catalog.Length];
            for (int i = 0; i < catalogNames.Length; i++)
                catalogNames[i] = YaraRulePackHelper.Catalog[i].Name;
            _catalogCombo = PanelUi.Combo(catalogNames, 0, 360);
            _catalogCombo.SelectedIndexChanged += (sender, e) => ShowCatalogDetails();
            Tip(_catalogCombo, "Curated rule-pack sources. Only YARA Forge tiers are downloaded in-app; " +
                               "documented-only entries explain why they are not offered.");
            catalogBar.Controls.AddRange(new Control[]
            {
                PanelUi.Label(I18n.T("Catalog"), 9.5f, Typography.Weight.Regular, true),
                _catalogCombo,
                Tip(PanelUi.Button(I18n.T("Download Catalog Pack…"), 195, ButtonKind.Primary, DownloadCatalogPack),
                    "Asks for confirmation with source and license first. The exact release tag and SHA-256 " +
                    "come from the GitHub API; unverified packs are refused. Rules must compile before installing."),
                Tip(PanelUi.Button(I18n.T("Open Source Page"), 150, ButtonKind.Subtle, OpenCatalogSource),
                    "Opens the selected pack's project page in your browser so you can check the source and license.")
            });
            root.Controls.Add(catalogBar, 0, 2);

            _lvPacks = PanelUi.ListView(
                new[] { I18n.T("Installed Pack"), I18n.T("Version"), I18n.T("State"), I18n.T("Rule Files"), I18n.T("Source / License") },
                new[] { 300, 170, 100, 90, 520 });
            root.Controls.Add(_lvPacks, 0, 3);

            FlowLayoutPanel packActionsBar = PanelUi.Toolbar();
            packActionsBar.Controls.AddRange(new Control[]
            {
                Tip(PanelUi.Button(I18n.T("Enable Selected Pack"), 175, ButtonKind.Standard,
                        () => SetSelectedPackEnabled(true)),
                    "Compile-checks the pack with the enabled rules, then makes its rules visible to manual and scheduled scans. " +
                    "Enabling a YARA Forge tier disables the other tiers because they overlap."),
                Tip(PanelUi.Button(I18n.T("Disable Selected Pack"), 180, ButtonKind.Standard,
                        () => SetSelectedPackEnabled(false)),
                    "Renames the pack's rules to *.disabled so manual and scheduled scans no longer use them. Nothing is deleted."),
                Tip(PanelUi.Button(I18n.T("Rollback Previous Version…"), 215, ButtonKind.Standard, RollbackSelectedPack),
                    "Restores the previous version of the selected pack (backed up automatically before each update). " +
                    "The current version is backed up first, so this can be undone."),
                Tip(PanelUi.Button(I18n.T("Refresh Packs"), 125, ButtonKind.Subtle, RefreshPackStatus),
                    "Reloads the installed-pack list from rules\\packs\\.")
            });
            root.Controls.Add(packActionsBar, 0, 4);

            FlowLayoutPanel packBar = PanelUi.Toolbar();
            packBar.Controls.AddRange(new Control[]
            {
                Tip(PanelUi.Button(I18n.T("Import Pack ZIP…"), 150, ButtonKind.Standard, ImportPackZip),
                    "Imports a local rule-pack ZIP into rules\\packs\\. A manifest.json, when present, is hash-verified; " +
                    "community packs without one are compile-checked and their file hashes recorded. Manual rules are not touched."),
                Tip(PanelUi.Button(I18n.T("Import Pack Folder…"), 170, ButtonKind.Standard, ImportPackFolder),
                    "Same verified import, from a folder instead of a ZIP."),
                Tip(PanelUi.Button(I18n.T("Legacy Rules Rollback…"), 185, ButtonKind.Subtle, RollbackLegacyRules),
                    "Only for backups made by the old whole-rules import. New packs roll back per pack above."),
                PanelUi.Label(I18n.T("Only import packs from sources you trust."), 9f, Typography.Weight.Regular, true)
            });
            root.Controls.Add(packBar, 0, 5);

            FlowLayoutPanel urlBar = PanelUi.Toolbar();
            _packUrlBox = new TextBox
            {
                Width = Draw.SI(360),
                Font = Typography.GetMono(9f, FontStyle.Regular),
                Margin = new Padding(0, Draw.SI(3), Draw.SI(8), Draw.SI(4))
            };
            _packHashBox = new TextBox
            {
                Width = Draw.SI(300),
                Font = Typography.GetMono(9f, FontStyle.Regular),
                Margin = new Padding(0, Draw.SI(3), Draw.SI(8), Draw.SI(4))
            };
            Tip(_packUrlBox, "Optional: paste an https:// link to a rule-pack ZIP from a publisher you trust. " +
                             "Nothing is downloaded until you press Download & Import.");
            Tip(_packHashBox, "The SHA-256 of that ZIP as published by the pack author. The download is " +
                              "discarded if the hash does not match exactly.");
            urlBar.Controls.AddRange(new Control[]
            {
                PanelUi.Label(I18n.T("HTTPS ZIP URL"), 9.5f, Typography.Weight.Regular, true), _packUrlBox,
                PanelUi.Label(I18n.T("Expected SHA-256"), 9.5f, Typography.Weight.Regular, true), _packHashBox,
                Tip(PanelUi.Button(I18n.T("Download & Import…"), 175, ButtonKind.Standard, DownloadPack),
                    "Downloads the ZIP, verifies its SHA-256, then runs the same verified pack import.")
            });
            root.Controls.Add(urlBar, 0, 6);

            _packLog = PanelUi.LogBox(
                I18n.T("Packs install side by side under rules\\packs\\<pack-id>\\ with a generated pack.json " +
                "(source, license, version, ZIP and per-file SHA-256). Executable/script payloads and unsafe " +
                "ZIP paths are rejected; rules must compile before installing. Backups of previous pack " +
                "versions stay on this PC only, under %APPDATA%."));
            root.Controls.Add(_packLog, 0, 7);

            FlowLayoutPanel scheduleBar = PanelUi.Toolbar();
            _scanDayCombo = PanelUi.Combo(
                new[] { I18n.T("Monday"), I18n.T("Tuesday"), I18n.T("Wednesday"), I18n.T("Thursday"), I18n.T("Friday"), I18n.T("Saturday"), I18n.T("Sunday") }, 0, 130);
            _scanTimePicker = new DateTimePicker
            {
                Format = DateTimePickerFormat.Time,
                ShowUpDown = true,
                Width = Draw.SI(110),
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4)),
                Value = DateTime.Today.AddHours(9)
            };
            Tip(_scanDayCombo, "Day of the week for the automatic scan. Pick a time the PC is normally on and logged in.");
            Tip(_scanTimePicker, "Time of day (24-hour) for the automatic scan.");
            scheduleBar.Controls.AddRange(new Control[]
            {
                PanelUi.Label(I18n.T("Weekly scan every"), 9.5f, Typography.Weight.Regular, true),
                _scanDayCombo, _scanTimePicker,
                Tip(PanelUi.Button(I18n.T("Create Weekly Scan…"), 185, ButtonKind.Primary, CreateWeeklyScan),
                    "Registers a Windows Task Scheduler task that scans Downloads + Startup folders weekly. " +
                    "It runs only while you are logged on and stores no password."),
                Tip(PanelUi.Button(I18n.T("Remove Weekly Scan…"), 185, ButtonKind.Standard, RemoveWeeklyScan),
                    "Removes the weekly scan task. Manual scans keep working."),
                Tip(PanelUi.Button(I18n.T("Check Status"), 120, ButtonKind.Subtle, CheckWeeklyScanStatus),
                    "Asks Task Scheduler whether the weekly scan task exists.")
            });
            root.Controls.Add(scheduleBar, 0, 8);

            _scheduleStatus = PanelUi.Label(
                I18n.T("Weekly scan results are saved under %APPDATA%\\AIO_Tools_ITHelpdesk\\yara-scans; " +
                "a summary is dispatched to enabled channels only when there are matches or errors."),
                9f, Typography.Weight.Regular, true);
            root.Controls.Add(_scheduleStatus, 0, 9);
            page.Controls.Add(root);
            return page;
        }

        Control Tip(Control control, string text)
        {
            // Detailed bilingual hover catalog (EN text kept as fallback)
            if (control != null) FeatureDescriptions.AttachTip(control, text);
            return control;
        }

        // Single-language hover: app language only, never EN+VN side by side.
        Control TipL(Control control, string en, string vn)
        {
            return Tip(control, L(en, vn));
        }

        static NumericUpDown MakeNumeric(int min, int max, int value)
        {
            return new NumericUpDown
            {
                Minimum = min,
                Maximum = max,
                Value = value,
                Width = Draw.SI(84),
                Font = Typography.Get(Typography.LabelPt, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(3), 0, 0)
            };
        }

        // ------------------------------------------------------------------ engine & rules actions

        void RefreshEngine()
        {
            string preferred = _enginePathBox == null ? null : _enginePathBox.Text;
            _enginePath = YaraScannerHelper.LocateEngine(preferred);
            if (_enginePath == null)
            {
                _engineStatus.Text = I18n.T("yara64.exe not found. Download the official release, then place yara64.exe " +
                                     "next to the AIO_Helpdesk_Tools executable (or in tools\\) and press Auto-Locate.");
                return;
            }
            _enginePathBox.Text = _enginePath;
            string path = _enginePath;
            _engineStatus.Text = "Found: " + path + " — checking version…";
            Task.Run(() =>
            {
                string version = YaraScannerHelper.GetEngineVersion(path);
                PanelUi.Ui(this, () =>
                {
                    if (!IsDisposed)
                        _engineStatus.Text = "Engine ready: " + path +
                            (string.IsNullOrEmpty(version) ? string.Empty : " · " + version);
                });
            });
        }

        void BrowseEngine()
        {
            using (OpenFileDialog dialog = new OpenFileDialog
            {
                Filter = "YARA engine (yara64.exe;yara.exe)|yara64.exe;yara.exe|Executable (*.exe)|*.exe",
                Title = "Select the official yara64.exe"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                _enginePathBox.Text = dialog.FileName;
                RefreshEngine();
            }
        }

        void RefreshRules()
        {
            List<YaraScannerHelper.RuleFile> rules = YaraScannerHelper.ListRules();
            _lvRules.BeginUpdate();
            try
            {
                _lvRules.Items.Clear();
                foreach (YaraScannerHelper.RuleFile rule in rules)
                {
                    ListViewItem item = new ListViewItem(string.Empty) { Tag = rule, Checked = true };
                    item.SubItems.Add(rule.Name);
                    item.SubItems.Add(rule.Category);
                    item.SubItems.Add(PanelUi.FormatBytes(rule.SizeBytes));
                    item.SubItems.Add(rule.ModifiedLocal.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
                    _lvRules.Items.Add(item);
                }
            }
            finally { _lvRules.EndUpdate(); }

            if (rules.Count == 0)
                PanelUi.AppendLog(_rulesLog,
                    "No .yar rules found. Import a rule pack or copy .yar files into " +
                    YaraScannerHelper.RulesDirectory + ", then press Refresh Rules.");
            else
                PanelUi.AppendLog(_rulesLog, rules.Count + " rule file(s) loaded from rules\\.");
        }

        List<string> SelectedRulePaths()
        {
            List<string> paths = new List<string>();
            foreach (ListViewItem item in _lvRules.Items)
            {
                if (!item.Checked) continue;
                YaraScannerHelper.RuleFile rule = item.Tag as YaraScannerHelper.RuleFile;
                if (rule != null) paths.Add(rule.Path);
            }
            return paths;
        }

        void ImportRule()
        {
            using (OpenFileDialog dialog = new OpenFileDialog
            {
                Filter = "YARA rules (*.yar;*.yara)|*.yar;*.yara",
                Title = "Import a YARA rule file into rules\\"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string destination = YaraScannerHelper.ImportRule(dialog.FileName);
                    PanelUi.AppendLog(_rulesLog, "Imported rule: " + destination);
                    RefreshRules();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Import YARA Rule",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        void ValidateSelectedRules()
        {
            if (!EnsureEngine()) return;
            List<string> rules = SelectedRulePaths();
            string engine = _enginePath;
            PanelUi.AppendLog(_rulesLog, "Validating " + rules.Count + " rule file(s) against an empty probe file…");
            Task.Run(() =>
            {
                string diagnostics;
                bool ok = YaraScannerHelper.ValidateRules(engine, rules, out diagnostics);
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    PanelUi.AppendLog(_rulesLog, ok
                        ? "Rules compiled successfully. They are ready to scan."
                        : "Rule validation FAILED. Compiler output: " + diagnostics);
                });
            });
        }

        void OpenRulesFolder()
        {
            try
            {
                Directory.CreateDirectory(YaraScannerHelper.RulesDirectory);
                OpenExternal(YaraScannerHelper.RulesDirectory);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Rules Folder", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        bool EnsureEngine()
        {
            if (string.IsNullOrEmpty(_enginePath) || !File.Exists(_enginePath))
                RefreshEngine();
            if (string.IsNullOrEmpty(_enginePath) || !File.Exists(_enginePath))
            {
                _tabs.SelectedTab = _tabRules;
                MessageBox.Show(this,
                    "yara64.exe was not found.\n\nDownload the official YARA release, place yara64.exe next to " +
                    "the AIO_Helpdesk_Tools executable (or in a tools\\ subfolder), then press Auto-Locate in the Rules & Engine tab.",
                    "YARA Engine Missing", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ scan actions

        void SetTarget(string path)
        {
            _targetPathBox.Text = path ?? string.Empty;
        }

        void BrowseTargetFolder()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog
            {
                Description = "Select a folder to scan with YARA"
            })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    SetTarget(dialog.SelectedPath);
            }
        }

        void BrowseTargetFile()
        {
            using (OpenFileDialog dialog = new OpenFileDialog { Title = "Select a file to scan with YARA" })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    SetTarget(dialog.FileName);
            }
        }

        void RefreshProcesses()
        {
            Task.Run(() =>
            {
                List<YaraScannerHelper.ProcessInfo> processes = YaraScannerHelper.ListProcesses();
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    _lvProcesses.BeginUpdate();
                    try
                    {
                        _lvProcesses.Items.Clear();
                        foreach (YaraScannerHelper.ProcessInfo process in processes)
                        {
                            ListViewItem item = new ListViewItem(
                                process.Id.ToString(CultureInfo.InvariantCulture)) { Tag = process };
                            item.SubItems.Add(process.Name);
                            string[] status;
                            if (!_processStatus.TryGetValue(ProcessKey(process), out status))
                                status = new[]
                                {
                                    StatusNotScanned,
                                    L("Double-click to scan this process memory, or monitor it.",
                                      "Bấm đúp để quét bộ nhớ tiến trình này, hoặc theo dõi nó.")
                                };
                            item.SubItems.Add(status[0]);
                            item.SubItems.Add(PanelUi.FormatBytes(process.WorkingSetBytes));
                            item.SubItems.Add(process.Path);
                            item.SubItems.Add(status[1]);
                            _lvProcesses.Items.Add(item);
                        }
                    }
                    finally { _lvProcesses.EndUpdate(); }
                });
            });
        }

        void ScanSelectedTarget()
        {
            string path = (_targetPathBox.Text ?? string.Empty).Trim();
            if (path.Length == 0)
            {
                MessageBox.Show(this, "Choose a folder or file first, use a quick target, " +
                    "or double-click a running process.", "YARA Scanner",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            bool isFolder = Directory.Exists(path);
            if (!isFolder && !File.Exists(path))
            {
                MessageBox.Show(this, "Target does not exist:\n" + path, "YARA Scanner",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            StartScan(new List<YaraScannerHelper.YaraTarget>
            {
                new YaraScannerHelper.YaraTarget
                {
                    Kind = isFolder ? YaraScannerHelper.TargetKind.Folder : YaraScannerHelper.TargetKind.File,
                    Path = path,
                    Display = path
                }
            });
        }

        void ScanStartup()
        {
            List<YaraScannerHelper.YaraTarget> targets = YaraScannerHelper.StartupTargets();
            if (targets.Count == 0)
            {
                MessageBox.Show(this, "No Startup folder was found for this user.",
                    "YARA Scanner", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            StartScan(targets);
        }

        void ScanSelectedProcess()
        {
            if (_lvProcesses.SelectedItems.Count == 0) return;
            YaraScannerHelper.ProcessInfo process =
                _lvProcesses.SelectedItems[0].Tag as YaraScannerHelper.ProcessInfo;
            if (process == null) return;
            if (MessageBox.Show(this,
                "Scan memory of process " + process.Name + " (PID " + process.Id + ")?\n\n" +
                "Protected processes may refuse access; that is reported, not bypassed.",
                "YARA Process Scan", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            StartScan(new List<YaraScannerHelper.YaraTarget>
            {
                new YaraScannerHelper.YaraTarget
                {
                    Kind = YaraScannerHelper.TargetKind.Process,
                    ProcessId = process.Id,
                    Display = process.Name + " (PID " + process.Id + ")"
                }
            }, new List<string> { ProcessKey(process) });
        }

        void StartScan(List<YaraScannerHelper.YaraTarget> targets)
        {
            StartScan(targets, null);
        }

        async void StartScan(List<YaraScannerHelper.YaraTarget> targets, List<string> scannedProcessKeys)
        {
            if (_scanRunning)
            {
                PanelUi.AppendLog(_scanLog,
                    "A YARA scan is already running - wait for it to finish or press Cancel first.");
                return;
            }
            if (!EnsureEngine())
            {
                SetVerdictBars(YaraScannerHelper.ScanVerdict.Incomplete,
                    StatusIncomplete + L(" \u2014 yara64.exe not found, scan did not run. See Rules & Engine tab.",
                                         " \u2014 không tìm thấy yara64.exe, chưa quét được. Xem tab Rules & Engine."),
                    StatusIncomplete + L(" \u2014 scan did not run (engine missing). Not safe to conclude anything.",
                                         " \u2014 chưa quét được (thiếu engine). Chưa kết luận được điều gì."));
                return;
            }
            List<string> rules = SelectedRulePaths();
            if (rules.Count == 0)
            {
                _tabs.SelectedTab = _tabRules;
                SetVerdictBars(YaraScannerHelper.ScanVerdict.Incomplete,
                    StatusIncomplete + L(" \u2014 no rule files ticked, scan did not run.",
                                         " \u2014 chưa chọn file quy tắc nào, chưa quét được."),
                    StatusIncomplete + L(" \u2014 scan did not run (no rules ticked). Not safe to conclude anything.",
                                         " \u2014 chưa quét được (chưa chọn quy tắc). Chưa kết luận được điều gì."));
                MessageBox.Show(this, "No rule files are ticked. Import rules into rules\\ and tick at least one.",
                    "YARA Scanner", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            List<int> scannedProcessIds = new List<int>();
            foreach (YaraScannerHelper.YaraTarget target in targets)
                if (target.Kind == YaraScannerHelper.TargetKind.Process)
                    scannedProcessIds.Add(target.ProcessId);
            List<string> processKeys = scannedProcessKeys ?? new List<string>();
            string targetsText = string.Join("; ",
                targets.ConvertAll(t => t.Display).ToArray());
            _scanCancellation = new CancellationTokenSource();
            CancellationToken token = _scanCancellation.Token;
            string engine = _enginePath;
            bool recursive = _recursiveChk.Checked;
            int timeout = (int)_timeoutNum.Value;
            int maxSize = (int)_maxSizeNum.Value;

            _scanRunning = true;
            _scanBtn.Enabled = false;
            _cancelBtn.Enabled = true;
            // Visible amber Running state on every surface BEFORE the
            // engine starts: both bars, the findings row (replacing
            // any stale green/red verdict) and the scanned process
            // rows. Previously only a grey "Scanning\u2026" label on
            // tab 1 changed, so the status looked dead.
            SetVerdictBars(YaraScannerHelper.ScanVerdict.Running,
                StatusRunning + " \u00b7 " + targetsText,
                StatusRunning + L(" \u2014 wait for the scan to finish; there is no verdict yet.",
                                   " \u2014 hãy chờ quét xong; chưa có kết luận."));
            RenderRunningRow(targetsText);
            foreach (string key in processKeys)
                _processStatus[key] = new[]
                {
                    StatusRunning,
                    L("Scanning this process memory now - wait for the verdict, do not conclude yet.",
                      "Đang quét bộ nhớ tiến trình này - hãy chờ kết luận, đừng kết luận vội.")
                };
            if (processKeys.Count > 0) RefreshProcesses();
            PanelUi.AppendLog(_scanLog, "Scan started with " + rules.Count + " rule file(s): " + targetsText);

            // Async service API: UI stays responsive, Cancel stays
            // live, and a cancelled scan returns Incomplete instead
            // of throwing. Matches never auto-delete/quarantine.
            {
                YaraScannerHelper.ScanResult result;
                try
                {
                    YaraScannerHelper.YaraScanResult asyncResult =
                        await YaraScannerHelper.ScanTargetsAsync(
                            engine, rules, targets, recursive, timeout,
                            maxSize, token,
                            message => PanelUi.AppendLog(_scanLog, message));
                    result = asyncResult.ToScanResult();
                }
                catch (Exception ex)
                {
                    // A thrown scan must still land on amber Incomplete
                    // with the buttons restored - never stuck Running.
                    AppLog.Error("yara", ex);
                    result = new YaraScannerHelper.ScanResult
                    {
                        StartedUtc = DateTime.UtcNow,
                        FinishedUtc = DateTime.UtcNow,
                        EnginePath = engine ?? string.Empty,
                        EngineVersion = string.Empty,
                        TargetsDescription = targetsText,
                        RuleFiles = rules,
                        Findings = new List<YaraScannerHelper.Finding>(),
                        Errors = new List<string> { "Scan failed: " + ex.Message }
                    };
                }
                {
                    if (IsDisposed) { _scanRunning = false; return; }
                    try
                    {
                        _lastResult = result;
                        UpdateProcessStatus(result, scannedProcessIds, processKeys);
                        RenderFindings(result);
                        PanelUi.AppendLog(_scanLog, _scanStatus.Text +
                            " Results are attached to the next ISO 27001 audit report.");
                        ScanHistoryStore.Record("YARA", "YARA scan",
                            YaraScannerHelper.VerdictToken(YaraScannerHelper.VerdictOf(result)) +
                            ": " + result.Findings.Count + " match(es), " +
                            result.Errors.Count + " note(s)" +
                            (result.Cancelled ? ", cancelled" : string.Empty) +
                            (result.TimedOut ? ", timed out (partial)" : string.Empty),
                            result.TargetsDescription);
                        _tabs.SelectedTab = _tabFindings;
                    }
                    finally
                    {
                        _scanRunning = false;
                        _scanBtn.Enabled = true;
                        _cancelBtn.Enabled = false;
                    }
                }
            }
        }

        void CancelScan()
        {
            if (!_scanRunning) return;
            if (_scanCancellation != null) _scanCancellation.Cancel();
            SetVerdictBars(YaraScannerHelper.ScanVerdict.Running,
                StatusRunning + L(" \u2014 cancelling\u2026 the final verdict will be Incomplete.",
                                   " \u2014 đang hủy\u2026 kết luận cuối sẽ là Chưa hoàn tất."),
                StatusRunning + L(" \u2014 cancelling\u2026 not safe to conclude from a cancelled scan.",
                                   " \u2014 đang hủy\u2026 không kết luận được từ lần quét đã hủy."));
        }

        void RenderRunningRow(string targetsText)
        {
            if (_lvFindings == null) return;
            _lvFindings.Items.Clear();
            ListViewItem item = new ListViewItem(StatusRunning);
            item.SubItems.Add(L("Scanning\u2026", "Đang quét\u2026"));
            item.SubItems.Add(targetsText ?? string.Empty);
            item.SubItems.Add(string.Empty);
            item.SubItems.Add(string.Empty);
            item.SubItems.Add(L("Wait for the scan to finish - there is no verdict yet. Press Cancel on tab 1 to stop it (verdict becomes Incomplete).",
                                "Hãy chờ quét xong - chưa có kết luận. Bấm Cancel ở tab 1 để dừng (kết luận sẽ là Chưa hoàn tất)."));
            _lvFindings.Items.Add(item);
        }

        // ------------------------------------------------------------------ findings actions

        void RenderNotScannedRow()
        {
            if (_lvFindings == null) return;
            _lvFindings.Items.Clear();
            ListViewItem item = new ListViewItem(StatusNotScanned);
            item.SubItems.Add(L("No scan yet", "Chưa quét"));
            item.SubItems.Add(L("Choose a target on tab 1 and press Scan Selected Target, or double-click a process.",
                                "Chọn mục tiêu ở tab 1 và bấm Quét mục tiêu đã chọn, hoặc bấm đúp một tiến trình."));
            item.SubItems.Add(string.Empty);
            item.SubItems.Add(string.Empty);
            item.SubItems.Add(L("Run a scan first - there is no result to act on yet.",
                                "Hãy quét trước - chưa có kết quả để xử lý."));
            _lvFindings.Items.Add(item);
        }

        static string RecommendedActionFor(YaraScannerHelper.Finding finding)
        {
            if (finding == null) return string.Empty;
            if (finding.SizeBytes < 0)
                return L("Investigate the process: check its executable path and signer, note the PID/rule, then rescan. Do not kill it blindly - a match is an indicator, not proof.",
                         "Điều tra tiến trình: kiểm tra đường dẫn file chạy và người ký, ghi lại PID/quy tắc, rồi quét lại. Đừng tắt tiến trình một cách mù quáng - khớp là dấu hiệu, không phải bằng chứng.");
            return L("Quarantine the file (button above), check its signer/path and SHA-256, then rescan after handling. A match is an indicator, not proof.",
                     "Cách ly file (nút phía trên), kiểm tra người ký/đường dẫn và SHA-256, rồi quét lại sau khi xử lý. Khớp là dấu hiệu, không phải bằng chứng.");
        }

        void UpdateProcessStatus(YaraScannerHelper.ScanResult result,
            List<int> scannedProcessIds, List<string> scannedProcessKeys)
        {
            if (result == null || scannedProcessIds == null || scannedProcessIds.Count == 0) return;
            bool incomplete = YaraScannerHelper.IsIncomplete(result);
            for (int i = 0; i < scannedProcessIds.Count; i++)
            {
                int pid = scannedProcessIds[i];
                string key = scannedProcessKeys != null && i < scannedProcessKeys.Count
                    ? scannedProcessKeys[i] : null;
                if (string.IsNullOrEmpty(key)) continue;
                bool matched = false;
                foreach (YaraScannerHelper.Finding finding in result.Findings)
                {
                    // Exact process id recorded by the helper; the
                    // display-target parse stays as a fallback only.
                    int findingPid;
                    if (finding.ProcessId == pid ||
                        (finding.SizeBytes < 0 &&
                         int.TryParse(finding.Target, NumberStyles.Integer,
                             CultureInfo.InvariantCulture, out findingPid) && findingPid == pid))
                        matched = true;
                }
                if (matched)
                    _processStatus[key] = new[]
                    {
                        StatusMatch,
                        L("Investigate: check executable path/signer, note PID + rule, rescan. Do not kill blindly.",
                          "Điều tra: kiểm tra đường dẫn/người ký, ghi PID + quy tắc, quét lại. Đừng tắt mù quáng.")
                    };
                else if (incomplete)
                    _processStatus[key] = new[]
                    {
                        StatusIncomplete,
                        L("Scan did not complete - not safe to conclude. Fix the error and rescan this process.",
                          "Quét chưa hoàn tất - chưa kết luận được. Sửa lỗi rồi quét lại tiến trình này.")
                    };
                else
                    _processStatus[key] = new[]
                    {
                        StatusNoMatch,
                        L("Monitor and rescan periodically. No match is not a guarantee the process is safe.",
                          "Theo dõi và quét lại định kỳ. Không khớp không đảm bảo tiến trình an toàn.")
                    };
            }
            RefreshProcesses();
        }

        void RenderFindings(YaraScannerHelper.ScanResult result)
        {
            bool incomplete = YaraScannerHelper.IsIncomplete(result);
            YaraScannerHelper.ScanVerdict verdict = YaraScannerHelper.VerdictOf(result);
            _lvFindings.BeginUpdate();
            try
            {
                _lvFindings.Items.Clear();
                if (result.Findings.Count == 0)
                {
                    ListViewItem clean = new ListViewItem(incomplete ? StatusIncomplete : StatusNoMatch);
                    clean.SubItems.Add(incomplete
                        ? L("No match in the part scanned - scan did not complete cleanly, do NOT treat as clean",
                            "Không khớp trong phần đã quét - quét chưa hoàn tất, KHÔNG coi là sạch")
                        : L("No rule matched (scan completed)",
                            "Không quy tắc nào khớp (quét đã hoàn tất)"));
                    clean.SubItems.Add(result.TargetsDescription);
                    clean.SubItems.Add(string.Empty);
                    clean.SubItems.Add(string.Empty);
                    clean.SubItems.Add(incomplete
                        ? L("Fix the error/timeout and rescan before concluding anything.",
                            "Sửa lỗi/hết thời gian rồi quét lại trước khi kết luận bất cứ điều gì.")
                        : L("Monitor and rescan periodically. No match is not a guarantee of safety - rules only find what they describe.",
                            "Theo dõi và quét lại định kỳ. Không khớp không đảm bảo an toàn - quy tắc chỉ tìm thấy những gì chúng mô tả."));
                    _lvFindings.Items.Add(clean);
                }
                else
                {
                    if (incomplete)
                    {
                        ListViewItem warn = new ListViewItem(StatusIncomplete);
                        warn.SubItems.Add(L("Scan did not complete cleanly - more matches may exist in the unscanned part",
                                            "Quét chưa hoàn tất - có thể còn kết quả khớp ở phần chưa quét"));
                        warn.SubItems.Add(result.TargetsDescription);
                        warn.SubItems.Add(string.Empty);
                        warn.SubItems.Add(string.Empty);
                        warn.SubItems.Add(L("Handle the matches below, fix the error, then rescan the whole target.",
                                            "Xử lý các kết quả khớp bên dưới, sửa lỗi, rồi quét lại toàn bộ mục tiêu."));
                        _lvFindings.Items.Add(warn);
                    }
                    foreach (YaraScannerHelper.Finding finding in result.Findings)
                    {
                        ListViewItem item = new ListViewItem(StatusMatch) { Tag = finding };
                        item.SubItems.Add(finding.RuleName);
                        item.SubItems.Add(finding.Target);
                        item.SubItems.Add(finding.Sha256);
                        item.SubItems.Add(finding.SizeBytes >= 0
                            ? PanelUi.FormatBytes(finding.SizeBytes)
                            : L("process memory", "bộ nhớ tiến trình"));
                        item.SubItems.Add(RecommendedActionFor(finding));
                        _lvFindings.Items.Add(item);
                    }
                }
            }
            finally { _lvFindings.EndUpdate(); }

            string why = result.Cancelled
                ? L(" (cancelled by operator)", " (người dùng đã hủy)")
                : result.TimedOut
                    ? L(" (timed out - partial results)", " (hết thời gian - kết quả một phần)")
                    : string.Empty;
            string summary = verdict == YaraScannerHelper.ScanVerdict.Match
                ? StatusMatch + " - " + result.Findings.Count +
                  L(" match(es) to investigate", " kết quả khớp cần điều tra") + why +
                  (incomplete
                      ? L(". Scan also did not complete cleanly - more matches may exist; fix the error and rescan.",
                          ". Quét cũng chưa hoàn tất - có thể còn kết quả khớp; sửa lỗi rồi quét lại.")
                      : L(". A match is an indicator, not proof.",
                          ". Khớp là dấu hiệu, không phải bằng chứng."))
                : verdict == YaraScannerHelper.ScanVerdict.Incomplete
                    ? StatusIncomplete + why +
                      L(" - no match in the part scanned, but the scan did not complete. Not safe to conclude; rescan.",
                        " - không khớp trong phần đã quét, nhưng quét chưa hoàn tất. Chưa kết luận được; hãy quét lại.")
                    : StatusNoMatch +
                      L(" - scan completed, no rule matched. This is not a guarantee of safety; monitor and rescan periodically.",
                        " - quét đã hoàn tất, không quy tắc nào khớp. Đây không phải đảm bảo an toàn; hãy theo dõi và quét lại định kỳ.");
            string findingsText = summary + " \u00b7 " +
                (string.IsNullOrEmpty(result.EngineVersion) ? result.EnginePath : result.EngineVersion) +
                " \u00b7 " + result.FinishedUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " UTC" +
                (result.Errors.Count > 0 ? L(" \u00b7 notes: ", " \u00b7 ghi chú: ") + string.Join(" | ", result.Errors.ToArray()) : string.Empty);
            string scanText = StatusTextFor(verdict) + why + " \u00b7 " +
                result.Findings.Count + L(" match(es), ", " kết quả khớp, ") +
                result.Errors.Count + L(" note(s) \u00b7 ", " ghi chú \u00b7 ") +
                result.TargetsDescription;
            SetVerdictBars(verdict, scanText, findingsText);
        }

        void ExportHtmlReport()
        {
            if (_lastResult == null)
            {
                MessageBox.Show(this, "Run a scan first, then export its report.",
                    "YARA Report", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "HTML report (*.html)|*.html",
                FileName = "YARA_Triage_" + Environment.MachineName + "_" +
                           DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".html"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(dialog.FileName,
                        YaraScannerHelper.BuildStandaloneHtml(_lastResult), new UTF8Encoding(false));
                    AppendFindingsNote(L("Report saved to ", "Đã lưu báo cáo tại ") + dialog.FileName);
                    OpenExternal(dialog.FileName);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Export failed: " + ex.Message, "YARA Report",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        // Secondary feedback appends to the verdict bar instead of
        // replacing it, so the colour + verdict survive Export/Copy.
        void AppendFindingsNote(string note)
        {
            if (_findingsStatus == null || string.IsNullOrEmpty(note)) return;
            if (!_findingsStatus.Text.Contains(note))
                _findingsStatus.Text = _findingsStatus.Text + " \u00b7 " + note;
            ApplyStatusColors(ThemeManager.Current);
        }

        YaraScannerHelper.Finding SelectedFinding()
        {
            if (_lvFindings.SelectedItems.Count == 0) return null;
            return _lvFindings.SelectedItems[0].Tag as YaraScannerHelper.Finding;
        }

        void CopySelectedHash()
        {
            YaraScannerHelper.Finding finding = SelectedFinding();
            if (finding == null || string.IsNullOrEmpty(finding.Sha256))
            {
                MessageBox.Show(this, "Select a matched file with a SHA-256 hash first.",
                    "YARA Findings", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try { Clipboard.SetText(finding.Sha256); AppendFindingsNote(L("SHA-256 copied to clipboard.", "Đã sao chép SHA-256.")); }
            catch (Exception ex) { AppendFindingsNote(L("Clipboard failed: ", "Sao chép thất bại: ") + ex.Message); }
        }

        void OpenSelectedFolder()
        {
            YaraScannerHelper.Finding finding = SelectedFinding();
            if (finding == null || !File.Exists(finding.Target))
            {
                MessageBox.Show(this, "Select a matched file first (process-memory matches have no folder).",
                    "YARA Findings", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                Process.Start("explorer.exe", "/select,\"" + finding.Target + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "YARA Findings", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }


        // ------------------------------------------------------------------ quarantine actions (item 11)

        void QuarantineSelected()
        {
            YaraScannerHelper.Finding finding = SelectedFinding();
            if (finding == null || !File.Exists(finding.Target))
            {
                MessageBox.Show(this, "Select a matched file first (process-memory matches cannot be quarantined).",
                    "YARA Quarantine", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string refusal = YaraQuarantineHelper.ProtectedPathReason(finding.Target);
            if (refusal != null)
            {
                MessageBox.Show(this, refusal, "YARA Quarantine",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (MessageBox.Show(this,
                "Quarantine this matched file?\n\n" + finding.Target +
                "\nRule: " + finding.RuleName +
                "\nSHA-256: " + finding.Sha256 +
                "\n\nA YARA match is an indicator for investigation, not proof of malware. " +
                "The file will be moved to the quarantine folder and renamed so it cannot run. " +
                "You can restore it later from the Quarantine tab.",
                "Confirm Quarantine", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            Task.Run(() =>
            {
                QuarantineResult result = YaraQuarantineHelper.Quarantine(finding);
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    MessageBox.Show(this, result.Message, "YARA Quarantine",
                        MessageBoxButtons.OK,
                        result.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                    RefreshQuarantine();
                    if (result.Success) _tabs.SelectedTab = _tabQuarantine;
                });
            });
        }

        void RefreshQuarantine()
        {
            if (_lvQuarantine == null) return;
            Task.Run(() =>
            {
                List<QuarantineEntry> entries = YaraQuarantineHelper.ListEntries();
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    _lvQuarantine.BeginUpdate();
                    try
                    {
                        _lvQuarantine.Items.Clear();
                        foreach (QuarantineEntry entry in entries)
                        {
                            ListViewItem item = new ListViewItem(entry.OriginalPath) { Tag = entry };
                            item.SubItems.Add(entry.MetadataMissing ? "(metadata missing)" : entry.RuleName);
                            item.SubItems.Add(PanelUi.FormatBytes(entry.SizeBytes));
                            item.SubItems.Add(entry.QuarantinedUtc.ToString(
                                "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
                            item.SubItems.Add(entry.Sha256);
                            _lvQuarantine.Items.Add(item);
                        }
                    }
                    finally { _lvQuarantine.EndUpdate(); }
                    _quarantineStatus.Text = entries.Count + " item(s) in quarantine · " +
                                             YaraQuarantineHelper.QuarantineFolder;
                });
            });
        }

        QuarantineEntry SelectedQuarantineEntry()
        {
            if (_lvQuarantine.SelectedItems.Count == 0) return null;
            return _lvQuarantine.SelectedItems[0].Tag as QuarantineEntry;
        }

        void RestoreSelectedQuarantine()
        {
            QuarantineEntry entry = SelectedQuarantineEntry();
            if (entry == null)
            {
                MessageBox.Show(this, "Select a quarantine item first.", "YARA Quarantine",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this,
                "Restore this file to its original location?\n\n" + entry.OriginalPath +
                "\n\nOnly restore files you have investigated and believe are safe. " +
                "Its SHA-256 will be verified, and restore never overwrites an existing file.",
                "Confirm Restore", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            Task.Run(() =>
            {
                QuarantineResult result = YaraQuarantineHelper.Restore(entry);
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    MessageBox.Show(this, result.Message, "YARA Quarantine",
                        MessageBoxButtons.OK,
                        result.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                    RefreshQuarantine();
                });
            });
        }

        void DeleteSelectedQuarantine()
        {
            QuarantineEntry entry = SelectedQuarantineEntry();
            if (entry == null)
            {
                MessageBox.Show(this, "Select a quarantine item first.", "YARA Quarantine",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this,
                "PERMANENTLY delete this quarantined file?\n\n" + entry.OriginalPath +
                "\nSHA-256: " + entry.Sha256 +
                "\n\nThis cannot be undone. The file will not go to the Recycle Bin.",
                "Confirm Permanent Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            if (MessageBox.Show(this,
                "Are you absolutely sure? There is no way to recover this file afterwards.",
                "Confirm Permanent Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            Task.Run(() =>
            {
                QuarantineResult result = YaraQuarantineHelper.DeletePermanently(entry);
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    MessageBox.Show(this, result.Message, "YARA Quarantine",
                        MessageBoxButtons.OK,
                        result.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                    RefreshQuarantine();
                });
            });
        }

        void OpenQuarantineFolder()
        {
            try
            {
                Directory.CreateDirectory(YaraQuarantineHelper.QuarantineFolder);
                OpenExternal(YaraQuarantineHelper.QuarantineFolder);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "YARA Quarantine", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ------------------------------------------------------------------ rule pack & schedule actions (items 12-13)

        static string PackStatusText()
        {
            string text = YaraRulePackHelper.CurrentPackDescription();
            if (YaraRulePackHelper.HasBundledPack())
                text += " " + L("Bundled YARA Forge Core is ready - no download needed to scan offline.",
                                "YARA Forge Core đóng gói sẵn đã sẵn sàng - không cần tải để quét offline.");
            return text + "\n" + YaraRulePackHelper.FalsePositiveNote();
        }

        void RefreshPackStatus()
        {
            if (_packStatus != null)
                _packStatus.Text = PackStatusText();
            if (_lvPacks == null) return;
            List<InstalledRulePack> packs = YaraRulePackHelper.ListInstalledPacks();
            _lvPacks.BeginUpdate();
            try
            {
                _lvPacks.Items.Clear();
                foreach (InstalledRulePack pack in packs)
                {
                    ListViewItem item = new ListViewItem(pack.Name) { Tag = pack };
                    item.SubItems.Add(pack.Version);
                    item.SubItems.Add(pack.Enabled ? "Enabled" : "Disabled");
                    item.SubItems.Add(pack.RuleFileCount.ToString(CultureInfo.InvariantCulture));
                    item.SubItems.Add((pack.SourceUrl.Length > 0 ? pack.SourceUrl + " · " : string.Empty) +
                                      pack.License);
                    _lvPacks.Items.Add(item);
                }
                if (_lvPacks.Items.Count > 0) _lvPacks.Items[0].Selected = true;
            }
            finally { _lvPacks.EndUpdate(); }
        }

        RulePackCatalogEntry SelectedCatalogEntry()
        {
            int index = _catalogCombo == null ? 0 : _catalogCombo.SelectedIndex;
            if (index < 0 || index >= YaraRulePackHelper.Catalog.Length) index = 0;
            return YaraRulePackHelper.Catalog[index];
        }

        void ShowCatalogDetails()
        {
            if (_packLog == null) return;
            RulePackCatalogEntry entry = SelectedCatalogEntry();
            PanelUi.AppendLog(_packLog,
                entry.Name + "\nSource: " + entry.HomepageUrl +
                "\nLicense: " + entry.License + "\n" + entry.Note);
        }

        void OpenCatalogSource()
        {
            OpenExternal(SelectedCatalogEntry().HomepageUrl);
        }

        void DownloadCatalogPack()
        {
            RulePackCatalogEntry entry = SelectedCatalogEntry();
            if (!entry.Downloadable)
            {
                MessageBox.Show(this,
                    entry.Name + "\n\n" + entry.Note + "\n\nLicense: " + entry.License +
                    "\nSource: " + entry.HomepageUrl,
                    "Documented Source - Not Downloaded", MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }
            if (!EnsureEngine()) return;
            string engine = _enginePath;
            if (MessageBox.Show(this,
                "Download and install this rule pack?\n\n" + entry.Name +
                "\nSource: " + entry.HomepageUrl +
                "\nAsset: " + entry.AssetName + " (latest weekly release)" +
                "\nLicense: " + entry.License +
                "\n\n" + entry.Note +
                "\n\nThe exact release tag and SHA-256 are taken from the GitHub API and verified " +
                "before import; if GitHub publishes no digest the download is refused. Rules must " +
                "compile with the enabled rules before installing. The previous version is backed " +
                "up for rollback, and other YARA Forge tiers are disabled because they overlap.",
                "Confirm Rule-Pack Download", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            PanelUi.AppendLog(_packLog, "Resolving latest " + entry.Name +
                                        " release and verifying its SHA-256…");
            Task.Run(async () =>
            {
                RulePackResult result = await YaraRulePackHelper
                    .DownloadCatalogPackAsync(entry, engine).ConfigureAwait(false);
                ShowPackResult(result);
            });
        }

        InstalledRulePack SelectedPack()
        {
            if (_lvPacks == null || _lvPacks.SelectedItems.Count == 0) return null;
            return _lvPacks.SelectedItems[0].Tag as InstalledRulePack;
        }

        void SetSelectedPackEnabled(bool enabled)
        {
            InstalledRulePack pack = SelectedPack();
            if (pack == null)
            {
                MessageBox.Show(this, "Select an installed pack first. Download YARA Forge Core " +
                                      "from the catalog if the list is empty.",
                    "YARA Rule Pack", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (enabled && !EnsureEngine()) return;
            string engine = _enginePath;
            string packId = pack.Id;
            Task.Run(() => ShowPackResult(
                YaraRulePackHelper.SetPackEnabled(packId, enabled, engine)));
        }

        void RollbackSelectedPack()
        {
            InstalledRulePack pack = SelectedPack();
            if (pack == null)
            {
                MessageBox.Show(this, "Select an installed pack first.",
                    "YARA Rule Pack", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!YaraRulePackHelper.HasPreviousVersion(pack.Id))
            {
                MessageBox.Show(this,
                    "No previous version of " + pack.Name + " is backed up yet. " +
                    "A backup is created automatically before each pack update.",
                    "YARA Rule Pack", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this,
                "Roll back " + pack.Name + " (currently " + pack.Version +
                ") to its previous backed-up version?\n\nThe current version is backed up first, " +
                "so this can be undone by rolling back again.",
                "Confirm Pack Rollback", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            string engine = _enginePath;
            string packId = pack.Id;
            Task.Run(() => ShowPackResult(
                YaraRulePackHelper.RollbackPack(packId, engine)));
        }

        void ShowPackResult(RulePackResult result)
        {
            PanelUi.Ui(this, () =>
            {
                if (IsDisposed) return;
                PanelUi.AppendLog(_packLog, result.Message);
                RefreshPackStatus();
                if (result.Success) RefreshRules();
                MessageBox.Show(this, result.Message, "YARA Rule Pack",
                    MessageBoxButtons.OK,
                    result.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            });
        }

        bool ConfirmLocalPackImport(string source)
        {
            return MessageBox.Show(this,
                "Import this rule pack?\n\n" + source +
                "\n\nOnly continue if you trust where it came from and its license allows your use. " +
                "Executable/script payloads and unsafe paths are rejected, a manifest.json (when " +
                "present) is hash-verified, and every rule must compile with the enabled rules " +
                "before installing under rules\\packs\\. Manual rules are not touched.",
                "Confirm Rule-Pack Import", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) == DialogResult.Yes;
        }

        void ImportPackZip()
        {
            if (!EnsureEngine()) return;
            using (OpenFileDialog dialog = new OpenFileDialog
            {
                Filter = "Rule-pack ZIP (*.zip)|*.zip",
                Title = "Import a YARA rule pack ZIP"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                if (!ConfirmLocalPackImport(dialog.FileName)) return;
                string zipPath = dialog.FileName;
                string engine = _enginePath;
                PanelUi.AppendLog(_packLog, "Verifying rule pack " + zipPath + " (hashes + compile)…");
                Task.Run(() => ShowPackResult(YaraRulePackHelper.ImportZip(zipPath, engine)));
            }
        }

        void ImportPackFolder()
        {
            if (!EnsureEngine()) return;
            using (FolderBrowserDialog dialog = new FolderBrowserDialog
            {
                Description = "Select a rule-pack folder containing .yar rules"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                if (!ConfirmLocalPackImport(dialog.SelectedPath)) return;
                string folder = dialog.SelectedPath;
                string engine = _enginePath;
                PanelUi.AppendLog(_packLog, "Verifying rule pack folder " + folder + " (hashes + compile)…");
                Task.Run(() => ShowPackResult(YaraRulePackHelper.ImportFolder(folder, engine)));
            }
        }

        void DownloadPack()
        {
            if (!EnsureEngine()) return;
            string url = (_packUrlBox.Text ?? string.Empty).Trim();
            string hash = (_packHashBox.Text ?? string.Empty).Trim();
            string engine = _enginePath;
            if (MessageBox.Show(this,
                "Download this rule pack and import it after verification?\n\n" + url +
                "\nExpected SHA-256: " + hash +
                "\n\nOnly continue if you trust the publisher and got the hash from them directly.",
                "Confirm Rule-Pack Download", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            PanelUi.AppendLog(_packLog, "Downloading rule pack (hash will be verified)…");
            Task.Run(async () =>
            {
                RulePackResult result = await YaraRulePackHelper
                    .DownloadAndImportAsync(url, hash, engine).ConfigureAwait(false);
                ShowPackResult(result);
            });
        }

        void RollbackLegacyRules()
        {
            string engine = _enginePath;
            if (MessageBox.Show(this,
                "Roll back the whole rules\\ folder to the legacy backup from before the old whole-rules import?\n\n" +
                YaraRulePackHelper.CurrentPackDescription() +
                "\n\nThe current rules are backed up first, so this can be undone by rolling back again.",
                "Confirm Rule Rollback", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            Task.Run(() => ShowPackResult(YaraRulePackHelper.Rollback(engine)));
        }

        static readonly DayOfWeek[] ScanDays =
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
            DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
        };

        /// <summary>
        /// Shows the last scheduled-scan verdict (latest.json) on the
        /// schedule status bar with its verdict colour. Grey means no
        /// scheduled scan has run yet - never presented as clean.
        /// </summary>
        void RefreshScheduleVerdict()
        {
            if (_scheduleStatus == null) return;
            ScheduledYaraScanHelper.LatestScheduledResult latest =
                ScheduledYaraScanHelper.LoadLatest();
            _scheduleVerdict = latest.Verdict;
            _scheduleVerdictKnown = true;
            _scheduleStatus.Text = !latest.Exists
                ? StatusNotScanned + L(" \u2014 no scheduled scan has run yet. Weekly results are saved under %APPDATA%\\AIO_Tools_ITHelpdesk\\yara-scans; a summary is dispatched only when there are matches or errors.",
                                       " \u2014 chưa có lần quét theo lịch nào. Kết quả hàng tuần được lưu tại %APPDATA%\\AIO_Tools_ITHelpdesk\\yara-scans; chỉ gửi tóm tắt khi có kết quả khớp hoặc lỗi.")
                : StatusTextFor(latest.Verdict) +
                  L(" \u2014 last scheduled scan ", " \u2014 lần quét theo lịch gần nhất ") +
                  latest.FinishedUtc + " \u00b7 " + latest.FindingCount +
                  L(" match(es), ", " kết quả khớp, ") + latest.ErrorCount +
                  L(" note(s) \u00b7 ", " ghi chú \u00b7 ") + latest.Targets +
                  (latest.Verdict == YaraScannerHelper.ScanVerdict.NoMatch
                      ? L(". No match is not a guarantee of safety.", ". Không khớp không đảm bảo an toàn.")
                      : latest.Verdict == YaraScannerHelper.ScanVerdict.Match
                          ? L(". Investigate the matches in the saved HTML result.", ". Hãy điều tra các kết quả khớp trong file HTML đã lưu.")
                          : L(". Not safe to conclude; check the saved result and rescan.", ". Chưa kết luận được; kiểm tra kết quả đã lưu rồi quét lại."));
            ApplyStatusColors(ThemeManager.Current);
        }

        void CreateWeeklyScan()
        {
            DayOfWeek day = ScanDays[Math.Max(0, _scanDayCombo.SelectedIndex)];
            TimeSpan time = _scanTimePicker.Value.TimeOfDay;
            string arguments = ScheduledYaraScanHelper.BuildCreateArguments(
                day, time, ScheduledReportHelper.CurrentExePath);
            if (MessageBox.Show(this,
                "Create the weekly YARA scan task?\n\nEvery " + day + " at " +
                string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", time.Hours, time.Minutes) +
                " it scans Downloads + Startup folders with the rules in rules\\.\n\n" +
                "It runs only while you are logged on, stores no password, and does not wake the PC. " +
                "Keep the app in this folder afterwards, or recreate the task.\n\n" +
                "Exact command:\nschtasks.exe " + arguments,
                "Confirm Weekly YARA Scan", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            Task.Run(() =>
            {
                SchtasksResult result = ScheduledYaraScanHelper.CreateWeeklyTask(day, time);
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    RefreshScheduleVerdict();
                    _scheduleStatus.Text = result.Message + " " + _scheduleStatus.Text;
                    ApplyStatusColors(ThemeManager.Current);
                });
            });
        }

        void RemoveWeeklyScan()
        {
            if (MessageBox.Show(this,
                "Remove the weekly YARA scan task?\n\nNo further automatic scans will run. " +
                "Manual scans and saved results are not affected.",
                "Confirm Remove Weekly Scan", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            Task.Run(() =>
            {
                SchtasksResult result = ScheduledYaraScanHelper.DeleteTask();
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    RefreshScheduleVerdict();
                    _scheduleStatus.Text = result.Message + " " + _scheduleStatus.Text;
                    ApplyStatusColors(ThemeManager.Current);
                });
            });
        }

        void CheckWeeklyScanStatus()
        {
            Task.Run(() =>
            {
                SchtasksResult result = ScheduledYaraScanHelper.QueryTask();
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    RefreshScheduleVerdict();
                    _scheduleStatus.Text = result.Message + " " + _scheduleStatus.Text +
                        (result.Success && result.Output.Length > 0
                            ? " " + result.Output.Replace("\r", " ").Replace("\n", " | ")
                            : string.Empty);
                    ApplyStatusColors(ThemeManager.Current);
                });
            });
        }

        static void OpenExternal(string target)
        {
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
            catch { /* browser/explorer unavailable: nothing else to do */ }
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
            RecolorScanSections(palette);
            // PanelUi.ApplyTheme resets every label to the theme text
            // colour; re-apply the verdict colours afterwards so a
            // light/dark switch never greys out a live verdict.
            ApplyStatusColors(palette);
            WrapStatusLabels();
            WrapScanLabels();
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _toolTip.Dispose();
                if (_scanCancellation != null)
                {
                    _scanCancellation.Cancel();
                    _scanCancellation.Dispose();
                }
            }
            base.Dispose(disposing);
        }
    }
}
