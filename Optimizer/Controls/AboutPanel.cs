using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>Scrollable About view for one workspace: explains every
    /// sub-tab/feature plus the underlying theory and standards, in the
    /// current UI language (EN/VI/zh-Hans; other UI languages fall back
    /// to English, matching the panel-string policy). Search shows a
    /// live match count; Enter finds the next match, Shift+Enter the
    /// previous one, Esc (or Clear) resets it. Full http(s) URLs in
    /// the text render underlined and open in the default browser on
    /// click, with the address itself kept visible. Read-only;
    /// re-renders when shown so a language or theme switch is picked
    /// up. This is the shared renderer for every About tab, so polish
    /// and reference sections added here benefit all workspaces.</summary>
    internal sealed class AboutPanel : UserControl {
        sealed class LinkRange {
            internal int Start;
            internal int Length;
            internal string Url;
        }

        static readonly Regex UrlPattern = new Regex(
            @"https?://[^\s<>""']+", RegexOptions.IgnoreCase);

        readonly AboutSection[] _sections;
        readonly TextBox _search;
        readonly Label _hint;
        readonly Label _count;
        readonly Button _clearButton;
        readonly Button _findButton;
        readonly RichTextBox _body;
        readonly List<LinkRange> _links = new List<LinkRange>();
        string _renderedLanguage;
        string _cueText;
        int _searchFrom;
        int _currentMatch;

        internal AboutPanel(AboutSection[] sections)
        {
            // CIS reference links ride along for any About content
            // that discusses CIS, whoever built the sections.
            _sections = AboutReferences.WithCisReferences(sections)
                ?? new AboutSection[0];
            Dock = DockStyle.Fill;
            Margin = new Padding(0);

            var top = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 4,
                RowCount = 2,
                Margin = new Padding(0),
                Padding = new Padding(Draw.SI(16), Draw.SI(12), Draw.SI(16), Draw.SI(8))
            };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            top.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _hint = new Label
            {
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(0, 0, 0, Draw.SI(6))
            };
            top.Controls.Add(_hint, 0, 0);
            top.SetColumnSpan(_hint, 4);

            _search = new TextBox
            {
                Dock = DockStyle.Fill,
                Font = Typography.Get(11f, Typography.Weight.Regular),
                Margin = new Padding(0, 0, Draw.SI(8), 0)
            };
            _search.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    Find(e.Shift ? -1 : 1);
                    e.SuppressKeyPress = true;
                }
                else if (e.KeyCode == Keys.Escape && _search.TextLength > 0)
                {
                    ClearSearch();
                    e.SuppressKeyPress = true;
                }
            };
            _search.TextChanged += (s, e) =>
            {
                _searchFrom = 0;
                _currentMatch = 0;
                UpdateCount();
            };
            _search.HandleCreated += (s, e) => ApplyCue();

            _count = new Label
            {
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(4), Draw.SI(8), 0)
            };
            _clearButton = new Button
            {
                AutoSize = true,
                Enabled = false,
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, 0, Draw.SI(8), 0),
                Padding = new Padding(Draw.SI(12), Draw.SI(5), Draw.SI(12), Draw.SI(5))
            };
            _clearButton.Click += (s, e) => { ClearSearch(); _search.Focus(); };
            _findButton = new Button
            {
                AutoSize = true,
                Font = Typography.Get(10f, Typography.Weight.Semibold),
                Margin = new Padding(0),
                Padding = new Padding(Draw.SI(14), Draw.SI(5), Draw.SI(14), Draw.SI(5))
            };
            _findButton.Click += (s, e) => Find(1);
            top.Controls.Add(_search, 0, 1);
            top.Controls.Add(_count, 1, 1);
            top.Controls.Add(_clearButton, 2, 1);
            top.Controls.Add(_findButton, 3, 1);

            _body = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                WordWrap = true,
                BorderStyle = BorderStyle.None,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                DetectUrls = false, // links are rendered/clicked below
                Font = Typography.Get(11f, Typography.Weight.Regular),
                Margin = new Padding(0)
            };
            _body.HandleCreated += (s, e) => ApplyBodyInset();
            _body.Resize += (s, e) => ApplyBodyInset();
            _body.MouseMove += (s, e) =>
                _body.Cursor = LinkAt(e.Location) != null
                    ? Cursors.Hand : Cursors.IBeam;
            _body.MouseClick += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                LinkRange link = LinkAt(e.Location);
                if (link != null) OpenLink(link.Url);
            };

            Controls.Add(_body);
            Controls.Add(top);
            VisibleChanged += (s, e) => { if (Visible) Render(); };
            Render();
        }

        void Render()
        {
            string lang = AboutContent.CurrentLanguage.ToString() + "|" +
                ThemeManager.Current.WindowBg.ToArgb() + "|" +
                ThemeManager.Current.TextPrimary.ToArgb();
            Palette palette = ThemeManager.Current;
            BackColor = palette.WindowBg;
            _body.BackColor = palette.WindowBg;
            _body.ForeColor = palette.TextPrimary;
            _search.BackColor = palette.InputFill;
            _search.ForeColor = palette.TextPrimary;
            _hint.ForeColor = palette.AccentText;
            _count.ForeColor = palette.TextPrimary;
            _clearButton.ForeColor = palette.TextPrimary;
            _findButton.ForeColor = palette.TextPrimary;
            _hint.Text = AboutContent.Pick(
                "About this workspace: what each feature does, the theory behind it, and the standards it follows. Links open in your browser.",
                "Giới thiệu workspace này: từng tính năng làm gì, lý thuyết phía sau và các tiêu chuẩn liên quan. Liên kết mở trong trình duyệt của bạn.",
                "关于此工作区：每项功能的作用、背后的原理以及遵循的标准。链接将在浏览器中打开。");
            _findButton.Text = AboutContent.Pick("Find next", "Tìm tiếp", "查找下一个");
            _clearButton.Text = AboutContent.Pick("Clear", "Xóa", "清除");
            TabPage hostPage = Parent as TabPage;
            if (hostPage != null)
                hostPage.Text = AboutContent.Pick("About", "Giới thiệu", "关于");
            _cueText = AboutContent.Pick(
                "Search this About page...", "Tìm trong trang About này...", "在此说明页中搜索...");
            _search.AccessibleName = _cueText;
            ApplyCue();
            if (_renderedLanguage == lang && _body.TextLength > 0)
            {
                UpdateCount();
                return;
            }
            _renderedLanguage = lang;
            _searchFrom = 0;
            _currentMatch = 0;
            _links.Clear();

            Font titleFont = Typography.Get(14f, Typography.Weight.Display);
            Font bodyFont = Typography.Get(11f, Typography.Weight.Regular);
            Font linkFont = new Font(bodyFont, FontStyle.Underline);
            _body.SuspendLayout();
            try
            {
                _body.Clear();
                foreach (AboutSection section in _sections)
                {
                    Append(section.Title.Trim() + "\n", titleFont,
                        palette.AccentText, 0);
                    AppendBody(section.Body.Trim(), bodyFont, linkFont, palette);
                    Append("\n\n", bodyFont, palette.TextPrimary, 0);
                }
                _body.SelectionStart = 0;
                _body.SelectionLength = 0;
                _body.ScrollToCaret();
            }
            finally { _body.ResumeLayout(); }
            ApplyBodyInset();
            UpdateCount();
        }

        // Paragraph by paragraph so bullet lines get a hanging indent
        // and URLs become underlined, clickable link ranges.
        void AppendBody(string text, Font bodyFont, Font linkFont, Palette palette)
        {
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                bool bullet = line.StartsWith("- ") ||
                    line.StartsWith("• ") || line.StartsWith("* ");
                int indent = bullet ? Draw.SI(16) : 0;
                AppendWithLinks(line, bodyFont, linkFont, palette, indent);
                if (i < lines.Length - 1)
                    Append("\n", bodyFont, palette.TextPrimary, indent);
            }
        }

        void AppendWithLinks(string text, Font bodyFont, Font linkFont,
            Palette palette, int indent)
        {
            int pos = 0;
            foreach (Match match in UrlPattern.Matches(text))
            {
                string url = match.Value.TrimEnd(
                    '.', ',', ';', ':', '!', '?', ')', ']', '}');
                if (url.Length == 0) continue;
                int urlStart = match.Index;
                if (urlStart > pos)
                    Append(text.Substring(pos, urlStart - pos), bodyFont,
                        palette.TextPrimary, indent);
                _links.Add(new LinkRange
                {
                    Start = _body.TextLength,
                    Length = url.Length,
                    Url = url
                });
                Append(url, linkFont, palette.AccentText, indent);
                pos = urlStart + url.Length;
            }
            if (pos < text.Length)
                Append(text.Substring(pos), bodyFont, palette.TextPrimary, indent);
            else if (text.Length == 0)
                Append(string.Empty, bodyFont, palette.TextPrimary, indent);
        }

        void Append(string text, Font font, Color color, int indent)
        {
            _body.SelectionStart = _body.TextLength;
            _body.SelectionLength = 0;
            _body.SelectionFont = font;
            _body.SelectionColor = color;
            _body.SelectionIndent = indent;
            _body.SelectionHangingIndent = indent;
            if (text.Length > 0) _body.AppendText(text);
        }

        LinkRange LinkAt(Point point)
        {
            if (_links.Count == 0 || _body.TextLength == 0) return null;
            int at = _body.GetCharIndexFromPosition(point);
            foreach (LinkRange link in _links)
            {
                if (at < link.Start || at >= link.Start + link.Length) continue;
                // GetCharIndexFromPosition snaps to the nearest char;
                // reject clicks clearly past either end of the link.
                Point start = _body.GetPositionFromCharIndex(link.Start);
                Point end = _body.GetPositionFromCharIndex(
                    link.Start + link.Length - 1);
                if (point.Y < start.Y - Draw.SI(2) ||
                    point.Y > end.Y + _body.Font.Height)
                    return null;
                if (point.X < start.X - Draw.SI(4) && start.Y == end.Y)
                    return null;
                if (point.X > end.X + Draw.SI(24) && point.Y >= end.Y)
                    return null;
                return link;
            }
            return null;
        }

        static void OpenLink(string url)
        {
            try
            {
                Uri uri;
                if (!Uri.TryCreate(url, UriKind.Absolute, out uri)) return;
                if (uri.Scheme != Uri.UriSchemeHttp &&
                    uri.Scheme != Uri.UriSchemeHttps) return;
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri)
                {
                    UseShellExecute = true
                });
            }
            catch (Exception ex) { AppLog.Error("AboutPanel.OpenLink", ex); }
        }

        void ClearSearch()
        {
            _search.Clear();
            _searchFrom = 0;
            _currentMatch = 0;
            UpdateCount();
        }

        int CountMatches(string needle)
        {
            if (needle.Length == 0 || _body.TextLength == 0) return 0;
            int count = 0;
            int at = 0;
            string text = _body.Text;
            while ((at = text.IndexOf(needle, at,
                StringComparison.CurrentCultureIgnoreCase)) >= 0)
            {
                count++;
                at += Math.Max(1, needle.Length);
            }
            return count;
        }

        void UpdateCount()
        {
            string needle = (_search.Text ?? string.Empty).Trim();
            _clearButton.Enabled = _search.TextLength > 0;
            if (needle.Length == 0)
            {
                _count.Text = string.Format(AboutContent.Pick(
                    "{0} sections", "{0} mục", "{0} 个部分"), _sections.Length);
                return;
            }
            int total = CountMatches(needle);
            if (total == 0)
                _count.Text = AboutContent.Pick(
                    "No matches", "Không có kết quả", "无匹配项");
            else if (_currentMatch > 0)
                _count.Text = string.Format(AboutContent.Pick(
                    "{0} of {1}", "{0} / {1}", "第 {0} 项，共 {1} 项"),
                    _currentMatch, total);
            else
                _count.Text = string.Format(AboutContent.Pick(
                    "{0} matches", "{0} kết quả", "{0} 个匹配项"), total);
        }

        void Find(int direction)
        {
            string needle = (_search.Text ?? string.Empty).Trim();
            if (needle.Length == 0 || _body.TextLength == 0) return;
            string text = _body.Text;
            int at;
            if (direction >= 0)
            {
                at = text.IndexOf(needle,
                    Math.Min(_searchFrom, text.Length),
                    StringComparison.CurrentCultureIgnoreCase);
                if (at < 0 && _searchFrom > 0)
                    at = text.IndexOf(needle, 0,
                        StringComparison.CurrentCultureIgnoreCase);
            }
            else
            {
                int currentStart = _searchFrom - needle.Length;
                at = currentStart > 0
                    ? text.LastIndexOf(needle,
                        Math.Min(currentStart - 1, text.Length - 1),
                        StringComparison.CurrentCultureIgnoreCase)
                    : -1;
                if (at < 0)
                    at = text.LastIndexOf(needle,
                        StringComparison.CurrentCultureIgnoreCase);
            }
            if (at < 0)
            {
                _searchFrom = 0;
                _currentMatch = 0;
                UpdateCount();
                return;
            }
            // Which match is this, for the "n of m" count.
            _currentMatch = 0;
            int scan = 0;
            while (scan <= at)
            {
                int hit = text.IndexOf(needle, scan,
                    StringComparison.CurrentCultureIgnoreCase);
                if (hit < 0 || hit > at) break;
                _currentMatch++;
                scan = hit + Math.Max(1, needle.Length);
            }
            _body.Focus();
            _body.SelectionStart = at;
            _body.SelectionLength = needle.Length;
            _body.ScrollToCaret();
            _searchFrom = at + needle.Length;
            UpdateCount();
        }

        // RichTextBox has no Padding; inset its formatting rectangle
        // so text never touches the edges.
        void ApplyBodyInset()
        {
            if (!_body.IsHandleCreated || _body.Width <= 0) return;
            try
            {
                var rect = new Rect
                {
                    Left = Draw.SI(16),
                    Top = Draw.SI(8),
                    Right = Math.Max(Draw.SI(17), _body.Width - Draw.SI(16)),
                    Bottom = Math.Max(Draw.SI(9), _body.Height - Draw.SI(8))
                };
                SendMessage(_body.Handle, 0xB3 /* EM_SETRECT */, IntPtr.Zero, ref rect);
            }
            catch { /* inset is cosmetic; never break the panel */ }
        }

        void ApplyCue()
        {
            if (_search.IsHandleCreated && _cueText != null)
                SendMessage(_search.Handle, 0x1501 /* EM_SETCUEBANNER */,
                    (IntPtr)1, _cueText);
        }

        [System.Runtime.InteropServices.StructLayout(
            System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct Rect {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll",
            CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref Rect lParam);
    }
}
