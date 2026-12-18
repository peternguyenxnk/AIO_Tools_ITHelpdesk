using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;
using Newtonsoft.Json;

namespace Optimizer {
    /// <summary>
    /// Execution Control Panel - User-customizable script/interpreter/LOLBin blocking
    /// </summary>
    public sealed class ExecutionControlPanel : UserControl, IThemeable {
        TabControl _categoryTabs;
        MoonCheckList _extensionsList;
        MoonCheckList _interpretersList;
        MoonCheckList _lolbinsList;
        MoonSelect _actionSelect;
        CheckBox _hkcuMode;
        FluentButton _addExtBtn, _addIntBtn, _addLolBtn;
        FluentButton _applyBtn, _resetBtn, _importBtn, _exportBtn;
        Label _actionLabel, _previewLabel;
        TextBox _previewBox;

        readonly List<string> _extensionSuggestions = new List<string> {
            ".ps1", ".psm1", ".psd1", ".vbs", ".vbe", ".js", ".jse", ".bat", ".cmd", ".wsf", ".wsh", ".hta", ".scr", ".reg", ".inf"
        };
        readonly List<string> _interpreterSuggestions = new List<string> {
            "powershell.exe", "pwsh.exe", "cmd.exe", "wscript.exe", "cscript.exe", "mshta.exe", "rundll32.exe", "regsvr32.exe"
        };
        readonly List<string> _lolbinSuggestions = new List<string> {
            "certutil.exe", "bitsadmin.exe", "msbuild.exe", "installutil.exe", "reg.exe", "schtasks.exe", "wmic.exe", "rundll32.exe", "regsvr32.exe"
        };

        public ExecutionControlPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            BackColor = Color.Transparent;

            InitializeComponents();
            LoadSettings();
            ApplyTheme(ThemeManager.Current);
        }

