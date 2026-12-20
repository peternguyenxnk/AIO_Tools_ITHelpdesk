using System;
using System.Drawing;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Shared grouped-section layout for the 1.1 panels (App Install
    /// Control, Microsoft 365): a bordered card with a semibold
    /// title, a wrapping secondary description and a wrapping flow
    /// of controls. Rebuilt on the shared PanelUi design system
    /// (Option A): auto-height rows only, text wraps and grows at
    /// any DPI/language/width, theme colors from the palette, red
    /// reserved for real warnings - the accent argument is kept
    /// for call-site compatibility and deliberately not used as a
    /// title color.
    /// </summary>
    internal static class GroupedPanelUi {
        internal static Panel Group(string title, string description,
            Color accent, params Control[] controls)
        {
            Palette palette = ThemeManager.Current;
            Panel panel = new Panel
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = palette.Layer1,
                Margin = new Padding(Draw.SI(4)),
                Padding = new Padding(Draw.SI(10), Draw.SI(6),
                    Draw.SI(10), Draw.SI(6))
            };
            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Margin = new Padding(0),
                Padding = new Padding(0),
                BackColor = palette.Layer1
            };
            layout.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 100f));
            // Auto-height title/description rows: fixed 24/36 px
            // rows clipped long VI/zh-Hans text at high DPI.
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label titleLabel = PanelUi.Label(title,
                Typography.SectionPt, Typography.Weight.Semibold, false);
            titleLabel.Margin = new Padding(0, 0, 0, Draw.SI(2));
            titleLabel.BackColor = palette.Layer1;
            Label descLabel = PanelUi.Label(description,
                Typography.DescPt, Typography.Weight.Regular, true);
            descLabel.Margin = new Padding(0, 0, 0, Draw.SI(6));
            descLabel.BackColor = palette.Layer1;
            layout.Controls.Add(titleLabel, 0, 0);
            layout.Controls.Add(descLabel, 0, 1);

            // Cap label width at the card width so long text wraps
            // and the auto-height row grows instead of clipping.
            Action capWidth = () =>
            {
                int w = Math.Max(Draw.SI(160),
                    panel.ClientSize.Width - panel.Padding.Horizontal);
                foreach (Label label in new[] { titleLabel, descLabel })
                    if (label.MaximumSize.Width != w)
                        label.MaximumSize = new Size(w, 0);
            };
            capWidth();
            panel.Resize += (s, e) => capWidth();

            if (controls.Length > 0)
            {
                FlowLayoutPanel flow = new FlowLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    AutoSize = true,
                    FlowDirection = FlowDirection.LeftToRight,
                    WrapContents = true,
                    Margin = new Padding(0),
                    Padding = new Padding(0),
                    BackColor = palette.Layer1
                };
                flow.Controls.AddRange(controls);
                layout.Controls.Add(flow, 0, 2);
            }
            panel.Controls.Add(layout);
            return panel;
        }
    }
}
