using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Windows 11 style toggle switch with integrated ON/OFF text
    /// (standard sizing 2026-12-19): one control paints the state
    /// text immediately left of a 52x28 logical track - no separate
    /// pill. ON is palette ToggleOn blue, OFF neutral slate, disabled
    /// muted but readable. Track+text share one vertical centre and
    /// stay inside the control bounds at any DPI.
    /// </summary>
    public sealed class MoonToggle : CheckBox, IThemeable {
        bool solidStyle = true;
        bool _hover;
        bool _pressed;
        string _stateText = string.Empty;

        /// <summary>ON/OFF (or OBSOLETE) text painted left of the track.</summary>
        public string StateText
        {
            get { return _stateText; }
            set { _stateText = value ?? string.Empty; Invalidate(); }
        }

        // Slim modern Fluent switch geometry (96 DPI px). Hosts size the
        // control from PreferredSize; painting scales once via Draw.S.
        internal const int TrackWidthLogical = 42;
        internal const int TrackHeightLogical = 22;
        internal const int TextGapLogical = 8;
        internal const int ControlHeightLogical = 28;

        [Browsable(true)]
        public override string Text
        {
            get { return base.Text; }
            set { }
        }

        [DefaultValue(true)]
        public bool SolidStyle
        {
            get { return solidStyle; }
            set
            {
                solidStyle = value;
                this.Invalidate();
            }
        }

        public MoonToggle()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            this.DoubleBuffered = true;
            // Logical px: created before form AutoScale, which scales
            // MinimumSize once. Draw.SI here would double-scale.
            this.AutoSize = false;
            this.MinimumSize = new Size(TrackWidthLogical, ControlHeightLogical);
            // Standard switch text 9pt semibold. Point size is exact
            // at any DPI; never Draw.SI-multiplied.
            this.Font = Typography.Get(Typography.SwitchPt, Typography.Weight.Semibold);
            this.Cursor = Cursors.Hand;
        }

        // AutoScale multiplies explicit fonts on every pass; the
        // inflated pt then made GetPreferredSize measure a huge
        // ON/OFF text, pushing the track out of the row (separate
        // TAT pill / clipped switch). Bounds may scale, font may not.
        protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
        {
            base.ScaleControl(factor, specified);
            Typography.Pin(this, Typography.SwitchPt, Typography.Weight.Semibold);
            MinimumSize = new Size(Draw.SI(TrackWidthLogical), Draw.SI(ControlHeightLogical));
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Draw.UpdateDpiScale(this);
            Typography.Pin(this, Typography.SwitchPt, Typography.Weight.Semibold);
            MinimumSize = new Size(Draw.SI(TrackWidthLogical), Draw.SI(ControlHeightLogical));
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            int textW = _stateText.Length == 0 ? 0
                : TextRenderer.MeasureText(_stateText, Font).Width + Draw.SI(TextGapLogical);
            return new Size(textW + Draw.SI(TrackWidthLogical),
                Math.Max(Draw.SI(ControlHeightLogical), Font.Height));
        }

        public void ApplyTheme(Palette palette)
        {
            // Theme refresh must restore the standard 9pt, never
            // preserve an AutoScale-inflated size.
            Typography.Pin(this, Typography.SwitchPt, Typography.Weight.Semibold);
            if (Parent != null) BackColor = Parent.BackColor;
            Invalidate();
        }

        protected override void OnParentBackColorChanged(EventArgs e)
        {
            if (Parent != null) BackColor = Parent.BackColor;
            base.OnParentBackColorChanged(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            if (!Enabled) { _hover = false; _pressed = false; }
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }
        protected override void OnMouseEnter(EventArgs eventargs) { _hover = true; Invalidate(); base.OnMouseEnter(eventargs); }
        protected override void OnMouseLeave(EventArgs eventargs) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(eventargs); }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (mevent.Button == MouseButtons.Left) { _pressed = true; Invalidate(); }
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Palette p = ThemeManager.Current;
            Graphics g = pevent.Graphics;
            Color surface = Parent != null ? Parent.BackColor : p.WindowBg;
            g.Clear(surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Standard 52x28 logical track, right-aligned inside the
            // control; state text sits left of it on the same centre
            // line. Nothing paints past the control's right edge.
            float inset = Math.Max(1.5f, Draw.S(1.5f));
            float trackW = Math.Min(Draw.S(TrackWidthLogical), Width - inset * 2);
            float trackH = Math.Min(Draw.S(TrackHeightLogical), Height - inset * 2);
            if (trackW < 10f || trackH < 8f) return;
            float x = Width - inset - trackW;
            float y = (Height - trackH) / 2f;
            RectangleF track = new RectangleF(x, y, trackW, trackH);
            float radius = trackH / 2f;

            float knob = trackH * (_pressed && Enabled ? 0.78f : (_hover && Enabled ? 0.74f : 0.70f));
            float knobY = y + (trackH - knob) / 2f;
            float knobInset = (trackH - knob) / 2f;

            Color fill, stroke, knobColor;
            if (Checked)
            {
                fill = !Enabled
                    ? ColorMath.Blend(p.ToggleOn, surface, 0.55)
                    : (_pressed ? p.ToggleOnPressed : (_hover ? p.ToggleOnHover : p.ToggleOn));
                stroke = p.IsDark && Enabled ? p.ToggleOnText : fill;
                knobColor = !Enabled
                    ? ColorMath.Blend(p.ToggleOnKnob, surface, 0.35)
                    : p.ToggleOnKnob;
            }
            else
            {
                fill = !Enabled
                    ? ColorMath.Blend(p.ToggleOffTrack, surface, 0.45)
                    : (_hover ? ColorMath.Blend(p.ToggleOffTrack, p.StrokeStrong, 0.35) : p.ToggleOffTrack);
                stroke = Enabled ? p.ToggleOff : p.TextDisabled;
                knobColor = Enabled ? p.ToggleOffKnob : p.TextDisabled;
            }

            using (GraphicsPath path = Draw.RoundedRect(track, radius))
            {
                using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, path);
                using (Pen pen = new Pen(stroke, Math.Max(1f, Draw.S(1f)))) g.DrawPath(pen, path);
                using (SolidBrush b = new SolidBrush(knobColor))
                {
                    float knobX = Checked
                        ? track.Right - knobInset - knob
                        : track.X + knobInset;
                    g.FillEllipse(b, knobX, knobY, knob, knob);
                }
            }

            if (_stateText.Length > 0)
            {
                Color textColor = !Enabled ? p.TextDisabled
                    : (Checked ? p.ToggleOnText : p.TextSecondary);
                int textRight = (int)Math.Floor(x - Draw.S(TextGapLogical));
                if (textRight > 0)
                    TextRenderer.DrawText(g, _stateText, Font,
                        new Rectangle(0, 0, textRight, Height), textColor,
                        TextFormatFlags.Right | TextFormatFlags.VerticalCenter
                        | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }

            if (Focused && ShowFocusCues && Enabled)
            {
                RectangleF ring = RectangleF.Inflate(track, inset * 0.75f, inset * 0.75f);
                using (GraphicsPath path = Draw.RoundedRect(ring, radius + inset * 0.75f))
                using (Pen pen = new Pen(p.TextPrimary, Math.Max(1f, Draw.S(1.5f))))
                {
                    g.DrawPath(pen, path);
                }
            }
        }
    }
}
