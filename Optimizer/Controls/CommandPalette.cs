using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Ctrl+K quick search: a small overlay listing every workspace
    /// plus key tools, filtered as the user types (English and
    /// Vietnamese keywords, diacritics optional). Enter or click jumps
    /// through the existing tab navigation; Esc closes. Entries are
    /// built by MainForm from the tabs that actually exist, so the
    /// Advanced workspace only appears in /unsafe mode.
    /// </summary>
    internal sealed class CommandPaletteEntry {
        internal string Title;
        internal string Detail;
        internal string Keywords;
        internal Action Go;
    }

    internal sealed class CommandPaletteForm : Form {
        // Deep links into pages that now live inside a combined host
        // tab (Utilities & Files / Apps). MainForm registers host+inner
        // navigation here; Choose() prefers it over a stale entry
        // action that still points at the inner page directly.
        static readonly List<KeyValuePair<string, Action>> DeepLinks =
            new List<KeyValuePair<string, Action>>();

        internal static void RegisterDeepLink(string key, Action go)
        {
            if (string.IsNullOrEmpty(key) || go == null) return;
            string normalized = Normalize(key);
            if (normalized.Length == 0) return;
            for (int i = DeepLinks.Count - 1; i >= 0; i--)
                if (DeepLinks[i].Key == normalized) DeepLinks.RemoveAt(i);
            DeepLinks.Add(new KeyValuePair<string, Action>(normalized, go));
        }

        static Action DeepLinkFor(CommandPaletteEntry entry)
        {
            string title = Normalize(entry.Title);
            string hay = Normalize(entry.Title + " " + entry.Keywords);
            Action best = null;
            int bestLength = 0;
            foreach (KeyValuePair<string, Action> link in DeepLinks)
            {
                bool exact = link.Key == title;
                // Short keys ("apps") only match an exact title, so a
                // host entry is never hijacked by an inner page.
                bool contained = link.Key.Length >= 8 &&
                    hay.IndexOf(link.Key, StringComparison.Ordinal) >= 0;
                if ((exact || contained) && link.Key.Length > bestLength)
                {
                    best = link.Value;
                    bestLength = link.Key.Length;
                }
            }
            return best;
        }

        readonly List<CommandPaletteEntry> _all;
        readonly List<CommandPaletteEntry> _shown = new List<CommandPaletteEntry>();
        readonly TextBox _search;
        readonly ListBox _list;

        internal CommandPaletteForm(List<CommandPaletteEntry> entries)
        {
            _all = entries ?? new List<CommandPaletteEntry>();
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Width = Draw.SI(560);
            Height = Draw.SI(420);
            Padding = new Padding(Draw.SI(12));
            Palette p = ThemeManager.Current;
            BackColor = p.Layer1;

            _search = new TextBox {
                Dock = DockStyle.Top,
                Height = Draw.SI(34),
                Font = Typography.Get(12f, Typography.Weight.Regular),
                BackColor = p.InputFill,
                ForeColor = p.TextPrimary,
                BorderStyle = BorderStyle.FixedSingle
            };
            _search.TextChanged += (s, e) => Refill();
            _search.KeyDown += SearchKeyDown;

            _list = new ListBox {
                Dock = DockStyle.Fill,
                Font = Typography.Get(10.5f, Typography.Weight.Regular),
                BackColor = p.Layer1,
                ForeColor = p.TextPrimary,
                BorderStyle = BorderStyle.None,
                IntegralHeight = false,
                HorizontalScrollbar = true,
                ItemHeight = Draw.SI(30)
            };
            _list.DoubleClick += (s, e) => Choose();
            _list.KeyDown += SearchKeyDown;

            Label hint = new Label {
                Dock = DockStyle.Bottom,
                Height = Draw.SI(24),
                Font = Typography.Get(9f, Typography.Weight.Regular),
                ForeColor = p.TextSecondary,
                Text = I18n.T("Type to filter - Up/Down to move - Enter to open - Esc to close")
            };

            Controls.Add(_list);
            Controls.Add(hint);
            Controls.Add(_search);
            Refill();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _search.Focus();
        }

        void SearchKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter) { Choose(); e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Down) { MoveSelection(1); e.Handled = true; }
            else if (e.KeyCode == Keys.Up) { MoveSelection(-1); e.Handled = true; }
        }

        void MoveSelection(int delta)
        {
            if (_list.Items.Count == 0) return;
            int next = _list.SelectedIndex + delta;
            if (next < 0) next = 0;
            if (next >= _list.Items.Count) next = _list.Items.Count - 1;
            _list.SelectedIndex = next;
        }

        void Choose()
        {
            int i = _list.SelectedIndex;
            if (i < 0 || i >= _shown.Count) return;
            Action go = DeepLinkFor(_shown[i]) ?? _shown[i].Go;
            Close();
            // A stale entry (page moved into a combined host) must
            // never crash the palette.
            try { if (go != null) go(); } catch { }
        }

        void Refill()
        {
            string q = Normalize(_search.Text);
            _shown.Clear();
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (CommandPaletteEntry entry in _all)
            {
                string hay = Normalize(entry.Title + " " + entry.Detail + " " + entry.Keywords);
                bool match = q.Length == 0;
                if (!match)
                {
                    match = true;
                    foreach (string word in q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                        if (hay.IndexOf(word, StringComparison.Ordinal) < 0) { match = false; break; }
                }
                if (!match) continue;
                _shown.Add(entry);
                _list.Items.Add(string.IsNullOrEmpty(entry.Detail)
                    ? entry.Title
                    : entry.Title + "   -   " + entry.Detail);
            }
            if (_list.Items.Count > 0) _list.SelectedIndex = 0;
            _list.EndUpdate();
        }

        // Lowercase + strip diacritics so "xoa" finds "Xóa" and
        // "mang" finds "Mạng".
        internal static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string decomposed = text.ToLowerInvariant().Normalize(NormalizationForm.FormD);
            StringBuilder sb = new StringBuilder(decomposed.Length);
            foreach (char c in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                sb.Append(c == 'đ' ? 'd' : c);
            }
            return sb.ToString();
        }
    }
}
