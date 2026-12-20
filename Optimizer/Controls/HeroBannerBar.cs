using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Modern contextual Hero Banner with subtle accent gradient and interactive
    /// Sub-Tab pills for grouped SidebarNav.NavHub workspaces.
    /// Hidden automatically on Overview so OverviewPanel preserves its original 6-section layout.
    /// </summary>
    public sealed class HeroBannerBar : Control, IThemeable {
        TabControl _tabs;
        SidebarNav.NavHub _hub;
        TabPage _activePage;
        int _hoverPill = -1;
        readonly List<TabPage> _livePages = new List<TabPage>();
        readonly List<Rectangle> _pillRects = new List<Rectangle>();
        Control _rightAccessory;

        public event Action<TabPage> SubTabSelected;

        static bool IsVn
        {
            get { return OptionsHelper.CurrentOptions != null && OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN; }
        }

        public HeroBannerBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            Dock = DockStyle.Top;
            Height = Draw.SI(88);
        }

        public void Attach(TabControl tabs)
        {
            _tabs = tabs;
        }

        public void SetRightAccessory(Control control)
        {
            if (_rightAccessory != null && _rightAccessory != control)
                Controls.Remove(_rightAccessory);
            _rightAccessory = control;
            if (_rightAccessory != null && !Controls.Contains(_rightAccessory))
                Controls.Add(_rightAccessory);
            LayoutAccessory();
        }

        public void SetContext(SidebarNav.NavHub hub, TabPage activePage)
        {
            _hub = hub;
            _activePage = activePage;
            _hoverPill = -1;
            _livePages.Clear();
            if (_hub != null && _tabs != null)
            {
                foreach (TabPage p in _hub.Pages)
                {
                    if (p != null && _tabs.TabPages.Contains(p))
                        _livePages.Add(p);
                }
            }

            bool hasSubTabs = _livePages.Count > 1;
            int targetHeight = hasSubTabs ? Draw.SI(128) : Draw.SI(86);
            if (Height != targetHeight) Height = targetHeight;

            ComputePillRects();
            LayoutAccessory();
            Invalidate();
        }

        public void ApplyTheme(Palette palette)
        {
            BackColor = palette.WindowBg;
            ForeColor = palette.TextPrimary;
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ComputePillRects();
            LayoutAccessory();
            Invalidate();
        }

        void LayoutAccessory()
        {
            if (_rightAccessory == null || _rightAccessory.IsDisposed) return;
            int marginX = Draw.SI(20);
            int marginTop = Draw.SI(12);
            int cardRight = Width - marginX;
            int w = Math.Min(Draw.SI(220), Math.Max(Draw.SI(120), Width / 4));
            _rightAccessory.Width = w;
            int x = Math.Max(marginX + Draw.SI(260), cardRight - w - Draw.SI(18));
            int y = marginTop + Draw.SI(20);
            _rightAccessory.Location = new Point(x, y);
        }

        void ComputePillRects()
        {
            _pillRects.Clear();
            if (_livePages.Count <= 1 || Width <= 0) return;

            int marginX = Draw.SI(20);
            int padX = Draw.SI(16);
            int x = marginX + padX;
            int y = Draw.SI(12) + Draw.SI(72);
            int pillH = Draw.SI(28);
            int gap = Draw.SI(8);
            int maxRight = Width - marginX - padX;
            Font pillFont = Typography.Get(9.5f, Typography.Weight.Semibold);

            foreach (TabPage p in _livePages)
            {
                string label = GetSubTabLabel(p);
                Size measured = TextRenderer.MeasureText(label, pillFont);
                int pillW = Math.Max(Draw.SI(72), measured.Width + Draw.SI(22));
                if (x + pillW > maxRight && x > marginX + padX)
                {
                    // Keep single clean row; clamp width if window is narrow
                    pillW = Math.Max(Draw.SI(56), maxRight - x);
                }
                _pillRects.Add(new Rectangle(x, y, pillW, pillH));
                x += pillW + gap;
            }
        }

        static string GetSubTabLabel(TabPage p)
        {
            if (p == null) return string.Empty;
            bool vn = IsVn;
            // Friendly, clear sub-tab labels while keeping exact original tabs underneath
            switch (p.Name)
            {
                case "integratorTab": return vn ? "Shell & Phông chữ" : "Shell & Fonts";
                case "fileHandlesTab": return vn ? "Mở khóa tệp" : "File Unlocker";
                case "appsTab": return vn ? "Cài ứng dụng" : "App Installer";
                case "appsHostTab": return vn ? "Cài đặt, Portable & Bản quyền" : "Apps, Portable & License";
                case "portableAppsTab": return vn ? "Ứng dụng Portable" : "Portable Apps";
                case "modernAppsTab": return vn ? "UWP, Startup & Autoruns" : "UWP, Startup & Autoruns";
                case "cleanupFilesHostTab": return vn ? "Dọn dẹp, Mở khóa & Khôi phục tệp" : "Cleanup, Unlocker & Recovery";
                case "diagnosticsTab": return vn ? "Chẩn đoán & Lệnh sự cố" : "Diagnostics & Useful Commands";
                case "registryFixerTab": return vn ? "Sửa Registry" : "Registry Fixes";
                default: return p.Text ?? p.Name;
            }
        }

        int HitTestPill(Point pt)
        {
            for (int i = 0; i < _pillRects.Count; i++)
                if (_pillRects[i].Contains(pt)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int hit = HitTestPill(e.Location);
            if (hit != _hoverPill)
            {
                _hoverPill = hit;
                Cursor = hit >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverPill != -1)
            {
                _hoverPill = -1;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            int hit = HitTestPill(e.Location);
            if (hit >= 0 && hit < _livePages.Count)
            {
                TabPage target = _livePages[hit];
                if (_tabs != null && _tabs.TabPages.Contains(target))
                    _tabs.SelectedTab = target;
                SubTabSelected?.Invoke(target);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = ThemeManager.Current;
            Graphics g = e.Graphics;
            g.Clear(p.WindowBg);

            if (_hub == null) return;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            int marginX = Draw.SI(20);
            int marginTop = Draw.SI(10);
            int marginBottom = Draw.SI(6);
            RectangleF card = new RectangleF(marginX, marginTop, Math.Max(40, Width - marginX * 2 - 1), Math.Max(36, Height - marginTop - marginBottom - 1));

            Color accentColor = p.IsDark ? p.ToggleOnText : p.ToggleOn;
            Color gradStart = p.IsDark ? Color.FromArgb(18, 35, 58) : p.Selection;
            Color gradEnd = p.Layer1;
            Color borderColor = ColorMath.Blend(accentColor, p.Stroke, p.IsDark ? 0.65 : 0.72);

            using (GraphicsPath path = Draw.RoundedRect(card, Draw.S(12)))
            {
                using (LinearGradientBrush bg = new LinearGradientBrush(card, gradStart, gradEnd, 15f))
                    g.FillPath(bg, path);
                using (Pen pen = new Pen(borderColor, 1f))
                    g.DrawPath(pen, path);
            }

            // Icon box
            int iconBoxSize = Draw.SI(42);
            int ix = (int)card.X + Draw.SI(16);
            int iy = (int)card.Y + Draw.SI(13);
            RectangleF iconBox = new RectangleF(ix, iy, iconBoxSize, iconBoxSize);
            using (GraphicsPath ip = Draw.RoundedRect(iconBox, Draw.S(10)))
            using (SolidBrush ib = new SolidBrush(p.ToggleOn))
                g.FillPath(ib, ip);

            int glyphSize = Draw.SI(20);
            Rectangle glyphRect = new Rectangle(
                ix + (iconBoxSize - glyphSize) / 2,
                iy + (iconBoxSize - glyphSize) / 2,
                glyphSize, glyphSize);
            SidebarNav.PaintGlyph(g, _hub.Icon, glyphRect, p.ToggleOnKnob);

            // Text block (Group kicker + Title + Description)
            int tx = ix + iconBoxSize + Draw.SI(14);
            int rightReserve = (_rightAccessory != null && _rightAccessory.Visible) ? (_rightAccessory.Width + Draw.SI(32)) : Draw.SI(18);
            int tw = Math.Max(80, (int)card.Right - tx - rightReserve);

            bool vn = IsVn;
            Font kickerFont = Typography.GetMono(8f, FontStyle.Bold);
            Font titleFont = Typography.Get(15f, Typography.Weight.Display);
            Font descFont = Typography.Get(9.5f, Typography.Weight.Regular);

            TextRenderer.DrawText(g, _hub.GroupLabel(vn).ToUpperInvariant(), kickerFont,
                new Rectangle(tx, iy - Draw.SI(2), tw, Draw.SI(14)), accentColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(g, _hub.TitleLabel(vn), titleFont,
                new Rectangle(tx, iy + Draw.SI(11), tw, Draw.SI(24)), p.TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            string desc = _hub.DescLabel(vn);
            if (!string.IsNullOrEmpty(desc))
            {
                TextRenderer.DrawText(g, desc, descFont,
                    new Rectangle(tx, iy + Draw.SI(35), tw, Draw.SI(18)), p.TextSecondary,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            // Sub-tab pill bar inside bottom of Hero Banner
            if (_livePages.Count > 1 && _pillRects.Count == _livePages.Count)
            {
                int divY = (int)card.Y + Draw.SI(62);
                using (Pen sep = new Pen(borderColor, 1f))
                    g.DrawLine(sep, card.X + Draw.SI(16), divY, card.Right - Draw.SI(16), divY);

                Font pillFont = Typography.Get(9.5f, Typography.Weight.Semibold);
                for (int i = 0; i < _livePages.Count; i++)
                {
                    TabPage page = _livePages[i];
                    Rectangle pr = _pillRects[i];
                    bool active = page == _activePage;
                    bool hover = i == _hoverPill;

                    Color fill = active ? p.ToggleOn : (hover ? p.Layer1Hover : p.Layer1);
                    Color stroke = active ? accentColor : (hover ? p.StrokeStrong : p.Stroke);
                    Color fg = active ? p.ToggleOnKnob : (hover ? p.TextPrimary : p.TextSecondary);

                    using (GraphicsPath pp = Draw.RoundedRect(new RectangleF(pr.X, pr.Y, pr.Width - 1, pr.Height - 1), Draw.S(7)))
                    {
                        using (SolidBrush pb = new SolidBrush(fill)) g.FillPath(pb, pp);
                        using (Pen ppen = new Pen(stroke, 1f)) g.DrawPath(ppen, pp);
                    }

                    TextRenderer.DrawText(g, GetSubTabLabel(page), pillFont, pr, fg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            }
        }
    }
}
