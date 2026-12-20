using System;
using System.Drawing;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Keyboard shortcuts help (Ctrl+/ or the Ctrl+K quick search):
    /// a display-only, searchable list of the shortcuts that actually
    /// exist in the app. Every entry below maps to a real handler -
    /// MainForm.ProcessCmdKey (Ctrl+K, Ctrl+/), CommandPaletteForm,
    /// ScreenshotHelper's opt-in global hotkey, the region-capture
    /// overlay, and the per-control KeyDown handlers (sidebar, search
    /// boxes, lists). Standard Windows text-editing keys are not
    /// listed because the app does not define them. Nothing here
    /// changes any setting.
    /// </summary>
    internal sealed class ShortcutsHelpForm : Form {
        sealed class Entry {
            internal string Group;
            internal string Keys;
            internal string Action;
        }

        static Entry E(string group, string keys, string action)
        {
            return new Entry { Group = group, Keys = keys, Action = action };
        }

        // Group and action strings are the English I18n keys; the
        // Vietnamese and Simplified Chinese text lives in I18n.cs.
        static readonly Entry[] All = new[] {
            E("Shortcuts help: everywhere in the app", "Ctrl + K",
                "Shortcuts help: open quick search to jump to a workspace or tool"),
            E("Shortcuts help: everywhere in the app", "Ctrl + /",
                "Shortcuts help: open this keyboard shortcuts help"),

            E("Shortcuts help: in quick search (Ctrl + K)", "Type",
                "Shortcuts help: filter the workspace and tool list"),
            E("Shortcuts help: in quick search (Ctrl + K)", "Up / Down",
                "Shortcuts help: move the selection in quick search"),
            E("Shortcuts help: in quick search (Ctrl + K)", "Enter",
                "Shortcuts help: open the selected workspace or tool"),
            E("Shortcuts help: in quick search (Ctrl + K)", "Esc",
                "Shortcuts help: close quick search without opening anything"),

            E("Shortcuts help: screenshot / capture", "Ctrl + Shift + S",
                "Shortcuts help: start a screenshot - only when the opt-in global hotkey is on and this combination is chosen (Utilities, Screenshot / Capture)"),
            E("Shortcuts help: screenshot / capture", "Ctrl + Alt + S",
                "Shortcuts help: start a screenshot - only when the opt-in global hotkey is on and this combination is chosen (Utilities, Screenshot / Capture)"),
            E("Shortcuts help: screenshot / capture", "Ctrl + Shift + P",
                "Shortcuts help: start a screenshot - only when the opt-in global hotkey is on and this combination is chosen (Utilities, Screenshot / Capture)"),
            E("Shortcuts help: screenshot / capture", "Ctrl + Alt + P",
                "Shortcuts help: start a screenshot - only when the opt-in global hotkey is on and this combination is chosen (Utilities, Screenshot / Capture)"),
            E("Shortcuts help: screenshot / capture", "Enter",
                "Shortcuts help: confirm the selected capture region"),
            E("Shortcuts help: screenshot / capture", "Esc",
                "Shortcuts help: cancel region capture"),

            E("Shortcuts help: lists and search boxes", "Esc",
                "Shortcuts help: clear the search text (Apps, Hosts, Fonts and Startup search boxes)"),
            E("Shortcuts help: lists and search boxes", "Enter",
                "Shortcuts help: run the search or confirm the input in many search and input boxes"),
            E("Shortcuts help: lists and search boxes", "Delete",
                "Shortcuts help: remove the selected item in lists that support it (Hosts entries, Disk Activity exclusions, Integrator lists, Startup cards)"),
            E("Shortcuts help: lists and search boxes", "Ctrl + A",
                "Shortcuts help: select all Hosts entries, or tick every File Handles process"),
            E("Shortcuts help: lists and search boxes", "Space",
                "Shortcuts help: tick or untick the focused item (Winget packages, File Handles processes, Startup cards)"),

            E("Shortcuts help: navigation", "Up / Down",
                "Shortcuts help: switch workspace when the sidebar has focus"),
            E("Shortcuts help: navigation", "Up / Down / Home / End / Page Up / Page Down",
                "Shortcuts help: move in the Disk Activity list"),
            E("Shortcuts help: navigation", "Enter",
                "Shortcuts help: open the selected Disk Activity row"),
            E("Shortcuts help: navigation", "Menu key",
                "Shortcuts help: open the context menu for the selected Disk Activity row"),
            E("Shortcuts help: navigation", "Arrow keys / Space / Enter",
                "Shortcuts help: choose a preset in Options when the preset picker has focus"),
        };

        readonly TextBox _search;
        readonly DataGridView _list;
        readonly Label _empty;

        internal ShortcutsHelpForm()
        {
            Text = I18n.T("Keyboard shortcuts");
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            Width = Draw.SI(700);
            Height = Draw.SI(580);
            MinimumSize = new Size(Draw.SI(480), Draw.SI(360));
            Padding = new Padding(Draw.SI(14));
            Palette p = ThemeManager.Current;
            BackColor = p.Layer1;
            KeyPreview = true;

            Label title = new Label {
                Dock = DockStyle.Top,
                Height = Draw.SI(30),
                Font = Typography.Get(14f, Typography.Weight.Semibold),
                ForeColor = p.TextPrimary,
                Text = I18n.T("Keyboard shortcuts")
            };

            Label intro = new Label {
                Dock = DockStyle.Top,
                Height = Draw.SI(42),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                ForeColor = p.TextSecondary,
                Text = StripPrefix(I18n.T("Shortcuts help: only shortcuts that exist in this app are listed. This screen only displays them - it changes nothing."))
            };

            _search = new TextBox {
                Dock = DockStyle.Top,
                Height = Draw.SI(34),
                Font = Typography.Get(11f, Typography.Weight.Regular),
                BackColor = p.InputFill,
                ForeColor = p.TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                AccessibleName = StripPrefix(I18n.T("Shortcuts help: search shortcuts"))
            };
            _search.TextChanged += (s, e) => Refill();

            // A wrapping grid, not a ListView: long Vietnamese and
            // Chinese action text wraps to the next line instead of
            // clipping at the column edge at any DPI.
            _list = new DataGridView {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AllowUserToResizeColumns = false,
                RowHeadersVisible = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
                BackgroundColor = p.Layer1,
                GridColor = p.Stroke,
                BorderStyle = BorderStyle.None,
                Font = Typography.Get(10.5f, Typography.Weight.Regular)
            };
            _list.DefaultCellStyle.BackColor = p.Layer1;
            _list.DefaultCellStyle.ForeColor = p.TextPrimary;
            _list.DefaultCellStyle.SelectionBackColor = p.Layer1Hover;
            _list.DefaultCellStyle.SelectionForeColor = p.TextPrimary;
            _list.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            _list.DefaultCellStyle.Padding = new Padding(Draw.SI(6), Draw.SI(4), Draw.SI(6), Draw.SI(4));
            _list.ColumnHeadersDefaultCellStyle.BackColor = p.Layer1;
            _list.ColumnHeadersDefaultCellStyle.ForeColor = p.TextSecondary;
            _list.ColumnHeadersDefaultCellStyle.Font =
                Typography.Get(10f, Typography.Weight.Semibold);
            _list.EnableHeadersVisualStyles = false;
            DataGridViewTextBoxColumn keysColumn = new DataGridViewTextBoxColumn {
                HeaderText = StripPrefix(I18n.T("Shortcuts help: shortcut")),
                FillWeight = 32f,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            DataGridViewTextBoxColumn actionColumn = new DataGridViewTextBoxColumn {
                HeaderText = StripPrefix(I18n.T("Shortcuts help: what it does")),
                FillWeight = 68f,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            _list.Columns.Add(keysColumn);
            _list.Columns.Add(actionColumn);
            _list.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            _empty = new Label {
                Dock = DockStyle.Top,
                Height = Draw.SI(28),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                ForeColor = p.TextSecondary,
                Text = StripPrefix(I18n.T("Shortcuts help: no shortcut matches your search.")),
                Visible = false
            };

            FlowLayoutPanel bottom = new FlowLayoutPanel {
                Dock = DockStyle.Bottom,
                Height = Draw.SI(48),
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Padding = new Padding(0, Draw.SI(8), 0, 0)
            };
            FluentButton close = PanelUi.Button(I18n.T("Close"), 140,
                ButtonKind.Standard, () => Close());
            bottom.Controls.Add(close);
            CancelButton = close;

            Controls.Add(_list);
            Controls.Add(_empty);
            Controls.Add(_search);
            Controls.Add(intro);
            Controls.Add(title);
            Controls.Add(bottom);
            Refill();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _search.Focus();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; }
            base.OnKeyDown(e);
        }

        void Refill()
        {
            string q = CommandPaletteForm.Normalize(_search.Text);
            Palette p = ThemeManager.Current;
            _list.Rows.Clear();
            string lastGroup = null;
            int shown = 0;
            foreach (Entry entry in All)
            {
                string group = StripPrefix(I18n.T(entry.Group));
                string action = StripPrefix(I18n.T(entry.Action));
                // Search the keys, the shown text and the English
                // source, diacritics optional, so "phim" and
                // "screenshot" both find their rows in any language.
                string hay = CommandPaletteForm.Normalize(
                    entry.Keys + " " + group + " " + action + " " +
                    entry.Group + " " + entry.Action);
                bool match = q.Length == 0;
                if (!match)
                {
                    match = true;
                    foreach (string word in q.Split(
                        new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                        if (hay.IndexOf(word, StringComparison.Ordinal) < 0)
                        { match = false; break; }
                }
                if (!match) continue;
                if (group != lastGroup)
                {
                    lastGroup = group;
                    int header = _list.Rows.Add(group, string.Empty);
                    DataGridViewRow headerRow = _list.Rows[header];
                    headerRow.DefaultCellStyle.BackColor = p.Layer1Hover;
                    headerRow.DefaultCellStyle.ForeColor = p.TextPrimary;
                    headerRow.DefaultCellStyle.SelectionBackColor = p.Layer1Hover;
                    headerRow.DefaultCellStyle.Font =
                        Typography.Get(10.5f, Typography.Weight.Semibold);
                }
                _list.Rows.Add(entry.Keys, action);
                shown++;
            }
            _list.ClearSelection();
            _empty.Visible = shown == 0;
        }

        // I18n keys carry a unique "Shortcuts help: " prefix so they
        // cannot collide with other features' strings; the prefix is
        // never shown. Translated text has no prefix to strip.
        static string StripPrefix(string text)
        {
            const string prefix = "Shortcuts help: ";
            if (text != null && text.StartsWith(prefix, StringComparison.Ordinal))
                return Capitalize(text.Substring(prefix.Length));
            return text;
        }

        static string Capitalize(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            return char.ToUpperInvariant(text[0]) + text.Substring(1);
        }
    }
}
