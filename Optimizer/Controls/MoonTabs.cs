using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Security.Permissions;
using System.Windows.Forms;

namespace Optimizer {
    [
        ComVisible(true), ClassInterface(ClassInterfaceType.AutoDispatch),
        DefaultProperty("TabPages"), DefaultEvent("SelectedIndexChanged")
    ]
    public sealed class MoonTabs : TabControl, IThemeable, IThemeContainer {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wp, IntPtr lp);

        [Category("Custom"), Description("Indicates whether or not you the components Tabpages Headers have border edges."), DefaultValue(false)]
        public bool BorderEdges { get; set; } = false;

        private int _BorderSize = 0;
        [Category("Custom"), Description("The size of the components border."), DefaultValue(0)]
        public int BorderSize
        {
            get => _BorderSize;
            set => _BorderSize = 0;
        }

        [Category("Custom"), Description("The size of the components Indicator."), DefaultValue(0)]
        public int IndicatorSize { get; set; } = 0;

        private int _DividerSize = 0;
        [Category("Custom"), Description("The size of the components Divider."), DefaultValue(0)]
        public int DividerSize
        {
            get => _DividerSize;
            set => _DividerSize = value.LimitToRange(0, 0);
        }

        [Category("Custom"), Description("Indicates whether or not you can rearrange the components Tabpages.  CLICK on the Tabpages HEADER with the LEFT mousebutton and HOLD DOWN the <SHIFT> KEY, to drag it LEFT or RIGHT."), DefaultValue(false)]
        public bool CanDrag { get; set; }

        [Category("Custom"), Description("Hides the tab headers at runtime (navigation is provided by another control)."), DefaultValue(false)]
        private bool _hideHeaders;
        public bool HideHeaders
        {
            get { return _hideHeaders; }
            set { _hideHeaders = value; Multiline = !value; }
        }

        private int _hoverIndex = -1;

        private Bitmap bitDrag = default(Bitmap);

        private bool bDrag, bMouseDown, bShiftKey;
        private Point ptPreviousLocation, ptMaxDrag, ptDragHeaderOrigin;
        private int DraggedIndex = -1;

