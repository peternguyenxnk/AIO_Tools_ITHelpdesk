using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>Supplementary batch C panels: Autoruns-lite (Apps
    /// host), Wi-Fi analyzer (Network host) and fast file search
    /// (Cleanup &amp; Files host). Shared base keeps the three-language
    /// text, wrapping toolbar layout and per-source async loading
    /// consistent; each panel only owns its data and actions.
    /// No scan runs at startup: first load happens on first open.</summary>
    internal abstract class SuppCPanelBase : UserControl, IThemeable {
        readonly List<Action> _relocalize = new List<Action>();
        protected Label StatusLabel;
        protected PanelUi.BufferedListView List;
        bool _loadedOnce;

        protected SuppCPanelBase()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            Padding = new Padding(Draw.SI(12), Draw.SI(8), Draw.SI(12), Draw.SI(10));
            VisibleChanged += (s, e) => {
                if (Visible && !_loadedOnce) { _loadedOnce = true; OnFirstOpen(); }
            };
        }

        protected virtual void OnFirstOpen() { }

        internal static string L3(string en, string vi, string zh)
        {
            LanguageCode lang = OptionsHelper.CurrentOptions != null
                ? OptionsHelper.CurrentOptions.LanguageCode : LanguageCode.EN;
            if (lang == LanguageCode.VN) return vi;
            if (lang == LanguageCode.CN) return zh;
            return en;
        }

        protected T Reg<T>(T control, string en, string vi, string zh) where T : Control
        {
            Action apply = () => { control.Text = L3(en, vi, zh); };
            apply();
            _relocalize.Add(apply);
            return control;
        }

        protected void RegColumn(int index, string en, string vi, string zh)
        {
            Action apply = () => {
                if (List != null && index < List.Columns.Count)
                    List.Columns[index].Text = L3(en, vi, zh);
            };
            apply();
            _relocalize.Add(apply);
        }

        internal virtual void RefreshLanguage()
        {
            foreach (Action apply in _relocalize) apply();
            PanelUi.AuditGeometry(this, GetType().Name);
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }

        protected TableLayoutPanel Root(int rows)
        {
            var root = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = rows,
                Margin = new Padding(0), Padding = new Padding(0)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < rows - 2; i++)
                root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(root);
            return root;
        }

        protected FlowLayoutPanel HeaderBar(string categoryEn, string categoryVi, string categoryZh,
            string titleEn, string titleVi, string titleZh,
            string subEn, string subVi, string subZh, ModuleKind module)
        {
            var bar = new FlowLayoutPanel {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
                WrapContents = false, AutoSize = true, Margin = new Padding(0)
            };
            Label chip = PanelUi.Label(string.Empty, 9f, Typography.Weight.Semibold, false);
            chip.Tag = "module:" + module;
            chip.Margin = new Padding(0);
            Label title = PanelUi.Label(string.Empty, Typography.TitlePt,
                Typography.Weight.Display, false);
            title.Margin = new Padding(0);
            Label sub = PanelUi.Label(string.Empty, Typography.DescPt,
                Typography.Weight.Regular, true);
            sub.Margin = new Padding(0, 0, 0, Draw.SI(6));
            Reg(chip, categoryEn, categoryVi, categoryZh);
            Reg(title, titleEn, titleVi, titleZh);
            Reg(sub, subEn, subVi, subZh);
            bar.Controls.Add(chip);
            bar.Controls.Add(title);
            bar.Controls.Add(sub);
            Resize += (s, e) => {
                int w = Math.Max(Draw.SI(160), ClientSize.Width - Padding.Horizontal);
                foreach (Label label in new[] { chip, title, sub })
                    if (label.MaximumSize.Width != w)
                        label.MaximumSize = new System.Drawing.Size(w, 0);
            };
            return bar;
        }

        protected Label MakeStatus()
        {
            StatusLabel = PanelUi.Label(string.Empty, 9.5f,
                Typography.Weight.Regular, true);
            StatusLabel.AutoSize = true;
            StatusLabel.Margin = new Padding(0, Draw.SI(6), 0, 0);
            Resize += (s, e) => {
                int w = Math.Max(Draw.SI(160), ClientSize.Width - Padding.Horizontal);
                if (StatusLabel.MaximumSize.Width != w)
                    StatusLabel.MaximumSize = new System.Drawing.Size(w, 0);
            };
            return StatusLabel;
        }

        protected void SetStatus(string text)
        {
            if (StatusLabel == null) return;
            if (InvokeRequired) { BeginInvoke(new Action(() => SetStatus(text))); return; }
            StatusLabel.Text = text;
        }

        protected FluentButton Btn(FlowLayoutPanel bar, string en, string vi, string zh,
            int width, ButtonKind kind, Action onClick)
        {
            FluentButton button = PanelUi.Button(L3(en, vi, zh), width, kind, onClick);
            Reg(button, en, vi, zh);
            bar.Controls.Add(button);
            return button;
        }

        protected Label Caption(FlowLayoutPanel bar, string en, string vi, string zh)
        {
            Label label = PanelUi.Label(L3(en, vi, zh), 9.5f,
                Typography.Weight.Regular, true);
            Reg(label, en, vi, zh);
            bar.Controls.Add(label);
            return label;
        }

        protected TextBox Box(FlowLayoutPanel bar, int width)
        {
            var box = new TextBox {
                Width = Draw.SI(width), Height = Draw.SI(30),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4))
            };
            bar.Controls.Add(box);
            return box;
        }

        /// <summary>Run one source with its own timeout so a slow
        /// query never blocks the other cards/sources.</summary>
        protected static async Task<T> WithTimeout<T>(Func<T> work, int timeoutMs)
        {
            Task<T> task = Task.Run(work);
            Task done = await Task.WhenAny(task, Task.Delay(timeoutMs));
            if (done != task) throw new TimeoutException();
            return await task;
        }
    }

    // ---------------- Autoruns-lite ----------------

    internal sealed class AutorunsPanel : SuppCPanelBase {
        readonly List<SuppCHelpers.AutorunEntry> _entries =
            new List<SuppCHelpers.AutorunEntry>();
        ComboBox _filter;
        bool _busy;

        internal AutorunsPanel()
        {
            TableLayoutPanel root = Root(4);
            root.Controls.Add(HeaderBar(
                "APPS & STARTUP", "ỨNG DỤNG & KHỞI ĐỘNG", "应用与启动",
                "Autoruns-lite", "Tự khởi động (Autoruns-lite)", "自启动项 (Autoruns-lite)",
                "Every place Windows can start something by itself. System, security and driver entries are read-only; the rest can be disabled reversibly after confirmation, with a backup log.",
                "Mọi nơi Windows có thể tự chạy chương trình. Mục hệ thống, bảo mật và driver chỉ đọc; mục còn lại tắt/bật hoàn tác được sau khi xác nhận, có nhật ký sao lưu.",
                "Windows 可自动启动程序的所有位置。系统、安全和驱动条目为只读；其余条目经确认后可逆地禁用，并写入备份日志。",
                ModuleKind.Maintenance), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            Btn(bar, "Refresh", "Làm mới", "刷新", 110, ButtonKind.Primary, RefreshAll);
            Caption(bar, "Show:", "Hiển thị:", "显示：");
            _filter = PanelUi.Combo(new[] { "All" }, 0, 210);
            _filter.SelectedIndexChanged += (s, e) => Render();
            bar.Controls.Add(_filter);
            Btn(bar, "Disable / Enable selected", "Tắt / Bật mục đã chọn",
                "禁用 / 启用所选", 190, ButtonKind.Standard, ToggleSelected);
            Btn(bar, "Open backup log", "Mở nhật ký sao lưu", "打开备份日志",
                150, ButtonKind.Subtle, OpenBackup);
            root.Controls.Add(bar, 0, 1);

            List = PanelUi.ListView(
                new[] { "Name", "State", "Category", "Command / Path", "Location" },
                new[] { 240, 90, 130, 380, 260 });
            RegColumn(0, "Name", "Tên", "名称");
            RegColumn(1, "State", "Trạng thái", "状态");
            RegColumn(2, "Category", "Nhóm", "类别");
            RegColumn(3, "Command / Path", "Lệnh / Đường dẫn", "命令 / 路径");
            RegColumn(4, "Location", "Vị trí", "位置");
            List.DoubleClick += (s, e) => ToggleSelected();
            root.Controls.Add(List, 0, 2);
            root.Controls.Add(MakeStatus(), 0, 3);
            FillFilter();
            ApplyTheme(ThemeManager.Current);
        }

        static string CategoryText(SuppCHelpers.AutorunCategory category)
        {
            switch (category) {
                case SuppCHelpers.AutorunCategory.RunKeys:
                    return L3("Run keys", "Khóa Run", "Run 注册表项");
                case SuppCHelpers.AutorunCategory.StartupFolders:
                    return L3("Startup folder", "Thư mục Startup", "启动文件夹");
                case SuppCHelpers.AutorunCategory.Services:
                    return L3("Auto services", "Dịch vụ tự động", "自动服务");
                case SuppCHelpers.AutorunCategory.ScheduledTasks:
                    return L3("Scheduled tasks", "Tác vụ hẹn giờ", "计划任务");
                case SuppCHelpers.AutorunCategory.Drivers:
                    return L3("Drivers (read-only)", "Driver (chỉ đọc)", "驱动（只读）");
                default:
                    return L3("Browser helpers (read-only)", "Tiện ích trình duyệt (chỉ đọc)",
                        "浏览器扩展（只读）");
            }
        }

        void FillFilter()
        {
            int selected = _filter.SelectedIndex;
            _filter.Items.Clear();
            _filter.Items.Add(L3("All categories", "Tất cả nhóm", "全部类别"));
            foreach (SuppCHelpers.AutorunCategory category in
                Enum.GetValues(typeof(SuppCHelpers.AutorunCategory)))
                _filter.Items.Add(CategoryText(category));
            _filter.SelectedIndex = selected >= 0 && selected < _filter.Items.Count
                ? selected : 0;
        }

        internal override void RefreshLanguage()
        {
            base.RefreshLanguage();
            FillFilter();
            Render();
        }

        protected override void OnFirstOpen() { RefreshAll(); }

        async void RefreshAll()
        {
            if (_busy) return;
            _busy = true;
            _entries.Clear();
            Render();
            var notes = new List<string>();
            foreach (SuppCHelpers.AutorunCategory category in
                Enum.GetValues(typeof(SuppCHelpers.AutorunCategory))) {
                SetStatus(L3("Reading ", "Đang đọc ", "正在读取 ") +
                    CategoryText(category) + "…");
                try {
                    SuppCHelpers.AutorunCategory captured = category;
                    List<SuppCHelpers.AutorunEntry> found = await WithTimeout(
                        () => SuppCHelpers.Collect(captured), 12000);
                    _entries.AddRange(found);
                    notes.Add(CategoryText(category) + ": " + found.Count);
                } catch (TimeoutException) {
                    notes.Add(CategoryText(category) + ": " +
                        L3("timed out", "quá thời gian chờ", "超时"));
                } catch (Exception ex) {
                    notes.Add(CategoryText(category) + ": " + ex.Message);
                }
                Render();
            }
            _busy = false;
            SetStatus(string.Join("  ·  ", notes.ToArray()));
        }

        void Render()
        {
            if (List == null) return;
            int filter = _filter == null ? 0 : _filter.SelectedIndex;
            List.BeginUpdate();
            List.Items.Clear();
            foreach (SuppCHelpers.AutorunEntry entry in _entries) {
                if (filter > 0 && (int)entry.Category != filter - 1) continue;
                string state = !entry.CanToggle
                    ? L3("Read-only", "Chỉ đọc", "只读")
                    : entry.Enabled ? L3("Enabled", "Đang bật", "已启用")
                                    : L3("Disabled", "Đã tắt", "已禁用");
                var item = new ListViewItem(entry.Name);
                item.SubItems.Add(state);
                item.SubItems.Add(CategoryText(entry.Category));
                item.SubItems.Add(entry.Command);
                item.SubItems.Add(entry.Location);
                item.Tag = entry;
                List.Items.Add(item);
            }
            List.EndUpdate();
        }

        async void ToggleSelected()
        {
            if (_busy || List.SelectedItems.Count == 0) {
                SetStatus(L3("Select one entry first.", "Hãy chọn một mục trước.",
                    "请先选择一个条目。"));
                return;
            }
            var entry = List.SelectedItems[0].Tag as SuppCHelpers.AutorunEntry;
            if (entry == null) return;
            if (!entry.CanToggle) {
                FluentMessageBox.Show(L3(
                    "This entry is protected (system, security, driver or browser-managed) and stays read-only here. Nothing was changed.",
                    "Mục này được bảo vệ (hệ thống, bảo mật, driver hoặc do trình duyệt quản lý) nên chỉ đọc ở đây. Chưa thay đổi gì.",
                    "此条目受保护（系统、安全、驱动或由浏览器管理），在此为只读。未做任何更改。"));
                return;
            }
            bool enable = !entry.Enabled;
            string question = (enable
                ? L3("Enable this entry again?\n\n", "Bật lại mục này?\n\n", "重新启用此条目？\n\n")
                : L3("Disable this entry? It is not deleted and can be enabled again here. A backup line is written first.\n\n",
                     "Tắt mục này? Mục không bị xóa và bật lại được tại đây. Một dòng sao lưu sẽ được ghi trước.\n\n",
                     "禁用此条目？它不会被删除，可在此重新启用。会先写入备份日志。\n\n")) +
                entry.Name + "\n" + entry.Command + "\n" + entry.Location;
            if (FluentMessageBox.Show(null, question, "Autoruns-lite",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            _busy = true;
            string error = await Task.Run(() => SuppCHelpers.Toggle(entry, enable));
            _busy = false;
            Render();
            SetStatus(error == null
                ? L3("Done. Backup: ", "Xong. Sao lưu: ", "完成。备份：") +
                  SuppCHelpers.BackupPath
                : L3("Could not change it: ", "Không đổi được: ", "无法更改：") + error +
                  (error == "admin required"
                    ? L3(" (run the app as administrator)", " (hãy chạy app bằng quyền quản trị)",
                         "（请以管理员身份运行）") : string.Empty));
        }

        void OpenBackup()
        {
            try {
                if (File.Exists(SuppCHelpers.BackupPath))
                    Process.Start("notepad.exe", "\"" + SuppCHelpers.BackupPath + "\"");
                else SetStatus(L3("No backup log yet - it is created on the first change.",
                    "Chưa có nhật ký sao lưu - sẽ tạo khi thay đổi lần đầu.",
                    "尚无备份日志 - 首次更改时创建。"));
            } catch (Exception ex) { SetStatus(ex.Message); }
        }
    }

    // ---------------- Wi-Fi analyzer ----------------

    internal sealed class WifiAnalyzerPanel : SuppCPanelBase {
        readonly List<NetworkMonitor.WirelessNetworkInfo> _networks =
            new List<NetworkMonitor.WirelessNetworkInfo>();
        Label _advice;
        bool _busy;

        internal WifiAnalyzerPanel()
        {
            TableLayoutPanel root = Root(5);
            root.Controls.Add(HeaderBar(
                "NETWORK", "MẠNG", "网络",
                "Wi-Fi analyzer", "Phân tích Wi-Fi xung quanh", "Wi-Fi 分析",
                "Surrounding networks with channel, signal and security, plus a channel congestion suggestion. Read-only; nothing is stored.",
                "Các mạng xung quanh với kênh, cường độ và bảo mật, kèm gợi ý kênh ít trùng. Chỉ đọc; không lưu lịch sử.",
                "周边网络的信道、信号与安全性，以及信道拥堵建议。只读；不保存记录。",
                ModuleKind.Monitoring), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            Btn(bar, "Scan again", "Quét lại", "重新扫描", 120,
                ButtonKind.Primary, Scan);
            root.Controls.Add(bar, 0, 1);

            _advice = PanelUi.Label(string.Empty, 10f, Typography.Weight.Semibold, false);
            _advice.AutoSize = true;
            _advice.Margin = new Padding(0, Draw.SI(2), 0, Draw.SI(6));
            Resize += (s, e) => {
                int w = Math.Max(Draw.SI(160), ClientSize.Width - Padding.Horizontal);
                if (_advice.MaximumSize.Width != w)
                    _advice.MaximumSize = new System.Drawing.Size(w, 0);
            };
            root.Controls.Add(_advice, 0, 2);

            List = PanelUi.ListView(
                new[] { "SSID", "Signal", "Channel", "Band / Radio", "Security", "Access points" },
                new[] { 260, 90, 90, 150, 190, 130 });
            RegColumn(0, "SSID", "SSID (tên mạng)", "SSID");
            RegColumn(1, "Signal", "Cường độ", "信号");
            RegColumn(2, "Channel", "Kênh", "信道");
            RegColumn(3, "Band / Radio", "Băng tần / Chuẩn", "频段 / 标准");
            RegColumn(4, "Security", "Bảo mật", "安全性");
            RegColumn(5, "Access points", "Số điểm phát", "接入点数");
            root.Controls.Add(List, 0, 3);
            root.Controls.Add(MakeStatus(), 0, 4);
            ApplyTheme(ThemeManager.Current);
        }

        protected override void OnFirstOpen() { Scan(); }

        internal override void RefreshLanguage()
        {
            base.RefreshLanguage();
            Render();
        }

        async void Scan()
        {
            if (_busy) return;
            _busy = true;
            SetStatus(L3("Scanning surrounding Wi-Fi…", "Đang quét Wi-Fi xung quanh…",
                "正在扫描周边 Wi-Fi…"));
            string message = null;
            List<NetworkMonitor.WirelessNetworkInfo> found = null;
            try {
                found = await WithTimeout(() => {
                    string msg;
                    var nets = NetworkMonitor.GetWirelessNetworks(out msg);
                    message = msg;
                    return nets;
                }, 15000);
            } catch (TimeoutException) {
                message = L3("Wi-Fi scan timed out.", "Quét Wi-Fi quá thời gian chờ.",
                    "Wi-Fi 扫描超时。");
            } catch (Exception ex) { message = ex.Message; }
            _busy = false;
            _networks.Clear();
            if (found != null) _networks.AddRange(found);
            Render();
            SetStatus(_networks.Count == 0
                ? L3("No Wi-Fi networks found. ", "Không thấy mạng Wi-Fi nào. ",
                     "未找到 Wi-Fi 网络。") + (message ?? string.Empty) +
                  L3(" (A virtual machine without a Wi-Fi adapter shows this honestly.)",
                     " (Máy ảo không có card Wi-Fi sẽ hiện như vậy, đúng thực tế.)",
                     "（没有 Wi-Fi 网卡的虚拟机如实显示此结果。）")
                : _networks.Count + L3(" network(s) seen. BSSID details stay in Network > Monitor.",
                    " mạng. Chi tiết BSSID ở Mạng > Giám sát.",
                    " 个网络。BSSID 详情见“网络 > 监控”。"));
        }

        static int ChannelOf(NetworkMonitor.WirelessNetworkInfo net)
        {
            int channel;
            return int.TryParse((net.Channel ?? string.Empty).Trim(), out channel)
                ? channel : -1;
        }

        void Render()
        {
            if (List == null) return;
            List.BeginUpdate();
            List.Items.Clear();
            foreach (NetworkMonitor.WirelessNetworkInfo net in _networks) {
                int channel = ChannelOf(net);
                string band = channel >= 1 && channel <= 14 ? "2.4 GHz"
                    : channel > 14 ? "5 GHz" : "-";
                string security = net.Security ?? "-";
                if (SuppCHelpers.IsWeakSecurity(security))
                    security += "  ⚠ " + L3("weak", "yếu", "弱");
                var item = new ListViewItem(net.Ssid ?? "-");
                item.SubItems.Add(net.SignalPercent + "%");
                item.SubItems.Add(channel > 0 ? channel.ToString(CultureInfo.InvariantCulture) : "-");
                item.SubItems.Add(band + " · " + (net.RadioType ?? "-"));
                item.SubItems.Add(security);
                item.SubItems.Add(net.BssidCount.ToString(CultureInfo.InvariantCulture));
                List.Items.Add(item);
            }
            List.EndUpdate();
            _advice.Text = AdviceText();
        }

        string AdviceText()
        {
            var band24 = new List<KeyValuePair<int, int>>();
            var band5 = new List<KeyValuePair<int, int>>();
            foreach (NetworkMonitor.WirelessNetworkInfo net in _networks) {
                int channel = ChannelOf(net);
                if (channel >= 1 && channel <= 14)
                    band24.Add(new KeyValuePair<int, int>(channel, net.SignalPercent));
                else if (channel > 14)
                    band5.Add(new KeyValuePair<int, int>(channel, net.SignalPercent));
            }
            if (band24.Count == 0 && band5.Count == 0)
                return L3("Channel advice appears after a scan with channel data.",
                    "Gợi ý kênh sẽ hiện sau khi quét có dữ liệu kênh.",
                    "扫描到信道数据后显示信道建议。");
            var parts = new List<string>();
            if (band24.Count > 0) {
                var best = SuppCHelpers.ScoreChannels(band24, true)[0];
                parts.Add(L3("Least congested 2.4 GHz channel: ", "Kênh 2.4 GHz ít trùng nhất: ",
                    "2.4 GHz 最不拥堵信道：") + best.Channel +
                    L3(" (of 1/6/11, overlap counted).", " (trong 1/6/11, đã tính kênh lân cận).",
                        "（在 1/6/11 中，已计入相邻信道干扰）。"));
            }
            if (band5.Count > 0) {
                var best = SuppCHelpers.ScoreChannels(band5, false)[0];
                parts.Add(L3("Least congested 5 GHz channel: ", "Kênh 5 GHz ít trùng nhất: ",
                    "5 GHz 最不拥堵信道：") + best.Channel + ".");
            }
            int weak = _networks.Count(n => SuppCHelpers.IsWeakSecurity(n.Security));
            if (weak > 0)
                parts.Add(weak + L3(" network(s) use weak security - avoid joining them with work accounts.",
                    " mạng dùng bảo mật yếu - tránh đăng nhập tài khoản công việc vào đó.",
                    " 个网络安全性弱 - 避免用工作账号连接。"));
            parts.Add(L3("Set the channel on your own router/access point; this page never changes it.",
                "Hãy đặt kênh trên router/điểm phát của bạn; trang này không tự thay đổi.",
                "请在自己的路由器/接入点上设置信道；本页不会更改它。"));
            return string.Join("  ", parts.ToArray());
        }
    }

    // ---------------- Fast file search ----------------

    internal sealed class FastFileSearchPanel : SuppCPanelBase {
        TextBox _rootBox, _queryBox, _extBox;
        ComboBox _sizeBox, _dateBox;
        FluentButton _searchBtn, _cancelBtn;
        CancellationTokenSource _cts;
        readonly List<SuppCHelpers.FileHit> _hits = new List<SuppCHelpers.FileHit>();
        bool _busy;

        internal FastFileSearchPanel()
        {
            TableLayoutPanel root = Root(4);
            root.Controls.Add(HeaderBar(
                "CLEANUP & FILES", "DỌN DẸP & TỆP", "清理与文件",
                "Fast file search", "Tìm file nhanh", "快速文件搜索",
                "Search by name (accents optional) in a folder you choose, with type, size and date filters. Honest limited scan: no index service is installed, results are capped, and skipped folders are counted.",
                "Tìm theo tên (không cần dấu) trong thư mục bạn chọn, lọc theo loại, dung lượng và ngày. Quét giới hạn trung thực: không cài dịch vụ lập chỉ mục, kết quả có trần, thư mục bỏ qua được đếm rõ.",
                "在所选文件夹中按名称搜索（可不带声调），可按类型、大小和日期过滤。诚实的有限扫描：不安装索引服务，结果有上限，跳过的文件夹会计数。",
                ModuleKind.Maintenance), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            Caption(bar, "Folder:", "Thư mục:", "文件夹：");
            _rootBox = Box(bar, 300);
            _rootBox.Text = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            Btn(bar, "Browse…", "Chọn…", "浏览…", 90, ButtonKind.Standard, Browse);
            Caption(bar, "Name contains:", "Tên chứa:", "名称包含：");
            _queryBox = Box(bar, 200);
            _queryBox.KeyDown += (s, e) => {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; StartSearch(); }
            };
            Caption(bar, "Extension:", "Phần mở rộng:", "扩展名：");
            _extBox = Box(bar, 80);
            Caption(bar, "Size:", "Dung lượng:", "大小：");
            _sizeBox = PanelUi.Combo(new[] { "Any" }, 0, 150);
            bar.Controls.Add(_sizeBox);
            Caption(bar, "Modified:", "Sửa đổi:", "修改时间：");
            _dateBox = PanelUi.Combo(new[] { "Any time" }, 0, 150);
            bar.Controls.Add(_dateBox);
            _searchBtn = Btn(bar, "Search", "Tìm", "搜索", 100,
                ButtonKind.Primary, StartSearch);
            _cancelBtn = Btn(bar, "Cancel", "Hủy", "取消", 90,
                ButtonKind.Standard, CancelSearch);
            _cancelBtn.Enabled = false;
            Btn(bar, "Open location", "Mở vị trí", "打开位置", 130,
                ButtonKind.Standard, OpenLocation);
            Btn(bar, "Copy path", "Sao chép đường dẫn", "复制路径", 140,
                ButtonKind.Subtle, CopyPath);
            root.Controls.Add(bar, 0, 1);

            List = PanelUi.ListView(
                new[] { "Name", "Size", "Modified", "Full path" },
                new[] { 280, 110, 150, 520 });
            RegColumn(0, "Name", "Tên", "名称");
            RegColumn(1, "Size", "Dung lượng", "大小");
            RegColumn(2, "Modified", "Ngày sửa", "修改日期");
            RegColumn(3, "Full path", "Đường dẫn đầy đủ", "完整路径");
            List.DoubleClick += (s, e) => OpenLocation();
            root.Controls.Add(List, 0, 2);
            root.Controls.Add(MakeStatus(), 0, 3);
            FillCombos();
            SetStatus(L3("Pick a folder and press Search. Searching a whole drive can take a while; Cancel always works.",
                "Chọn thư mục rồi bấm Tìm. Tìm cả ổ có thể lâu; nút Hủy luôn dùng được.",
                "选择文件夹后点击搜索。搜索整个驱动器可能较慢；取消始终可用。"));
            ApplyTheme(ThemeManager.Current);
        }

        void FillCombos()
        {
            int size = _sizeBox.SelectedIndex, date = _dateBox.SelectedIndex;
            _sizeBox.Items.Clear();
            _sizeBox.Items.AddRange(new object[] {
                L3("Any size", "Mọi dung lượng", "任意大小"),
                L3("Under 1 MB", "Dưới 1 MB", "小于 1 MB"),
                L3("1–100 MB", "1–100 MB", "1–100 MB"),
                L3("Over 100 MB", "Trên 100 MB", "大于 100 MB") });
            _dateBox.Items.Clear();
            _dateBox.Items.AddRange(new object[] {
                L3("Any time", "Mọi thời gian", "任意时间"),
                L3("Last 7 days", "7 ngày qua", "最近 7 天"),
                L3("Last 30 days", "30 ngày qua", "最近 30 天"),
                L3("Last year", "Năm qua", "最近一年") });
            _sizeBox.SelectedIndex = size >= 0 ? size : 0;
            _dateBox.SelectedIndex = date >= 0 ? date : 0;
        }

        internal override void RefreshLanguage()
        {
            base.RefreshLanguage();
            FillCombos();
        }

        void Browse()
        {
            using (var dialog = new FolderBrowserDialog {
                Description = L3("Choose the folder to search",
                    "Chọn thư mục cần tìm", "选择要搜索的文件夹"),
                SelectedPath = Directory.Exists(_rootBox.Text) ? _rootBox.Text : string.Empty
            }) {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    _rootBox.Text = dialog.SelectedPath;
            }
        }

        async void StartSearch()
        {
            if (_busy) return;
            string rootPath = (_rootBox.Text ?? string.Empty).Trim();
            if (!Directory.Exists(rootPath)) {
                SetStatus(L3("That folder does not exist.", "Thư mục đó không tồn tại.",
                    "该文件夹不存在。"));
                return;
            }
            string ext = (_extBox.Text ?? string.Empty).Trim();
            if (ext.Length > 0 && !ext.StartsWith(".")) ext = "." + ext;
            var options = new SuppCHelpers.SearchOptions {
                Root = rootPath,
                Query = (_queryBox.Text ?? string.Empty).Trim(),
                Extension = ext,
                Limit = 500
            };
            const long mb = 1024L * 1024L;
            if (_sizeBox.SelectedIndex == 1) options.MaxSize = mb;
            else if (_sizeBox.SelectedIndex == 2) { options.MinSize = mb; options.MaxSize = 100 * mb; }
            else if (_sizeBox.SelectedIndex == 3) options.MinSize = 100 * mb;
            if (_dateBox.SelectedIndex == 1) options.ModifiedAfter = DateTime.Now.AddDays(-7);
            else if (_dateBox.SelectedIndex == 2) options.ModifiedAfter = DateTime.Now.AddDays(-30);
            else if (_dateBox.SelectedIndex == 3) options.ModifiedAfter = DateTime.Now.AddYears(-1);

            _busy = true;
            _searchBtn.Enabled = false;
            _cancelBtn.Enabled = true;
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            SetStatus(L3("Searching…", "Đang tìm…", "正在搜索…"));
            SuppCHelpers.SearchResult result = await Task.Run(() =>
                SuppCHelpers.Search(options, token, scanned =>
                    SetStatus(L3("Searching… ", "Đang tìm… ", "正在搜索… ") +
                        scanned.ToString("N0", CultureInfo.CurrentCulture) +
                        L3(" files checked", " file đã kiểm tra", " 个文件已检查"))));
            _busy = false;
            _searchBtn.Enabled = true;
            _cancelBtn.Enabled = false;
            _hits.Clear();
            _hits.AddRange(result.Hits.OrderByDescending(h => h.Modified));
            Render();
            SetStatus(
                result.Hits.Count + L3(" result(s)", " kết quả", " 个结果") +
                " · " + result.Scanned.ToString("N0", CultureInfo.CurrentCulture) +
                L3(" files checked", " file đã kiểm tra", " 个文件已检查") +
                (result.SkippedFolders > 0
                    ? " · " + result.SkippedFolders +
                      L3(" folder(s) skipped (no permission)", " thư mục bỏ qua (không có quyền)",
                         " 个文件夹已跳过（无权限）") : string.Empty) +
                (result.LimitReached
                    ? L3(" · stopped at the 500-result limit; narrow the filters",
                         " · đã dừng ở trần 500 kết quả; hãy lọc hẹp hơn",
                         " · 已达到 500 条上限；请缩小过滤条件") : string.Empty) +
                (result.Cancelled
                    ? L3(" · cancelled", " · đã hủy", " · 已取消") : string.Empty));
        }

        void CancelSearch()
        {
            if (_cts != null) _cts.Cancel();
        }

        void Render()
        {
            List.BeginUpdate();
            List.Items.Clear();
            foreach (SuppCHelpers.FileHit hit in _hits) {
                var item = new ListViewItem(Path.GetFileName(hit.Path));
                item.SubItems.Add(PanelUi.FormatBytes(hit.Size));
                item.SubItems.Add(hit.Modified.ToString("yyyy-MM-dd HH:mm",
                    CultureInfo.InvariantCulture));
                item.SubItems.Add(hit.Path);
                item.Tag = hit;
                List.Items.Add(item);
            }
            List.EndUpdate();
        }

        SuppCHelpers.FileHit Selected()
        {
            return List.SelectedItems.Count == 0
                ? null : List.SelectedItems[0].Tag as SuppCHelpers.FileHit;
        }

        void OpenLocation()
        {
            SuppCHelpers.FileHit hit = Selected();
            if (hit == null) {
                SetStatus(L3("Select a result first.", "Hãy chọn một kết quả trước.",
                    "请先选择一个结果。"));
                return;
            }
            try {
                Process.Start("explorer.exe", "/select,\"" + hit.Path + "\"");
            } catch (Exception ex) { SetStatus(ex.Message); }
        }

        void CopyPath()
        {
            SuppCHelpers.FileHit hit = Selected();
            if (hit == null) return;
            try {
                Clipboard.SetText(hit.Path);
                SetStatus(L3("Path copied: ", "Đã sao chép đường dẫn: ", "已复制路径：") +
                    hit.Path);
            } catch (Exception ex) { SetStatus(ex.Message); }
        }
    }
}
