using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer
{
    // Live-state toggle catalog section inside the single General
    // tab (General and Windows Features catalogs are separate
    // classified sections). State is read from Windows (ToggleStateReader),
    // never from app cache.
    //
    // UI direction (owner, 2026-12-19 font fix): standard ramp
    // section 13pt semibold / label 10pt / desc 9pt / button 10pt /
    // switch 9pt, row min 52 logical, gap 8, card padding left 20
    // right 16, ONE integrated switch (ON/OFF text + 52x28 track,
    // no separate pill) fully inside the viewport. Font root
    // cause of the huge VN rows: AutoScale multiplies explicit
    // fonts per pass and nothing restored standard pt, so the
    // AutoSize name label wrapped at inflated pt and grew every
    // row; PinStandardFonts() re-pins exact pt in ScaleControl /
    // ApplyTheme / OnHandleCreated / RefreshLanguage. Point sizes
    // are never Draw.SI-multiplied. Policy/edition/probe detail
    // stays in the hover explanation only; a switch that cannot be
    // changed is disabled and muted, and its hover says why.
    // Status-only items get one Guide button instead of a switch.
    internal sealed class ToggleCatalogSection : TableLayoutPanel, IThemeable
    {
        readonly string _tab;
        readonly List<CatalogCard> _cards = new List<CatalogCard>();
        readonly List<Label> _categoryLabels = new List<Label>();
        readonly Label _header;
        readonly Label _subtitle;
        readonly FluentButton _refresh;
        readonly HashSet<Control> _filterHidden = new HashSet<Control>();
        bool _refreshing;
        bool _sizing;

        static bool Vn { get { return OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN; } }
        static string L(string en, string vn) { return I18n.Pick(en, vn); }

        public ToggleCatalogSection(string tab)
        {
            _tab = tab;
            Name = "toggleCatalog" + tab;
            Margin = new Padding(0);
            Padding = new Padding(0);
            ColumnCount = 1;
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize;
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            // Width is set at the END of the ctor: setting it here fired
            // OnResize before _header existed -> NRE, InitToggleCatalog
            // FAILED (owner app.log 2026-12-19).

            _header = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                Font = Typography.Get(Typography.SectionPt, Typography.Weight.Semibold),
                Margin = new Padding(0, 0, 0, 8)
            };
            ThemeManager.SetRole(_header, TextRole.Primary);
            AddRow(_header);

            _subtitle = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                Font = Typography.Get(Typography.DescPt, Typography.Weight.Regular),
                Margin = new Padding(0, 0, 0, 8)
            };
            ThemeManager.SetRole(_subtitle, TextRole.Secondary);
            AddRow(_subtitle);

            _refresh = new FluentButton
            {
                Height = 36,
                Width = 220,
                Kind = ButtonKind.Standard,
                Font = Typography.Get(Typography.ButtonPt, Typography.Weight.Semibold),
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 0, 0, 12)
            };
            _refresh.Click += (s, e) => RefreshStates();
            AddRow(_refresh);

            string lastCategory = null;
            foreach (ToggleDefinition def in ToggleCatalog.ForTab(tab))
            {
                if (def.Category != lastCategory)
                {
                    lastCategory = def.Category;
                    Label categoryLabel = new Label
                    {
                        Text = CategoryName(lastCategory),
                        AutoSize = true,
                        Dock = DockStyle.Fill,
                        Font = Typography.Get(Typography.SectionPt, Typography.Weight.Semibold),
                        ForeColor = ThemeManager.Current.TextPrimary,
                        Margin = new Padding(0, 16, 0, 8),
                        Tag = "catalogCategory:" + lastCategory
                    };
                    ThemeManager.SetRole(categoryLabel, TextRole.Primary);
                    _categoryLabels.Add(categoryLabel);
                    AddRow(categoryLabel);
                }
                CatalogCard card = new CatalogCard(def);
                _cards.Add(card);
                AddRow(card);
            }
            Width = 440; // logical; ColumnsPanel stretches to column
            RefreshLanguage();
            FitHeight();
        }

        internal void PinStandardFonts()
        {
            Typography.Pin(_header, Typography.SectionPt, Typography.Weight.Semibold);
            Typography.Pin(_subtitle, Typography.DescPt, Typography.Weight.Regular);
            Typography.Pin(_refresh, Typography.ButtonPt, Typography.Weight.Semibold);
            foreach (Label label in _categoryLabels)
                Typography.Pin(label, Typography.SectionPt, Typography.Weight.Semibold);
            foreach (CatalogCard card in _cards) card.PinStandardFonts();
        }

        public void ApplyTheme(Palette palette)
        {
            PinStandardFonts();
            if (_header != null)
            {
                _header.ForeColor = palette.TextPrimary;
                _header.BackColor = palette.WindowBg;
            }
            if (_subtitle != null)
            {
                _subtitle.ForeColor = palette.TextSecondary;
                _subtitle.BackColor = palette.WindowBg;
            }
            foreach (Label label in _categoryLabels) label.ForeColor = palette.TextPrimary;
            Invalidate();
        }

        // Bounds may AutoScale; fonts must not multiply.
        protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
        {
            base.ScaleControl(factor, specified);
            PinStandardFonts();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Draw.UpdateDpiScale(this);
            PinStandardFonts();
        }

        void AddRow(Control control)
        {
            int row = RowCount;
            RowCount = row + 1;
            RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(control, 0, row);
        }

        // Height always comes from the layout engine's preferred size
        // at the current width/font/DPI - never a fixed number.
        void FitHeight()
        {
            if (_sizing || Width <= 0) return;
            _sizing = true;
            try
            {
                int height = GetPreferredSize(new Size(Width, 0)).Height;
                if (height > 0 && Height != height) Height = height;
            }
            finally { _sizing = false; }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_header == null) return; // resize during ctor, before header built
            if (Width > 0)
            {
                // Never wider than the section itself (no overflow).
                int textWidth = Math.Max(1, Width - Draw.SI(12));
                if (_header.MaximumSize.Width != textWidth)
                    _header.MaximumSize = new Size(textWidth, 0);
                if (_subtitle != null && _subtitle.MaximumSize.Width != textWidth)
                    _subtitle.MaximumSize = new Size(textWidth, 0);
            }
            FitHeight();
        }

        static string CategoryName(string category)
        {
            switch (category)
            {
                case "Privacy": return L("Privacy & Telemetry", "Riêng tư & Telemetry");
                case "Performance": return L("Performance & Gaming", "Hiệu năng & Gaming");
                case "Explorer": return L("File Explorer & UI", "File Explorer & Giao diện");
                case "Security": return L("Security & Defender", "Bảo mật & Defender");
                case "Update": return L("Windows Update & Maintenance", "Windows Update & Bảo trì");
                case "System": return L("System & Power User", "Hệ thống & Power User");
                default: return category;
            }
        }

        public void RefreshLanguage()
        {
            if (_header == null || _refresh == null) return;
            PinStandardFonts();
            _header.Text = _tab == "General"
                    ? L("Toggle Catalog (General) — live Windows state",
                        "Danh mục Toggle (Chung) — trạng thái Windows thực tế")
                    : L("Toggle Catalog (Windows Features) — live Windows state",
                        "Danh mục Toggle (Tính năng Windows) — trạng thái Windows thực tế");
            _header.ForeColor = ThemeManager.Current.TextPrimary;
            _header.BackColor = ThemeManager.Current.WindowBg;
            if (_subtitle != null)
            {
                _subtitle.Text = L("ON = feature enabled. State is read from Windows, not saved settings.",
                             "BẬT = tính năng đang bật. Trạng thái đọc từ Windows, không phải cài đặt đã lưu.");
                _subtitle.ForeColor = ThemeManager.Current.TextSecondary;
                _subtitle.BackColor = ThemeManager.Current.WindowBg;
            }
            _refresh.Text = L("Refresh live state", "Làm mới trạng thái");
            // Measured at the pinned 10pt so EN/VN text never clips,
            // whatever DPI the section was created at.
            _refresh.Size = PanelUi.MeasuredButtonSize(
                _refresh.Text, _refresh.Font, 220, 36);
            foreach (Control c in Controls)
            {
                Label label = c as Label;
                if (label != null && label.Tag is string && ((string)label.Tag).StartsWith("catalogCategory:"))
                    label.Text = CategoryName(((string)label.Tag).Substring("catalogCategory:".Length));
            }
            foreach (CatalogCard card in _cards) card.RefreshLanguage();
            FitHeight();
        }

        /// <summary>
        /// Purely visual filter for General quick search: hides/shows cards without
        /// modifying any toggle state, and only restores controls hidden by this filter.
        /// </summary>
        internal void ApplyVisualFilter(string query)
        {
            string q = (query ?? string.Empty).Trim();
            SuspendLayout();
            try
            {
                foreach (Control c in _filterHidden)
                {
                    if (c != null && !c.IsDisposed) c.Visible = true;
                }
                _filterHidden.Clear();

                if (q.Length > 0)
                {
                    Dictionary<string, bool> categoryHasMatch = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                    foreach (CatalogCard card in _cards)
                    {
                        if (!LayoutUtil.IsShown(card)) continue;
                        string nameEn = card.Definition.Name(false) ?? string.Empty;
                        string nameVn = card.Definition.Name(true) ?? string.Empty;
                        bool match = nameEn.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                            || nameVn.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                        if (match)
                        {
                            categoryHasMatch[card.Definition.Category] = true;
                        }
                        else
                        {
                            card.Visible = false;
                            _filterHidden.Add(card);
                        }
                    }

                    foreach (Label catLabel in _categoryLabels)
                    {
                        string tag = catLabel.Tag as string;
                        string cat = (tag != null && tag.StartsWith("catalogCategory:", StringComparison.Ordinal))
                            ? tag.Substring("catalogCategory:".Length) : string.Empty;
                        bool hasMatch;
                        if (!categoryHasMatch.TryGetValue(cat, out hasMatch) || !hasMatch)
                        {
                            if (LayoutUtil.IsShown(catLabel))
                            {
                                catLabel.Visible = false;
                                _filterHidden.Add(catLabel);
                            }
                        }
                    }
                }
            }
            finally
            {
                ResumeLayout(true);
            }
            FitHeight();
        }

        public void RefreshStates()
        {
            if (_refreshing) return;
            _refreshing = true;
            _refresh.Enabled = false;
            List<ToggleDefinition> defs = new List<ToggleDefinition>();
            foreach (CatalogCard c in _cards) defs.Add(c.Definition);
            Task.Run(() =>
            {
                Dictionary<string, ToggleReading> results = new Dictionary<string, ToggleReading>();
                foreach (ToggleDefinition def in defs) results[def.Id] = ToggleStateReader.Read(def);
                return results;
            }).ContinueWith(task =>
            {
                _refreshing = false;
                if (IsDisposed || Disposing) return;
                _refresh.Enabled = true;
                if (task.IsFaulted || task.Result == null) return;
                foreach (CatalogCard card in _cards)
                {
                    ToggleReading reading;
                    if (task.Result.TryGetValue(card.Definition.Id, out reading))
                        card.SetReading(reading);
                }
                FitHeight();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) { RefreshLanguage(); RefreshStates(); }
        }
    }

    // One feature = one bordered card, standard specs: min row 52,
    // gap 8, padding left 20 / right 16, name label 10pt wrapping
    // left, ONE integrated switch (state text 9pt + 52x28) right;
    // status-only items get plain state text + Guide button.
    // No pill, no extra text lines. Fonts pinned exact pt (see
    // section comment); padding/minimum re-pinned in device px in
    // ScaleControl/OnHandleCreated so creation timing vs form
    // AutoScale cannot double-scale or under-scale them.
    internal sealed class CatalogCard : TableLayoutPanel, IThemeable
    {
        public readonly ToggleDefinition Definition;
        readonly Label _name;
        readonly Label _state; // plain text, guidance-only cards only
        readonly MoonToggle _toggle;
        readonly FluentButton _guidance;
        readonly Timer _tipTimer = new Timer { Interval = 450 };
        bool _hover;
        bool _suppress;
        ToggleReading _reading;

        static bool Vn { get { return OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN; } }
        static string L(string en, string vn) { return I18n.Pick(en, vn); }

        public CatalogCard(ToggleDefinition def)
        {
            Definition = def;
            Name = "catalog_" + def.Id;
            Dock = DockStyle.Fill;
            Margin = new Padding(0, 0, 0, 8);
            Padding = new Padding(20, 10, 16, 10);
            MinimumSize = new Size(280, 52);
            ColumnCount = 3;
            RowCount = 1;
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize;
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            RowStyles.Add(new RowStyle(SizeType.AutoSize));
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            _name = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                Font = Typography.Get(Typography.LabelPt, Typography.Weight.Semibold),
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = new Padding(0)
            };
            _state = new Label
            {
                AutoSize = true,
                Font = Typography.Get(Typography.SwitchPt, Typography.Weight.Semibold),
                TextAlign = ContentAlignment.MiddleRight,
                Anchor = AnchorStyles.None,
                Margin = new Padding(8, 0, 0, 0),
                Visible = def.GuidanceOnly
            };
            ThemeManager.SetRole(_name, TextRole.Primary);
            ThemeManager.SetRole(_state, TextRole.Secondary);
            _toggle = new MoonToggle
            {
                AutoSize = false,
                Font = Typography.Get(Typography.SwitchPt, Typography.Weight.Semibold),
                Anchor = AnchorStyles.None,
                Margin = new Padding(8, 0, 0, 0),
                Visible = !def.GuidanceOnly
            };
            _toggle.CheckedChanged += Toggle_CheckedChanged;
            _guidance = new FluentButton
            {
                Size = new Size(96, 36),
                Kind = ButtonKind.Standard,
                Font = Typography.Get(Typography.ButtonPt, Typography.Weight.Semibold),
                Anchor = AnchorStyles.None,
                Margin = new Padding(8, 0, 0, 0),
                Visible = def.GuidanceOnly
            };
            _guidance.Click += Guidance_Click;

            Controls.Add(_name, 0, 0);
            Controls.Add(_state, 1, 0);
            Controls.Add(_toggle, 2, 0);
            Controls.Add(_guidance, 2, 0);

            foreach (Control c in new Control[] { this, _name, _state, _toggle })
            {
                c.MouseEnter += (s, e) => { _hover = true; _tipTimer.Start(); ApplyTheme(ThemeManager.Current); };
                c.MouseLeave += (s, e) =>
                {
                    // Only clear hover when the cursor really left the
                    // card (moving name -> switch is still inside).
                    if (IsHandleCreated && RectangleToScreen(ClientRectangle).Contains(Cursor.Position)) return;
                    _hover = false; _tipTimer.Stop(); TipBubble.HideHover(_name);
                    ApplyTheme(ThemeManager.Current);
                };
            }
            _tipTimer.Tick += (s, e) =>
            {
                _tipTimer.Stop();
                if (_hover) TipBubble.ShowHover(_name, Definition.Name(Vn), HoverText());
            };
            RefreshLanguage();
            SetReading(new ToggleReading
            {
                State = ToggleLiveState.Unknown,
                DetailEn = "Reading the real Windows state…",
                DetailVn = "Đang đọc trạng thái Windows thực tế…"
            });
        }

        internal void PinStandardFonts()
        {
            Typography.Pin(_name, Typography.LabelPt, Typography.Weight.Semibold);
            Typography.Pin(_state, Typography.SwitchPt, Typography.Weight.Semibold);
            Typography.Pin(_toggle, Typography.SwitchPt, Typography.Weight.Semibold);
            Typography.Pin(_guidance, Typography.ButtonPt, Typography.Weight.Semibold);
        }

        // Device-px geometry, re-pinned after any AutoScale pass so
        // padding right is exactly the standard 16 logical inset
        // and the row minimum is exactly 52 logical at this DPI.
        void PinGeometry()
        {
            Padding = new Padding(Draw.SI(20), Draw.SI(8), Draw.SI(16), Draw.SI(8));
            Margin = new Padding(0, 0, 0, Draw.SI(6));
            MinimumSize = new Size(Draw.SI(260), Draw.SI(46));
            _toggle.Margin = new Padding(Draw.SI(8), 0, 0, 0);
            _state.Margin = new Padding(Draw.SI(8), 0, 0, 0);
            _guidance.Margin = new Padding(Draw.SI(8), 0, 0, 0);
            _guidance.Size = PanelUi.MeasuredButtonSize(
                _guidance.Text, _guidance.Font, 96, 36);
        }

        protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
        {
            base.ScaleControl(factor, specified);
            PinStandardFonts();
            PinGeometry();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Draw.UpdateDpiScale(this);
            PinStandardFonts();
            PinGeometry();
        }

        static readonly System.Collections.Generic.HashSet<string> _geometryLogged =
            new System.Collections.Generic.HashSet<string>();

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            // Constrain the wrapping name label to the space left of
            // the actual switch/button so the auto-size row grows
            // instead of clipping or overlapping.
            if (Width > 0)
            {
                int reserve = _toggle.Visible
                    ? _toggle.GetPreferredSize(Size.Empty).Width + _toggle.Margin.Left
                    : _state.GetPreferredSize(Size.Empty).Width + _state.Margin.Left
                        + _guidance.Width + _guidance.Margin.Left;
                int textWidth = Math.Max(Draw.SI(80),
                    Width - Padding.Horizontal - reserve);
                if (_name.MaximumSize.Width != textWidth)
                    _name.MaximumSize = new Size(textWidth, 0);
            }
            if (IsHandleCreated && Width > 0 && Height > 0)
            {
                Control right = _toggle.Visible ? (Control)_toggle : _guidance;
                int rightInset = Width - right.Right;
                float namePt = _name.Font != null ? _name.Font.SizeInPoints : 0f;
                float switchPt = _toggle.Font != null ? _toggle.Font.SizeInPoints : 0f;
                bool ok = Math.Abs(rightInset - Draw.SI(16)) <= 1
                    && right.Bottom <= Height && _name.Right <= right.Left
                    && Math.Abs(namePt - Typography.LabelPt) < 0.01f
                    && Math.Abs(switchPt - Typography.SwitchPt) < 0.01f;
                string key = Name + ":" + ok + ":" + Width + "x" + Height
                    + ":" + namePt + "/" + switchPt;
                bool fresh;
                lock (_geometryLogged) { fresh = _geometryLogged.Add(key); }
                if (fresh)
                {
                    string message = "CatalogCard geometry " + (ok ? "ok " : "BAD ")
                        + Name + " card=" + Bounds + " name=" + _name.Bounds
                        + " namePt=" + namePt.ToString("0.0")
                        + " toggle=" + _toggle.Bounds
                        + " switchPt=" + switchPt.ToString("0.0")
                        + " rightInset=" + rightInset
                        + " dpiScale=" + Draw.DpiScale.ToString("0.00");
                    if (ok) AppLog.Info("ui", message);
                    else AppLog.Error("ui", message);
                }
            }
        }

        string HoverText()
        {
            string what = Vn ? Definition.WhatVn : Definition.WhatEn;
            string caution = Vn ? Definition.CautionVn : Definition.CautionEn;
            string detail = _reading == null ? string.Empty
                : (Vn ? _reading.DetailVn : _reading.DetailEn);
            List<string> notes = new List<string>();
            notes.Add(Definition.Risk == ToggleRiskLevel.High ? L("Risk: High", "Rủi ro: Cao")
                : Definition.Risk == ToggleRiskLevel.Medium ? L("Risk: Medium", "Rủi ro: Trung bình")
                : L("Risk: Low", "Rủi ro: Thấp"));
            if (Definition.RequiresAdmin) notes.Add("Admin");
            if (Definition.RequiresRestart) notes.Add(L("Restart needed", "Cần khởi động lại"));
            if (Definition.RequiresExplorerRestart) notes.Add(L("Explorer restart needed", "Cần khởi động lại Explorer"));
            if (Definition.GuidanceOnly) notes.Add(L("Status only — the app does not change this", "Chỉ xem trạng thái — ứng dụng không thay đổi mục này"));
            else if (!_toggle.Enabled) notes.Add(L("Cannot be changed here — see the detail below", "Không đổi được tại đây — xem chi tiết bên dưới"));
            notes.Add(L("Supported: ", "Hỗ trợ: ") + Definition.SupportedOs);

            string text;
            if (Vn)
                text = "Là gì: " + what
                    + "\n\nKhi BẬT: Tính năng được bật trên Windows."
                    + "\n\nKhi TẮT: Tính năng bị tắt; trạng thái luôn đọc lại từ Windows thực tế."
                    + "\n\nLưu ý: " + caution;
            else
                text = "What it does: " + what
                    + "\n\nWhen ON: The feature is enabled in Windows."
                    + "\n\nWhen OFF: The feature is disabled; state is always re-read from real Windows."
                    + "\n\nCaution: " + caution;
            text += "\n\n" + string.Join("  •  ", notes.ToArray());
            if (!string.IsNullOrEmpty(detail))
                text += "\n\n" + L("Current Windows detail: ", "Chi tiết Windows hiện tại: ") + detail;
            return text;
        }

        public void RefreshLanguage()
        {
            PinStandardFonts();
            _name.Text = Definition.Name(Vn);
            _guidance.Text = L("Guide", "Hướng dẫn");
            _guidance.Size = PanelUi.MeasuredButtonSize(
                _guidance.Text, _guidance.Font, 96, 36);
            ApplyTheme(ThemeManager.Current);
            if (_reading != null) SetReading(_reading);
        }

        // The switch and the small text show only the actual ON/OFF
        // read from Windows. Anything that cannot be changed here is
        // a disabled switch; the reason lives in the hover detail.
        public void SetReading(ToggleReading reading)
        {
            _reading = reading;
            bool on = reading.State == ToggleLiveState.On
                || (reading.State == ToggleLiveState.Managed && reading.ForcedOn == true);
            bool known = reading.State != ToggleLiveState.Unknown;
            bool changeable = !Definition.GuidanceOnly
                && (reading.State == ToggleLiveState.On
                    || reading.State == ToggleLiveState.Off
                    || reading.State == ToggleLiveState.Managed);

            _suppress = true;
            try { _toggle.Checked = on; }
            finally { _suppress = false; }
            _toggle.Enabled = changeable;

            Palette p = ThemeManager.Current;
            string stateText = !known ? "—" : on ? L("ON", "BẬT") : L("OFF", "TẮT");
            _toggle.StateText = !known ? "—" : on ? L("ON", "BẬT") : string.Empty;
            _state.Text = stateText;
            _state.ForeColor = !known || !changeable ? p.TextDisabled
                : on ? p.ToggleOnText : p.TextSecondary;
            Color fill = CardFill;
            BackColor = fill;
            _name.BackColor = fill;
            _state.BackColor = fill;
            _toggle.BackColor = fill;
            // A switch that cannot be changed here is muted as a
            // whole row, not only greyed at the knob.
            bool muted = !changeable && !Definition.GuidanceOnly;
            _name.ForeColor = muted ? p.TextSecondary : p.TextPrimary;
            ThemeManager.SetRole(_name, muted ? TextRole.Secondary : TextRole.Primary);
            Invalidate();
        }

        void Guidance_Click(object sender, EventArgs e)
        {
            FluentMessageBox.Show(HoverText(),
                Definition.Name(Vn), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void Toggle_CheckedChanged(object sender, EventArgs e)
        {
            if (_suppress || _reading == null) return;
            bool wantOn = _toggle.Checked;
            bool wasOn = _reading.State == ToggleLiveState.On
                || (_reading.State == ToggleLiveState.Managed && _reading.ForcedOn == true);

            if (Definition.Risk == ToggleRiskLevel.High || Definition.Risk == ToggleRiskLevel.Medium)
            {
                string caution = Vn ? Definition.CautionVn : Definition.CautionEn;
                DialogResult answer = FluentMessageBox.Show(
                    Definition.Name(Vn) + "\n\n" + caution + "\n\n"
                    + L("Continue?", "Tiếp tục?"),
                    Constants.APP_NAME, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (answer != DialogResult.Yes) { SetReading(_reading); return; }
            }
            if (Definition.Risk == ToggleRiskLevel.High)
            {
                DialogResult rp = FluentMessageBox.Show(
                    L("Create a restore point first? (Recommended)", "Tạo restore point trước? (Khuyên dùng)"),
                    Constants.APP_NAME, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (rp == DialogResult.Cancel) { SetReading(_reading); return; }
                if (rp == DialogResult.Yes)
                {
                    string rpMessage;
                    if (!TweakUndoHelper.CreateRestorePointVerified(
                            "AIO Tools - before " + Definition.Id, out rpMessage))
                    {
                        FluentMessageBox.Show(rpMessage, Constants.APP_NAME,
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        SetReading(_reading);
                        return;
                    }
                }
            }

            _toggle.Enabled = false;
            Task.Run(() =>
            {
                string message;
                bool ok = ToggleStateReader.Apply(Definition, wantOn, out message);
                ToggleReading after = ToggleStateReader.Read(Definition);
                return new object[] { ok, message, after };
            }).ContinueWith(task =>
            {
                if (IsDisposed || Disposing) return;
                object[] result = task.IsFaulted ? null : task.Result;
                if (result == null)
                {
                    SetReading(ToggleStateReader.Read(Definition));
                    return;
                }
                bool ok = (bool)result[0];
                string message = (string)result[1];
                ToggleReading after = (ToggleReading)result[2];
                SetReading(after);
                if (ok)
                {
                    TweakUndoHelper.RecordChange("catalog:" + Definition.Id,
                        Definition.Name(Vn), CategoryText(), wasOn, wantOn);
                    if (!string.IsNullOrEmpty(message) &&
                        message.IndexOf("Verified by re-reading", StringComparison.Ordinal) < 0)
                        FluentMessageBox.Show(message, Constants.APP_NAME,
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else if (!string.IsNullOrEmpty(message))
                {
                    FluentMessageBox.Show(message, Constants.APP_NAME,
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        string CategoryText()
        {
            return Definition.Tab == "General" ? "General" : "General — Windows Features";
        }

        Color CardFill
        {
            get
            {
                Palette p = ThemeManager.Current;
                if (_hover) return p.Layer1Hover;
                if (_toggle != null && _toggle.Checked && _toggle.Enabled)
                    return ColorMath.Blend(p.Layer1, p.ToggleOn, p.IsDark ? 0.06 : 0.03);
                return p.Layer1;
            }
        }

        public void ApplyTheme(Palette palette)
        {
            PinStandardFonts();
            Color fill = CardFill;
            BackColor = fill;
            _name.BackColor = fill;
            if (_reading == null) _name.ForeColor = palette.TextPrimary;
            _toggle.ApplyTheme(palette);
            _guidance.ApplyTheme(palette);
            if (_reading != null) SetReading(_reading);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = ThemeManager.Current;
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : p.WindowBg);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            bool isActive = _toggle != null && _toggle.Checked && _toggle.Enabled;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (System.Drawing.Drawing2D.GraphicsPath path = Draw.RoundedRect(r, Draw.S(10)))
            {
                using (SolidBrush b = new SolidBrush(CardFill)) g.FillPath(b, path);
                using (Pen pen = new Pen(_hover ? p.StrokeStrong : p.Stroke,
                    Math.Max(1f, Draw.S(1f)))) g.DrawPath(pen, path);
            }
            if (isActive)
            {
                float barW = Draw.S(2.5f);
                float barPad = Draw.S(8f);
                float barH = Math.Max(Draw.S(14f), Height - barPad * 2f);
                RectangleF bar = new RectangleF(Draw.S(1.5f), (Height - barH) / 2f, barW, barH);
                using (System.Drawing.Drawing2D.GraphicsPath bp = Draw.RoundedRect(bar, barW / 2f))
                using (SolidBrush ab = new SolidBrush(p.IsDark ? p.ToggleOnText : p.ToggleOn))
                    g.FillPath(ab, bp);
            }
            base.OnPaint(e);
        }
    }
}
