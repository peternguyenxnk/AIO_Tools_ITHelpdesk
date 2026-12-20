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
    /// Portable Apps workspace: a compact catalog (UniKey, EVKey, 7-Zip,
    /// Chinese Pinyin/Rime, UltraViewer link) split into Windows and
    /// "for a Mac - copy to a folder/USB" groups, plus an About tab
    /// explaining every item, licensing and SHA-256 verification.
    /// Bundled items copy from portable_apps next to the exe; download
    /// items are fetched only from the pinned official source and are
    /// deleted on SHA-256 mismatch; guide/link items download nothing.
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
        TextBox _aboutBox;
        TabPage _catalogPage;
        TabPage _aboutPage;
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
            _catalogPage = new TabPage(L("Catalog"));
            _catalogPage.Controls.Add(BuildCatalogTab());
            _aboutPage = new TabPage(L("About"));
            _aboutPage.Controls.Add(BuildAboutTab());
            MoonTabs tabs = PanelUi.Tabs(_catalogPage, _aboutPage);
            Controls.Add(tabs);
        }

        Control BuildCatalogTab()
        {
            TableLayoutPanel root = PanelUi.Rows(74, 42, 42, 0, 30);
            root.Dock = DockStyle.Fill;

            root.Controls.Add(PanelUi.Header(
                L("UTILITIES & TOOLS"), L("Portable Apps"),
                L("Essential input methods, 7-Zip and remote support: bundled items copy offline, downloads come only from the official source and are SHA-256 verified. Nothing runs automatically."),
                ModuleKind.Utilities), 0, 0);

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
            _copyBtn = PanelUi.Button(L("Copy Selected"), 170,
                ButtonKind.Primary, CopySelected);
            Hover(_copyBtn,
                "What it does: copies every ticked item to the destination folder below. Downloads are verified by SHA-256 first and deleted on mismatch. Existing files are never overwritten - a numbered copy is created.",
                "Copy mọi mục đã tick vào thư mục đích bên dưới. File tải về được kiểm SHA-256 trước, không khớp thì xóa. Không ghi đè file cũ.");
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
                "Choose once: every copy/download lands here (for example a USB drive for a Mac). The folder is created when you copy.",
                "Chọn một lần: mọi bản copy/tải đều vào đây (ví dụ USB để mang sang Mac). Thư mục được tạo khi copy.");
            bar2.Controls.Add(_destBox);
            bar2.Controls.Add(PanelUi.Button(L("Browse..."), 130,
                ButtonKind.Standard, BrowseDestination));
            bar2.Controls.Add(PanelUi.Button(L("Open Destination"), 170,
                ButtonKind.Standard, OpenDestination));
            _progress = new ProgressBar
            {
                Width = Draw.SI(220),
                Height = Draw.SI(18),
                Margin = new Padding(Draw.SI(4), Draw.SI(7), Draw.SI(8), Draw.SI(4)),
                Minimum = 0,
                Maximum = 100,
                Value = 0
            };
            bar2.Controls.Add(_progress);
            root.Controls.Add(bar2, 0, 2);

            Panel scroll = new Panel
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
                if (w > Draw.SI(200) && _cardTable.Width != w)
                    _cardTable.Width = w;
            };
            root.Controls.Add(scroll, 0, 3);

            _status = PanelUi.Label(
                L("Ready. Tick items, choose the destination once, then Copy Selected - or use each card's own button."),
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
            _cardTable.Controls.Clear();
            _cardTable.RowStyles.Clear();
            _cardTable.RowCount = 0;

            _winHeader = GroupHeader(L("For Windows - use on this PC"));
            AddRow(_winHeader);
            foreach (PortableAppsCatalog.Entry entry in PortableAppsCatalog.Entries)
                if (entry.Platform == PortableAppsCatalog.Platform.Windows)
                    AddRow(BuildCard(entry));

            _macHeader = GroupHeader(
                L("For a Mac - copy to a folder/USB to use on the Mac"));
            AddRow(_macHeader);
            foreach (PortableAppsCatalog.Entry entry in PortableAppsCatalog.Entries)
                if (entry.Platform == PortableAppsCatalog.Platform.Mac)
                    AddRow(BuildCard(entry));
            ApplyFilter();
        }

        void AddRow(Control control)
        {
            int row = _cardTable.RowCount++;
            _cardTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            control.Dock = DockStyle.Fill;
            control.Margin = new Padding(0, 0, 0, Draw.SI(8));
            _cardTable.Controls.Add(control, 0, row);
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
                ColumnCount = 2,
                Margin = new Padding(0),
                Padding = new Padding(Draw.SI(14), Draw.SI(10),
                    Draw.SI(12), Draw.SI(10)),
                BackColor = Color.Transparent
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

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
                11f, Typography.Weight.Semibold, false);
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

            Label desc = WrapLabel(L(entry.Description), 9.5f, false);
            wrapLabels.Add(desc);
            text.Controls.Add(desc, 0, 2);
            text.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            if (!string.IsNullOrEmpty(entry.Note))
            {
                Label note = WrapLabel(L(entry.Note), 9f, true);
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
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Margin = new Padding(Draw.SI(10), 0, 0, 0),
                Padding = new Padding(0),
                BackColor = Color.Transparent
            };
            PortableAppsCatalog.Entry captured = entry;
            if (entry.Kind == PortableAppsCatalog.Kind.Bundled)
            {
                bool available = PortableAppsCatalog.BundledAvailable(entry);
                FluentButton copy = PanelUi.Button(
                    available ? L("Copy to Destination") : L("Bundled files missing"),
                    190, ButtonKind.Primary,
                    () => CopyOne(captured));
                copy.Enabled = available;
                if (!available)
                    Hover(copy,
                        "The portable_apps folder next to the app is missing. Re-extract the full release ZIP.",
                        "Thiếu thư mục portable_apps cạnh app. Hãy giải nén lại toàn bộ ZIP phát hành.");
                actions.Controls.Add(copy);
            }
            else if (PortableAppsCatalog.IsDownloadable(entry))
            {
                actions.Controls.Add(PanelUi.Button(
                    L("Download & Copy"), 190, ButtonKind.Primary,
                    () => CopyOne(captured)));
            }
            else if (!string.IsNullOrEmpty(entry.SettingsUri))
            {
                actions.Controls.Add(PanelUi.Button(
                    L("Open Windows Settings"), 190, ButtonKind.Primary,
                    () => SafeOpen(() => PortableAppsCatalog.OpenSettings(captured))));
            }
            actions.Controls.Add(PanelUi.Button(
                L("Official Page"), 190, ButtonKind.Standard,
                () => SafeOpen(() => PortableAppsCatalog.OpenOfficialPage(captured))));
            layout.Controls.Add(actions, 1, 0);

            card.Controls.Add(layout);
            // Wrap text to the real card width (minus the action column)
            // at any window size / DPI instead of a fixed cap that could
            // run under the buttons on narrow windows.
            card.Resize += (s, e) =>
            {
                int w = Math.Max(Draw.SI(220),
                    Math.Min(Draw.SI(900), card.Width - Draw.SI(250)));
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
            { text = L("Bundled"); fore = p.Success; }
            else if (entry.Kind == PortableAppsCatalog.Kind.Guide)
            { text = L("Guide"); fore = p.Warning; }
            else
            { text = L("Download"); fore = p.Info; }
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
            label.MaximumSize = new Size(Draw.SI(760), 0);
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
        }

        Control BuildAboutTab()
        {
            _aboutBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                WordWrap = true,
                BorderStyle = BorderStyle.None,
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Text = AboutText()
            };
            return _aboutBox;
        }

        static string AboutText()
        {
            if (Cn) return AboutZh;
            if (Vn) return AboutVi;
            return AboutEn;
        }

        const string AboutEn =
            "PORTABLE APPS - ABOUT\r\n\r\n" +
            "WHAT EACH PART DOES\r\n" +
            "- Catalog: a compact list of essentials for a fresh machine. Bundled = already inside this ZIP (portable_apps folder), copies offline. Download = fetched on demand only from the pinned official source, SHA-256 verified, then copied to the folder you chose. Guide = built into Windows/macOS, nothing to download. The Mac group is for copying to a folder/USB to use on a Mac; Windows cannot run Mac files.\r\n" +
            "- UniKey (Windows, bundled): Vietnamese Telex/VNI/VIQR input, portable, no installation. On a Mac there is no official UniKey app - its input core is built into macOS Vietnamese input (System Settings > Keyboard > Input Sources > Vietnamese).\r\n" +
            "- EVKey (Windows + Mac, download): Vietnamese input with per-app exclusion; the Mac build needs Accessibility permission. It is not bundled because the project publishes no license file, so redistribution rights are unclear - downloading from the author is the clean route. Run only one Vietnamese input method at a time; two at once fight over keystrokes.\r\n" +
            "- 7-Zip (Windows bundled installer; Mac console link): creates 7z/ZIP (AES-256 optional), extracts RAR/ISO/TAR and more. macOS has no official graphical 7-Zip, only a Terminal build.\r\n" +
            "- Chinese input: Microsoft Pinyin (Windows) and macOS Pinyin are built in, lightest and most common - add them in system settings, switch with Win+Space / Control+Space. Rime (Weasel on Windows, Squirrel on Mac) is the optional customizable schema-based alternative; it needs installation and configuration.\r\n" +
            "- UltraViewer (link only): Windows remote support. It is never bundled or downloaded by this app.\r\n\r\n" +
            "SAFETY, IN PLAIN WORDS\r\n" +
            "- SHA-256 is a fingerprint of a file: change one byte and the fingerprint changes completely (FIPS 180-4). Every download here is compared with the pinned official fingerprint; on mismatch the file is deleted and nothing is copied. A matching fingerprint proves you got the exact official file - it does not by itself prove software is safe, which is why the source must also be official.\r\n" +
            "- A digital signature (Authenticode) proves who published a Windows program. UniKey releases are signed; packaging verifies the signature and the ZIP hash before bundling.\r\n" +
            "- Fake download sites are the main malware route for UniKey/EVKey/7-Zip: only unikey.org, the EVKey author's GitHub, 7-zip.org / official GitHub, rime.im / rime GitHub and ultraviewer.net are used here. Check the address bar spelling.\r\n" +
            "- Remote access: anyone with an UltraViewer ID + password can control the PC. Never install it or share the password because a stranger asked by phone/email; close it after the session.\r\n" +
            "- Nothing here runs automatically, and existing files in the destination are never overwritten - a numbered copy is created.\r\n\r\n" +
            "LICENSES AND STANDARDS\r\n" +
            "- UniKey: free, input core under GPL, bundled unmodified with notice. 7-Zip: LGPL-2.1 or later, unRAR part under its own restriction, bundled unmodified with notice. Rime Weasel/Squirrel: GPL-3.0, librime BSD-3-Clause. EVKey: free, no license file published - download only. UltraViewer: free/paid plans, no redistribution - link only. Microsoft Pinyin / macOS input: operating-system components.\r\n" +
            "- Versions, sources, SHA-256 hashes and licenses are pinned in portable_apps/manifest.json inside the ZIP. SHA-256: FIPS 180-4. ZIP: APPNOTE (PKWARE). 7z format and AES-256 encryption are documented by the 7-Zip project.";

        const string AboutVi =
            "PORTABLE APPS - GIỚI THIỆU\r\n\r\n" +
            "TỪNG PHẦN LÀM GÌ\r\n" +
            "- Danh mục: bộ thiết yếu gọn cho máy mới. Kèm sẵn = đã có trong ZIP này (thư mục portable_apps), copy không cần mạng. Tải khi cần = chỉ tải từ nguồn chính thức đã ghim, kiểm SHA-256 rồi copy vào thư mục bạn chọn. Hướng dẫn = có sẵn trong Windows/macOS, không tải gì. Nhóm Mac để copy sang thư mục/USB dùng trên Mac; Windows không chạy được file Mac.\r\n" +
            "- UniKey (Windows, kèm sẵn): gõ tiếng Việt Telex/VNI/VIQR, portable, không cần cài. Trên Mac không có app UniKey chính thức - nhân UniKey đã tích hợp sẵn trong bộ gõ tiếng Việt của macOS (System Settings > Keyboard > Input Sources > Vietnamese).\r\n" +
            "- EVKey (Windows + Mac, tải khi cần): gõ tiếng Việt, loại trừ theo từng app; bản Mac cần quyền Accessibility. Không kèm sẵn vì dự án không công bố file giấy phép, quyền phân phối lại chưa rõ - tải từ tác giả là sạch nhất. Chỉ chạy một bộ gõ tiếng Việt tại một thời điểm; hai bộ cùng lúc sẽ tranh phím.\r\n" +
            "- 7-Zip (Windows kèm installer; Mac link bản console): tạo 7z/ZIP (tùy chọn AES-256), giải nén RAR/ISO/TAR... macOS không có 7-Zip giao diện chính thức, chỉ có bản Terminal.\r\n" +
            "- Gõ tiếng Hoa: Microsoft Pinyin (Windows) và Pinyin của macOS có sẵn, nhẹ và phổ biến nhất - bật trong cài đặt hệ thống, chuyển bằng Win+Space / Control+Space. Rime (Weasel trên Windows, Squirrel trên Mac) là lựa chọn tùy biến theo schema; cần cài đặt và cấu hình.\r\n" +
            "- UltraViewer (chỉ để link): hỗ trợ từ xa trên Windows. App này không bao giờ đóng gói hay tự tải nó.\r\n\r\n" +
            "AN TOÀN, NÓI DỄ HIỂU\r\n" +
            "- SHA-256 là vân tay của file: đổi một byte là vân tay đổi hoàn toàn (FIPS 180-4). Mọi file tải ở đây đều so với vân tay chính thức đã ghim; không khớp thì xóa file, không copy gì. Vân tay khớp chứng minh bạn nhận đúng file chính thức - tự nó không chứng minh phần mềm an toàn, nên nguồn cũng phải chính thức.\r\n" +
            "- Chữ ký số (Authenticode) chứng minh ai phát hành chương trình Windows. UniKey có ký số; khi đóng gói, chữ ký và hash ZIP được kiểm trước khi kèm sẵn.\r\n" +
            "- Trang tải giả là đường malware chính với UniKey/EVKey/7-Zip: ở đây chỉ dùng unikey.org, GitHub của tác giả EVKey, 7-zip.org / GitHub chính thức, rime.im / GitHub rime và ultraviewer.net. Hãy kiểm tra chính tả thanh địa chỉ.\r\n" +
            "- Điều khiển từ xa: ai có ID + mật khẩu UltraViewer đều điều khiển được máy. Không bao giờ cài hay gửi mật khẩu vì người lạ yêu cầu qua điện thoại/email; đóng lại sau phiên hỗ trợ.\r\n" +
            "- Không có gì ở đây tự chạy, và file cũ ở thư mục đích không bị ghi đè - bản sao đánh số sẽ được tạo.\r\n\r\n" +
            "GIẤY PHÉP VÀ CHUẨN\r\n" +
            "- UniKey: miễn phí, nhân gõ GPL, kèm nguyên bản kèm thông báo. 7-Zip: LGPL-2.1 trở lên, phần unRAR có hạn chế riêng, kèm nguyên bản kèm thông báo. Rime Weasel/Squirrel: GPL-3.0, librime BSD-3-Clause. EVKey: miễn phí, không công bố file giấy phép - chỉ tải. UltraViewer: miễn phí/trả phí, không phân phối lại - chỉ để link. Microsoft Pinyin / bộ gõ macOS: thành phần hệ điều hành.\r\n" +
            "- Phiên bản, nguồn, hash SHA-256 và giấy phép được ghim trong portable_apps/manifest.json trong ZIP. SHA-256: FIPS 180-4. ZIP: APPNOTE (PKWARE). Định dạng 7z và mã hóa AES-256 do dự án 7-Zip tài liệu hóa.";

        const string AboutZh =
            "便携应用 - 关于\r\n\r\n" +
            "各部分功能\r\n" +
            "- 目录：新机器必备的精简清单。已捆绑 = 已在本 ZIP 内（portable_apps 文件夹），离线复制。下载 = 仅从固定的官方来源按需下载，SHA-256 验证后复制到您选择的文件夹。指南 = Windows/macOS 内置，无需下载。Mac 组用于复制到文件夹/USB 在 Mac 上使用；Windows 无法运行 Mac 文件。\r\n" +
            "- UniKey（Windows，已捆绑）：越南语 Telex/VNI/VIQR 输入，便携免安装。Mac 上没有官方 UniKey 应用 - 其输入核心已内置于 macOS 越南语输入（系统设置 > 键盘 > 输入法 > 越南语）。\r\n" +
            "- EVKey（Windows + Mac，下载）：越南语输入，支持按应用排除；Mac 版需要辅助功能权限。因项目未发布许可证文件、分发权利不明确，故不捆绑 - 从作者处下载最干净。同一时间只运行一个越南语输入法；两个同时运行会争抢按键。\r\n" +
            "- 7-Zip（Windows 捆绑安装程序；Mac 控制台链接）：创建 7z/ZIP（可选 AES-256），解压 RAR/ISO/TAR 等。macOS 没有官方图形版 7-Zip，只有终端版。\r\n" +
            "- 中文输入：Microsoft 拼音（Windows）和 macOS 拼音均为系统内置，最轻量、最常用 - 在系统设置中添加，用 Win+Space / Control+Space 切换。Rime（Windows 上 Weasel、Mac 上 Squirrel）是可选的可定制方案式替代，需要安装和配置。\r\n" +
            "- UltraViewer（仅链接）：Windows 远程支持。本应用永不捆绑或下载它。\r\n\r\n" +
            "安全通俗说明\r\n" +
            "- SHA-256 是文件的指纹：改动一个字节，指纹完全改变（FIPS 180-4）。此处每次下载都与固定的官方指纹比较；不匹配则删除文件、不复制任何内容。指纹匹配证明您拿到的是确切的官方文件 - 它本身不证明软件安全，因此来源也必须是官方的。\r\n" +
            "- 数字签名（Authenticode）证明 Windows 程序的发布者。UniKey 发布版已签名；打包时在捆绑前验证签名和 ZIP 哈希。\r\n" +
            "- 假冒下载站是 UniKey/EVKey/7-Zip 的主要恶意软件渠道：此处仅使用 unikey.org、EVKey 作者的 GitHub、7-zip.org / 官方 GitHub、rime.im / rime GitHub 和 ultraviewer.net。请核对地址栏拼写。\r\n" +
            "- 远程访问：任何拥有 UltraViewer ID + 密码的人都能控制电脑。切勿因陌生人电话/邮件要求而安装或分享密码；会话后关闭它。\r\n" +
            "- 此处没有任何东西会自动运行，目标文件夹中的现有文件永不被覆盖 - 会创建带编号的副本。\r\n\r\n" +
            "许可证与标准\r\n" +
            "- UniKey：免费，输入核心为 GPL，原样捆绑并附声明。7-Zip：LGPL-2.1 或更高，unRAR 部分有其自身限制，原样捆绑并附声明。Rime Weasel/Squirrel：GPL-3.0，librime BSD-3-Clause。EVKey：免费，未发布许可证文件 - 仅下载。UltraViewer：免费/付费计划，不可再分发 - 仅链接。Microsoft 拼音 / macOS 输入：操作系统组件。\r\n" +
            "- 版本、来源、SHA-256 哈希和许可证固定在 ZIP 内的 portable_apps/manifest.json 中。SHA-256：FIPS 180-4。ZIP：APPNOTE (PKWARE)。7z 格式和 AES-256 加密由 7-Zip 项目记录。";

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
                _status.Text = L("Tick at least one item first, or use a card's own button.");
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
                _status.Text = L("Choose a destination folder first.");
                return;
            }
            _busy = true;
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
                _copyBtn.Enabled = true;
                _cancelBtn.Enabled = false;
                if (_cts != null) { _cts.Dispose(); _cts = null; }
            }
        }

        public void RefreshLanguage()
        {
            if (_catalogPage != null) _catalogPage.Text = L("Catalog");
            if (_aboutPage != null) _aboutPage.Text = L("About");
            if (_aboutBox != null) _aboutBox.Text = AboutText();
            // Rebuild cards so every description/note follows the new
            // language; keep ticks, search and destination untouched.
            HashSet<string> ticked = new HashSet<string>();
            foreach (KeyValuePair<string, CheckBox> kv in _checks)
                if (kv.Value.Checked) ticked.Add(kv.Key);
            if (_cardTable != null)
            {
                BuildCards();
                foreach (string id in ticked)
                {
                    CheckBox check;
                    if (_checks.TryGetValue(id, out check)) check.Checked = true;
                }
            }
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
                using (Pen stroke = new Pen(p.Stroke))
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