        void InitializeComponents()
        {
            var mainLayout = new TableLayoutPanel {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(Draw.SI(16), Draw.SI(8), Draw.SI(16), Draw.SI(8))
            };
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Draw.SI(180)));
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Controls.Add(mainLayout);

            _categoryTabs = new TabControl {
                Dock = DockStyle.Fill,
                Alignment = TabAlignment.Left,
                Multiline = false,
                SizeMode = TabSizeMode.Fixed,
                ItemSize = new Size(Draw.SI(160), Draw.SI(48)),
                Font = Typography.Get(10F, Typography.Weight.Semibold),
                Padding = new Point(Draw.SI(8), Draw.SI(4))
            };
            _categoryTabs.TabPages.AddRange(new[] {
                CreateCategoryTab("📁 Extensions", "Block file extensions (.ps1, .vbs, etc.)"),
                CreateCategoryTab("🖥️ Interpreters", "Block interpreters (powershell, cmd, etc.)"),
                CreateCategoryTab("⚡ LOLBins", "Block Living-Off-the-Land binaries")
            });
            _categoryTabs.SelectedIndexChanged += (s, e) => UpdateContentPanel();
            mainLayout.Controls.Add(_categoryTabs, 0, 0);

            var contentPanel = new Panel {
                Dock = DockStyle.Fill,
                Padding = new Padding(Draw.SI(16), Draw.SI(8), Draw.SI(8), Draw.SI(8))
            };
            mainLayout.Controls.Add(contentPanel, 1, 0);

            _extensionsList = CreateCheckList("extensions");
            _interpretersList = CreateCheckList("interpreters");
            _lolbinsList = CreateCheckList("lolbins");

            _addExtBtn = CreateAddButton("Add Extension...", () => AddCustomItem(_extensionsList, "Extension (e.g. .xyz):"));
            _addIntBtn = CreateAddButton("Add Interpreter...", () => AddCustomItem(_interpretersList, "Interpreter (e.g. myapp.exe):"));
            _addLolBtn = CreateAddButton("Add LOLBin...", () => AddCustomItem(_lolbinsList, "LOLBin (e.g. custom.exe):"));

            var actionPanel = new FlowLayoutPanel {
                Dock = DockStyle.Top,
                Height = Draw.SI(56),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, Draw.SI(12), 0, Draw.SI(4))
            };
            _actionLabel = new Label {
                Text = "Block Action:",
                AutoSize = true,
                Font = Typography.Get(10F, Typography.Weight.Semibold),
                Margin = new Padding(0, Draw.SI(12), Draw.SI(16), 0)
            };
            actionPanel.Controls.Add(_actionLabel);

            _actionSelect = new MoonSelect {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = Draw.SI(220),
                Margin = new Padding(0, Draw.SI(8), 0, 0)
            };
            _actionSelect.Items.AddRange(new object[] { "OpenWithNotepad", "DenyExecute", "OpenWithBlocker" });
            _actionSelect.SelectedIndexChanged += (s, e) => SaveSettings();
            actionPanel.Controls.Add(_actionSelect);

            _hkcuMode = new CheckBox {
                Text = "Test Mode (HKCU only - safer for testing)",
                AutoSize = true,
                Dock = DockStyle.Top,
                Font = Typography.Get(9F, Typography.Weight.Regular),
                Padding = new Padding(0, Draw.SI(8), 0, Draw.SI(8)),
                Checked = false,
                ForeColor = ThemeManager.Current.TextSecondary
            };
            _hkcuMode.CheckedChanged += (s, e) => UpdatePreview();

            var btnPanel = new FlowLayoutPanel {
                Dock = DockStyle.Bottom,
                Height = Draw.SI(64),
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, Draw.SI(16), 0, 0)
            };
            _applyBtn = CreateActionButton("Apply Changes", ThemeManager.Current.Accent, () => ApplyBlocks());
            _resetBtn = CreateActionButton("Reset All", Color.FromArgb(200, 60, 60), () => ResetToDefaults());
            _importBtn = CreateActionButton("Import JSON", ThemeManager.Current.Accent, () => ImportSettings());
            _exportBtn = CreateActionButton("Export JSON", ThemeManager.Current.Accent, () => ExportSettings());
            btnPanel.Controls.AddRange(new Control[] { _applyBtn, _resetBtn, _importBtn, _exportBtn });

            var previewPanel = new Panel {
                Dock = DockStyle.Bottom,
                Height = Draw.SI(140),
                Padding = new Padding(0, Draw.SI(12), 0, 0)
            };
            _previewLabel = new Label {
                Text = "Current File Association / IFEO Preview:",
                AutoSize = true,
                Font = Typography.Get(9F, Typography.Weight.Semibold),
                Dock = DockStyle.Top,
                ForeColor = ThemeManager.Current.TextSecondary
            };
            _previewBox = new TextBox {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Font = new Font("Consolas", 8.5f, FontStyle.Regular),
                BackColor = ThemeManager.Current.ControlFill,
                ForeColor = ThemeManager.Current.TextSecondary,
                BorderStyle = BorderStyle.FixedSingle
            };
            previewPanel.Controls.Add(_previewBox);
            previewPanel.Controls.Add(_previewLabel);

            contentPanel.Controls.AddRange(new Control[] {
                _extensionsList, _addExtBtn,
                _interpretersList, _addIntBtn,
                _lolbinsList, _addLolBtn,
                _hkcuMode, actionPanel,
                previewPanel, btnPanel
            });

            UpdateContentPanel();
        }

        TabPage CreateCategoryTab(string name, string tooltip)
        {
            return new TabPage(name) {
                ToolTipText = tooltip,
                UseVisualStyleBackColor = true
            };
        }

        MoonCheckList CreateCheckList(string name)
        {
            var list = new MoonCheckList {
                Dock = DockStyle.Fill,
                CheckOnClick = true,
                Font = Typography.Get(10F, Typography.Weight.Regular),
                EmptyText = $"No {name} configured.\nUse \"Add {name.TrimEnd('s')}...\" to add items.",
                IntegralHeight = false,
                Visible = false,
                BackColor = ThemeManager.Current.ControlFill,
                ForeColor = ThemeManager.Current.TextPrimary
            };
            list.ItemCheck += (s, e) => BeginInvoke(new Action(() => SaveSettings()));
            list.SelectedIndexChanged += (s, e) => UpdatePreview();
            return list;
        }

        FluentButton CreateAddButton(string text, Action onClick)
        {
            var btn = new FluentButton {
                Text = text,
                Dock = DockStyle.Bottom,
                Height = Draw.SI(38),
                Margin = new Padding(0, Draw.SI(8), 0, 0),
                Visible = false
            };
            btn.Click += (s, e) => onClick();
            return btn;
        }

        FluentButton CreateActionButton(string text, Color backColor, Action onClick)
        {
            var btn = new FluentButton {
                Text = text,
                BackColor = backColor,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Height = Draw.SI(36),
                Width = Draw.SI(130),
                Margin = new Padding(Draw.SI(8), 0, 0, 0)
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += (s, e) => onClick();
            return btn;
        }

        void UpdateContentPanel()
        {
            bool isExt = _categoryTabs.SelectedIndex == 0;
            bool isInt = _categoryTabs.SelectedIndex == 1;
            bool isLol = _categoryTabs.SelectedIndex == 2;

            _extensionsList.Visible = isExt; _addExtBtn.Visible = isExt;
            _interpretersList.Visible = isInt; _addIntBtn.Visible = isInt;
            _lolbinsList.Visible = isLol; _addLolBtn.Visible = isLol;
            _actionSelect.Visible = isExt;
            if (_actionSelect.Parent != null) _actionSelect.Parent.Visible = isExt;
            _hkcuMode.Visible = isExt;

            UpdatePreview();
        }

        void UpdatePreview()
        {
            var list = GetCurrentList();
            if (list == null || list.SelectedIndex < 0)
            {
                _previewBox.Text = "Select an item to see its current file association / IFEO status.";
                return;
            }

            string item = list.Items[list.SelectedIndex].ToString();
            _previewBox.Text = _categoryTabs.SelectedIndex == 0
                ? GetExtensionPreview(item)
                : GetIFEOPreview(item);
        }

        string GetExtensionPreview(string extension)
        {
            try
            {
                if (!extension.StartsWith(".")) extension = "." + extension;
                extension = extension.ToLowerInvariant();
                bool hkcuOnly = _hkcuMode.Checked;

                RegistryKey root = hkcuOnly
                    ? Registry.CurrentUser.OpenSubKey(@"Software\Classes", false)
                    : Registry.ClassesRoot;

                if (root == null) return $"Registry hive unavailable for {extension}";

                try
                {
                    using (var key = root.OpenSubKey(extension))
                    {
                        if (key == null) return $"No file association found for {extension} ({(hkcuOnly ? "HKCU" : "HKCR")})";

                        string progId = key.GetValue("", "") as string ?? "(none)";
                        string original = key.GetValue("Optimizer_OriginalProgId", "") as string;

                        string result = $"Scope: {(hkcuOnly ? "HKCU\\Software\\Classes" : "HKCR")}\r\n";
                        result += $"Extension: {extension}\r\n";
                        result += $"Current ProgID: {progId}\r\n";
                        if (!string.IsNullOrEmpty(original)) result += $"Original (backup): {original}\r\n";

                        using (var cmdKey = root.OpenSubKey($@"{progId}\shell\open\command"))
                        {
                            if (cmdKey != null)
                            {
                                string cmd = cmdKey.GetValue("", "") as string ?? "(none)";
                                result += $"Open Command: {cmd}\r\n";
                            }
                        }

                        if (progId.StartsWith("OptimizerBlocked_", StringComparison.OrdinalIgnoreCase))
                        {
                            result += "\r\nCURRENTLY BLOCKED BY OPTIMIZER";
                        }

                        return result;
                    }
                }
                finally
                {
                    if (hkcuOnly) root.Dispose();
                }
            }
            catch (Exception ex)
            {
                return $"Error reading registry: {ex.Message}";
            }
        }

        string GetIFEOPreview(string exeName)
        {
            try
            {
                string path = $@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\{exeName}";
                using (var key = Registry.LocalMachine.OpenSubKey(path))
                {
                    if (key == null) return $"No IFEO debugger set for {exeName}";

                    string debugger = key.GetValue("Debugger", "") as string ?? "(none)";
                    string result = $"Executable: {exeName}\r\n";
                    result += $"IFEO Debugger: {debugger}\r\n";

                    if (debugger.IndexOf("taskkill", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        result += "\r\nCURRENTLY BLOCKED BY OPTIMIZER (IFEO -> taskkill)";
                    }

                    return result;
                }
            }
            catch (Exception ex)
            {
                return $"Error reading registry: {ex.Message}";
            }
        }

        void AddCustomItem(MoonCheckList list, string prompt)
        {
            string input = PromptInput(prompt, "Add Custom Item");
            if (string.IsNullOrWhiteSpace(input)) return;

            string item = input.Trim();
            if (list == _extensionsList && !item.StartsWith(".")) item = "." + item;
            item = item.ToLowerInvariant();

            if (list.Items.Cast<string>().Any(x => x.Equals(item, StringComparison.OrdinalIgnoreCase)))
            {
                FluentMessageBox.Show(this, $"'{item}' already exists in the list.", "Duplicate", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int idx = list.Items.Add(item, true);
            list.SelectedIndex = idx;
            SaveSettings();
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
                form.ClientSize = new Size(Draw.SI(360), Draw.SI(130));
                form.BackColor = p.WindowBg;
                form.ForeColor = p.TextPrimary;

                var lbl = new Label {
                    Text = prompt,
                    Left = Draw.SI(14),
                    Top = Draw.SI(14),
                    Width = Draw.SI(330),
                    AutoSize = true,
                    ForeColor = p.TextPrimary,
                    Font = Typography.Get(9.5f, Typography.Weight.Regular)
                };
                var tb = new TextBox {
                    Left = Draw.SI(14),
                    Top = Draw.SI(42),
                    Width = Draw.SI(330),
                    BackColor = p.ControlFill,
                    ForeColor = p.TextPrimary,
                    Font = Typography.Get(9.5f, Typography.Weight.Regular)
                };
                var ok = new FluentButton {
                    Text = "OK",
                    DialogResult = DialogResult.OK,
                    Left = Draw.SI(176),
                    Top = Draw.SI(82),
                    Width = Draw.SI(80),
                    Height = Draw.SI(32)
                };
                var cancel = new FluentButton {
                    Text = "Cancel",
                    DialogResult = DialogResult.Cancel,
                    Left = Draw.SI(264),
                    Top = Draw.SI(82),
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

        MoonCheckList GetCurrentList()
        {
            switch (_categoryTabs.SelectedIndex)
            {
                case 0: return _extensionsList;
                case 1: return _interpretersList;
                case 2: return _lolbinsList;
                default: return null;
            }
        }

        void SaveSettings()
        {
            try
            {
                var opts = OptionsHelper.CurrentOptions;
                if (opts == null) return;

                opts.BlockedExtensions = _extensionsList.Items.Cast<string>().Where((_, i) => _extensionsList.GetItemChecked(i)).ToList();
                opts.BlockedInterpreters = _interpretersList.Items.Cast<string>().Where((_, i) => _interpretersList.GetItemChecked(i)).ToList();
                opts.BlockedLOLBins = _lolbinsList.Items.Cast<string>().Where((_, i) => _lolbinsList.GetItemChecked(i)).ToList();
                opts.BlockExtensionAction = _actionSelect.SelectedItem != null ? _actionSelect.SelectedItem.ToString() : "OpenWithNotepad";

                OptionsHelper.SaveSettings();
            }
            catch (Exception ex)
            {
                Logger.LogError("ExecutionControlPanel.SaveSettings", ex.Message, ex.StackTrace);
            }
        }

        void LoadSettings()
        {
            try
            {
                var opts = OptionsHelper.CurrentOptions;
                if (opts == null) return;

                LoadList(_extensionsList, _extensionSuggestions, opts.BlockedExtensions);
                LoadList(_interpretersList, _interpreterSuggestions, opts.BlockedInterpreters);
                LoadList(_lolbinsList, _lolbinSuggestions, opts.BlockedLOLBins);

                string action = string.IsNullOrEmpty(opts.BlockExtensionAction) ? "OpenWithNotepad" : opts.BlockExtensionAction;
                if (_actionSelect.Items.Contains(action))
                    _actionSelect.SelectedItem = action;
                else
                    _actionSelect.SelectedIndex = 0;

                _hkcuMode.Checked = false;
            }
            catch (Exception ex)
            {
                Logger.LogError("ExecutionControlPanel.LoadSettings", ex.Message, ex.StackTrace);
            }
        }

        void LoadList(MoonCheckList list, List<string> suggestions, List<string> userSelected)
        {
            list.BeginUpdate();
            list.Items.Clear();

            foreach (string s in suggestions)
            {
                bool checkedState = userSelected != null && userSelected.Contains(s, StringComparer.OrdinalIgnoreCase);
                list.Items.Add(s, checkedState);
            }

            if (userSelected != null)
            {
                foreach (string u in userSelected)
                {
                    if (!suggestions.Contains(u, StringComparer.OrdinalIgnoreCase) &&
                        !list.Items.Cast<string>().Any(x => x.Equals(u, StringComparison.OrdinalIgnoreCase)))
                    {
                        list.Items.Add(u, true);
                    }
                }
            }

            list.EndUpdate();
        }

        void ApplyBlocks()
        {
            SaveSettings();

            var checkedInterpreters = _interpretersList.Items.Cast<string>().Where((_, i) => _interpretersList.GetItemChecked(i)).ToList();
            if (checkedInterpreters.Any(x => x.Equals("cmd.exe", StringComparison.OrdinalIgnoreCase)))
            {
                if (FluentMessageBox.Show(this,
                    "Blocking cmd.exe can disrupt Windows administration and batch scripts.\n\nAre you sure you want to continue?",
                    "Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                {
                    return;
                }
            }

            bool hkcuOnly = _hkcuMode.Checked;
            string action = _actionSelect.SelectedItem != null ? _actionSelect.SelectedItem.ToString() : "OpenWithNotepad";

            for (int i = 0; i < _extensionsList.Items.Count; i++)
            {
                string ext = _extensionsList.Items[i].ToString();
                if (_extensionsList.GetItemChecked(i))
                    Utilities.BlockFileExtension(ext, action, hkcuOnly);
                else
                    Utilities.UnblockFileExtension(ext, hkcuOnly);
            }

            for (int i = 0; i < _interpretersList.Items.Count; i++)
            {
                string exe = _interpretersList.Items[i].ToString();
                if (_interpretersList.GetItemChecked(i))
                    Utilities.BlockInterpreter(exe);
                else
                    Utilities.UnblockInterpreter(exe);
            }

            for (int i = 0; i < _lolbinsList.Items.Count; i++)
            {
                string exe = _lolbinsList.Items[i].ToString();
                if (_lolbinsList.GetItemChecked(i))
                    Utilities.BlockInterpreter(exe);
                else
                    Utilities.UnblockInterpreter(exe);
            }

            UpdatePreview();
            FluentMessageBox.Show(this, "Execution Control policy applied.", "Execution Control", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void ResetToDefaults()
        {
            if (FluentMessageBox.Show(this,
                "Reset all Execution Control settings to defaults?\n\nThis will:\n- Uncheck all suggestions\n- Reset action to \"OpenWithNotepad\"\n- Disable Test Mode\n- Unblock all listed items",
                "Reset to Defaults", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
            {
                bool hkcuOnly = _hkcuMode.Checked;

                foreach (string ext in _extensionsList.Items.Cast<string>())
                {
                    Utilities.UnblockFileExtension(ext, hkcuOnly);
                }
                foreach (string intp in _interpretersList.Items.Cast<string>())
                {
                    Utilities.UnblockInterpreter(intp);
                }
                foreach (string lol in _lolbinsList.Items.Cast<string>())
                {
                    Utilities.UnblockInterpreter(lol);
                }

                foreach (var list in new[] { _extensionsList, _interpretersList, _lolbinsList })
                {
                    for (int i = 0; i < list.Items.Count; i++) list.SetItemChecked(i, false);
                }
                _actionSelect.SelectedIndex = 0;
                _hkcuMode.Checked = false;

                SaveSettings();
                UpdatePreview();
            }
        }

        void ExportSettings()
        {
            try
            {
                var data = new ImportData {
                    Extensions = _extensionsList.Items.Cast<string>().Where((_, i) => _extensionsList.GetItemChecked(i)).ToList(),
                    Interpreters = _interpretersList.Items.Cast<string>().Where((_, i) => _interpretersList.GetItemChecked(i)).ToList(),
                    LOLBins = _lolbinsList.Items.Cast<string>().Where((_, i) => _lolbinsList.GetItemChecked(i)).ToList(),
                    Action = _actionSelect.SelectedItem != null ? _actionSelect.SelectedItem.ToString() : "OpenWithNotepad"
                };

                string json = JsonConvert.SerializeObject(data, Formatting.Indented);

                using (var sfd = new SaveFileDialog {
                    Filter = "JSON Files (*.json)|*.json",
                    FileName = "ExecutionControl_Settings.json",
                    Title = "Export Execution Control Settings"
                })
                {
                    if (sfd.ShowDialog(this) == DialogResult.OK)
                    {
                        File.WriteAllText(sfd.FileName, json);
                        FluentMessageBox.Show(this, "Settings exported successfully!", "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("ExecutionControlPanel.ExportSettings", ex.Message, ex.StackTrace);
                FluentMessageBox.Show(this, $"Export failed: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void ImportSettings()
        {
            try
            {
                using (var ofd = new OpenFileDialog {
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
                            ApplyList(_extensionsList, data.Extensions);
                            ApplyList(_interpretersList, data.Interpreters);
                            ApplyList(_lolbinsList, data.LOLBins);

                            if (!string.IsNullOrEmpty(data.Action) && _actionSelect.Items.Contains(data.Action))
                            {
                                _actionSelect.SelectedItem = data.Action;
                            }

                            SaveSettings();
                            UpdatePreview();
                            FluentMessageBox.Show(this, "Settings imported successfully! Click Apply to enforce.", "Import", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("ExecutionControlPanel.ImportSettings", ex.Message, ex.StackTrace);
                FluentMessageBox.Show(this, $"Import failed: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void ApplyList(MoonCheckList list, List<string> items)
        {
            if (items == null) return;
            list.BeginUpdate();
            foreach (string item in items)
            {
                if (string.IsNullOrWhiteSpace(item)) continue;
                int idx = list.Items.IndexOf(item);
                if (idx >= 0) list.SetItemChecked(idx, true);
                else list.Items.Add(item, true);
            }
            list.EndUpdate();
        }

        sealed class ImportData {
            public List<string> Extensions { get; set; }
            public List<string> Interpreters { get; set; }
            public List<string> LOLBins { get; set; }
            public string Action { get; set; }
        }

        public void ApplyTheme(Palette palette)
        {
            BackColor = palette.WindowBg;
            ForeColor = palette.TextPrimary;

            foreach (var list in new[] { _extensionsList, _interpretersList, _lolbinsList })
            {
                list.ApplyTheme(palette);
            }
            _actionSelect.ApplyTheme(palette);

            _actionLabel.ForeColor = palette.TextPrimary;
            _hkcuMode.ForeColor = palette.TextPrimary;
            _previewLabel.ForeColor = palette.TextPrimary;
            _previewBox.BackColor = palette.ControlFill;
            _previewBox.ForeColor = palette.TextSecondary;

            _addExtBtn.ApplyTheme(palette);
            _addIntBtn.ApplyTheme(palette);
            _addLolBtn.ApplyTheme(palette);
            _applyBtn.ApplyTheme(palette);
            _resetBtn.ApplyTheme(palette);
            _importBtn.ApplyTheme(palette);
            _exportBtn.ApplyTheme(palette);

            Invalidate();
        }
    }
}
