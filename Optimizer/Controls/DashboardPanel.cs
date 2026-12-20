using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// DashboardPanel — history half of the History &amp; Recovery host
    /// (owner merge, 2026-12-19: Dashboard &amp; History + Restore &amp;
    /// Undo became one sidebar entry, nav 27 -&gt; 26). The class/file
    /// name is kept so FeatureDescriptions hover keys and the csproj
    /// entry stay valid.
    /// Tab 1: system history timeline (reliability records, crashes,
    ///        unexpected shutdowns; SystemDashboardHelper.GetHistory).
    /// Tab 2: unified scan-history timeline (diagnostic runs, YARA
    ///        scans, report generations recorded locally by
    ///        ScanHistoryStore; filter + CSV export).
    ///
    /// The former Real-Time Dashboard live-gauge tab was removed in
    /// this merge: Overview already shows live CPU/RAM/disk/network
    /// bars and charts. Dependency audit before removal:
    /// SystemDashboardHelper.LiveMonitor / LiveSnapshot are SHARED —
    /// OverviewPanel samples through
    /// OverviewHealthHelper.LiveSampler, and OverviewHealthHelper
    /// also calls SystemDashboardHelper.GetHistory — so the helper
    /// is kept untouched; only this panel's live UI (gauges, sensor
    /// chips, activity log, sampling timer) was deleted. MetricGauge
    /// itself lives in PanelUi.cs and is likewise kept.
    /// UI only: all data access lives in SystemDashboardHelper /
    /// ScanHistoryStore.
    /// </summary>
    public sealed class DashboardPanel : UserControl, IThemeable {
        MoonTabs _tabs;
        TabPage _tabHistory, _tabScanHistory;

        // History tab
        ComboBox _daysCombo, _categoryCombo;
        FluentButton _refreshHistoryBtn, _exportHistoryBtn;
        PanelUi.BufferedListView _lvHistory;
        Label _historyStatus;
        List<SystemDashboardHelper.HistoryEvent> _history = new List<SystemDashboardHelper.HistoryEvent>();

        // Scan-history tab
        ComboBox _scanKindCombo, _scanDaysCombo;
        PanelUi.BufferedListView _lvScanHistory;
        Label _scanHistoryStatus;
        List<ScanHistoryEntry> _scanHistory = new List<ScanHistoryEntry>();

        public DashboardPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            BuildUi();
            ApplyTheme(ThemeManager.Current);
            // Tab titles follow the app language (EN/VN; other
            // languages fall back to English, the documented rule).
            // Re-read on every show so a language switch + revisit
            // retexts them without a restart.
            VisibleChanged += (s, e) => { if (Visible) RefreshTabTitles(); };
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));
            _tabHistory = BuildHistoryTab();
            _tabScanHistory = BuildScanHistoryTab();
            _tabs = PanelUi.Tabs(_tabHistory, _tabScanHistory);
            _tabs.SelectedIndexChanged += (s, e) =>
            {
                if (_tabs.SelectedTab == _tabHistory && _history.Count == 0)
                    RefreshHistory();
                if (_tabs.SelectedTab == _tabScanHistory)
                    RefreshScanHistory();
            };
            Controls.Add(_tabs);
        }

        static bool Vn
        {
            get
            {
                try
                {
                    return OptionsHelper.CurrentOptions != null &&
                           OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
                }
                catch { return false; }
            }
        }

        static string L(string en, string vn) { return I18n.Pick(en, vn); }

        static string SystemHistoryTabText()
        {
            return L("1 \u00b7 System History", "1 \u00b7 L\u1ecbch s\u1eed h\u1ec7 th\u1ed1ng");
        }

        static string ScanHistoryTabText()
        {
            return L("2 \u00b7 Scan History Timeline", "2 \u00b7 D\u00f2ng th\u1eddi gian qu\u00e9t");
        }

        void RefreshTabTitles()
        {
            if (_tabHistory != null) _tabHistory.Text = SystemHistoryTabText();
            if (_tabScanHistory != null) _tabScanHistory.Text = ScanHistoryTabText();
        }

        // Deep links from the History & Recovery host / menu bar.
        internal void ShowSystemHistory()
        {
            if (_tabs == null || _tabHistory == null) return;
            _tabs.SelectedTab = _tabHistory;
            if (_history.Count == 0) RefreshHistory();
        }

        internal void ShowScanHistory()
        {
            if (_tabs == null || _tabScanHistory == null) return;
            _tabs.SelectedTab = _tabScanHistory;
            RefreshScanHistory();
        }

        TabPage BuildHistoryTab()
        {
            TabPage page = new TabPage(SystemHistoryTabText());
            TableLayoutPanel root = PanelUi.Rows(74, 42, 0, 28);
            root.Controls.Add(PanelUi.Header(
                I18n.T("HISTORY & RECOVERY"),
                I18n.T("System History & Reliability Timeline"),
                I18n.T("Application crashes, hangs, bugchecks (BSOD) and unexpected shutdowns from Windows Reliability records + Event Log.")), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            _daysCombo = PanelUi.Combo(new[] { I18n.T("Last 7 days"), I18n.T("Last 30 days"), I18n.T("Last 90 days") }, 1, 120);
            _categoryCombo = PanelUi.Combo(new[]
            {
                I18n.T("All categories"), I18n.T("Crash"), I18n.T("Hang"), I18n.T("BSOD"), I18n.T("Unexpected Shutdown"), I18n.T("Update"), I18n.T("Reliability")
            }, 0, 170);
            _categoryCombo.SelectedIndexChanged += (s, e) => RenderHistory();
            _daysCombo.SelectedIndexChanged += (s, e) =>
            {
                if (_history.Count > 0) RefreshHistory();
            };
            _refreshHistoryBtn = PanelUi.Button(I18n.T("Refresh History"), 140, ButtonKind.Primary, RefreshHistory);
            _exportHistoryBtn = PanelUi.Button(I18n.T("Export CSV"), 110, ButtonKind.Standard, ExportHistoryCsv);
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Label(I18n.T("Range"), 10f, Typography.Weight.Regular, true), _daysCombo,
                PanelUi.Label(I18n.T("Category"), 10f, Typography.Weight.Regular, true), _categoryCombo,
                _refreshHistoryBtn, _exportHistoryBtn
            });
            root.Controls.Add(bar, 0, 1);

            _lvHistory = PanelUi.ListView(
                new[] { I18n.T("Time"), I18n.T("Category"), I18n.T("Source"), I18n.T("Product / Event ID"), I18n.T("Message") },
                new[] { 140, 150, 190, 170, 520 });
            root.Controls.Add(_lvHistory, 0, 2);

            _historyStatus = PanelUi.Label(I18n.T("Open this tab or press Refresh History to load the timeline."),
                9f, Typography.Weight.Regular, true);
            root.Controls.Add(_historyStatus, 0, 3);

            page.Controls.Add(root);
            return page;
        }

        // ------------------------------------------------------------------ scan history

        TabPage BuildScanHistoryTab()
        {
            TabPage page = new TabPage(ScanHistoryTabText());
            TableLayoutPanel root = PanelUi.Rows(74, 42, 0, 28);
            root.Controls.Add(PanelUi.Header(
                I18n.T("HISTORY & RECOVERY"),
                I18n.T("Scan History Timeline"),
                "Diagnostic runs, YARA scans and report generations recorded locally on this machine " +
                "(%APPDATA%\\AIO_Tools_ITHelpdesk\\scan-history.json). Titles and counts only - no file contents or secrets."),
                0, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            _scanKindCombo = PanelUi.Combo(
                new[] { I18n.T("All types"), I18n.T("Diagnostic"), I18n.T("YARA"), I18n.T("Report") }, 0, 140);
            _scanDaysCombo = PanelUi.Combo(
                new[] { I18n.T("Last 7 days"), I18n.T("Last 30 days"), I18n.T("Last 90 days"), I18n.T("All time") }, 3, 120);
            _scanKindCombo.SelectedIndexChanged += (sender, e) => RenderScanHistory();
            _scanDaysCombo.SelectedIndexChanged += (sender, e) => RenderScanHistory();
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Label(I18n.T("Type"), 10f, Typography.Weight.Regular, true), _scanKindCombo,
                PanelUi.Label(I18n.T("Range"), 10f, Typography.Weight.Regular, true), _scanDaysCombo,
                PanelUi.Button(I18n.T("Refresh Timeline"), 155, ButtonKind.Primary, RefreshScanHistory),
                PanelUi.Button(I18n.T("Export CSV"), 110, ButtonKind.Standard, ExportScanHistoryCsv)
            });
            root.Controls.Add(bar, 0, 1);
            _lvScanHistory = PanelUi.ListView(
                new[] { I18n.T("Time (local)"), I18n.T("Type"), I18n.T("Title"), I18n.T("Status"), I18n.T("Detail") },
                new[] { 145, 110, 240, 220, 520 });
            root.Controls.Add(_lvScanHistory, 0, 2);
            _scanHistoryStatus = PanelUi.Label(
                I18n.T("Open this tab or press Refresh Timeline. New diagnostic/YARA/report events appear here after they finish."),
                9f, Typography.Weight.Regular, true);
            root.Controls.Add(_scanHistoryStatus, 0, 3);
            page.Controls.Add(root);
            return page;
        }

        void RefreshScanHistory()
        {
            Task.Run(() =>
            {
                List<ScanHistoryEntry> entries = ScanHistoryStore.LoadAll();
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    _scanHistory = entries;
                    RenderScanHistory();
                });
            });
        }

        List<ScanHistoryEntry> FilteredScanHistory()
        {
            string kind = _scanKindCombo.SelectedIndex <= 0
                ? null
                : _scanKindCombo.Items[_scanKindCombo.SelectedIndex].ToString();
            int days = _scanDaysCombo.SelectedIndex == 0 ? 7
                : _scanDaysCombo.SelectedIndex == 1 ? 30
                : _scanDaysCombo.SelectedIndex == 2 ? 90 : 0;
            DateTime cutoffUtc = days > 0 ? DateTime.UtcNow.AddDays(-days) : DateTime.MinValue;
            List<ScanHistoryEntry> filtered = new List<ScanHistoryEntry>();
            foreach (ScanHistoryEntry entry in _scanHistory)
            {
                if (kind != null &&
                    !entry.Kind.Equals(kind, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (entry.CreatedUtc < cutoffUtc) continue;
                filtered.Add(entry);
            }
            return filtered;
        }

        void RenderScanHistory()
        {
            if (_lvScanHistory == null) return;
            List<ScanHistoryEntry> filtered = FilteredScanHistory();
            _lvScanHistory.BeginUpdate();
            try
            {
                _lvScanHistory.Items.Clear();
                foreach (ScanHistoryEntry entry in filtered)
                {
                    ListViewItem item = new ListViewItem(
                        entry.CreatedUtc.ToLocalTime().ToString(
                            "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)) { Tag = entry };
                    item.SubItems.Add(entry.Kind);
                    item.SubItems.Add(entry.Title);
                    item.SubItems.Add(entry.Status);
                    item.SubItems.Add(entry.Detail);
                    _lvScanHistory.Items.Add(item);
                }
            }
            finally { _lvScanHistory.EndUpdate(); }
            _scanHistoryStatus.Text = filtered.Count + " event(s) shown of " +
                _scanHistory.Count + " recorded. Store: " + ScanHistoryStore.StorePath;
        }

        void ExportScanHistoryCsv()
        {
            List<ScanHistoryEntry> filtered = FilteredScanHistory();
            if (filtered.Count == 0)
            {
                MessageBox.Show(this, "No scan-history events match the current filter.",
                    "Scan History", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "CSV file (*.csv)|*.csv",
                FileName = "scan-history-" + Environment.MachineName + "-" +
                           DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture) + ".csv"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("TimeLocal,TimeUtc,Kind,Title,Status,Detail");
                foreach (ScanHistoryEntry entry in filtered)
                {
                    sb.AppendLine(string.Join(",", new[]
                    {
                        PanelUi.CsvEscape(entry.CreatedUtc.ToLocalTime().ToString(
                            "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
                        PanelUi.CsvEscape(entry.CreatedUtc.ToString(
                            "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
                        PanelUi.CsvEscape(entry.Kind),
                        PanelUi.CsvEscape(entry.Title),
                        PanelUi.CsvEscape(entry.Status),
                        PanelUi.CsvEscape(entry.Detail)
                    }));
                }
                try
                {
                    File.WriteAllText(dialog.FileName, sb.ToString(), new UTF8Encoding(true));
                    _scanHistoryStatus.Text = "Exported " + filtered.Count +
                        " event(s) to " + dialog.FileName;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Export failed: " + ex.Message, "Scan History",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        // ------------------------------------------------------------------ history

        void RefreshHistory()
        {
            int days = _daysCombo.SelectedIndex == 0 ? 7 : _daysCombo.SelectedIndex == 2 ? 90 : 30;
            _refreshHistoryBtn.Enabled = false;
            _historyStatus.Text = I18n.T("Reading reliability records and event logs…");
            Task.Run(() =>
            {
                List<string> warnings = new List<string>();
                List<SystemDashboardHelper.HistoryEvent> events = null;
                Exception error = null;
                try { events = SystemDashboardHelper.GetHistory(days, 500, warnings); }
                catch (Exception ex) { error = ex; }
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    _refreshHistoryBtn.Enabled = true;
                    if (error != null)
                    {
                        _historyStatus.Text = "History failed: " + error.Message;
                        return;
                    }
                    _history = events;
                    RenderHistory();
                    _historyStatus.Text = events.Count + " event(s) in the last " + days + " day(s)." +
                        (warnings.Count > 0 ? " " + string.Join(" ", warnings.ToArray()) : string.Empty);
                });
            });
        }

        void RenderHistory()
        {
            string filter = _categoryCombo.SelectedIndex <= 0
                ? null
                : _categoryCombo.Items[_categoryCombo.SelectedIndex].ToString();
            _lvHistory.BeginUpdate();
            try
            {
                _lvHistory.Items.Clear();
                foreach (SystemDashboardHelper.HistoryEvent ev in _history)
                {
                    if (filter != null && !ev.Category.Equals(filter, StringComparison.OrdinalIgnoreCase))
                        continue;
                    ListViewItem item = new ListViewItem(
                        ev.TimeLocal.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)) { Tag = ev };
                    item.SubItems.Add(ev.Category);
                    item.SubItems.Add(ev.Source);
                    item.SubItems.Add(string.IsNullOrEmpty(ev.Product)
                        ? "Event " + ev.EventId
                        : ev.Product + " · " + ev.EventId);
                    item.SubItems.Add(ev.Message);
                    _lvHistory.Items.Add(item);
                }
            }
            finally { _lvHistory.EndUpdate(); }
        }

        void ExportHistoryCsv()
        {
            if (_history.Count == 0)
            {
                MessageBox.Show(this, "Load the history first, then export.", "System History",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "CSV file (*.csv)|*.csv",
                FileName = "system-history-" + Environment.MachineName + "-" +
                           DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture) + ".csv"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Time,Category,Source,Product,EventId,Message");
                foreach (SystemDashboardHelper.HistoryEvent ev in _history)
                {
                    sb.AppendLine(string.Join(",", new[]
                    {
                        PanelUi.CsvEscape(ev.TimeLocal.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
                        PanelUi.CsvEscape(ev.Category),
                        PanelUi.CsvEscape(ev.Source),
                        PanelUi.CsvEscape(ev.Product),
                        PanelUi.CsvEscape(ev.EventId),
                        PanelUi.CsvEscape(ev.Message)
                    }));
                }
                try
                {
                    File.WriteAllText(dialog.FileName, sb.ToString(), new UTF8Encoding(true));
                    _historyStatus.Text = "Exported " + _history.Count + " event(s) to " + dialog.FileName;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Export failed: " + ex.Message, "System History",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
            Invalidate(true);
        }
    }
}
