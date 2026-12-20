using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// App logo drawn in code: an original stylized white mask with red accents
    /// on a dark rounded square (no downloaded/trademarked artwork). Replaces
    /// the old purple checkmark. The exe/taskbar icon (optimizer.ico,
    /// csproj ApplicationIcon) was regenerated from this same drawing in
    /// Remaining Batch R3 (16-256 px, scripts/generate-optimizer-ico.py);
    /// keep the two in sync when the drawing changes.
    /// </summary>
    internal static class LogoArt {
        sealed class State {
            public Image OwnedImage;
            public bool Hooked;
        }

        static Bitmap _cached;
        static readonly object _sync = new object();
        static readonly ConditionalWeakTable<PictureBox, State> _states = new ConditionalWeakTable<PictureBox, State>();

        internal static void Apply(PictureBox box)
        {
            if (box == null || box.IsDisposed) return;
            State state = _states.GetValue(box, key => new State());
            if (!state.Hooked)
            {
                state.Hooked = true;
                box.Disposed += Box_Disposed;
            }
            Bitmap copy;
            lock (_sync)
            {
                if (_cached == null) _cached = Create(256);
                copy = new Bitmap(_cached);
            }
            Image previous = state.OwnedImage;
            box.Image = copy;
            box.BackColor = Color.Transparent;
            state.OwnedImage = copy;
            if (previous != null) previous.Dispose();
        }

        static void Box_Disposed(object sender, EventArgs e)
        {
            State state;
            if (!_states.TryGetValue((PictureBox)sender, out state)) return;
            if (state.OwnedImage != null)
            {
                state.OwnedImage.Dispose();
                state.OwnedImage = null;
            }
        }

        static GraphicsPath Rounded(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        static Bitmap Create(int size)
        {
            Bitmap bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float s = size;
                using (GraphicsPath badge = Rounded(new RectangleF(s * 0.03f, s * 0.03f, s * 0.94f, s * 0.94f), s * 0.20f))
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(255, 15, 23, 42)))
                using (Pen rim = new Pen(Color.FromArgb(255, 56, 189, 248), s * 0.022f))
                {
                    g.FillPath(bg, badge);
                    g.DrawPath(rim, badge);
                }
                using (GraphicsPath mask = new GraphicsPath())
                {
                    mask.AddBezier(s * 0.50f, s * 0.14f, s * 0.72f, s * 0.16f, s * 0.80f, s * 0.30f, s * 0.78f, s * 0.48f);
                    mask.AddBezier(s * 0.78f, s * 0.48f, s * 0.76f, s * 0.68f, s * 0.64f, s * 0.84f, s * 0.50f, s * 0.88f);
                    mask.AddBezier(s * 0.50f, s * 0.88f, s * 0.36f, s * 0.84f, s * 0.24f, s * 0.68f, s * 0.22f, s * 0.48f);
                    mask.AddBezier(s * 0.22f, s * 0.48f, s * 0.20f, s * 0.30f, s * 0.28f, s * 0.16f, s * 0.50f, s * 0.14f);
                    mask.CloseFigure();
                    using (SolidBrush white = new SolidBrush(Color.FromArgb(255, 245, 247, 250)))
                        g.FillPath(white, mask);
                }
                Color dark = Color.FromArgb(255, 15, 23, 42);
                Color accentRim = Color.FromArgb(255, 37, 99, 235);
                using (SolidBrush darkBrush = new SolidBrush(dark))
                using (Pen accentPen = new Pen(accentRim, s * 0.030f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                using (Pen nosePen = new Pen(Color.FromArgb(255, 180, 190, 205), s * 0.018f))
                {
                    g.FillEllipse(darkBrush, s * 0.32f, s * 0.40f, s * 0.13f, s * 0.055f);
                    g.FillEllipse(darkBrush, s * 0.55f, s * 0.40f, s * 0.13f, s * 0.055f);
                    g.DrawArc(accentPen, s * 0.30f, s * 0.33f, s * 0.17f, s * 0.10f, 200, 140);
                    g.DrawArc(accentPen, s * 0.53f, s * 0.33f, s * 0.17f, s * 0.10f, 200, 140);
                    g.DrawLine(nosePen, s * 0.50f, s * 0.47f, s * 0.47f, s * 0.60f);
                    g.DrawArc(accentPen, s * 0.34f, s * 0.56f, s * 0.32f, s * 0.20f, 15, 150);
                    g.DrawLine(accentPen, s * 0.28f, s * 0.58f, s * 0.33f, s * 0.66f);
                    g.DrawLine(accentPen, s * 0.72f, s * 0.58f, s * 0.67f, s * 0.66f);
                }
            }
            return bmp;
        }
    }
}
