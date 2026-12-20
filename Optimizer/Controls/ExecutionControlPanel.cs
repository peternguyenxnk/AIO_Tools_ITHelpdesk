using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;
using Newtonsoft.Json;

namespace Optimizer {
    /// <summary>
    /// Execution Control Panel (Redesigned v2)
    /// Horizontal top tabs, prominent top toolbar, multi-column color-coded table,
    /// syntax-highlighted registry inspector, and pending-changes Apply state.
    /// </summary>
    public sealed class ExecutionControlPanel : UserControl, IThemeable {
        sealed class DoubleBufferedListView : ListView {
            public DoubleBufferedListView()
            {
                DoubleBuffered = true;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            }
        }

        sealed class RuleItem {
            public string Name { get; set; }
            public string TypeLabel { get; set; }
            public bool IsCustom { get; set; }
            public bool DesiredBlocked { get; set; }
            public bool LiveBlocked { get; set; }
            public string LiveDetail { get; set; }
        }

        Panel _topToolbar;
        FluentButton _addCustomBtn;
        FluentButton _refreshBtn;
        Label _filterLabel;
        TextBox _filterBox;
        Label _actionLabel;
        MoonSelect _actionSelect;
        CheckBox _hkcuMode;
        Label _summaryBadgeLabel;

        TableLayoutPanel _root;
        MoonTabs _categoryTabs;
        TabPage _extTab, _intTab, _lolTab;
        TabPage _appInstallTab;
        DoubleBufferedListView _extTable, _intTable, _lolTable;

        Panel _inspectorCard;
        Label _previewLabel;
        RichTextBox _previewBox;

        FlowLayoutPanel _bottomBar;
        FluentButton _applyBtn, _resetBtn, _importBtn, _exportBtn;

        readonly List<RuleItem> _extRules = new List<RuleItem>();
        readonly List<RuleItem> _intRules = new List<RuleItem>();
        readonly List<RuleItem> _lolRules = new List<RuleItem>();

        string _appliedAction = "OpenWithNotepad";
        bool _suppressEvents;

        static readonly string[,] _defaultExtensions = new string[,]
        {
            { ".ps1", "PowerShell Script" },
            { ".psm1", "PowerShell Module" },
            { ".psd1", "PowerShell Data" },
            { ".vbs", "VBScript File" },
            { ".vbe", "Encoded VBScript" },
            { ".js", "JScript File" },
            { ".jse", "Encoded JScript" },
            { ".bat", "Batch Script" },
            { ".cmd", "Command Script" },
            { ".wsf", "Windows Script File" },
            { ".wsh", "Windows Script Host" },
            { ".hta", "HTML Application" },
            { ".scr", "Screen Saver Executable" },
            { ".reg", "Registry Registration" },
            { ".inf", "Setup Information" }
        };

        static readonly string[,] _defaultInterpreters = new string[,]
        {
            { "powershell.exe", "Windows PowerShell 5.1" },
            { "pwsh.exe", "PowerShell 7+ Core" },
            { "cmd.exe", "Windows Command Processor" },
            { "wscript.exe", "Windows Script Host (GUI)" },
            { "cscript.exe", "Windows Script Host (CLI)" },
            { "mshta.exe", "Microsoft HTML App Host" },
            { "rundll32.exe", "DLL Host Launcher" },
            { "regsvr32.exe", "COM Registration Utility" }
        };

        static readonly string[,] _defaultLolbins = new string[,]
        {
            { "certutil.exe", "Certificate CLI (Download/Decode LOLBin)" },
            { "bitsadmin.exe", "BITS Transfer CLI (Download LOLBin)" },
            { "msbuild.exe", ".NET Build Engine (Inline Task Execution)" },
            { "installutil.exe", ".NET Installer Tool (AppLocker Bypass)" },
            { "reg.exe", "Console Registry Tool" },
            { "schtasks.exe", "Scheduled Task CLI" },
            { "wmic.exe", "WMI Command-line Utility" }
        };

        public ExecutionControlPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;

            BuildUi();
            InitializeRuleModels();
            LoadSettingsAndProbeLiveState();
            ApplyTheme(ThemeManager.Current);
        }

