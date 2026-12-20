using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Disk Health workspace (Hardware host subtab): per-drive cards,
    /// attribute detail table, partitions, export HTML/JSON/CSV and
    /// an About tab (first, per the standing rule; Disk Health stays
    /// the default tab). Read-only V1; data comes from DiskHealthHelper.
    /// Layout uses PanelUi factories + wrap toolbars so text cannot
    /// overlap/clip at 100-200% DPI or narrow windows.
    /// </summary>
    internal sealed class DiskHealthPanel : UserControl, IThemeable {
        static string L(string en, string vn, string zh) { return DiskHealthHelper.L(en, vn, zh); }

        readonly FlowLayoutPanel _cards;
        readonly PanelUi.BufferedListView _attrs;
        readonly PanelUi.BufferedListView _parts;
        readonly Label _status;
        readonly Label _detailTitle;
        readonly Label _detailSummary;
        readonly ComboBox _filter;
        readonly FluentButton _refreshBtn;
        MoonTabs _tabs;
        TabPage _healthPage, _performancePage, _partitionsPage;
        List<DiskHealthInfo> _disks = new List<DiskHealthInfo>();
        DiskHealthInfo _selected;
        bool _busy;
        bool _loadedOnce;

        public DiskHealthPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));

            _healthPage = new TabPage(L("Disk Health", "Sức khỏe ổ cứng", "磁盘健康"));
            var aboutPage = new TabPage(L("About", "Giới thiệu", "关于"));
            aboutPage.Controls.Add(BuildAbout());

            TableLayoutPanel root = PanelUi.Rows(74, 46, 0);
            root.Controls.Add(PanelUi.Header(
                L("HARDWARE", "PHẦN CỨNG", "硬件"),
                L("Disk Health", "Sức khỏe ổ cứng", "磁盘健康"),
                L("Read-only wear and health for internal and external drives: NVMe health log, ATA SMART, temperature, power-on hours and host writes. N/A means the drive or USB bridge does not expose it.",
                  "Đọc độ hao mòn và sức khỏe ổ trong/ngoài, chỉ đọc: NVMe health log, ATA SMART, nhiệt độ, giờ bật nguồn, dữ liệu đã ghi. N/A nghĩa là ổ hoặc hộp USB không công khai.",
                  "只读查看内置与外置驱动器的磨损与健康：NVMe 健康日志、ATA SMART、温度、通电小时与主机写入。N/A 表示驱动器或 USB 桥接未公开。"),
                ModuleKind.Monitoring), 0, 0);

            FlowLayoutPanel toolbar = PanelUi.Toolbar();
            _refreshBtn = PanelUi.Button(L("Refresh", "Làm mới", "刷新"), 110, ButtonKind.Primary, RefreshDisks);
            toolbar.Controls.Add(_refreshBtn);
            toolbar.Controls.Add(PanelUi.Button(L("Export HTML", "Xuất HTML", "导出 HTML"), 120, ButtonKind.Standard,
                () => Export("html")));
            toolbar.Controls.Add(PanelUi.Button(L("Export JSON", "Xuất JSON", "导出 JSON"), 120, ButtonKind.Standard,
                () => Export("json")));
            toolbar.Controls.Add(PanelUi.Button(L("Export CSV", "Xuất CSV", "导出 CSV"), 120, ButtonKind.Standard,
                () => Export("csv")));
            _filter = PanelUi.Combo(new[] {
                L("All drives", "Tất cả ổ", "全部驱动器"),
                L("Internal", "Ổ trong", "内置"),
                L("External (USB)", "Ổ ngoài (USB)", "外置 (USB)"),
                L("Needs attention", "Cần chú ý", "需关注"),
                L("Insufficient data", "Không đủ dữ liệu", "数据不足")
            }, 0, 190);
            _filter.SelectedIndexChanged += (s, e) => RenderCards();
            toolbar.Controls.Add(_filter);
            root.Controls.Add(toolbar, 0, 1);

            var split = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2,
                Margin = new Padding(0), Padding = new Padding(0)
            };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 38f));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 62f));
            _cards = new FlowLayoutPanel {
                Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = new Padding(Draw.SI(2))
            };
            split.Controls.Add(_cards, 0, 0);

            TableLayoutPanel detail = PanelUi.Rows(30, 30, 0, 28);
            _detailTitle = PanelUi.Label("", 13f, Typography.Weight.Semibold, false);
            _detailSummary = PanelUi.Label("", 9f, Typography.Weight.Regular, true);
            _detailSummary.AutoEllipsis = true;
            detail.Controls.Add(_detailTitle, 0, 0);
            detail.Controls.Add(_detailSummary, 0, 1);

            var detailSplit = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
                Margin = new Padding(0), Padding = new Padding(0)
            };
            detailSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68f));
            detailSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
            detailSplit.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            _attrs = PanelUi.ListView(new[] {
                "ID", L("Attribute", "Thuộc tính", "属性"), L("Value", "Giá trị", "值"),
                "Raw", "Cur/Worst/Thr", L("Status", "Trạng thái", "状态"),
                L("Explanation", "Giải thích", "说明")
            }, new[] { 52, 210, 130, 110, 110, 110, 300 });
            _parts = PanelUi.ListView(new[] {
                L("Partition", "Phân vùng", "分区"), L("Label", "Nhãn", "标签"),
                "FS", L("Size", "Dung lượng", "大小"), L("Free", "Trống", "可用")
            }, new[] { 80, 130, 70, 110, 110 });
            detailSplit.Controls.Add(_attrs, 0, 0);
            detailSplit.Controls.Add(_parts, 1, 0);
            detail.Controls.Add(detailSplit, 0, 2);

            _status = PanelUi.Label("", 9f, Typography.Weight.Regular, true);
            _status.AutoEllipsis = true;
            detail.Controls.Add(_status, 0, 3);
            split.Controls.Add(detail, 0, 1);
            root.Controls.Add(split, 0, 2);
            _healthPage.Controls.Add(root);

            _performancePage = new TabPage(L("Performance", "Hiệu năng", "性能"));
            _performancePage.Controls.Add(new DiskBenchmarkPanel());
            _partitionsPage = new TabPage(L("Partitions", "Phân vùng", "分区"));
            _partitionsPage.Controls.Add(new PartitionViewerPanel());
            // About first (standing rule), Disk Health landing tab.
            _tabs = PanelUi.Tabs(aboutPage, _healthPage, _performancePage, _partitionsPage);
            _tabs.SelectedTab = _healthPage;
            Controls.Add(_tabs);
            ApplyTheme(ThemeManager.Current);
            VisibleChanged += (s, e) => {
                if (Visible && !_loadedOnce) { _loadedOnce = true; RefreshDisks(); }
            };
        }

        // Ctrl+K deep links: functional index, About excluded -
        // 0 health, 1 performance, 2 partitions. Page-based so the
        // About tab sitting first never shifts the callers
        // (MainForm.ModernTabs passes 1 / 2 unchanged).
        internal void SelectSubTab(int index)
        {
            if (_tabs == null) return;
            TabPage page = index == 0 ? _healthPage
                : index == 1 ? _performancePage
                : index == 2 ? _partitionsPage
                : null;
            if (page != null && _tabs.TabPages.Contains(page))
                _tabs.SelectedTab = page;
        }

        void RefreshDisks()
        {
            if (_busy) return;
            _busy = true;
            _refreshBtn.Enabled = false;
            _status.Text = L("Reading drive health (read-only)…",
                "Đang đọc sức khỏe ổ (chỉ đọc)…", "正在读取驱动器健康（只读）…");
            Task.Run(() => DiskHealthHelper.Collect()).ContinueWith(t => {
                PanelUi.Ui(this, () => {
                    _busy = false;
                    _refreshBtn.Enabled = true;
                    if (t.IsFaulted) {
                        _status.Text = L("Could not read drive health: ",
                            "Không đọc được sức khỏe ổ: ", "无法读取驱动器健康：") +
                            (t.Exception != null ? t.Exception.GetBaseException().Message : "");
                        return;
                    }
                    _disks = t.Result ?? new List<DiskHealthInfo>();
                    RenderCards();
                    _status.Text = L("Drives found: ", "Số ổ tìm thấy: ", "找到驱动器：") + _disks.Count +
                        " · " + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                });
            });
        }

        bool PassesFilter(DiskHealthInfo d)
        {
            switch (_filter.SelectedIndex) {
                case 1: return !d.External;
                case 2: return d.External;
                case 3: return d.Status == DiskHealthStatus.Watch ||
                               d.Status == DiskHealthStatus.Warning ||
                               d.Status == DiskHealthStatus.Critical;
                case 4: return d.Status == DiskHealthStatus.InsufficientData;
                default: return true;
            }
        }

        void RenderCards()
        {
            _cards.SuspendLayout();
            _cards.Controls.Clear();
            DiskHealthInfo first = null;
            foreach (DiskHealthInfo d in _disks) {
                if (!PassesFilter(d)) continue;
                if (first == null) first = d;
                _cards.Controls.Add(BuildCard(d));
            }
            if (_cards.Controls.Count == 0) {
                _cards.Controls.Add(PanelUi.Label(
                    L("No drives match this filter.", "Không có ổ nào khớp bộ lọc.", "没有驱动器符合此筛选。"),
                    10f, Typography.Weight.Regular, true));
            }
            _cards.ResumeLayout();
            SelectDisk(_selected != null && _disks.Contains(_selected) && PassesFilter(_selected)
                ? _selected : first);
            PanelUi.ApplyTheme(_cards, ThemeManager.Current);
        }

        Control BuildCard(DiskHealthInfo d)
        {
            Palette p = ThemeManager.Current;
            Color accent = StatusColor(d.Status, p);
            var card = new Panel {
                Width = Draw.SI(320), Height = Draw.SI(168),
                Margin = new Padding(Draw.SI(6)),
                BackColor = p.Layer1, Cursor = Cursors.Hand,
                Tag = d
            };
            var stripe = new Panel {
                Dock = DockStyle.Left, Width = Draw.SI(6), BackColor = accent
            };
            card.Controls.Add(stripe);
            TableLayoutPanel body = PanelUi.Rows(28, 24, 24, 24, 24, 0);
            body.Padding = new Padding(Draw.SI(12), Draw.SI(8), Draw.SI(10), Draw.SI(6));
            Label title = PanelUi.Label(d.Title, 11f, Typography.Weight.Semibold, false);
            title.AutoEllipsis = true;
            body.Controls.Add(title, 0, 0);
            Label status = PanelUi.Label(DiskHealthHelper.StatusText(d.Status) +
                " · " + d.Bus + " · " + d.Media + " · " + DiskHealthHelper.FormatBytes(d.CapacityBytes),
                9.5f, Typography.Weight.Semibold, false);
            status.ForeColor = accent;
            status.AutoEllipsis = true;
            body.Controls.Add(status, 0, 1);
            body.Controls.Add(Kpi(L("Wear used", "Hao mòn đã dùng", "已用磨损"),
                d.WearUsedPercent.HasValue ? d.WearUsedPercent + "%" : "N/A",
                L("Temp", "Nhiệt", "温度"),
                d.TemperatureC.HasValue ? d.TemperatureC + " °C" : "N/A"), 0, 2);
            body.Controls.Add(Kpi(L("Power-on", "Giờ bật nguồn", "通电"),
                d.PowerOnHours.HasValue
                    ? d.PowerOnHours.Value.ToString("N0", CultureInfo.InvariantCulture) + " h" : "N/A",
                L("Host writes", "Đã ghi", "主机写入"),
                d.HostWriteTb.HasValue
                    ? d.HostWriteTb.Value.ToString("0.0", CultureInfo.InvariantCulture) + " TB" : "N/A"), 0, 3);
            string free = FreeSummary(d);
            Label line = PanelUi.Label(
                L("Serial ", "Serial ", "序列号 ") + d.SerialMasked +
                (free.Length > 0 ? " · " + free : "") +
                " · " + d.DataSource,
                9f, Typography.Weight.Regular, true);
            line.AutoEllipsis = true;
            body.Controls.Add(line, 0, 4);
            Label reason = PanelUi.Label(d.Reasons.Count > 0 ? d.Reasons[0] : "",
                9f, Typography.Weight.Regular, true);
            reason.AutoEllipsis = true;
            body.Controls.Add(reason, 0, 5);
            card.Controls.Add(body);
            EventHandler click = (s, e) => SelectDisk(d);
            card.Click += click;
            foreach (Control c in body.Controls) c.Click += click;
            return card;
        }

        Label Kpi(string label1, string value1, string label2, string value2)
        {
            Label l = PanelUi.Label(label1 + ": " + value1 + "    " + label2 + ": " + value2,
                9.5f, Typography.Weight.Regular, false);
            l.AutoEllipsis = true;
            return l;
        }

        string FreeSummary(DiskHealthInfo d)
        {
            long size = 0, free = 0; bool any = false;
            foreach (DiskPartitionInfo p in d.Partitions)
                if (p.SizeBytes > 0 && p.FreeBytes >= 0) { size += p.SizeBytes; free += p.FreeBytes; any = true; }
            if (!any || size == 0) return "";
            return L("Free ", "Trống ", "可用 ") + DiskHealthHelper.FormatBytes(free) +
                " (" + (100.0 * free / size).ToString("0", CultureInfo.InvariantCulture) + "%)";
        }

        static Color StatusColor(DiskHealthStatus s, Palette p)
        {
            switch (s) {
                case DiskHealthStatus.Good: return p.Success;
                case DiskHealthStatus.Watch: return p.Warning;
                case DiskHealthStatus.Warning: return Color.FromArgb(230, 126, 34);
                case DiskHealthStatus.Critical: return p.Danger;
                default: return p.TextSecondary;
            }
        }

        void SelectDisk(DiskHealthInfo d)
        {
            _selected = d;
            _attrs.Items.Clear();
            _parts.Items.Clear();
            if (d == null) {
                _detailTitle.Text = "";
                _detailSummary.Text = "";
                return;
            }
            _detailTitle.Text = d.Title + " — " + DiskHealthHelper.StatusText(d.Status);
            _detailSummary.Text =
                string.Join(" ", d.Reasons.ToArray()) + " " +
                string.Join(" ", d.Recommendations.ToArray()) +
                (d.Notes.Count > 0 ? " " + string.Join(" ", d.Notes.ToArray()) : "");
            foreach (DiskAttribute a in d.Attributes) {
                var item = new ListViewItem(a.Id);
                item.SubItems.Add(a.Name);
                item.SubItems.Add(a.Value);
                item.SubItems.Add(a.Raw);
                item.SubItems.Add(a.CurrentWorstThreshold);
                item.SubItems.Add(DiskHealthHelper.StatusText(a.Status));
                item.SubItems.Add(a.Explanation);
                _attrs.Items.Add(item);
            }
            if (d.Attributes.Count == 0) {
                var item = new ListViewItem("N/A");
                item.SubItems.Add(L("No health attributes exposed", "Không có thuộc tính sức khỏe", "未公开健康属性"));
                item.SubItems.Add("N/A"); item.SubItems.Add(""); item.SubItems.Add("");
                item.SubItems.Add(DiskHealthHelper.StatusText(DiskHealthStatus.InsufficientData));
                item.SubItems.Add(d.Notes.Count > 0 ? d.Notes[0] : "");
                _attrs.Items.Add(item);
            }
            foreach (DiskPartitionInfo p in d.Partitions) {
                var item = new ListViewItem(p.Letter.Length > 0 ? p.Letter : "—");
                item.SubItems.Add(p.Label);
                item.SubItems.Add(p.FileSystem);
                item.SubItems.Add(DiskHealthHelper.FormatBytes(p.SizeBytes));
                item.SubItems.Add(p.FreeBytes >= 0 ? DiskHealthHelper.FormatBytes(p.FreeBytes) : "N/A");
                _parts.Items.Add(item);
            }
        }

        void Export(string kind)
        {
            if (_disks.Count == 0) {
                _status.Text = L("Refresh first, then export.", "Làm mới trước rồi xuất.", "请先刷新再导出。");
                return;
            }
            using (var dlg = new SaveFileDialog {
                Filter = kind == "html" ? "HTML (*.html)|*.html"
                    : kind == "json" ? "JSON (*.json)|*.json" : "CSV (*.csv)|*.csv",
                FileName = "disk-health-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + "." + kind
            }) {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try {
                    string content = kind == "html" ? DiskHealthHelper.ExportHtml(_disks)
                        : kind == "json" ? DiskHealthHelper.ExportJson(_disks)
                        : DiskHealthHelper.ExportCsv(_disks);
                    File.WriteAllText(dlg.FileName, content, new System.Text.UTF8Encoding(true));
                    _status.Text = L("Exported: ", "Đã xuất: ", "已导出：") + dlg.FileName;
                } catch (Exception ex) {
                    _status.Text = L("Export failed: ", "Xuất thất bại: ", "导出失败：") + ex.Message;
                }
            }
        }

        Control BuildAbout()
        {
            var box = PanelUi.LogBox("");
            box.Font = Typography.Get(10f, Typography.Weight.Regular);
            box.Text = AboutText();
            return box;
        }

        static string AboutText()
        {
            return string.Join("\r\n\r\n", new[] {
                L("DISK HEALTH — ABOUT", "SỨC KHỎE Ổ CỨNG — GIỚI THIỆU", "磁盘健康 — 关于"),
                L("What this tab does: reads wear and health of internal and external drives without changing anything. Cards summarize each drive; clicking a card shows every attribute, partitions, reasons and recommendations. Export writes HTML/JSON/CSV with serial numbers masked.",
                  "Tab này làm gì: đọc độ hao mòn và sức khỏe ổ trong/ngoài mà không thay đổi gì. Thẻ tóm tắt từng ổ; bấm vào thẻ xem mọi thuộc tính, phân vùng, lý do và khuyến nghị. Xuất HTML/JSON/CSV với serial đã che.",
                  "此选项卡做什么：只读读取内置与外置驱动器的磨损与健康，不做任何更改。卡片汇总每块驱动器；点击卡片查看全部属性、分区、原因与建议。导出 HTML/JSON/CSV，序列号已遮罩。"),
                L("SMART (ATA/SATA): the drive firmware keeps counters such as reallocated sectors (5), pending sectors (197), uncorrectable sectors (198) and CRC cable errors (199). Current/Worst are normalized scores; Threshold is the vendor fail line; Raw is vendor-specific, so unknown models are shown raw without guessing. Standard: ATA Command Set (ACS).",
                  "SMART (ATA/SATA): firmware ổ giữ bộ đếm như sector đã thay thế (5), sector chờ (197), sector không đọc được (198), lỗi CRC cáp (199). Current/Worst là điểm chuẩn hóa; Threshold là ngưỡng hỏng của hãng; Raw tùy hãng nên model lạ chỉ hiện raw, không đoán. Chuẩn: ATA Command Set (ACS).",
                  "SMART（ATA/SATA）：驱动器固件保存重映射扇区（5）、待处理扇区（197）、不可纠正扇区（198）、CRC 线缆错误（199）等计数。Current/Worst 为标准化分数；Threshold 为厂商故障线；Raw 因厂商而异，未知型号只显示原始值不猜测。标准：ATA Command Set (ACS)。"),
                L("NVMe Health Log: Percentage Used is the vendor estimate of rated write life consumed (can exceed 100%), Available Spare is reserve blocks left, plus temperature, power-on hours/cycles, unsafe shutdowns, host read/write totals and media errors. Standard: NVM Express Base Specification, Health Information log page 02h. Data units convert at 512,000 bytes each.",
                  "NVMe Health Log: Percentage Used là ước lượng của hãng về tuổi thọ ghi đã dùng (có thể vượt 100%), Available Spare là block dự phòng còn lại, kèm nhiệt độ, giờ/số lần bật nguồn, tắt điện đột ngột, tổng đọc/ghi và lỗi bề mặt. Chuẩn: NVM Express Base Specification, log page 02h. Đơn vị dữ liệu quy đổi 512.000 byte.",
                  "NVMe 健康日志：Percentage Used 是厂商对额定写入寿命消耗的估计（可超过 100%），Available Spare 为剩余备用块，另有温度、通电小时/次数、不安全关机、主机读写总量与介质错误。标准：NVM Express Base Specification，健康信息日志页 02h。数据单位按 512,000 字节换算。"),
                L("TBW / DWPD: TBW is the total writes the vendor rates/warranties for an exact model and capacity; DWPD is full-drive writes per day over the warranty. This tab shows host writes and wear percent from the drive itself and does not invent a TBW rating for unknown models, so remaining-write estimates need the vendor datasheet for your exact drive.",
                  "TBW / DWPD: TBW là tổng lượng ghi hãng đánh giá/bảo hành cho đúng model và dung lượng; DWPD là số lần ghi đầy ổ mỗi ngày trong bảo hành. Tab này hiện lượng đã ghi và % hao mòn từ chính ổ, không bịa định mức TBW cho model lạ; muốn ước lượng ghi còn lại cần datasheet hãng của đúng ổ.",
                  "TBW / DWPD：TBW 是厂商对确切型号与容量评级/保修的总写入量；DWPD 是保修期内每日全盘写入次数。此选项卡显示驱动器自身的主机写入与磨损百分比，不为未知型号编造 TBW；剩余写入估计需查确切驱动器的厂商数据表。"),
                L("USB external drives: SATA drives in USB enclosures expose SMART only if the bridge supports SAT pass-through (T10 SAT); many cheap bridges block it, and USB-NVMe bridges have no common health standard. N/A here means not exposed, not failing. RAID, Storage Spaces and VM virtual disks also hide physical health.",
                  "Ổ USB ngoài: ổ SATA trong hộp USB chỉ lộ SMART nếu bridge hỗ trợ SAT pass-through (T10 SAT); nhiều hộp rẻ chặn, bridge USB-NVMe không có chuẩn health chung. N/A ở đây nghĩa là không công khai, không phải ổ hỏng. RAID, Storage Spaces và ổ ảo VM cũng che sức khỏe vật lý.",
                  "USB 外置驱动器：USB 盒中的 SATA 驱动器仅当桥接支持 SAT 透传（T10 SAT）时才公开 SMART；许多廉价桥接会阻止，USB-NVMe 桥接无通用健康标准。此处 N/A 表示未公开，不表示故障。RAID、Storage Spaces 与 VM 虚拟磁盘也会隐藏物理健康。"),
                L("How status is decided: Critical = failure predicted, critical warning, media errors, spare at/below threshold, or unreadable sectors — back up now. Warning = bad-sector counters, wear 90-99%, Windows Warning, or nearly full. Watch = wear 80-89%, CRC errors, heat, low free space. Insufficient data = no health channel exposed. No tool can promise a failure date; keep 3-2-1 backups regardless.",
                  "Cách quyết định trạng thái: Nguy hiểm = dự báo hỏng, cảnh báo nghiêm trọng, lỗi bề mặt, dự phòng chạm ngưỡng, sector không đọc được — sao lưu ngay. Cảnh báo = bộ đếm sector xấu, hao mòn 90-99%, Windows cảnh báo, gần đầy. Theo dõi = hao mòn 80-89%, lỗi CRC, nóng, sắp đầy. Không đủ dữ liệu = không kênh health nào công khai. Không công cụ nào hứa được ngày hỏng; luôn sao lưu 3-2-1.",
                  "状态判定：危险 = 故障预测、严重警告、介质错误、备用达到阈值或扇区不可读 — 立即备份。警告 = 坏扇区计数、磨损 90-99%、Windows 警告或几乎已满。关注 = 磨损 80-89%、CRC 错误、高温、可用空间低。数据不足 = 未公开健康通道。任何工具都无法承诺故障日期；始终保持 3-2-1 备份。"),
                L("Temperature and power: sustained heat shortens drive life; power-on hours and cycles give age context only. Unsafe shutdowns rising fast points to power or cabling problems. Health reading itself is read-only: no self-test and no firmware update. The Performance tab is the only place here that can write, and only after explicit confirmation (see below).",
                  "Nhiệt độ và nguồn: nóng kéo dài giảm tuổi thọ; giờ/số lần bật nguồn chỉ là bối cảnh tuổi. Tắt điện đột ngột tăng nhanh gợi ý nguồn/cáp. Đọc sức khỏe tự nó chỉ đọc: không self-test, không cập nhật firmware. Tab Hiệu năng là nơi duy nhất ở đây có thể ghi, và chỉ sau xác nhận rõ ràng (xem dưới).",
                  "温度与电源：持续高温缩短寿命；通电小时与次数仅作年龄背景。不安全关机快速增长提示电源或线缆问题。健康读取本身只读：无自检、无固件更新。此处的性能选项卡是唯一可写入的地方，且仅在明确确认后（见下）。"),
                L("Performance tab (benchmark): sequential read/write suits large files; random 4K IOPS and average latency suit Windows/app responsiveness (small scattered reads). Queue depth, cache, antivirus, USB bridge speed, a nearly full drive and VM virtual disks all distort results, so compare only like-for-like runs on the same folder. Default is read-only (largest existing file, nothing written). The optional write test is capped at 1 GiB plus 2000 x 4K random writes, needs 256 MiB free headroom, warns about SSD wear (TBW) first, can be cancelled, and always deletes its temp file. Never loop it.",
                  "Tab Hiệu năng (benchmark): đọc/ghi tuần tự hợp file lớn; IOPS ngẫu nhiên 4K và độ trễ trung bình hợp độ phản hồi Windows/ứng dụng (đọc nhỏ rải rác). Độ sâu hàng đợi, cache, diệt virus, tốc độ bridge USB, ổ gần đầy và ổ ảo VM đều làm sai lệch, nên chỉ so sánh các lần đo tương đương trên cùng thư mục. Mặc định chỉ đọc (file có sẵn lớn nhất, không ghi gì). Test ghi tùy chọn tối đa 1 GiB cộng 2000 x 4K ghi ngẫu nhiên, cần 256 MiB trống dự phòng, cảnh báo hao mòn SSD (TBW) trước, hủy được, và luôn xóa file thử. Đừng chạy lặp.",
                  "性能选项卡（基准测试）：顺序读写适合大文件；随机 4K IOPS 和平均延迟适合 Windows/应用响应（小而分散的读取）。队列深度、缓存、杀毒、USB 桥接速度、几乎已满的驱动器和 VM 虚拟磁盘都会扭曲结果，因此仅比较同一文件夹的同等运行。默认为只读（最大的现有文件，不写入）。可选写入测试上限 1 GiB 加 2000 x 4K 随机写入，需要 256 MiB 可用余量，先警告 SSD 磨损 (TBW)，可取消，并始终删除临时文件。不要循环运行。"),
                L("Partitions tab (read-only): GPT is the modern partition table (UEFI boot, EFI System Partition holds boot loaders, MSR is reserved space for Windows, Recovery holds WinRE); MBR is the legacy table (BIOS boot, 2 TiB limit). Flags show Boot/System/Hidden and BitLocker protection when readable. This tab never creates, deletes, formats or resizes: partition changes can destroy data and boot ability, so they belong in Windows Disk Management after a verified backup and with the BitLocker recovery key saved.",
                  "Tab Phân vùng (chỉ đọc): GPT là bảng phân vùng hiện đại (khởi động UEFI, EFI System Partition chứa boot loader, MSR là vùng dự trữ cho Windows, Recovery chứa WinRE); MBR là bảng cũ (khởi động BIOS, giới hạn 2 TiB). Cờ hiện Boot/System/Hidden và bảo vệ BitLocker khi đọc được. Tab này không bao giờ tạo, xóa, format hay đổi kích thước: thay đổi phân vùng có thể phá dữ liệu và khả năng khởi động, nên việc đó thuộc về Disk Management của Windows sau khi sao lưu đã kiểm chứng và lưu khóa khôi phục BitLocker.",
                  "分区选项卡（只读）：GPT 是现代分区表（UEFI 启动，EFI 系统分区保存引导程序，MSR 是 Windows 保留空间，Recovery 保存 WinRE）；MBR 是旧表（BIOS 启动，2 TiB 上限）。标志显示 Boot/System/Hidden 以及可读时的 BitLocker 保护。此选项卡永不创建、删除、格式化或调整大小：分区更改可能破坏数据和启动能力，因此应在验证备份并保存 BitLocker 恢复密钥后，在 Windows 磁盘管理中进行。")
            });
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
            RenderCardsThemeOnly();
        }

        void RenderCardsThemeOnly()
        {
            // Cards carry explicit colors; re-render only if data exists
            // so a theme switch recolors status stripes/labels.
            if (_disks.Count > 0 && !_busy) RenderCards();
        }
    }
}
