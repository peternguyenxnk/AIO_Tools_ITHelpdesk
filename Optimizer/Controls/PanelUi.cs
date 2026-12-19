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
            // DPI 192 / long-label audit (P2): never let the requested
            // width truncate the caption - widen to the measured text
            // (semibold 10pt + padding) when it needs more room. The
            // toolbar FlowLayoutPanel wraps, so a wider button is safe.
            int needed = TextRenderer.MeasureText(text ?? string.Empty,
                Typography.Get(10f, Typography.Weight.Semibold)).Width + Draw.SI(28);
            FluentButton btn = new FluentButton
            {
                Text = text,
                Kind = kind,
                Width = Math.Max(Draw.SI(width), needed),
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
            return Header(category, title, subtitle, ModuleKind.Overview);
        }

        /// <summary>Header whose category chip carries the feature-family accent (Palette.ModuleColor).</summary>
        internal static Panel Header(string category, string title, string subtitle, ModuleKind module)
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
            chip.Tag = "module:" + module.ToString();
            chip.Margin = new Padding(0);
            Label head = Label(title, 17f, Typography.Weight.Display, false);
            head.Margin = new Padding(0);
            Label sub = Label(subtitle, 10f, Typography.Weight.Regular, true);
            sub.Margin = new Padding(0);
            // DPI/truncation audit (P2): header rows are fixed-height;
            // dock + ellipsis keeps long titles/subtitles inside the
            // card at 200% scaling instead of overflowing silently.
            foreach (Label headerLabel in new[] { chip, head, sub })
            {
                headerLabel.Dock = DockStyle.Fill;
                headerLabel.AutoSize = false;
                headerLabel.AutoEllipsis = true;
                headerLabel.TextAlign = ContentAlignment.MiddleLeft;
            }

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
                Typography.Get(10f, Typography.Weight.Semibold), r, p.TextSecondary,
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
            if (badge == "PASS" || badge == "INFO" || badge == "WARN" || badge == "FAIL" || badge == "OK" || badge == "LOW" || badge == "REVIEW" || badge == "HIGH-ATTENTION")
            {
                // Colored status chip (green/amber/red) instead of plain colored text.
                Rectangle chip = new Rectangle(e.Bounds.X + Draw.SI(6), e.Bounds.Y + Draw.SI(3),
                    Math.Min(e.Bounds.Width - Draw.SI(12), Math.Max(Draw.SI(64), Draw.SI(badge.Length * 8 + 18))), Math.Max(Draw.SI(14), e.Bounds.Height - Draw.SI(6)));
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
        /// <summary>
        /// Centered empty-state overlay for list panels (P2): shown when a
        /// filter/search/run produced zero rows, so an empty list never
        /// looks like a broken panel. Caller hosts it over the ListView
        /// (same parent, BringToFront) and toggles Visible by row count.
        /// Beginner wording: say what is empty and what to do next.
        /// </summary>
        internal static Label EmptyState(string text)
        {
            return new Label
            {
                Text = text ?? string.Empty,
                Dock = DockStyle.Fill,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = Typography.Get(10.5f, Typography.Weight.Regular),
                Tag = "secondary",
                Padding = new Padding(Draw.SI(24))
            };
        }

        /// <summary>Wrap a list + its empty-state overlay in one host panel.</summary>
        internal static Panel HostWithEmptyState(Control list, string emptyText,
            out Label emptyLabel)
        {
            emptyLabel = EmptyState(emptyText);
            Panel host = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
            host.Controls.Add(list);
            host.Controls.Add(emptyLabel);
            emptyLabel.BringToFront();
            return host;
        }

        internal static Color StatusColor(string text, Palette p)
        {
            if (string.IsNullOrEmpty(text)) return p.TextPrimary;
            string t = text.Trim().ToUpperInvariant();
            if (t == "PASS" || t == "OK" || t == "HEALTHY" || t == "CLEAN" || t == "LOW")
                return p.Success;
            if (t == "INFO")
                return p.Info;
            if (t == "WARN" || t == "WARNING" || t == "SKIPPED" || t == "HANG" || t == "UPDATE" || t == "REVIEW")
                return p.Warning;
            if (t == "FAIL" || t == "ERROR" || t == "CRITICAL" || t == "CRASH" || t == "BSOD" ||
                t == "UNEXPECTED SHUTDOWN" || t == "MATCH" || t == "UNHEALTHY" || t == "HIGH-ATTENTION")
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
                Font = Typography.Get(10f, Typography.Weight.Regular),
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
                Font = Typography.Get(10f, Typography.Weight.Regular),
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
                ModuleKind module;
                label.ForeColor = tag == "secondary" ? palette.TextSecondary
                    : tag == "accent" ? palette.AccentText
                    : tag != null && tag.StartsWith("module:", StringComparison.Ordinal) &&
                      Enum.TryParse(tag.Substring(7), out module) ? palette.ModuleColor(module)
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

        /// <summary>
        /// Marshals an action to the UI thread if the control is still alive.
        /// If the handle does not exist yet the action is QUEUED for HandleCreated
        /// instead of being dropped: dropping it silently latched state machines
        /// that reset their "busy" flag inside the callback (Dashboard sampling
        /// stuck on "Sampling..." forever, owner screenshot 2026-12-18).
        /// </summary>
        internal static void Ui(Control control, Action action)
        {
            if (control == null || action == null || control.IsDisposed) return;
            try
            {
                if (!control.IsHandleCreated)
                {
                    object gate = new object();
                    bool queued = true;
                    EventHandler handler = null;
                    handler = (s, e) =>
                    {
                        lock (gate)
                        {
                            if (!queued) return;
                            queued = false;
                        }
                        control.HandleCreated -= handler;
                        Ui(control, action);
                    };
                    control.HandleCreated += handler;
                    // The handle may have been created on the UI thread between the
                    // check above and subscribing; if so, run now (handler is
                    // disarmed by the gate so the action still runs exactly once).
                    if (control.IsHandleCreated) handler(control, EventArgs.Empty);
                    return;
                }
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
    /// Modern arc gauge card with a 60-sample sparkline. Pure presentation: the owning
    /// panel feeds it a percent (or null for N/A), a headline value and a detail line,
    /// plus a per-metric accent color (CPU violet, RAM cyan, Disk amber, Network green).
    ///
    /// Geometry rule (owner screenshot 2026-12-18): every element gets its own bounded
    /// zone inside the card - title, arc, value, detail, sparkline - and the arc
    /// diameter is min(zone width, zone height, cap) with the stroke inset, so the
    /// ring can never fill/clip the card no matter how tall or wide the card is.
    /// The owning panel bounds the card height itself (~300 px, 2x2 wrap when narrow).
    /// </summary>
    internal sealed class MetricGauge : Control, IThemeable {
        readonly Queue<double> _history = new Queue<double>();
        Palette _palette = ThemeManager.Current;

        public string Title { get; set; }
        public Color AccentColor { get; set; }
        public double? Percent { get; private set; }
        public string ValueText { get; private set; }
        public string DetailText { get; private set; }

        public MetricGauge(string title) : this(title, Color.Empty)
        {
        }

        public MetricGauge(string title, Color accentColor)
        {
            Title = title;
            AccentColor = accentColor;
            ValueText = "\u2014";
            DetailText = string.Empty;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            Margin = new Padding(Draw.SI(6));
            MinimumSize = new Size(Draw.SI(160), Draw.SI(220));
        }

        public void SetValue(double? percent, string valueText, string detailText)
        {
            Percent = percent.HasValue
                ? Math.Max(0, Math.Min(100, percent.Value))
                : (double?)null;
            ValueText = valueText ?? "\u2014";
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
            if (palette == null) return;
            _palette = palette;
            BackColor = palette.Layer1;
            Invalidate();
        }

        // Per-metric accent, darkened on the light theme so cyan/green stay readable.
        Color EffectiveAccent()
        {
            Color accent = AccentColor.IsEmpty ? _palette.Accent : AccentColor;
            return _palette.IsDark ? accent : ColorMath.Blend(accent, Color.Black, 0.28);
        }

        // Threshold shift: metric accent normally, amber from 75%, red from 90%.
        Color ThresholdColor(double percent)
        {
            if (percent >= 90) return _palette.Danger;
            if (percent >= 75) return _palette.Warning;
            return EffectiveAccent();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Palette p = _palette;
            Rectangle bounds = ClientRectangle;
            if (bounds.Width < Draw.SI(40) || bounds.Height < Draw.SI(40)) return;

            Color accent = EffectiveAccent();
            Color stateColor = Percent.HasValue ? ThresholdColor(Percent.Value) : accent;

            // Card: subtle vertical tint of the metric accent over the Obsidian layer,
            // with a soft accent border so the four metrics are told apart at a glance.
            Rectangle cardRect = new Rectangle(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
            using (GraphicsPath card = RoundedRect(cardRect, Draw.SI(12)))
            using (LinearGradientBrush fill = new LinearGradientBrush(cardRect,
                ColorMath.Blend(p.Layer1, accent, p.IsDark ? 0.13 : 0.07), p.Layer1, 90f))
            using (Pen border = new Pen(Color.FromArgb(120, accent), 1.2f))
            {
                g.FillPath(fill, card);
                g.DrawPath(border, card);
            }

            int pad = Draw.SI(12);
            int contentX = bounds.X + pad;
            int contentW = Math.Max(0, bounds.Width - pad * 2);

            // Zone 1: title (always fully inside the card, ellipsized if narrow).
            Rectangle titleRect = new Rectangle(contentX, bounds.Y + Draw.SI(10), contentW, Draw.SI(22));
            TextRenderer.DrawText(g, (Title ?? string.Empty).ToUpperInvariant(),
                Typography.Get(9.5f, Typography.Weight.Semibold), titleRect, accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            int ruleW = Math.Min(Draw.SI(38), contentW);
            using (SolidBrush rule = new SolidBrush(Color.FromArgb(170, accent)))
                g.FillRectangle(rule, bounds.X + (bounds.Width - ruleW) / 2,
                    titleRect.Bottom + Draw.SI(1), ruleW, Math.Max(2, Draw.SI(3)));

            // Zone 5 (reserved first): sparkline pinned to the card bottom.
            Rectangle sparkRect = new Rectangle(contentX,
                bounds.Bottom - pad - Draw.SI(26), contentW, Draw.SI(26));
            // Zone 4: detail line(s) directly above the sparkline.
            Rectangle detailRect = new Rectangle(contentX,
                sparkRect.Y - Draw.SI(38), contentW, Draw.SI(34));

            // Zone 2: arc between title and detail. Diameter is bounded by BOTH the
            // zone width and height and capped, so a tall/wide card gets whitespace,
            // never a giant ring; the stroke is inset so it cannot clip the card.
            int arcZoneTop = titleRect.Bottom + Draw.SI(10);
            int arcZoneH = Math.Max(0, detailRect.Y - Draw.SI(4) - arcZoneTop);
            int diameter = Math.Min(Math.Min(contentW, arcZoneH), Draw.SI(178));
            Rectangle arcRect = Rectangle.Empty;
            if (diameter >= Draw.SI(44))
            {
                float penWidth = Math.Max(7f, Math.Min(14f, diameter / 13f));
                int inset = (int)Math.Ceiling(penWidth / 2f) + 1;
                arcRect = new Rectangle(
                    bounds.X + (bounds.Width - diameter) / 2 + inset,
                    arcZoneTop + (arcZoneH - diameter) / 2 + inset,
                    diameter - inset * 2, diameter - inset * 2);

                using (Pen track = new Pen(Color.FromArgb(p.IsDark ? 150 : 110, p.TextSecondary), penWidth)
                    { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawArc(track, arcRect, 135f, 270f);
                }
                if (Percent.HasValue && Percent.Value > 0)
                {
                    using (LinearGradientBrush gradient = new LinearGradientBrush(arcRect,
                        ColorMath.Blend(stateColor, Color.White, 0.38), stateColor, 45f))
                    using (Pen value = new Pen(gradient, penWidth)
                        { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawArc(value, arcRect, 135f, (float)(270.0 * Percent.Value / 100.0));
                    }
                }
            }

            // Zone 3: headline value centered in the arc (or in the arc zone).
            int centerY = arcRect.IsEmpty
                ? arcZoneTop + arcZoneH / 2
                : arcRect.Y + arcRect.Height / 2;
            float valueSize = diameter >= Draw.SI(150) ? 21f : diameter >= Draw.SI(110) ? 18f : 15f;
            TextRenderer.DrawText(g, ValueText,
                Typography.Get(valueSize, Typography.Weight.Display),
                new Rectangle(contentX, centerY - Draw.SI(18), contentW, Draw.SI(36)),
                Percent.HasValue && Percent.Value >= 90 ? p.Danger : p.TextPrimary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(g, DetailText,
                Typography.Get(9.5f, Typography.Weight.Regular), detailRect, p.TextSecondary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.Top |
                TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            DrawSparkline(g, sparkRect, stateColor);
        }

        void DrawSparkline(Graphics g, Rectangle area, Color color)
        {
            // Baseline first so the zone reads as a chart even before 2 samples exist.
            using (Pen baseline = new Pen(Color.FromArgb(70, _palette.TextSecondary), 1f))
                g.DrawLine(baseline, area.X, area.Bottom - 1, area.Right, area.Bottom - 1);
            if (_history.Count < 2 || area.Width < 10 || area.Height < 6) return;

            double[] values = _history.ToArray();
            PointF[] points = new PointF[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                float x = area.X + area.Width * i / (float)(values.Length - 1);
                float y = area.Bottom - 2 - (float)((area.Height - 4) * values[i] / 100.0);
                points[i] = new PointF(x, y);
            }
            // Translucent fill under the line, then the colored line + last-point dot.
            PointF[] fillPoints = new PointF[values.Length + 2];
            Array.Copy(points, fillPoints, values.Length);
            fillPoints[values.Length] = new PointF(area.Right, area.Bottom - 1);
            fillPoints[values.Length + 1] = new PointF(area.X, area.Bottom - 1);
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(38, color)))
                g.FillPolygon(fill, fillPoints);
            using (Pen line = new Pen(color, 1.8f) { LineJoin = LineJoin.Round })
                g.DrawLines(line, points);
            PointF last = points[points.Length - 1];
            using (SolidBrush dot = new SolidBrush(color))
                g.FillEllipse(dot, last.X - 2.5f, last.Y - 2.5f, 5f, 5f);
        }

        static GraphicsPath RoundedRect(Rectangle rect, int radius)
        {
            int d = Math.Max(2, Math.Min(radius * 2, Math.Min(rect.Width, rect.Height)));
            GraphicsPath path = new GraphicsPath();
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
