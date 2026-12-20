using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Portable Apps section of the Apps workspace: a compact catalog
    /// (UniKey, EVKey, 7-Zip, Chinese Pinyin/Rime, UltraViewer link)
    /// split into Windows and Mac groups. Only UniKey and 7-Zip for
    /// Windows are bundled (portable_apps next to the exe) and copy
    /// offline; every other item is an official-page link or a
    /// built-in-OS guide and is never downloaded or copied by this
    /// app. No About tab here - the Apps workspace owns About.
    /// Nothing is ever run automatically.
    /// </summary>
    public sealed class PortableAppsPanel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        readonly Dictionary<string, CheckBox> _checks =
            new Dictionary<string, CheckBox>();
        readonly Dictionary<string, Control> _cards =
            new Dictionary<string, Control>();
        readonly List<Label> _badges = new List<Label>();
        readonly List<Label> _warningNotes = new List<Label>();
        TextBox _searchBox;
        TextBox _destBox;
        Label _status;
        ProgressBar _progress;
        FluentButton _copyBtn;
        FluentButton _cancelBtn;
        TableLayoutPanel _cardTable;
        Label _winHeader;
        Label _macHeader;
        Panel _scroll;
        int _columns = 1;
        readonly List<Control> _ordered = new List<Control>();
        CancellationTokenSource _cts;
        bool _busy;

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
            TableLayoutPanel root = PanelUi.Rows(42, 46, 46, 0, 30);
            root.Dock = DockStyle.Fill;

            root.Controls.Add(PanelUi.Header(
                L3("APPS", "ỨNG DỤNG", "应用"),
                L3("Portable Apps", "Ứng dụng di động", "便携应用"),
                L3("Only UniKey and 7-Zip for Windows are included and copy offline. Everything else opens its official page - this app never downloads it. Nothing runs automatically.",
                   "Chỉ UniKey và 7-Zip cho Windows được kèm sẵn và copy không cần mạng. Các mục còn lại mở trang chính thức - ứng dụng này không tự tải chúng. Không có gì tự chạy.",
                   "仅 UniKey 和 Windows 版 7-Zip 随附并可离线复制。其余项目只打开官方页面 - 本应用绝不下载它们。没有任何东西会自动运行。"),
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
            _copyBtn = PanelUi.Button(L3("Copy Selected", "Copy mục đã chọn", "复制所选"), 170,
                ButtonKind.Primary, CopySelected);
            Hover(_copyBtn,
                "What it does: copies the ticked bundled items (UniKey / 7-Zip for Windows) to the destination folder below, offline. Existing files are never overwritten - a numbered copy is created.",
                "Copy các mục kèm sẵn đã tick (UniKey / 7-Zip cho Windows) vào thư mục đích bên dưới, không cần mạng. Không ghi đè file cũ - bản sao đánh số sẽ được tạo.");
            bar1.Controls.Add(_copyBtn);
            _cancelBtn = PanelUi.Button(L("Cancel"), 110,
                ButtonKind.Standard, CancelWork);
            _cancelBtn.Enabled = false;
            bar1.Controls.Add(_cancelBtn);
            root.Controls.Add(bar1, 0, 1);

            FlowLayoutPanel bar2 = PanelUi.Toolbar();
            bar2.Controls.Add(PanelUi.Label(L("Destination folder:"), 9.5f,
                Typography.Weight.Regular, true));
            _destBox = new TextBox
            {
                Width = Draw.SI(430),
                Height = Draw.SI(30),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4)),
                Text = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "PortableApps")
            };
            Hover(_destBox,
                "Choose once: bundled UniKey / 7-Zip copies land here (for example a USB drive). The folder is created when you copy.",
                "Chọn một lần: bản copy UniKey / 7-Zip kèm sẵn vào đây (ví dụ ổ USB). Thư mục được tạo khi copy.");
            bar2.Controls.Add(_destBox);
            bar2.Controls.Add(PanelUi.Button(L("Browse..."), 130,
                ButtonKind.Standard, BrowseDestination));
            bar2.Controls.Add(PanelUi.Button(L("Open Destination"), 170,
                ButtonKind.Standard, OpenDestination));
            _progress = new ProgressBar
            {
                Visible = false,
                Width = Draw.SI(220),
                Height = Draw.SI(18),
                Margin = new Padding(Draw.SI(4), Draw.SI(7), Draw.SI(8), Draw.SI(4)),
                Minimum = 0,
                Maximum = 100,
                Value = 0
            };
            bar2.Controls.Add(_progress);
            root.Controls.Add(bar2, 0, 2);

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
                int cols = w >= Draw.SI(980) ? 2 : 1;
                if (cols != _columns) { _columns = cols; LayoutCards(); }
            };
            root.Controls.Add(scroll, 0, 3);

            _status = PanelUi.Label(
                L3("Ready. Tick UniKey / 7-Zip to copy offline, or open any other item's official page.",
                   "Sẵn sàng. Tick UniKey / 7-Zip để copy không cần mạng, hoặc mở trang chính thức của các mục còn lại.",
                   "就绪。勾选 UniKey / 7-Zip 进行离线复制，或打开其他项目的官方页面。"),
                9.5f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 4);
            return root;
        }

        void BuildCards()
        {
            _checks.Clear();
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
            if (PortableAppsCatalog.IsCopyable(entry))
            {
                CheckBox check = new CheckBox
                {
                    AutoSize = true,
                    Font = Typography.Get(10f, Typography.Weight.Regular),
                    Margin = new Padding(0, Draw.SI(3), Draw.SI(6), 0),
                    BackColor = Color.Transparent
                };
                _checks[entry.Id] = check;
                titleRow.Controls.Add(check);
            }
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
                WrapContents = false,
                Margin = new Padding(0, Draw.SI(8), 0, 0),
                Padding = new Padding(0),
                BackColor = Color.Transparent
            };
            PortableAppsCatalog.Entry captured = entry;
            if (entry.Kind == PortableAppsCatalog.Kind.Bundled)
            {
                bool available = PortableAppsCatalog.BundledAvailable(entry);
                FluentButton copy = PanelUi.Button(
                    available ? L3("Copy Offline", "Copy không cần mạng", "离线复制")
                              : L3("Bundled files missing", "Thiếu file kèm sẵn", "缺少随附文件"),
                    168, ButtonKind.Primary,
                    () => CopyOne(captured));
                copy.Enabled = available;
                if (!available)
                    Hover(copy,
                        "The portable_apps folder next to the app is missing. Re-extract the full release ZIP.",
                        "Thiếu thư mục portable_apps cạnh app. Hãy giải nén lại toàn bộ ZIP phát hành.");
                actions.Controls.Add(copy);
            }
            else if (!string.IsNullOrEmpty(entry.SettingsUri))
            {
                actions.Controls.Add(PanelUi.Button(
                    L3("Open Windows Settings", "Mở Cài đặt Windows", "打开 Windows 设置"), 168, ButtonKind.Primary,
                    () => SafeOpen(() => PortableAppsCatalog.OpenSettings(captured))));
            }
            actions.Controls.Add(PanelUi.Button(
                L3("Official Page", "Trang chính thức", "官方页面"), 168,
                entry.Kind == PortableAppsCatalog.Kind.Bundled
                    ? ButtonKind.Standard : ButtonKind.Primary,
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
            if (entry.Kind == PortableAppsCatalog.Kind.Bundled)
            { text = L3("Offline copy", "Copy offline", "离线复制"); fore = p.Success; }
            else if (entry.Kind == PortableAppsCatalog.Kind.Guide)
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

        void ApplyFilter()
        {
            if (_cardTable == null) return;
            string query = _searchBox == null ? string.Empty : _searchBox.Text;
            bool anyWin = false, anyMac = false;
            foreach (PortableAppsCatalog.Entry entry in PortableAppsCatalog.Entries)
            {
                Control card;
                if (!_cards.TryGetValue(entry.Id, out card)) continue;
                bool show = PortableAppsCatalog.Matches(entry, query);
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

        void BrowseDestination()
        {
            string folder = FolderPicker.ShowDialog(this,
                L("Choose the destination folder"), _destBox.Text);
            if (!string.IsNullOrEmpty(folder)) _destBox.Text = folder;
        }

        void OpenDestination()
        {
            try
            {
                string folder = _destBox.Text.Trim();
                if (folder.Length == 0) return;
                Directory.CreateDirectory(folder);
                Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
            }
            catch (Exception ex) { _status.Text = ex.Message; }
        }

        void CancelWork()
        {
            if (_cts != null) _cts.Cancel();
        }

        void CopyOne(PortableAppsCatalog.Entry entry)
        {
            RunCopy(new List<PortableAppsCatalog.Entry> { entry });
        }

        void CopySelected()
        {
            List<PortableAppsCatalog.Entry> selected =
                new List<PortableAppsCatalog.Entry>();
            foreach (PortableAppsCatalog.Entry entry in PortableAppsCatalog.Entries)
            {
                CheckBox check;
                if (_checks.TryGetValue(entry.Id, out check) && check.Checked)
                    selected.Add(entry);
            }
            if (selected.Count == 0)
            {
                _status.Text = L3("Tick UniKey / 7-Zip first, or use a card's own button.", "Hãy tick UniKey / 7-Zip trước, hoặc dùng nút trên từng thẻ.", "请先勾选 UniKey / 7-Zip，或使用卡片上的按钮。");
                return;
            }
            RunCopy(selected);
        }

        async void RunCopy(List<PortableAppsCatalog.Entry> entries)
        {
            if (_busy) return;
            string destination = _destBox.Text.Trim();
            if (destination.Length == 0)
            {
                _status.Text = L3("Choose a destination folder first.", "Hãy chọn thư mục đích trước.", "请先选择目标文件夹。");
                return;
            }
            _busy = true;
            _progress.Visible = true;
            _copyBtn.Enabled = false;
            _cancelBtn.Enabled = true;
            _progress.Value = 0;
            _cts = new CancellationTokenSource();
            int ok = 0;
            List<string> failures = new List<string>();
            try
            {
                foreach (PortableAppsCatalog.Entry entry in entries)
                {
                    PortableAppsCatalog.Result result =
                        await PortableAppsCatalog.CopyToAsync(entry, destination,
                            (pct, message) => PanelUi.Ui(this, () =>
                            {
                                _progress.Value = Math.Max(0, Math.Min(100, pct));
                                _status.Text = message;
                            }), _cts.Token);
                    AppLog.Info("portable-apps",
                        entry.Id + " ok=" + result.Ok + " " + result.Message);
                    if (result.Ok) ok++;
                    else failures.Add(result.Message);
                    if (_cts.IsCancellationRequested) break;
                }
                _progress.Value = failures.Count == 0 ? 100 : 0;
                _status.Text = failures.Count == 0
                    ? L("Done:") + " " + ok + "/" + entries.Count + " " +
                      L("item(s) copied to") + " " + destination
                    : L("Finished with problems:") + " " +
                      string.Join(" | ", failures.ToArray());
            }
            catch (Exception ex)
            {
                _status.Text = ex.Message;
            }
            finally
            {
                _busy = false;
            _progress.Visible = false;
                _copyBtn.Enabled = true;
                _cancelBtn.Enabled = false;
                if (_cts != null) { _cts.Dispose(); _cts = null; }
            }
        }

        public void RefreshLanguage()
        {
            // Rebuild so header, toolbar, group headers, badges and
            // cards all follow the new language; keep ticks, search
            // text and destination untouched.
            HashSet<string> ticked = new HashSet<string>();
            foreach (KeyValuePair<string, CheckBox> kv in _checks)
                if (kv.Value.Checked) ticked.Add(kv.Key);
            string search = _searchBox == null ? string.Empty : _searchBox.Text;
            string destination = _destBox == null ? null : _destBox.Text;
            while (Controls.Count > 0) Controls[0].Dispose();
            Controls.Clear();
            BuildUi();
            if (destination != null) _destBox.Text = destination;
            foreach (string id in ticked)
            {
                CheckBox check;
                if (_checks.TryGetValue(id, out check)) check.Checked = true;
            }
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
                badge.ForeColor = tag == "badge:Bundled" ? palette.Success
                    : tag == "badge:Guide" ? palette.Warning : palette.Info;
            }
            foreach (Label note in _warningNotes)
                note.ForeColor = palette.Danger;
            // Card surfaces and badges paint from the palette directly.
            foreach (Control card in _cards.Values) card.Invalidate();
            Invalidate(true);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_cts != null) { _cts.Cancel(); _cts.Dispose(); _cts = null; }
                _toolTip.Dispose();
            }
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
