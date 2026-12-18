using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// YaraScannerPanel — Security / Threat Triage category.
    /// Tab 1: choose scan targets (folder, Downloads/Temp, Startup, running process).
    /// Tab 2: engine + rules\*.yar management (locate, import, validate).
    /// Tab 3: findings, hashes, and ISO/IEC 27001 report export/attachment.
    /// UI only: process execution and parsing live in YaraScannerHelper.
    /// </summary>
    public sealed class YaraScannerPanel : UserControl, IThemeable {
        MoonTabs _tabs;
        TabPage _tabScan, _tabRules, _tabFindings;

        // Scan tab
        TextBox _targetPathBox;
        CheckBox _recursiveChk;
        NumericUpDown _timeoutNum, _maxSizeNum;
        FluentButton _scanBtn, _cancelBtn;
        PanelUi.BufferedListView _lvProcesses;
        TextBox _scanLog;
        Label _scanStatus;

        // Rules & engine tab
        TextBox _enginePathBox;
        Label _engineStatus;
        PanelUi.BufferedListView _lvRules;
        TextBox _rulesLog;

        // Findings tab
        PanelUi.BufferedListView _lvFindings;
        Label _findingsStatus;

        string _enginePath;
        CancellationTokenSource _scanCancellation;
        YaraScannerHelper.ScanResult _lastResult;

        public YaraScannerPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            BuildUi();
            ApplyTheme(ThemeManager.Current);
            RefreshEngine();
            RefreshRules();
            RefreshProcesses();
            // Async results that finish before the handle exists are dropped by PanelUi.Ui,
            // so refresh once the panel is actually shown.
            HandleCreated += (s, e) => { RefreshEngine(); RefreshProcesses(); };
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));
            _tabScan = BuildScanTab();
            _tabRules = BuildRulesTab();
            _tabFindings = BuildFindingsTab();
            _tabs = PanelUi.Tabs(_tabScan, _tabRules, _tabFindings);
            Controls.Add(_tabs);
        }

        // ------------------------------------------------------------------ tab 1: scan

        TabPage BuildScanTab()
        {
            TabPage page = new TabPage("1 · Scan Targets");
            TableLayoutPanel root = PanelUi.Rows(64, 76, 34, 0, 104);
            root.Controls.Add(PanelUi.Header(
                "SECURITY / THREAT TRIAGE",
                "YARA Malware & IOC Scanner",
                "Scan a suspicious folder, Downloads/Temp, Startup items or a running process with your rules\\*.yar rule pack."), 0, 0);

            TableLayoutPanel targetArea = PanelUi.Rows(38, 38);
            FlowLayoutPanel pathBar = PanelUi.Toolbar();
            _targetPathBox = new TextBox
            {
                Width = Draw.SI(430),
                Font = Typography.GetMono(9f, FontStyle.Regular),
                Margin = new Padding(0, Draw.SI(3), Draw.SI(8), Draw.SI(4))
            };
            pathBar.Controls.AddRange(new Control[]
            {
                PanelUi.Label("Folder / file", 9.5f, Typography.Weight.Regular, true),
                _targetPathBox,
                PanelUi.Button("Browse Folder…", 130, ButtonKind.Standard, BrowseTargetFolder),
                PanelUi.Button("Browse File…", 115, ButtonKind.Standard, BrowseTargetFile)
            });
            targetArea.Controls.Add(pathBar, 0, 0);

            FlowLayoutPanel presetBar = PanelUi.Toolbar();
            presetBar.Controls.AddRange(new Control[]
            {
                PanelUi.Label("Quick targets", 9.5f, Typography.Weight.Regular, true),
                PanelUi.Button("Downloads", 105, ButtonKind.Subtle,
                    () => SetTarget(YaraScannerHelper.DownloadsFolder)),
                PanelUi.Button("Temp", 80, ButtonKind.Subtle,
                    () => SetTarget(Path.GetTempPath())),
                PanelUi.Button("Startup folders", 135, ButtonKind.Subtle, ScanStartup),
                PanelUi.Button("Refresh Processes", 150, ButtonKind.Subtle, RefreshProcesses)
            });
            targetArea.Controls.Add(presetBar, 0, 1);
            root.Controls.Add(targetArea, 0, 1);

            FlowLayoutPanel optionsBar = PanelUi.Toolbar();
            _recursiveChk = PanelUi.Check("Recursive (include subfolders)", true);
            _timeoutNum = MakeNumeric(10, 3600, 300);
            _maxSizeNum = MakeNumeric(1, 2048, 256);
            _scanBtn = PanelUi.Button("Scan Selected Target", 175, ButtonKind.Primary, ScanSelectedTarget);
            _cancelBtn = PanelUi.Button("Cancel", 85, ButtonKind.Standard, CancelScan);
            _cancelBtn.Enabled = false;
            optionsBar.Controls.AddRange(new Control[]
            {
                _recursiveChk,
                PanelUi.Label("Timeout (s)", 9.5f, Typography.Weight.Regular, true), _timeoutNum,
                PanelUi.Label("Skip files > MB", 9.5f, Typography.Weight.Regular, true), _maxSizeNum,
                _scanBtn, _cancelBtn
            });
            root.Controls.Add(optionsBar, 0, 2);

            _lvProcesses = PanelUi.ListView(
                new[] { "PID", "Process", "Working Set", "Executable Path" },
                new[] { 80, 190, 120, 560 });
            _lvProcesses.DoubleClick += (s, e) => ScanSelectedProcess();
            root.Controls.Add(_lvProcesses, 0, 3);

            TableLayoutPanel logArea = PanelUi.Rows(76, 28);
            _scanLog = PanelUi.LogBox(
                "Select a folder/file above, or double-click a running process to scan its memory. " +
                "A YARA match is an indicator for investigation, not proof of compromise.");
            _scanStatus = PanelUi.Label("Ready.", 9f, Typography.Weight.Regular, true);
            logArea.Controls.Add(_scanLog, 0, 0);
            logArea.Controls.Add(_scanStatus, 0, 1);
            root.Controls.Add(logArea, 0, 4);

            page.Controls.Add(root);
            return page;
        }

        // ------------------------------------------------------------------ tab 2: rules & engine

        TabPage BuildRulesTab()
        {
            TabPage page = new TabPage("2 · Rules & Engine");
            TableLayoutPanel root = PanelUi.Rows(64, 76, 40, 0, 104);
            root.Controls.Add(PanelUi.Header(
                "SECURITY / THREAT TRIAGE",
                "YARA Engine & Rule Pack",
                "The official yara64.exe is never downloaded automatically — place it next to the app, in tools\\, or browse to it."), 0, 0);

            TableLayoutPanel engineArea = PanelUi.Rows(38, 38);
            FlowLayoutPanel engineBar = PanelUi.Toolbar();
            _enginePathBox = new TextBox
            {
                Width = Draw.SI(430),
                Font = Typography.GetMono(9f, FontStyle.Regular),
                Margin = new Padding(0, Draw.SI(3), Draw.SI(8), Draw.SI(4))
            };
            engineBar.Controls.AddRange(new Control[]
            {
                PanelUi.Label("yara64.exe", 9.5f, Typography.Weight.Regular, true),
                _enginePathBox,
                PanelUi.Button("Browse…", 95, ButtonKind.Standard, BrowseEngine),
                PanelUi.Button("Auto-Locate", 110, ButtonKind.Standard, RefreshEngine),
                PanelUi.Button("Official Downloads", 150, ButtonKind.Subtle,
                    () => OpenExternal(YaraScannerHelper.OfficialReleasesUrl))
            });
            engineArea.Controls.Add(engineBar, 0, 0);
            _engineStatus = PanelUi.Label("Checking for yara64.exe…", 9f, Typography.Weight.Regular, true);
            engineArea.Controls.Add(_engineStatus, 0, 1);
            root.Controls.Add(engineArea, 0, 1);

            FlowLayoutPanel rulesBar = PanelUi.Toolbar();
            rulesBar.Controls.AddRange(new Control[]
            {
                PanelUi.Button("Refresh Rules", 125, ButtonKind.Standard, RefreshRules),
                PanelUi.Button("Import Rule (.yar)…", 165, ButtonKind.Standard, ImportRule),
                PanelUi.Button("Validate Selected Rules", 185, ButtonKind.Primary, ValidateSelectedRules),
                PanelUi.Button("Open rules\\ Folder", 150, ButtonKind.Subtle, OpenRulesFolder),
                PanelUi.Label("Ticked rules are used for scanning.", 9f, Typography.Weight.Regular, true)
            });
            root.Controls.Add(rulesBar, 0, 2);

            _lvRules = PanelUi.ListView(
                new[] { "Use", "Rule File", "Category", "Size", "Modified" },
                new[] { 60, 300, 180, 100, 160 });
            _lvRules.CheckBoxes = true;
            root.Controls.Add(_lvRules, 0, 3);

            _rulesLog = PanelUi.LogBox(
                "Rules live in " + YaraScannerHelper.RulesDirectory + " (*.yar / *.yara, subfolders = categories). " +
                "Only import rules from sources you trust and verify their hashes; rule files are code-like input to the engine.");
            root.Controls.Add(_rulesLog, 0, 4);

            page.Controls.Add(root);
            return page;
        }

        // ------------------------------------------------------------------ tab 3: findings

        TabPage BuildFindingsTab()
        {
            TabPage page = new TabPage("3 · Findings & Report");
            TableLayoutPanel root = PanelUi.Rows(64, 40, 0, 28);
            root.Controls.Add(PanelUi.Header(
                "SECURITY / THREAT TRIAGE",
                "Findings & ISO/IEC 27001 Report",
                "Matches with SHA-256 hashes. Results attach automatically to the next ISO 27001 audit report you generate."), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Button("Export HTML Report…", 175, ButtonKind.Primary, ExportHtmlReport),
                PanelUi.Button("Copy SHA-256 of Selected", 205, ButtonKind.Standard, CopySelectedHash),
                PanelUi.Button("Open Matched Folder", 170, ButtonKind.Standard, OpenSelectedFolder)
            });
            root.Controls.Add(bar, 0, 1);

            _lvFindings = PanelUi.ListView(
                new[] { "Status", "Rule", "Matched Target", "SHA-256", "Size" },
                new[] { 90, 210, 420, 300, 100 });
            root.Controls.Add(_lvFindings, 0, 2);

            _findingsStatus = PanelUi.Label("No scan has run yet in this session.",
                9f, Typography.Weight.Regular, true);
            root.Controls.Add(_findingsStatus, 0, 3);

            page.Controls.Add(root);
            return page;
        }

        static NumericUpDown MakeNumeric(int min, int max, int value)
        {
            return new NumericUpDown
            {
                Minimum = min,
                Maximum = max,
                Value = value,
                Width = Draw.SI(76),
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(12), Draw.SI(4))
            };
        }

        // ------------------------------------------------------------------ engine & rules actions

        void RefreshEngine()
        {
            string preferred = _enginePathBox == null ? null : _enginePathBox.Text;
            _enginePath = YaraScannerHelper.LocateEngine(preferred);
            if (_enginePath == null)
            {
                _engineStatus.Text = "yara64.exe not found. Download the official release, then place yara64.exe " +
                                     "next to Optimizer.exe (or in tools\\) and press Auto-Locate.";
                return;
            }
            _enginePathBox.Text = _enginePath;
            string path = _enginePath;
            _engineStatus.Text = "Found: " + path + " — checking version…";
            Task.Run(() =>
            {
                string version = YaraScannerHelper.GetEngineVersion(path);
                PanelUi.Ui(this, () =>
                {
                    if (!IsDisposed)
                        _engineStatus.Text = "Engine ready: " + path +
                            (string.IsNullOrEmpty(version) ? string.Empty : " · " + version);
                });
            });
        }

        void BrowseEngine()
        {
            using (OpenFileDialog dialog = new OpenFileDialog
            {
                Filter = "YARA engine (yara64.exe;yara.exe)|yara64.exe;yara.exe|Executable (*.exe)|*.exe",
                Title = "Select the official yara64.exe"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                _enginePathBox.Text = dialog.FileName;
                RefreshEngine();
            }
        }

        void RefreshRules()
        {
            List<YaraScannerHelper.RuleFile> rules = YaraScannerHelper.ListRules();
            _lvRules.BeginUpdate();
            try
            {
                _lvRules.Items.Clear();
                foreach (YaraScannerHelper.RuleFile rule in rules)
                {
                    ListViewItem item = new ListViewItem(string.Empty) { Tag = rule, Checked = true };
                    item.SubItems.Add(rule.Name);
                    item.SubItems.Add(rule.Category);
                    item.SubItems.Add(PanelUi.FormatBytes(rule.SizeBytes));
                    item.SubItems.Add(rule.ModifiedLocal.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
                    _lvRules.Items.Add(item);
                }
            }
            finally { _lvRules.EndUpdate(); }

            if (rules.Count == 0)
                PanelUi.AppendLog(_rulesLog,
                    "No .yar rules found. Import a rule pack or copy .yar files into " +
                    YaraScannerHelper.RulesDirectory + ", then press Refresh Rules.");
            else
                PanelUi.AppendLog(_rulesLog, rules.Count + " rule file(s) loaded from rules\\.");
        }

        List<string> SelectedRulePaths()
        {
            List<string> paths = new List<string>();
            foreach (ListViewItem item in _lvRules.Items)
            {
                if (!item.Checked) continue;
                YaraScannerHelper.RuleFile rule = item.Tag as YaraScannerHelper.RuleFile;
                if (rule != null) paths.Add(rule.Path);
            }
            return paths;
        }

        void ImportRule()
        {
            using (OpenFileDialog dialog = new OpenFileDialog
            {
                Filter = "YARA rules (*.yar;*.yara)|*.yar;*.yara",
                Title = "Import a YARA rule file into rules\\"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string destination = YaraScannerHelper.ImportRule(dialog.FileName);
                    PanelUi.AppendLog(_rulesLog, "Imported rule: " + destination);
                    RefreshRules();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Import YARA Rule",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        void ValidateSelectedRules()
        {
            if (!EnsureEngine()) return;
            List<string> rules = SelectedRulePaths();
            string engine = _enginePath;
            PanelUi.AppendLog(_rulesLog, "Validating " + rules.Count + " rule file(s) against an empty probe file…");
            Task.Run(() =>
            {
                string diagnostics;
                bool ok = YaraScannerHelper.ValidateRules(engine, rules, out diagnostics);
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    PanelUi.AppendLog(_rulesLog, ok
                        ? "Rules compiled successfully. They are ready to scan."
                        : "Rule validation FAILED. Compiler output: " + diagnostics);
                });
            });
        }

        void OpenRulesFolder()
        {
            try
            {
                Directory.CreateDirectory(YaraScannerHelper.RulesDirectory);
                OpenExternal(YaraScannerHelper.RulesDirectory);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Rules Folder", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        bool EnsureEngine()
        {
            if (string.IsNullOrEmpty(_enginePath) || !File.Exists(_enginePath))
                RefreshEngine();
            if (string.IsNullOrEmpty(_enginePath) || !File.Exists(_enginePath))
            {
                _tabs.SelectedTab = _tabRules;
                MessageBox.Show(this,
                    "yara64.exe was not found.\n\nDownload the official YARA release, place yara64.exe next to " +
                    "Optimizer.exe (or in a tools\\ subfolder), then press Auto-Locate in the Rules & Engine tab.",
                    "YARA Engine Missing", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ scan actions

        void SetTarget(string path)
        {
            _targetPathBox.Text = path ?? string.Empty;
        }

        void BrowseTargetFolder()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog
            {
                Description = "Select a folder to scan with YARA"
            })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    SetTarget(dialog.SelectedPath);
            }
        }

        void BrowseTargetFile()
        {
            using (OpenFileDialog dialog = new OpenFileDialog { Title = "Select a file to scan with YARA" })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    SetTarget(dialog.FileName);
            }
        }

        void RefreshProcesses()
        {
            Task.Run(() =>
            {
                List<YaraScannerHelper.ProcessInfo> processes = YaraScannerHelper.ListProcesses();
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    _lvProcesses.BeginUpdate();
                    try
                    {
                        _lvProcesses.Items.Clear();
                        foreach (YaraScannerHelper.ProcessInfo process in processes)
                        {
                            ListViewItem item = new ListViewItem(
                                process.Id.ToString(CultureInfo.InvariantCulture)) { Tag = process };
                            item.SubItems.Add(process.Name);
                            item.SubItems.Add(PanelUi.FormatBytes(process.WorkingSetBytes));
                            item.SubItems.Add(process.Path);
                            _lvProcesses.Items.Add(item);
                        }
                    }
                    finally { _lvProcesses.EndUpdate(); }
                });
            });
        }

        void ScanSelectedTarget()
        {
            string path = (_targetPathBox.Text ?? string.Empty).Trim();
            if (path.Length == 0)
            {
                MessageBox.Show(this, "Choose a folder or file first, use a quick target, " +
                    "or double-click a running process.", "YARA Scanner",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            bool isFolder = Directory.Exists(path);
            if (!isFolder && !File.Exists(path))
            {
                MessageBox.Show(this, "Target does not exist:\n" + path, "YARA Scanner",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            StartScan(new List<YaraScannerHelper.YaraTarget>
            {
                new YaraScannerHelper.YaraTarget
                {
                    Kind = isFolder ? YaraScannerHelper.TargetKind.Folder : YaraScannerHelper.TargetKind.File,
                    Path = path,
                    Display = path
                }
            });
        }

        void ScanStartup()
        {
            List<YaraScannerHelper.YaraTarget> targets = YaraScannerHelper.StartupTargets();
            if (targets.Count == 0)
            {
                MessageBox.Show(this, "No Startup folder was found for this user.",
                    "YARA Scanner", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            StartScan(targets);
        }

        void ScanSelectedProcess()
        {
            if (_lvProcesses.SelectedItems.Count == 0) return;
            YaraScannerHelper.ProcessInfo process =
                _lvProcesses.SelectedItems[0].Tag as YaraScannerHelper.ProcessInfo;
            if (process == null) return;
            if (MessageBox.Show(this,
                "Scan memory of process " + process.Name + " (PID " + process.Id + ")?\n\n" +
                "Protected processes may refuse access; that is reported, not bypassed.",
                "YARA Process Scan", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            StartScan(new List<YaraScannerHelper.YaraTarget>
            {
                new YaraScannerHelper.YaraTarget
                {
                    Kind = YaraScannerHelper.TargetKind.Process,
                    ProcessId = process.Id,
                    Display = process.Name + " (PID " + process.Id + ")"
                }
            });
        }

        void StartScan(List<YaraScannerHelper.YaraTarget> targets)
        {
            if (!EnsureEngine()) return;
            List<string> rules = SelectedRulePaths();
            if (rules.Count == 0)
            {
                _tabs.SelectedTab = _tabRules;
                MessageBox.Show(this, "No rule files are ticked. Import rules into rules\\ and tick at least one.",
                    "YARA Scanner", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _scanCancellation = new CancellationTokenSource();
            CancellationToken token = _scanCancellation.Token;
            string engine = _enginePath;
            bool recursive = _recursiveChk.Checked;
            int timeout = (int)_timeoutNum.Value;
            int maxSize = (int)_maxSizeNum.Value;

            _scanBtn.Enabled = false;
            _cancelBtn.Enabled = true;
            _scanStatus.Text = "Scanning…";
            PanelUi.AppendLog(_scanLog, "Scan started with " + rules.Count + " rule file(s).");

            Task.Run(() =>
            {
                YaraScannerHelper.ScanResult result = YaraScannerHelper.Scan(
                    engine, rules, targets, recursive, timeout, maxSize, token,
                    message => PanelUi.AppendLog(_scanLog, message));
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    _scanBtn.Enabled = true;
                    _cancelBtn.Enabled = false;
                    _lastResult = result;
                    RenderFindings(result);
                    _scanStatus.Text = result.Cancelled ? "Scan cancelled."
                        : result.TimedOut ? "Scan timed out — partial results shown."
                        : "Scan finished: " + result.Findings.Count + " match(es), " +
                          result.Errors.Count + " note(s).";
                    PanelUi.AppendLog(_scanLog, _scanStatus.Text +
                        " Results are attached to the next ISO 27001 audit report.");
                    _tabs.SelectedTab = _tabFindings;
                });
            });
        }

        void CancelScan()
        {
            if (_scanCancellation != null) _scanCancellation.Cancel();
            _scanStatus.Text = "Cancelling…";
        }

        // ------------------------------------------------------------------ findings actions

        void RenderFindings(YaraScannerHelper.ScanResult result)
        {
            _lvFindings.BeginUpdate();
            try
            {
                _lvFindings.Items.Clear();
                if (result.Findings.Count == 0)
                {
                    ListViewItem clean = new ListViewItem("CLEAN");
                    clean.SubItems.Add("No rule matched");
                    clean.SubItems.Add(result.TargetsDescription);
                    clean.SubItems.Add(string.Empty);
                    clean.SubItems.Add(string.Empty);
                    _lvFindings.Items.Add(clean);
                }
                foreach (YaraScannerHelper.Finding finding in result.Findings)
                {
                    ListViewItem item = new ListViewItem("MATCH") { Tag = finding };
                    item.SubItems.Add(finding.RuleName);
                    item.SubItems.Add(finding.Target);
                    item.SubItems.Add(finding.Sha256);
                    item.SubItems.Add(finding.SizeBytes >= 0
                        ? PanelUi.FormatBytes(finding.SizeBytes) : "process memory");
                    _lvFindings.Items.Add(item);
                }
            }
            finally { _lvFindings.EndUpdate(); }

            _findingsStatus.Text = result.Findings.Count + " match(es) · engine " +
                (string.IsNullOrEmpty(result.EngineVersion) ? result.EnginePath : result.EngineVersion) +
                " · " + result.FinishedUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " UTC" +
                (result.Errors.Count > 0 ? " · notes: " + string.Join(" | ", result.Errors.ToArray()) : string.Empty);
        }

        void ExportHtmlReport()
        {
            if (_lastResult == null)
            {
                MessageBox.Show(this, "Run a scan first, then export its report.",
                    "YARA Report", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "HTML report (*.html)|*.html",
                FileName = "YARA_Triage_" + Environment.MachineName + "_" +
                           DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".html"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(dialog.FileName,
                        YaraScannerHelper.BuildStandaloneHtml(_lastResult), new UTF8Encoding(false));
                    _findingsStatus.Text = "Report saved to " + dialog.FileName;
                    OpenExternal(dialog.FileName);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Export failed: " + ex.Message, "YARA Report",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        YaraScannerHelper.Finding SelectedFinding()
        {
            if (_lvFindings.SelectedItems.Count == 0) return null;
            return _lvFindings.SelectedItems[0].Tag as YaraScannerHelper.Finding;
        }

        void CopySelectedHash()
        {
            YaraScannerHelper.Finding finding = SelectedFinding();
            if (finding == null || string.IsNullOrEmpty(finding.Sha256))
            {
                MessageBox.Show(this, "Select a matched file with a SHA-256 hash first.",
                    "YARA Findings", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try { Clipboard.SetText(finding.Sha256); _findingsStatus.Text = "SHA-256 copied to clipboard."; }
            catch (Exception ex) { _findingsStatus.Text = "Clipboard failed: " + ex.Message; }
        }

        void OpenSelectedFolder()
        {
            YaraScannerHelper.Finding finding = SelectedFinding();
            if (finding == null || !File.Exists(finding.Target))
            {
                MessageBox.Show(this, "Select a matched file first (process-memory matches have no folder).",
                    "YARA Findings", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                Process.Start("explorer.exe", "/select,\"" + finding.Target + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "YARA Findings", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        static void OpenExternal(string target)
        {
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
            catch { /* browser/explorer unavailable: nothing else to do */ }
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _scanCancellation != null)
            {
                _scanCancellation.Cancel();
                _scanCancellation.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