        protected override CreateParams CreateParams
        {
            [SecurityPermission(SecurityAction.Demand, Flags = SecurityPermissionFlag.UnmanagedCode)]
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x02000000;
                return cp;
            }
        }

        // Headers size to their own full title and wrap to a second
        // row when the strip is too narrow (Multiline). The old
        // TCM_SETMINTABWIDTH forced EVERY header to the widest title,
        // so long strips overflowed and WinForms compressed labels
        // to ellipsis ("Screenshot / Ca...", "Device Health...").
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // TCM_SETMINTABWIDTH: no artificial minimum.
            SendMessage(this.Handle, 0x1300 + 49, IntPtr.Zero, IntPtr.Zero);
            RefreshToolTips();
        }

        protected override void OnControlAdded(ControlEventArgs e)
        {
            base.OnControlAdded(e);
            TabPage page = e.Control as TabPage;
            if (page != null)
            {
                page.ToolTipText = page.Text;
                page.TextChanged += PageTextChanged;
            }
            Invalidate();
        }

        protected override void OnControlRemoved(ControlEventArgs e)
        {
            TabPage page = e.Control as TabPage;
            if (page != null) page.TextChanged -= PageTextChanged;
            base.OnControlRemoved(e);
        }

        void PageTextChanged(object sender, EventArgs e)
        {
            TabPage page = sender as TabPage;
            if (page != null) page.ToolTipText = page.Text;
            Invalidate();
        }

        void RefreshToolTips()
        {
            foreach (TabPage page in TabPages) page.ToolTipText = page.Text;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && bitDrag != null)
            {
                bitDrag.Dispose();
                bitDrag = null;
            }

            base.Dispose(disposing);
        }

        public MoonTabs()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.CacheText, true);

            Alignment = TabAlignment.Top;

            Margin = new Padding(0);
            // Generous header padding + Normal size mode: each header sizes to its
            // full title text. Fixed mode truncated titles ("Scan Targe...", "Device Healt...").
            Padding = new Point(Draw.SI(13), Draw.SI(7));
            ItemSize = new Size(Draw.SI(120), Draw.SI(36));
            // Wrap to 2+ rows instead of compressing labels to
            // ellipsis when titles exceed the strip width; full
            // label also on hover via ShowToolTips.
            Multiline = true;
            ShowToolTips = true;
            this.SizeMode = TabSizeMode.Normal;
        }

        private void SetDragState()
        {
            bool shouldDrag = CanDrag && bMouseDown && bShiftKey && !HideHeaders && SelectedIndex >= 0;
            if (bDrag == shouldDrag) return;

            if (shouldDrag)
            {
                if (!CaptureDragBitmap()) return;
                bDrag = true;
            }
            else
            {
                bDrag = false;
                DraggedIndex = -1;
                if (bitDrag != null)
                {
                    bitDrag.Dispose();
                    bitDrag = null;
                }
            }

            Invalidate();
        }

        private bool CaptureDragBitmap()
        {
            if (TabCount == 0 || Width <= 0 || Height <= 0 || SelectedIndex < 0) return false;

            Rectangle tabBounds = GetTabRect(SelectedIndex);
            if (tabBounds.Width <= 0 || tabBounds.Height <= 0) return false;

            ptPreviousLocation = tabBounds.Location;
            ptDragHeaderOrigin = tabBounds.Location;

            int maxRight = 0;
            int maxBottom = 0;
            for (int i = 0; i < TabCount; i++)
            {
                Rectangle bounds = GetTabRect(i);
                maxRight = Math.Max(maxRight, bounds.Right);
                maxBottom = Math.Max(maxBottom, bounds.Bottom);
            }

            // Capture only when a Shift+left drag actually begins. Ordinary clicks
            // no longer allocate a full-control bitmap.
            Rectangle captureBounds = tabBounds;
            captureBounds.Width = Math.Min(captureBounds.Width + 1, Width - captureBounds.X);
            captureBounds.Height = Math.Min(captureBounds.Height + 1, Height - captureBounds.Y);
            if (captureBounds.Width <= 0 || captureBounds.Height <= 0) return false;

            // These are maximum image origins, not the outer edge of the strip.
            ptMaxDrag = new Point(
                Math.Max(0, maxRight - captureBounds.Width),
                Math.Max(0, maxBottom - captureBounds.Height));

            using (Bitmap snapshot = new Bitmap(Width, Height))
            {
                DrawToBitmap(snapshot, ClientRectangle);
                Bitmap dragImage = snapshot.Clone(captureBounds, snapshot.PixelFormat);
                if (bitDrag != null) bitDrag.Dispose();
                bitDrag = dragImage;
            }

            return true;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                bMouseDown = false;
                bShiftKey = (ModifierKeys & Keys.Shift) == Keys.Shift;

                if (CanDrag && !HideHeaders)
                {
                    for (int i = 0; i < TabCount; i++)
                    {
                        if (GetTabRect(i).Contains(e.Location))
                        {
                            bMouseDown = true;
                            break;
                        }
                    }
                }
            }

            base.OnMouseDown(e);

            if (e.Button == MouseButtons.Left)
                SetDragState();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int hover = -1;
            if (!HideHeaders)
            {
                for (int i = 0; i < TabCount; i++)
                {
                    if (GetTabRect(i).Contains(e.Location)) { hover = i; break; }
                }
            }

            bool needsRepaint = hover != _hoverIndex;
            _hoverIndex = hover;

            if (bDrag)
            {
                Point previousLocation = ptPreviousLocation;
                int previousDropIndex = DraggedIndex;

                if (Alignment == TabAlignment.Top || Alignment == TabAlignment.Bottom)
                {
                    int x = Math.Max(0, Math.Min(e.X, ptMaxDrag.X));
                    ptPreviousLocation = new Point(x, ptDragHeaderOrigin.Y);
                }
                else
                {
                    int y = Math.Max(0, Math.Min(e.Y, ptMaxDrag.Y));
                    ptPreviousLocation = new Point(ptDragHeaderOrigin.X, y);
                }

                DraggedIndex = -1;
                for (int i = 0; i < TabCount; i++)
                {
                    if (GetTabRect(i).Contains(e.Location))
                    {
                        DraggedIndex = i;
                        break;
                    }
                }

                needsRepaint |= ptPreviousLocation != previousLocation || DraggedIndex != previousDropIndex;
            }

            if (needsRepaint) Invalidate();
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                bool wasDragging = bDrag;
                int dropIndex = DraggedIndex;
                bMouseDown = false;
                SetDragState();

                if (wasDragging && dropIndex >= 0 && dropIndex < TabCount && dropIndex != SelectedIndex)
                {
                    int sourceIndex = TabPages.IndexOf(SelectedTab);
                    if (sourceIndex >= 0)
                    {
                        TabPage destination = TabPages[dropIndex];
                        TabPages[dropIndex] = SelectedTab;
                        TabPages[sourceIndex] = destination;

                        if (SelectedIndex == sourceIndex) SelectedIndex = dropIndex;
                        else if (SelectedIndex == dropIndex) SelectedIndex = sourceIndex;
                    }
                }

                DraggedIndex = -1;
                Invalidate();
            }

            base.OnMouseUp(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            bShiftKey = e.Shift;
            SetDragState();
            base.OnKeyDown(e);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            bShiftKey = e.Shift;
            SetDragState();
            base.OnKeyUp(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            bool needsRepaint = _hoverIndex != -1 || (bDrag && DraggedIndex != -1);
            _hoverIndex = -1;
            if (bDrag) DraggedIndex = -1;
            if (needsRepaint) Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);

            if (!Capture && bMouseDown)
            {
                bMouseDown = false;
                bShiftKey = false;
                SetDragState();
            }
        }

        protected override void WndProc(ref Message m)
        {
            // TCM_ADJUSTRECT: let the pages cover the whole control when headers are hidden (sidebar navigation)
            if (m.Msg == 0x1328 && HideHeaders && !DesignMode)
            {
                m.Result = (IntPtr)1;
                return;
            }
            base.WndProc(ref m);
        }

        public void ApplyTheme(Palette palette)
        {
            Invalidate();
        }

        Color IThemeContainer.ChildSurface
        {
            get { return Parent != null ? Parent.BackColor : ThemeManager.Current.WindowBg; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (DesignMode) return;

            Palette p = ThemeManager.Current;
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : p.WindowBg);

            if (HideHeaders || TabCount == 0) return;

            bool vertical = Alignment == TabAlignment.Left || Alignment == TabAlignment.Right;

            // hairline separating the pivot from the page content
            using (Pen line = new Pen(p.Stroke))
            {
                Rectangle display = DisplayRectangle;
                if (Alignment == TabAlignment.Top) g.DrawLine(line, 0, display.Top - 1, Width, display.Top - 1);
                else if (Alignment == TabAlignment.Bottom) g.DrawLine(line, 0, display.Bottom, Width, display.Bottom);
            }

            for (int i = 0; i < TabCount; i++)
            {
                Rectangle head = GetTabRect(i);
                bool selected = i == SelectedIndex;

                if (selected || i == _hoverIndex)
                {
                    // Selected tab gets a clear filled highlight (accent blend), hover a subtle one.
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    Color fill = selected ? ColorMath.Blend(p.WindowBg, p.Accent, p.IsDark ? 0.22 : 0.14) : p.ControlHover;
                    using (GraphicsPath path = Draw.RoundedRect(RectangleF.Inflate(head, -2, -3), Draw.S(5)))
                    using (SolidBrush b = new SolidBrush(fill))
                    {
                        g.FillPath(b, path);
                    }
                    g.SmoothingMode = SmoothingMode.None;
                }

                if (!(bDrag && selected))
                {
                    Color text = selected ? p.TextPrimary : (i == _hoverIndex ? p.TextPrimary : p.TextSecondary);

                    if (vertical)
                    {
                        float angle = Alignment == TabAlignment.Right ? 90 : 270;
                        Size textSize = g.MeasureString(TabPages[i].Text, Font).ToSize();
                        g.TranslateTransform(head.X + head.Width / 2f, head.Y + head.Height / 2f);
                        g.RotateTransform(angle);
                        using (SolidBrush b = new SolidBrush(text))
                        {
                            g.DrawString(TabPages[i].Text, Font, b, new PointF(-textSize.Width / 2f, -textSize.Height / 2f));
                        }
                        g.ResetTransform();
                    }
                    else
                    {
                        TextRenderer.DrawText(g, TabPages[i].Text, Font, head, text,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    }
                }

                if (selected)
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    float thickness = Draw.S(3);
                    RectangleF bar;

                    if (vertical)
                    {
                        float len = Math.Min(head.Height * 0.5f, Draw.S(24));
                        float x = Alignment == TabAlignment.Left ? head.Right - thickness - 1 : head.X + 1;
                        bar = new RectangleF(x, head.Y + (head.Height - len) / 2f, thickness, len);
                    }
                    else
                    {
                        int textWidth = TextRenderer.MeasureText(g, TabPages[i].Text, Font).Width;
                        float len = Math.Max(Draw.S(16), Math.Min(head.Width - Draw.S(8), textWidth * 0.6f));
                        float y = Alignment == TabAlignment.Top ? head.Bottom - thickness - 1 : head.Y + 1;
                        bar = new RectangleF(head.X + (head.Width - len) / 2f, y, len, thickness);
                    }

                    using (GraphicsPath path = Draw.RoundedRect(bar, thickness / 2f))
                    using (SolidBrush b = new SolidBrush(bDrag ? p.AccentPressed : p.Accent))
                    {
                        g.FillPath(b, path);
                    }
                    g.SmoothingMode = SmoothingMode.None;
                }

            }

            // Draw the drag image once per paint, not once for every tab header.
            if (bDrag && bitDrag != null)
                g.DrawImage(bitDrag, ptPreviousLocation);
        }
    }
    public static class MoonTabHelper {
        public static int LimitToRange(this int value, int inclusiveMinimum, int inclusiveMaximum)
        {
            if (value < inclusiveMinimum) { return inclusiveMinimum; }
            if (value > inclusiveMaximum) { return inclusiveMaximum; }
            return value;
        }

        public static void Swap<T>(ref T a, ref T b)
        {
            T temp = a;
            a = b; b = temp;
        }

        public static int TagToInt(object inObject) => Convert.ToInt32((inObject as Control).Tag);
    }
}
