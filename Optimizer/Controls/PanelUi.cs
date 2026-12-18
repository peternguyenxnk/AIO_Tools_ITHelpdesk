using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Shared UI factory for the Phase 2 helpdesk panels (Dashboard, YARA Scanner, Diagnostics).
    /// Keeping construction, theming and list rendering in one place means each panel file only
    /// contains its own layout + event wiring, which makes troubleshooting per-module straightforward.
    /// </summary>
    internal static class PanelUi {
        internal sealed class BufferedListView : ListView {
            public BufferedListView()
            {
                DoubleBuffered = true;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            }
        }

        internal static FluentButton Button(string text, int width, ButtonKind kind, Action onClick)
        {
            FluentButton btn = new FluentButton
            {
                Text = text,
                Kind = kind,
                Width = Draw.SI(width),
                Height = Draw.SI(34),
                Font = Typography.Get(10f, Typography.Weight.Semibold),
                Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(4))
            };
            if (onClick != null) btn.Click += (s, e) => onClick();
            return btn;
        }

        internal static Label Label(string text, float size, Typography.Weight weight, bool secondary)
        {
            // Owner feedback 2026-12-18: body text read small; lift small labels by 0.5pt centrally.
            if (size < 11f) size += 0.5f;
            return new Label
            {
                Text = text,
                AutoSize = true,
                Font = Typography.Get(size, weight),
                Tag = secondary ? "secondary" : "primary",
                Margin = new Padding(0, Draw.SI(4), Draw.SI(8), Draw.SI(4))
            };
        }

        /// <summary>Category header: small classification chip text + title + one-line purpose.</summary>
        internal static Panel Header(string category, string title, string subtitle)
        {
            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Margin = new Padding(0),
                Padding = new Padding(Draw.SI(2), Draw.SI(2), 0, Draw.SI(4))
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(18)));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(30)));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(20)));

            Label chip = Label(category, 8.5f, Typography.Weight.Semibold, false);
            chip.Tag = "accent";
            chip.Margin = new Padding(0);
            Label head = Label(title, 17f, Typography.Weight.Display, false);
            head.Margin = new Padding(0);
            Label sub = Label(subtitle, 10f, Typography.Weight.Regular, true);
            sub.Margin = new Padding(0);

            root.Controls.Add(chip, 0, 0);
            root.Controls.Add(head, 0, 1);
            root.Controls.Add(sub, 0, 2);
            return root;
        }

        internal static BufferedListView ListView(string[] headers, int[] widths)
        {
            BufferedListView lv = new BufferedListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                HideSelection = false,
                OwnerDraw = true,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Typography.Get(10f, Typography.Weight.Regular)
            };
            for (int i = 0; i < headers.Length; i++)
                lv.Columns.Add(headers[i], Draw.SI(widths[i]));
            // Stretch the last column to the full list width: fixed column sums left an
            // unthemed white strip on wide windows (owner screenshot, YARA process list).
            lv.Resize += (s, e) => StretchLastColumn(lv);
            lv.HandleCreated += (s, e) => StretchLastColumn(lv);
            lv.DrawColumnHeader += DrawHeader;
            lv.DrawItem += (s, e) => { };
            lv.DrawSubItem += DrawSubItem;
            return lv;
        }

        static void StretchLastColumn(ListView lv)
        {
            if (lv.Columns.Count == 0 || lv.ClientSize.Width <= 0) return;
            int used = 0;
            for (int i = 0; i < lv.Columns.Count - 1; i++) used += lv.Columns[i].Width;
            int last = lv.ClientSize.Width - used - SystemInformation.VerticalScrollBarWidth;
            if (last > Draw.SI(80)) lv.Columns[lv.Columns.Count - 1].Width = last;
        }

        static void DrawHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            Palette p = ThemeManager.Current;
            using (SolidBrush bg = new SolidBrush(p.Layer2))
            using (Pen line = new Pen(p.Stroke))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
                e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            }
            Rectangle r = new Rectangle(e.Bounds.X + Draw.SI(8), e.Bounds.Y,
                Math.Max(0, e.Bounds.Width - Draw.SI(10)), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Header.Text,
                Typography.Get(9.5f, Typography.Weight.Semibold), r, p.TextSecondary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        static void DrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            Palette p = ThemeManager.Current;
            Color bg = e.Item.Selected ? p.Selection : (e.ItemIndex % 2 == 0 ? p.Layer1 : p.WindowBg);
            using (SolidBrush b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, e.Bounds);

            Color fg = StatusColor(e.SubItem.Text, p);
            string badge = e.SubItem.Text == null ? string.Empty : e.SubItem.Text.Trim().ToUpperInvariant();
            if (badge == "PASS" || badge == "INFO" || badge == "WARN" || badge == "FAIL" || badge == "OK")
            {
                // Colored status chip (green/amber/red) instead of plain colored text.
                Rectangle chip = new Rectangle(e.Bounds.X + Draw.SI(6), e.Bounds.Y + Draw.SI(3),
                    Math.Min(e.Bounds.Width - Draw.SI(12), Draw.SI(64)), Math.Max(Draw.SI(14), e.Bounds.Height - Draw.SI(6)));
                using (GraphicsPath path = Rounded(chip, Draw.SI(7)))
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(46, fg)))
                using (Pen edge = new Pen(Color.FromArgb(140, fg)))
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.FillPath(fill, path);
                    e.Graphics.DrawPath(edge, path);
                }
                TextRenderer.DrawText(e.Graphics, badge,
                    Typography.Get(9f, Typography.Weight.Semibold), chip, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                return;
            }
            Rectangle r = new Rectangle(e.Bounds.X + Draw.SI(8), e.Bounds.Y,
                Math.Max(0, e.Bounds.Width - Draw.SI(10)), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text,
                Typography.Get(10f, Typography.Weight.Regular), r, fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        static GraphicsPath Rounded(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = Math.Max(2, radius * 2);
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>Semantic status coloring shared by every Phase 2 list.</summary>
        internal static Color StatusColor(string text, Palette p)
        {
            if (string.IsNullOrEmpty(text)) return p.TextPrimary;
            string t = text.Trim().ToUpperInvariant();
            if (t == "PASS" || t == "OK" || t == "HEALTHY" || t == "CLEAN")
                return p.IsDark ? Color.FromArgb(74, 222, 128) : Color.FromArgb(22, 101, 52);
            if (t == "INFO" || t == "WARN" || t == "WARNING" || t == "SKIPPED" || t == "HANG" || t == "UPDATE")
                return p.IsDark ? Color.FromArgb(251, 191, 36) : Color.FromArgb(146, 64, 14);
            if (t == "FAIL" || t == "ERROR" || t == "CRITICAL" || t == "CRASH" || t == "BSOD" ||
                t == "UNEXPECTED SHUTDOWN" || t == "MATCH" || t == "UNHEALTHY")
                return p.Danger;
            return p.TextPrimary;
        }

        internal static TextBox LogBox(string initialText)
        {
            return new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Font = Typography.GetMono(9.5f, FontStyle.Regular),
                BorderStyle = BorderStyle.FixedSingle,
                Text = initialText ?? string.Empty
            };
        }

        internal static ComboBox Combo(string[] items, int selectedIndex, int width)
        {
            ComboBox cb = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = Draw.SI(width),
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4))
            };
            cb.Items.AddRange(items);
            if (items.Length > 0)
                cb.SelectedIndex = Math.Max(0, Math.Min(selectedIndex, items.Length - 1));
            return cb;
        }

        internal static CheckBox Check(string text, bool isChecked)
        {
            return new CheckBox
            {
                Text = text,
                AutoSize = true,
                Checked = isChecked,
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(6), Draw.SI(12), Draw.SI(4))
            };
        }

        internal static FlowLayoutPanel Toolbar()
        {
            return new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Margin = new Padding(0),
                Padding = new Padding(0, Draw.SI(2), 0, 0)
            };
        }

        /// <summary>Single-column layout from absolute/percent row heights (percent rows share the rest).</summary>
        internal static TableLayoutPanel Rows(params int[] absoluteHeights)
        {
            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = absoluteHeights.Length,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            foreach (int h in absoluteHeights)
            {
                root.RowStyles.Add(h > 0
                    ? new RowStyle(SizeType.Absolute, Draw.SI(h))
                    : new RowStyle(SizeType.Percent, 100f));
            }
            return root;
        }

        internal static MoonTabs Tabs(params TabPage[] pages)
        {
            MoonTabs tabs = new MoonTabs
            {
                Dock = DockStyle.Fill,
                Alignment = TabAlignment.Top,
                Font = Typography.Get(10.5f, Typography.Weight.Semibold)
            };
            tabs.TabPages.AddRange(pages);
            return tabs;
        }

        /// <summary>Recursively applies the current palette to a panel tree built with this factory.</summary>
        internal static void ApplyTheme(Control root, Palette palette)
        {
            if (root == null || palette == null) return;

            FluentButton fluent = root as FluentButton;
            if (fluent != null) { fluent.ApplyTheme(palette); return; }

            MoonTabs tabs = root as MoonTabs;
            if (tabs != null) tabs.ApplyTheme(palette);

            MetricGauge gauge = root as MetricGauge;
            if (gauge != null) gauge.ApplyTheme(palette);

            if (root is TabPage || root is UserControl || root is TableLayoutPanel ||
                root is FlowLayoutPanel || root is Panel)
            {
                root.BackColor = palette.WindowBg;
                root.ForeColor = palette.TextPrimary;
            }

            Label label = root as Label;
            if (label != null)
            {
                string tag = label.Tag as string;
                label.ForeColor = tag == "secondary" ? palette.TextSecondary
                    : tag == "accent" ? palette.AccentText
                    : palette.TextPrimary;
                label.BackColor = Color.Transparent;
            }

            CheckBox check = root as CheckBox;
            if (check != null) { check.ForeColor = palette.TextPrimary; check.BackColor = Color.Transparent; }

            RadioButton radio = root as RadioButton;
            if (radio != null) { radio.ForeColor = palette.TextPrimary; radio.BackColor = Color.Transparent; }

            TextBox text = root as TextBox;
            if (text != null)
            {
                text.BackColor = palette.InputFill;
                text.ForeColor = palette.TextPrimary;
                ThemeManager.ThemeScrollbars(text);
            }

            ComboBox combo = root as ComboBox;
            if (combo != null) { combo.BackColor = palette.InputFill; combo.ForeColor = palette.TextPrimary; }

            NumericUpDown numeric = root as NumericUpDown;
            if (numeric != null) { numeric.BackColor = palette.InputFill; numeric.ForeColor = palette.TextPrimary; }

            ListView list = root as ListView;
            if (list != null)
            {
                list.BackColor = palette.Layer1;
                list.ForeColor = palette.TextPrimary;
                ThemeManager.ThemeScrollbars(list);
                list.Invalidate();
            }

            foreach (Control child in root.Controls)
                ApplyTheme(child, palette);
        }

        /// <summary>Marshals an action to the UI thread if the control is still alive.</summary>
        internal static void Ui(Control control, Action action)
        {
            if (control == null || control.IsDisposed) return;
            try
            {
                // Without a handle there is no UI thread to marshal to yet; the next
                // refresh/sample after the panel is shown renders current state.
                if (!control.IsHandleCreated) return;
                if (control.InvokeRequired) control.BeginInvoke(action);
                else action();
            }
            // ObjectDisposedException derives from InvalidOperationException, so the
            // specific clause must come first (CS0160 otherwise).
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        internal static void AppendLog(TextBox box, string line)
        {
            Ui(box, () =>
            {
                if (box.IsDisposed) return;
                if (box.TextLength > 0) box.AppendText(Environment.NewLine);
                box.AppendText("[" + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "] " + line);
            });
        }

        internal static string FormatBytes(long bytes)
        {
            if (bytes < 0) return "N/A";
            // Binary units labeled honestly (GiB = 2^30 bytes) so disk/RAM sizes never
            // appear to disagree with decimal-GB figures elsewhere (owner screenshot).
            string[] units = { "B", "KiB", "MiB", "GiB", "TiB" };
            double value = bytes;
            int unit = 0;
            while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }
            return value.ToString(unit == 0 ? "0" : "0.0", CultureInfo.InvariantCulture) + " " + units[unit];
        }

        internal static string FormatRate(double bytesPerSecond)
        {
            if (double.IsNaN(bytesPerSecond) || bytesPerSecond < 0) return "N/A";
            return FormatBytes((long)bytesPerSecond) + "/s";
        }

        internal static string CsvEscape(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            string v = value.Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ");
            return v.IndexOfAny(new[] { ',', '"', ';' }) >= 0 ? "\"" + v + "\"" : v;
        }
    }

    /// <summary>
    /// Modern arc gauge with a 60-sample sparkline. Pure presentation: the owning panel feeds it
    /// a percent (or null for N/A), a headline value and a detail line.
    /// </summary>
    internal sealed class MetricGauge : Control, IThemeable {
        readonly Queue<double> _history = new Queue<double>();
        Palette _palette = ThemeManager.Current;

        public string Title { get; set; }
        public double? Percent { get; private set; }
        public string ValueText { get; private set; }
        public string DetailText { get; private set; }

        public MetricGauge(string title)
        {
            Title = title;
            ValueText = "—";
            DetailText = string.Empty;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            Margin = new Padding(Draw.SI(6));
            MinimumSize = new Size(Draw.SI(150), Draw.SI(170));
        }

        public void SetValue(double? percent, string valueText, string detailText)
        {
            Percent = percent.HasValue
                ? Math.Max(0, Math.Min(100, percent.Value))
                : (double?)null;
            ValueText = valueText ?? "—";
            DetailText = detailText ?? string.Empty;
            if (Percent.HasValue)
            {
                _history.Enqueue(Percent.Value);
                while (_history.Count > 60) _history.Dequeue();
            }
            Invalidate();
        }

        public void ApplyTheme(Palette palette)
        {
            _palette = palette;
            BackColor = palette.Layer1;
            Invalidate();
        }

        Color AccentFor(double percent)
        {
            if (percent >= 90) return _palette.Danger;
            if (percent >= 75) return _palette.IsDark ? Color.FromArgb(251, 191, 36) : Color.FromArgb(217, 119, 6);
            return _palette.Accent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Palette p = _palette;
            Rectangle bounds = ClientRectangle;

            using (SolidBrush bg = new SolidBrush(p.Layer1))
            using (Pen border = new Pen(p.Stroke))
            using (GraphicsPath card = RoundedRect(new Rectangle(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1), Draw.SI(10)))
            {
                g.FillPath(bg, card);
                g.DrawPath(border, card);
            }

            TextRenderer.DrawText(g, (Title ?? string.Empty).ToUpperInvariant(),
                Typography.Get(8.5f, Typography.Weight.Semibold),
                new Rectangle(bounds.X, bounds.Y + Draw.SI(10), bounds.Width, Draw.SI(18)),
                p.TextSecondary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            int diameter = Math.Min(bounds.Width - Draw.SI(36), bounds.Height - Draw.SI(96));
            diameter = Math.Max(Draw.SI(60), diameter);
            Rectangle arc = new Rectangle(
                bounds.X + (bounds.Width - diameter) / 2,
                bounds.Y + Draw.SI(32), diameter, diameter);
            float penWidth = Math.Max(6f, diameter / 14f);

            using (Pen track = new Pen(p.Stroke, penWidth) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawArc(track, arc, 135f, 270f);
            }
            if (Percent.HasValue && Percent.Value > 0)
            {
                using (Pen value = new Pen(AccentFor(Percent.Value), penWidth) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawArc(value, arc, 135f, (float)(270.0 * Percent.Value / 100.0));
                }
            }

            TextRenderer.DrawText(g, ValueText,
                Typography.Get(16f, Typography.Weight.Display),
                new Rectangle(bounds.X, arc.Y + diameter / 2 - Draw.SI(16), bounds.Width, Draw.SI(30)),
                p.TextPrimary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(g, DetailText,
                Typography.Get(8.5f, Typography.Weight.Regular),
                new Rectangle(bounds.X + Draw.SI(8), arc.Bottom - Draw.SI(6), bounds.Width - Draw.SI(16), Draw.SI(30)),
                p.TextSecondary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);

            DrawSparkline(g, new Rectangle(bounds.X + Draw.SI(14), bounds.Bottom - Draw.SI(30),
                bounds.Width - Draw.SI(28), Draw.SI(20)), p);
        }

        void DrawSparkline(Graphics g, Rectangle area, Palette p)
        {
            if (_history.Count < 2 || area.Width < 10 || area.Height < 4) return;
            double[] values = _history.ToArray();
            PointF[] points = new PointF[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                float x = area.X + area.Width * i / (float)(values.Length - 1);
                float y = area.Bottom - (float)(area.Height * values[i] / 100.0);
                points[i] = new PointF(x, y);
            }
            using (Pen line = new Pen(p.Accent, 1.6f))
                g.DrawLines(line, points);
        }

        static GraphicsPath RoundedRect(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
