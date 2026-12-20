using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Detailed CIS checklist (v1.0.3 Batch 2): extends the existing
    /// 31-control probe/apply/restore engine in CisBenchmarkHelper (no
    /// duplicate engine). Adds per-item category/level/expected-vs-actual,
    /// PASS/FAIL/N/A badges, transparent equal-weight score with stated
    /// methodology, plain-language meaning + blind-tick risk in the app language only,
    /// status/level/category filters + search, per-item apply/restore
    /// with confirmation (risky items individually, never bulk), bulk
    /// apply limited to the safe Level 1 / Low-risk subset, restore-point
    /// prompt and audit entries via TweakUndoHelper (Batch 1).
    /// This is a 31-control subset, not the full CIS Benchmark for any
    /// Windows version. The scoring profile (Windows 11 by default,
    /// Windows 10 selectable and persisted) decides which subset
    /// controls are counted: Windows 11 counts all 31, Windows 10
    /// counts 30 and shows the Windows Copilot control as not counted
    /// (N/A, excluded from the score). Two controls (Guest account,
    /// Credential Guard) are read-only WMI status checks: scored like
    /// the rest, never applied or restored by this tab; their
    /// remediation guidance is shown instead of an apply confirmation.
    /// Scored/not-scored status is not
    /// recorded in the app data and is labelled as such instead of
    /// being invented. All descriptions, hovers, profile/risk/impact
    /// text and apply/undo dialogs follow the app language only
    /// (owner rule 2026-12-19: EN or VN, never both side by side).
    /// </summary>
    public sealed class CisBenchmarkPanel : UserControl, IThemeable {
        sealed class BufferedListView : ListView {
            public BufferedListView()
            {
                DoubleBuffered = true;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            }
        }

        Panel _headerCard;
        Label _scoreTitleLbl;
        Label _scoreValueLbl;
        Label _scoreDetailLbl;
        MoonProgress _scoreProgress;
        FluentButton _rescanBtn;
        FluentButton _selectSafeBtn;
        FluentButton _restorePointBtn;
        FluentButton _applySelectedBtn;
        FluentButton _applyItemBtn;
        FluentButton _restoreItemBtn;
        FluentButton _restoreDefaultsBtn;

        ComboBox _profileFilter;
        ToolTip _hoverTips;
        TextBox _searchBox;
        ComboBox _statusFilter;
        ComboBox _levelFilter;
        ComboBox _categoryFilter;
        Label _filterCountLbl;

        BufferedListView _table;

        Panel _impactCard;
        Label _impactHeaderLbl;
        RichTextBox _impactBox;

        readonly List<CisBenchmarkHelper.CisControl> _controls = CisBenchmarkHelper.GetCatalogControls();
        readonly HashSet<string> _checkedIds = new HashSet<string>();
        CisScoringProfile _profile = CisBenchmarkHelper.LoadSavedProfile();
        bool _rebuilding;
        bool _profileChanging;

        static bool IsVietnameseUi()
        {
            try
            {
                return OptionsHelper.CurrentOptions != null
                    && OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
            }
            catch { return false; }
        }

        // App-language only (owner rule 2026-12-19): EN or VN, never
        // both. Vn mirrors IsVietnameseUi for short call sites.
        static bool Vn { get { return IsVietnameseUi(); } }
        static string L(string en, string vn) { return I18n.Pick(en, vn); }

        string ProfileHoverText()
        {
            int catalog = _controls.Count;
            int win11 = CisBenchmarkHelper.CountForProfile(
                _controls, CisScoringProfile.Windows11);
            int win10 = CisBenchmarkHelper.CountForProfile(
                _controls, CisScoringProfile.Windows10);
            return L(
                "Scoring profile (saved for next launch). Windows 11 (default) counts " + win11 +
                " of " + catalog + " probed controls. Windows 10 counts " + win10 + " of " + catalog +
                ": the Windows Copilot control is shown as N/A and excluded from the score, never counted as PASS. " +
                "This is a probed subset, not the full CIS Benchmark for either Windows version. " +
                "CIS IDs are shown as recorded in the app data; Windows 10 Benchmark numbering may differ.",
                "Hồ sơ chấm điểm (được lưu cho lần mở sau). Windows 11 (mặc định) tính " + win11 +
                " trong " + catalog + " mục được kiểm tra. Windows 10 tính " + win10 + " trong " + catalog +
                ": mục Windows Copilot hiển thị N/A và bị loại khỏi điểm, không bao giờ tính là PASS. " +
                "Đây là tập con được kiểm tra, không phải toàn bộ CIS Benchmark của bất kỳ phiên bản Windows nào. " +
                "Mã CIS hiển thị như dữ liệu ứng dụng đã ghi; cách đánh số của Benchmark Windows 10 có thể khác.");
        }

        public CisBenchmarkPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;

            BuildUi();
            ApplyTheme(ThemeManager.Current);
            RescanLiveCompliance();
        }

        void BuildUi()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10))
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Score, filters & actions (auto-height, never clips buttons)
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));          // Detailed checklist table
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(196))); // Meaning & risk inspector
            Controls.Add(root);

            // ===== ROW 0: SCORE, FILTERS & ACTION BAR =====
            _headerCard = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(Draw.SI(12), Draw.SI(8), Draw.SI(12), Draw.SI(8)),
                BorderStyle = BorderStyle.FixedSingle
            };
            var hdrGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5
            };
            hdrGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            hdrGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            hdrGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(14))); // progress bar
            hdrGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            hdrGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            hdrGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _headerCard.Controls.Add(hdrGrid);

            var topLine = new Panel { Dock = DockStyle.Fill };
            _scoreTitleLbl = new Label
            {
                Text = L("CIS Benchmark — Detailed Checklist", "CIS Benchmark — Danh sách kiểm tra chi tiết"),
                Dock = DockStyle.Left,
                AutoSize = true,
                Font = Typography.Get(10f, Typography.Weight.Semibold)
            };
            _scoreValueLbl = new Label
            {
                Text = L("0 / 0 Passed (0%)", "0 / 0 Đạt (0%)"),
                Dock = DockStyle.Right,
                AutoSize = true,
                Font = Typography.Get(10f, Typography.Weight.Semibold)
            };
            topLine.Controls.Add(_scoreTitleLbl);
            topLine.Controls.Add(_scoreValueLbl);
            hdrGrid.Controls.Add(topLine, 0, 0);

            _scoreProgress = new MoonProgress
            {
                Dock = DockStyle.Fill,
                Minimum = 0,
                Maximum = 100,
                Value = 0
            };
            hdrGrid.Controls.Add(_scoreProgress, 0, 1);

            _scoreDetailLbl = new Label
            {
                Text = CisBenchmarkHelper.ScoreMethodologyFor(_controls, _profile, Vn),
                Dock = DockStyle.Fill,
                // AutoSize + width cap (set on resize below) so the
                // methodology text wraps and the row grows instead
                // of clipping inside a fixed 44px row.
                AutoSize = true,
                Font = Typography.Get(8.5f, Typography.Weight.Regular)
            };
            hdrGrid.Resize += (s, e) =>
            {
                int w = Math.Max(Draw.SI(200), hdrGrid.ClientSize.Width);
                if (_scoreDetailLbl.MaximumSize.Width != w)
                    _scoreDetailLbl.MaximumSize = new Size(w, 0);
            };
            hdrGrid.Controls.Add(_scoreDetailLbl, 0, 2);

            // Filters: search + status + level + category.
            var filterBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Padding = new Padding(0, Draw.SI(4), 0, 0)
            };
            _searchBox = new TextBox
            {
                Width = Draw.SI(210),
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4))
            };
            _profileFilter = PanelUi.Combo(
                new[] { L("Profile: Windows 11 (default)", "Hồ sơ: Windows 11 (mặc định)"),
                        L("Profile: Windows 10", "Hồ sơ: Windows 10") },
                _profile == CisScoringProfile.Windows10 ? 1 : 0, 205);
            _profileFilter.SelectedIndexChanged += (s, e) => ProfileSelectionChanged();
            _searchBox.TextChanged += (s, e) => RefreshTable();
            _statusFilter = PanelUi.Combo(new[] { L("Status: All", "Trạng thái: Tất cả"), I18n.T("Status: PASS"), I18n.T("Status: FAIL"), I18n.T("Status: N/A") }, 0, 130);
            _statusFilter.SelectedIndexChanged += (s, e) => RefreshTable();
            _levelFilter = PanelUi.Combo(new[] { L("Level: All", "Cấp: Tất cả"), L("Level 1 (L1)", "Cấp 1 (L1)"), L("Level 2 (L2)", "Cấp 2 (L2)"), L("Unclassified", "Chưa phân loại") }, 0, 140);
            _levelFilter.SelectedIndexChanged += (s, e) => RefreshTable();

            var categories = new List<string> { L("Category: All", "Danh mục: Tất cả") };
            foreach (var c in _controls)
            {
                string category = CisBenchmarkHelper.CategoryText(c, Vn);
                if (!string.IsNullOrEmpty(c.Category) && !categories.Contains(category))
                    categories.Add(category);
            }
            _categoryFilter = PanelUi.Combo(categories.ToArray(), 0, 190);
            _categoryFilter.SelectedIndexChanged += (s, e) => RefreshTable();

            _filterCountLbl = new Label
            {
                Text = string.Empty,
                AutoSize = true,
                Font = Typography.Get(9f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(7), 0, 0)
            };
            filterBar.Controls.AddRange(new Control[]
            {
                PanelUi.Label(L("Scoring profile:", "Hồ sơ chấm điểm:"), 9f, Typography.Weight.Semibold, true),
                _profileFilter,
                PanelUi.Label(L("Search:", "Tìm kiếm:"), 9f, Typography.Weight.Semibold, true),
                _searchBox, _statusFilter, _levelFilter, _categoryFilter, _filterCountLbl
            });

            // App-language hover for the header controls. Row hover uses the
            // ListView item ToolTipText set in RefreshTable.
            _hoverTips = new ToolTip { InitialDelay = 400, ReshowDelay = 100, AutoPopDelay = 20000 };
            _hoverTips.SetToolTip(_profileFilter, ProfileHoverText());
            _hoverTips.SetToolTip(_scoreTitleLbl, ProfileHoverText());
            _hoverTips.SetToolTip(_scoreDetailLbl, ProfileHoverText());
            hdrGrid.Controls.Add(filterBar, 0, 3);

            var btnBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Padding = new Padding(0, Draw.SI(6), 0, 0)
            };

            _rescanBtn = MakeButton(L("Re-Scan", "Quét lại"), 95, () => RescanLiveCompliance());
            _selectSafeBtn = MakeButton(L("Select Safe L1", "Chọn L1 an toàn"), 130, () => SelectSafeL1Only());
            _restorePointBtn = MakeButton(L("Restore Point", "Điểm khôi phục"), 130, () => CreateRestorePointClicked());
            _applySelectedBtn = MakeButton(L("Apply Checked Safe", "Áp dụng mục an toàn đã chọn"), 155, () => ApplyCheckedControls());
            _applyItemBtn = MakeButton(L("Apply Item", "Áp dụng mục"), 105, () => ApplySelectedItem());
            _restoreItemBtn = MakeButton(L("Restore Item", "Khôi phục mục"), 115, () => RestoreSelectedItem());
            _restoreDefaultsBtn = MakeButton(L("Restore All", "Khôi phục tất cả"), 115, () => RestoreAllDefaults());

            btnBar.Controls.AddRange(new Control[]
            {
                _rescanBtn, _selectSafeBtn, _restorePointBtn, _applySelectedBtn,
                _applyItemBtn, _restoreItemBtn, _restoreDefaultsBtn
            });
            hdrGrid.Controls.Add(btnBar, 0, 4);
            root.Controls.Add(_headerCard, 0, 0);

            // ===== ROW 1: DETAILED CHECKLIST TABLE =====
            _table = new BufferedListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                CheckBoxes = true,
                FullRowSelect = true,
                HideSelection = false,
                OwnerDraw = true,
                ShowItemToolTips = true,
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(0, Draw.SI(8), 0, Draw.SI(8)),
                Font = Typography.Get(10F, Typography.Weight.Regular)
            };
            _table.Columns.Add(L("[✓] CIS ID", "[✓] Mã CIS"), Draw.SI(100));
            _table.Columns.Add(L("Lvl", "Cấp"), Draw.SI(44));
            _table.Columns.Add(L("Status", "Trạng thái"), Draw.SI(66));
            _table.Columns.Add(L("Risk", "Rủi ro"), Draw.SI(64));
            _table.Columns.Add(L("Category", "Danh mục"), Draw.SI(130));
            _table.Columns.Add(L("CIS Control Setting", "Cài đặt kiểm soát CIS"), Draw.SI(270));
            _table.Columns.Add(L("Expected", "Kỳ vọng"), Draw.SI(110));
            _table.Columns.Add(L("Actual", "Thực tế"), Draw.SI(120));
            _table.Columns.Add(L("Weight", "Trọng số"), Draw.SI(70));
            _table.Columns.Add(L("What it means — select a row for detail + blind-tick risk",
                                 "Ý nghĩa — chọn một hàng để xem chi tiết + rủi ro tick mù"), Draw.SI(280));
            _table.Resize += (s, e) => StretchLastColumn(_table);
            _table.HandleCreated += (s, e) => StretchLastColumn(_table);

            _table.DrawColumnHeader += Table_DrawColumnHeader;
            _table.DrawItem += (s, e) => { };
            _table.DrawSubItem += Table_DrawSubItem;
            _table.SelectedIndexChanged += (s, e) => UpdateImpactInspector();
            _table.ItemChecked += Table_ItemChecked;

            root.Controls.Add(_table, 0, 1);

            // ===== ROW 2: MEANING & BLIND-TICK RISK INSPECTOR =====
            _impactCard = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(Draw.SI(10), Draw.SI(8), Draw.SI(10), Draw.SI(8)),
                BorderStyle = BorderStyle.FixedSingle
            };
            _impactHeaderLbl = new Label
            {
                Text = L("Selected item: meaning, blind-tick risk (what may break), expected vs actual (read before applying):",
                         "Mục đã chọn: ý nghĩa, rủi ro tick mù (có thể hỏng gì), kỳ vọng so với thực tế (đọc trước khi áp dụng):"),
                Dock = DockStyle.Top,
                AutoSize = true,
                Font = Typography.Get(9.5f, Typography.Weight.Semibold),
                Padding = new Padding(0, 0, 0, Draw.SI(4))
            };
            _impactBox = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                Font = Typography.GetMono(9.5f, FontStyle.Regular),
                DetectUrls = false
            };
            _impactCard.Controls.Add(_impactBox);
            _impactCard.Controls.Add(_impactHeaderLbl);
            root.Controls.Add(_impactCard, 0, 2);
        }

        FluentButton MakeButton(string text, int width, Action onClick)
        {
            Font font = Typography.Get(10f, Typography.Weight.Semibold);
            Size size = PanelUi.MeasuredButtonSize(text, font, width, 34);
            var btn = new FluentButton
            {
                Text = text,
                Width = size.Width,
                Height = size.Height,
                Font = font,
                Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(4))
            };
            btn.Click += (s, e) => onClick();
            return btn;
        }

        static void StretchLastColumn(ListView lv)
        {
            if (lv.Columns.Count == 0 || lv.ClientSize.Width <= 0) return;
            int used = 0;
            for (int i = 0; i < lv.Columns.Count - 1; i++) used += lv.Columns[i].Width;
            int last = lv.ClientSize.Width - used - SystemInformation.VerticalScrollBarWidth;
            if (last > Draw.SI(120)) lv.Columns[lv.Columns.Count - 1].Width = last;
        }

        void Table_ItemChecked(object sender, ItemCheckedEventArgs e)
        {
            if (_rebuilding) return;
            var c = e.Item.Tag as CisBenchmarkHelper.CisControl;
            if (c == null || c.CisId == null) return;
            if (e.Item.Checked && c.ExcludedByProfile)
            {
                // Not counted in this profile: never checked for bulk
                // apply. Uncheck silently; the row, weight column and
                // hover already say why.
                _rebuilding = true;
                try { e.Item.Checked = false; }
                finally { _rebuilding = false; }
                _checkedIds.Remove(c.CisId);
                return;
            }
            if (e.Item.Checked) _checkedIds.Add(c.CisId);
            else _checkedIds.Remove(c.CisId);
        }

        void Table_DrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            Palette p = ThemeManager.Current;
            using (SolidBrush bg = new SolidBrush(p.Layer2))
            using (Pen line = new Pen(p.Stroke))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
                e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            }
            Rectangle r = new Rectangle(e.Bounds.X + Draw.SI(6), e.Bounds.Y, Math.Max(0, e.Bounds.Width - Draw.SI(8)), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, Typography.Get(9.5f, Typography.Weight.Semibold), r, p.TextSecondary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        void Table_DrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            Palette p = ThemeManager.Current;
            var ctrl = e.Item.Tag as CisBenchmarkHelper.CisControl;
            Color bg = e.Item.Selected ? p.Selection : (e.ItemIndex % 2 == 0 ? p.Layer1 : p.WindowBg);
            using (SolidBrush b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, e.Bounds);

            const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

            if (e.ColumnIndex == 0)
            {
                int box = Draw.SI(14);
                Rectangle boxRect = new Rectangle(e.Bounds.X + Draw.SI(6), e.Bounds.Y + (e.Bounds.Height - box) / 2, box, box);
                using (SolidBrush fb = new SolidBrush(e.Item.Checked ? p.Accent : p.InputFill))
                using (Pen bp = new Pen(e.Item.Checked ? p.Accent : p.StrokeStrong))
                {
                    e.Graphics.FillRectangle(fb, boxRect);
                    e.Graphics.DrawRectangle(bp, boxRect);
                }
                if (e.Item.Checked)
                {
                    TextRenderer.DrawText(e.Graphics, "✓", Typography.Get(8f, Typography.Weight.Semibold), boxRect, p.OnAccent,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                Rectangle tr = new Rectangle(boxRect.Right + Draw.SI(6), e.Bounds.Y, Math.Max(0, e.Bounds.Right - boxRect.Right - Draw.SI(8)), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Typography.Get(9F, Typography.Weight.Semibold), tr, p.AccentText, flags);
                return;
            }

            Color fg = p.TextPrimary;
            Font font = Typography.Get(9F, Typography.Weight.Regular);

            if (e.ColumnIndex == 2 && ctrl != null)
            {
                // PASS / FAIL / N/A badge colours.
                fg = ctrl.IsNotApplicable
                    ? Color.FromArgb(245, 158, 11)
                    : (ctrl.IsCompliant ? Color.FromArgb(34, 197, 94) : Color.FromArgb(248, 113, 113));
                font = Typography.Get(9F, Typography.Weight.Semibold);
            }
            else if (e.ColumnIndex == 3 && ctrl != null)
            {
                fg = ctrl.RiskLevel == "High"
                    ? Color.FromArgb(248, 113, 113)
                    : (ctrl.RiskLevel == "Medium" ? Color.FromArgb(245, 158, 11) : Color.FromArgb(34, 197, 94));
                font = Typography.Get(8.5f, Typography.Weight.Semibold);
            }
            else if (e.ColumnIndex == 4 || e.ColumnIndex == 9)
            {
                fg = p.TextSecondary;
            }

            Rectangle rect = new Rectangle(e.Bounds.X + Draw.SI(6), e.Bounds.Y, Math.Max(0, e.Bounds.Width - Draw.SI(8)), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, font, rect, fg, flags);
        }

        bool MatchesFilters(CisBenchmarkHelper.CisControl c)
        {
            if (_statusFilter != null && _statusFilter.SelectedIndex > 0)
            {
                string wanted = _statusFilter.SelectedIndex == 1 ? "PASS"
                    : (_statusFilter.SelectedIndex == 2 ? "FAIL" : "N/A");
                if (c.StatusText != wanted) return false;
            }
            if (_levelFilter != null && _levelFilter.SelectedIndex > 0)
            {
                if (_levelFilter.SelectedIndex == 1 && c.Level != "L1") return false;
                if (_levelFilter.SelectedIndex == 2 && c.Level != "L2") return false;
                if (_levelFilter.SelectedIndex == 3 && (c.Level == "L1" || c.Level == "L2")) return false;
            }
            if (_categoryFilter != null && _categoryFilter.SelectedIndex > 0)
            {
                string wanted = _categoryFilter.SelectedItem as string;
                if (!string.Equals(CisBenchmarkHelper.CategoryText(c, Vn), wanted, StringComparison.Ordinal)) return false;
            }
            string query = _searchBox == null ? string.Empty : (_searchBox.Text ?? string.Empty).Trim();
            if (query.Length > 0)
            {
                var detail = CisBenchmarkHelper.GetDetail(c);
                string haystack = (c.CisId ?? string.Empty) + " " +
                    CisBenchmarkHelper.TitleText(c, Vn) + " " + (c.Title ?? string.Empty) + " " +
                    CisBenchmarkHelper.CategoryText(c, Vn) + " " +
                    CisBenchmarkHelper.ImpactText(c, Vn) + " " + detail.Meaning(Vn);
                if (haystack.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) return false;
            }
            return true;
        }

        void ProfileSelectionChanged()
        {
            if (_rebuilding || _profileChanging || _profileFilter == null) return;
            var selected = _profileFilter.SelectedIndex == 1
                ? CisScoringProfile.Windows10
                : CisScoringProfile.Windows11;
            if (selected == _profile) return;
            _profileChanging = true;
            try
            {
                _profile = selected;
                CisBenchmarkHelper.SaveProfile(_profile);
                // Checked state was chosen under the old profile's
                // counted set; never carry it into a different score.
                _checkedIds.Clear();
                if (_hoverTips != null)
                {
                    _hoverTips.SetToolTip(_profileFilter, ProfileHoverText());
                    _hoverTips.SetToolTip(_scoreTitleLbl, ProfileHoverText());
                    _hoverTips.SetToolTip(_scoreDetailLbl, ProfileHoverText());
                }
                RescanLiveCompliance();
            }
            finally
            {
                _profileChanging = false;
            }
        }

        void RescanLiveCompliance()
        {
            CisBenchmarkHelper.ProbeAll(_controls, _profile);
            RefreshScore();
            RefreshTable();
        }

        void RefreshScore()
        {
            var score = CisBenchmarkHelper.ComputeScore(_controls);
            int counted = CisBenchmarkHelper.CountForProfile(_controls, _profile);
            _scoreTitleLbl.Text = string.Format(CultureInfo.InvariantCulture,
                L("CIS Benchmark — Detailed Checklist ({0} profile: {1} of {2} probed controls counted, not the full Benchmark)",
                  "CIS Benchmark — Danh sách kiểm tra chi tiết (hồ sơ {0}: tính {1} trong {2} mục được kiểm tra, không phải toàn bộ Benchmark)"),
                CisBenchmarkHelper.ProfileName(_profile), counted, _controls.Count);
            string naText = score.ExcludedByProfile > 0
                ? string.Format(CultureInfo.InvariantCulture,
                    L("N/A {0} excluded (incl. {1} not counted in {2} profile)",
                      "N/A {0} bị loại (gồm {1} mục không tính trong hồ sơ {2})"),
                    score.NotApplicable, score.ExcludedByProfile,
                    CisBenchmarkHelper.ProfileName(_profile))
                : string.Format(CultureInfo.InvariantCulture,
                    L("N/A {0} excluded", "N/A {0} bị loại"), score.NotApplicable);
            _scoreValueLbl.Text = string.Format(CultureInfo.InvariantCulture,
                L("{0} / {1} applicable passed ({2}%)  |  FAIL {3}  |  {4}",
                  "{0} / {1} mục áp dụng được đã đạt ({2}%)  |  KHÔNG ĐẠT {3}  |  {4}"),
                score.Pass, score.Applicable, score.Percent, score.Fail, naText);
            _scoreProgress.Value = score.Percent;
            _scoreDetailLbl.Text = string.Format(CultureInfo.InvariantCulture,
                L("Level 1: {0}/{1} passed.  Level 2: {2}/{3} passed.  Each applicable item = {4:0.0}% of the score.  {5}",
                  "Cấp 1: {0}/{1} đạt.  Cấp 2: {2}/{3} đạt.  Mỗi mục áp dụng được = {4:0.0}% điểm.  {5}"),
                score.Level1Pass, score.Level1Applicable, score.Level2Pass, score.Level2Applicable,
                score.PerItemWeightPercent,
                CisBenchmarkHelper.ScoreMethodologyFor(_controls, _profile, Vn));
        }

        void RefreshTable()
        {
            if (_table == null) return;
            var score = CisBenchmarkHelper.ComputeScore(_controls);
            string weightText = score.Applicable > 0
                ? string.Format(CultureInfo.InvariantCulture, "{0:0.0}%", score.PerItemWeightPercent)
                : "-";

            string selectedId = null;
            if (_table.SelectedItems.Count > 0)
            {
                var sel = _table.SelectedItems[0].Tag as CisBenchmarkHelper.CisControl;
                if (sel != null) selectedId = sel.CisId;
            }

            _rebuilding = true;
            try
            {
                _table.BeginUpdate();
                _table.Items.Clear();
                int shown = 0;
                foreach (var c in _controls)
                {
                    if (!MatchesFilters(c)) continue;
                    shown++;
                    var detail = CisBenchmarkHelper.GetDetail(c);
                    var item = new ListViewItem(c.CisId)
                    {
                        Checked = c.CisId != null && _checkedIds.Contains(c.CisId),
                        Tag = c
                    };
                    item.SubItems.Add(string.IsNullOrEmpty(c.Level) ? "—" : c.Level);
                    item.SubItems.Add(c.StatusText);
                    item.SubItems.Add(CisBenchmarkHelper.RiskText(c, Vn));
                    item.SubItems.Add(CisBenchmarkHelper.CategoryText(c, Vn));
                    item.SubItems.Add(CisBenchmarkHelper.TitleText(c, Vn));
                    item.SubItems.Add(CisBenchmarkHelper.ExpectedValueText(c, Vn));
                    item.SubItems.Add(c.CurrentValueText ?? "-");
                    item.SubItems.Add(c.ExcludedByProfile ? L("not counted", "không tính")
                        : (c.IsNotApplicable ? L("excluded", "bị loại") : weightText));
                    item.SubItems.Add(detail.Meaning(Vn));
                    item.ToolTipText =
                        "CIS " + c.CisId + " — " + CisBenchmarkHelper.TitleText(c, Vn) +
                        "\n" + detail.Meaning(Vn) +
                        "\n" + L("What may break: ", "Có thể hỏng gì: ") + detail.BreakRisk(Vn) +
                        "\n" + CisBenchmarkHelper.ProfileApplicabilityText(c, _profile, Vn);
                    _table.Items.Add(item);
                    if (selectedId != null && c.CisId == selectedId) item.Selected = true;
                }
                if (_table.Items.Count > 0 && _table.SelectedItems.Count == 0)
                    _table.Items[0].Selected = true;
                _table.EndUpdate();
                if (_filterCountLbl != null)
                {
                    _filterCountLbl.Text = string.Format(CultureInfo.InvariantCulture,
                        L("Showing {0} of {1}  |  Checked: {2}", "Hiển thị {0} trong {1}  |  Đã chọn: {2}"), shown, _controls.Count, _checkedIds.Count);
                }
            }
            finally
            {
                _rebuilding = false;
            }
            UpdateImpactInspector();
        }

        void SelectSafeL1Only()
        {
            _checkedIds.Clear();
            foreach (var c in _controls)
            {
                if (!c.IsCompliant && !c.IsNotApplicable && CisBenchmarkHelper.IsSafeForBulk(c))
                    _checkedIds.Add(c.CisId);
            }
            RefreshTable();
        }

        void CreateRestorePointClicked()
        {
            string msg;
            bool ok = TweakUndoHelper.CreateRestorePointVerified(
                "AIO Tools IT Helpdesk - Pre-CIS Benchmark", out msg);
            FluentMessageBox.Show(this, msg, L("System Restore Point", "Điểm khôi phục hệ thống"), MessageBoxButtons.OK,
                ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        // Returns false when the user cancels. Yes = create restore point
        // first (verified, Batch 1 helper), No = continue without one.
        bool ConfirmRestorePointFirst(string actionDescription)
        {
            DialogResult choice = FluentMessageBox.Show(this,
                actionDescription + L(
                    "\n\nCreate a Windows System Restore Point first? " +
                    "Recommended before hardening changes. Note: Windows may skip creating a new point " +
                    "if one was created in the past 24 hours; that is reported honestly.\n\n" +
                    "Yes = create restore point, then continue\nNo = continue without one\nCancel = do nothing",
                    "\n\nTạo Điểm khôi phục hệ thống Windows trước? " +
                    "Khuyên dùng trước thay đổi tăng cường bảo mật. Lưu ý: Windows có thể bỏ qua việc tạo điểm mới " +
                    "nếu đã tạo một điểm trong 24 giờ qua; trường hợp đó được báo trung thực.\n\n" +
                    "Yes = tạo điểm khôi phục rồi tiếp tục\nNo = tiếp tục không cần điểm\nCancel = không làm gì"),
                L("Restore Point First?", "Tạo điểm khôi phục trước?"), MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (choice == DialogResult.Cancel) return false;
            if (choice == DialogResult.Yes)
            {
                string msg;
                bool ok = TweakUndoHelper.CreateRestorePointVerified(
                    "AIO Tools IT Helpdesk - Before CIS change", out msg);
                FluentMessageBox.Show(this, msg, L("System Restore Point", "Điểm khôi phục hệ thống"), MessageBoxButtons.OK,
                    ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                if (!ok)
                {
                    return FluentMessageBox.Show(this,
                        L("The restore point was not verified as created. Continue anyway?",
                          "Điểm khôi phục chưa được xác minh là đã tạo. Vẫn tiếp tục?"),
                        L("Continue Without Verified Restore Point?",
                          "Tiếp tục không có điểm khôi phục đã xác minh?"),
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
                }
            }
            return true;
        }

        CisBenchmarkHelper.CisControl SelectedControl()
        {
            if (_table.SelectedItems.Count == 0) return null;
            return _table.SelectedItems[0].Tag as CisBenchmarkHelper.CisControl;
        }

        void ApplySelectedItem()
        {
            var c = SelectedControl();
            if (c == null)
            {
                FluentMessageBox.Show(this, L("Select one CIS item in the list first.",
                        "Hãy chọn một mục CIS trong danh sách trước."),
                    "CIS Benchmark", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (c.ExcludedByProfile)
            {
                FluentMessageBox.Show(this,
                    L("CIS " + c.CisId + " is not counted in the " +
                      CisBenchmarkHelper.ProfileName(_profile) + " scoring profile, so it cannot be applied from this profile.\n\n",
                      "CIS " + c.CisId + " không được tính trong hồ sơ chấm điểm " +
                      CisBenchmarkHelper.ProfileName(_profile) + ", nên không thể áp dụng từ hồ sơ này.\n\n") +
                    CisBenchmarkHelper.ProfileApplicabilityText(c, _profile, Vn) +
                    L("\n\nSwitch the scoring profile above if you really want to apply it.",
                      "\n\nHãy đổi hồ sơ chấm điểm ở trên nếu bạn thật sự muốn áp dụng mục này."),
                    "CIS Benchmark", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (c.IsReadOnly)
            {
                ShowReadOnlyGuidance(c);
                return;
            }
            var detail = CisBenchmarkHelper.GetDetail(c);
            bool risky = CisBenchmarkHelper.IsRisky(c);
            string warn = (risky
                    ? L("RISKY ITEM - read before applying (blind-tick warning):\n\n",
                        "MỤC RỦI RO - đọc trước khi áp dụng (cảnh báo tick mù):\n\n")
                    : L("Apply this item?\n\n", "Áp dụng mục này?\n\n")) +
                "CIS " + c.CisId + " [" + CisBenchmarkHelper.ProfileText(c, Vn) +
                L(" / Risk: ", " / Rủi ro: ") + CisBenchmarkHelper.RiskText(c, Vn) + "] " +
                CisBenchmarkHelper.TitleText(c, Vn) + "\n\n" +
                L("What it means: ", "Ý nghĩa: ") + detail.Meaning(Vn) + "\n\n" +
                L("What may break: ", "Có thể hỏng gì: ") + detail.BreakRisk(Vn) + "\n\n" +
                L("Impact: ", "Tác động: ") + CisBenchmarkHelper.ImpactText(c, Vn) + "\n\n" +
                L("Expected: ", "Kỳ vọng: ") + CisBenchmarkHelper.ExpectedValueText(c, Vn) +
                L("   Actual now: ", "   Thực tế hiện tại: ") + (c.CurrentValueText ?? "-") + "\n" +
                L("You can undo this one item later with 'Restore Item' (Windows default).",
                  "Bạn có thể hoàn tác riêng mục này sau bằng 'Khôi phục mục' (mặc định Windows).");
            if (FluentMessageBox.Show(this, warn,
                    risky ? L("Risky CIS Item Confirmation", "Xác nhận mục CIS rủi ro")
                          : L("Apply CIS Item", "Áp dụng mục CIS"),
                    MessageBoxButtons.YesNo, risky ? MessageBoxIcon.Warning : MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            if (!ConfirmRestorePointFirst(L("Applying CIS ", "Đang áp dụng CIS ") + c.CisId +
                    " - " + CisBenchmarkHelper.TitleText(c, Vn))) return;

            string err;
            bool ok = CisBenchmarkHelper.ApplyControl(c, out err);
            CisBenchmarkHelper.ProbeControl(c);
            TweakUndoHelper.RecordAudit("CisApply", ok ? "Info" : "Failed",
                "CIS " + c.CisId + " " + c.Title + " apply [" +
                CisBenchmarkHelper.ProfileName(_profile) + " profile] " +
                (ok ? "succeeded" : "failed: " + err) +
                "; re-probe: " + c.StatusText + " (actual " + (c.CurrentValueText ?? "-") + ").");
            RefreshScore();
            RefreshTable();
            FluentMessageBox.Show(this,
                ok
                    ? L("Applied CIS " + c.CisId + ". Re-probe: " + c.StatusText + " (actual " + (c.CurrentValueText ?? "-") + ").",
                        "Đã áp dụng CIS " + c.CisId + ". Kiểm tra lại: " + c.StatusText + " (thực tế " + (c.CurrentValueText ?? "-") + ").") +
                      (c.IsCompliant || c.IsNotApplicable ? string.Empty
                        : L(" It still shows FAIL - a reboot or Group Policy may be overriding it.",
                            " Vẫn hiển thị KHÔNG ĐẠT - khởi động lại hoặc Group Policy có thể đang ghi đè."))
                    : L("Could not apply CIS ", "Không thể áp dụng CIS ") + c.CisId + ": " + err,
                L("CIS Item Apply", "Áp dụng mục CIS"), MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        void RestoreSelectedItem()
        {
            var c = SelectedControl();
            if (c == null)
            {
                FluentMessageBox.Show(this, L("Select one CIS item in the list first.",
                        "Hãy chọn một mục CIS trong danh sách trước."),
                    "CIS Benchmark", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (c.ExcludedByProfile)
            {
                FluentMessageBox.Show(this,
                    L("CIS " + c.CisId + " is not counted in the " +
                      CisBenchmarkHelper.ProfileName(_profile) + " scoring profile, so it cannot be restored from this profile.\n\n",
                      "CIS " + c.CisId + " không được tính trong hồ sơ chấm điểm " +
                      CisBenchmarkHelper.ProfileName(_profile) + ", nên không thể khôi phục từ hồ sơ này.\n\n") +
                    CisBenchmarkHelper.ProfileApplicabilityText(c, _profile, Vn) +
                    L("\n\nSwitch the scoring profile above if you really want to restore it.",
                      "\n\nHãy đổi hồ sơ chấm điểm ở trên nếu bạn thật sự muốn khôi phục mục này."),
                    "CIS Benchmark", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (c.IsReadOnly)
            {
                ShowReadOnlyGuidance(c);
                return;
            }
            var detail = CisBenchmarkHelper.GetDetail(c);
            string warn = L("Restore only this item to its Windows default?\n\n",
                            "Chỉ khôi phục mục này về mặc định Windows?\n\n") +
                "CIS " + c.CisId + " [" + CisBenchmarkHelper.ProfileText(c, Vn) +
                L(" / Risk: ", " / Rủi ro: ") + CisBenchmarkHelper.RiskText(c, Vn) + "] " +
                CisBenchmarkHelper.TitleText(c, Vn) + "\n\n" +
                L("What it means: ", "Ý nghĩa: ") + detail.Meaning(Vn) + "\n\n" +
                L("What may break: ", "Có thể hỏng gì: ") + detail.BreakRisk(Vn) + "\n\n" +
                L("Impact: ", "Tác động: ") + CisBenchmarkHelper.ImpactText(c, Vn) + "\n\n" +
                L("Actual now: ", "Thực tế hiện tại: ") + (c.CurrentValueText ?? "-") + "\n\n" +
                L("Honest limit: this restores the Windows default recorded in the app, not a snapshot of " +
                  "your exact before-value (no per-item before-state was captured for changes made earlier). " +
                  "Other CIS items are not touched.",
                  "Giới hạn trung thực: thao tác này khôi phục mặc định Windows đã ghi trong ứng dụng, không phải bản chụp " +
                  "giá trị trước chính xác của bạn (trạng thái trước của từng mục không được ghi cho thay đổi trước đây). " +
                  "Các mục CIS khác không bị đụng tới.");
            if (FluentMessageBox.Show(this, warn, L("Restore CIS Item", "Khôi phục mục CIS"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            string err;
            bool ok = CisBenchmarkHelper.RestoreControlDefault(c, out err);
            CisBenchmarkHelper.ProbeControl(c);
            TweakUndoHelper.RecordAudit("CisRestore", ok ? "Info" : "Failed",
                "CIS " + c.CisId + " " + c.Title + " restore-to-Windows-default [" +
                CisBenchmarkHelper.ProfileName(_profile) + " profile] " +
                (ok ? "succeeded" : "failed: " + err) + "; re-probe: " + c.StatusText + ".");
            RefreshScore();
            RefreshTable();
            FluentMessageBox.Show(this,
                ok
                    ? L("Restored CIS " + c.CisId + " to its Windows default. Re-probe: " + c.StatusText +
                        " (actual " + (c.CurrentValueText ?? "-") + "). A reboot may be needed for some settings.",
                        "Đã khôi phục CIS " + c.CisId + " về mặc định Windows. Kiểm tra lại: " + c.StatusText +
                        " (thực tế " + (c.CurrentValueText ?? "-") + "). Một số cài đặt có thể cần khởi động lại.")
                    : L("Could not restore CIS ", "Không thể khôi phục CIS ") + c.CisId + ": " + err,
                L("CIS Item Restore", "Khôi phục mục CIS"), MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        // Read-only status checks (Guest account, Credential Guard):
        // Apply/Restore show the manual remediation path and change
        // nothing, instead of a confirmation that cannot be honored.
        void ShowReadOnlyGuidance(CisBenchmarkHelper.CisControl c)
        {
            var detail = CisBenchmarkHelper.GetDetail(c);
            string remediation = detail.Remediation(Vn);
            FluentMessageBox.Show(this,
                L("CIS " + c.CisId + " is a read-only status check, so this app does not apply or restore it and nothing was changed.\n\n",
                  "CIS " + c.CisId + " là kiểm tra trạng thái chỉ đọc, nên ứng dụng không áp dụng/khôi phục mục này và không có gì bị thay đổi.\n\n") +
                CisBenchmarkHelper.TitleText(c, Vn) + "\n" +
                L("Status: ", "Trạng thái: ") + c.StatusText +
                L("   Expected: ", "   Kỳ vọng: ") + CisBenchmarkHelper.ExpectedValueText(c, Vn) +
                L("   Actual: ", "   Thực tế: ") + (c.CurrentValueText ?? "-") + "\n\n" +
                L("What it means: ", "Ý nghĩa: ") + detail.Meaning(Vn) + "\n\n" +
                L("What may break: ", "Có thể hỏng gì: ") + detail.BreakRisk(Vn) +
                (string.IsNullOrEmpty(remediation) ? string.Empty
                    : "\n\n" + L("Remediation: ", "Cách khắc phục: ") + remediation),
                L("Read-Only Status Check", "Kiểm tra trạng thái chỉ đọc"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void ApplyCheckedControls()
        {
            var selected = _controls.Where(c => c.CisId != null && _checkedIds.Contains(c.CisId)).ToList();
            if (selected.Count == 0)
            {
                FluentMessageBox.Show(this,
                    L("Check one or more CIS controls first (or click 'Select Safe L1').\n\n" +
                      "Beginner-safe rule: bulk apply only applies the safe subset (Level 1 + Low risk). " +
                      "Medium/High-risk or Level 2 items are never bulk-applied - select them one by one and use 'Apply Item' after reading what may break.",
                      "Hãy chọn một hoặc nhiều mục CIS trước (hoặc bấm 'Chọn L1 an toàn').\n\n" +
                      "Quy tắc an toàn cho người mới: áp dụng hàng loạt chỉ áp dụng tập con an toàn (Cấp 1 + rủi ro Thấp). " +
                      "Mục rủi ro Trung bình/Cao hoặc Cấp 2 không bao giờ áp dụng hàng loạt - hãy chọn từng mục và dùng 'Áp dụng mục' sau khi đọc phần có thể hỏng gì."),
                    "CIS Benchmark", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var safe = selected.Where(c => CisBenchmarkHelper.IsSafeForBulk(c)).ToList();
            var risky = selected.Where(c => !CisBenchmarkHelper.IsSafeForBulk(c)).ToList();

            if (safe.Count == 0)
            {
                FluentMessageBox.Show(this,
                    L("None of the checked items are in the safe bulk subset (Level 1 + Low risk), so nothing was applied.\n\n" +
                      "Blind-tick warning - these checked items need individual review:\n- ",
                      "Không mục đã chọn nào thuộc tập con an toàn để áp dụng hàng loạt (Cấp 1 + rủi ro Thấp), nên không có gì được áp dụng.\n\n" +
                      "Cảnh báo tick mù - các mục đã chọn này cần xem xét riêng:\n- ") +
                    string.Join("\n- ", risky.Select(h => h.CisId + " [" + h.Level + "/" +
                        CisBenchmarkHelper.RiskText(h, Vn) + "] " + CisBenchmarkHelper.TitleText(h, Vn) +
                        (h.IsReadOnly ? L(" [read-only status]", " [trạng thái chỉ đọc]") : string.Empty))) +
                    L("\n\nSelect one, read its meaning + what may break below, then use 'Apply Item' (read-only items show remediation guidance instead).",
                      "\n\nHãy chọn một mục, đọc ý nghĩa + phần có thể hỏng gì ở dưới, rồi dùng 'Áp dụng mục' (mục chỉ đọc sẽ hiển thị hướng dẫn khắc phục)."),
                    L("Bulk Apply Blocked For Risky Items", "Chặn áp dụng hàng loạt mục rủi ro"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string confirm = string.Format(CultureInfo.InvariantCulture,
                L("Apply {0} safe Level 1 / Low-risk item(s)?\n- {1}",
                  "Áp dụng {0} mục an toàn Cấp 1 / rủi ro Thấp?\n- {1}"), safe.Count,
                string.Join("\n- ", safe.Select(h => h.CisId + " " + CisBenchmarkHelper.TitleText(h, Vn))));
            if (risky.Count > 0)
            {
                confirm += string.Format(CultureInfo.InvariantCulture,
                    L("\n\n{0} checked risky item(s) will be SKIPPED by bulk apply (never blind-ticked):\n- {1}" +
                      "\nApply those one by one with 'Apply Item' after reading what may break.",
                      "\n\n{0} mục rủi ro đã chọn sẽ bị BỎ QUA khi áp dụng hàng loạt (không bao giờ tick mù):\n- {1}" +
                      "\nHãy áp dụng từng mục bằng 'Áp dụng mục' sau khi đọc phần có thể hỏng gì."),
                    risky.Count, string.Join("\n- ", risky.Select(h => h.CisId + " [" + h.Level + "/" +
                        CisBenchmarkHelper.RiskText(h, Vn) + "] " + CisBenchmarkHelper.TitleText(h, Vn) +
                        (h.IsReadOnly ? L(" [read-only status]", " [trạng thái chỉ đọc]") : string.Empty)))));
            }
            if (FluentMessageBox.Show(this, confirm,
                    L("Apply Checked Safe CIS Items", "Áp dụng mục CIS an toàn đã chọn"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            if (!ConfirmRestorePointFirst(L("Bulk-applying " + safe.Count + " safe CIS item(s).",
                    "Áp dụng hàng loạt " + safe.Count + " mục CIS an toàn."))) return;

            int okCount = 0;
            int failCount = 0;
            foreach (var c in safe)
            {
                string err;
                if (CisBenchmarkHelper.ApplyControl(c, out err)) okCount++;
                else failCount++;
            }
            TweakUndoHelper.RecordAudit("CisApply", failCount == 0 ? "Info" : "Failed",
                string.Format(CultureInfo.InvariantCulture,
                    "CIS bulk apply (safe L1/Low only, {3} profile): {0} applied, {1} failed, {2} risky checked item(s) skipped.",
                    okCount, failCount, risky.Count,
                    CisBenchmarkHelper.ProfileName(_profile)));

            RescanLiveCompliance();
            FluentMessageBox.Show(this,
                string.Format(CultureInfo.InvariantCulture,
                    L("Applied {0} safe CIS control(s). Failed: {1}. Risky checked items skipped: {2} (apply individually).",
                      "Đã áp dụng {0} mục CIS an toàn. Thất bại: {1}. Mục rủi ro đã chọn bị bỏ qua: {2} (áp dụng riêng từng mục)."),
                    okCount, failCount, risky.Count),
                L("CIS Benchmark Applied", "Đã áp dụng CIS Benchmark"), MessageBoxButtons.OK, failCount == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        void RestoreAllDefaults()
        {
            int countedInProfile = CisBenchmarkHelper.CountForProfile(_controls, _profile);
            // Read-only status checks are counted in the score but are
            // never restored (restoring them would mean re-enabling
            // Guest / turning off Credential Guard), so the restore
            // denominator excludes them and says so.
            int readOnly = _controls.Count(c => c.AppliesTo(_profile) && c.IsReadOnly);
            int counted = countedInProfile - readOnly;
            int notCounted = _controls.Count - countedInProfile;
            string scope = string.Empty;
            if (notCounted > 0)
                scope += string.Format(CultureInfo.InvariantCulture,
                    L("{0} catalog setting(s) not counted in this profile are left untouched; switch profile to restore them. ",
                      "{0} cài đặt trong danh mục không tính trong hồ sơ này được giữ nguyên; hãy đổi hồ sơ để khôi phục chúng. "),
                    notCounted);
            if (readOnly > 0)
                scope += string.Format(CultureInfo.InvariantCulture,
                    L("{0} read-only status check(s) counted in this profile are left untouched (nothing to restore). ",
                      "{0} kiểm tra trạng thái chỉ đọc được tính trong hồ sơ này được giữ nguyên (không có gì để khôi phục). "),
                    readOnly);
            if (scope.Length > 0) scope += "\n\n";
            if (FluentMessageBox.Show(this,
                L("Restore all restorable CIS Benchmark settings counted in the " +
                  CisBenchmarkHelper.ProfileName(_profile) +
                  " profile back to Windows default values?\n\n",
                  "Khôi phục mọi cài đặt CIS Benchmark có thể khôi phục được tính trong hồ sơ " +
                  CisBenchmarkHelper.ProfileName(_profile) +
                  " về giá trị mặc định Windows?\n\n") + scope +
                L("Use this if a hardening setting caused an app, printer, or legacy share issue. " +
                  "To undo only one setting, select it and use 'Restore Item' instead.",
                  "Dùng thao tác này nếu một cài đặt tăng cường bảo mật gây lỗi ứng dụng, máy in hoặc chia sẻ cũ. " +
                  "Để hoàn tác chỉ một cài đặt, hãy chọn nó và dùng 'Khôi phục mục'."),
                L("Restore Windows Defaults", "Khôi phục mặc định Windows"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }

            int restored = 0;
            foreach (var c in _controls)
            {
                if (c.ExcludedByProfile || c.IsReadOnly) continue;
                string err;
                if (CisBenchmarkHelper.RestoreControlDefault(c, out err)) restored++;
            }

            TweakUndoHelper.RecordAudit("GlobalRestore", restored == counted ? "Info" : "Failed",
                string.Format(CultureInfo.InvariantCulture,
                    "CIS tab Restore Defaults ({2} profile): {0} of {1} counted setting(s) restored to Windows defaults.",
                    restored, counted, CisBenchmarkHelper.ProfileName(_profile)));
            RescanLiveCompliance();
            FluentMessageBox.Show(this,
                string.Format(CultureInfo.InvariantCulture,
                    L("Restored {0} of {1} restorable counted setting(s) to Windows defaults. A reboot is recommended.",
                      "Đã khôi phục {0} trong {1} cài đặt được tính có thể khôi phục về mặc định Windows. Khuyên khởi động lại."),
                    restored, counted),
                L("Restore Defaults Complete", "Khôi phục mặc định hoàn tất"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void UpdateImpactInspector()
        {
            if (_impactBox == null) return;
            Palette p = ThemeManager.Current;
            _impactBox.Clear();
            var c = SelectedControl();
            if (c == null)
            {
                AppendLine(L("No item matches the current filters. Clear the search or choose 'All' in the filters.",
                             "Không mục nào khớp bộ lọc hiện tại. Hãy xóa tìm kiếm hoặc chọn 'Tất cả' trong bộ lọc."),
                    p.TextSecondary, false);
                return;
            }

            var detail = CisBenchmarkHelper.GetDetail(c);
            var score = CisBenchmarkHelper.ComputeScore(_controls);
            string weight = c.ExcludedByProfile
                ? L("not counted in " + CisBenchmarkHelper.ProfileName(_profile) +
                    " profile (excluded from score, never PASS)",
                    "không tính trong hồ sơ " + CisBenchmarkHelper.ProfileName(_profile) +
                    " (loại khỏi điểm, không bao giờ tính là PASS)")
                : (c.IsNotApplicable
                    ? L("excluded from score (N/A)", "bị loại khỏi điểm (N/A)")
                    : string.Format(CultureInfo.InvariantCulture,
                        L("{0:0.0}% of the app score if PASS (equal weight; scored/not-scored not recorded in current data)",
                          "{0:0.0}% điểm ứng dụng nếu ĐẠT (trọng số bằng nhau; scored/not-scored không được ghi trong dữ liệu hiện tại)"),
                        score.PerItemWeightPercent));

            AppendLine("CIS " + c.CisId + " [" + CisBenchmarkHelper.ProfileText(c, Vn) +
                L(" / Risk: ", " / Rủi ro: ") + CisBenchmarkHelper.RiskText(c, Vn) +
                L(" / Category: ", " / Danh mục: ") + CisBenchmarkHelper.CategoryText(c, Vn) +
                "] — " + CisBenchmarkHelper.TitleText(c, Vn), p.AccentText, true);
            AppendLine(L("Status: ", "Trạng thái: ") + c.StatusText +
                L("   |   Expected: ", "   |   Kỳ vọng: ") + CisBenchmarkHelper.ExpectedValueText(c, Vn) +
                L("   |   Actual: ", "   |   Thực tế: ") + (c.CurrentValueText ?? "-") +
                L("   |   Weight: ", "   |   Trọng số: ") + weight,
                c.IsNotApplicable ? Color.FromArgb(245, 158, 11)
                    : (c.IsCompliant ? Color.FromArgb(34, 197, 94) : Color.FromArgb(248, 113, 113)), true);
            AppendLine(L("Scoring profile: ", "Hồ sơ chấm điểm: ") +
                CisBenchmarkHelper.ProfileName(_profile) + " — " +
                CisBenchmarkHelper.ProfileApplicabilityText(c, _profile, Vn), p.TextSecondary, false);
            AppendLine(L("Meaning: ", "Ý nghĩa: ") + detail.Meaning(Vn), p.TextPrimary, false);
            AppendLine(L("Blind-tick risk — what may break: ", "Rủi ro tick mù — có thể hỏng gì: ") +
                detail.BreakRisk(Vn),
                CisBenchmarkHelper.IsRisky(c) ? Color.FromArgb(248, 113, 113) : p.TextPrimary, CisBenchmarkHelper.IsRisky(c));
            AppendLine(L("Impact note: ", "Ghi chú tác động: ") +
                CisBenchmarkHelper.ImpactText(c, Vn), p.TextSecondary, false);
            string remediation = detail.Remediation(Vn);
            if (!string.IsNullOrEmpty(remediation))
                AppendLine(L("Remediation: ", "Cách khắc phục: ") + remediation,
                    p.TextPrimary, false);
            if (c.IsReadOnly)
            {
                AppendLine(L("Probe: ", "Nguồn kiểm tra: ") + c.RegistryDisplayPath +
                    L("   |   Apply: read-only status - no in-app change; use the remediation above.   |   Undo: not applicable.",
                      "   |   Áp dụng: trạng thái chỉ đọc - ứng dụng không thay đổi; hãy dùng cách khắc phục ở trên.   |   Hoàn tác: không áp dụng."),
                    p.TextSecondary, false);
            }
            else
            {
                AppendLine(L("Registry / Service: ", "Registry / Dịch vụ: ") + c.RegistryDisplayPath +
                    L("   |   Apply: 'Apply Item' (confirmation",
                      "   |   Áp dụng: 'Áp dụng mục' (xác nhận") +
                    (CisBenchmarkHelper.IsRisky(c)
                        ? L(", risky: individual only, never bulk",
                            ", rủi ro: chỉ riêng từng mục, không bao giờ hàng loạt")
                        : string.Empty) +
                    L(")   |   Undo: 'Restore Item' (Windows default).",
                      ")   |   Hoàn tác: 'Khôi phục mục' (mặc định Windows)."),
                    p.TextSecondary, false);
            }
        }

        void AppendLine(string text, Color color, bool bold)
        {
            int start = _impactBox.TextLength;
            _impactBox.AppendText(text + "\r\n");
            _impactBox.Select(start, text.Length);
            _impactBox.SelectionColor = color;
            _impactBox.SelectionFont = Typography.GetMono(9.5f, bold ? FontStyle.Bold : FontStyle.Regular);
            _impactBox.Select(_impactBox.TextLength, 0);
        }

        public void ApplyTheme(Palette palette)
        {
            BackColor = palette.WindowBg;
            ForeColor = palette.TextPrimary;

            _headerCard.BackColor = palette.Layer1;
            _scoreTitleLbl.ForeColor = palette.TextPrimary;
            _scoreValueLbl.ForeColor = palette.AccentText;
            _scoreDetailLbl.ForeColor = palette.TextSecondary;

            PanelUi.ApplyTheme(_headerCard, palette);
            _scoreProgress.ApplyTheme(palette);
            // PanelUi.ApplyTheme recolours labels by Tag; restore score colours.
            _scoreTitleLbl.ForeColor = palette.TextPrimary;
            _scoreValueLbl.ForeColor = palette.AccentText;
            _scoreDetailLbl.ForeColor = palette.TextSecondary;
            _filterCountLbl.ForeColor = palette.TextSecondary;

            _table.BackColor = palette.Layer1;
            _table.ForeColor = palette.TextPrimary;
            ThemeManager.ThemeScrollbars(_table);
            _table.Invalidate();

            _impactCard.BackColor = palette.Layer1;
            _impactHeaderLbl.ForeColor = palette.TextPrimary;
            _impactBox.BackColor = palette.Layer1;
            _impactBox.ForeColor = palette.TextPrimary;

            foreach (var btn in new[]
            {
                _rescanBtn, _selectSafeBtn, _restorePointBtn, _applySelectedBtn,
                _applyItemBtn, _restoreItemBtn, _restoreDefaultsBtn
            })
            {
                btn.ApplyTheme(palette);
            }

            UpdateImpactInspector();
            Invalidate();
        }
    }
}
