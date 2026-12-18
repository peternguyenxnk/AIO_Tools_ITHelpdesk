using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Interactive Windows 11 CIS Benchmark Panel with live compliance score,
    /// per-control impact/risk comments, System Restore Point creation, and Restore Defaults rollback.
    /// </summary>
    public sealed class CisBenchmarkPanel : UserControl, IThemeable {
        sealed class BufferedListView : ListView {
            public BufferedListView()
            {
                DoubleBuffered = true;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            }
        }

        Panel _headerCard;
        Label _scoreTitleLbl;
        Label _scoreValueLbl;
        MoonProgress _scoreProgress;
        FluentButton _rescanBtn;
        FluentButton _selectSafeBtn;
        FluentButton _restorePointBtn;
        FluentButton _applySelectedBtn;
        FluentButton _restoreDefaultsBtn;

        BufferedListView _table;

        Panel _impactCard;
        Label _impactHeaderLbl;
        RichTextBox _impactBox;

        readonly List<CisBenchmarkHelper.CisControl> _controls = CisBenchmarkHelper.GetWindows11Controls();

        public CisBenchmarkPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;

            BuildUi();
            ApplyTheme(ThemeManager.Current);
            RescanLiveCompliance();
        }

        void BuildUi()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10))
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(102))); // Score & Action Header
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));          // CIS Checklist Table
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(160))); // Impact & Warning Inspector
            Controls.Add(root);

            // ===== ROW 0: SCORE & ACTION BAR =====
            _headerCard = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(Draw.SI(12), Draw.SI(8), Draw.SI(12), Draw.SI(8)),
                BorderStyle = BorderStyle.FixedSingle
            };
            var hdrGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3
            };
            hdrGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            hdrGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(26)));
            hdrGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(14)));
            hdrGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(40)));
            _headerCard.Controls.Add(hdrGrid);

            var topLine = new Panel { Dock = DockStyle.Fill };
            _scoreTitleLbl = new Label
            {
                Text = "CIS Benchmark for Windows 11 — Live Compliance Score",
                Dock = DockStyle.Left,
                AutoSize = true,
                Font = Typography.Get(10f, Typography.Weight.Semibold)
            };
            _scoreValueLbl = new Label
            {
                Text = "0 / 0 Passed (0%)",
                Dock = DockStyle.Right,
                AutoSize = true,
                Font = Typography.Get(10f, Typography.Weight.Semibold)
            };
            topLine.Controls.Add(_scoreTitleLbl);
            topLine.Controls.Add(_scoreValueLbl);
            hdrGrid.Controls.Add(topLine, 0, 0);

            _scoreProgress = new MoonProgress
            {
                Dock = DockStyle.Fill,
                Minimum = 0,
                Maximum = 100,
                Value = 0
            };
            hdrGrid.Controls.Add(_scoreProgress, 0, 1);

            var btnBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, Draw.SI(6), 0, 0)
            };

            _rescanBtn = MakeButton("Re-Scan System", 130, () => RescanLiveCompliance());
            _selectSafeBtn = MakeButton("Select Safe L1 Only", 155, () => SelectSafeL1Only());
            _restorePointBtn = MakeButton("Create Restore Point", 165, () => CreateRestorePointClicked());
            _applySelectedBtn = MakeButton("Apply Checked CIS", 155, () => ApplyCheckedControls());
            _restoreDefaultsBtn = MakeButton("Restore Defaults", 145, () => RestoreAllDefaults());

            btnBar.Controls.AddRange(new Control[]
            {
                _rescanBtn, _selectSafeBtn, _restorePointBtn, _applySelectedBtn, _restoreDefaultsBtn
            });
            hdrGrid.Controls.Add(btnBar, 0, 2);
            root.Controls.Add(_headerCard, 0, 0);

            // ===== ROW 1: CIS BENCHMARK CHECKLIST TABLE =====
            _table = new BufferedListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                CheckBoxes = true,
                FullRowSelect = true,
                HideSelection = false,
                OwnerDraw = true,
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(0, Draw.SI(8), 0, Draw.SI(8)),
                Font = Typography.Get(10F, Typography.Weight.Regular)
            };
            _table.Columns.Add("[✓] CIS ID", Draw.SI(105));
            _table.Columns.Add("Lvl", Draw.SI(48));
            _table.Columns.Add("Status", Draw.SI(75));
            _table.Columns.Add("Risk", Draw.SI(72));
            _table.Columns.Add("CIS Control Setting", Draw.SI(320));
            _table.Columns.Add("Current Value", Draw.SI(135));
            _table.Columns.Add("Impact Summary (Read Before Checking!)", Draw.SI(280));
            _table.Resize += (s, e) => StretchLastColumn(_table);
            _table.HandleCreated += (s, e) => StretchLastColumn(_table);

            _table.DrawColumnHeader += Table_DrawColumnHeader;
            _table.DrawItem += (s, e) => { };
            _table.DrawSubItem += Table_DrawSubItem;
            _table.SelectedIndexChanged += (s, e) => UpdateImpactInspector();

            root.Controls.Add(_table, 0, 1);

            // ===== ROW 2: IMPACT & RISK EXPLANATION INSPECTOR =====
            _impactCard = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(Draw.SI(10), Draw.SI(8), Draw.SI(10), Draw.SI(8)),
                BorderStyle = BorderStyle.FixedSingle
            };
            _impactHeaderLbl = new Label
            {
                Text = "CIS Control Explanation, Side-Effects & Registry Location (Read Before Applying):",
                Dock = DockStyle.Top,
                AutoSize = true,
                Font = Typography.Get(9.5f, Typography.Weight.Semibold),
                Padding = new Padding(0, 0, 0, Draw.SI(4))
            };
            _impactBox = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                Font = Typography.GetMono(9.5f, FontStyle.Regular),
                DetectUrls = false
            };
            _impactCard.Controls.Add(_impactBox);
            _impactCard.Controls.Add(_impactHeaderLbl);
            root.Controls.Add(_impactCard, 0, 2);
        }

        FluentButton MakeButton(string text, int width, Action onClick)
        {
            var btn = new FluentButton
            {
                Text = text,
                Width = Draw.SI(width),
                Height = Draw.SI(31),
                Margin = new Padding(0, 0, Draw.SI(8), 0)
            };
            btn.Click += (s, e) => onClick();
            return btn;
        }

        static void StretchLastColumn(ListView lv)
        {
            if (lv.Columns.Count == 0 || lv.ClientSize.Width <= 0) return;
            int used = 0;
            for (int i = 0; i < lv.Columns.Count - 1; i++) used += lv.Columns[i].Width;
            int last = lv.ClientSize.Width - used - SystemInformation.VerticalScrollBarWidth;
            if (last > Draw.SI(120)) lv.Columns[lv.Columns.Count - 1].Width = last;
        }

        void Table_DrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            Palette p = ThemeManager.Current;
            using (SolidBrush bg = new SolidBrush(p.Layer2))
            using (Pen line = new Pen(p.Stroke))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
                e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            }
            Rectangle r = new Rectangle(e.Bounds.X + Draw.SI(6), e.Bounds.Y, Math.Max(0, e.Bounds.Width - Draw.SI(8)), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, Typography.Get(9.5f, Typography.Weight.Semibold), r, p.TextSecondary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        void Table_DrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            Palette p = ThemeManager.Current;
            var ctrl = e.Item.Tag as CisBenchmarkHelper.CisControl;
            Color bg = e.Item.Selected ? p.Selection : (e.ItemIndex % 2 == 0 ? p.Layer1 : p.WindowBg);
            using (SolidBrush b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, e.Bounds);

            const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

            if (e.ColumnIndex == 0)
            {
                int box = Draw.SI(14);
                Rectangle boxRect = new Rectangle(e.Bounds.X + Draw.SI(6), e.Bounds.Y + (e.Bounds.Height - box) / 2, box, box);
                using (SolidBrush fb = new SolidBrush(e.Item.Checked ? p.Accent : p.InputFill))
                using (Pen bp = new Pen(e.Item.Checked ? p.Accent : p.StrokeStrong))
                {
                    e.Graphics.FillRectangle(fb, boxRect);
                    e.Graphics.DrawRectangle(bp, boxRect);
                }
                if (e.Item.Checked)
                {
                    TextRenderer.DrawText(e.Graphics, "✓", Typography.Get(8f, Typography.Weight.Semibold), boxRect, p.OnAccent,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                Rectangle tr = new Rectangle(boxRect.Right + Draw.SI(6), e.Bounds.Y, Math.Max(0, e.Bounds.Right - boxRect.Right - Draw.SI(8)), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Typography.Get(9F, Typography.Weight.Semibold), tr, p.AccentText, flags);
                return;
            }

            Color fg = p.TextPrimary;
            Font font = Typography.Get(9F, Typography.Weight.Regular);

            if (e.ColumnIndex == 2 && ctrl != null)
            {
                fg = ctrl.IsCompliant ? Color.FromArgb(34, 197, 94) : Color.FromArgb(248, 113, 113);
                font = Typography.Get(9F, Typography.Weight.Semibold);
            }
            else if (e.ColumnIndex == 3 && ctrl != null)
            {
                fg = ctrl.RiskLevel == "High"
                    ? Color.FromArgb(248, 113, 113)
                    : (ctrl.RiskLevel == "Medium" ? Color.FromArgb(245, 158, 11) : Color.FromArgb(34, 197, 94));
                font = Typography.Get(8.5f, Typography.Weight.Semibold);
            }
            else if (e.ColumnIndex == 6)
            {
                fg = p.TextSecondary;
            }

            Rectangle rect = new Rectangle(e.Bounds.X + Draw.SI(6), e.Bounds.Y, Math.Max(0, e.Bounds.Width - Draw.SI(8)), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, font, rect, fg, flags);
        }

        void RescanLiveCompliance()
        {
            CisBenchmarkHelper.ProbeAll(_controls);

            int passed = _controls.Count(c => c.IsCompliant);
            int total = _controls.Count;
            int pct = total > 0 ? (int)Math.Round(passed * 100.0 / total) : 0;

            _scoreValueLbl.Text = string.Format(CultureInfo.InvariantCulture, "{0} / {1} Passed ({2}%)", passed, total, pct);
            _scoreProgress.Value = pct;

            _table.BeginUpdate();
            _table.Items.Clear();
            foreach (var c in _controls)
            {
                var item = new ListViewItem(c.CisId)
                {
                    Checked = false,
                    Tag = c
                };
                item.SubItems.Add(c.Level);
                item.SubItems.Add(c.IsCompliant ? "PASS" : "FAIL");
                item.SubItems.Add(c.RiskLevel);
                item.SubItems.Add(c.Title);
                item.SubItems.Add(c.CurrentValueText ?? "-");
                item.SubItems.Add(c.ImpactComment);
                _table.Items.Add(item);
            }
            if (_table.Items.Count > 0) _table.Items[0].Selected = true;
            _table.EndUpdate();

            UpdateImpactInspector();
        }

        void SelectSafeL1Only()
        {
            foreach (ListViewItem item in _table.Items)
            {
                var c = item.Tag as CisBenchmarkHelper.CisControl;
                if (c != null)
                {
                    item.Checked = (!c.IsCompliant && c.Level == "L1" && c.RiskLevel == "Low");
                }
            }
            _table.Invalidate();
        }

        void CreateRestorePointClicked()
        {
            string msg;
            bool ok = CisBenchmarkHelper.CreateSystemRestorePoint("AIO Tools IT Helpdesk — Pre-CIS Benchmark", out msg);
            FluentMessageBox.Show(this, msg, "System Restore Point", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        void ApplyCheckedControls()
        {
            var selected = new List<CisBenchmarkHelper.CisControl>();
            foreach (ListViewItem item in _table.Items)
            {
                if (item.Checked && item.Tag is CisBenchmarkHelper.CisControl c)
                {
                    selected.Add(c);
                }
            }

            if (selected.Count == 0)
            {
                FluentMessageBox.Show(this, "Check one or more CIS controls first (or click 'Select Safe L1 Only').", "CIS Benchmark", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var highRisk = selected.Where(c => c.RiskLevel == "High").ToList();
            if (highRisk.Count > 0)
            {
                string warn = "You selected HIGH IMPACT control(s):\n- " + string.Join("\n- ", highRisk.Select(h => h.CisId + " " + h.Title)) + "\n\nAre you sure you want to apply them?";
                if (FluentMessageBox.Show(this, warn, "High Impact Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                {
                    return;
                }
            }

            int okCount = 0;
            int failCount = 0;
            foreach (var c in selected)
            {
                string err;
                if (CisBenchmarkHelper.ApplyControl(c, out err)) okCount++;
                else failCount++;
            }

            RescanLiveCompliance();
            FluentMessageBox.Show(this,
                string.Format(CultureInfo.InvariantCulture, "Applied {0} CIS control(s). Failed: {1}.", okCount, failCount),
                "CIS Benchmark Applied", MessageBoxButtons.OK, failCount == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        void RestoreAllDefaults()
        {
            if (FluentMessageBox.Show(this,
                "Restore all listed CIS Benchmark settings back to Windows default values?\n\nUse this if a hardening setting caused an app, printer, or legacy share issue.",
                "Restore Windows Defaults", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }

            int restored = 0;
            foreach (var c in _controls)
            {
                string err;
                if (CisBenchmarkHelper.RestoreControlDefault(c, out err)) restored++;
            }

            RescanLiveCompliance();
            FluentMessageBox.Show(this,
                string.Format(CultureInfo.InvariantCulture, "Restored {0} setting(s) to Windows defaults. A reboot is recommended.", restored),
                "Restore Defaults Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void UpdateImpactInspector()
        {
            Palette p = ThemeManager.Current;
            _impactBox.Clear();
            if (_table.SelectedItems.Count == 0) return;

            var c = _table.SelectedItems[0].Tag as CisBenchmarkHelper.CisControl;
            if (c == null) return;

            AppendLine("CIS " + c.CisId + " [" + c.Level + " / Risk: " + c.RiskLevel + "] — " + c.Title, p.AccentText, true);
            AppendLine("Status: " + (c.IsCompliant ? "PASS (Compliant)" : "FAIL (Non-Compliant)") + "   |   Current Value: " + c.CurrentValueText,
                c.IsCompliant ? Color.FromArgb(34, 197, 94) : Color.FromArgb(248, 113, 113), true);
            AppendLine("Registry / Service: " + c.RegistryDisplayPath, p.TextSecondary, false);
            AppendLine("Impact & Guidance:  " + c.ImpactComment, p.TextPrimary, false);
        }

        void AppendLine(string text, Color color, bool bold)
        {
            int start = _impactBox.TextLength;
            _impactBox.AppendText(text + "\r\n");
            _impactBox.Select(start, text.Length);
            _impactBox.SelectionColor = color;
            _impactBox.SelectionFont = Typography.GetMono(9.5f, bold ? FontStyle.Bold : FontStyle.Regular);
            _impactBox.Select(_impactBox.TextLength, 0);
        }

        public void ApplyTheme(Palette palette)
        {
            BackColor = palette.WindowBg;
            ForeColor = palette.TextPrimary;

            _headerCard.BackColor = palette.Layer1;
            _scoreTitleLbl.ForeColor = palette.TextPrimary;
            _scoreValueLbl.ForeColor = palette.AccentText;
            _scoreProgress.ApplyTheme(palette);

            _table.BackColor = palette.Layer1;
            _table.ForeColor = palette.TextPrimary;
            ThemeManager.ThemeScrollbars(_table);
            _table.Invalidate();

            _impactCard.BackColor = palette.Layer1;
            _impactHeaderLbl.ForeColor = palette.TextPrimary;
            _impactBox.BackColor = palette.Layer1;
            _impactBox.ForeColor = palette.TextPrimary;

            foreach (var btn in new[] { _rescanBtn, _selectSafeBtn, _restorePointBtn, _applySelectedBtn, _restoreDefaultsBtn })
            {
                btn.ApplyTheme(palette);
            }

            UpdateImpactInspector();
            Invalidate();
        }
    }
}
