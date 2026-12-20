using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Utilities sub-tab: Copy Queue. Polished three-tab layout
    /// (About / Queue / Schedule; About first per the standing
    /// rule, Queue is the default tab): prominent job queue list on the
    /// left, grouped editor (job, sources, destination/SMB, mode,
    /// options) on the right, preview + audit log below, progress
    /// with speed/ETA. All layout is TableLayout/FlowLayout with
    /// wrapping toolbars and an auto-scrolling editor, so long
    /// EN/VI/zh-Hans labels wrap or ellipsize with tooltips instead
    /// of overlapping at 100/125/150% DPI or narrow widths.
    /// Engine and safety gates live in CopyQueueHelper; Task
    /// Scheduler integration in CopyQueueScheduleHelper.
    /// </summary>
    public sealed class CopyQueuePanel : UserControl, IThemeable {
        readonly ToolTip _tip = new ToolTip();
        readonly List<CopyJob> _jobs = new List<CopyJob>();
        readonly Dictionary<string, string> _status =
            new Dictionary<string, string>();
        readonly List<string> _auditAll = new List<string>();
        CopyRunControl _control;
        bool _running;
        bool _loading;
        DateTime _lastProgressUi = DateTime.MinValue;

        MoonTabs _tabs;
        ListView _queueList;
        ListView _previewList;
        ListView _scheduleList;
        TextBox _logBox;
        TextBox _nameBox;
        ListBox _sourceList;
        TextBox _destBox;
        TextBox _smbUserBox;
        TextBox _smbPasswordBox;
        Label _smbStateLabel;
        ComboBox _modeCombo;
        Label _modeDesc;
        Label _dangerBanner;
        TextBox _includeBox;
        TextBox _excludeBox;
        NumericUpDown _bufferNum;
        NumericUpDown _thresholdNum;
        CheckBox _nonstopCheck;
        CheckBox _verifyCheck;
        CheckBox _emptyCheck;
        ComboBox _dispositionCombo;
        Label _statusLabel;
        Label _progressLabel;
        ProgressBar _fileBar;
        ProgressBar _totalBar;
        FluentButton _runBtn;
        FluentButton _previewBtn;
        FluentButton _pauseBtn;
        FluentButton _cancelJobBtn;
        FluentButton _cancelQueueBtn;

        ComboBox _scheduleKindCombo;
        NumericUpDown _intervalNum;
        TextBox _timesBox;
        readonly CheckBox[] _dayChecks = new CheckBox[7];
        CheckBox _missedCheck;
        Label _scheduleStatus;

        static string L(string en, string vn, string zh)
        {
            LanguageCode lang = OptionsHelper.CurrentOptions != null
                ? OptionsHelper.CurrentOptions.LanguageCode : LanguageCode.EN;
            if (lang == LanguageCode.VN) return vn;
            if (lang == LanguageCode.CN) return zh;
            return en;
        }

        public CopyQueuePanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            AllowDrop = true;
            _tip.InitialDelay = 450;
            _tip.AutoPopDelay = 14000;
            DragEnter += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                    e.Effect = DragDropEffects.Copy;
            };
            DragDrop += OnDrop;
            _jobs.Add(new CopyJob { Name = L("Backup job", "Job sao lưu", "备份任务") });
            BuildUi();
            RefreshQueueList(0);
            LoadEditor(SelectedJob());
            ApplyTheme(ThemeManager.Current);
            Resize += (s, e) => PanelUi.AuditGeometry(this, "CopyQueuePanel");
        }

        // ---------- small UI factories ----------

        void Tip(Control control, string en, string vn, string zh)
        {
            _tip.SetToolTip(control, L(en, vn, zh));
        }

        static Label Caption(string text)
        {
            Label label = PanelUi.Label(text, 9.5f, Typography.Weight.Semibold, true);
            label.AutoSize = false;
            label.AutoEllipsis = true;
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.Margin = new Padding(0, Draw.SI(4), Draw.SI(8), Draw.SI(4));
            return label;
        }

        static Label WrapLabel(string text, bool secondary)
        {
            Label label = PanelUi.Label(text, 9.5f, Typography.Weight.Regular, secondary);
            label.AutoSize = true;
            label.Dock = DockStyle.Fill;
            label.Margin = new Padding(0, Draw.SI(2), 0, Draw.SI(6));
            return label;
        }

        static TextBox Input(string text)
        {
            return new TextBox {
                Text = text ?? string.Empty,
                Dock = DockStyle.Fill,
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(6), Draw.SI(4))
            };
        }

        static GroupBox Section(string title, Control content)
        {
            GroupBox box = new GroupBox {
                Text = title,
                Dock = DockStyle.Fill,
                AutoSize = true,
                Font = Typography.Get(10f, Typography.Weight.Semibold),
                Margin = new Padding(0, 0, 0, Draw.SI(10)),
                Padding = new Padding(Draw.SI(10), Draw.SI(6), Draw.SI(10), Draw.SI(8))
            };
            content.Dock = DockStyle.Fill;
            box.Controls.Add(content);
            return box;
        }

        static TableLayoutPanel Grid(int columns)
        {
            TableLayoutPanel grid = new TableLayoutPanel {
                Dock = DockStyle.Fill,
                ColumnCount = columns,
                AutoSize = true,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            return grid;
        }

        static void AddRow(TableLayoutPanel grid, params Control[] controls)
        {
            int row = grid.RowCount;
            grid.RowCount = row + 1;
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            for (int i = 0; i < controls.Length; i++)
                grid.Controls.Add(controls[i], i, row);
        }

        ListView MakeList(string[] headers, int[] widths)
        {
            ListView list = new ListView {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                HideSelection = false,
                MultiSelect = false,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Typography.Get(10f, Typography.Weight.Regular)
            };
            for (int i = 0; i < headers.Length; i++)
                list.Columns.Add(headers[i], Draw.SI(widths[i]));
            list.Resize += (s, e) =>
            {
                if (list.Columns.Count == 0 || list.ClientSize.Width <= 0) return;
                int used = 0;
                for (int i = 0; i < list.Columns.Count - 1; i++)
                    used += list.Columns[i].Width;
                int last = list.ClientSize.Width - used -
                           SystemInformation.VerticalScrollBarWidth;
                if (last > Draw.SI(70))
                    list.Columns[list.Columns.Count - 1].Width = last;
            };
            return list;
        }

        FluentButton Btn(string text, int width, ButtonKind kind, Action action)
        {
            return PanelUi.Button(text, width, kind, action);
        }

        // ---------- layout ----------

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(10), Draw.SI(8), Draw.SI(10), Draw.SI(8));
            TabPage queuePage = new TabPage(L("Copy Queue", "Hàng chờ sao chép", "复制队列"));
            queuePage.Controls.Add(BuildQueuePage());
            TabPage schedulePage = new TabPage(L("Schedule", "Hẹn giờ", "计划"));
            schedulePage.Controls.Add(BuildSchedulePage());
            TabPage aboutPage = new TabPage(L("About", "Giới thiệu", "关于"));
            TextBox about = PanelUi.LogBox(CopyQueueAboutContent.Text());
            about.Font = Typography.Get(10f, Typography.Weight.Regular);
            aboutPage.Controls.Add(about);
            // About first (standing rule), but Queue stays the
            // landing tab; the strip remembers the last tab chosen.
            _tabs = PanelUi.Tabs(aboutPage, queuePage, schedulePage);
            _tabs.SelectedTab = queuePage;
            _tabs.SelectedIndexChanged += (s, e) =>
            {
                if (_tabs.SelectedTab == schedulePage) RefreshScheduleList();
            };
            Controls.Add(_tabs);
        }

        Control BuildQueuePage()
        {
            TableLayoutPanel root = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4,
                Margin = new Padding(0), Padding = new Padding(Draw.SI(4))
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 58f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 42f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // Primary action bar.
            FlowLayoutPanel bar = PanelUi.Toolbar();
            _previewBtn = Btn(L("Preview (listing)", "Xem trước (listing)", "预览（清单）"),
                170, ButtonKind.Standard, () => PreviewAll());
            Tip(_previewBtn,
                "Scan and list what would be copied/overwritten/skipped/deleted. Changes nothing. Mandatory before dangerous modes.",
                "Quét và liệt kê sẽ chép/ghi đè/bỏ qua/xóa. Không thay đổi gì. Bắt buộc trước chế độ nguy hiểm.",
                "扫描并列出将复制/覆盖/跳过/删除的内容。不做任何更改。危险模式前强制执行。");
            _runBtn = Btn(L("Run queue", "Chạy hàng chờ", "运行队列"),
                150, ButtonKind.Primary, () => RunQueue());
            _pauseBtn = Btn(L("Pause", "Tạm dừng", "暂停"), 110,
                ButtonKind.Standard, TogglePause);
            _pauseBtn.Enabled = false;
            _cancelJobBtn = Btn(L("Cancel job", "Hủy job", "取消任务"), 120,
                ButtonKind.Standard, () => { if (_control != null) _control.CancelCurrentJob(); });
            _cancelJobBtn.Enabled = false;
            _cancelQueueBtn = Btn(L("Cancel queue", "Hủy hàng chờ", "取消队列"), 140,
                ButtonKind.Standard, () => { if (_control != null) _control.CancelQueue(); });
            _cancelQueueBtn.Enabled = false;
            bar.Controls.AddRange(new Control[] {
                _previewBtn, _runBtn, _pauseBtn, _cancelJobBtn, _cancelQueueBtn });
            root.Controls.Add(bar, 0, 0);

            // Queue list (left, prominent) + editor (right).
            TableLayoutPanel split = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
                Margin = new Padding(0), Padding = new Padding(0)
            };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40f));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60f));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            split.Controls.Add(BuildQueueColumn(), 0, 0);
            split.Controls.Add(BuildEditorColumn(), 1, 0);
            root.Controls.Add(split, 0, 1);

            // Preview / log.
            TabPage previewPage = new TabPage(L("Preview", "Xem trước", "预览"));
            _previewList = MakeList(
                new[] { L("Action", "Hành động", "动作"),
                        L("Source", "Nguồn", "源"),
                        L("Destination", "Đích", "目标"),
                        L("Size", "Dung lượng", "大小"),
                        L("Reason", "Lý do", "原因") },
                new[] { 110, 340, 340, 100, 220 });
            previewPage.Controls.Add(_previewList);
            TabPage logPage = new TabPage(L("Audit log", "Nhật ký kiểm toán", "审计日志"));
            TableLayoutPanel logRoot = PanelUi.Rows(42, 0);
            FlowLayoutPanel logBar = PanelUi.Toolbar();
            logBar.Controls.Add(Btn(L("Export audit log...", "Xuất nhật ký...", "导出审计日志..."),
                190, ButtonKind.Standard, ExportAudit));
            logRoot.Controls.Add(logBar, 0, 0);
            _logBox = PanelUi.LogBox(string.Empty);
            logRoot.Controls.Add(_logBox, 0, 1);
            logPage.Controls.Add(logRoot);
            root.Controls.Add(PanelUi.Tabs(previewPage, logPage), 0, 2);

            // Progress + status.
            TableLayoutPanel progress = Grid(1);
            _progressLabel = WrapLabel(
                L("Ready. Add sources, choose a destination, preview, then run.",
                  "Sẵn sàng. Thêm nguồn, chọn đích, xem trước, rồi chạy.",
                  "就绪。添加源、选择目标、预览，然后运行。"), true);
            _fileBar = new ProgressBar { Dock = DockStyle.Fill, Height = Draw.SI(14),
                Margin = new Padding(0, 0, 0, Draw.SI(3)) };
            _totalBar = new ProgressBar { Dock = DockStyle.Fill, Height = Draw.SI(14),
                Margin = new Padding(0, 0, 0, Draw.SI(3)) };
            _statusLabel = WrapLabel(string.Empty, false);
            AddRow(progress, _progressLabel);
            AddRow(progress, _fileBar);
            AddRow(progress, _totalBar);
            AddRow(progress, _statusLabel);
            root.Controls.Add(progress, 0, 3);
            return root;
        }

        Control BuildQueueColumn()
        {
            TableLayoutPanel column = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3,
                Margin = new Padding(0, 0, Draw.SI(10), 0), Padding = new Padding(0)
            };
            column.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            column.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            column.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            column.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            column.Controls.Add(Caption(L("JOB QUEUE (runs top to bottom)",
                "HÀNG CHỜ JOB (chạy từ trên xuống)", "任务队列（自上而下运行）")), 0, 0);
            _queueList = MakeList(
                new[] { "#", L("Job", "Job", "任务"),
                        L("Mode", "Chế độ", "模式"),
                        L("Status", "Trạng thái", "状态"),
                        L("Destination", "Đích", "目标") },
                new[] { 34, 150, 150, 110, 220 });
            _queueList.SelectedIndexChanged += (s, e) =>
            {
                if (!_loading) LoadEditor(SelectedJob());
            };
            column.Controls.Add(_queueList, 0, 1);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.AddRange(new Control[] {
                Btn(L("Add job", "Thêm job", "添加任务"), 110, ButtonKind.Standard, AddJob),
                Btn(L("Duplicate", "Nhân bản", "复制"), 110, ButtonKind.Standard, DuplicateJob),
                Btn(L("Remove", "Xóa job", "移除"), 100, ButtonKind.Standard, RemoveJob),
                Btn("↑", 44, ButtonKind.Standard, () => MoveJob(-1)),
                Btn("↓", 44, ButtonKind.Standard, () => MoveJob(1)),
                Btn(L("Save preset...", "Lưu preset...", "保存预设..."), 140,
                    ButtonKind.Standard, SavePreset),
                Btn(L("Load preset...", "Mở preset...", "打开预设..."), 140,
                    ButtonKind.Standard, LoadPreset)
            });
            column.Controls.Add(bar, 0, 2);
            return column;
        }

        Control BuildEditorColumn()
        {
            Panel scroll = new Panel {
                Dock = DockStyle.Fill, AutoScroll = true,
                Margin = new Padding(0), Padding = new Padding(0, 0, Draw.SI(6), 0)
            };
            TableLayoutPanel stack = Grid(1);
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            // Job + mode.
            TableLayoutPanel jobGrid = Grid(2);
            jobGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Draw.SI(130)));
            jobGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _nameBox = Input(string.Empty);
            _nameBox.TextChanged += (s, e) => ApplyEditor();
            AddRow(jobGrid, Caption(L("Job name", "Tên job", "任务名")), _nameBox);
            _modeCombo = PanelUi.Combo(ModeNames(), 1, 340);
            _modeCombo.Dock = DockStyle.Fill;
            _modeCombo.SelectedIndexChanged += (s, e) => { ApplyEditor(); RefreshModeUi(); };
            AddRow(jobGrid, Caption(L("Mode", "Chế độ", "模式")), _modeCombo);
            _modeDesc = WrapLabel(string.Empty, true);
            AddRow(jobGrid, Caption(string.Empty), _modeDesc);
            _dangerBanner = WrapLabel(string.Empty, false);
            _dangerBanner.Font = Typography.Get(9.5f, Typography.Weight.Semibold);
            _dangerBanner.Padding = new Padding(Draw.SI(8), Draw.SI(6), Draw.SI(8), Draw.SI(6));
            AddRow(jobGrid, Caption(string.Empty), _dangerBanner);
            AddRow(stack, Section(L("Job and mode", "Job và chế độ", "任务与模式"), jobGrid));

            // Sources.
            TableLayoutPanel sourceGrid = Grid(1);
            sourceGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _sourceList = new ListBox {
                Dock = DockStyle.Fill, Height = Draw.SI(92),
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                HorizontalScrollbar = true, AllowDrop = true,
                Margin = new Padding(0, 0, 0, Draw.SI(4))
            };
            _sourceList.DragEnter += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                    e.Effect = DragDropEffects.Copy;
            };
            _sourceList.DragDrop += OnDrop;
            AddRow(sourceGrid, _sourceList);
            FlowLayoutPanel sourceBar = PanelUi.Toolbar();
            sourceBar.Controls.AddRange(new Control[] {
                Btn(L("Add files...", "Thêm file...", "添加文件..."), 130,
                    ButtonKind.Standard, AddSourceFiles),
                Btn(L("Add folder...", "Thêm thư mục...", "添加文件夹..."), 150,
                    ButtonKind.Standard, AddSourceFolder),
                Btn(L("Remove source", "Bỏ nguồn", "移除源"), 140,
                    ButtonKind.Standard, RemoveSource)
            });
            AddRow(sourceGrid, sourceBar);
            AddRow(sourceGrid, WrapLabel(L(
                "Tip: drag files/folders from Explorer onto this tab. A folder source copies as destination\\<folder name>.",
                "Mẹo: kéo file/thư mục từ Explorer vào tab này. Thư mục nguồn chép thành đích\\<tên thư mục>.",
                "提示：将文件/文件夹从资源管理器拖到此选项卡。文件夹源复制为 目标\\<文件夹名>。"), true));
            AddRow(stack, Section(L("Sources", "Nguồn", "源"), sourceGrid));

            // Destination + SMB.
            TableLayoutPanel destGrid = Grid(2);
            destGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Draw.SI(130)));
            destGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _destBox = Input(string.Empty);
            _destBox.TextChanged += (s, e) => ApplyEditor();
            Tip(_destBox,
                "Local folder or SMB/UNC path, e.g. \\\\NAS\\Backup\\MyPC. Root, system and app folders are blocked.",
                "Thư mục local hoặc đường dẫn SMB/UNC, vd \\\\NAS\\Backup\\MyPC. Thư mục gốc/hệ thống/app bị chặn.",
                "本地文件夹或 SMB/UNC 路径，如 \\\\NAS\\Backup\\MyPC。根、系统和应用文件夹被阻止。");
            AddRow(destGrid, Caption(L("Destination", "Đích", "目标")), _destBox);
            FlowLayoutPanel destBar = PanelUi.Toolbar();
            destBar.Controls.AddRange(new Control[] {
                Btn(L("Browse...", "Chọn...", "浏览..."), 110, ButtonKind.Standard, BrowseDest),
                Btn(L("Test connection", "Kiểm tra kết nối", "测试连接"), 170,
                    ButtonKind.Standard, () => TestConnection())
            });
            AddRow(destGrid, Caption(string.Empty), destBar);
            _smbUserBox = Input(string.Empty);
            _smbUserBox.TextChanged += (s, e) => ApplyEditor();
            AddRow(destGrid, Caption(L("SMB user (optional)", "User SMB (tùy chọn)", "SMB 用户（可选）")),
                _smbUserBox);
            _smbPasswordBox = Input(string.Empty);
            _smbPasswordBox.UseSystemPasswordChar = true;
            AddRow(destGrid, Caption(L("SMB password", "Mật khẩu SMB", "SMB 密码")),
                _smbPasswordBox);
            FlowLayoutPanel smbBar = PanelUi.Toolbar();
            smbBar.Controls.AddRange(new Control[] {
                Btn(L("Save password (DPAPI)", "Lưu mật khẩu (DPAPI)", "保存密码 (DPAPI)"),
                    210, ButtonKind.Standard, SaveSmbPassword),
                Btn(L("Clear password", "Xóa mật khẩu", "清除密码"), 150,
                    ButtonKind.Standard, ClearSmbPassword)
            });
            AddRow(destGrid, Caption(string.Empty), smbBar);
            _smbStateLabel = WrapLabel(string.Empty, true);
            AddRow(destGrid, Caption(string.Empty), _smbStateLabel);
            AddRow(stack, Section(L("Destination / SMB", "Đích / SMB", "目标 / SMB"), destGrid));

            // Options.
            TableLayoutPanel optGrid = Grid(2);
            optGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Draw.SI(170)));
            optGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _includeBox = Input(string.Empty);
            _includeBox.TextChanged += (s, e) => ApplyEditor();
            Tip(_includeBox, "Only copy matching names, e.g. *.docx;*.pdf. Empty = everything.",
                "Chỉ chép tên khớp, vd *.docx;*.pdf. Trống = tất cả.",
                "只复制匹配名称，如 *.docx;*.pdf。空 = 全部。");
            AddRow(optGrid, Caption(L("Include patterns", "Mẫu gồm (include)", "包含模式")), _includeBox);
            _excludeBox = Input(string.Empty);
            _excludeBox.TextChanged += (s, e) => ApplyEditor();
            Tip(_excludeBox, "Skip matching names/folders, e.g. *.tmp;node_modules;bin.",
                "Bỏ qua tên/thư mục khớp, vd *.tmp;node_modules;bin.",
                "跳过匹配名称/文件夹，如 *.tmp;node_modules;bin。");
            AddRow(optGrid, Caption(L("Exclude patterns", "Mẫu loại (exclude)", "排除模式")), _excludeBox);
            _bufferNum = new NumericUpDown {
                Minimum = 1, Maximum = 64, Value = 4, Width = Draw.SI(90),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(6), Draw.SI(4))
            };
            _bufferNum.ValueChanged += (s, e) => ApplyEditor();
            AddRow(optGrid, Caption(L("Buffer (MB)", "Buffer (MB)", "缓冲区 (MB)")), _bufferNum);
            _thresholdNum = new NumericUpDown {
                Minimum = 1, Maximum = 100000, Value = 100, Width = Draw.SI(110),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(6), Draw.SI(4))
            };
            _thresholdNum.ValueChanged += (s, e) => ApplyEditor();
            Tip(_thresholdNum,
                "Deleting/overwriting more than this many files needs an extra explicit confirmation.",
                "Xóa/ghi đè hơn số file này cần xác nhận thêm rõ ràng.",
                "删除/覆盖超过此数量需要额外明确确认。");
            AddRow(optGrid, Caption(L("Delete/overwrite confirm threshold",
                "Ngưỡng xác nhận xóa/ghi đè", "删除/覆盖确认阈值")), _thresholdNum);
            _dispositionCombo = PanelUi.Combo(new[] {
                L("Quarantine folder (recommended)", "Thư mục cách ly (khuyên dùng)", "隔离文件夹（推荐）"),
                L("Recycle Bin (local only)", "Thùng rác (chỉ local)", "回收站（仅本地）"),
                L("Permanent delete", "Xóa hẳn", "永久删除")
            }, 0, 340);
            _dispositionCombo.Dock = DockStyle.Fill;
            _dispositionCombo.SelectedIndexChanged += (s, e) => ApplyEditor();
            AddRow(optGrid, Caption(L("Sync/Delete removes to", "Sync/Delete đưa vào", "Sync/Delete 移至")),
                _dispositionCombo);
            FlowLayoutPanel checks = PanelUi.Toolbar();
            _nonstopCheck = PanelUi.Check(L("Nonstop (continue on error)",
                "Nonstop (lỗi vẫn đi tiếp)", "Nonstop（出错继续）"), true);
            _nonstopCheck.CheckedChanged += (s, e) => ApplyEditor();
            _verifyCheck = PanelUi.Check(L("Verify SHA-256 after copy",
                "Kiểm chứng SHA-256 sau chép", "复制后校验 SHA-256"), false);
            _verifyCheck.CheckedChanged += (s, e) => ApplyEditor();
            Tip(_verifyCheck,
                "Re-reads source and destination and compares SHA-256 (FIPS 180-4). Slower, certain. Always on for Move.",
                "Đọc lại nguồn và đích, so SHA-256 (FIPS 180-4). Chậm hơn, chắc chắn. Move luôn bật.",
                "重读源和目标并比较 SHA-256（FIPS 180-4）。较慢但确定。Move 始终启用。");
            _emptyCheck = PanelUi.Check(L("Create empty folders",
                "Tạo thư mục rỗng", "创建空文件夹"), true);
            _emptyCheck.CheckedChanged += (s, e) => ApplyEditor();
            checks.Controls.AddRange(new Control[] {
                _nonstopCheck, _verifyCheck, _emptyCheck });
            AddRow(optGrid, Caption(L("Options", "Tùy chọn", "选项")), checks);
            AddRow(stack, Section(L("Filters and options", "Bộ lọc và tùy chọn", "过滤器与选项"), optGrid));

            scroll.Controls.Add(stack);
            return scroll;
        }

        string[] ModeNames()
        {
            return new[] {
                "Diff (No overwrite)",
                "Diff (Size/Date)",
                "Diff (Newer)",
                "Copy (Overwrite)",
                "Sync (Size/Date) ⚠",
                "Move (Overwrite) ⚠",
                "Move (No overwrite) ⚠",
                "Delete all ⚠⚠"
            };
        }

        string ModeDescription(CopyMode mode)
        {
            switch (mode)
            {
                case CopyMode.DiffNoOverwrite: return L(
                    "Copy only files missing at the destination. Existing files are never touched. Safest mode.",
                    "Chỉ chép file chưa có ở đích. File đã có không bao giờ bị đụng. Chế độ an toàn nhất.",
                    "只复制目标缺少的文件。已有文件永不触碰。最安全模式。");
                case CopyMode.DiffSizeDate: return L(
                    "Copy when size or modified date differs; skip identical metadata. Fast everyday backup.",
                    "Chép khi khác kích thước/ngày sửa; bỏ qua nếu giống. Sao lưu hằng ngày nhanh.",
                    "大小或修改日期不同才复制；相同则跳过。快速日常备份。");
                case CopyMode.DiffNewer: return L(
                    "Copy only when the source file is newer than the destination file.",
                    "Chỉ chép khi file nguồn mới hơn file đích.",
                    "仅当源文件比目标新时复制。");
                case CopyMode.CopyOverwrite: return L(
                    "Copy everything and overwrite same-name files. Check the preview direction carefully.",
                    "Chép tất cả và ghi đè file trùng tên. Kiểm tra kỹ chiều nguồn/đích trong xem trước.",
                    "全部复制并覆盖同名文件。仔细检查预览方向。");
                case CopyMode.SyncSizeDate: return L(
                    "Mirror: copy changes AND remove destination files no longer in the source (quarantine by default).",
                    "Bản gương: chép thay đổi VÀ xóa file đích không còn ở nguồn (mặc định cách ly).",
                    "镜像：复制更改并删除源中已不存在的目标文件（默认隔离）。");
                case CopyMode.MoveOverwrite: return L(
                    "Copy, verify SHA-256, then delete each source file. Overwrites same-name destination files.",
                    "Chép, kiểm chứng SHA-256, rồi xóa từng file nguồn. Ghi đè file đích trùng tên.",
                    "复制、校验 SHA-256 后删除每个源文件。覆盖同名目标文件。");
                case CopyMode.MoveNoOverwrite: return L(
                    "Move only files missing at the destination; same-name files stay in the source.",
                    "Chỉ chuyển file chưa có ở đích; file trùng tên ở lại nguồn.",
                    "只移动目标缺少的文件；同名文件留在源中。");
                default: return L(
                    "Delete everything matched in the sources (quarantine/Recycle Bin by default). Not secure erasure.",
                    "Xóa mọi thứ khớp trong nguồn (mặc định cách ly/Thùng rác). Không phải xóa an toàn.",
                    "删除源中匹配的全部内容（默认隔离/回收站）。不是安全擦除。");
            }
        }

        void RefreshModeUi()
        {
            CopyJob job = SelectedJob();
            if (job == null) return;
            _modeDesc.Text = ModeDescription(job.Mode);
            bool dangerous = job.IsDangerous;
            _dangerBanner.Visible = dangerous ||
                job.Mode == CopyMode.CopyOverwrite;
            _dangerBanner.Text = dangerous
                ? L("⚠ DANGEROUS MODE: preview + typed confirmation are mandatory before running.",
                    "⚠ CHẾ ĐỘ NGUY HIỂM: bắt buộc xem trước + gõ xác nhận trước khi chạy.",
                    "⚠ 危险模式：运行前必须预览 + 输入确认。")
                : L("Overwrite mode: preview shows every file that will be replaced.",
                    "Chế độ ghi đè: xem trước hiện mọi file sẽ bị thay thế.",
                    "覆盖模式：预览显示每个将被替换的文件。");
            Palette p = ThemeManager.Current;
            _dangerBanner.ForeColor = dangerous ? p.Danger : p.Warning;
            _dangerBanner.BackColor = Color.FromArgb(36,
                dangerous ? p.Danger : p.Warning);
        }

        // ---------- schedule page ----------

        Control BuildSchedulePage()
        {
            TableLayoutPanel root = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4,
                Margin = new Padding(0), Padding = new Padding(Draw.SI(4))
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            root.Controls.Add(WrapLabel(L(
                "Schedule the selected queue job with Windows Task Scheduler. Tasks are registered under \\AIO_Tools_ITHelpdesk\\CopyQueue\\<job name>, run the app headless (no window, log file, exit code), as your logged-on user with no stored Windows password. Refresh reads the real Task Scheduler state; a missing/orphan task is shown honestly and re-registering repairs it.",
                "Hẹn giờ job đang chọn bằng Windows Task Scheduler. Task đăng ký trong \\AIO_Tools_ITHelpdesk\\CopyQueue\\<tên job>, chạy app ẩn (không cửa sổ, có nhật ký và mã kết quả), bằng tài khoản đang đăng nhập, không lưu mật khẩu Windows. Làm mới đọc trạng thái thật của Task Scheduler; task thiếu/mồ côi hiện rõ và đăng ký lại sẽ sửa.",
                "用 Windows 任务计划程序安排所选队列任务。任务注册在 \\AIO_Tools_ITHelpdesk\\CopyQueue\\<任务名>，无界面运行应用（有日志和退出码），以您登录的用户运行，不存储 Windows 密码。刷新读取任务计划程序真实状态；缺失/孤立任务如实显示，重新注册可修复。"),
                true), 0, 0);

            TableLayoutPanel spec = Grid(2);
            spec.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Draw.SI(190)));
            spec.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _scheduleKindCombo = PanelUi.Combo(new[] {
                L("Every N hours", "Mỗi N giờ", "每 N 小时"),
                L("Daily at fixed time(s)", "Hằng ngày giờ cố định", "每天固定时间"),
                L("Weekly on chosen days", "Hằng tuần ngày đã chọn", "每周所选日期")
            }, 1, 320);
            _scheduleKindCombo.SelectedIndexChanged += (s, e) => ApplyScheduleEditor();
            AddRow(spec, Caption(L("Schedule type", "Loại lịch", "计划类型")), _scheduleKindCombo);
            _intervalNum = new NumericUpDown {
                Minimum = 1, Maximum = 23, Value = 2, Width = Draw.SI(90),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(6), Draw.SI(4))
            };
            _intervalNum.ValueChanged += (s, e) => ApplyScheduleEditor();
            AddRow(spec, Caption(L("Interval (hours)", "Khoảng cách (giờ)", "间隔（小时）")), _intervalNum);
            _timesBox = Input("12:00, 17:30");
            _timesBox.TextChanged += (s, e) => ApplyScheduleEditor();
            Tip(_timesBox, "One or more 24-hour times separated by commas, e.g. 12:00, 17:30.",
                "Một hoặc nhiều giờ 24h cách nhau dấu phẩy, vd 12:00, 17:30.",
                "一个或多个 24 小时时间，逗号分隔，如 12:00, 17:30。");
            AddRow(spec, Caption(L("Time(s) HH:mm", "Giờ HH:mm", "时间 HH:mm")), _timesBox);
            FlowLayoutPanel days = PanelUi.Toolbar();
            string[] dayNames = {
                L("Sun", "CN", "周日"), L("Mon", "T2", "周一"),
                L("Tue", "T3", "周二"), L("Wed", "T4", "周三"),
                L("Thu", "T5", "周四"), L("Fri", "T6", "周五"),
                L("Sat", "T7", "周六") };
            for (int i = 0; i < 7; i++)
            {
                _dayChecks[i] = PanelUi.Check(dayNames[i], i >= 1 && i <= 5);
                _dayChecks[i].CheckedChanged += (s, e) => ApplyScheduleEditor();
                days.Controls.Add(_dayChecks[i]);
            }
            AddRow(spec, Caption(L("Weekdays", "Ngày trong tuần", "星期")), days);
            _missedCheck = PanelUi.Check(L(
                "Run missed task as soon as possible (PC was off/asleep)",
                "Chạy bù khi lỡ lịch (máy tắt/ngủ)",
                "错过后尽快补跑（关机/睡眠）"), true);
            _missedCheck.CheckedChanged += (s, e) => ApplyScheduleEditor();
            AddRow(spec, Caption(string.Empty), _missedCheck);
            FlowLayoutPanel actions = PanelUi.Toolbar();
            FluentButton register = Btn(L("Register / Modify job",
                "Đăng ký / Sửa job", "注册 / 修改任务"), 210,
                ButtonKind.Primary, () => RegisterSelected());
            Tip(register,
                "Takes the selected job's current sources/destination/mode/options/schedule and registers or updates its Windows task.",
                "Lấy nguồn/đích/chế độ/tùy chọn/lịch hiện tại của job đang chọn và đăng ký hoặc cập nhật task Windows.",
                "使用所选任务当前源/目标/模式/选项/计划，注册或更新其 Windows 任务。");
            actions.Controls.AddRange(new Control[] {
                register,
                Btn(L("Delete selected job(s)", "Xóa job đã chọn", "删除所选任务"),
                    200, ButtonKind.Standard, () => DeleteSelectedScheduled()),
                Btn(L("Open Windows Task Scheduler", "Mở Windows Task Scheduler",
                    "打开 Windows 任务计划程序"), 260, ButtonKind.Standard,
                    OpenTaskScheduler),
                Btn(L("Refresh status", "Làm mới trạng thái", "刷新状态"), 160,
                    ButtonKind.Standard, () => RefreshScheduleList()),
                Btn(L("Enable", "Bật", "启用"), 100, ButtonKind.Standard,
                    () => SetSelectedEnabled(true)),
                Btn(L("Disable", "Tắt", "禁用"), 100, ButtonKind.Standard,
                    () => SetSelectedEnabled(false)),
                Btn(L("Run now", "Chạy ngay", "立即运行"), 120, ButtonKind.Standard,
                    RunSelectedNow),
                Btn(L("View last log", "Xem nhật ký gần nhất", "查看最近日志"), 180,
                    ButtonKind.Standard, ViewLastLog)
            });
            AddRow(spec, Caption(string.Empty), actions);
            root.Controls.Add(Section(L("Schedule for selected job",
                "Lịch cho job đang chọn", "所选任务计划"), spec), 0, 1);

            _scheduleList = MakeList(
                new[] { L("Job / task", "Job / task", "任务"),
                        L("Registered", "Đã đăng ký", "已注册"),
                        L("State", "Trạng thái", "状态"),
                        L("Next run", "Lần chạy tới", "下次运行"),
                        L("Last run", "Lần chạy trước", "上次运行"),
                        L("Last result", "Kết quả trước", "上次结果") },
                new[] { 320, 110, 130, 180, 180, 160 });
            _scheduleList.MultiSelect = true;
            root.Controls.Add(_scheduleList, 0, 2);
            _scheduleStatus = WrapLabel(string.Empty, true);
            root.Controls.Add(_scheduleStatus, 0, 3);
            return root;
        }

        void ApplyScheduleEditor()
        {
            if (_loading) return;
            CopyJob job = SelectedJob();
            if (job == null) return;
            if (job.Schedule == null) job.Schedule = new CopyScheduleSpec();
            job.Schedule.Kind = (CopyScheduleKind)_scheduleKindCombo.SelectedIndex;
            job.Schedule.IntervalHours = (int)_intervalNum.Value;
            job.Schedule.Times = new List<string>();
            foreach (string part in (_timesBox.Text ?? string.Empty)
                         .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                job.Schedule.Times.Add(part.Trim());
            job.Schedule.Days = new List<int>();
            for (int i = 0; i < 7; i++)
                if (_dayChecks[i].Checked) job.Schedule.Days.Add(i);
            job.Schedule.StartWhenAvailable = _missedCheck.Checked;
        }

        void LoadScheduleEditor(CopyJob job)
        {
            if (job == null || _scheduleKindCombo == null) return;
            CopyScheduleSpec spec = job.Schedule ?? new CopyScheduleSpec();
            _scheduleKindCombo.SelectedIndex = (int)spec.Kind;
            _intervalNum.Value = Math.Max(1, Math.Min(23, spec.IntervalHours));
            _timesBox.Text = string.Join(", ", spec.Times.ToArray());
            for (int i = 0; i < 7; i++)
                _dayChecks[i].Checked = spec.Days.Contains(i);
            _missedCheck.Checked = spec.StartWhenAvailable;
        }

        async void RefreshScheduleList()
        {
            if (_scheduleList == null) return;
            SetScheduleStatus(L("Reading Task Scheduler state...",
                "Đang đọc trạng thái Task Scheduler...", "正在读取任务计划程序状态..."));
            List<CopyJob> jobs = new List<CopyJob>(_jobs);
            try
            {
                List<KeyValuePair<string, CopyScheduledTaskInfo>> rows =
                    await Task.Run(() =>
                    {
                        List<KeyValuePair<string, CopyScheduledTaskInfo>> list =
                            new List<KeyValuePair<string, CopyScheduledTaskInfo>>();
                        HashSet<string> known =
                            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        foreach (CopyJob job in jobs)
                        {
                            string path = CopyQueueScheduleHelper.TaskPathFor(job);
                            known.Add(path);
                            list.Add(new KeyValuePair<string, CopyScheduledTaskInfo>(
                                job.Name, CopyQueueScheduleHelper.QueryTask(path)));
                        }
                        foreach (string path in
                                 CopyQueueScheduleHelper.ListFolderTaskPaths())
                        {
                            if (known.Contains(path)) continue;
                            list.Add(new KeyValuePair<string, CopyScheduledTaskInfo>(
                                L("(orphan task) ", "(task mồ côi) ", "（孤立任务）") +
                                path, CopyQueueScheduleHelper.QueryTask(path)));
                        }
                        return list;
                    });
                PanelUi.Ui(this, () =>
                {
                    _scheduleList.BeginUpdate();
                    _scheduleList.Items.Clear();
                    Palette p = ThemeManager.Current;
                    foreach (KeyValuePair<string, CopyScheduledTaskInfo> row in rows)
                    {
                        CopyScheduledTaskInfo info = row.Value;
                        ListViewItem item = new ListViewItem(row.Key);
                        item.Tag = info.TaskPath;
                        item.UseItemStyleForSubItems = false;
                        item.SubItems.Add(info.Exists
                            ? L("Yes", "Có", "是") : L("No / missing", "Chưa / thiếu", "否 / 缺失"));
                        item.SubItems.Add(info.Exists
                            ? (info.Enabled == false
                                ? L("Disabled", "Đã tắt", "已禁用") : info.State)
                            : "-");
                        item.SubItems.Add(info.NextRun);
                        item.SubItems.Add(info.LastRun);
                        item.SubItems.Add(info.LastResult);
                        Color stateColor = !info.Exists ? p.Warning
                            : info.Enabled == false ? p.TextSecondary
                            : p.Success;
                        item.SubItems[1].ForeColor = stateColor;
                        item.SubItems[2].ForeColor = stateColor;
                        if (info.LastResult == "0")
                            item.SubItems[5].ForeColor = p.Success;
                        else if (info.LastResult.Length > 0 &&
                                 info.LastResult != "267011")
                            item.SubItems[5].ForeColor = p.Danger;
                        _scheduleList.Items.Add(item);
                    }
                    _scheduleList.EndUpdate();
                });
                SetScheduleStatus(L(
                    "Status read from Windows Task Scheduler. Last result 0 = success; 267011 = never run yet.",
                    "Trạng thái đọc từ Windows Task Scheduler. Kết quả trước 0 = thành công; 267011 = chưa chạy lần nào.",
                    "状态来自 Windows 任务计划程序。上次结果 0 = 成功；267011 = 尚未运行。"));
            }
            catch (Exception ex)
            {
                SetScheduleStatus(L("Could not read Task Scheduler: ",
                    "Không đọc được Task Scheduler: ", "无法读取任务计划程序：") + ex.Message);
            }
        }

        void SetScheduleStatus(string text)
        {
            PanelUi.Ui(this, () => { _scheduleStatus.Text = text; });
        }

        List<string> SelectedTaskPaths()
        {
            List<string> paths = new List<string>();
            foreach (ListViewItem item in _scheduleList.SelectedItems)
            {
                string path = item.Tag as string;
                if (!string.IsNullOrEmpty(path)) paths.Add(path);
            }
            return paths;
        }

        async void RegisterSelected()
        {
            ApplyEditor();
            ApplyScheduleEditor();
            CopyJob job = SelectedJob();
            if (job == null) { SetStatus(L("Select a job first.", "Chọn job trước.", "先选择任务。")); return; }
            string error = CopyQueueHelper.ValidateJob(job) ??
                           CopyQueueScheduleHelper.ValidateSpec(job.Schedule);
            if (error != null) { ShowError(error); return; }
            if (job.IsDangerous)
            {
                CopyPreview preview = await Task.Run(() =>
                    CopyQueueHelper.BuildPreview(job, CancellationToken.None));
                if (!ConfirmDangerous(job, preview,
                        L("Register dangerous scheduled job?",
                          "Đăng ký job hẹn giờ nguy hiểm?",
                          "注册危险的计划任务？")))
                    return;
                job.AllowDangerousScheduled = true;
            }
            SetScheduleStatus(L("Registering task...", "Đang đăng ký task...", "正在注册任务..."));
            SchtasksResult result = await Task.Run(() =>
                CopyQueueScheduleHelper.RegisterOrModify(job));
            SetScheduleStatus(result.Message);
            Log(result.Message);
            RefreshScheduleList();
        }

        async void DeleteSelectedScheduled()
        {
            List<string> paths = SelectedTaskPaths();
            if (paths.Count == 0)
            {
                SetScheduleStatus(L("Select scheduled job row(s) first.",
                    "Chọn dòng job đã hẹn giờ trước.", "先选择计划任务行。"));
                return;
            }
            DialogResult answer = MessageBox.Show(this,
                L("Delete the selected scheduled job(s) from Task Scheduler and remove matching job(s) from the app queue?\n\n",
                  "Xóa job hẹn giờ đã chọn khỏi Task Scheduler và bỏ job tương ứng khỏi hàng chờ app?\n\n",
                  "从任务计划程序删除所选计划任务，并从应用队列移除对应任务？\n\n") +
                string.Join("\n", paths.ToArray()),
                L("Delete scheduled job(s)", "Xóa job hẹn giờ", "删除计划任务"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes) return;
            List<string> messages = await Task.Run(() =>
            {
                List<string> list = new List<string>();
                foreach (string path in paths)
                    list.Add(CopyQueueScheduleHelper.DeleteTask(path).Message);
                return list;
            });
            _jobs.RemoveAll(job => paths.Contains(
                CopyQueueScheduleHelper.TaskPathFor(job)));
            if (_jobs.Count == 0)
                _jobs.Add(new CopyJob { Name = L("Backup job", "Job sao lưu", "备份任务") });
            RefreshQueueList(0);
            LoadEditor(SelectedJob());
            foreach (string message in messages) Log(message);
            SetScheduleStatus(string.Join(" ", messages.ToArray()));
            RefreshScheduleList();
        }

        async void SetSelectedEnabled(bool enabled)
        {
            List<string> paths = SelectedTaskPaths();
            if (paths.Count == 0) return;
            foreach (string path in paths)
            {
                SchtasksResult result = await Task.Run(() =>
                    CopyQueueScheduleHelper.SetEnabled(path, enabled));
                Log(result.Message);
            }
            RefreshScheduleList();
        }

        async void RunSelectedNow()
        {
            List<string> paths = SelectedTaskPaths();
            if (paths.Count == 0) return;
            foreach (string path in paths)
            {
                SchtasksResult result = await Task.Run(() =>
                    CopyQueueScheduleHelper.RunNow(path));
                Log(result.Message);
                SetScheduleStatus(result.Message);
            }
        }

        void OpenTaskScheduler()
        {
            try
            {
                string system32 = Environment.GetFolderPath(
                    Environment.SpecialFolder.System);
                Process.Start(Path.Combine(system32, "taskschd.msc"));
            }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        void ViewLastLog()
        {
            string path = CopyQueueScheduleHelper.LatestLogPath();
            if (path == null)
            {
                SetScheduleStatus(L("No headless log yet - run the task once first.",
                    "Chưa có nhật ký chạy ẩn - hãy chạy task một lần trước.",
                    "尚无无界面日志 - 请先运行一次任务。"));
                return;
            }
            try { Process.Start("notepad.exe", "\"" + path + "\""); }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        // ---------- queue + editor ----------

        CopyJob SelectedJob()
        {
            if (_queueList != null && _queueList.SelectedIndices.Count > 0)
            {
                int index = _queueList.SelectedIndices[0];
                if (index >= 0 && index < _jobs.Count) return _jobs[index];
            }
            return _jobs.Count > 0 ? _jobs[0] : null;
        }

        int SelectedIndex()
        {
            return _queueList != null && _queueList.SelectedIndices.Count > 0
                ? _queueList.SelectedIndices[0] : 0;
        }

        string StatusOf(CopyJob job)
        {
            string status;
            return _status.TryGetValue(job.Id, out status)
                ? status : L("Queued", "Đang chờ", "排队中");
        }

        Color StatusColorOf(string status, Palette p)
        {
            if (status == L("Running", "Đang chạy", "运行中")) return p.Info;
            if (status == L("Paused", "Tạm dừng", "已暂停")) return p.Warning;
            if (status == L("Done", "Hoàn thành", "完成")) return p.Success;
            if (status == L("Error", "Có lỗi", "有错误")) return p.Danger;
            if (status == L("Cancelled", "Đã hủy", "已取消")) return p.Warning;
            return p.TextSecondary;
        }

        void RefreshQueueList(int selectIndex)
        {
            if (_queueList == null) return;
            _loading = true;
            try
            {
                _queueList.BeginUpdate();
                _queueList.Items.Clear();
                Palette p = ThemeManager.Current;
                for (int i = 0; i < _jobs.Count; i++)
                {
                    CopyJob job = _jobs[i];
                    ListViewItem item = new ListViewItem((i + 1).ToString());
                    item.UseItemStyleForSubItems = false;
                    item.SubItems.Add(job.Name);
                    item.SubItems.Add(ModeNames()[(int)job.Mode]);
                    string status = StatusOf(job);
                    item.SubItems.Add(status);
                    item.SubItems[3].ForeColor = StatusColorOf(status, p);
                    if (job.IsDangerous)
                        item.SubItems[2].ForeColor = p.Danger;
                    item.SubItems.Add(job.Mode == CopyMode.DeleteAll
                        ? L("(delete sources)", "(xóa nguồn)", "（删除源）")
                        : job.Destination);
                    _queueList.Items.Add(item);
                }
                _queueList.EndUpdate();
                if (_jobs.Count > 0)
                {
                    int index = Math.Max(0, Math.Min(selectIndex, _jobs.Count - 1));
                    _queueList.Items[index].Selected = true;
                    _queueList.Items[index].Focused = true;
                }
            }
            finally { _loading = false; }
        }

        void SetJobStatus(CopyJob job, string status)
        {
            _status[job.Id] = status;
            PanelUi.Ui(this, () => RefreshQueueList(SelectedIndex()));
        }

        void LoadEditor(CopyJob job)
        {
            if (job == null || _nameBox == null) return;
            _loading = true;
            try
            {
                _nameBox.Text = job.Name;
                _modeCombo.SelectedIndex = (int)job.Mode;
                _sourceList.Items.Clear();
                foreach (string source in job.Sources)
                    _sourceList.Items.Add(source);
                _destBox.Text = job.Destination;
                _smbUserBox.Text = job.SmbUserName;
                _smbPasswordBox.Text = string.Empty;
                _smbStateLabel.Text = string.IsNullOrEmpty(job.SmbPasswordProtected)
                    ? L("No SMB password stored. Empty = use your Windows logon.",
                        "Chưa lưu mật khẩu SMB. Trống = dùng đăng nhập Windows.",
                        "未存储 SMB 密码。空 = 使用 Windows 登录。")
                    : L("SMB password stored DPAPI-protected for your Windows account. Exported presets never contain it.",
                        "Mật khẩu SMB đã lưu DPAPI theo tài khoản Windows. Preset xuất ra không bao giờ chứa nó.",
                        "SMB 密码已用 DPAPI 按您的 Windows 账号保护。导出的预设永不包含它。");
                _includeBox.Text = job.IncludePatterns;
                _excludeBox.Text = job.ExcludePatterns;
                _bufferNum.Value = Math.Max(1, Math.Min(64, job.BufferMb));
                _thresholdNum.Value = Math.Max(1,
                    Math.Min(100000, job.DeleteConfirmThreshold));
                _dispositionCombo.SelectedIndex = (int)job.DeleteDisposition;
                _nonstopCheck.Checked = job.Nonstop;
                _verifyCheck.Checked = job.VerifySha256;
                _emptyCheck.Checked = job.CreateEmptyFolders;
                LoadScheduleEditor(job);
            }
            finally { _loading = false; }
            RefreshModeUi();
        }

        void ApplyEditor()
        {
            if (_loading || _nameBox == null) return;
            CopyJob job = SelectedJob();
            if (job == null) return;
            job.Name = string.IsNullOrWhiteSpace(_nameBox.Text)
                ? "Job" : _nameBox.Text.Trim();
            job.Mode = (CopyMode)_modeCombo.SelectedIndex;
            job.Destination = _destBox.Text.Trim();
            job.SmbUserName = _smbUserBox.Text.Trim();
            job.IncludePatterns = _includeBox.Text.Trim();
            job.ExcludePatterns = _excludeBox.Text.Trim();
            job.BufferMb = (int)_bufferNum.Value;
            job.DeleteConfirmThreshold = (int)_thresholdNum.Value;
            job.DeleteDisposition = (DeleteDisposition)_dispositionCombo.SelectedIndex;
            job.Nonstop = _nonstopCheck.Checked;
            job.VerifySha256 = _verifyCheck.Checked;
            job.CreateEmptyFolders = _emptyCheck.Checked;
            int index = SelectedIndex();
            if (index >= 0 && index < _queueList.Items.Count)
            {
                _queueList.Items[index].SubItems[1].Text = job.Name;
                _queueList.Items[index].SubItems[2].Text = ModeNames()[(int)job.Mode];
                _queueList.Items[index].SubItems[4].Text =
                    job.Mode == CopyMode.DeleteAll
                        ? L("(delete sources)", "(xóa nguồn)", "（删除源）")
                        : job.Destination;
            }
        }

        void AddJob()
        {
            if (_running) return;
            ApplyEditor();
            _jobs.Add(new CopyJob {
                Name = L("Job ", "Job ", "任务 ") + (_jobs.Count + 1)
            });
            RefreshQueueList(_jobs.Count - 1);
            LoadEditor(SelectedJob());
        }

        void DuplicateJob()
        {
            if (_running) return;
            ApplyEditor();
            CopyJob job = SelectedJob();
            if (job == null) return;
            CopyJob copy = job.Clone();
            copy.Name = job.Name + L(" (copy)", " (bản sao)", "（副本）");
            copy.AllowDangerousScheduled = false;
            _jobs.Insert(SelectedIndex() + 1, copy);
            RefreshQueueList(SelectedIndex() + 1);
            LoadEditor(SelectedJob());
        }

        void RemoveJob()
        {
            if (_running || _jobs.Count == 0) return;
            int index = SelectedIndex();
            _jobs.RemoveAt(index);
            if (_jobs.Count == 0)
                _jobs.Add(new CopyJob { Name = L("Backup job", "Job sao lưu", "备份任务") });
            RefreshQueueList(Math.Min(index, _jobs.Count - 1));
            LoadEditor(SelectedJob());
        }

        void MoveJob(int delta)
        {
            if (_running) return;
            ApplyEditor();
            int index = SelectedIndex();
            int target = index + delta;
            if (target < 0 || target >= _jobs.Count) return;
            CopyJob job = _jobs[index];
            _jobs.RemoveAt(index);
            _jobs.Insert(target, job);
            RefreshQueueList(target);
            LoadEditor(SelectedJob());
        }

        void OnDrop(object sender, DragEventArgs e)
        {
            string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null || _running) return;
            CopyJob job = SelectedJob();
            if (job == null) return;
            foreach (string path in paths)
                if (!job.Sources.Contains(path)) job.Sources.Add(path);
            LoadEditor(job);
            SetStatus(L("Source(s) added: ", "Đã thêm nguồn: ", "已添加源：") +
                      string.Join("; ", paths));
        }

        void AddSourceFiles()
        {
            using (OpenFileDialog dialog = new OpenFileDialog {
                       Multiselect = true,
                       Title = L("Add source files", "Thêm file nguồn", "添加源文件") })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                CopyJob job = SelectedJob();
                foreach (string file in dialog.FileNames)
                    if (!job.Sources.Contains(file)) job.Sources.Add(file);
                LoadEditor(job);
            }
        }

        void AddSourceFolder()
        {
            string picked = FolderPicker.ShowDialog(this,
                L("Add source folder", "Thêm thư mục nguồn", "添加源文件夹"), null);
            if (string.IsNullOrEmpty(picked)) return;
            CopyJob job = SelectedJob();
            if (!job.Sources.Contains(picked)) job.Sources.Add(picked);
            LoadEditor(job);
        }

        void RemoveSource()
        {
            CopyJob job = SelectedJob();
            if (job == null || _sourceList.SelectedIndex < 0) return;
            job.Sources.RemoveAt(_sourceList.SelectedIndex);
            LoadEditor(job);
        }

        void BrowseDest()
        {
            string picked = FolderPicker.ShowDialog(this,
                L("Choose destination folder", "Chọn thư mục đích", "选择目标文件夹"),
                string.IsNullOrWhiteSpace(_destBox.Text) ? null : _destBox.Text);
            if (!string.IsNullOrEmpty(picked)) _destBox.Text = picked;
        }

        void SaveSmbPassword()
        {
            CopyJob job = SelectedJob();
            if (job == null) return;
            ApplyEditor();
            if (string.IsNullOrEmpty(_smbPasswordBox.Text))
            {
                ShowError(L("Type the SMB password first.",
                    "Nhập mật khẩu SMB trước.", "先输入 SMB 密码。"));
                return;
            }
            try
            {
                job.SmbPasswordProtected =
                    CopyQueueHelper.ProtectSecret(_smbPasswordBox.Text);
                _smbPasswordBox.Text = string.Empty;
                LoadEditor(job);
                SetStatus(L("SMB password saved DPAPI-protected (never plaintext).",
                    "Đã lưu mật khẩu SMB bằng DPAPI (không bao giờ chữ thường).",
                    "SMB 密码已用 DPAPI 保存（绝不明文）。"));
            }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        void ClearSmbPassword()
        {
            CopyJob job = SelectedJob();
            if (job == null) return;
            job.SmbPasswordProtected = string.Empty;
            _smbPasswordBox.Text = string.Empty;
            LoadEditor(job);
        }

        async void TestConnection()
        {
            ApplyEditor();
            CopyJob job = SelectedJob();
            if (job == null) return;
            string error = CopyQueueHelper.ValidateJob(job);
            if (error != null) { ShowError(error); return; }
            SetStatus(L("Testing destination connection...",
                "Đang kiểm tra kết nối đích...", "正在测试目标连接..."));
            string result = await Task.Run(() =>
            {
                CopyQueueHelper.SmbConnection connection = null;
                try
                {
                    connection = CopyQueueHelper.ConnectSmbIfNeeded(job);
                    return CopyQueueHelper.CheckDestination(job) ??
                        L("Destination reachable: ", "Đích kết nối được: ", "目标可达：") +
                        job.Destination;
                }
                catch (Exception ex) { return ex.Message; }
                finally { if (connection != null) connection.Dispose(); }
            });
            SetStatus(result);
            Log(result);
        }

        void SavePreset()
        {
            ApplyEditor();
            using (SaveFileDialog dialog = new SaveFileDialog {
                       Filter = "Copy Queue preset (*.json)|*.json",
                       FileName = "copy-queue-preset.json" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    // Export never contains the DPAPI secret blob.
                    CopyQueueHelper.SavePreset(dialog.FileName, _jobs, false);
                    SetStatus(L("Preset saved (SMB password excluded): ",
                        "Đã lưu preset (không chứa mật khẩu SMB): ",
                        "预设已保存（不含 SMB 密码）：") + dialog.FileName);
                }
                catch (Exception ex) { ShowError(ex.Message); }
            }
        }

        void LoadPreset()
        {
            if (_running) return;
            using (OpenFileDialog dialog = new OpenFileDialog {
                       Filter = "Copy Queue preset (*.json)|*.json" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    List<CopyJob> jobs = CopyQueueHelper.LoadPreset(dialog.FileName);
                    _jobs.Clear();
                    _jobs.AddRange(jobs);
                    _status.Clear();
                    RefreshQueueList(0);
                    LoadEditor(SelectedJob());
                    SetStatus(L("Preset loaded: ", "Đã mở preset: ", "预设已打开：") +
                              dialog.FileName);
                }
                catch (Exception ex) { ShowError(ex.Message); }
            }
        }

        // ---------- preview / run ----------

        void ShowPreview(CopyJob job, CopyPreview preview)
        {
            PanelUi.Ui(this, () =>
            {
                _previewList.BeginUpdate();
                _previewList.Items.Clear();
                Palette p = ThemeManager.Current;
                int shown = 0;
                foreach (CopyPlanItem item in preview.Items)
                {
                    if (shown++ >= 5000) break; // keep UI responsive; counts stay exact
                    ListViewItem row = new ListViewItem(item.Action.ToString());
                    row.UseItemStyleForSubItems = false;
                    row.SubItems.Add(item.Source);
                    row.SubItems.Add(item.Destination);
                    row.SubItems.Add(PanelUi.FormatBytes(item.Size));
                    row.SubItems.Add(item.Reason);
                    row.SubItems[0].ForeColor =
                        item.Action == CopyPlanAction.Delete ? p.Danger
                        : item.Action == CopyPlanAction.Overwrite ? p.Warning
                        : item.Action == CopyPlanAction.Skip ? p.TextSecondary
                        : p.Success;
                    _previewList.Items.Add(row);
                }
                _previewList.EndUpdate();
                SetStatus(string.Format(
                    L("{0}: copy {1}, overwrite {2}, skip {3}, delete {4} ({5} to copy). Preview changed nothing.",
                      "{0}: chép {1}, ghi đè {2}, bỏ qua {3}, xóa {4} ({5} sẽ chép). Xem trước không thay đổi gì.",
                      "{0}：复制 {1}，覆盖 {2}，跳过 {3}，删除 {4}（待复制 {5}）。预览未做任何更改。"),
                    job.Name, preview.CopyCount, preview.OverwriteCount,
                    preview.SkipCount, preview.DeleteCount,
                    PanelUi.FormatBytes(preview.CopyBytes)));
            });
        }

        async void PreviewAll()
        {
            if (_running) return;
            ApplyEditor();
            SetBusy(true, false);
            try
            {
                foreach (CopyJob job in new List<CopyJob>(_jobs))
                {
                    string error = CopyQueueHelper.ValidateJob(job);
                    if (error != null) { ShowError(job.Name + ": " + error); return; }
                    CopyPreview preview = await Task.Run(() =>
                        CopyQueueHelper.BuildPreview(job, CancellationToken.None));
                    if (preview.Error != null) { ShowError(preview.Error); return; }
                    ShowPreview(job, preview);
                    Log("PREVIEW " + job.Name + " copy=" + preview.CopyCount +
                        " overwrite=" + preview.OverwriteCount +
                        " skip=" + preview.SkipCount +
                        " delete=" + preview.DeleteCount);
                }
            }
            catch (Exception ex) { ShowError(ex.Message); }
            finally { SetBusy(false); }
        }

        string TypedConfirmName(CopyJob job)
        {
            string anchor = job.Mode == CopyMode.DeleteAll && job.Sources.Count > 0
                ? job.Sources[0] : job.Destination;
            string trimmed = (anchor ?? string.Empty).TrimEnd('\\', '/');
            int slash = trimmed.LastIndexOf('\\');
            return slash >= 0 && slash < trimmed.Length - 1
                ? trimmed.Substring(slash + 1) : trimmed;
        }

        bool ConfirmDangerous(CopyJob job, CopyPreview preview, string title)
        {
            ShowPreview(job, preview);
            string expected = TypedConfirmName(job);
            bool overThreshold = preview.DeleteCount > job.DeleteConfirmThreshold ||
                                 preview.OverwriteCount > job.DeleteConfirmThreshold;
            using (Form dialog = new Form {
                       Text = title, Width = Draw.SI(560), Height = Draw.SI(360),
                       StartPosition = FormStartPosition.CenterParent,
                       MinimizeBox = false, MaximizeBox = false,
                       ShowInTaskbar = false })
            {
                TableLayoutPanel root = PanelUi.Rows(0, 42, 42, 42);
                root.Padding = new Padding(Draw.SI(14));
                Label text = WrapLabel(string.Format(
                    L("Job '{0}' mode {1}.\nCopy {2}, overwrite {3}, skip {4}, delete {5} ({6}).\nDestination: {7}\nRemoved files go to: {8}.\nReview the Preview tab list, then type the folder name '{9}' to confirm.",
                      "Job '{0}' chế độ {1}.\nChép {2}, ghi đè {3}, bỏ qua {4}, xóa {5} ({6}).\nĐích: {7}\nFile bị xóa đưa vào: {8}.\nXem danh sách ở tab Xem trước, rồi gõ tên thư mục '{9}' để xác nhận.",
                      "任务 '{0}' 模式 {1}。\n复制 {2}，覆盖 {3}，跳过 {4}，删除 {5}（{6}）。\n目标：{7}\n删除文件移至：{8}。\n查看预览列表，然后输入文件夹名 '{9}' 确认。"),
                    job.Name, ModeNames()[(int)job.Mode], preview.CopyCount,
                    preview.OverwriteCount, preview.SkipCount, preview.DeleteCount,
                    PanelUi.FormatBytes(preview.DeleteBytes),
                    job.Mode == CopyMode.DeleteAll
                        ? string.Join("; ", job.Sources.ToArray()) : job.Destination,
                    job.DeleteDisposition.ToString(), expected), false);
                root.Controls.Add(text, 0, 0);
                TextBox typed = Input(string.Empty);
                root.Controls.Add(typed, 0, 1);
                CheckBox extra = PanelUi.Check(string.Format(
                    L("I understand this affects more than {0} files (delete/overwrite threshold).",
                      "Tôi hiểu việc này ảnh hưởng hơn {0} file (ngưỡng xóa/ghi đè).",
                      "我理解这影响超过 {0} 个文件（删除/覆盖阈值）。"),
                    job.DeleteConfirmThreshold), false);
                extra.Visible = overThreshold;
                root.Controls.Add(extra, 0, 2);
                FlowLayoutPanel bar = PanelUi.Toolbar();
                FluentButton ok = Btn(L("Confirm and continue", "Xác nhận và tiếp tục",
                    "确认并继续"), 200, ButtonKind.Primary,
                    () => { dialog.DialogResult = DialogResult.OK; dialog.Close(); });
                FluentButton cancel = Btn(L("Cancel", "Hủy", "取消"), 120,
                    ButtonKind.Standard,
                    () => { dialog.DialogResult = DialogResult.Cancel; dialog.Close(); });
                bar.Controls.AddRange(new Control[] { ok, cancel });
                root.Controls.Add(bar, 0, 3);
                dialog.Controls.Add(root);
                dialog.AcceptButton = ok;
                dialog.CancelButton = cancel;
                if (dialog.ShowDialog(this) != DialogResult.OK) return false;
                if (!string.Equals(typed.Text.Trim(), expected,
                        StringComparison.OrdinalIgnoreCase))
                {
                    ShowError(L("Typed name does not match '", "Tên gõ không khớp '",
                        "输入名称与 '") + expected + L("'. Nothing was run.",
                        "'. Chưa chạy gì cả.", "' 不符。未运行任何内容。"));
                    return false;
                }
                if (overThreshold && !extra.Checked)
                {
                    ShowError(L("Extra threshold confirmation was not checked. Nothing was run.",
                        "Chưa tick xác nhận ngưỡng thêm. Chưa chạy gì cả.",
                        "未勾选额外阈值确认。未运行任何内容。"));
                    return false;
                }
                return true;
            }
        }

        async void RunQueue()
        {
            if (_running) return;
            ApplyEditor();
            _control = new CopyRunControl();
            SetBusy(true);
            try
            {
                foreach (CopyJob job in new List<CopyJob>(_jobs))
                {
                    if (_control.QueueCancel.IsCancellationRequested) break;
                    _control.BeginJob();
                    string error = CopyQueueHelper.ValidateJob(job);
                    if (error != null)
                    {
                        SetJobStatus(job, L("Error", "Có lỗi", "有错误"));
                        ShowError(job.Name + ": " + error);
                        break;
                    }
                    SetJobStatus(job, L("Running", "Đang chạy", "运行中"));
                    SetStatus(L("Previewing ", "Đang xem trước ", "正在预览 ") + job.Name + "...");
                    CopyPreview preview = await Task.Run(() =>
                        CopyQueueHelper.BuildPreview(job, _control.JobToken));
                    if (preview.Error != null)
                    {
                        SetJobStatus(job, L("Error", "Có lỗi", "有错误"));
                        ShowError(preview.Error);
                        break;
                    }
                    ShowPreview(job, preview);
                    bool needsTyped = job.IsDangerous ||
                        preview.OverwriteCount > job.DeleteConfirmThreshold ||
                        preview.CopyBytes > 1024L * 1024 * 1024 &&
                        preview.OverwriteCount > 0;
                    if (needsTyped)
                    {
                        if (!ConfirmDangerous(job, preview,
                                L("Confirm dangerous job", "Xác nhận job nguy hiểm",
                                  "确认危险任务")))
                        {
                            SetJobStatus(job, L("Cancelled", "Đã hủy", "已取消"));
                            Log("ABORTED by user at confirmation: " + job.Name);
                            continue;
                        }
                    }
                    else if (preview.OverwriteCount > 0)
                    {
                        DialogResult answer = MessageBox.Show(this,
                            string.Format(L(
                                "Overwrite {0} existing file(s) at {1}?",
                                "Ghi đè {0} file đã có tại {1}?",
                                "覆盖 {1} 处的 {0} 个现有文件？"),
                                preview.OverwriteCount, job.Destination),
                            job.Name, MessageBoxButtons.YesNo,
                            MessageBoxIcon.Warning);
                        if (answer != DialogResult.Yes)
                        {
                            SetJobStatus(job, L("Cancelled", "Đã hủy", "已取消"));
                            continue;
                        }
                    }

                    CopyJobResult result = await Task.Run(() =>
                    {
                        CopyQueueHelper.SmbConnection connection = null;
                        try
                        {
                            connection = CopyQueueHelper.ConnectSmbIfNeeded(job);
                            string unreachable = CopyQueueHelper.CheckDestination(job);
                            if (unreachable != null)
                                throw new IOException(unreachable);
                            return CopyQueueHelper.Execute(job, preview, _control,
                                OnProgress);
                        }
                        finally { if (connection != null) connection.Dispose(); }
                    });
                    _auditAll.AddRange(result.Audit);
                    foreach (string line in result.Audit) Log(line);
                    SetJobStatus(job, result.Cancelled
                        ? L("Cancelled", "Đã hủy", "已取消")
                        : result.Errors > 0
                            ? L("Error", "Có lỗi", "有错误")
                            : L("Done", "Hoàn thành", "完成"));
                    SetStatus(string.Format(
                        L("{0}: copied {1}, skipped {2}, deleted {3}, errors {4}{5}.",
                          "{0}: đã chép {1}, bỏ qua {2}, đã xóa {3}, lỗi {4}{5}.",
                          "{0}：已复制 {1}，跳过 {2}，已删除 {3}，错误 {4}{5}。"),
                        job.Name, result.Copied, result.Skipped, result.Deleted,
                        result.Errors,
                        result.Cancelled
                            ? L(" (cancelled)", " (đã hủy)", "（已取消）") : string.Empty));
                    if (result.Errors > 0 && !job.Nonstop) break;
                }
            }
            catch (OperationCanceledException)
            {
                SetStatus(L("Queue cancelled.", "Đã hủy hàng chờ.", "队列已取消。"));
            }
            catch (Exception ex) { ShowError(ex.Message); }
            finally
            {
                SetBusy(false);
                _pauseBtn.Text = L("Pause", "Tạm dừng", "暂停");
            }
        }

        void OnProgress(CopyProgressInfo info)
        {
            DateTime now = DateTime.UtcNow;
            if ((now - _lastProgressUi).TotalMilliseconds < 120 &&
                info.TotalDone < info.TotalBytes) return;
            _lastProgressUi = now;
            PanelUi.Ui(this, () =>
            {
                _fileBar.Maximum = 100;
                _fileBar.Value = info.FileTotal > 0
                    ? (int)Math.Min(100, info.FileDone * 100 / info.FileTotal) : 100;
                _totalBar.Maximum = 100;
                _totalBar.Value = info.TotalBytes > 0
                    ? (int)Math.Min(100, info.TotalDone * 100 / info.TotalBytes) : 100;
                _progressLabel.Text = info.JobName + "  " +
                    PanelUi.FormatBytes(info.TotalDone) + " / " +
                    PanelUi.FormatBytes(info.TotalBytes) + "  " +
                    PanelUi.FormatRate(info.BytesPerSecond) +
                    (info.Eta.HasValue
                        ? "  ETA " + info.Eta.Value.ToString(@"hh\:mm\:ss")
                        : string.Empty) + "\n" + info.CurrentFile;
            });
        }

        void TogglePause()
        {
            if (_control == null || !_running) return;
            if (_control.IsPaused)
            {
                _control.Resume();
                _pauseBtn.Text = L("Pause", "Tạm dừng", "暂停");
                CopyJob job = SelectedJob();
                if (job != null) SetJobStatus(job, L("Running", "Đang chạy", "运行中"));
            }
            else
            {
                _control.Pause();
                _pauseBtn.Text = L("Resume", "Tiếp tục", "继续");
                CopyJob job = SelectedJob();
                if (job != null) SetJobStatus(job, L("Paused", "Tạm dừng", "已暂停"));
            }
        }

        void SetBusy(bool busy) { SetBusy(busy, true); }

        void SetBusy(bool busy, bool cancellable)
        {
            _running = busy;
            PanelUi.Ui(this, () =>
            {
                _runBtn.Enabled = !busy;
                _previewBtn.Enabled = !busy;
                _pauseBtn.Enabled = busy && cancellable;
                _cancelJobBtn.Enabled = busy && cancellable;
                _cancelQueueBtn.Enabled = busy && cancellable;
            });
        }

        void ExportAudit()
        {
            if (_auditAll.Count == 0)
            {
                ShowError(L("No audit entries yet - run a job first.",
                    "Chưa có nhật ký - chạy job trước.",
                    "尚无审计条目 - 先运行任务。"));
                return;
            }
            using (SaveFileDialog dialog = new SaveFileDialog {
                       Filter = "Audit log (*.log)|*.log|CSV (*.csv)|*.csv",
                       FileName = "copy-queue-audit.log" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllLines(dialog.FileName, _auditAll.ToArray());
                    SetStatus(L("Audit log exported: ", "Đã xuất nhật ký: ",
                        "审计日志已导出：") + dialog.FileName);
                }
                catch (Exception ex) { ShowError(ex.Message); }
            }
        }

        // ---------- misc ----------

        void Log(string line)
        {
            if (_logBox != null) PanelUi.AppendLog(_logBox, line);
        }

        void SetStatus(string text)
        {
            PanelUi.Ui(this, () => { _statusLabel.Text = text; });
        }

        void ShowError(string text)
        {
            SetStatus(text);
            Log("ERROR " + text);
            MessageBox.Show(this, text,
                L("Copy Queue", "Hàng chờ sao chép", "复制队列"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
            foreach (GroupBox box in FindGroupBoxes(this))
            {
                box.ForeColor = palette.TextPrimary;
                box.BackColor = palette.WindowBg;
            }
            if (_sourceList != null)
            {
                _sourceList.BackColor = palette.InputFill;
                _sourceList.ForeColor = palette.TextPrimary;
            }
            RefreshModeUi();
            RefreshQueueList(SelectedIndex());
        }

        static IEnumerable<GroupBox> FindGroupBoxes(Control root)
        {
            foreach (Control child in root.Controls)
            {
                GroupBox box = child as GroupBox;
                if (box != null) yield return box;
                foreach (GroupBox nested in FindGroupBoxes(child))
                    yield return nested;
            }
        }
    }
}