        void BuildUi()
        {
            var root = _root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10))
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            // Toolbar/action rows are auto-height: fixed 84/52 rows
            // clipped buttons when text wrapped or DPI/font grew.
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));               // Row 0: Prominent Top Toolbar
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));          // Row 1: Horizontal Tabs + Multi-column ListView
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(186))); // Row 2: Enlarged Syntax-Highlighted Inspector
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));               // Row 3: Action Bar
            Controls.Add(root);

            // ===== ROW 0: PROMINENT TOP TOOLBAR =====
            _topToolbar = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(Draw.SI(10), Draw.SI(8), Draw.SI(10), Draw.SI(6)),
                BorderStyle = BorderStyle.FixedSingle
            };
            root.Controls.Add(_topToolbar, 0, 0);

            var toolbarGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2
            };
            toolbarGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            toolbarGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            toolbarGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _topToolbar.Controls.Add(toolbarGrid);

            var topRow1 = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true // wrap, never clip buttons at narrow width/DPI
            };

            _addCustomBtn = MakeButton("+ Add Custom Target...", 175, () => OnAddCustomClicked());
            _refreshBtn = MakeButton("Refresh Live Status", 150, () => RefreshAllTablesLiveStatus());

            _filterLabel = new Label
            {
                Text = I18n.T("Filter:"),
                AutoSize = true,
                Font = Typography.Get(9.5f, Typography.Weight.Semibold),
                Margin = new Padding(Draw.SI(14), Draw.SI(8), Draw.SI(6), 0)
            };
            _filterBox = new TextBox
            {
                Width = Draw.SI(170),
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(5), Draw.SI(12), 0)
            };
            _filterBox.TextChanged += (s, e) => PopulateAllTables();

            _summaryBadgeLabel = new Label
            {
                Text = I18n.T("Live Blocked: 0 | Pending: 0"),
                AutoSize = true,
                Font = Typography.Get(9.5f, Typography.Weight.Semibold),
                Margin = new Padding(Draw.SI(8), Draw.SI(8), 0, 0)
            };

            topRow1.Controls.AddRange(new Control[] { _addCustomBtn, _refreshBtn, _filterLabel, _filterBox, _summaryBadgeLabel });
            toolbarGrid.Controls.Add(topRow1, 0, 0);

            var topRow2 = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true // wrap, never clip buttons at narrow width/DPI
            };

            _actionLabel = new Label
            {
                Text = I18n.T("Extension Block Action:"),
                AutoSize = true,
                Font = Typography.Get(9F, Typography.Weight.Semibold),
                Margin = new Padding(0, Draw.SI(6), Draw.SI(8), 0)
            };
            _actionSelect = new MoonSelect
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = Draw.SI(185),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(16), 0)
            };
            _actionSelect.Items.AddRange(new object[] { "OpenWithNotepad", "DenyExecute", "OpenWithBlocker" });
            _actionSelect.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                SaveDraftSettings();
                PopulateTable(_extTable, _extRules, true);
                UpdatePendingState();
            };

            _hkcuMode = new CheckBox
            {
                Text = I18n.T("Test Mode (HKCU only for file extensions — safe per-user testing)"),
                AutoSize = true,
                Font = Typography.Get(9F, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(5), 0, 0)
            };
            _hkcuMode.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                RefreshAllTablesLiveStatus();
            };

            topRow2.Controls.AddRange(new Control[] { _actionLabel, _actionSelect, _hkcuMode });
            toolbarGrid.Controls.Add(topRow2, 0, 1);

            // ===== ROW 1: TOP HORIZONTAL TABS + MULTI-COLUMN TABLES =====
            _categoryTabs = new MoonTabs
            {
                Dock = DockStyle.Fill,
                Alignment = TabAlignment.Top,
                SizeMode = TabSizeMode.Normal,
                Font = Typography.Get(10F, Typography.Weight.Semibold),
                Margin = new Padding(0, Draw.SI(8), 0, Draw.SI(8))
            };

            _extTab = new TabPage(I18n.T("File Extensions (.ps1, .vbs, .bat)"));
            _intTab = new TabPage(I18n.T("Script Interpreters (PowerShell, CMD, WSH)"));
            _lolTab = new TabPage(I18n.T("LOLBins (CertUtil, BitsAdmin, MSBuild)"));

            _extTable = CreateRuleTable(_extRules, true);
            _intTable = CreateRuleTable(_intRules, false);
            _lolTable = CreateRuleTable(_lolRules, false);

            _extTab.Controls.Add(_extTable);
            _intTab.Controls.Add(_intTable);
            _lolTab.Controls.Add(_lolTable);

            _categoryTabs.TabPages.AddRange(new[] { _extTab, _intTab, _lolTab });
            _categoryTabs.SelectedIndexChanged += (s, e) =>
            {
                // Page reference, not index: the workspace About tab
                // is injected first into this strip, shifting indices.
                bool isExt = _categoryTabs.SelectedTab == _extTab;
                _actionLabel.Enabled = isExt;
                _actionSelect.Enabled = isExt;
                _hkcuMode.Enabled = isExt;
                UpdateAppInstallChrome();
                UpdateInspectorForCurrentSelection();
            };
            root.Controls.Add(_categoryTabs, 0, 1);

            // ===== ROW 2: ENLARGED SYNTAX-HIGHLIGHTED REGISTRY / IFEO INSPECTOR =====
            _inspectorCard = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(Draw.SI(10), Draw.SI(8), Draw.SI(10), Draw.SI(8)),
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(0, Draw.SI(4), 0, Draw.SI(4))
            };
            _previewLabel = new Label
            {
                Text = I18n.T("Live Registry & IFEO Policy Inspector:"),
                AutoSize = true,
                Dock = DockStyle.Top,
                Font = Typography.Get(9.5f, Typography.Weight.Semibold),
                Padding = new Padding(0, 0, 0, Draw.SI(4))
            };
            _previewBox = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                Font = Typography.GetMono(10f, FontStyle.Regular),
                DetectUrls = false
            };
            _inspectorCard.Controls.Add(_previewBox);
            _inspectorCard.Controls.Add(_previewLabel);
            root.Controls.Add(_inspectorCard, 0, 2);

            // ===== ROW 3: BOTTOM ACTION BAR =====
            _bottomBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = true, // wrap, never clip buttons at narrow width/DPI
                Padding = new Padding(0, Draw.SI(8), 0, 0)
            };

            _applyBtn = MakeButton("No Pending Changes", 185, () => ApplyBlocks());
            _applyBtn.Enabled = false;

            _resetBtn = MakeButton("Reset & Unblock All", 160, () => ResetToDefaults());
            _importBtn = MakeButton("Import JSON", 125, () => ImportSettings());
            _exportBtn = MakeButton("Export JSON", 125, () => ExportSettings());

            _bottomBar.Controls.AddRange(new Control[] { _applyBtn, _resetBtn, _importBtn, _exportBtn });
            root.Controls.Add(_bottomBar, 0, 3);
        }

        FluentButton MakeButton(string text, int width, Action onClick)
        {
            Font font = Typography.Get(10f, Typography.Weight.Semibold);
            Size size = PanelUi.MeasuredButtonSize(text, font, width, 34);
            var btn = new FluentButton
            {
                Text = text,
                Height = size.Height,
                Width = size.Width,
                Font = font,
                Margin = new Padding(Draw.SI(6), 0, 0, Draw.SI(4))
            };
            btn.Click += (s, e) => onClick();
            return btn;
        }

        DoubleBufferedListView CreateRuleTable(List<RuleItem> backingList, bool isExtensionTable)
        {
            var lv = new DoubleBufferedListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                CheckBoxes = true,
                FullRowSelect = true,
                GridLines = false,
                HeaderStyle = ColumnHeaderStyle.Nonclickable,
                MultiSelect = false,
                HideSelection = false,
                OwnerDraw = true,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Typography.Get(9.5f, Typography.Weight.Regular)
            };

            lv.Columns.Add("[✓] Target", Draw.SI(180));
            lv.Columns.Add("Type", Draw.SI(230));
            lv.Columns.Add("Current System Status", Draw.SI(175));
            lv.Columns.Add("Action / Policy Handler", Draw.SI(260));

            lv.DrawColumnHeader += RuleTable_DrawColumnHeader;
            lv.DrawItem += (s, e) => { };
            lv.DrawSubItem += RuleTable_DrawSubItem;

            lv.SelectedIndexChanged += (s, e) =>
            {
                if (lv.SelectedItems.Count > 0)
                {
                    RuleItem rule = lv.SelectedItems[0].Tag as RuleItem;
                    if (rule != null) RenderInspector(rule, isExtensionTable);
                }
            };

            lv.ItemChecked += (s, e) =>
            {
                if (_suppressEvents) return;
                RuleItem rule = e.Item.Tag as RuleItem;
                if (rule == null) return;

                rule.DesiredBlocked = e.Item.Checked;
                UpdateRowSubItems(e.Item, rule, isExtensionTable);
                SaveDraftSettings();
                UpdatePendingState();
                lv.Invalidate(e.Item.Bounds);
                if (e.Item.Selected) RenderInspector(rule, isExtensionTable);
            };

            lv.Resize += (s, e) =>
            {
                int remaining = lv.ClientSize.Width - lv.Columns[0].Width - lv.Columns[1].Width - lv.Columns[2].Width - Draw.SI(6);
                if (remaining > Draw.SI(160)) lv.Columns[3].Width = remaining;
            };

            return lv;
        }

        void RuleTable_DrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            Palette p = ThemeManager.Current;
            using (SolidBrush bg = new SolidBrush(p.Layer2))
            using (Pen line = new Pen(p.Stroke))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
                e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                e.Graphics.DrawLine(line, e.Bounds.Right - 1, e.Bounds.Top + 4, e.Bounds.Right - 1, e.Bounds.Bottom - 4);
            }

            Rectangle textRect = new Rectangle(e.Bounds.X + Draw.SI(8), e.Bounds.Y, Math.Max(0, e.Bounds.Width - Draw.SI(12)), e.Bounds.Height);
            TextRenderer.DrawText(
                e.Graphics,
                e.Header.Text,
                Typography.Get(9F, Typography.Weight.Semibold),
                textRect,
                p.TextSecondary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        void RuleTable_DrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            Palette p = ThemeManager.Current;
            RuleItem rule = e.Item.Tag as RuleItem;
            bool selected = e.Item.Selected;

            Color rowBg = selected
                ? p.Selection
                : (e.ItemIndex % 2 == 0 ? p.Layer1 : p.WindowBg);

            using (SolidBrush bg = new SolidBrush(rowBg))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
            }

            const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

            if (e.ColumnIndex == 0)
            {
                int boxSize = Draw.SI(15);
                Rectangle boxRect = new Rectangle(e.Bounds.X + Draw.SI(8), e.Bounds.Y + (e.Bounds.Height - boxSize) / 2, boxSize, boxSize);
                Color boxFill = e.Item.Checked ? p.Accent : p.InputFill;
                Color boxBorder = e.Item.Checked ? p.Accent : p.StrokeStrong;

                using (SolidBrush fb = new SolidBrush(boxFill))
                using (Pen bp = new Pen(boxBorder))
                {
                    e.Graphics.FillRectangle(fb, boxRect);
                    e.Graphics.DrawRectangle(bp, boxRect);
                }

                if (e.Item.Checked)
                {
                    TextRenderer.DrawText(e.Graphics, "✓", Typography.Get(8.5f, Typography.Weight.Semibold), boxRect, p.OnAccent,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }

                Color nameColor = rule != null && rule.LiveBlocked
                    ? Color.FromArgb(239, 68, 68)
                    : (e.Item.Checked ? p.TextPrimary : p.TextSecondary);

                Rectangle textRect = new Rectangle(boxRect.Right + Draw.SI(8), e.Bounds.Y, Math.Max(0, e.Bounds.Right - boxRect.Right - Draw.SI(10)), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Typography.Get(9.5f, Typography.Weight.Semibold), textRect, nameColor, flags);
                return;
            }

            if (e.ColumnIndex == 2 && rule != null)
            {
                // Color-coded status pill: Red = BLOCKED, Amber = PENDING, Green = NOT BLOCKED
                Color statusColor;
                if (rule.DesiredBlocked != rule.LiveBlocked)
                {
                    statusColor = Color.FromArgb(245, 158, 11); // Amber pending
                }
                else if (rule.LiveBlocked)
                {
                    statusColor = Color.FromArgb(239, 68, 68); // Red blocked
                }
                else
                {
                    statusColor = Color.FromArgb(34, 197, 94); // Green allowed
                }

                Rectangle textRect = new Rectangle(e.Bounds.X + Draw.SI(8), e.Bounds.Y, Math.Max(0, e.Bounds.Width - Draw.SI(12)), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Typography.Get(9F, Typography.Weight.Semibold), textRect, statusColor, flags);
                return;
            }

            Color subColor = e.ColumnIndex == 1 ? p.TextSecondary : p.TextPrimary;
            Rectangle rect = new Rectangle(e.Bounds.X + Draw.SI(8), e.Bounds.Y, Math.Max(0, e.Bounds.Width - Draw.SI(12)), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Typography.Get(9F, Typography.Weight.Regular), rect, subColor, flags);
        }

        void InitializeRuleModels()
        {
            _extRules.Clear();
            int extCount = _defaultExtensions.GetLength(0);
            for (int i = 0; i < extCount; i++)
            {
                _extRules.Add(new RuleItem { Name = _defaultExtensions[i, 0], TypeLabel = _defaultExtensions[i, 1] });
            }

            _intRules.Clear();
            int intCount = _defaultInterpreters.GetLength(0);
            for (int i = 0; i < intCount; i++)
            {
                _intRules.Add(new RuleItem { Name = _defaultInterpreters[i, 0], TypeLabel = _defaultInterpreters[i, 1] });
            }

            _lolRules.Clear();
            int lolCount = _defaultLolbins.GetLength(0);
            for (int i = 0; i < lolCount; i++)
            {
                _lolRules.Add(new RuleItem { Name = _defaultLolbins[i, 0], TypeLabel = _defaultLolbins[i, 1] });
            }
        }

        void LoadSettingsAndProbeLiveState()
        {
            _suppressEvents = true;
            try
            {
                var opts = OptionsHelper.CurrentOptions ?? new Options();

                string act = string.IsNullOrEmpty(opts.BlockExtensionAction) ? "OpenWithNotepad" : opts.BlockExtensionAction;
                if (_actionSelect.Items.Contains(act)) _actionSelect.SelectedItem = act;
                else _actionSelect.SelectedIndex = 0;
                _appliedAction = _actionSelect.SelectedItem.ToString();

                MergeSavedList(_extRules, opts.BlockedExtensions, "Custom File Extension");
                MergeSavedList(_intRules, opts.BlockedInterpreters, "Custom Interpreter");
                MergeSavedList(_lolRules, opts.BlockedLOLBins, "Custom Binary");
            }
            catch (Exception ex)
            {
                Logger.LogError("ExecutionControlPanel.LoadSettings", ex.Message, ex.StackTrace);
            }
            finally
            {
                _suppressEvents = false;
            }

            RefreshAllTablesLiveStatus();
        }

        void MergeSavedList(List<RuleItem> rules, List<string> saved, string customLabel)
        {
            foreach (var r in rules) r.DesiredBlocked = false;
            if (saved == null) return;

            foreach (string raw in saved)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string clean = raw.Trim().ToLowerInvariant();
                RuleItem existing = rules.FirstOrDefault(x => string.Equals(x.Name, clean, StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                {
                    existing.DesiredBlocked = true;
                }
                else
                {
                    rules.Add(new RuleItem
                    {
                        Name = clean,
                        TypeLabel = customLabel,
                        IsCustom = true,
                        DesiredBlocked = true
                    });
                }
            }
        }

        void RefreshAllTablesLiveStatus()
        {
            bool hkcu = _hkcuMode.Checked;

            foreach (var r in _extRules)
            {
                ProbeExtensionLive(r, hkcu);
            }
            foreach (var r in _intRules)
            {
                ProbeIfeoLive(r);
            }
            foreach (var r in _lolRules)
            {
                ProbeIfeoLive(r);
            }

            PopulateAllTables();
            UpdatePendingState();
            UpdateInspectorForCurrentSelection();
        }

        void ProbeExtensionLive(RuleItem rule, bool hkcuOnly)
        {
            rule.LiveBlocked = false;
            rule.LiveDetail = "Default OS association";

            try
            {
                string ext = rule.Name.StartsWith(".", StringComparison.Ordinal) ? rule.Name : ("." + rule.Name);
                RegistryKey root = hkcuOnly
                    ? Registry.CurrentUser.OpenSubKey(@"Software\Classes", false)
                    : Registry.ClassesRoot;

                if (root == null) return;

                try
                {
                    using (var key = root.OpenSubKey(ext))
                    {
                        if (key == null)
                        {
                            rule.LiveDetail = "Unassigned in " + (hkcuOnly ? "HKCU" : "HKCR");
                            return;
                        }

                        string progId = key.GetValue("", "") as string ?? string.Empty;
                        // Per-user UserChoice (Explorer FileExts) overrides
                        // the Classes association for double-click; if it
                        // points elsewhere the redirect is NOT effective.
                        string userChoice = null;
                        try
                        {
                            using (RegistryKey uc = Registry.CurrentUser.OpenSubKey(
                                @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext + @"\UserChoice"))
                                if (uc != null) userChoice = uc.GetValue("ProgId", "") as string;
                        }
                        catch { }
                        if (!string.IsNullOrEmpty(userChoice) &&
                            !userChoice.StartsWith("OptimizerBlocked_", StringComparison.OrdinalIgnoreCase) &&
                            progId.StartsWith("OptimizerBlocked_", StringComparison.OrdinalIgnoreCase))
                        {
                            rule.LiveBlocked = false;
                            rule.LiveDetail = "UserChoice override (" + userChoice + ") - association redirect NOT effective";
                        }
                        else if (progId.StartsWith("OptimizerBlocked_", StringComparison.OrdinalIgnoreCase))
                        {
                            rule.LiveBlocked = true;
                            rule.LiveDetail = "Association redirected (" + progId + ") - double-click only";
                        }
                        else
                        {
                            rule.LiveDetail = string.IsNullOrEmpty(progId) ? "(Default Empty)" : progId;
                        }
                    }
                }
                finally
                {
                    if (hkcuOnly) root.Dispose();
                }
            }
            catch (Exception ex)
            {
                rule.LiveDetail = "Probe unavailable: " + ex.Message;
            }
        }

        void ProbeIfeoLive(RuleItem rule)
        {
            rule.LiveBlocked = false;
            rule.LiveDetail = "Normal execution allowed";

            try
            {
                string path = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + rule.Name;
                using (var key = Registry.LocalMachine.OpenSubKey(path))
                {
                    if (key == null) return;

                    string debugger = key.GetValue("Debugger", "") as string ?? string.Empty;
                    if (!string.IsNullOrEmpty(debugger))
                    {
                        rule.LiveBlocked = debugger.IndexOf("taskkill", StringComparison.OrdinalIgnoreCase) >= 0;
                        rule.LiveDetail = "Debugger = " + debugger;
                    }
                }
            }
            catch (Exception ex)
            {
                rule.LiveDetail = "Probe unavailable: " + ex.Message;
            }
        }

        void PopulateAllTables()
        {
            _suppressEvents = true;
            try
            {
                PopulateTable(_extTable, _extRules, true);
                PopulateTable(_intTable, _intRules, false);
                PopulateTable(_lolTable, _lolRules, false);
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        void PopulateTable(DoubleBufferedListView table, List<RuleItem> rules, bool isExtension)
        {
            string filter = (_filterBox.Text ?? string.Empty).Trim();
            string selectedName = table.SelectedItems.Count > 0 ? table.SelectedItems[0].Text : null;

            table.BeginUpdate();
            table.Items.Clear();

            foreach (var rule in rules)
            {
                if (filter.Length > 0 &&
                    rule.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0 &&
                    rule.TypeLabel.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                var lvi = new ListViewItem(rule.Name)
                {
                    Checked = rule.DesiredBlocked,
                    Tag = rule
                };
                lvi.SubItems.Add(rule.TypeLabel);
                lvi.SubItems.Add(string.Empty);
                lvi.SubItems.Add(string.Empty);

                UpdateRowSubItems(lvi, rule, isExtension);
                table.Items.Add(lvi);

                if (selectedName != null && string.Equals(rule.Name, selectedName, StringComparison.OrdinalIgnoreCase))
                {
                    lvi.Selected = true;
                }
            }

            if (table.SelectedItems.Count == 0 && table.Items.Count > 0)
            {
                table.Items[0].Selected = true;
            }

            table.EndUpdate();
        }

        void UpdateRowSubItems(ListViewItem lvi, RuleItem rule, bool isExtension)
        {
            string statusText;
            if (rule.DesiredBlocked != rule.LiveBlocked)
            {
                statusText = rule.DesiredBlocked ? "PENDING BLOCK" : "PENDING UNBLOCK";
            }
            else
            {
                statusText = rule.LiveBlocked ? "BLOCKED" : "NOT BLOCKED";
            }

            string actionLabel;
            if (rule.DesiredBlocked)
            {
                string act = _actionSelect.SelectedItem != null ? _actionSelect.SelectedItem.ToString() : "OpenWithNotepad";
                actionLabel = isExtension ? ("Block -> " + act) : "Block -> IFEO (taskkill.exe)";
            }
            else
            {
                actionLabel = "Allow (" + rule.LiveDetail + ")";
            }

            lvi.SubItems[2].Text = statusText;
            lvi.SubItems[3].Text = actionLabel;
        }

        void UpdatePendingState()
        {
            string currentAction = _actionSelect.SelectedItem != null ? _actionSelect.SelectedItem.ToString() : "OpenWithNotepad";
            bool actionChangedForActiveBlocks = !string.Equals(currentAction, _appliedAction, StringComparison.OrdinalIgnoreCase) &&
                                                _extRules.Any(r => r.DesiredBlocked && r.LiveBlocked);

            int diffExt = _extRules.Count(r => r.DesiredBlocked != r.LiveBlocked);
            int diffInt = _intRules.Count(r => r.DesiredBlocked != r.LiveBlocked);
            int diffLol = _lolRules.Count(r => r.DesiredBlocked != r.LiveBlocked);

            int pending = diffExt + diffInt + diffLol + (actionChangedForActiveBlocks ? 1 : 0);
            int liveBlocked = _extRules.Count(r => r.LiveBlocked) + _intRules.Count(r => r.LiveBlocked) + _lolRules.Count(r => r.LiveBlocked);

            _summaryBadgeLabel.Text = string.Format(CultureInfo.InvariantCulture, "Live Blocked: {0}  |  Pending Changes: {1}", liveBlocked, pending);

            _applyBtn.Enabled = pending > 0;
            _applyBtn.Text = pending > 0
                ? string.Format(CultureInfo.InvariantCulture, "Apply Changes ({0})", pending)
                : "No Pending Changes";
        }

        DoubleBufferedListView GetActiveTable(out List<RuleItem> rules, out bool isExtension)
        {
            // Page references, not indices: About sits first in
            // this strip. About (and Extensions) fall through to
            // the extensions table for the inspector.
            if (_categoryTabs.SelectedTab == _intTab)
            {
                rules = _intRules;
                isExtension = false;
                return _intTable;
            }
            if (_categoryTabs.SelectedTab == _lolTab)
            {
                rules = _lolRules;
                isExtension = false;
                return _lolTable;
            }
            rules = _extRules;
            isExtension = true;
            return _extTable;
        }

        void UpdateInspectorForCurrentSelection()
        {
            List<RuleItem> rules;
            bool isExt;
            var table = GetActiveTable(out rules, out isExt);

            if (table.SelectedItems.Count > 0)
            {
                RuleItem r = table.SelectedItems[0].Tag as RuleItem;
                if (r != null)
                {
                    RenderInspector(r, isExt);
                    return;
                }
            }

            _previewBox.Clear();
            AppendColored("Select a row above to inspect its exact Windows Registry key, backup ProgID, and IFEO debugger status.", ThemeManager.Current.TextSecondary, false);
        }

        void RenderInspector(RuleItem rule, bool isExtension)
        {
            Palette p = ThemeManager.Current;
            _previewBox.SuspendLayout();
            _previewBox.Clear();

            Color pathColor = p.AccentText;
            Color keyColor = p.TextSecondary;
            Color valColor = p.TextPrimary;
            Color statusColor = rule.LiveBlocked ? Color.FromArgb(239, 68, 68) : Color.FromArgb(34, 197, 94);

            AppendColored("Target: ", keyColor, true);
            AppendColored(rule.Name + "  (" + rule.TypeLabel + (rule.IsCustom ? ", Custom" : "") + ")    ", valColor, true);
            AppendColored(rule.LiveBlocked ? "[CURRENTLY BLOCKED ON SYSTEM]\r\n" : "[CURRENTLY NOT BLOCKED]\r\n", statusColor, true);

            if (isExtension)
            {
                bool hkcu = _hkcuMode.Checked;
                string hiveName = hkcu ? @"HKEY_CURRENT_USER\Software\Classes" : "HKEY_CLASSES_ROOT";
                string ext = rule.Name.StartsWith(".", StringComparison.Ordinal) ? rule.Name : ("." + rule.Name);

                AppendColored("Registry Path: ", keyColor, false);
                AppendColored(hiveName + "\\" + ext + "\r\n", pathColor, true);

                try
                {
                    RegistryKey root = hkcu ? Registry.CurrentUser.OpenSubKey(@"Software\Classes", false) : Registry.ClassesRoot;
                    if (root != null)
                    {
                        try
                        {
                            using (var key = root.OpenSubKey(ext))
                            {
                                if (key == null)
                                {
                                    AppendColored("Current ProgID: ", keyColor, false);
                                    AppendColored("(key does not exist in selected hive)\r\n", valColor, false);
                                }
                                else
                                {
                                    string progId = key.GetValue("", "") as string ?? "(empty)";
                                    string backup = key.GetValue("Optimizer_OriginalProgId", "") as string ?? string.Empty;

                                    AppendColored("Current ProgID: ", keyColor, false);
                                    AppendColored(progId + "\r\n", valColor, false);

                                    if (!string.IsNullOrEmpty(backup))
                                    {
                                        AppendColored("Backup ProgID (legacy registry value Optimizer_OriginalProgId): ", keyColor, false);
                                        AppendColored(backup + "\r\n", pathColor, false);
                                    }

                                    using (var cmdKey = root.OpenSubKey(progId + @"\shell\open\command"))
                                    {
                                        if (cmdKey != null)
                                        {
                                            string cmd = cmdKey.GetValue("", "") as string ?? "(none)";
                                            AppendColored("Shell Command:  ", keyColor, false);
                                            AppendColored(cmd + "\r\n", valColor, false);
                                        }
                                    }
                                }
                            }
                        }
                        finally
                        {
                            if (hkcu) root.Dispose();
                        }
                    }
                }
                catch (Exception ex)
                {
                    AppendColored("Registry Error: " + ex.Message + "\r\n", Color.FromArgb(239, 68, 68), false);
                }
            }
            else
            {
                string regPath = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + rule.Name;
                AppendColored("Registry Path: ", keyColor, false);
                AppendColored(regPath + "\r\n", pathColor, true);

                try
                {
                    string sub = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + rule.Name;
                    using (var key = Registry.LocalMachine.OpenSubKey(sub))
                    {
                        string dbg = key != null ? (key.GetValue("Debugger", "") as string ?? "(not set)") : "(IFEO key not present — unrestricted)";
                        AppendColored("IFEO Debugger: ", keyColor, false);
                        AppendColored(dbg + "\r\n", valColor, false);
                    }
                }
                catch (Exception ex)
                {
                    AppendColored("Registry Error: " + ex.Message + "\r\n", Color.FromArgb(239, 68, 68), false);
                }
            }

            if (rule.DesiredBlocked != rule.LiveBlocked)
            {
                AppendColored("Pending Action: ", keyColor, true);
                AppendColored(rule.DesiredBlocked
                    ? "Will be BLOCKED when you click Apply Changes."
                    : "Will be UNBLOCKED (restored) when you click Apply Changes.",
                    Color.FromArgb(245, 158, 11), true);
            }

            _previewBox.ResumeLayout();
        }

        void AppendColored(string text, Color color, bool bold)
        {
            int start = _previewBox.TextLength;
            _previewBox.AppendText(text);
            _previewBox.Select(start, text.Length);
            _previewBox.SelectionColor = color;
            _previewBox.SelectionFont = Typography.GetMono(10f, bold ? FontStyle.Bold : FontStyle.Regular);
            _previewBox.Select(_previewBox.TextLength, 0);
        }

        void OnAddCustomClicked()
        {
            List<RuleItem> rules;
            bool isExt;
            var table = GetActiveTable(out rules, out isExt);

            string prompt = isExt
                ? "Enter file extension to control (e.g. .py, .ahk, .ps1):"
                : "Enter executable filename to control via IFEO (e.g. cscript.exe, custom.exe):";

            string input = PromptInput(prompt, "Add Custom Execution Control Target");
            if (string.IsNullOrWhiteSpace(input)) return;

            string item = input.Trim().ToLowerInvariant();
            if (isExt)
            {
                if (!item.StartsWith(".", StringComparison.Ordinal)) item = "." + item;
            }
            else
            {
                if (!item.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) item += ".exe";
            }

            RuleItem existing = rules.FirstOrDefault(r => string.Equals(r.Name, item, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                existing.DesiredBlocked = true;
                FluentMessageBox.Show(this, "'" + item + "' is already in the list and has been checked for blocking.", "Target Selected", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                var created = new RuleItem
                {
                    Name = item,
                    TypeLabel = isExt ? "Custom File Extension" : "Custom Executable",
                    IsCustom = true,
                    DesiredBlocked = true
                };
                if (isExt) ProbeExtensionLive(created, _hkcuMode.Checked);
                else ProbeIfeoLive(created);
                rules.Insert(0, created);
            }

            SaveDraftSettings();
            PopulateTable(table, rules, isExt);
            UpdatePendingState();
        }

        string PromptInput(string prompt, string title)
        {
            using (var form = new Form())
            {
                Palette p = ThemeManager.Current;
                form.Text = title;
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.StartPosition = FormStartPosition.CenterParent;
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.ClientSize = new Size(Draw.SI(390), Draw.SI(136));
                form.BackColor = p.WindowBg;
                form.ForeColor = p.TextPrimary;

                var lbl = new Label
                {
                    Text = prompt,
                    Left = Draw.SI(14),
                    Top = Draw.SI(14),
                    Width = Draw.SI(360),
                    AutoSize = true,
                    ForeColor = p.TextPrimary,
                    Font = Typography.Get(9.5f, Typography.Weight.Semibold)
                };
                var tb = new TextBox
                {
                    Left = Draw.SI(14),
                    Top = Draw.SI(44),
                    Width = Draw.SI(360),
                    BackColor = p.ControlFill,
                    ForeColor = p.TextPrimary,
                    Font = Typography.Get(10f, Typography.Weight.Regular)
                };
                var ok = new FluentButton
                {
                    Text = I18n.T("Add Target"),
                    DialogResult = DialogResult.OK,
                    Left = Draw.SI(196),
                    Top = Draw.SI(88),
                    Width = Draw.SI(92),
                    Height = Draw.SI(32)
                };
                var cancel = new FluentButton
                {
                    Text = I18n.T("Cancel"),
                    DialogResult = DialogResult.Cancel,
                    Left = Draw.SI(294),
                    Top = Draw.SI(88),
                    Width = Draw.SI(80),
                    Height = Draw.SI(32)
                };

                ok.ApplyTheme(p);
                cancel.ApplyTheme(p);

                form.Controls.AddRange(new Control[] { lbl, tb, ok, cancel });
                form.AcceptButton = ok;
                form.CancelButton = cancel;

                return form.ShowDialog(this) == DialogResult.OK ? tb.Text : null;
            }
        }

        void SaveDraftSettings()
        {
            try
            {
                var opts = OptionsHelper.CurrentOptions;
                if (opts == null) return;

                opts.BlockedExtensions = _extRules.Where(r => r.DesiredBlocked).Select(r => r.Name).ToList();
                opts.BlockedInterpreters = _intRules.Where(r => r.DesiredBlocked).Select(r => r.Name).ToList();
                opts.BlockedLOLBins = _lolRules.Where(r => r.DesiredBlocked).Select(r => r.Name).ToList();
                opts.BlockExtensionAction = _actionSelect.SelectedItem != null ? _actionSelect.SelectedItem.ToString() : "OpenWithNotepad";

                OptionsHelper.SaveSettings();
            }
            catch (Exception ex)
            {
                Logger.LogError("ExecutionControlPanel.SaveDraftSettings", ex.Message, ex.StackTrace);
            }
        }

        void ApplyBlocks()
        {
            if (_intRules.Any(r => r.DesiredBlocked && string.Equals(r.Name, "cmd.exe", StringComparison.OrdinalIgnoreCase)))
            {
                if (FluentMessageBox.Show(this,
                    "Blocking cmd.exe can disrupt Windows administration and batch scripts.\n\nAre you sure you want to continue?",
                    "Confirm Blocking cmd.exe", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                {
                    return;
                }
            }

            bool hkcuOnly = _hkcuMode.Checked;
            string action = _actionSelect.SelectedItem != null ? _actionSelect.SelectedItem.ToString() : "OpenWithNotepad";

            foreach (var r in _extRules)
            {
                if (r.DesiredBlocked)
                    Utilities.BlockFileExtension(r.Name, action, hkcuOnly);
                else if (r.LiveBlocked)
                    Utilities.UnblockFileExtension(r.Name, hkcuOnly);
            }

            foreach (var r in _intRules)
            {
                if (r.DesiredBlocked)
                    Utilities.BlockInterpreter(r.Name);
                else if (r.LiveBlocked)
                    Utilities.UnblockInterpreter(r.Name);
            }

            foreach (var r in _lolRules)
            {
                if (r.DesiredBlocked)
                    Utilities.BlockInterpreter(r.Name);
                else if (r.LiveBlocked)
                    Utilities.UnblockInterpreter(r.Name);
            }

            _appliedAction = action;
            SaveDraftSettings();
            RefreshAllTablesLiveStatus();

            // Verify against live re-probe, never claim success blindly:
            // extension association can be overridden by per-user
            // UserChoice, and IFEO writes can fail without admin.
            int mismatches = _extRules.Count(r => r.DesiredBlocked != r.LiveBlocked)
                + _intRules.Count(r => r.DesiredBlocked != r.LiveBlocked)
                + _lolRules.Count(r => r.DesiredBlocked != r.LiveBlocked);
            if (mismatches == 0)
                FluentMessageBox.Show(this,
                    "Execution Control applied and verified by re-reading the registry.\n\n" +
                    "Note: file-extension rules change the double-click association only; " +
                    "running a script via its interpreter (e.g. python file.py) is not blocked by association. " +
                    "Interpreter/LOLBin IFEO blocks are the stronger control.",
                    "Execution Control", MessageBoxButtons.OK, MessageBoxIcon.Information);
            else
                FluentMessageBox.Show(this,
                    mismatches + " rule(s) did NOT verify after Apply (desired != live). " +
                    "Common causes: a per-user UserChoice association overrides the extension redirect, " +
                    "or IFEO/Classes writes need administrator rights. Rows still showing PENDING are not enforced.",
                    "Execution Control - not fully applied", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        void ResetToDefaults()
        {
            if (FluentMessageBox.Show(this,
                "Reset all Execution Control policies and unblock every listed extension, interpreter, and LOLBin?",
                "Reset & Unblock All", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }

            bool hkcuOnly = _hkcuMode.Checked;

            foreach (var r in _extRules)
            {
                Utilities.UnblockFileExtension(r.Name, hkcuOnly);
                r.DesiredBlocked = false;
            }
            foreach (var r in _intRules)
            {
                Utilities.UnblockInterpreter(r.Name);
                r.DesiredBlocked = false;
            }
            foreach (var r in _lolRules)
            {
                Utilities.UnblockInterpreter(r.Name);
                r.DesiredBlocked = false;
            }

            _suppressEvents = true;
            _actionSelect.SelectedIndex = 0;
            _hkcuMode.Checked = false;
            _suppressEvents = false;

            _appliedAction = "OpenWithNotepad";
            SaveDraftSettings();
            RefreshAllTablesLiveStatus();
        }

        void ExportSettings()
        {
            try
            {
                var data = new ImportData
                {
                    Extensions = _extRules.Where(r => r.DesiredBlocked).Select(r => r.Name).ToList(),
                    Interpreters = _intRules.Where(r => r.DesiredBlocked).Select(r => r.Name).ToList(),
                    LOLBins = _lolRules.Where(r => r.DesiredBlocked).Select(r => r.Name).ToList(),
                    Action = _actionSelect.SelectedItem != null ? _actionSelect.SelectedItem.ToString() : "OpenWithNotepad"
                };

                string json = JsonConvert.SerializeObject(data, Formatting.Indented);

                using (var sfd = new SaveFileDialog
                {
                    Filter = "JSON Files (*.json)|*.json",
                    FileName = "ExecutionControl_Settings.json",
                    Title = "Export Execution Control Settings"
                })
                {
                    if (sfd.ShowDialog(this) == DialogResult.OK)
                    {
                        File.WriteAllText(sfd.FileName, json);
                        FluentMessageBox.Show(this, "Execution Control configuration exported.", "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("ExecutionControlPanel.ExportSettings", ex.Message, ex.StackTrace);
                FluentMessageBox.Show(this, "Export failed: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void ImportSettings()
        {
            try
            {
                using (var ofd = new OpenFileDialog
                {
                    Filter = "JSON Files (*.json)|*.json",
                    Title = "Import Execution Control Settings"
                })
                {
                    if (ofd.ShowDialog(this) == DialogResult.OK)
                    {
                        string json = File.ReadAllText(ofd.FileName);
                        var data = JsonConvert.DeserializeObject<ImportData>(json);
                        if (data != null)
                        {
                            MergeSavedList(_extRules, data.Extensions, "Custom File Extension");
                            MergeSavedList(_intRules, data.Interpreters, "Custom Interpreter");
                            MergeSavedList(_lolRules, data.LOLBins, "Custom Binary");

                            if (!string.IsNullOrEmpty(data.Action) && _actionSelect.Items.Contains(data.Action))
                            {
                                _suppressEvents = true;
                                _actionSelect.SelectedItem = data.Action;
                                _suppressEvents = false;
                            }

                            SaveDraftSettings();
                            RefreshAllTablesLiveStatus();
                            FluentMessageBox.Show(this, "Settings imported. Review pending changes and click Apply Changes to enforce.", "Import", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("ExecutionControlPanel.ImportSettings", ex.Message, ex.StackTrace);
                FluentMessageBox.Show(this, "Import failed: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        sealed class ImportData {
            public List<string> Extensions { get; set; }
            public List<string> Interpreters { get; set; }
            public List<string> LOLBins { get; set; }
            public string Action { get; set; }
        }

        // App Install Control (1.1) is a sub-tab of this Security
        // workspace: install policy beside execution policy, no new
        // top-level tab. MainForm owns the lazy placeholder page.
        internal void AddAppInstallTab(TabPage page)
        {
            if (page == null || _categoryTabs == null ||
                _appInstallTab != null) return;
            _appInstallTab = page;
            _categoryTabs.TabPages.Add(page);
        }

        internal void ShowAppInstallTab()
        {
            if (_categoryTabs != null && _appInstallTab != null &&
                _categoryTabs.TabPages.Contains(_appInstallTab))
                _categoryTabs.SelectedTab = _appInstallTab;
        }

        // The rule toolbar, registry inspector and apply bar belong
        // to the three rule categories only; on the App Install tab
        // their rows collapse so the panel gets the full height.
        void UpdateAppInstallChrome()
        {
            if (_root == null || _categoryTabs == null) return;
            bool appInstall = _appInstallTab != null &&
                _categoryTabs.SelectedTab == _appInstallTab;
            _topToolbar.Visible = !appInstall;
            _inspectorCard.Visible = !appInstall;
            _bottomBar.Visible = !appInstall;
            _root.RowStyles[0] = appInstall
                ? new RowStyle(SizeType.Absolute, 0)
                : new RowStyle(SizeType.AutoSize);
            _root.RowStyles[2] = appInstall
                ? new RowStyle(SizeType.Absolute, 0)
                : new RowStyle(SizeType.Absolute, Draw.SI(186));
            _root.RowStyles[3] = appInstall
                ? new RowStyle(SizeType.Absolute, 0)
                : new RowStyle(SizeType.AutoSize);
        }

        public void ApplyTheme(Palette palette)
        {
            BackColor = palette.WindowBg;
            ForeColor = palette.TextPrimary;

            _topToolbar.BackColor = palette.Layer1;
            _filterLabel.ForeColor = palette.TextPrimary;
            _filterBox.BackColor = palette.InputFill;
            _filterBox.ForeColor = palette.TextPrimary;
            _summaryBadgeLabel.ForeColor = palette.AccentText;

            _actionLabel.ForeColor = palette.TextPrimary;
            _actionSelect.ApplyTheme(palette);
            _hkcuMode.ForeColor = palette.TextSecondary;

            _categoryTabs.ApplyTheme(palette);
            foreach (TabPage tp in new[] { _extTab, _intTab, _lolTab, _appInstallTab })
            {
                if (tp == null) continue;
                tp.BackColor = palette.WindowBg;
                tp.ForeColor = palette.TextPrimary;
            }

            foreach (var lv in new[] { _extTable, _intTable, _lolTable })
            {
                lv.BackColor = palette.Layer1;
                lv.ForeColor = palette.TextPrimary;
                ThemeManager.ThemeScrollbars(lv);
                lv.Invalidate();
            }

            _inspectorCard.BackColor = palette.Layer1;
            _previewLabel.ForeColor = palette.TextPrimary;
            _previewBox.BackColor = palette.Layer1;
            _previewBox.ForeColor = palette.TextPrimary;

            foreach (var btn in new[] { _addCustomBtn, _refreshBtn, _applyBtn, _resetBtn, _importBtn, _exportBtn })
            {
                btn.ApplyTheme(palette);
            }

            UpdateInspectorForCurrentSelection();
            Invalidate();
        }
    }
}
