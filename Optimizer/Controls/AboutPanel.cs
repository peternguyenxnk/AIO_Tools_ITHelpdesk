using System;
using System.Drawing;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>Scrollable About view for one workspace: explains every
    /// sub-tab/feature plus the underlying theory and standards, in the
    /// current UI language (EN/VI/zh-Hans; other UI languages fall back
    /// to English, matching the panel-string policy). Search finds and
    /// selects matches inside the text. Read-only; re-renders when shown
    /// so a language or theme switch is picked up.</summary>
    internal sealed class AboutPanel : UserControl {
        readonly AboutSection[] _sections;
        readonly TextBox _search;
        readonly Button _findButton;
        readonly RichTextBox _body;
        string _renderedLanguage;
        int _searchFrom;

        internal AboutPanel(AboutSection[] sections)
        {
            _sections = sections ?? new AboutSection[0];
            Dock = DockStyle.Fill;
            Margin = new Padding(0);

            var top = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                Margin = new Padding(0),
                Padding = new Padding(Draw.SI(12), Draw.SI(10), Draw.SI(12), Draw.SI(4))
            };
            _search = new TextBox
            {
                Width = Draw.SI(260),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(4))
            };
            _search.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { FindNext(); e.SuppressKeyPress = true; }
            };
            _search.TextChanged += (s, e) => { _searchFrom = 0; };
            _findButton = new Button
            {
                AutoSize = true,
                Font = Typography.Get(10f, Typography.Weight.Semibold),
                Margin = new Padding(0, 0, 0, Draw.SI(4)),
                Padding = new Padding(Draw.SI(10), Draw.SI(3), Draw.SI(10), Draw.SI(3))
            };
            _findButton.Click += (s, e) => FindNext();
            top.Controls.Add(_search);
            top.Controls.Add(_findButton);

            _body = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                WordWrap = true,
                BorderStyle = BorderStyle.None,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                DetectUrls = false,
                Font = Typography.Get(10.5f, Typography.Weight.Regular),
                Margin = new Padding(0)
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
            _findButton.Text = AboutContent.Pick("Find next", "Tìm tiếp", "查找下一个");
            TabPage hostPage = Parent as TabPage;
            if (hostPage != null)
                hostPage.Text = AboutContent.Pick("About", "Giới thiệu", "关于");
            SetCue(_search, AboutContent.Pick(
                "Search this About page...", "Tìm trong trang About này...", "在此说明页中搜索..."));
            if (_renderedLanguage == lang && _body.TextLength > 0) return;
            _renderedLanguage = lang;
            _searchFrom = 0;

            _body.SuspendLayout();
            try
            {
                _body.Clear();
                foreach (AboutSection section in _sections)
                {
                    Append(section.Title + "\n",
                        Typography.Get(13f, Typography.Weight.Display), palette.AccentText);
                    Append(section.Body.Trim() + "\n\n",
                        Typography.Get(10.5f, Typography.Weight.Regular), palette.TextPrimary);
                }
                _body.SelectionStart = 0;
                _body.SelectionLength = 0;
                _body.ScrollToCaret();
            }
            finally { _body.ResumeLayout(); }
        }

        void Append(string text, Font font, Color color)
        {
            _body.SelectionStart = _body.TextLength;
            _body.SelectionLength = 0;
            _body.SelectionFont = font;
            _body.SelectionColor = color;
            _body.AppendText(text);
        }

        void FindNext()
        {
            string needle = (_search.Text ?? string.Empty).Trim();
            if (needle.Length == 0 || _body.TextLength == 0) return;
            int at = _body.Text.IndexOf(needle, Math.Min(_searchFrom, _body.TextLength),
                StringComparison.CurrentCultureIgnoreCase);
            if (at < 0 && _searchFrom > 0)
                at = _body.Text.IndexOf(needle, 0, StringComparison.CurrentCultureIgnoreCase);
            if (at < 0) { _searchFrom = 0; return; }
            _body.Focus();
            _body.SelectionStart = at;
            _body.SelectionLength = needle.Length;
            _body.ScrollToCaret();
            _searchFrom = at + needle.Length;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll",
            CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        static void SetCue(TextBox box, string text)
        {
            box.Tag = text;
            if (box.IsHandleCreated)
                SendMessage(box.Handle, 0x1501 /* EM_SETCUEBANNER */, (IntPtr)1, text);
        }
    }
}
