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
    // UI direction (owner, 2026-12-19): deliberately simple and robust.
    // Standard TableLayoutPanel rows that size themselves from the
    // actual font/DPI - no fixed card heights, no absolute label
    // positions (those clipped/overlapped vertically at 200% DPI).
    // Each feature shows exactly one toggle switch plus a small
    // ON/OFF text. Policy/edition/probe detail stays in the hover
    // explanation only; a switch that cannot be changed is simply
    // disabled and its hover says why. Status-only items get one
    // Guide button instead of a switch.
    internal sealed class ToggleCatalogSection : TableLayoutPanel
    {
        readonly string _tab;
        readonly List<CatalogCard> _cards = new List<CatalogCard>();
        readonly Label _header;
        readonly FluentButton _refresh;
        bool _refreshing;
        bool _sizing;

        static bool Vn { get { return OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN; } }
        static string L(string en, string vn) { return Vn ? vn : en; }

        public ToggleCatalogSection(string tab)
        {
            _tab = tab;
            Name = "toggleCatalog" + tab;
            Margin = new Padding(0, 0, 0, Draw.SI(16));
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
                Font = Typography.Get(11f, Typography.Weight.Semibold),
                Margin = new Padding(Draw.SI(4), Draw.SI(8), Draw.SI(4), Draw.SI(2))
            };
            AddRow(_header);

            _refresh = new FluentButton
            {
                Height = Draw.SI(34),
                Width = Draw.SI(220),
                Kind = ButtonKind.Subtle,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(Draw.SI(4), Draw.SI(2), Draw.SI(4), Draw.SI(8))
            };
            _refresh.Click += (s, e) => RefreshStates();
            AddRow(_refresh);

            string lastCategory = null;
            foreach (ToggleDefinition def in ToggleCatalog.ForTab(tab))
            {
                if (def.Category != lastCategory)
                {
                    lastCategory = def.Category;
                    AddRow(new Label
                    {
                        Text = CategoryName(lastCategory),
                        AutoSize = true,
                        Dock = DockStyle.Fill,
                        Font = Typography.Get(10.5f, Typography.Weight.Semibold),
                        ForeColor = ThemeManager.Current.AccentText,
                        Margin = new Padding(Draw.SI(4), Draw.SI(10), Draw.SI(4), Draw.SI(4)),
                        Tag = "catalogCategory:" + lastCategory
                    });
                }
                CatalogCard card = new CatalogCard(def);
                _cards.Add(card);
                AddRow(card);
            }
            Width = Draw.SI(475);
            RefreshLanguage();
            FitHeight();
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
                int textWidth = Math.Max(Draw.SI(160), Width - Draw.SI(12));
                if (_header.MaximumSize.Width != textWidth)
                    _header.MaximumSize = new Size(textWidth, 0);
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
            _header.Text = (_tab == "General"
                    ? L("Toggle Catalog (General) — live Windows state",
                        "Danh mục Toggle (Chung) — trạng thái Windows thực tế")
                    : L("Toggle Catalog (Windows Features) — live Windows state",
                        "Danh mục Toggle (Tính năng Windows) — trạng thái Windows thực tế"))
                + "\r\n" + L("ON = feature enabled. State is read from Windows, not saved settings.",
                             "BẬT = tính năng đang bật. Trạng thái đọc từ Windows, không phải cài đặt đã lưu.");
            _header.ForeColor = ThemeManager.Current.TextPrimary;
            _refresh.Text = L("Refresh live state", "Làm mới trạng thái");
            foreach (Control c in Controls)
            {
                Label label = c as Label;
                if (label != null && label.Tag is string && ((string)label.Tag).StartsWith("catalogCategory:"))
                    label.Text = CategoryName(((string)label.Tag).Substring("catalogCategory:".Length));
            }
            foreach (CatalogCard card in _cards) card.RefreshLanguage();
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

    // One feature = one auto-height row: wrapping name label on the
    // left, a single toggle switch and small ON/OFF text on the right
    // (or one Guide button for status-only items). No other text lines.
    internal sealed class CatalogCard : TableLayoutPanel, IThemeable
    {
        public readonly ToggleDefinition Definition;
        readonly Label _name;
        readonly Label _state;
        readonly MoonToggle _toggle;
        readonly FluentButton _guidance;
        readonly Timer _tipTimer = new Timer { Interval = 450 };
        bool _hover;
        bool _suppress;
        ToggleReading _reading;

        static bool Vn { get { return OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN; } }
        static string L(string en, string vn) { return Vn ? vn : en; }

        public CatalogCard(ToggleDefinition def)
        {
            Definition = def;
            Name = "catalog_" + def.Id;
            Dock = DockStyle.Fill;
            Margin = new Padding(0, 0, 0, Draw.SI(8));
            Padding = new Padding(Draw.SI(14), Draw.SI(8), Draw.SI(12), Draw.SI(8));
            ColumnCount = 2;
            RowCount = 2;
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize;
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            RowStyles.Add(new RowStyle(SizeType.AutoSize));
            RowStyles.Add(new RowStyle(SizeType.AutoSize));
            DoubleBuffered = true;

            _name = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                Font = Typography.Get(10.5f, Typography.Weight.Semibold),
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = new Padding(0)
            };
            _state = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                Font = Typography.Get(9f, Typography.Weight.Semibold),
                TextAlign = ContentAlignment.MiddleCenter,
                Margin = new Padding(0, Draw.SI(2), 0, 0)
            };
            _toggle = new MoonToggle
            {
                Size = new Size(Draw.SI(52), Draw.SI(28)),
                Anchor = AnchorStyles.None,
                Margin = new Padding(Draw.SI(10), 0, 0, 0),
                Visible = !def.GuidanceOnly
            };
            _toggle.CheckedChanged += Toggle_CheckedChanged;
            _guidance = new FluentButton
            {
                Size = new Size(Draw.SI(104), Draw.SI(32)),
                Kind = ButtonKind.Subtle,
                Anchor = AnchorStyles.None,
                Margin = new Padding(Draw.SI(10), 0, 0, 0),
                Visible = def.GuidanceOnly
            };
            _guidance.Click += Guidance_Click;

            Controls.Add(_name, 0, 0);
            SetRowSpan(_name, 2);
            Controls.Add(_toggle, 1, 0);
            Controls.Add(_guidance, 1, 0);
            SetRowSpan(_guidance, 2);
            Controls.Add(_state, 1, 1);

            foreach (Control c in new Control[] { this, _name, _state })
            {
                c.MouseEnter += (s, e) => { _hover = true; _tipTimer.Start(); };
                c.MouseLeave += (s, e) => { _hover = false; _tipTimer.Stop(); TipBubble.HideHover(_name); };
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

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            // Constrain the wrapping name label to the space left of
            // the switch so the auto-size row grows instead of clipping.
            if (Width > 0)
            {
                int textWidth = Math.Max(Draw.SI(140),
                    Width - Padding.Horizontal - Draw.SI(130));
                if (_name.MaximumSize.Width != textWidth)
                    _name.MaximumSize = new Size(textWidth, 0);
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
            _name.Text = Definition.Name(Vn);
            _guidance.Text = L("Guide", "Hướng dẫn");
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
            Palette p = ThemeManager.Current;
            _state.Text = !known ? "—" : on ? L("ON", "BẬT") : L("OFF", "TẮT");
            _state.ForeColor = on ? p.Success : p.TextSecondary;

            _suppress = true;
            try { _toggle.Checked = on; }
            finally { _suppress = false; }
            _toggle.Enabled = !Definition.GuidanceOnly
                && (reading.State == ToggleLiveState.On
                    || reading.State == ToggleLiveState.Off
                    || reading.State == ToggleLiveState.Managed);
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

        public void ApplyTheme(Palette palette)
        {
            BackColor = palette.Layer1;
            _name.ForeColor = palette.TextPrimary;
            _name.BackColor = palette.Layer1;
            _state.BackColor = palette.Layer1;
            _toggle.ApplyTheme(palette);
            _guidance.ApplyTheme(palette);
            Invalidate();
        }
    }
}
