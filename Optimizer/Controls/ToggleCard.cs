using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Small rounded ON/OFF (or OBSOLETE) pill shown beside every
    /// toggle switch, so the state is readable as text and not only
    /// from the switch position/colour. Colours are carried in its
    /// own properties because the theme tree walk recolours plain
    /// labels; the pill paints itself from these values instead.
    /// </summary>
    internal sealed class StatePill : Label {
        Color _fill = Color.Transparent;
        Color _border = Color.Transparent;
        Color _textColor = Color.Black;
        Color _surface = Color.Transparent;

        public StatePill()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            AutoSize = false;
            TextAlign = ContentAlignment.MiddleCenter;
            Margin = new Padding(0);
        }

        public void SetState(string text, Color fill, Color border, Color textColor, Color surface)
        {
            Text = text;
            _fill = fill;
            _border = border;
            _textColor = textColor;
            _surface = surface;
            BackColor = surface;
            ForeColor = textColor;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(_surface.A == 255 ? _surface
                : (Parent != null ? Parent.BackColor : ThemeManager.Current.Layer1));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = Draw.RoundedRect(r, r.Height / 2f))
            {
                using (SolidBrush b = new SolidBrush(_fill)) g.FillPath(b, path);
                using (Pen pen = new Pen(_border, Math.Max(1f, Draw.S(1.1f)))) g.DrawPath(pen, path);
            }
            g.SmoothingMode = SmoothingMode.None;
            TextRenderer.DrawText(g, Text, Font,
                new Rectangle(Draw.SI(4), 0, Math.Max(0, Width - Draw.SI(8)), Height),
                _textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>
    /// Windows 11 Settings-style row (General redesign 2026-12-19):
    /// wrapping name on the left, a visible ON/OFF pill and one large
    /// switch on the right, inside a bordered rounded card with safe
    /// padding on every side. The switch and pill are laid out from
    /// the card's right edge with a fixed safe margin, so they stay
    /// fully inside the viewport at 100/150/200% DPI. An obsolete
    /// tweak keeps its row and hover explanation, but its switch is
    /// disabled, the name gains an "(obsolete on this Windows)"
    /// suffix and the pill reads OBSOLETE instead of ON/OFF.
    /// </summary>
    public sealed partial class ToggleCard : UserControl, IThemeable {
        public event EventHandler ToggleClicked;

        bool _hover;
        bool _obsolete;
        string _baseText;
        bool _layingOut;
        readonly StatePill _state = new StatePill();
        readonly Timer _tipTimer = new Timer { Interval = 450 };

        static bool Vn { get { return OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN; } }

        public ToggleCard()
        {
            InitializeComponent();
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            this.DoubleBuffered = true;
            MinimumSize = new Size(Draw.SI(280), Draw.SI(56));

            // Manual layout (LayoutCard) instead of designer docking:
            // docking put the switch flush against the right edge,
            // where the scrollbar clipped it.
            Label.Dock = DockStyle.None;
            Label.AutoSize = false;
            Label.AutoEllipsis = false;
            Label.Font = Typography.Get(10.5f, Typography.Weight.Semibold);
            Label.TextAlign = ContentAlignment.MiddleLeft;
            Toggle.Dock = DockStyle.None;
            Toggle.Size = new Size(Draw.SI(60), Draw.SI(34));
            _state.Font = Typography.Get(9f, Typography.Weight.Semibold);
            _state.Size = new Size(Draw.SI(72), Draw.SI(30));
            _state.MinimumSize = _state.Size;
            Panel.Controls.Add(_state);
            _state.BringToFront();
            ThemeManager.SetRole(Label, TextRole.Primary);
            ThemeManager.SetRole(_state, TextRole.Primary);
            _baseText = Label.Text;

            this.IsAccessible = true;
            Label.IsAccessible = true;
            Toggle.IsAccessible = true;
            Panel.IsAccessible = true;
            _state.IsAccessible = true;

            foreach (Control c in new Control[] { Panel, Label, Toggle, _state })
            {
                c.MouseEnter += Card_MouseEnter;
                c.MouseLeave += Card_MouseLeave;
                c.MouseMove += Card_MouseMove;
            }
            _state.Click += Label_Click;

            _tipTimer.Tick += TipTimer_Tick;
            LayoutCard();
            ApplyTheme(ThemeManager.Current);
        }

        void TipTimer_Tick(object sender, EventArgs e)
        {
            _tipTimer.Stop();
            if (!_hover || Label.Tag == null) return;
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
            this.AccessibleName = display;
            Label.AccessibleName = display;
            Toggle.AccessibleName = display;
            Panel.AccessibleName = display;
            _state.AccessibleName = display;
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
        /// suffix and the pill reads OBSOLETE. Re-applied on every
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
            UpdateLabelText();
            RefreshStateText();
        }

        public void RefreshStateText()
        {
            Palette p = ThemeManager.Current;
            Color fill = CardFill;
            if (_obsolete)
            {
                _state.SetState(Vn ? "LỖI THỜI" : "OBSOLETE",
                    ColorMath.Blend(p.Warning, fill, p.IsDark ? 0.82 : 0.88),
                    p.Warning, p.Warning, fill);
            }
            else if (Toggle.Checked)
            {
                bool muted = !Enabled || !Toggle.Enabled;
                _state.SetState(Vn ? "BẬT" : "ON",
                    ColorMath.Blend(p.ToggleOn, fill, p.IsDark ? 0.78 : 0.88),
                    muted ? p.TextDisabled : p.ToggleOn,
                    muted ? p.TextDisabled : p.ToggleOnText, fill);
            }
            else
            {
                bool muted = !Enabled || !Toggle.Enabled;
                _state.SetState(Vn ? "TẮT" : "OFF",
                    p.Layer2,
                    muted ? p.TextDisabled : p.StrokeStrong,
                    muted ? p.TextDisabled : p.TextSecondary, fill);
            }
        }

        Color CardFill
        {
            get
            {
                Palette p = ThemeManager.Current;
                if (_obsolete || !Enabled) return p.Layer2;
                return _hover ? p.Layer1Hover : p.Layer1;
            }
        }

        public void ApplyTheme(Palette palette)
        {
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

        // [name ......... ON/OFF pill  switch] with safe padding on
        // every side; the name wraps instead of pushing the switch
        // out of the card.
        void LayoutCard()
        {
            if (_layingOut || Width <= 0 || Height <= 0) return;
            _layingOut = true;
            try
            {
                if (Panel.Bounds != ClientRectangle)
                    Panel.Bounds = ClientRectangle;
                int padL = Draw.SI(16);
                int padR = Draw.SI(16);
                int gap = Draw.SI(10);
                int toggleW = Draw.SI(60);
                int toggleH = Draw.SI(34);
                int stateW = Draw.SI(72);
                int stateH = Draw.SI(30);
                int toggleX = Math.Max(padL, Width - padR - toggleW);
                int stateX = Math.Max(padL, toggleX - gap - stateW);
                int labelW = Math.Max(Draw.SI(80), stateX - gap - padL);
                Toggle.Bounds = new Rectangle(toggleX,
                    Math.Max(0, (Height - toggleH) / 2), toggleW, toggleH);
                _state.Bounds = new Rectangle(stateX,
                    Math.Max(0, (Height - stateH) / 2), stateW, stateH);
                Label.Bounds = new Rectangle(padL, Draw.SI(4),
                    labelW, Math.Max(Draw.SI(24), Height - Draw.SI(8)));
            }
            finally { _layingOut = false; }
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

            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color border = _obsolete
                ? ColorMath.Blend(p.Warning, p.Stroke, 0.45)
                : (_hover && Enabled ? p.StrokeStrong : p.Stroke);
            using (GraphicsPath path = Draw.RoundedRect(r, Draw.S(10)))
            {
                using (SolidBrush b = new SolidBrush(CardFill))
                    g.FillPath(b, path);
                using (Pen pen = new Pen(border, Math.Max(1f, Draw.S(1.1f))))
                    g.DrawPath(pen, path);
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

        void SetHover(bool hover)
        {
            if (_hover == hover) return;

            _hover = hover;
            ApplyTheme(ThemeManager.Current);
            if (hover && Label.Tag != null) _tipTimer.Start();
            else { _tipTimer.Stop(); TipBubble.HideHover(Label); }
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
            // Designer rows were 42px tall with a 4px gap (dense,
            // clipped); enforce the roomier row wherever the card is
            // hosted, not only in General.
            if (Height < Draw.SI(56)) Height = Draw.SI(56);
            if (Margin.Bottom < Draw.SI(8))
                Margin = new Padding(Margin.Left, Margin.Top, Margin.Right, Draw.SI(8));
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
            // declined); the pill must show the final state.
            RefreshStateText();
        }

        private void Label_MouseLeave(object sender, EventArgs e)
        {
            Label.Font = Typography.WithStyle(Label.Font, FontStyle.Regular);
            Label.ForeColor = (_obsolete || !Enabled)
                ? ThemeManager.Current.TextSecondary
                : ThemeManager.Current.TextPrimary;
        }

        private void Label_MouseEnter(object sender, EventArgs e)
        {
            Label.Cursor = Label.Tag == null ? Cursors.Default : Cursors.Hand;
            if (Label.Tag == null) return;

            Label.Font = Typography.WithStyle(Label.Font, FontStyle.Underline);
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
