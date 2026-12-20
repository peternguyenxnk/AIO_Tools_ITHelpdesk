using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Portable Apps section of the Apps workspace: official-link
    /// catalog only (UniKey, EVKey, 7-Zip, Chinese input, Rufus,
    /// SumatraPDF, Notepad++, VLC, Everything, CPU-Z/HWiNFO,
    /// Malwarebytes/ESET, Macrium, UltraViewer with a remote-access
    /// warning), split into Windows and Mac groups. Nothing is
    /// bundled, downloaded, copied or run by this app; every button
    /// opens the vendor's official page. No About tab here - the
    /// Apps workspace owns About.
    /// </summary>
    public sealed class PortableAppsPanel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        readonly Dictionary<string, Control> _cards =
            new Dictionary<string, Control>();
        readonly List<Label> _badges = new List<Label>();
        readonly List<Label> _warningNotes = new List<Label>();
        TextBox _searchBox;
        Label _status;
        TableLayoutPanel _cardTable;
        Label _winHeader;
        Label _macHeader;
        Panel _scroll;
        int _columns = 1;
        string _filter = "all";
        readonly List<Control> _ordered = new List<Control>();

        static bool Vn
        {
            get
            {
                return OptionsHelper.CurrentOptions != null &&
                    OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
            }
        }
        static bool Cn
        {
            get
            {
                return OptionsHelper.CurrentOptions != null &&
                    OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.CN;
            }
        }
        static string L(string en) { return I18n.T(en); }
        // New/changed strings with full EN/VI/zh-Hans wording, without
        // touching the shared I18n table.
        static string L3(string en, string vi, string zh)
        {
            if (Cn) return zh;
            if (Vn) return vi;
            return en;
        }
        static string DescOf(PortableAppsCatalog.Entry entry)
        {
            if (Cn && !string.IsNullOrEmpty(entry.DescriptionZh)) return entry.DescriptionZh;
            if (Vn && !string.IsNullOrEmpty(entry.DescriptionVi)) return entry.DescriptionVi;
            return L(entry.Description);
        }
        static string NoteOf(PortableAppsCatalog.Entry entry)
        {
            if (Cn && !string.IsNullOrEmpty(entry.NoteZh)) return entry.NoteZh;
            if (Vn && !string.IsNullOrEmpty(entry.NoteVi)) return entry.NoteVi;
            return L(entry.Note);
        }

        public PortableAppsPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            _toolTip.InitialDelay = 450;
            _toolTip.AutoPopDelay = 12000;
            BuildUi();
            ApplyTheme(ThemeManager.Current);
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(10), Draw.SI(8), Draw.SI(10), Draw.SI(8));
            Controls.Add(BuildCatalogTab());
        }

        Control BuildCatalogTab()
        {
            TableLayoutPanel root = PanelUi.Rows(42, 46, 0, 30);
            root.Dock = DockStyle.Fill;

            root.Controls.Add(PanelUi.Header(
                L3("APPS", "ỨNG DỤNG", "应用"),
                L3("Portable Apps", "Ứng dụng di động", "便携应用"),
                L3("Official links only: nothing is bundled, downloaded, copied or run by this app. Each button opens the vendor's official page and you decide what to install.",
                   "Chỉ có link chính thức: ứng dụng không kèm sẵn, không tải, không copy và không chạy bất cứ thứ gì. Mỗi nút mở trang chính thức của hãng và bạn quyết định cài gì.",
                   "仅官方链接：本应用不随附、不下载、不复制、不运行任何东西。每个按钮打开厂商官方页面，由您决定安装什么。"),
                ModuleKind.Maintenance), 0, 0);

            FlowLayoutPanel bar1 = PanelUi.Toolbar();
            bar1.Controls.Add(PanelUi.Label(L("Search:"), 9.5f,
                Typography.Weight.Regular, true));
            _searchBox = new TextBox
            {
                Width = Draw.SI(300),
                Height = Draw.SI(30),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4))
            };
            _searchBox.TextChanged += (s, e) => ApplyFilter();
            Hover(_searchBox,
                "Search without accents: 'go tieng viet', 'nen', 'pinyin', 'remote' all work.",
                "Tìm không dấu: 'go tieng viet', 'nen', 'pinyin', 'remote' đều được.");
            bar1.Controls.Add(_searchBox);
            // Approved sample filter chips: All / Windows / macOS /
            // Input / Remote / Tools, beside search.
            string[][] chips =
            {
                new[] { "all", L3("All", "Tất cả", "全部") },
                new[] { "windows", "Windows" },
                new[] { "mac", "macOS" },
                new[] { "input", L3("Input", "Bộ gõ", "输入法") },
                new[] { "remote", L3("Remote", "Từ xa", "远程") },
                new[] { "tools", L3("Tools", "Công cụ", "工具") }
            };
            foreach (string[] chip in chips)
            {
                string key = chip[0];
                Button b = PanelUi.Button(chip[1], 96,
                    key == _filter ? ButtonKind.Primary : ButtonKind.Subtle,
                    () => { _filter = key; RefreshLanguageKeepFilter(); });
                b.Margin = new Padding(0, Draw.SI(2), Draw.SI(6), Draw.SI(4));
                bar1.Controls.Add(b);
            }
            root.Controls.Add(bar1, 0, 1);

            Panel scroll = _scroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Margin = new Padding(0),
                Padding = new Padding(0, 0, Draw.SI(4), 0)
            };
            _cardTable = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            _cardTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            BuildCards();
            scroll.Controls.Add(_cardTable);
            scroll.Resize += (s, e) =>
            {
                int w = scroll.ClientSize.Width - scroll.Padding.Horizontal;
                if (w <= Draw.SI(200)) return;
                if (_cardTable.Width != w) _cardTable.Width = w;
                int cols = w >= Draw.SI(1240) ? 3 : w >= Draw.SI(760) ? 2 : 1;
                if (cols != _columns) { _columns = cols; LayoutCards(); }
            };
            root.Controls.Add(scroll, 0, 2);

            _status = PanelUi.Label(
                L3("Ready. Open an item's official page to download it yourself from the vendor.",
                   "Sẵn sàng. Mở trang chính thức của một mục để tự tải từ hãng.",
                   "就绪。打开某个项目的官方页面，自行从厂商下载。"),
                9.5f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 3);
            return root;
        }

        void BuildCards()
        {
            _cards.Clear();
            _badges.Clear();
            _warningNotes.Clear();
            _ordered.Clear();
            _winHeader = GroupHeader(L3("For Windows - use on this PC", "Cho Windows - dùng trên máy này", "适用于 Windows - 在本机使用"));
            _ordered.Add(_winHeader);
            foreach (PortableAppsCatalog.Entry entry in PortableAppsCatalog.Entries)
                if (entry.Platform == PortableAppsCatalog.Platform.Windows)
                    _ordered.Add(BuildCard(entry));
            _macHeader = GroupHeader(L3(
                "For a Mac - official links and built-in guides",
                "Cho Mac - link chính thức và hướng dẫn có sẵn",
                "适用于 Mac - 官方链接与内置指南"));
            _ordered.Add(_macHeader);
            foreach (PortableAppsCatalog.Entry entry in PortableAppsCatalog.Entries)
                if (entry.Platform == PortableAppsCatalog.Platform.Mac)
                    _ordered.Add(BuildCard(entry));
            LayoutCards();
            ApplyFilter();
        }

        // Responsive card grid: 2 columns on wide windows, 1 on
        // narrow; group headers span the full width. First row is
        // never clipped: the scroll host starts at the top with
        // padding and cards size to content.
        void LayoutCards()
        {
            if (_cardTable == null) return;
            _cardTable.SuspendLayout();
            _cardTable.Controls.Clear();
            _cardTable.RowStyles.Clear();
            _cardTable.ColumnStyles.Clear();
            _cardTable.ColumnCount = _columns;
            for (int c = 0; c < _columns; c++)
                _cardTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / _columns));
            int row = 0, col = 0;
            foreach (Control control in _ordered)
            {
                if (!control.Visible) continue;
                bool header = control == _winHeader || control == _macHeader;
                if (header && col != 0) { row++; col = 0; }
                while (_cardTable.RowStyles.Count <= row)
                    _cardTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                control.Dock = DockStyle.Fill;
                control.Margin = new Padding(0, 0,
                    col == _columns - 1 || header ? 0 : Draw.SI(12), Draw.SI(12));
                _cardTable.Controls.Add(control, col, row);
                if (header)
                {
                    _cardTable.SetColumnSpan(control, _columns);
                    row++; col = 0;
                }
                else if (++col >= _columns) { col = 0; row++; }
            }
            _cardTable.RowCount = row + 1;
            // Equal-height cards per row (approved balanced sample):
            // row height = tallest card measured at column width.
            if (_cardTable.Width > Draw.SI(200))
            {
                int colW = _cardTable.Width / Math.Max(1, _columns);
                for (int r = 0; r < _cardTable.RowCount; r++)
                {
                    int maxH = 0;
                    foreach (Control c in _cardTable.Controls)
                    {
                        if (_cardTable.GetRow(c) != r) continue;
                        if (c == _winHeader || c == _macHeader) continue;
                        int h = c.GetPreferredSize(new Size(colW, 0)).Height;
                        if (h > maxH) maxH = h;
                    }
                    if (maxH > 0)
                    {
                        while (_cardTable.RowStyles.Count <= r)
                            _cardTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                        _cardTable.RowStyles[r] =
                            new RowStyle(SizeType.Absolute, maxH);
                    }
                }
            }
            _cardTable.ResumeLayout(true);
            if (_scroll != null) _scroll.AutoScrollPosition = new Point(0, 0);
        }

        Label GroupHeader(string text)
        {
            Label label = PanelUi.Label(text, 11f, Typography.Weight.Semibold, false);
            label.Margin = new Padding(Draw.SI(2), Draw.SI(8), 0, Draw.SI(2));
            return label;
        }

        Control BuildCard(PortableAppsCatalog.Entry entry)
        {
            Palette p = ThemeManager.Current;
            CardSurface card = new CardSurface(entry.Warning);
            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                Margin = new Padding(0),
                Padding = new Padding(Draw.SI(12), Draw.SI(8),
                    Draw.SI(10), Draw.SI(8)),
                BackColor = Color.Transparent
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            TableLayoutPanel text = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                Margin = new Padding(0),
                Padding = new Padding(0),
                BackColor = Color.Transparent
            };
            text.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            FlowLayoutPanel titleRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Margin = new Padding(0),
                Padding = new Padding(0),
                BackColor = Color.Transparent
            };
            Label icon = new Label
            {
                Text = entry.Name.Length > 0 ? entry.Name.Substring(0, 1).ToUpperInvariant() : "?",
                AutoSize = false,
                Width = Draw.SI(38), Height = Draw.SI(38),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = Typography.Get(14f, Typography.Weight.Semibold),
                ForeColor = p.AccentText, BackColor = p.Selection,
                Margin = new Padding(0, 0, Draw.SI(10), Draw.SI(4))
            };
            titleRow.Controls.Add(icon);
            Label title = PanelUi.Label(entry.Name + "  " + entry.Version,
                10.5f, Typography.Weight.Semibold, false);
            title.Margin = new Padding(0, Draw.SI(2), Draw.SI(10), Draw.SI(2));
            titleRow.Controls.Add(title);
            titleRow.Controls.Add(Badge(entry));
            text.Controls.Add(titleRow, 0, 0);
            text.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            List<Label> wrapLabels = new List<Label>();
            Label meta = WrapLabel(
                entry.SizeText + "  •  " + L(entry.License) + "  •  " +
                L("Official source:") + " " + entry.SourceName,
                9f, true);
            wrapLabels.Add(meta);
            text.Controls.Add(meta, 0, 1);
            text.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label desc = WrapLabel(DescOf(entry), 9.5f, false);
            wrapLabels.Add(desc);
            text.Controls.Add(desc, 0, 2);
            text.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            if (!string.IsNullOrEmpty(entry.Note))
            {
                Label note = WrapLabel(NoteOf(entry), 9f, true);
                if (entry.Warning) { note.ForeColor = p.Danger; _warningNotes.Add(note); }
                note.Tag = entry.Warning ? "danger" : "secondary";
                wrapLabels.Add(note);
                text.Controls.Add(note, 0, 3);
                text.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }
            layout.Controls.Add(text, 0, 0);
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            FlowLayoutPanel actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Margin = new Padding(0, Draw.SI(8), 0, 0),
                Padding = new Padding(0),
                BackColor = Color.Transparent
            };
            PortableAppsCatalog.Entry captured = entry;
            if (!string.IsNullOrEmpty(entry.SettingsUri))
            {
                actions.Controls.Add(PanelUi.Button(
                    L3("Open Windows Settings", "Mở Cài đặt Windows", "打开 Windows 设置"), 168, ButtonKind.Standard,
                    () => SafeOpen(() => PortableAppsCatalog.OpenSettings(captured))));
            }
            actions.Controls.Add(PanelUi.Button(
                L3("Official Page", "Trang chính thức", "官方页面"), 168,
                ButtonKind.Primary,
                () => SafeOpen(() => PortableAppsCatalog.OpenOfficialPage(captured))));
            layout.Controls.Add(actions, 0, 1);
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            card.Controls.Add(layout);
            // Wrap text to the real card width (minus the action column)
            // at any window size / DPI instead of a fixed cap that could
            // run under the buttons on narrow windows.
            card.Resize += (s, e) =>
            {
                int w = Math.Max(Draw.SI(220),
                    card.Width - Draw.SI(36));
                foreach (Label label in wrapLabels)
                    if (label.MaximumSize.Width != w)
                        label.MaximumSize = new Size(w, 0);
            };
            _cards[entry.Id] = card;
            return card;
        }

        Label Badge(PortableAppsCatalog.Entry entry)
        {
            Palette p = ThemeManager.Current;
            string text;
            Color fore;
            if (entry.Kind == PortableAppsCatalog.Kind.Guide)
            { text = L3("Built-in guide", "Hướng dẫn có sẵn", "内置指南"); fore = p.Warning; }
            else
            { text = L3("Official link", "Link chính thức", "官方链接"); fore = p.Info; }
            Label badge = new Label
            {
                Text = text,
                AutoSize = true,
                Font = Typography.Get(8.5f, Typography.Weight.Semibold),
                ForeColor = fore,
                BackColor = p.Layer2,
                Padding = new Padding(Draw.SI(8), Draw.SI(2), Draw.SI(8), Draw.SI(2)),
                Margin = new Padding(0, Draw.SI(2), 0, Draw.SI(2)),
                Tag = "badge:" + entry.Kind
            };
            _badges.Add(badge);
            return badge;
        }

        Label WrapLabel(string text, float pt, bool secondary)
        {
            Label label = PanelUi.Label(text, pt,
                Typography.Weight.Regular, secondary);
            label.AutoSize = true;
            label.Margin = new Padding(0, Draw.SI(1), Draw.SI(6), Draw.SI(1));
            // Cap the width so long EN/VI/ZH text wraps inside the card
            // instead of running under the action buttons (DPI guard).
            label.MaximumSize = new Size(Draw.SI(640), 0);
            return label;
        }

        void RefreshLanguageKeepFilter()
        {
            string keep = _filter;
            RefreshLanguage();
            _filter = keep;
            ApplyFilter();
        }

        bool MatchesChip(PortableAppsCatalog.Entry entry)
        {
            if (_filter == "all") return true;
            if (_filter == "windows")
                return entry.Platform == PortableAppsCatalog.Platform.Windows;
            if (_filter == "mac")
                return entry.Platform == PortableAppsCatalog.Platform.Mac;
            string hay = ((entry.Id ?? "") + " " + (entry.Keywords ?? "") +
                " " + (entry.Name ?? "")).ToLowerInvariant();
            if (_filter == "input")
                return hay.Contains("unikey") || hay.Contains("evkey") ||
                    hay.Contains("pinyin") || hay.Contains("rime") ||
                    hay.Contains("input") || hay.Contains("bo go");
            if (_filter == "remote")
                return hay.Contains("ultraviewer") || hay.Contains("remote");
            return !MatchesChipInputOrRemote(hay);
        }

        static bool MatchesChipInputOrRemote(string hay)
        {
            return hay.Contains("unikey") || hay.Contains("evkey") ||
                hay.Contains("pinyin") || hay.Contains("rime") ||
                hay.Contains("ultraviewer") || hay.Contains("remote");
        }

        void ApplyFilter()
        {
            if (_cardTable == null) return;
            string query = _searchBox == null ? string.Empty : _searchBox.Text;
            bool anyWin = false, anyMac = false;
            foreach (PortableAppsCatalog.Entry entry in PortableAppsCatalog.Entries)
            {
                Control card;
                if (!_cards.TryGetValue(entry.Id, out card)) continue;
                bool show = PortableAppsCatalog.Matches(entry, query) &&
                    MatchesChip(entry);
                card.Visible = show;
                if (show && entry.Platform == PortableAppsCatalog.Platform.Windows)
                    anyWin = true;
                if (show && entry.Platform == PortableAppsCatalog.Platform.Mac)
                    anyMac = true;
            }
            if (_winHeader != null) _winHeader.Visible = anyWin;
            if (_macHeader != null) _macHeader.Visible = anyMac;
            LayoutCards();
        }

        void Hover(Control control, string english, string vietnamese)
        {
            _toolTip.SetToolTip(control, I18n.Pick(english, vietnamese));
        }

        void SafeOpen(Action open)
        {
            try { open(); }
            catch (Exception ex) { _status.Text = ex.Message; }
        }

        public void RefreshLanguage()
        {
            // Rebuild so header, toolbar, group headers, badges and
            // cards all follow the new language; keep search text.
            string search = _searchBox == null ? string.Empty : _searchBox.Text;
            while (Controls.Count > 0) Controls[0].Dispose();
            Controls.Clear();
            BuildUi();
            if (_searchBox != null && search.Length > 0) _searchBox.Text = search;
            else ApplyFilter();
            ApplyTheme(ThemeManager.Current);
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
            // PanelUi.ApplyTheme does not know badge/danger tags; restore
            // their semantic colors after it walks the tree.
            foreach (Label badge in _badges)
            {
                string tag = badge.Tag as string;
                badge.BackColor = palette.Layer2;
                badge.ForeColor = tag == "badge:Guide"
                    ? palette.Warning : palette.Info;
            }
            foreach (Label note in _warningNotes)
                note.ForeColor = palette.Danger;
            // Card surfaces and badges paint from the palette directly.
            foreach (Control card in _cards.Values) card.Invalidate();
            Invalidate(true);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _toolTip.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>Rounded card surface with a left accent bar; warning
        /// cards (remote access) use the danger token instead.</summary>
        sealed class CardSurface : Panel {
            readonly bool _warning;
            public CardSurface(bool warning)
            {
                _warning = warning;
                DoubleBuffered = true;
                AutoSize = true;
                AutoSizeMode = AutoSizeMode.GrowAndShrink;
                Margin = new Padding(0);
                BackColor = Color.Transparent;
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                Palette p = ThemeManager.Current;
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0,
                    Math.Max(1, Width - 1), Math.Max(1, Height - 1));
                using (GraphicsPath path = Draw.RoundedRect(rect, Draw.SI(12)))
                using (SolidBrush fill = new SolidBrush(p.Layer1))
                using (Pen stroke = new Pen(p.StrokeStrong))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(stroke, path);
                }
                Color accent = _warning
                    ? p.Danger : p.ModuleColor(ModuleKind.Utilities);
                using (SolidBrush bar = new SolidBrush(accent))
                {
                    g.FillRectangle(bar, Draw.SI(1), Draw.SI(10),
                        Draw.SI(4), Math.Max(0, Height - Draw.SI(20)));
                }
                base.OnPaint(e);
            }
        }
    }
}
