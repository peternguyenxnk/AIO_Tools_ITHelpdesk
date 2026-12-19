using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Asset &amp; Schedule tab inside Report &amp; Dispatch (Batch C, items 8-10).
    /// Classified sub-tabs so each job is easy to find and troubleshoot:
    ///   1 Asset Inventory - stable asset ID, editable user/department,
    ///     JSON/CSV companion export (redaction-aware).
    ///   2 Change Diff - what changed since the stored snapshot baseline.
    ///   3 Weekly Schedule - Windows Task Scheduler weekly silent sending.
    /// UI only: collection/diff/export live in AssetInventoryHelper,
    /// schtasks + silent dispatch live in ScheduledReportHelper.
    /// Collection and schtasks calls run on background threads with status
    /// updates marshaled back through PanelUi.Ui; nothing runs in the
    /// constructor before the handle exists (Dashboard Batch 0 lesson).
    /// </summary>
    public sealed class AssetSchedulePanel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        readonly List<FluentButton> _buttons = new List<FluentButton>();
        bool _busy;
        bool _statusQueried;

        AssetInventory _current;
        AssetDiff _diff;

        // 1 Asset Inventory
        TextBox _assignedUserBox;
        TextBox _departmentBox;
        Label _assetIdLbl;
        PanelUi.BufferedListView _inventoryList;

        // 2 Change Diff
        Label _diffSummaryLbl;
        PanelUi.BufferedListView _diffList;

        // 3 Weekly Schedule
        ComboBox _dayCombo;
        DateTimePicker _timePicker;
        TextBox _scheduleStatusBox;

        Label _statusLbl;
        TextBox _logBox;

        static readonly DayOfWeek[] Days =
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
            DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday,
            DayOfWeek.Sunday
        };

        public AssetSchedulePanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            BuildUi();
            AssetProfile profile = AssetInventoryHelper.LoadProfile();
            _assignedUserBox.Text = profile.AssignedUser;
            _departmentBox.Text = profile.Department;
            AssetInventory snapshot = AssetInventoryHelper.LoadSnapshot();
            _diffSummaryLbl.Text = snapshot == null
                ? "No baseline snapshot yet. Collect the inventory, then save it as the baseline; " +
                  "the next collect will show what changed."
                : "Baseline snapshot: " + snapshot.AssetIdShort + " collected " +
                  snapshot.CollectedUtc.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture) +
                  ". Collect again to compare.";
            _scheduleStatusBox.Text =
                I18n.T("Checking the weekly task status when this tab is first shown...");
            HandleCreated += (s, e) =>
            {
                if (_statusQueried) return;
                _statusQueried = true;
                RefreshScheduleStatusAsync();
            };
            ApplyTheme(ThemeManager.Current);
        }

        void BuildUi()
        {
            TableLayoutPanel root = PanelUi.Rows(0, 30, 84);
            MoonTabs tabs = PanelUi.Tabs(
                BuildInventoryTab(), BuildDiffTab(), BuildScheduleTab());
            root.Controls.Add(tabs, 0, 0);

            _statusLbl = PanelUi.Label(
                I18n.T("Ready. Start with Collect Inventory (takes a few seconds; the window stays responsive)."),
                9.5f, Typography.Weight.Regular, true);
            root.Controls.Add(_statusLbl, 0, 1);

            _logBox = PanelUi.LogBox(
                I18n.T("Asset ID is a SHA-256 fingerprint of hostname + serial (short form shown). " +
                "Exports respect Privacy & Secrets redaction. The weekly task stores no password " +
                "and runs only while you are logged on."));
            root.Controls.Add(_logBox, 0, 2);
            Controls.Add(root);
        }

        TabPage BuildInventoryTab()
        {
            TabPage page = new TabPage(I18n.T("1 · Asset Inventory"));
            TableLayoutPanel root = PanelUi.Rows(28, 84, 44, 0);

            root.Controls.Add(PanelUi.Label(
                I18n.T("Who uses this PC, and what is inside it? Fill in the owner fields once; " +
                "they are saved locally (non-secret) and included in every export."),
                9.5f, Typography.Weight.Regular, true), 0, 0);

            TableLayoutPanel form = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 2,
                Padding = new Padding(Draw.SI(2))
            };
            form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Draw.SI(150)));
            form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Draw.SI(150)));
            form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(40)));
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(40)));

            _assignedUserBox = MakeInput();
            _departmentBox = MakeInput();
            SetTip(_assignedUserBox,
                "Beginner tip: the person who normally uses this PC (e.g. Nguyen Van A). " +
                "Stored only on this PC; masked in exports while 'Mask usernames' is on.");
            SetTip(_departmentBox,
                "Beginner tip: team/department that owns this PC (e.g. IT Helpdesk). " +
                "Helps asset lists group machines by team.");
            form.Controls.Add(PanelUi.Label(I18n.T("Assigned user"), 9.5f, Typography.Weight.Regular, false), 0, 0);
            form.Controls.Add(_assignedUserBox, 1, 0);
            form.Controls.Add(PanelUi.Label(I18n.T("Department"), 9.5f, Typography.Weight.Regular, false), 2, 0);
            form.Controls.Add(_departmentBox, 3, 0);

            _assetIdLbl = PanelUi.Label(I18n.T("Asset ID: collect the inventory to compute it."),
                10f, Typography.Weight.Semibold, false);
            form.Controls.Add(_assetIdLbl, 0, 1);
            form.SetColumnSpan(_assetIdLbl, 4);
            root.Controls.Add(form, 0, 1);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton collectBtn = MakeButton("Collect Inventory", 165, ButtonKind.Primary,
                () => CollectAsync());
            FluentButton saveProfileBtn = MakeButton("Save User / Department", 200, ButtonKind.Standard,
                SaveProfile);
            FluentButton exportJsonBtn = MakeButton("Export JSON…", 130, ButtonKind.Standard,
                () => ExportInventory(false));
            FluentButton exportCsvBtn = MakeButton("Export CSV…", 130, ButtonKind.Standard,
                () => ExportInventory(true));
            FluentButton baselineBtn = MakeButton("Save as Baseline Snapshot", 215, ButtonKind.Standard,
                SaveBaseline);
            SetTip(collectBtn,
                "Reads hardware, network and security posture from Windows (a few seconds, " +
                "background thread). Nothing is sent anywhere.");
            SetTip(exportJsonBtn,
                "Companion file for asset systems: full inventory as JSON. Serials, usernames " +
                "and IPs follow your Privacy & Secrets redaction toggles.");
            SetTip(exportCsvBtn,
                "Same inventory as spreadsheet-friendly CSV (section, item, value rows).");
            SetTip(baselineBtn,
                "Stores this collect as the 'previous' snapshot. The Change Diff tab then " +
                "compares future collects against it. The raw serial is never stored.");
            bar.Controls.AddRange(new Control[]
            {
                collectBtn, saveProfileBtn, exportJsonBtn, exportCsvBtn, baselineBtn
            });
            root.Controls.Add(bar, 0, 2);

            _inventoryList = PanelUi.ListView(
                new[] { I18n.T("Section"), I18n.T("Item"), I18n.T("Value") }, new[] { 140, 220, 640 });
            root.Controls.Add(_inventoryList, 0, 3);
            page.Controls.Add(root);
            return page;
        }

        TabPage BuildDiffTab()
        {
            TabPage page = new TabPage(I18n.T("2 · Change Diff"));
            TableLayoutPanel root = PanelUi.Rows(44, 44, 0);

            _diffSummaryLbl = PanelUi.Label(I18n.T("No comparison yet."), 9.5f,
                Typography.Weight.Regular, true);
            _diffSummaryLbl.AutoSize = false;
            _diffSummaryLbl.Dock = DockStyle.Fill;
            root.Controls.Add(_diffSummaryLbl, 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton compareBtn = MakeButton("Collect & Compare", 175, ButtonKind.Primary,
                () => CollectAsync());
            FluentButton exportDiffBtn = MakeButton("Export Diff (.txt)…", 175, ButtonKind.Standard,
                ExportDiff);
            SetTip(compareBtn,
                "Collects a fresh inventory and lists what changed since the baseline snapshot: " +
                "hardware, software state, security posture and network. First run only " +
                "establishes the baseline - it never invents a diff.");
            SetTip(exportDiffBtn,
                "Saves the change list as a text file (redaction-aware) to attach to a ticket. " +
                "The HTML audit report itself is unchanged; the weekly silent report notes " +
                "only the change count.");
            bar.Controls.AddRange(new Control[] { compareBtn, exportDiffBtn });
            root.Controls.Add(bar, 0, 1);

            _diffList = PanelUi.ListView(
                new[] { I18n.T("Section"), I18n.T("Change"), I18n.T("Detail") }, new[] { 140, 110, 750 });
            root.Controls.Add(_diffList, 0, 2);
            page.Controls.Add(root);
            return page;
        }

        TabPage BuildScheduleTab()
        {
            TabPage page = new TabPage(I18n.T("3 · Weekly Schedule"));
            TableLayoutPanel root = PanelUi.Rows(64, 48, 44, 0);

            Label explain = PanelUi.Label(
                I18n.T("Send the audit report automatically once a week. Windows Task Scheduler starts " +
                "this app silently (") + ScheduledReportHelper.SilentSwitch + ") on the day/time you pick; " +
                "it generates the report and sends it to every enabled + valid channel above, " +
                "using the delivery log / retry queue. No password is stored, and it runs only " +
                "while you are logged on - if the PC is off or logged out, that week is skipped.",
                9.5f, Typography.Weight.Regular, true);
            explain.AutoSize = false;
            explain.Dock = DockStyle.Fill;
            root.Controls.Add(explain, 0, 0);

            FlowLayoutPanel picker = PanelUi.Toolbar();
            _dayCombo = PanelUi.Combo(
                new[] { I18n.T("Monday"), I18n.T("Tuesday"), I18n.T("Wednesday"), I18n.T("Thursday"), I18n.T("Friday"), I18n.T("Saturday"), I18n.T("Sunday") },
                0, 150);
            _timePicker = new DateTimePicker
            {
                Format = DateTimePickerFormat.Time,
                ShowUpDown = true,
                Width = Draw.SI(110),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Value = DateTime.Today.AddHours(9)
            };
            SetTip(_dayCombo, "Day of the week the report is sent. Pick a time the PC is normally on and logged in.");
            SetTip(_timePicker, "Time of day (your PC's local time) the weekly report is sent.");
            picker.Controls.AddRange(new Control[]
            {
                PanelUi.Label(I18n.T("Every"), 9.5f, Typography.Weight.Regular, false), _dayCombo,
                PanelUi.Label(I18n.T("at"), 9.5f, Typography.Weight.Regular, false), _timePicker
            });
            root.Controls.Add(picker, 0, 1);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton createBtn = MakeButton("Create / Update Weekly Task", 240, ButtonKind.Primary,
                CreateScheduleAsync);
            FluentButton removeBtn = MakeButton("Remove Weekly Task", 190, ButtonKind.Standard,
                RemoveScheduleAsync);
            FluentButton statusBtn = MakeButton("Refresh Status", 150, ButtonKind.Standard,
                RefreshScheduleStatusAsync);
            SetTip(createBtn,
                "Registers '" + ScheduledReportHelper.TaskName + "' in Windows Task Scheduler. " +
                "You will see the exact command and confirm first. Keep this app in a stable " +
                "folder afterwards - the task points at the current .exe path.");
            SetTip(removeBtn, "Deletes the weekly task. Reports can still be sent manually any time.");
            SetTip(statusBtn, "Asks Task Scheduler whether the weekly task exists and when it runs next.");
            bar.Controls.AddRange(new Control[] { createBtn, removeBtn, statusBtn });
            root.Controls.Add(bar, 0, 2);

            _scheduleStatusBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Font = Typography.GetMono(9.5f, FontStyle.Regular),
                BorderStyle = BorderStyle.FixedSingle
            };
            root.Controls.Add(_scheduleStatusBox, 0, 3);
            page.Controls.Add(root);
            return page;
        }

        TextBox MakeInput()
        {
            return new TextBox
            {
                Dock = DockStyle.Fill,
                Font = Typography.Get(10.5f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(4), Draw.SI(8), Draw.SI(4)),
                BorderStyle = BorderStyle.FixedSingle
            };
        }

        FluentButton MakeButton(string text, int width, ButtonKind kind, Action onClick)
        {
            FluentButton btn = PanelUi.Button(text, width, kind,
                () => { if (!_busy) onClick(); });
            _buttons.Add(btn);
            return btn;
        }

        void SetTip(Control control, string text)
        {
            if (control != null) _toolTip.SetToolTip(control, text);
        }

        void SetBusy(bool busy, string status)
        {
            _busy = busy;
            foreach (FluentButton btn in _buttons) btn.Enabled = !busy;
            if (!string.IsNullOrEmpty(status)) _statusLbl.Text = status;
        }

        void Log(string line)
        {
            PanelUi.AppendLog(_logBox, line);
        }

        // ---- Item 8/9 actions ----

        void SaveProfile()
        {
            try
            {
                AssetInventoryHelper.SaveProfile(new AssetProfile
                {
                    AssignedUser = _assignedUserBox.Text.Trim(),
                    Department = _departmentBox.Text.Trim()
                });
                Log("[OK] Assigned user / department saved locally (non-secret).");
                _statusLbl.Text = I18n.T("Profile saved. Collect again to include it in the inventory.");
            }
            catch (Exception ex)
            {
                Log("[FAIL] Profile save failed: " + ex.GetType().Name);
            }
        }

        async void CollectAsync()
        {
            SaveProfileQuietly();
            AssetProfile profile = new AssetProfile
            {
                AssignedUser = _assignedUserBox.Text.Trim(),
                Department = _departmentBox.Text.Trim()
            };
            SetBusy(true, "Collecting inventory...");
            try
            {
                AssetInventory inventory = await Task.Run(() =>
                    AssetInventoryHelper.Collect(profile, message =>
                        PanelUi.Ui(this, () =>
                        {
                            if (!IsDisposed) _statusLbl.Text = message;
                        }))).ConfigureAwait(true);
                _current = inventory;
                _diff = AssetInventoryHelper.Diff(
                    AssetInventoryHelper.LoadSnapshot(), inventory);
                ShowInventory(inventory);
                ShowDiff(_diff);
                _assetIdLbl.Text = "Asset ID: " + inventory.AssetIdShort +
                    "  (" + inventory.AssetIdBasis + ")  ·  " + inventory.HostName +
                    "  ·  collected " + inventory.CollectedLocal + " (" + inventory.TimeZoneId + ")";
                Log("[OK] Inventory collected for " + inventory.AssetIdShort +
                    " (" + inventory.Warnings.Count + " warning(s)). Diff: " +
                    (_diff.IsBaseline ? "baseline (no previous snapshot)"
                                      : _diff.ChangeCount + " change(s)"));
            }
            catch (Exception ex)
            {
                Log("[FAIL] Inventory collection failed: " + ex.GetType().Name);
                _statusLbl.Text = I18n.T("Collection failed - see log. Nothing was sent anywhere.");
            }
            finally
            {
                SetBusy(false, "Ready.");
            }
        }

        void SaveProfileQuietly()
        {
            try
            {
                AssetInventoryHelper.SaveProfile(new AssetProfile
                {
                    AssignedUser = _assignedUserBox.Text.Trim(),
                    Department = _departmentBox.Text.Trim()
                });
            }
            catch { }
        }

        void ShowInventory(AssetInventory inv)
        {
            _inventoryList.BeginUpdate();
            try
            {
                _inventoryList.Items.Clear();
                AddRow("Identity", "Asset ID (short)", inv.AssetIdShort);
                AddRow("Identity", "Asset ID basis", inv.AssetIdBasis);
                AddRow("Identity", "Hostname", inv.HostName);
                AddRow("Identity", "Serial present", inv.SerialPresent ? "yes (value governed by redaction)" : "no - firmware exposed none");
                AddRow("Identity", "Assigned user", inv.AssignedUser);
                AddRow("Identity", "Department", inv.Department);
                AddRow("Identity", "Manufacturer / model", (inv.Manufacturer + " " + inv.Model).Trim());
                AddRow("Meta", "Collected (local)", inv.CollectedLocal + " (" + inv.TimeZoneId + ")");
                AddRow("Meta", "Collector version", inv.CollectorVersion);
                AddRow("Meta", "Redaction on export", inv.RedactionSummary);
                AddRow(I18n.T("Hardware"), "CPU", inv.CpuSummary);
                AddRow(I18n.T("Hardware"), "RAM total",
                    inv.RamTotalGiB.ToString("0.0", CultureInfo.InvariantCulture) + " GiB");
                AddRows(I18n.T("Hardware"), "RAM module", inv.RamModules);
                AddRows(I18n.T("Hardware"), "Disk", inv.Disks);
                AddRows(I18n.T("Hardware"), "Volume", inv.Volumes);
                AddRows(I18n.T("Hardware"), "GPU", inv.Gpus);
                AddRows(I18n.T("Hardware"), "Board/BIOS", inv.BoardAndBios);
                AddRows("Network", "Adapter", inv.NetworkAdapters);
                AddRows("Network", "Address", inv.NetworkAddresses);
                AddRows("Software", "Summary", inv.SoftwareSummary);
                AddRow("Software", "Installed software", inv.InstalledSoftwareNote);
                AddRows("Security", "Posture", inv.SecuritySummary);
                AddRows("Meta", "Warning", inv.Warnings);
            }
            finally { _inventoryList.EndUpdate(); }
        }

        void AddRow(string section, string item, string value)
        {
            _inventoryList.Items.Add(new ListViewItem(new[]
            {
                section, item, value ?? string.Empty
            }));
        }

        void AddRows(string section, string item, List<string> values)
        {
            if (values == null) return;
            foreach (string value in values) AddRow(section, item, value);
        }

        void ShowDiff(AssetDiff diff)
        {
            _diffList.BeginUpdate();
            try
            {
                _diffList.Items.Clear();
                foreach (AssetDiffEntry entry in diff.Entries)
                {
                    _diffList.Items.Add(new ListViewItem(new[]
                    {
                        entry.Section, entry.Change, entry.Detail
                    }));
                }
            }
            finally { _diffList.EndUpdate(); }

            _diffSummaryLbl.Text = diff.IsBaseline
                ? "Baseline only - no previous snapshot to compare against yet. " +
                  "Use 'Save as Baseline Snapshot' on the Asset Inventory tab."
                : diff.ChangeCount + " change(s) since " +
                  (diff.PreviousCollectedUtc.HasValue
                      ? diff.PreviousCollectedUtc.Value.ToString(
                            "yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture)
                      : "the previous snapshot") +
                  ". Installed-software changes are not diffed yet (Batch G).";
        }

        void ExportInventory(bool csv)
        {
            if (_current == null)
            {
                FluentMessageBox.Show(this,
                    "Collect the inventory first, then export it.",
                    "Asset Inventory", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Title = csv ? "Export asset inventory (CSV)" : "Export asset inventory (JSON)",
                Filter = csv ? "CSV file (*.csv)|*.csv" : "JSON file (*.json)|*.json",
                FileName = "AssetInventory_" + SafeToken(_current.HostName) + "_" +
                           _current.AssetIdShort + "_" + stamp + (csv ? ".csv" : ".json")
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string content = csv
                        ? AssetInventoryHelper.BuildCsvExport(_current)
                        : AssetInventoryHelper.BuildJsonExport(_current);
                    File.WriteAllText(dialog.FileName, content, new UTF8Encoding(false));
                    Log("[OK] Inventory exported: " + dialog.FileName +
                        " | Redaction: " + ReportRedactionHelper.Load().Describe());
                    _statusLbl.Text = "Exported " + Path.GetFileName(dialog.FileName);
                }
                catch (Exception ex)
                {
                    Log("[FAIL] Export failed: " + ex.GetType().Name);
                    FluentMessageBox.Show(this, "Export failed: " + ex.Message,
                        "Asset Inventory", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        void ExportDiff()
        {
            if (_current == null || _diff == null)
            {
                FluentMessageBox.Show(this,
                    "Collect & compare first, then export the diff.",
                    "Change Diff", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Title = "Export asset change diff",
                Filter = "Text file (*.txt)|*.txt",
                FileName = "AssetDiff_" + SafeToken(_current.HostName) + "_" + stamp + ".txt"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(dialog.FileName,
                        AssetInventoryHelper.BuildDiffTextExport(_current, _diff),
                        new UTF8Encoding(false));
                    Log("[OK] Diff exported: " + dialog.FileName);
                }
                catch (Exception ex)
                {
                    Log("[FAIL] Diff export failed: " + ex.GetType().Name);
                }
            }
        }

        void SaveBaseline()
        {
            if (_current == null)
            {
                FluentMessageBox.Show(this,
                    "Collect the inventory first, then save it as the baseline.",
                    "Asset Inventory", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                AssetInventoryHelper.SaveSnapshot(_current);
                Log("[OK] Baseline snapshot saved for " + _current.AssetIdShort +
                    " (raw serial not stored).");
                _statusLbl.Text = I18n.T("Baseline saved. The next collect will diff against it.");
                ShowDiff(AssetInventoryHelper.Diff(
                    AssetInventoryHelper.LoadSnapshot(), _current));
            }
            catch (Exception ex)
            {
                Log("[FAIL] Baseline save failed: " + ex.GetType().Name);
            }
        }

        static string SafeToken(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "HOST";
            StringBuilder sb = new StringBuilder();
            foreach (char c in raw)
            {
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_') sb.Append(c);
            }
            return sb.Length > 0 ? sb.ToString() : "HOST";
        }

        // ---- Item 10 actions ----

        async void CreateScheduleAsync()
        {
            DayOfWeek day = Days[Math.Max(0, _dayCombo.SelectedIndex)];
            TimeSpan time = _timePicker.Value.TimeOfDay;
            string exePath = ScheduledReportHelper.CurrentExePath;
            string command = "schtasks.exe " +
                ScheduledReportHelper.BuildCreateArguments(day, time, exePath);
            DialogResult answer = FluentMessageBox.Show(this,
                "Create a weekly scheduled report?\n\n" +
                "Every " + day + " at " +
                string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", time.Hours, time.Minutes) +
                ", Windows Task Scheduler will silently run:\n" +
                "\"" + exePath + "\" " + ScheduledReportHelper.SilentSwitch + "\n\n" +
                "It generates the audit report and sends it to every enabled + valid channel, " +
                "with delivery-log / offline-retry handling.\n\n" +
                "Important limits:\n" +
                "- No password is stored. It runs only while you are logged on; " +
                "if the PC is off or logged out, that week is skipped.\n" +
                "- It runs elevated (highest privileges) because this app requires " +
                "administrator rights; otherwise Windows would stop at a UAC prompt.\n" +
                "- Keep the app in this folder; moving the .exe breaks the task.\n\n" +
                "Exact command:\n" + command,
                "Weekly Schedule - confirm",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes) return;

            SetBusy(true, "Creating weekly task (schtasks)...");
            try
            {
                SchtasksResult result = await Task.Run(() =>
                    ScheduledReportHelper.CreateWeeklyTask(day, time)).ConfigureAwait(true);
                Log((result.Success ? "[OK] " : "[FAIL] ") + result.Message);
                if (!result.Success && result.Output.Length > 0) Log(result.Output);
            }
            catch (Exception ex)
            {
                Log("[FAIL] Schedule create failed: " + ex.GetType().Name);
            }
            finally { SetBusy(false, "Ready."); }
            RefreshScheduleStatusAsync();
        }

        async void RemoveScheduleAsync()
        {
            DialogResult answer = FluentMessageBox.Show(this,
                "Remove the weekly scheduled report task '" +
                ScheduledReportHelper.TaskName + "'?\n\n" +
                "Automatic weekly sending will stop. Manual sending still works, " +
                "and you can recreate the task any time.",
                "Weekly Schedule - confirm removal",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes) return;

            SetBusy(true, "Removing weekly task (schtasks)...");
            try
            {
                SchtasksResult result = await Task.Run(() =>
                    ScheduledReportHelper.DeleteTask()).ConfigureAwait(true);
                Log((result.Success ? "[OK] " : "[FAIL] ") + result.Message);
                if (!result.Success && result.Output.Length > 0) Log(result.Output);
            }
            catch (Exception ex)
            {
                Log("[FAIL] Schedule removal failed: " + ex.GetType().Name);
            }
            finally { SetBusy(false, "Ready."); }
            RefreshScheduleStatusAsync();
        }

        async void RefreshScheduleStatusAsync()
        {
            if (_busy) return;
            SetBusy(true, "Querying Task Scheduler...");
            try
            {
                SchtasksResult result = await Task.Run(() =>
                    ScheduledReportHelper.QueryTask()).ConfigureAwait(true);
                if (IsDisposed) return;
                _scheduleStatusBox.Text = result.Success
                    ? result.Output
                    : "Weekly task '" + ScheduledReportHelper.TaskName + "' is not scheduled yet.\n" +
                      "Pick a day/time above and choose Create / Update Weekly Task.\n" +
                      "(schtasks /query exit " + result.ExitCode + ")";
            }
            catch (Exception ex)
            {
                if (!IsDisposed)
                    _scheduleStatusBox.Text = "Status query failed: " + ex.GetType().Name;
            }
            finally
            {
                if (!IsDisposed) SetBusy(false, "Ready.");
            }
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _toolTip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
