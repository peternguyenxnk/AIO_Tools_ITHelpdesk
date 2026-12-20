using System.Drawing;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Shared grouped-section layout for the 1.1 panels (App Install
    /// Control, Microsoft 365, Central Monitoring): a bordered panel
    /// with a colored title, a short description and a wrapping flow
    /// of controls. One implementation instead of a copy per panel.
    /// </summary>
    internal static class GroupedPanelUi {
        internal static Panel Group(string title, string description,
            Color accent, params Control[] controls)
        {
            Panel panel = new Panel
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(4),
                Padding = new Padding(10, 6, 10, 6)
            };
            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            layout.Controls.Add(new Label
            {
                Text = title,
                Dock = DockStyle.Fill,
                AutoSize = false,
                ForeColor = accent,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            }, 0, 0);
            layout.Controls.Add(new Label
            {
                Text = description,
                Dock = DockStyle.Fill,
                AutoSize = false,
                Font = new Font("Segoe UI", 8.5f),
                TextAlign = ContentAlignment.TopLeft
            }, 0, 1);
            if (controls.Length > 0)
            {
                FlowLayoutPanel flow = new FlowLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    AutoSize = false,
                    WrapContents = true,
                    Margin = new Padding(0),
                    Padding = new Padding(0)
                };
                flow.Controls.AddRange(controls);
                layout.Controls.Add(flow, 0, 2);
            }
            panel.Controls.Add(layout);
            return panel;
        }
    }
}
