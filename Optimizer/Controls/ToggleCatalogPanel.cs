using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer
{
    // Live-state toggle catalog section appended to General / Windows
    // Features. State is always read from Windows (ToggleStateReader),
    // never from app cache. Cards show state + risk/admin/restart badges;
    // guidance-only items get a status button instead of a switch.
    internal sealed class ToggleCatalogSection : Panel
    {
        readonly string _tab;
        readonly List<CatalogCard> _cards = new List<CatalogCard>();
        readonly StackPanel _stack = new StackPanel();
        readonly Label _header;
        readonly FluentButton _refresh;
        bool _refreshing;

        static bool Vn { get { return OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN; } }
        static string L(string en, string vn) { return Vn ? vn : en; }

        public ToggleCatalogSection(string tab)
        {
            _tab = tab;
            Name = "toggleCatalog" + tab;
            Margin = new Padding(0, 0, 0, 16);
            Width = 475;
            _stack.Dock = DockStyle.Top;
            _stack.Width = 475;
            _stack.Resize += (s2, e2) => { if (Height != _stack.Height) Height = _stack.Height; };
            Controls.Add(_stack);

            _header = new Label
            {
                AutoSize = false, Height = 54, Dock = DockStyle.None,
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Font = Typography.Get(11f, Typography.Weight.Semibold),
                Margin = new Padding(4, 8, 4, 2)
            };
            _stack.Controls.Add(_header);

            _refresh = new FluentButton
            {
                Height = 34, Width = 220, Kind = ButtonKind.Subtle,
                Anchor = AnchorStyles.Left, Margin = new Padding(4, 2, 4, 8)
            };
            _refresh.Click += (s, e) => RefreshStates();
            _stack.Controls.Add(_refresh);

            string lastCategory = null;
            foreach (ToggleDefinition def in ToggleCatalog.ForTab(tab))
            {
                if (def.Category != lastCategory)
                {
                    lastCategory = def.Category;
                    _stack.Controls.Add(new Label
                    {
                        Text = CategoryName(lastCategory),
                        AutoSize = false, Height = 26,
                        Anchor = AnchorStyles.Left | AnchorStyles.Right,
                        Font = Typography.Get(10.5f, Typography.Weight.Semibold),
                        ForeColor = ThemeManager.Current.AccentText,
                        Margin = new Padding(4, 10, 4, 4),
                        Tag = "catalogCategory:" + lastCategory
                    });
                }
                CatalogCard card = new CatalogCard(def);
                _cards.Add(card);
                _stack.Controls.Add(card);
            }
            RefreshLanguage();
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
            _header.Text = L("Toggle Catalog — live Windows state",
                             "Danh mục Toggle — trạng thái Windows thực tế")
                + "\r\n" + L("ON = feature enabled. State is read from Windows, not saved settings.",
                             "BẬT = tính năng đang bật. Trạng thái đọc từ Windows, không phải cài đặt đã lưu.");
            _header.ForeColor = ThemeManager.Current.TextPrimary;
            _refresh.Text = L("Refresh live state", "Làm mới trạng thái");
            foreach (Control c in _stack.Controls)
            {
                Label label = c as Label;
                if (label != null && label.Tag is string && ((string)label.Tag).StartsWith("catalogCategory:"))
                    label.Text = CategoryName(((string)label.Tag).Substring("catalogCategory:".Length));
            }
            foreach (CatalogCard card in _cards) card.RefreshLanguage();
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
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) { RefreshLanguage(); RefreshStates(); }
        }
    }

    internal sealed class CatalogCard : Panel, IThemeable
    {
        public readonly ToggleDefinition Definition;
        readonly Label _name;
        readonly Label _badges;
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
            Height = 86;
            Anchor = AnchorStyles.Left | AnchorStyles.Right;
            Margin = new Padding(0, 0, 0, 8);
            DoubleBuffered = true;

            _name = new Label
            {
                AutoSize = false, Font = Typography.Get(10.5f, Typography.Weight.Semibold),
                Location = new Point(14, 8), Size = new Size(320, 24)
            };
            _badges = new Label
            {
                AutoSize = false, Font = Typography.Get(8.5f, Typography.Weight.Regular),
                Location = new Point(14, 34), Size = new Size(360, 20)
            };
            _state = new Label
            {
                AutoSize = false, Font = Typography.Get(9f, Typography.Weight.Regular),
                Location = new Point(14, 55), Size = new Size(360, 26)
            };
            _toggle = new MoonToggle { Size = new Size(52, 26), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _toggle.Location = new Point(Width - 66, 28);
            _toggle.CheckedChanged += Toggle_CheckedChanged;
            _guidance = new FluentButton
            {
                Size = new Size(104, 32), Kind = ButtonKind.Subtle,
                Anchor = AnchorStyles.Top | AnchorStyles.Right, Visible = def.GuidanceOnly
            };
            _guidance.Location = new Point(Width - 118, 26);
            _guidance.Click += Guidance_Click;
            _toggle.Visible = !def.GuidanceOnly;

            Controls.Add(_name);
            Controls.Add(_badges);
            Controls.Add(_state);
            Controls.Add(_toggle);
            Controls.Add(_guidance);

            foreach (Control c in new Control[] { this, _name, _badges, _state })
            {
                c.MouseEnter += (s, e) => { _hover = true; _tipTimer.Start(); Invalidate(); };
                c.MouseLeave += (s, e) => { _hover = false; _tipTimer.Stop(); TipBubble.HideHover(_name); Invalidate(); };
            }
            _tipTimer.Tick += (s, e) =>
            {
                _tipTimer.Stop();
                if (_hover) TipBubble.ShowHover(_name, Definition.Name(Vn), HoverText());
            };
            Resize += (s, e) =>
            {
                _toggle.Location = new Point(Width - 66, 28);
                _guidance.Location = new Point(Width - 118, 26);
                int textWidth = Math.Max(180, Width - 140);
                _name.Width = textWidth;
                _badges.Width = textWidth + 40;
                _state.Width = textWidth + 40;
            };
            RefreshLanguage();
            SetReading(new ToggleReading { State = ToggleLiveState.Unknown, DetailEn = "Reading…", DetailVn = "Đang đọc…" });
        }

        string HoverText()
        {
            string what = Vn ? Definition.WhatVn : Definition.WhatEn;
            string caution = Vn ? Definition.CautionVn : Definition.CautionEn;
            if (Vn)
                return "Là gì: " + what
                    + "\n\nKhi BẬT: Tính năng được bật trên Windows."
                    + "\n\nKhi TẮT: Tính năng bị tắt; trạng thái luôn đọc lại từ Windows thực tế."
                    + "\n\nLưu ý: " + caution
                    + "\n\nHỗ trợ: " + Definition.SupportedOs;
            return "What it does: " + what
                + "\n\nWhen ON: The feature is enabled in Windows."
                + "\n\nWhen OFF: The feature is disabled; state is always re-read from real Windows."
                + "\n\nCaution: " + caution
                + "\n\nSupported: " + Definition.SupportedOs;
        }

        public void RefreshLanguage()
        {
            _name.Text = Definition.Name(Vn);
            _guidance.Text = L("Guidance", "Hướng dẫn");
            List<string> badges = new List<string>();
            badges.Add(Definition.Risk == ToggleRiskLevel.High ? L("Risk: High", "Rủi ro: Cao")
                : Definition.Risk == ToggleRiskLevel.Medium ? L("Risk: Medium", "Rủi ro: Trung bình")
                : L("Risk: Low", "Rủi ro: Thấp"));
            if (Definition.RequiresAdmin) badges.Add("Admin");
            if (Definition.RequiresRestart) badges.Add(L("Restart", "Khởi động lại"));
            if (Definition.RequiresExplorerRestart) badges.Add("Explorer restart");
            if (Definition.GuidanceOnly) badges.Add(L("Status only", "Chỉ trạng thái"));
            _badges.Text = string.Join("  •  ", badges.ToArray());
            ApplyTheme(ThemeManager.Current);
            if (_reading != null) SetReading(_reading);
        }

        public void SetReading(ToggleReading reading)
        {
            _reading = reading;
            string stateText;
            Color color;
            Palette p = ThemeManager.Current;
            switch (reading.State)
            {
                case ToggleLiveState.On: stateText = L("● ON", "● BẬT"); color = p.Success; break;
                case ToggleLiveState.Off: stateText = L("○ OFF", "○ TẮT"); color = p.TextSecondary; break;
                case ToggleLiveState.Managed:
                    stateText = reading.ForcedOn.HasValue
                        ? (reading.ForcedOn.Value ? L("◆ Managed — forced ON", "◆ Managed — ép BẬT")
                                                  : L("◆ Managed — forced OFF", "◆ Managed — ép TẮT"))
                        : L("◆ Managed (policy)", "◆ Managed (policy)");
                    color = p.Warning; break;
                case ToggleLiveState.Unsupported: stateText = L("✕ Unsupported", "✕ Không hỗ trợ"); color = p.Danger; break;
                default: stateText = L("? Unknown", "? Không rõ"); color = p.Warning; break;
            }
            string detail = Vn ? reading.DetailVn : reading.DetailEn;
            _state.Text = string.IsNullOrEmpty(detail) ? stateText : stateText + " — " + detail;
            _state.ForeColor = color;

            _suppress = true;
            // Managed forced ON must show the switch ON (it previously
            // showed OFF, inviting a wrong-direction flip).
            try { _toggle.Checked = reading.State == ToggleLiveState.On
                || (reading.State == ToggleLiveState.Managed && reading.ForcedOn == true); }
            finally { _suppress = false; }
            _toggle.Enabled = !Definition.GuidanceOnly
                && reading.State != ToggleLiveState.Unsupported
                && reading.State != ToggleLiveState.Unknown;
            // Managed items that the app itself sets via policy stay
            // toggleable; reader marks them Managed for transparency.
        }

        void Guidance_Click(object sender, EventArgs e)
        {
            string detail = _reading == null ? "" : (Vn ? _reading.DetailVn : _reading.DetailEn);
            FluentMessageBox.Show(HoverText() + (string.IsNullOrEmpty(detail) ? "" : "\n\n" + detail),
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
            return Definition.Tab == "General" ? "General" : "Windows Features";
        }

        public void ApplyTheme(Palette palette)
        {
            BackColor = palette.Layer1;
            _name.ForeColor = palette.TextPrimary;
            _name.BackColor = palette.Layer1;
            _badges.ForeColor = palette.TextSecondary;
            _badges.BackColor = palette.Layer1;
            _state.BackColor = palette.Layer1;
            _toggle.ApplyTheme(palette);
            _guidance.ApplyTheme(palette);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = ThemeManager.Current;
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : p.WindowBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = Draw.RoundedRect(r, Draw.S(7)))
            using (SolidBrush b = new SolidBrush(_hover ? p.Layer1Hover : p.Layer1))
                g.FillPath(b, path);
        }
    }
}
