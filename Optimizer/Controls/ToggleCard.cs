using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Windows 11 Settings-style row, standard logical specs
    /// (2026-12-19 font fix): row 52, gap 8, left padding 20, label
    /// 10pt semibold, ONE integrated MoonToggle (ON/OFF text 9pt +
    /// 52x28 track, no separate pill) right-inset 16, label and
    /// switch on the same vertical centre. Manual layout in device
    /// px via Draw.SI + LayoutUtil.Arrange, AutoScaleMode None.
    /// Font root cause of the huge VN labels: form AutoScale
    /// multiplies explicit child fonts per pass and nothing ever
    /// restored the standard pt (Typography.Modernize/WithStyle
    /// preserve SizeInPoints), so PinStandardFonts() re-pins exact
    /// pt in ScaleControl/ApplyTheme/OnHandleCreated/Refresh.
    /// Obsolete: switch disabled, name suffix, state text
    /// OBSOLETE, hover kept.
    /// </summary>
    public sealed partial class ToggleCard : UserControl, IThemeable {
        public event EventHandler ToggleClicked;

        bool _hover;
        bool _obsolete;
        string _baseText;
        bool _layingOut;
        readonly Timer _tipTimer = new Timer { Interval = 650 }; // delayed: no flicker while scanning rows

        static bool Vn { get { return OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN; } }

        public ToggleCard()
        {
            InitializeComponent();
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            this.DoubleBuffered = true;
            // Children are laid out manually in device px; letting
            // AutoScale also scale them double-counted DPI.
            AutoScaleMode = AutoScaleMode.None;
            Padding = new Padding(0);
            MinimumSize = new Size(260, 46); // logical; parent scales once

            Panel.Dock = DockStyle.None;
            Panel.Margin = new Padding(0);
            Label.Dock = DockStyle.None;
            Label.AutoSize = false;
            Label.AutoEllipsis = false;
            Label.Margin = new Padding(0);
            Label.Font = Typography.Get(Typography.LabelPt, Typography.Weight.Semibold);
            Label.TextAlign = ContentAlignment.MiddleLeft;
            Toggle.Dock = DockStyle.None;
            Toggle.AutoSize = false;
            Toggle.Margin = new Padding(0);
            Toggle.Font = Typography.Get(Typography.SwitchPt, Typography.Weight.Semibold);
            ThemeManager.SetRole(Label, TextRole.Primary);
            _baseText = Label.Text;

            this.IsAccessible = true;
            Label.IsAccessible = true;
            Toggle.IsAccessible = true;
            Panel.IsAccessible = true;

            foreach (Control c in new Control[] { Panel, Label, Toggle })
            {
                c.MouseEnter += Card_MouseEnter;
                c.MouseLeave += Card_MouseLeave;
                c.MouseMove += Card_MouseMove;
            }

            _tipTimer.Tick += TipTimer_Tick;
            LayoutCard();
            ApplyTheme(ThemeManager.Current);
        }

        internal void PinStandardFonts()
        {
            Typography.Pin(Label, Typography.LabelPt, Typography.Weight.Semibold);
            Typography.Pin(Toggle, Typography.SwitchPt, Typography.Weight.Semibold);
        }

        // Bounds may AutoScale; fonts must not multiply.
        protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
        {
            base.ScaleControl(factor, specified);
            PinStandardFonts();
            MinimumSize = new Size(Draw.SI(260), Draw.SI(46));
            LayoutCard();
        }

        void TipTimer_Tick(object sender, EventArgs e)
        {
            _tipTimer.Stop();
            if (!_hover || Label.Tag == null || OverToggle()) return;
            TipBubble.ShowHover(Label, LabelText, Label.Tag.ToString());
        }

        public string LabelText
        {
            get { return _baseText ?? Label.Text; }
            set
            {
                _baseText = value;
                UpdateLabelText();
            }
        }

        void UpdateLabelText()
        {
            string display = LabelText;
            if (_obsolete)
                display += Vn ? " (đã lỗi thời trên Windows này)"
                              : " (obsolete on this Windows)";
            Label.Text = display;
            if (Label.Tag != null) AccessibleDescription = Label.Tag.ToString();
            this.AccessibleName = display;
            Label.AccessibleName = display;
            Toggle.AccessibleName = display;
            Panel.AccessibleName = display;
            LayoutCard();
        }

        public bool ToggleChecked
        {
            get { return Toggle.Checked; }
            set
            {
                Toggle.Checked = value;
                RefreshStateText();
            }
        }

        public bool IsObsolete { get { return _obsolete; } }

        /// <summary>
        /// Marks the tweak obsolete on this Windows: the switch is
        /// disabled (the card itself stays enabled so the hover/click
        /// explanation still works), the name gains the obsolete
        /// suffix and the state text reads OBSOLETE. Re-applied on every
        /// language refresh, so Translate() cannot lose it.
        /// </summary>
        public void SetObsolete(string hoverText)
        {
            _obsolete = true;
            Toggle.Enabled = false;
            // Theme walk recolours the label by role after ApplyTheme,
            // so the muted obsolete colour must be the role itself.
            ThemeManager.SetRole(Label, TextRole.Secondary);
            if (!string.IsNullOrEmpty(hoverText)) Label.Tag = hoverText;
            UpdateLabelText();
            ApplyTheme(ThemeManager.Current);
        }

        public void RefreshLanguage()
        {
            PinStandardFonts();
            UpdateLabelText();
            RefreshStateText();
        }

        public void RefreshStateText()
        {
            Toggle.StateText = _obsolete ? (Vn ? "LỖI THỜI" : "OBSOLETE")
                : Toggle.Checked ? (Vn ? "BẬT" : "ON") : string.Empty;
            Color fill = CardFill;
            BackColor = fill;
            Panel.BackColor = fill;
            Label.BackColor = fill;
            Toggle.BackColor = fill;
            LayoutCard();
            Invalidate(true);
        }

        Color CardFill
        {
            get
            {
                Palette p = ThemeManager.Current;
                if (_obsolete || !Enabled) return p.Layer2;
                if (_hover) return p.Layer1Hover;
                if (Toggle != null && Toggle.Checked)
                    return ColorMath.Blend(p.Layer1, p.ToggleOn, p.IsDark ? 0.06 : 0.03);
                return p.Layer1;
            }
        }

        public void ApplyTheme(Palette palette)
        {
            PinStandardFonts();
            Color fill = CardFill;
            BackColor = fill;
            Panel.BackColor = fill;
            Label.BackColor = fill;
            Label.ForeColor = (_obsolete || !Enabled)
                ? palette.TextSecondary : palette.TextPrimary;
            Toggle.ApplyTheme(palette);
            RefreshStateText();
            Invalidate(true);
        }

        // [name ......... ON/OFF + 52x28 switch] standard geometry:
        // left padding 20 logical, gap 8, switch right-inset 16,
        // one centre line. Arrange() keeps AutoScale from
        // re-scaling bounds; fonts are pinned exact pt, not scaled.
        void LayoutCard()
        {
            if (_layingOut || Width <= 0 || Height <= 0) return;
            _layingOut = true;
            try
            {
                LayoutUtil.Arrange(Panel, ClientRectangle);
                int padL = Draw.SI(20);
                int padR = Draw.SI(16);
                int gap = Draw.SI(8);
                Size toggleSize = Toggle.GetPreferredSize(Size.Empty);
                int toggleW = Math.Min(toggleSize.Width,
                    Math.Max(Draw.SI(MoonToggle.TrackWidthLogical), Width - padL - padR));
                int toggleH = Math.Min(Draw.SI(MoonToggle.ControlHeightLogical), Height);
                int toggleX = Width - padR - toggleW;
                int toggleY = (Height - toggleH) / 2;
                LayoutUtil.Arrange(Toggle,
                    new Rectangle(toggleX, toggleY, toggleW, toggleH));
                // Label never overlaps the switch: width is exactly
                // the space left of it (wraps to two lines in the
                // 52 row instead of running under the track).
                int labelW = Math.Max(0, toggleX - gap - padL);
                LayoutUtil.Arrange(Label, new Rectangle(padL, Draw.SI(6),
                    labelW, Math.Max(Draw.SI(20), Height - Draw.SI(12))));
                ValidateGeometry(toggleX + toggleW, toggleY + toggleH / 2);
            }
            finally { _layingOut = false; }
        }

        static readonly System.Collections.Generic.HashSet<string> _geometryLogged =
            new System.Collections.Generic.HashSet<string>();

        void ValidateGeometry(int toggleRight, int toggleCentreY)
        {
            if (!IsHandleCreated) return;
            int rightInset = Width - toggleRight;
            int centreDelta = Math.Abs(toggleCentreY - Height / 2);
            float labelPt = Label.Font != null ? Label.Font.SizeInPoints : 0f;
            float switchPt = Toggle.Font != null ? Toggle.Font.SizeInPoints : 0f;
            bool ok = Math.Abs(rightInset - Draw.SI(16)) <= 1 && centreDelta <= 1
                && Toggle.Left >= 0 && Toggle.Bottom <= Height
                && Label.Right <= Toggle.Left
                && Math.Abs(labelPt - Typography.LabelPt) < 0.01f
                && Math.Abs(switchPt - Typography.SwitchPt) < 0.01f;
            string key = (Name ?? "?") + ":" + ok + ":" + Width + "x" + Height
                + ":" + labelPt + "/" + switchPt;
            lock (_geometryLogged)
            {
                if (!_geometryLogged.Add(key)) return;
            }
            string message = "ToggleCard geometry " + (ok ? "ok " : "BAD ") + Name
                + " card=" + Bounds + " label=" + Label.Bounds
                + " labelPt=" + labelPt.ToString("0.0")
                + " toggle=" + Toggle.Bounds
                + " switchPt=" + switchPt.ToString("0.0")
                + " rightInset=" + rightInset
                + " centreDelta=" + centreDelta
                + " dpiScale=" + Draw.DpiScale.ToString("0.00");
            if (ok) AppLog.Info("ui", message);
            else AppLog.Error("ui", message);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutCard();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            LayoutCard();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = ThemeManager.Current;
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : p.WindowBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            bool isActive = !_obsolete && Enabled && Toggle != null && Toggle.Checked;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color border = _obsolete
                ? ColorMath.Blend(p.Warning, p.Stroke, 0.45)
                : (_hover && Enabled ? p.StrokeStrong : p.Stroke);
            using (GraphicsPath path = Draw.RoundedRect(r, Draw.S(10)))
            {
                using (SolidBrush b = new SolidBrush(CardFill))
                    g.FillPath(b, path);
                using (Pen pen = new Pen(border, Math.Max(1f, Draw.S(1f))))
                    g.DrawPath(pen, path);
            }

            if (isActive)
            {
                float barW = Draw.S(2.5f);
                float barPad = Draw.S(8f);
                float barH = Math.Max(Draw.S(14f), Height - barPad * 2f);
                RectangleF bar = new RectangleF(Draw.S(1.5f), (Height - barH) / 2f, barW, barH);
                using (GraphicsPath bp = Draw.RoundedRect(bar, barW / 2f))
                using (SolidBrush ab = new SolidBrush(p.IsDark ? p.ToggleOnText : p.ToggleOn))
                    g.FillPath(ab, bp);
            }
        }

        protected override void OnParentBackColorChanged(EventArgs e)
        {
            Invalidate();
            base.OnParentBackColorChanged(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            ApplyTheme(ThemeManager.Current);
        }

        bool OverToggle()
        {
            return Toggle != null && Toggle.IsHandleCreated
                && Toggle.RectangleToScreen(Toggle.ClientRectangle).Contains(Cursor.Position);
        }

        void SetHover(bool hover)
        {
            bool changed = _hover != hover;
            _hover = hover;
            if (changed) ApplyTheme(ThemeManager.Current);
            // Highlight only on hover; the explanatory tip is a
            // delayed overlay and never opens over the toggle itself.
            if (hover && Label.Tag != null && !OverToggle())
            {
                if (!TipBubble.IsOpenFor(Label) && !_tipTimer.Enabled) _tipTimer.Start();
            }
            else { _tipTimer.Stop(); TipBubble.HideHover(Label); }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && TipBubble.IsOpenFor(Label))
            {
                TipBubble.CloseAll();
                return true;
            }
            if (keyData == Keys.F1 && Label.Tag != null)
            {
                TipBubble.Toggle(Label, LabelText, Label.Tag.ToString());
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void Card_MouseEnter(object sender, EventArgs e)
        {
            SetHover(true);
        }

        private void Card_MouseMove(object sender, MouseEventArgs e)
        {
            RefreshHoverFromCursor();
        }

        private void Card_MouseLeave(object sender, EventArgs e)
        {
            RefreshHoverFromCursor();
        }

        void RefreshHoverFromCursor()
        {
            if (IsDisposed || Disposing || !IsHandleCreated || !Visible)
            {
                SetHover(false);
                return;
            }

            SetHover(RectangleToScreen(ClientRectangle).Contains(Cursor.Position));
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            SetHover(true);
            base.OnMouseEnter(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            RefreshHoverFromCursor();
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            RefreshHoverFromCursor();
            base.OnMouseLeave(e);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            _tipTimer.Stop();
            TipBubble.HideHover(Label);
            base.OnHandleDestroyed(e);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Draw.UpdateDpiScale(this);
            PinStandardFonts();
            // Standard row 52 logical / gap 8 wherever hosted.
            // Height is device px here; Arrange avoids AutoScale
            // re-scaling a user-set height. Margin bottom is exactly
            // the standard gap, not a designer/AutoScale leftover.
            MinimumSize = new Size(Draw.SI(260), Draw.SI(46));
            if (Height != Draw.SI(46))
                LayoutUtil.Arrange(this,
                    new Rectangle(Left, Top, Width, Draw.SI(46)));
            if (Margin.Bottom != Draw.SI(6))
                Margin = new Padding(Margin.Left, Margin.Top, Margin.Right, Draw.SI(6));
            LayoutCard();
            RefreshHoverFromCursor();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            RefreshHoverFromCursor();
        }

        private void Toggle_CheckedChanged(object sender, EventArgs e)
        {
            RefreshStateText();
            if (ToggleClicked != null) ToggleClicked(sender, e);
            // A handler may have reverted the switch (confirmation
            // declined); the state text must show the final state.
            RefreshStateText();
        }

        private void Label_MouseLeave(object sender, EventArgs e)
        {
            // Colour only: changing the font (underline) reflows the
            // text and makes the row appear to jump on hover.
            Label.ForeColor = (_obsolete || !Enabled)
                ? ThemeManager.Current.TextSecondary
                : ThemeManager.Current.TextPrimary;
        }

        private void Label_MouseEnter(object sender, EventArgs e)
        {
            Label.Cursor = Label.Tag == null ? Cursors.Default : Cursors.Hand;
            if (Label.Tag == null) return;

            Label.ForeColor = ThemeManager.Current.ToggleOnText;
        }

        private void Label_Click(object sender, EventArgs e)
        {
            if (Label.Tag == null) return;
            TipBubble.Toggle(Label, LabelText, Label.Tag.ToString());
        }

        private void Label_MouseHover(object sender, EventArgs e)
        {
            Label_MouseEnter(sender, e);
        }
    }
}
