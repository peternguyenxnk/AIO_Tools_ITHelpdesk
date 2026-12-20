using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Collapsible Fluent navigation pane that mirrors the pages of a <see cref="TabControl"/>.
    /// Page titles come from the tab pages themselves, so translations keep working.
    /// </summary>
    public sealed class SidebarNav : Control, IThemeable {
        TabControl _tabs;
        bool _collapsed;
        int _expandedWidth = 240;
        int _hover = -2;
        int _pressed = -2;
        readonly ToolTip _tip = new ToolTip();
        readonly List<TabPage> _items = new List<TabPage>();
        readonly List<NavHub> _hubs = new List<NavHub>();
        NavHub _pinnedHub;
        readonly Dictionary<string, Glyph> _glyphs = new Dictionary<string, Glyph>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, ModuleKind> _modules = new Dictionary<string, ModuleKind>(StringComparer.OrdinalIgnoreCase);
        // With 30+ tabs the item list is taller than most windows; without scrolling
        // the lower modules were unreachable by mouse (final review 1.0.3).
        int _scrollOffset;

        const int MenuIndex = -1;
        const int PinnedIndex = -3;

        public sealed class NavHub {
            public string Id;
            public string GroupEn;
            public string GroupVn;
            public string TitleEn;
            public string TitleVn;
            public string DescEn;
            public string DescVn;
            public Glyph Icon;
            public bool PinnedBottom;
            public readonly List<TabPage> Pages = new List<TabPage>();
            public TabPage LastSelectedPage;

            internal string GroupLabel(bool vn) { return vn ? (GroupVn ?? GroupEn ?? string.Empty) : (GroupEn ?? string.Empty); }
            internal string TitleLabel(bool vn) { return vn ? (TitleVn ?? TitleEn ?? string.Empty) : (TitleEn ?? string.Empty); }
            internal string DescLabel(bool vn) { return vn ? (DescVn ?? DescEn ?? string.Empty) : (DescEn ?? string.Empty); }
        }

        public enum Glyph {
            Default, Shield, Windows, Gear, Apps, Rocket, Download, Broom, Pulse, Globe, Wrench, Chip, Puzzle, Options,
            Refresh, Search, Power, Help, Heart, Code, Chat, Document, Bug, Bulb, User, Lock, Eye, Drive,
            Home, Gauge, Sliders, Checklist, History, Eraser, Bell, Network, Activity, Devices, Database, Key, Book, Toolbox, Send, Cloud
        }

        public SidebarNav()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Dock = DockStyle.Left;
            Width = _expandedWidth;
            TabStop = true;
            Font = Typography.Get(10F, Typography.Weight.Regular);
        }

        [Category("Behavior")]
        [DefaultValue(null)]
        public TabControl TabControl
        {
            get { return _tabs; }
            set
            {
                if (_tabs == value) return;
                if (_tabs != null)
                {
                    _tabs.SelectedIndexChanged -= Tabs_Changed;
                    _tabs.ControlAdded -= Tabs_ControlChanged;
                    _tabs.ControlRemoved -= Tabs_ControlChanged;
                }
                _tabs = value;
                if (_tabs != null)
                {
                    _tabs.SelectedIndexChanged += Tabs_Changed;
                    _tabs.ControlAdded += Tabs_ControlChanged;
                    _tabs.ControlRemoved += Tabs_ControlChanged;
                }
                RefreshItems();
            }
        }

        [Category("Appearance")]
        [DefaultValue(false)]
        public bool Collapsed
        {
            get { return _collapsed; }
            set
            {
                if (_collapsed == value) return;
                _collapsed = value;
                Width = _collapsed ? CollapsedWidth : Draw.SI(_expandedWidth);
                Invalidate();
                CollapsedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        [Category("Layout")]
        [DefaultValue(240)]
        public int ExpandedWidth
        {
            get { return _expandedWidth; }
            set { _expandedWidth = Math.Max(120, value); if (!_collapsed) Width = Draw.SI(_expandedWidth); }
        }

        public event EventHandler CollapsedChanged;

        int CollapsedWidth { get { return Draw.SI(56); } }
        int ItemHeight { get { return Draw.SI(36); } }
        int ItemGap { get { return Draw.SI(2); } }
        int GroupHeaderHeight { get { return _collapsed ? Draw.SI(12) : Draw.SI(26); } }
        int TopOffset { get { return Draw.SI(8); } }

        Font _groupFont;
        Font GroupFont
        {
            get { return _groupFont ?? (_groupFont = Typography.Get(8.5f, Typography.Weight.Semibold)); }
        }

        static string ModuleGroupLabel(ModuleKind kind)
        {
            // Paint path: a localization failure must never blank
            // the sidebar (2026-12-19 I18n type-init incident).
            try { return ModuleGroupLabelCore(kind); }
            catch { return kind.ToString().ToUpperInvariant(); }
        }

        static string ModuleGroupLabelCore(ModuleKind kind)
        {
            switch (kind)
            {
                case ModuleKind.Overview: return I18n.Pick("OVERVIEW", "TỔNG QUAN");
                case ModuleKind.Hardening: return I18n.Pick("SYSTEM & HARDENING", "HỆ THỐNG & TỐI ƯU");
                case ModuleKind.Security: return I18n.Pick("SECURITY & AUDIT", "BẢO MẬT & KIỂM TRA");
                case ModuleKind.Monitoring: return I18n.Pick("NETWORK & HARDWARE", "MẠNG & PHẦN CỨNG");
                case ModuleKind.Maintenance: return I18n.Pick("APPS & MAINTENANCE", "ỨNG DỤNG & BẢO TRÌ");
                case ModuleKind.Utilities: return I18n.Pick("UTILITIES & TOOLS", "TIỆN ÍCH & CÔNG CỤ");
                case ModuleKind.Reporting: return I18n.Pick("REPORTING & CONFIG", "BÁO CÁO & CẤU HÌNH");
                default: return "SYSTEM";
            }
        }

        bool HubMode { get { return _hubs.Count > 0; } }
        int NavCount { get { return HubMode ? _hubs.Count : _items.Count; } }
        int PinnedFooterHeight { get { return _pinnedHub != null ? ItemHeight + Draw.SI(16) : 0; } }
        int ViewportBottom { get { return Math.Max(ClipTop, Height - PinnedFooterHeight); } }

        static bool IsVn
        {
            get { return OptionsHelper.CurrentOptions != null && OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN; }
        }

        public void ConfigureHubs(IList<NavHub> hubs)
        {
            _hubs.Clear();
            _pinnedHub = null;
            if (hubs != null)
            {
                foreach (NavHub h in hubs)
                {
                    if (h == null) continue;
                    if (h.PinnedBottom) _pinnedHub = h;
                    else _hubs.Add(h);
                }
            }
            ClampScroll();
            Invalidate();
        }

        public NavHub FindHubFor(TabPage page)
        {
            if (page == null) return null;
            if (_pinnedHub != null && _pinnedHub.Pages.Contains(page)) return _pinnedHub;
            foreach (NavHub h in _hubs)
            {
                if (h.Pages.Contains(page)) return h;
            }
            return null;
        }

        int ActiveHubCount(NavHub hub)
        {
            if (hub == null || _tabs == null) return 0;
            int count = 0;
            foreach (TabPage p in hub.Pages)
                if (p != null && _tabs.TabPages.Contains(p)) count++;
            return count;
        }

        TabPage FirstLivePage(NavHub hub)
        {
            if (hub == null || _tabs == null) return null;
            if (hub.LastSelectedPage != null && _tabs.TabPages.Contains(hub.LastSelectedPage))
                return hub.LastSelectedPage;
            foreach (TabPage p in hub.Pages)
                if (p != null && _tabs.TabPages.Contains(p)) return p;
            return null;
        }

        bool StartsNewGroup(int index)
        {
            if (HubMode)
            {
                if (index < 0 || index >= _hubs.Count) return false;
                if (index == 0) return true;
                return !string.Equals(_hubs[index].GroupEn, _hubs[index - 1].GroupEn, StringComparison.OrdinalIgnoreCase);
            }
            if (index < 0 || index >= _items.Count) return false;
            if (index == 0) return true;
            return ModuleFor(_items[index]) != ModuleFor(_items[index - 1]);
        }

        string GroupTitleAt(int index)
        {
            if (HubMode && index >= 0 && index < _hubs.Count)
                return _hubs[index].GroupLabel(IsVn);
            if (index >= 0 && index < _items.Count)
                return ModuleGroupLabel(ModuleFor(_items[index]));
            return string.Empty;
        }

        int ItemTop(int index)
        {
            int count = NavCount;
            int y = TopOffset + ItemHeight + Draw.SI(6); // below pinned menu button
            for (int i = 0; i < index && i < count; i++)
            {
                if (StartsNewGroup(i)) y += GroupHeaderHeight;
                y += ItemHeight + ItemGap;
            }
            if (index >= 0 && index < count && StartsNewGroup(index))
                y += GroupHeaderHeight;
            return y;
        }

        public void SetGlyph(TabPage page, Glyph glyph)
        {
            if (page == null) return;
            _glyphs[page.Name] = glyph;
            Invalidate();
        }

        public void SetModule(TabPage page, ModuleKind module)
        {
            if (page == null) return;
            _modules[page.Name] = module;
            Invalidate();
        }

        ModuleKind ModuleFor(TabPage page)
        {
            ModuleKind module;
            // Orphan audit (2026-12-19): every known tab is classified
            // explicitly in MainForm.ModuleForTab; an unknown page falls
            // back to UTILITIES & TOOLS (last group), never Overview,
            // so it cannot split the OVERVIEW group header.
            if (page != null && _modules.TryGetValue(page.Name, out module)) return module;
            // Combined navigation hosts (UI 1.1) are created after
            // MainForm.ModuleForTab runs, so classify them here.
            if (page != null && (page.Name == "cleanupFilesHostTab" ||
                page.Name == "appsHostTab")) return ModuleKind.Maintenance;
            return ModuleKind.Utilities;
        }

        int ContentHeight
        {
            get
            {
                int count = NavCount;
                if (count == 0) return TopOffset + ItemHeight + Draw.SI(12);
                return ItemTop(count - 1) + ItemHeight + Draw.SI(14);
            }
        }
        int MaxScroll { get { return Math.Max(0, ContentHeight - ViewportBottom); } }

        void ClampScroll()
        {
            _scrollOffset = Math.Max(0, Math.Min(_scrollOffset, MaxScroll));
        }

        int ClipTop { get { return ItemRect(MenuIndex).Bottom + Draw.SI(4); } }

        void EnsureVisible(int index)
        {
            if (index < 0 || index >= NavCount) return;
            Rectangle r = ItemRect(index);
            int topEdge = StartsNewGroup(index) ? r.Top - GroupHeaderHeight : r.Top;
            int clipTop = ClipTop;
            int bottomLimit = ViewportBottom;
            if (topEdge < clipTop) _scrollOffset -= clipTop - topEdge;
            else if (r.Bottom > bottomLimit) _scrollOffset += r.Bottom - bottomLimit;
            ClampScroll();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (MaxScroll <= 0) return;
            int step = ItemHeight + Draw.SI(2);
            _scrollOffset -= Math.Sign(e.Delta) * step * Math.Max(1, Math.Abs(e.Delta) / 120);
            ClampScroll();
            int h = HitTest(e.Location);
            _hover = h;
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ClampScroll();
            Invalidate();
        }

        public Glyph GetGlyph(TabPage page)
        {
            Glyph glyph;
            if (page != null && _glyphs.TryGetValue(page.Name, out glyph)) return glyph;
            if (page != null && page.Name == "cleanupFilesHostTab") return Glyph.Broom;
            if (page != null && page.Name == "appsHostTab") return Glyph.Apps;
            return Glyph.Default;
        }

        /// <summary>
        /// Paints a navigation glyph at any size (glyphs are authored on a 16px grid and scaled uniformly).
        /// </summary>
        public static void PaintGlyph(Graphics g, Glyph glyph, Rectangle bounds, Color color)
        {
            int baseSize = Draw.SI(16);
            float scale = Math.Min(bounds.Width, bounds.Height) / (float)baseSize;
            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TranslateTransform(bounds.X, bounds.Y);
                g.ScaleTransform(scale, scale);
                DrawGlyph(g, glyph, new Rectangle(0, 0, baseSize, baseSize), color);
            }
            finally
            {
                g.Restore(state);
            }
        }

        protected override void OnFontChanged(EventArgs e)
        {
            _boldFont = null;
            _groupFont = null;
            base.OnFontChanged(e);
        }

        Font _boldFont;
        Font SelectedFont
        {
            get { return _boldFont ?? (_boldFont = Typography.Emphasize(Font)); }
        }

        public void RefreshItems()
        {
            foreach (TabPage p in _items) p.TextChanged -= Page_TextChanged;
            _items.Clear();
            if (_tabs != null)
            {
                // Controls (not TabPages) is already current when ControlAdded/ControlRemoved fire.
                foreach (Control c in _tabs.Controls)
                {
                    TabPage p = c as TabPage;
                    if (p == null) continue;
                    _items.Add(p);
                    p.TextChanged += Page_TextChanged;
                }
            }
            Invalidate();
        }

        void Page_TextChanged(object sender, EventArgs e) { Invalidate(); }
        void Tabs_Changed(object sender, EventArgs e)
        {
            if (_tabs != null && _tabs.SelectedTab != null)
            {
                if (HubMode)
                {
                    NavHub h = FindHubFor(_tabs.SelectedTab);
                    if (h != null)
                    {
                        h.LastSelectedPage = _tabs.SelectedTab;
                        int idx = _hubs.IndexOf(h);
                        if (idx >= 0) EnsureVisible(idx);
                    }
                }
                else
                {
                    EnsureVisible(_items.IndexOf(_tabs.SelectedTab));
                }
            }
            Invalidate();
        }
        void Tabs_ControlChanged(object sender, ControlEventArgs e)
        {
            RefreshItems();
        }

        public void ApplyTheme(Palette palette)
        {
            _groupFont = null;
            BackColor = palette.Sidebar;
            ForeColor = palette.TextPrimary;
            Invalidate();
        }

        Rectangle ItemRect(int index)
        {
            int pad = Draw.SI(8);
            if (index == MenuIndex)
                return new Rectangle(pad, TopOffset, Width - pad * 2, ItemHeight);
            if (index == PinnedIndex)
                return new Rectangle(pad, Height - ItemHeight - Draw.SI(8), Width - pad * 2, ItemHeight);
            int y = ItemTop(index) - _scrollOffset;
            return new Rectangle(pad, y, Width - pad * 2, ItemHeight);
        }

        int HitTest(Point pt)
        {
            if (ItemRect(MenuIndex).Contains(pt)) return MenuIndex;
            if (_pinnedHub != null && ItemRect(PinnedIndex).Contains(pt)) return PinnedIndex;
            if (pt.Y < ClipTop || pt.Y > ViewportBottom) return -2;
            int count = NavCount;
            for (int i = 0; i < count; i++)
                if (ItemRect(i).Contains(pt)) return i;
            return -2;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = HitTest(e.Location);
            if (h != _hover)
            {
                _hover = h;
                Cursor = h != -2 ? Cursors.Hand : Cursors.Default;
                if (_collapsed && h >= 0)
                {
                    string tip = HubMode ? _hubs[h].TitleLabel(IsVn) : _items[h].Text;
                    _tip.SetToolTip(this, tip);
                }
                else if (_collapsed && h == PinnedIndex && _pinnedHub != null)
                {
                    _tip.SetToolTip(this, _pinnedHub.TitleLabel(IsVn));
                }
                else _tip.SetToolTip(this, null);
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = -2;
            _pressed = -2;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            _pressed = HitTest(e.Location);
            Focus();
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int h = HitTest(e.Location);
            if (e.Button == MouseButtons.Left && h == _pressed) Activate(h);
            _pressed = -2;
            Invalidate();
        }

        void Activate(int index)
        {
            if (index == MenuIndex) Collapsed = !Collapsed;
            else if (index == PinnedIndex && _pinnedHub != null && _tabs != null)
            {
                TabPage p = FirstLivePage(_pinnedHub);
                if (p != null) _tabs.SelectedTab = p;
            }
            else if (HubMode && index >= 0 && index < _hubs.Count && _tabs != null)
            {
                TabPage p = FirstLivePage(_hubs[index]);
                if (p != null) _tabs.SelectedTab = p;
            }
            else if (!HubMode && index >= 0 && _tabs != null && index < _items.Count)
            {
                _tabs.SelectedTab = _items[index];
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            return k == Keys.Up || k == Keys.Down || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int count = NavCount;
            if (_tabs == null || count == 0) return;
            int sel = HubMode
                ? _hubs.IndexOf(FindHubFor(_tabs.SelectedTab))
                : _items.IndexOf(_tabs.SelectedTab);
            if (e.KeyCode == Keys.Down) { int n = Math.Min(count - 1, sel + 1); Activate(n); EnsureVisible(n); e.Handled = true; }
            else if (e.KeyCode == Keys.Up) { int n = Math.Max(0, sel - 1); Activate(n); EnsureVisible(n); e.Handled = true; }
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = ThemeManager.Current;
            Graphics g = e.Graphics;
            g.Clear(p.Sidebar);

            TabPage selected = _tabs != null ? _tabs.SelectedTab : null;
            NavHub selectedHub = HubMode ? FindHubFor(selected) : null;
            // Items scroll under the pinned menu button and above the pinned footer.
            int clipTop = ClipTop;
            int clipBottom = ViewportBottom;
            System.Drawing.Drawing2D.GraphicsState state = g.Save();
            g.SetClip(new Rectangle(0, clipTop, Width, Math.Max(0, clipBottom - clipTop)));
            int count = NavCount;
            for (int i = 0; i < count; i++)
            {
                Rectangle r = ItemRect(i);
                if (StartsNewGroup(i))
                {
                    int headerTop = r.Top - GroupHeaderHeight;
                    if (r.Top >= clipTop && headerTop <= clipBottom)
                    {
                        if (_collapsed)
                        {
                            if (i > 0)
                            {
                                int lineY = headerTop + GroupHeaderHeight / 2;
                                using (Pen sep = new Pen(p.Stroke))
                                    g.DrawLine(sep, Draw.SI(14), lineY, Width - Draw.SI(14), lineY);
                            }
                        }
                        else
                        {
                            Rectangle hr = new Rectangle(Draw.SI(14), headerTop + Draw.SI(6), Width - Draw.SI(24), GroupHeaderHeight - Draw.SI(6));
                            TextRenderer.DrawText(g, GroupTitleAt(i), GroupFont, hr, p.TextDisabled,
                                TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                        }
                    }
                }
                if (r.Bottom < clipTop || r.Top > clipBottom) continue;
                if (HubMode)
                {
                    NavHub hub = _hubs[i];
                    DrawNavRow(g, p, i, hub.TitleLabel(IsVn), hub.Icon, hub == selectedHub, ActiveHubCount(hub));
                }
                else
                {
                    DrawItem(g, p, i, _items[i], _items[i] == selected);
                }
            }
            g.Restore(state);
            DrawItem(g, p, MenuIndex, null, false);

            if (_pinnedHub != null)
            {
                int sepY = ViewportBottom;
                using (Pen sep = new Pen(p.Stroke))
                    g.DrawLine(sep, 0, sepY, Width - 1, sepY);
                DrawNavRow(g, p, PinnedIndex, _pinnedHub.TitleLabel(IsVn), _pinnedHub.Icon, _pinnedHub == selectedHub, 0);
            }

            DrawScrollThumb(g, p);

            using (Pen line = new Pen(p.Stroke))
                g.DrawLine(line, Width - 1, 0, Width - 1, Height);
        }

        void DrawScrollThumb(Graphics g, Palette p)
        {
            if (MaxScroll <= 0 || Height <= 0) return;
            int trackH = Height - Draw.SI(16);
            int thumbH = Math.Max(Draw.SI(36), trackH * Height / Math.Max(1, ContentHeight));
            int thumbY = Draw.SI(8) + (trackH - thumbH) * _scrollOffset / MaxScroll;
            Rectangle thumb = new Rectangle(Width - Draw.SI(6), thumbY, Draw.SI(3), thumbH);
            using (GraphicsPath path = Draw.RoundedRect(thumb, Draw.S(1.5f)))
            using (SolidBrush b = new SolidBrush(p.StrokeStrong))
                g.FillPath(b, path);
        }

        void DrawNavRow(Graphics g, Palette p, int index, string label, Glyph glyph, bool selected, int subCount)
        {
            Rectangle r = ItemRect(index);
            bool hover = _hover == index;
            bool pressed = _pressed == index && hover;
            Color accentColor = p.IsDark ? p.ToggleOnText : p.ToggleOn;

            if (selected || hover)
            {
                Color fill = selected
                    ? (p.IsDark ? p.Selection : p.Layer1)
                    : (pressed ? p.ControlPressed : p.ControlHover);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                RectangleF pill = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f);
                using (GraphicsPath path = Draw.RoundedRect(pill, Draw.S(7)))
                {
                    using (SolidBrush b = new SolidBrush(fill))
                        g.FillPath(b, path);
                    if (selected)
                    {
                        using (Pen border = new Pen(p.IsDark ? p.StrokeStrong : p.Stroke, 1f))
                            g.DrawPath(border, path);
                    }
                }
            }

            if (selected)
            {
                float barH = Draw.S(16);
                RectangleF bar = new RectangleF(r.Left + Draw.S(1), r.Top + (r.Height - barH) / 2f, Draw.S(3), barH);
                using (GraphicsPath path = Draw.RoundedRect(bar, Draw.S(1.5f)))
                using (SolidBrush b = new SolidBrush(accentColor))
                    g.FillPath(b, path);
            }

            if (Focused && selected && ShowFocusCues)
            {
                using (Pen fp = new Pen(p.TextPrimary, 1f))
                using (GraphicsPath path = Draw.RoundedRect(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), Draw.S(7)))
                    g.DrawPath(fp, path);
            }

            int iconSize = Draw.SI(15);
            int iconX = _collapsed
                ? r.Left + (r.Width - iconSize) / 2
                : r.Left + Draw.SI(12);
            Rectangle icon = new Rectangle(iconX, r.Top + (r.Height - iconSize) / 2, iconSize, iconSize);
            Color fg = selected ? p.TextPrimary : (hover ? p.TextPrimary : p.TextSecondary);
            Color iconColor = selected ? accentColor : (hover ? p.TextPrimary : p.TextSecondary);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            DrawGlyph(g, glyph, icon, iconColor);
            g.SmoothingMode = SmoothingMode.None;

            if (!_collapsed && !string.IsNullOrEmpty(label))
            {
                int badgeReserve = subCount > 1 ? Draw.SI(26) : 0;
                int tx = icon.Right + Draw.SI(10);
                Rectangle tr = new Rectangle(tx, r.Top, Math.Max(0, r.Right - tx - Draw.SI(8) - badgeReserve), r.Height);
                TextRenderer.DrawText(g, label, selected ? SelectedFont : Font, tr, fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                if (subCount > 1)
                {
                    int bw = Draw.SI(20);
                    int bh = Draw.SI(18);
                    Rectangle br = new Rectangle(r.Right - Draw.SI(8) - bw, r.Top + (r.Height - bh) / 2, bw, bh);
                    if (selected)
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        using (GraphicsPath bp = Draw.RoundedRect(new RectangleF(br.X, br.Y, br.Width, br.Height), Draw.S(5)))
                        using (SolidBrush bb = new SolidBrush(p.Selection))
                            g.FillPath(bb, bp);
                        g.SmoothingMode = SmoothingMode.None;
                    }
                    TextRenderer.DrawText(g, subCount.ToString(), Typography.GetMono(8f, FontStyle.Bold), br,
                        selected ? accentColor : p.TextDisabled,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                }
            }
        }

        void DrawItem(Graphics g, Palette p, int index, TabPage page, bool selected)
        {
            Rectangle r = ItemRect(index);
            bool hover = _hover == index;
            bool pressed = _pressed == index && hover;
            Color accentColor = p.IsDark ? p.ToggleOnText : p.ToggleOn;

            if (selected || hover)
            {
                Color fill = selected
                    ? (p.IsDark ? p.Selection : p.Layer1)
                    : (pressed ? p.ControlPressed : p.ControlHover);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                RectangleF pill = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f);
                using (GraphicsPath path = Draw.RoundedRect(pill, Draw.S(7)))
                {
                    using (SolidBrush b = new SolidBrush(fill))
                        g.FillPath(b, path);
                    if (selected)
                    {
                        using (Pen border = new Pen(p.IsDark ? p.StrokeStrong : p.Stroke, 1f))
                            g.DrawPath(border, path);
                    }
                }
            }

            if (selected)
            {
                float barH = Draw.S(16);
                RectangleF bar = new RectangleF(r.Left + Draw.S(1), r.Top + (r.Height - barH) / 2f, Draw.S(3), barH);
                using (GraphicsPath path = Draw.RoundedRect(bar, Draw.S(1.5f)))
                using (SolidBrush b = new SolidBrush(accentColor))
                    g.FillPath(b, path);
            }

            if (Focused && selected && ShowFocusCues)
            {
                using (Pen fp = new Pen(p.TextPrimary, 1f))
                using (GraphicsPath path = Draw.RoundedRect(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), Draw.S(7)))
                    g.DrawPath(fp, path);
            }

            int iconSize = Draw.SI(15);
            int iconX = _collapsed
                ? r.Left + (r.Width - iconSize) / 2
                : r.Left + Draw.SI(12);
            Rectangle icon = new Rectangle(iconX, r.Top + (r.Height - iconSize) / 2, iconSize, iconSize);
            Color fg = selected ? p.TextPrimary : (hover ? p.TextPrimary : p.TextSecondary);
            Color iconColor = selected ? accentColor : (hover ? p.TextPrimary : p.TextSecondary);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            Glyph glyph = Glyph.Default;
            if (index == MenuIndex) DrawHamburger(g, icon, fg);
            else
            {
                if (page != null && !_glyphs.TryGetValue(page.Name, out glyph)) glyph = Glyph.Default;
                DrawGlyph(g, glyph, icon, iconColor);
            }
            g.SmoothingMode = SmoothingMode.None;

            if (!_collapsed && page != null)
            {
                int tx = icon.Right + Draw.SI(10);
                Rectangle tr = new Rectangle(tx, r.Top, Math.Max(0, r.Right - tx - Draw.SI(8)), r.Height);
                TextRenderer.DrawText(g, page.Text, selected ? SelectedFont : Font, tr, fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        static void DrawHamburger(Graphics g, Rectangle r, Color c)
        {
            using (Pen pen = new Pen(c, Draw.S(1.4f)))
            {
                float y0 = r.Top + r.Height * 0.25f;
                float step = r.Height * 0.25f;
                for (int i = 0; i < 3; i++)
                    g.DrawLine(pen, r.Left + 1, y0 + i * step, r.Right - 1, y0 + i * step);
            }
        }

        internal static Color GlyphColor(Glyph glyph, Palette p)
        {
            Color raw;
            switch (glyph)
            {
                case Glyph.Home: raw = Color.FromArgb(37, 99, 235); break;
                case Glyph.Gauge: raw = Color.FromArgb(220, 38, 38); break;
                case Glyph.Windows: raw = Color.FromArgb(2, 132, 199); break;
                case Glyph.Sliders: raw = Color.FromArgb(124, 58, 237); break;
                case Glyph.Eye: raw = Color.FromArgb(8, 145, 178); break;
                case Glyph.Checklist: raw = Color.FromArgb(22, 163, 74); break;
                case Glyph.History: raw = Color.FromArgb(217, 119, 6); break;
                case Glyph.Globe: raw = Color.FromArgb(13, 148, 136); break;
                case Glyph.Bug: raw = Color.FromArgb(190, 24, 93); break;
                case Glyph.Eraser: raw = Color.FromArgb(234, 88, 12); break;
                case Glyph.Bell: raw = Color.FromArgb(202, 138, 4); break;
                case Glyph.Network: raw = Color.FromArgb(5, 150, 105); break;
                case Glyph.Activity: raw = Color.FromArgb(79, 70, 229); break;
                case Glyph.Chip: raw = Color.FromArgb(147, 51, 234); break;
                case Glyph.Devices: raw = Color.FromArgb(2, 132, 199); break;
                case Glyph.Download: raw = Color.FromArgb(22, 163, 74); break;
                case Glyph.Apps: raw = Color.FromArgb(37, 99, 235); break;
                case Glyph.Broom: raw = Color.FromArgb(217, 119, 6); break;
                case Glyph.Lock: raw = Color.FromArgb(190, 24, 93); break;
                case Glyph.Database: raw = Color.FromArgb(8, 145, 178); break;
                case Glyph.Puzzle: raw = Color.FromArgb(124, 58, 237); break;
                case Glyph.Key: raw = Color.FromArgb(202, 138, 4); break;
                case Glyph.Book: raw = Color.FromArgb(13, 148, 136); break;
                case Glyph.Toolbox: raw = Color.FromArgb(234, 88, 12); break;
                case Glyph.Send: raw = Color.FromArgb(219, 39, 119); break;
                case Glyph.Cloud: raw = Color.FromArgb(2, 132, 199); break;
                case Glyph.Options: case Glyph.Gear: raw = Color.FromArgb(100, 116, 139); break;
                default: raw = p.Accent; break;
            }
            return ColorMath.EnsureContrast(raw, p.Sidebar, 3.0, p.IsDark ? Color.White : Color.Black);
        }

        static void DrawGlyph(Graphics g, Glyph glyph, Rectangle r, Color c)
        {
            float w = r.Width, h = r.Height, x = r.X, y = r.Y;
            using (Pen pen = new Pen(c, Draw.S(1.3f)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (SolidBrush brush = new SolidBrush(c))
            {
                switch (glyph)
                {
                    case Glyph.Shield:
                        using (GraphicsPath gp = new GraphicsPath())
                        {
                            gp.AddLines(new[] {
                                new PointF(x + w / 2, y + 1), new PointF(x + w - 2, y + h * 0.22f), new PointF(x + w - 2, y + h * 0.5f) });
                            gp.AddBezier(new PointF(x + w - 2, y + h * 0.5f), new PointF(x + w - 2, y + h * 0.78f), new PointF(x + w * 0.7f, y + h - 2), new PointF(x + w / 2, y + h - 1));
                            gp.AddBezier(new PointF(x + w / 2, y + h - 1), new PointF(x + w * 0.3f, y + h - 2), new PointF(x + 2, y + h * 0.78f), new PointF(x + 2, y + h * 0.5f));
                            gp.AddLines(new[] { new PointF(x + 2, y + h * 0.5f), new PointF(x + 2, y + h * 0.22f) });
                            gp.CloseFigure();
                            g.DrawPath(pen, gp);
                        }
                        break;
                    case Glyph.Windows:
                        {
                            float gap = Draw.S(1.5f);
                            float s = (w - 2 - gap) / 2;
                            g.FillRectangle(brush, x + 1, y + 1, s, s);
                            g.FillRectangle(brush, x + 1 + s + gap, y + 1, s, s);
                            g.FillRectangle(brush, x + 1, y + 1 + s + gap, s, s);
                            g.FillRectangle(brush, x + 1 + s + gap, y + 1 + s + gap, s, s);
                        }
                        break;
                    case Glyph.Gear:
                    case Glyph.Options:
                        {
                            float cx = x + w / 2, cy = y + h / 2;
                            float ro = w / 2 - 1, ri = w * 0.34f;
                            for (int i = 0; i < 8; i++)
                            {
                                double a = i * Math.PI / 4;
                                g.DrawLine(pen, cx + (float)Math.Cos(a) * ri, cy + (float)Math.Sin(a) * ri, cx + (float)Math.Cos(a) * ro, cy + (float)Math.Sin(a) * ro);
                            }
                            g.DrawEllipse(pen, cx - ri, cy - ri, ri * 2, ri * 2);
                            float rc = w * 0.13f;
                            g.DrawEllipse(pen, cx - rc, cy - rc, rc * 2, rc * 2);
                        }
                        break;
                    case Glyph.Apps:
                        {
                            float s = w * 0.36f;
                            g.DrawRectangle(pen, x + 1, y + 1, s, s);
                            g.DrawRectangle(pen, x + w - 1 - s, y + 1, s, s);
                            g.DrawRectangle(pen, x + 1, y + h - 1 - s, s, s);
                            g.DrawRectangle(pen, x + w - 1 - s, y + h - 1 - s, s, s);
                        }
                        break;
                    case Glyph.Rocket:
                        {
                            g.DrawPolygon(pen, new[] { new PointF(x + w / 2, y + 1), new PointF(x + w * 0.75f, y + h * 0.55f), new PointF(x + w / 2, y + h * 0.7f), new PointF(x + w * 0.25f, y + h * 0.55f) });
                            g.DrawLine(pen, x + w * 0.3f, y + h * 0.65f, x + w * 0.18f, y + h - 1);
                            g.DrawLine(pen, x + w * 0.7f, y + h * 0.65f, x + w * 0.82f, y + h - 1);
                            g.DrawLine(pen, x + w / 2, y + h * 0.78f, x + w / 2, y + h - 1);
                        }
                        break;
                    case Glyph.Download:
                        g.DrawLine(pen, x + w / 2, y + 1, x + w / 2, y + h * 0.68f);
                        g.DrawLines(pen, new[] { new PointF(x + w * 0.22f, y + h * 0.42f), new PointF(x + w / 2, y + h * 0.7f), new PointF(x + w * 0.78f, y + h * 0.42f) });
                        g.DrawLine(pen, x + 1, y + h - 1, x + w - 1, y + h - 1);
                        break;
                    case Glyph.Broom:
                        g.DrawLine(pen, x + w - 2, y + 1, x + w * 0.45f, y + h * 0.55f);
                        g.DrawPolygon(pen, new[] { new PointF(x + w * 0.3f, y + h * 0.42f), new PointF(x + w * 0.6f, y + h * 0.72f), new PointF(x + w * 0.35f, y + h - 1), new PointF(x + 1, y + h * 0.7f) });
                        break;
                    case Glyph.Pulse:
                        g.DrawLines(pen, new[] {
                            new PointF(x + 1, y + h / 2), new PointF(x + w * 0.3f, y + h / 2), new PointF(x + w * 0.42f, y + 2),
                            new PointF(x + w * 0.58f, y + h - 2), new PointF(x + w * 0.7f, y + h / 2), new PointF(x + w - 1, y + h / 2) });
                        break;
                    case Glyph.Globe:
                        g.DrawEllipse(pen, x + 1, y + 1, w - 2, h - 2);
                        g.DrawEllipse(pen, x + w * 0.3f, y + 1, w * 0.4f, h - 2);
                        g.DrawLine(pen, x + 1, y + h / 2, x + w - 1, y + h / 2);
                        break;
                    case Glyph.Lock:
                        {
                            RectangleF body = new RectangleF(x + w * 0.16f, y + h * 0.44f, w * 0.68f, h * 0.52f);
                            using (GraphicsPath bp = Draw.RoundedRect(body, Draw.S(2f))) g.DrawPath(pen, bp);
                            float sw = w * 0.44f;
                            using (GraphicsPath sp = new GraphicsPath())
                            {
                                sp.AddLine(x + (w - sw) / 2, body.Top, x + (w - sw) / 2, y + h * 0.3f);
                                sp.AddArc(x + (w - sw) / 2, y + 1, sw, sw, 180, 180);
                                sp.AddLine(x + (w + sw) / 2, y + h * 0.3f, x + (w + sw) / 2, body.Top);
                                g.DrawPath(pen, sp);
                            }
                            float kd = Draw.S(2.2f);
                            g.FillEllipse(brush, x + w / 2 - kd / 2, body.Top + body.Height * 0.38f, kd, kd);
                        }
                        break;
                    case Glyph.Wrench:
                        g.DrawLine(pen, x + 2, y + h - 2, x + w * 0.6f, y + h * 0.4f);
                        g.DrawArc(pen, x + w * 0.45f, y + 1, w * 0.5f, h * 0.5f, 120, 270);
                        break;
                    case Glyph.Chip:
                        g.DrawRectangle(pen, x + w * 0.22f, y + h * 0.22f, w * 0.56f, h * 0.56f);
                        for (int i = 0; i < 3; i++)
                        {
                            float o = w * (0.33f + i * 0.17f);
                            g.DrawLine(pen, x + o, y + 1, x + o, y + h * 0.22f);
                            g.DrawLine(pen, x + o, y + h * 0.78f, x + o, y + h - 1);
                            g.DrawLine(pen, x + 1, y + o, x + w * 0.22f, y + o);
                            g.DrawLine(pen, x + w * 0.78f, y + o, x + w - 1, y + o);
                        }
                        break;
                    case Glyph.Puzzle:
                        g.DrawRectangle(pen, x + 1, y + h * 0.3f, w * 0.7f, h * 0.68f);
                        g.DrawEllipse(pen, x + w * 0.24f, y + 1, w * 0.24f, h * 0.29f);
                        g.DrawEllipse(pen, x + w * 0.71f, y + h * 0.52f, w * 0.27f, h * 0.24f);
                        break;
                    case Glyph.Refresh:
                        {
                            RectangleF rr = new RectangleF(x + 2, y + 2, w - 4, h - 4);
                            g.DrawArc(pen, rr, -60, 300);
                            float ax = x + w / 2 + (float)Math.Cos(-Math.PI / 3) * rr.Width / 2;
                            float ay = y + h / 2 + (float)Math.Sin(-Math.PI / 3) * rr.Height / 2;
                            g.DrawLines(pen, new[] { new PointF(ax - w * 0.3f, ay - h * 0.08f), new PointF(ax, ay), new PointF(ax + w * 0.02f, ay - h * 0.3f) });
                        }
                        break;
                    case Glyph.Search:
                        g.DrawEllipse(pen, x + 1, y + 1, w * 0.62f, h * 0.62f);
                        g.DrawLine(pen, x + w * 0.56f, y + h * 0.56f, x + w - 1.5f, y + h - 1.5f);
                        break;
                    case Glyph.Power:
                        g.DrawArc(pen, x + 1.5f, y + 2.5f, w - 3, h - 3, -50, 280);
                        g.DrawLine(pen, x + w / 2, y + 1, x + w / 2, y + h * 0.45f);
                        break;
                    case Glyph.Help:
                        g.DrawEllipse(pen, x + 1, y + 1, w - 2, h - 2);
                        g.DrawArc(pen, x + w * 0.36f, y + h * 0.24f, w * 0.28f, h * 0.26f, 180, 230);
                        g.DrawLine(pen, x + w / 2, y + h * 0.5f, x + w / 2, y + h * 0.6f);
                        g.FillEllipse(brush, x + w / 2 - w * 0.06f, y + h * 0.7f, w * 0.12f, h * 0.12f);
                        break;
                    case Glyph.Heart:
                        using (GraphicsPath gp = new GraphicsPath())
                        {
                            PointF bottom = new PointF(x + w / 2, y + h - 2);
                            PointF mid = new PointF(x + w / 2, y + h * 0.3f);
                            gp.AddBezier(bottom, new PointF(x - w * 0.05f, y + h * 0.5f), new PointF(x + w * 0.15f, y - h * 0.05f), mid);
                            gp.AddBezier(mid, new PointF(x + w * 0.85f, y - h * 0.05f), new PointF(x + w * 1.05f, y + h * 0.5f), bottom);
                            gp.CloseFigure();
                            g.DrawPath(pen, gp);
                        }
                        break;
                    case Glyph.Code:
                        g.DrawLines(pen, new[] { new PointF(x + w * 0.3f, y + h * 0.25f), new PointF(x + 1, y + h / 2), new PointF(x + w * 0.3f, y + h * 0.75f) });
                        g.DrawLines(pen, new[] { new PointF(x + w * 0.7f, y + h * 0.25f), new PointF(x + w - 1, y + h / 2), new PointF(x + w * 0.7f, y + h * 0.75f) });
                        g.DrawLine(pen, x + w * 0.58f, y + h * 0.15f, x + w * 0.42f, y + h * 0.85f);
                        break;
                    case Glyph.Chat:
                        using (GraphicsPath gp = Draw.RoundedRect(new RectangleF(x + 1, y + 2, w - 2, h * 0.62f), w * 0.15f))
                        {
                            g.DrawPath(pen, gp);
                        }
                        g.DrawLines(pen, new[] { new PointF(x + w * 0.3f, y + 2 + h * 0.62f), new PointF(x + w * 0.25f, y + h - 1.5f), new PointF(x + w * 0.5f, y + 2 + h * 0.62f) });
                        break;
                    case Glyph.Document:
                        g.DrawLines(pen, new[] {
                            new PointF(x + w * 0.62f, y + 1), new PointF(x + w * 0.18f, y + 1), new PointF(x + w * 0.18f, y + h - 1),
                            new PointF(x + w * 0.82f, y + h - 1), new PointF(x + w * 0.82f, y + h * 0.3f), new PointF(x + w * 0.62f, y + 1),
                            new PointF(x + w * 0.62f, y + h * 0.3f), new PointF(x + w * 0.82f, y + h * 0.3f) });
                        g.DrawLine(pen, x + w * 0.33f, y + h * 0.55f, x + w * 0.67f, y + h * 0.55f);
                        g.DrawLine(pen, x + w * 0.33f, y + h * 0.75f, x + w * 0.67f, y + h * 0.75f);
                        break;
                    case Glyph.Bug:
                        g.DrawEllipse(pen, x + w * 0.28f, y + h * 0.3f, w * 0.44f, h * 0.62f);
                        g.DrawArc(pen, x + w * 0.35f, y + h * 0.12f, w * 0.3f, h * 0.3f, 180, 180);
                        g.DrawLine(pen, x + w / 2, y + h * 0.45f, x + w / 2, y + h * 0.88f);
                        g.DrawLine(pen, x + 1, y + h * 0.45f, x + w * 0.28f, y + h * 0.52f);
                        g.DrawLine(pen, x + w - 1, y + h * 0.45f, x + w * 0.72f, y + h * 0.52f);
                        g.DrawLine(pen, x + 1, y + h * 0.85f, x + w * 0.3f, y + h * 0.75f);
                        g.DrawLine(pen, x + w - 1, y + h * 0.85f, x + w * 0.7f, y + h * 0.75f);
                        break;
                    case Glyph.Bulb:
                        g.DrawArc(pen, x + w * 0.2f, y + 1, w * 0.6f, h * 0.6f, 135, 270);
                        g.DrawLine(pen, x + w * 0.29f, y + h * 0.52f, x + w * 0.38f, y + h * 0.72f);
                        g.DrawLine(pen, x + w * 0.71f, y + h * 0.52f, x + w * 0.62f, y + h * 0.72f);
                        g.DrawLine(pen, x + w * 0.38f, y + h * 0.75f, x + w * 0.62f, y + h * 0.75f);
                        g.DrawLine(pen, x + w * 0.42f, y + h - 1.5f, x + w * 0.58f, y + h - 1.5f);
                        break;
                    case Glyph.Eye:
                        using (GraphicsPath ep = new GraphicsPath())
                        {
                            PointF el = new PointF(x + 0.5f, y + h / 2), er = new PointF(x + w - 0.5f, y + h / 2);
                            ep.AddBezier(el, new PointF(x + w * 0.25f, y + h * 0.1f), new PointF(x + w * 0.75f, y + h * 0.1f), er);
                            ep.AddBezier(er, new PointF(x + w * 0.75f, y + h * 0.9f), new PointF(x + w * 0.25f, y + h * 0.9f), el);
                            ep.CloseFigure();
                            g.DrawPath(pen, ep);
                        }
                        g.DrawEllipse(pen, x + w * 0.35f, y + h * 0.35f, w * 0.3f, h * 0.3f);
                        break;
                    case Glyph.Drive:
                        using (GraphicsPath dp = Draw.RoundedRect(new RectangleF(x + 1, y + h * 0.2f, w - 2, h * 0.6f), w * 0.14f))
                        {
                            g.DrawPath(pen, dp);
                        }
                        g.DrawLine(pen, x + 1, y + h * 0.52f, x + w - 1, y + h * 0.52f);
                        g.DrawLine(pen, x + w * 0.18f, y + h * 0.66f, x + w * 0.42f, y + h * 0.66f);
                        g.FillEllipse(brush, x + w * 0.68f, y + h * 0.6f, w * 0.13f, h * 0.13f);
                        break;
                    case Glyph.User:
                        g.DrawEllipse(pen, x + w * 0.32f, y + 1, w * 0.36f, h * 0.38f);
                        g.DrawArc(pen, x + w * 0.12f, y + h * 0.5f, w * 0.76f, h * 0.9f, 180, 180);
                        break;

                    case Glyph.Home:
                        g.DrawLines(pen, new[] { new PointF(x+1,y+h*0.5f), new PointF(x+w/2,y+1), new PointF(x+w-1,y+h*0.5f), new PointF(x+w*0.78f,y+h*0.5f), new PointF(x+w*0.78f,y+h-1), new PointF(x+w*0.22f,y+h-1), new PointF(x+w*0.22f,y+h*0.5f), new PointF(x+1,y+h*0.5f) });
                        break;
                    case Glyph.Gauge:
                        g.DrawArc(pen, x+1, y+2, w-2, h-3, 180, 180);
                        g.DrawLine(pen, x+w/2, y+h*0.72f, x+w*0.72f, y+h*0.38f);
                        g.FillEllipse(brush, x+w/2-1.5f, y+h*0.72f-1.5f, 3, 3);
                        g.DrawLine(pen, x+1, y+h-1, x+w-1, y+h-1);
                        break;
                    case Glyph.Sliders:
                        for (int i=0;i<3;i++){ float yy=y+h*(0.25f+i*0.25f); g.DrawLine(pen,x+1,yy,x+w-1,yy); float xx=x+w*(i==1?0.3f:0.68f); g.FillEllipse(brush,xx-2,yy-2,4,4); }
                        break;
                    case Glyph.Checklist:
                        g.DrawRectangle(pen,x+w*0.22f,y+1,w*0.62f,h-2);
                        g.DrawLines(pen,new[]{new PointF(x+w*0.36f,y+h*0.38f),new PointF(x+w*0.48f,y+h*0.5f),new PointF(x+w*0.7f,y+h*0.24f)});
                        g.DrawLine(pen,x+w*0.36f,y+h*0.72f,x+w*0.7f,y+h*0.72f);
                        break;
                    case Glyph.History:
                        g.DrawArc(pen,x+2,y+2,w-4,h-4,60,300);
                        g.DrawLines(pen,new[]{new PointF(x+w*0.18f,y+1),new PointF(x+w*0.2f,y+h*0.3f),new PointF(x+w*0.48f,y+h*0.24f)});
                        g.DrawLine(pen,x+w/2,y+h*0.3f,x+w/2,y+h/2); g.DrawLine(pen,x+w/2,y+h/2,x+w*0.68f,y+h*0.62f);
                        break;
                    case Glyph.Eraser:
                        g.DrawPolygon(pen,new[]{new PointF(x+w*0.3f,y+h*0.2f),new PointF(x+w-1,y+h*0.55f),new PointF(x+w*0.68f,y+h-1),new PointF(x+1,y+h-1),new PointF(x+w*0.3f,y+h*0.2f)});
                        g.DrawLine(pen,x+w*0.3f,y+h*0.72f,x+w*0.68f,y+h-1);
                        break;
                    case Glyph.Bell:
                        g.DrawArc(pen,x+w*0.2f,y+1,w*0.6f,h*0.72f,180,180);
                        g.DrawLine(pen,x+w*0.2f,y+h*0.45f,x+w*0.14f,y+h*0.78f); g.DrawLine(pen,x+w*0.8f,y+h*0.45f,x+w*0.86f,y+h*0.78f);
                        g.DrawLine(pen,x+w*0.14f,y+h*0.78f,x+w*0.86f,y+h*0.78f); g.FillEllipse(brush,x+w/2-2,y+h*0.84f,4,4);
                        break;
                    case Glyph.Network:
                        g.DrawEllipse(pen,x+w*0.38f,y+1,w*0.24f,h*0.24f); g.DrawEllipse(pen,x+1,y+h*0.72f,w*0.24f,h*0.24f); g.DrawEllipse(pen,x+w*0.75f,y+h*0.72f,w*0.24f,h*0.24f);
                        g.DrawLine(pen,x+w/2,y+h*0.25f,x+w*0.14f,y+h*0.72f); g.DrawLine(pen,x+w/2,y+h*0.25f,x+w*0.86f,y+h*0.72f); g.DrawLine(pen,x+w*0.25f,y+h*0.84f,x+w*0.75f,y+h*0.84f);
                        break;
                    case Glyph.Activity:
                        g.DrawLines(pen,new[]{new PointF(x+1,y+h*0.75f),new PointF(x+w*0.3f,y+h*0.75f),new PointF(x+w*0.42f,y+h*0.25f),new PointF(x+w*0.58f,y+h-1),new PointF(x+w*0.7f,y+h*0.55f),new PointF(x+w-1,y+h*0.55f)});
                        break;
                    case Glyph.Devices:
                        g.DrawRectangle(pen,x+1,y+h*0.18f,w*0.62f,h*0.5f); g.DrawLine(pen,x+w*0.2f,y+h-1,x+w*0.45f,y+h-1);
                        g.DrawRectangle(pen,x+w*0.68f,y+h*0.38f,w*0.28f,h*0.58f);
                        break;
                    case Glyph.Database:
                        g.DrawEllipse(pen,x+w*0.18f,y+1,w*0.64f,h*0.28f);
                        g.DrawLines(pen,new[]{new PointF(x+w*0.18f,y+h*0.15f),new PointF(x+w*0.18f,y+h*0.85f),new PointF(x+w*0.82f,y+h*0.85f),new PointF(x+w*0.82f,y+h*0.15f)});
                        g.DrawArc(pen,x+w*0.18f,y+h*0.36f,w*0.64f,h*0.28f,0,180);
                        break;
                    case Glyph.Key:
                        g.DrawEllipse(pen,x+1,y+h*0.28f,w*0.44f,h*0.44f);
                        g.DrawLine(pen,x+w*0.42f,y+h*0.5f,x+w-1,y+h*0.5f); g.DrawLine(pen,x+w*0.72f,y+h*0.5f,x+w*0.72f,y+h*0.72f); g.DrawLine(pen,x+w-1,y+h*0.5f,x+w-1,y+h*0.78f);
                        break;
                    case Glyph.Book:
                        g.DrawLines(pen,new[]{new PointF(x+w/2,y+h*0.2f),new PointF(x+w*0.2f,y+1),new PointF(x+w*0.2f,y+h-1),new PointF(x+w/2,y+h*0.82f),new PointF(x+w*0.8f,y+h-1),new PointF(x+w*0.8f,y+1),new PointF(x+w/2,y+h*0.2f)});
                        g.DrawLine(pen,x+w/2,y+h*0.2f,x+w/2,y+h*0.82f);
                        break;
                    case Glyph.Toolbox:
                        g.DrawRectangle(pen,x+1,y+h*0.34f,w-2,h*0.58f); g.DrawArc(pen,x+w*0.3f,y+h*0.12f,w*0.4f,h*0.34f,180,180);
                        g.DrawLine(pen,x+1,y+h*0.58f,x+w-1,y+h*0.58f); g.DrawRectangle(pen,x+w*0.42f,y+h*0.52f,w*0.16f,h*0.16f);
                        break;
                    case Glyph.Send:
                        g.DrawPolygon(pen,new[]{new PointF(x+1,y+h*0.5f),new PointF(x+w-1,y+1),new PointF(x+w*0.68f,y+h-1),new PointF(x+w*0.48f,y+h*0.62f),new PointF(x+1,y+h*0.5f)});
                        g.DrawLine(pen,x+w*0.48f,y+h*0.62f,x+w-1,y+1);
                        break;
                    case Glyph.Cloud:
                        g.DrawArc(pen,x+w*0.08f,y+h*0.38f,w*0.42f,h*0.42f,90,180);
                        g.DrawArc(pen,x+w*0.3f,y+h*0.16f,w*0.46f,h*0.52f,180,180);
                        g.DrawArc(pen,x+w*0.58f,y+h*0.4f,w*0.36f,h*0.4f,270,180);
                        g.DrawLine(pen,x+w*0.28f,y+h*0.8f,x+w*0.76f,y+h*0.8f);
                        break;
                    default:
                        g.DrawEllipse(pen, x + 2, y + 2, w - 4, h - 4);
                        break;
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                TabControl = null;
                _tip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
