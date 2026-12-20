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

        /// <summary>Measured button size: never narrower/shorter than the
        /// actual text at the current font/DPI plus padding, so a label
        /// can never wrap to two lines inside a one-line button and clip
        /// (Devices screenshot: "Scan Hardware Changes" / "Open Device
        /// Manager"). The requested width is a minimum, not a cap; in a
        /// wrapping toolbar the button moves to the next row instead.</summary>
        internal static Size MeasuredButtonSize(string text, Font font, int minWidth, int minHeight)
        {
            Font f = font ?? Typography.Get(Typography.ButtonPt, Typography.Weight.Semibold);
            int textWidth = string.IsNullOrEmpty(text)
                ? 0 : TextRenderer.MeasureText(text, f).Width;
            int w = Math.Max(Draw.SI(minWidth), textWidth + Draw.SI(28));
            int h = Math.Max(Draw.SI(minHeight), f.Height + Draw.SI(14));
            return new Size(w, h);
        }

        internal static FluentButton Button(string text, int width, ButtonKind kind, Action onClick)
        {
            Font font = Typography.Get(Typography.ButtonPt, Typography.Weight.Semibold);
            Size size = MeasuredButtonSize(text, font, width, 42); // approved sample button height
            FluentButton btn = new FluentButton
            {
                Text = text,
                Kind = kind,
                Width = size.Width,
                Height = size.Height,
                Font = font,
                Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(4))
            };
            if (onClick != null) btn.Click += (s, e) => onClick();
            return btn;
        }

        // ---------- anti-overlap geometry guard ----------
        //
        // Root cause this guards against (repeated owner screenshots):
        // an AutoSize label placed with absolute bounds ignores the
        // allocated width/height and sizes to its single-line
        // preferred size, so long text runs under/clips at the card
        // edge; fixed-height rows/boxes clip wrapped text at high
        // DPI or with long VN strings; and a caption whose wrapped
        // height is assumed (fixed 24/28 px offset) overlaps the
        // control placed below it. Panels must instead cap AutoSize
        // labels with MaximumSize, allocate the MEASURED wrapped
        // height (PreferredTextHeight / GetPreferredSize), and let
        // the measured bottom of one element drive the next element.
        //
        // AuditGeometry is log-only and never throws or moves
        // controls, so calling it at the end of a layout pass cannot
        // break behavior; it exists so the next overlap/clip is
        // visible in the log instead of only in a screenshot. Each
        // distinct issue is logged once per session (layout passes
        // run on every resize tick), but the returned count always
        // reflects the current pass. Call on the UI thread.

        static readonly HashSet<string> GeometryLogSeen = new HashSet<string>();

        /// <summary>Wrapped text height a label/button needs at the given
        /// allocated width, including its padding. Allocate at least this
        /// height (or set MaximumSize and use GetPreferredSize) instead of
        /// a fixed row height.</summary>
        internal static int PreferredTextHeight(Control control, int width)
        {
            if (control == null || width <= 0 || string.IsNullOrEmpty(control.Text))
                return 0;
            Font font = control.Font ?? Typography.Get(10f, Typography.Weight.Regular);
            int glyph = (control is CheckBox || control is RadioButton) ? Draw.SI(20) : 0;
            int textWidth = Math.Max(1, width - control.Padding.Horizontal - glyph);
            int height = TextRenderer.MeasureText(control.Text, font,
                new Size(textWidth, 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
            height += control.Padding.Vertical;
            if (control is ButtonBase && !(control is CheckBox) && !(control is RadioButton))
                height += Draw.SI(8);
            return height;
        }

        /// <summary>Logs (once per distinct issue) and counts geometry
        /// problems under root: a visible child outside its parent's
        /// client area, visible siblings overlapping, and label/button
        /// text whose measured wrapped height exceeds its allocated
        /// height. Overflow below/right of an AutoScroll parent is the
        /// scroll region and is not flagged (horizontal overflow still
        /// is: it clips instead of scrolling in these panels). Pass
        /// allowOverlap only for intentional overlays (e.g. an
        /// empty-state label centered over a list).</summary>
        internal static int AuditGeometry(Control root, string context)
        {
            return AuditGeometry(root, context, null);
        }

        internal static int AuditGeometry(Control root, string context,
            Action<string> log, params Control[] allowOverlap)
        {
            if (root == null) return 0;
            int issues = 0;
            try
            {
                AuditChildren(root, context ?? root.GetType().Name, log,
                    allowOverlap, ref issues);
            }
            catch { /* the guard must never break layout */ }
            return issues;
        }

        /// <summary>AuditGeometry plus a Debug.Assert, for layout passes
        /// under development. Release builds only log.</summary>
        internal static void AssertGeometry(Control root, string context)
        {
            int issues = AuditGeometry(root, context, null);
            if (issues != 0) System.Diagnostics.Debug.Assert(false,
                "Geometry audit failed: " + (context ?? "?") +
                " (" + issues + " issue(s), see [Geometry] log lines)");
        }

        static void AuditChildren(Control parent, string context,
            Action<string> log, Control[] allowOverlap, ref int issues)
        {
            int tol = Math.Max(2, Draw.SI(2));
            List<Control> visible = new List<Control>();
            foreach (Control child in parent.Controls)
            {
                if (child == null || child.IsDisposed || !child.Visible) continue;
                visible.Add(child);
                string name = GeometryName(child);

                if (child.Width <= 0 || child.Height <= 0)
                {
                    ReportGeometry(context, parent, child, "zero-size",
                        name + " is visible with bounds " + child.Bounds, log, ref issues);
                }
                else if (parent.ClientSize.Width > 0 && parent.ClientSize.Height > 0)
                {
                    ScrollableControl scroll = parent as ScrollableControl;
                    bool scrolls = scroll != null && scroll.AutoScroll;
                    bool outside = child.Left < -tol || child.Top < -tol ||
                        child.Right > parent.ClientSize.Width + tol ||
                        (!scrolls && child.Bottom > parent.ClientSize.Height + tol);
                    if (outside)
                        ReportGeometry(context, parent, child, "outside-parent",
                            name + " bounds " + child.Bounds + " exceed parent " +
                            GeometryName(parent) + " client " + parent.ClientSize, log, ref issues);
                }

                Label label = child as Label;
                bool textControl = label != null || child is ButtonBase;
                if (textControl && !string.IsNullOrEmpty(child.Text) &&
                    !(label != null && label.AutoEllipsis) && child.Width > 0)
                {
                    int needed = PreferredTextHeight(child, child.Width);
                    if (needed > child.Height + tol)
                        ReportGeometry(context, parent, child, "text-height",
                            name + " needs " + needed + "px for wrapped text at width " +
                            child.Width + " but is allocated " + child.Height +
                            "px (clip/overlap risk)", log, ref issues);
                }
            }

            for (int i = 0; i < visible.Count; i++)
            {
                for (int j = i + 1; j < visible.Count; j++)
                {
                    Control a = visible[i], b = visible[j];
                    if (IsOverlapAllowed(a, allowOverlap) || IsOverlapAllowed(b, allowOverlap))
                        continue;
                    string tagA = a.Tag as string, tagB = b.Tag as string;
                    if (tagA == "overlay" || tagB == "overlay") continue;
                    Rectangle hit = Rectangle.Intersect(a.Bounds, b.Bounds);
                    if (hit.Width > tol && hit.Height > tol)
                        ReportGeometry(context, parent, a, "sibling-overlap-" + GeometryName(b),
                            GeometryName(a) + " " + a.Bounds + " overlaps " +
                            GeometryName(b) + " " + b.Bounds + " in " +
                            GeometryName(parent), log, ref issues);
                }
            }

            foreach (Control child in visible)
                if (child.HasChildren)
                    AuditChildren(child, context, log, allowOverlap, ref issues);
        }

        static bool IsOverlapAllowed(Control control, Control[] allowOverlap)
        {
            if (allowOverlap == null) return false;
            foreach (Control allowed in allowOverlap)
                if (ReferenceEquals(control, allowed)) return true;
            return false;
        }

        static string GeometryName(Control control)
        {
            if (control == null) return "?";
            return string.IsNullOrEmpty(control.Name)
                ? control.GetType().Name : control.Name;
        }

        static void ReportGeometry(string context, Control parent, Control child,
            string kind, string message, Action<string> log, ref int issues)
        {
            issues++;
            string signature = context + "|" + GeometryName(parent) + "|" +
                GeometryName(child) + "|" + kind;
            lock (GeometryLogSeen)
            {
                if (GeometryLogSeen.Contains(signature)) return;
                if (GeometryLogSeen.Count > 1024) GeometryLogSeen.Clear();
                GeometryLogSeen.Add(signature);
            }
            string line = "[Geometry] " + context + ": " + message;
            try
            {
                if (log != null) log(line);
                else System.Diagnostics.Debug.WriteLine(line);
            }
            catch { /* logging must not break layout either */ }
        }

        internal static Label Label(string text, float size, Typography.Weight weight, bool secondary)
        {
            // Exact standard pt (title 18 / section 13 / label 10 /
            // desc 9): no central lift and no DPI multiplication -
            // a pt size already renders at the window DPI, and the
            // old +0.5 lift made every caller size unpredictable.
            // Explicit Fore/Back at creation: never inherit designer
            // white-on-light (blank Overview root cause). ApplyTheme
            // recolors later; visible from the first paint either way.
            Palette palette = ThemeManager.Current;
            return new Label
            {
                Text = text,
                AutoSize = true,
                Font = Typography.Get(size, weight),
                Tag = secondary ? "secondary" : "primary",
                ForeColor = secondary ? palette.TextSecondary : palette.TextPrimary,
                BackColor = palette.WindowBg,
                Margin = new Padding(0, Draw.SI(4), Draw.SI(8), Draw.SI(4))
            };
        }

        /// <summary>One compact status/description line only. The
        /// workspace shell already shows the title, so rendering the
        /// title again here duplicated it ("Utilities" under
        /// "Utilities", Portable Apps under Portable Apps) and
        /// stacked banners. Category/title stay in AccessibleName
        /// for screen readers and call-site compatibility.</summary>
        internal static Panel Header(string category, string title, string subtitle)
        {
            return Header(category, title, subtitle, ModuleKind.Overview);
        }

        internal static Panel Header(string category, string title, string subtitle, ModuleKind module)
        {
            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, Draw.SI(6)),
                Padding = new Padding(Draw.SI(16), Draw.SI(13), Draw.SI(16), Draw.SI(13)),
                BackColor = ThemeManager.Current.Layer2,
                Tag = "panelui-header",
                AccessibleName = string.IsNullOrEmpty(category)
                    ? title : category + " - " + title
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            // Shared compact banner: app-color surface, secondary
            // description text (never accent/danger body text),
            // wraps to measured height at any width/DPI/language.
            Label sub = Label(subtitle, Typography.DescPt, Typography.Weight.Regular, true);
            sub.Margin = new Padding(0);
            sub.BackColor = ThemeManager.Current.Layer2;
            root.Controls.Add(sub, 0, 0);
            Action capWidth = () =>
            {
                int w = Math.Max(Draw.SI(160), root.ClientSize.Width - root.Padding.Horizontal);
                if (sub.MaximumSize.Width != w)
                    sub.MaximumSize = new Size(w, 0);
            };
            capWidth();
            root.Resize += (s, e) => capWidth();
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
            int[] baseWidths = new int[widths.Length];
            for (int i = 0; i < headers.Length; i++)
            {
                baseWidths[i] = Draw.SI(widths[i]);
                lv.Columns.Add(headers[i], baseWidths[i]);
            }
            lv.Tag = baseWidths;
            // Fit ALL columns inside the visible width proportionally
            // (Devices screenshot: right columns clipped off-screen).
            // Below a readable floor the native horizontal scrollbar
            // takes over instead of squeezing text to nothing.
            lv.Resize += (s, e) => FitColumns(lv);
            lv.HandleCreated += (s, e) => FitColumns(lv);
            lv.DrawColumnHeader += DrawHeader;
            lv.DrawItem += (s, e) => { };
            lv.DrawSubItem += DrawSubItem;
            return lv;
        }

        internal static void FitColumns(ListView lv)
        {
            int[] baseWidths = lv.Tag as int[];
            if (baseWidths == null || lv.Columns.Count == 0 ||
                lv.ClientSize.Width <= 0) return;
            int total = 0;
            foreach (int w in baseWidths) total += w;
            if (total <= 0) return;
            int avail = lv.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - Draw.SI(4);
            if (avail <= 0) return;
            // Never shrink below 55% of designed widths: past that,
            // horizontal scrolling is clearer than unreadable columns.
            double scale = Math.Max(0.55, (double)avail / total);
            int assigned = 0;
            for (int i = 0; i < lv.Columns.Count; i++)
            {
                int w = i == lv.Columns.Count - 1 && scale >= 0.55 && avail >= total * 0.55
                    ? Math.Max(Draw.SI(70), avail - assigned)
                    : Math.Max(Draw.SI(56), (int)Math.Round(baseWidths[i] * scale));
                if (lv.Columns[i].Width != w) lv.Columns[i].Width = w;
                assigned += w;
            }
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
            Color bg = e.Item.Selected ? p.Selection : p.Layer1; // approved sample white table rows
            using (SolidBrush b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, e.Bounds);
            using (Pen hairline = new Pen(p.Stroke)) e.Graphics.DrawLine(hairline, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);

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
        internal static Color StatusColor(string text, Palette p)
        {
            if (string.IsNullOrEmpty(text)) return p.TextPrimary;
            string t = text.Trim().ToUpperInvariant();
            // YARA status column (check order: "NO MATCH" contains "MATCH").
            if (t.Contains("NO MATCH") || t.Contains("KHÔNG KHỚP"))
                return p.Success;
            if (t.Contains("NOT SCANNED") || t.Contains("CHƯA QUÉT"))
                return p.TextSecondary;
            if (t.Contains("INCOMPLETE") || t.Contains("CHƯA HOÀN TẤT"))
                return p.Warning;
            if (t.Contains("MATCH") || t.Contains("KHỚP —") || t.Contains("KHỚP -"))
                return p.Danger;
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
                Font = Typography.GetMono(9f, FontStyle.Regular),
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

        /// <summary>Single-column layout from row heights (percent
        /// rows share the rest). A requested height up to 92 is a
        /// MINIMUM, not a fixed height: the row is AutoSize and the
        /// child gets MinimumSize height = SI(requested), so wrapped
        /// text, wrapped toolbars, high DPI and long VN strings grow
        /// the row instead of clipping/overlapping, while the layout
        /// never shrinks below what the caller asked for. Taller rows
        /// (log boxes, cards, lists) stay absolute and percent rows
        /// (height &lt;= 0) are unchanged.</summary>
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
            int[] minimums = new int[absoluteHeights.Length];
            for (int i = 0; i < absoluteHeights.Length; i++)
            {
                int h = absoluteHeights[i];
                if (h > 0 && h <= 92)
                {
                    minimums[i] = Draw.SI(h);
                    root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                }
                else if (h > 92)
                    root.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(h)));
                else
                    root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            }
            // The minimum belongs to the child: an AutoSize row is
            // sized from the child's preferred size, and a Dock=Fill
            // child (toolbar, label, panel) reports its wrapped
            // preferred height at the column width - MinimumSize is
            // the floor under that measurement, so the row is
            // max(requested, wrapped) and can only grow. A larger
            // MinimumSize the child already carries (e.g. a gauge
            // card) is preserved, never lowered.
            root.ControlAdded += (s, e) =>
            {
                Control child = e.Control;
                if (child == null) return;
                // The compact Header sizes to its own wrapped text;
                // forcing the legacy 74 px header-row minimum onto
                // it would re-add the dead banner space.
                if ((child.Tag as string) == "panelui-header") return;
                if (root.GetRowSpan(child) > 1) return;
                int row = root.GetRow(child);
                if (row < 0)
                    // Added without an explicit cell: single-column
                    // flow puts it after the previous children.
                    row = root.Controls.Count - 1;
                if (row < 0 || row >= minimums.Length) return;
                int min = minimums[row];
                if (min <= 0) return;
                if (child.MinimumSize.Height < min)
                    child.MinimumSize = new Size(child.MinimumSize.Width, min);
                // Scrollable viewports (log box, list, tab strip)
                // must not grow with their content: an 84 px log row
                // is a window onto scrolling text, and letting its
                // preferred height follow the line count would
                // squeeze the percent row to nothing. Cap those at
                // the requested height - exactly the old fixed-row
                // behavior - while text/toolbar children above grow.
                bool viewport = child is TextBoxBase || child is ListView ||
                    child is TreeView || child is ListBox ||
                    child is DataGridView || child is TabControl;
                if (viewport && (child.MaximumSize.Height == 0 ||
                        child.MaximumSize.Height > min))
                    child.MaximumSize = new Size(child.MaximumSize.Width, min);
            };
            return root;
        }

        internal static MoonTabs Tabs(params TabPage[] pages)
        {
            MoonTabs tabs = new MoonTabs
            {
                Dock = DockStyle.Fill,
                Alignment = TabAlignment.Top,
                Font = Typography.Get(10f, Typography.Weight.Semibold)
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
                root.BackColor = (root.Tag as string) == "panelui-header"
                    ? palette.Layer2 : palette.WindowBg;
                root.ForeColor = palette.TextPrimary;
            }

            Label label = root as Label;
            if (label != null)
            {
                string tag = label.Tag as string;
                if (tag != null && (tag.StartsWith("status:", StringComparison.Ordinal) ||
                    tag.StartsWith("risk:", StringComparison.Ordinal) ||
                    tag == "badge" || tag == "chip"))
                {
                    return;
                }
                ModuleKind module;
                label.ForeColor = tag == "secondary" ? palette.TextSecondary
                    : tag == "accent" ? palette.AccentText
                    : tag != null && tag.StartsWith("module:", StringComparison.Ordinal) &&
                      Enum.TryParse(tag.Substring(7), out module) ? palette.ModuleColor(module)
                    : palette.TextPrimary;
                label.BackColor = label.Parent != null &&
                    (label.Parent.Tag as string) == "panelui-header"
                    ? palette.Layer2 : Color.Transparent;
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
            if (double.IsNaN(bytesPerSecond) || double.IsInfinity(bytesPerSecond) ||
                bytesPerSecond < 0) return "N/A";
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
    /// The owning panel bounds the card height itself (~208 px, 2x2 wrap when narrow).
    /// </summary>
    internal sealed class MetricGauge : Control, IThemeable {
        readonly Queue<double> _history = new Queue<double>();
        Palette _palette = ThemeManager.Current;
        bool _paintErrorLogged;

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
            MinimumSize = new Size(Draw.SI(150), Draw.SI(180));
        }

        public void SetValue(double? percent, string valueText, string detailText)
        {
            // NaN/Infinity must never reach Paint: Math.Min/Max do NOT
            // reject NaN, and a NaN arc sweep / sparkline point makes
            // GDI+ throw inside OnPaint, which WinForms renders as the
            // red-X box (owner screenshot: 4th/Network gauge). A
            // non-finite percent is honestly "unknown", not 0 or 100.
            Percent = percent.HasValue && !double.IsNaN(percent.Value) &&
                      !double.IsInfinity(percent.Value)
                ? Math.Max(0, Math.Min(100, percent.Value))
                : (double?)null;
            ValueText = string.IsNullOrEmpty(valueText) ? "\u2014" : SingleLine(valueText);
            // Exactly ONE subline per card (compact dashboard rule):
            // multi-line detail (e.g. adapter list) belongs in the
            // hover tooltip / Activity log, never stacked in the card.
            DetailText = SingleLine(detailText ?? string.Empty);
            if (Percent.HasValue)
            {
                _history.Enqueue(Percent.Value);
                while (_history.Count > 60) _history.Dequeue();
            }
            Invalidate();
        }

        static string SingleLine(string text)
        {
            return text.Replace("\r", " ").Replace("\n", " ").Trim();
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
            // A Paint exception must NEVER surface as the WinForms
            // red-X box. Guard the whole gauge paint: log once per
            // gauge, then draw a simple fallback card. This covers
            // every gauge (CPU/RAM/Disk/Network), not just Network.
            try
            {
                PaintGauge(e);
            }
            catch (Exception ex)
            {
                if (!_paintErrorLogged)
                {
                    _paintErrorLogged = true;
                    try
                    {
                        AppLog.Error("DashboardGauge",
                            "Gauge paint failed (" + (Title ?? "?") + "): " +
                            ex.GetType().Name + ": " + ex.Message);
                    }
                    catch { /* logging must not break paint either */ }
                }
                try { PaintFallback(e.Graphics); }
                catch { /* last resort: leave the card blank, no red X */ }
            }
        }

        void PaintFallback(Graphics g)
        {
            if (g == null) return;
            Rectangle bounds = ClientRectangle;
            if (bounds.Width < 8 || bounds.Height < 8) return;
            Palette p = _palette ?? ThemeManager.Current;
            using (SolidBrush bg = new SolidBrush(p.Layer1))
                g.FillRectangle(bg, bounds);
            TextRenderer.DrawText(g, (Title ?? string.Empty).ToUpperInvariant(),
                Typography.Get(10f, Typography.Weight.Semibold),
                new Rectangle(bounds.X + 8, bounds.Y + 8,
                    Math.Max(0, bounds.Width - 16), 22), p.TextPrimary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, ValueText ?? "\u2014",
                Typography.Get(18f, Typography.Weight.Display),
                new Rectangle(bounds.X + 8, bounds.Y + 36,
                    Math.Max(0, bounds.Width - 16), 32), p.TextPrimary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, DetailText ?? string.Empty,
                Typography.Get(9f, Typography.Weight.Regular),
                new Rectangle(bounds.X + 8, bounds.Y + 72,
                    Math.Max(0, bounds.Width - 16), 20), p.TextSecondary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        void PaintGauge(PaintEventArgs e)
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
                Typography.Get(10f, Typography.Weight.Semibold), titleRect, accent,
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
                sparkRect.Y - Draw.SI(24), contentW, Draw.SI(20));

            // Zone 2: arc between title and detail. Diameter is bounded by BOTH the
            // zone width and height and capped, so a tall/wide card gets whitespace,
            // never a giant ring; the stroke is inset so it cannot clip the card.
            int arcZoneTop = titleRect.Bottom + Draw.SI(10);
            int arcZoneH = Math.Max(0, detailRect.Y - Draw.SI(4) - arcZoneTop);
            int diameter = Math.Min(Math.Min(contentW, arcZoneH), Draw.SI(112));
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
                float sweep = Percent.HasValue
                    ? (float)(270.0 * Percent.Value / 100.0) : 0f;
                if (Percent.HasValue && sweep >= 0.5f &&
                    arcRect.Width > 8 && arcRect.Height > 8)
                {
                    using (LinearGradientBrush gradient = new LinearGradientBrush(arcRect,
                        ColorMath.Blend(stateColor, Color.White, 0.38), stateColor, 45f))
                    using (Pen value = new Pen(gradient, penWidth)
                        { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawArc(value, arcRect, 135f, sweep);
                    }
                }
            }

            // Zone 3: headline value centered in the arc (or in the arc zone).
            int centerY = arcRect.IsEmpty
                ? arcZoneTop + arcZoneH / 2
                : arcRect.Y + arcRect.Height / 2;
            // Standard ramp pin: big value is always 18 pt.
            TextRenderer.DrawText(g, ValueText,
                Typography.Get(18f, Typography.Weight.Display),
                new Rectangle(contentX, centerY - Draw.SI(18), contentW, Draw.SI(36)),
                Percent.HasValue && Percent.Value >= 90 ? p.Danger : p.TextPrimary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(g, DetailText,
                Typography.Get(9f, Typography.Weight.Regular), detailRect, p.TextSecondary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            DrawSparkline(g, sparkRect, stateColor);
        }

        void DrawSparkline(Graphics g, Rectangle area, Color color)
        {
            // Baseline first so the zone reads as a chart even before 2 samples exist.
            using (Pen baseline = new Pen(Color.FromArgb(70, _palette.TextSecondary), 1f))
                g.DrawLine(baseline, area.X, area.Bottom - 1, area.Right, area.Bottom - 1);
            if (_history.Count < 2 || area.Width < 10 || area.Height < 6) return;

            double[] values = _history.ToArray();
            for (int i = 0; i < values.Length; i++)
                if (double.IsNaN(values[i]) || double.IsInfinity(values[i]))
                    values[i] = 0;
                else
                    values[i] = Math.Max(0, Math.Min(100, values[i]));
            PointF[] points = new PointF[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                float x = area.X + area.Width * i / (float)(values.Length - 1);
                float y = area.Bottom - 2 - (float)((area.Height - 4) * values[i] / 100.0);
                if (float.IsNaN(y) || float.IsInfinity(y)) y = area.Bottom - 2;
                y = Math.Max(area.Y + 1, Math.Min(area.Bottom - 2, y));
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
