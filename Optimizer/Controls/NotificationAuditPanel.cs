using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// NotificationAuditPanel — Alerts &amp; Audit category (R2).
    /// Classified tabs:
    ///  1 Notification Center — local threshold alerts (unread/read,
    ///    snooze 24 h, dismiss, history), Check Now.
    ///  2 Alert Settings — opt-in master switch (default OFF), per-check
    ///    toggles + thresholds, tray-balloon opt-in, interval, startup
    ///    baseline accept. No background service: checks run on start,
    ///    manually, and on a timer while the app runs (MainForm).
    ///  3 Audit Log — hash-chained append-only log viewer, Verify Chain,
    ///    Export copy. Tamper-evident limits printed in-tab.
    /// UI only: storage/checks in AlertCenterHelper, chain in
    /// AuditChainHelper.
    /// </summary>
    public sealed class NotificationAuditPanel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        MoonTabs _tabs;
        Label _status;
        bool _busy;

        PanelUi.BufferedListView _alertList;
        TextBox _alertDetail;
        List<AlertEntry> _alerts = new List<AlertEntry>();

        CheckBox _enabledCheck;
        CheckBox _diskCheck;
        NumericUpDown _diskPercent;
        CheckBox _smartCheck;
        CheckBox _batteryCheck;
        NumericUpDown _batteryPercent;
        CheckBox _tempCheck;
        NumericUpDown _tempC;
        CheckBox _updateCheck;
        NumericUpDown _updateDays;
        CheckBox _startupCheck;
        CheckBox _balloonCheck;
        NumericUpDown _intervalMinutes;
        TextBox _settingsLog;

        PanelUi.BufferedListView _auditList;
        TextBox _auditDetail;

        public NotificationAuditPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            _toolTip.InitialDelay = 450;
            _toolTip.AutoPopDelay = 12000;
            BuildUi();
            ApplyTheme(ThemeManager.Current);
            LoadSettingsToUi();
            RefreshAlerts();
            RefreshAudit();
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));
            TableLayoutPanel root = PanelUi.Rows(74, 0, 30);
            root.Controls.Add(PanelUi.Header(
                L("ALERTS & AUDIT", "CẢNH BÁO & KIỂM TOÁN"),
                L("Alerts & Audit", "Cảnh báo & Kiểm toán"),
                L("Opt-in local threshold alerts (default off) and the tamper-evident audit log.",
                  "Cảnh báo ngưỡng cục bộ tự chọn bật (mặc định tắt) và nhật ký kiểm toán chống sửa đổi.")), 0, 0);
            _tabs = PanelUi.Tabs(BuildCenterTab(), BuildSettingsTab(), BuildAuditTab(),
                BuildDiagnosticsTab());
            _tabs.SelectedIndexChanged += (s, e) =>
            {
                RefreshAlerts();
                RefreshAudit();
            };
            root.Controls.Add(_tabs, 0, 1);
            _status = PanelUi.Label(I18n.T("Ready."), 9f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 2);
            Controls.Add(root);
        }

        static Label Explain(string text)
        {
            return new Label
            {
                Text = text,
                Dock = DockStyle.Fill,
                AutoSize = false,
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Tag = "secondary",
                ForeColor = ThemeManager.Current.TextSecondary,
                TextAlign = ContentAlignment.TopLeft,
                Margin = new Padding(0, Draw.SI(4), 0, Draw.SI(4))
            };
        }


        // App-language only (owner rule, 2026-12-19): EN or VN, never both.
        static bool Vn { get { return OptionsHelper.CurrentOptions != null &&
            OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN; } }
        static string L(string en, string vn) { return I18n.Pick(en, vn); }

        void Hover(Control control, string english, string vietnamese)
        {
            _toolTip.SetToolTip(control, L(english, vietnamese));
        }

        void SetStatus(string text)
        {
            PanelUi.Ui(this, () => { _status.Text = text; });
        }

        // ---------------------------------------------------------- center

        TabPage BuildCenterTab()
        {
            TabPage page = new TabPage(I18n.T("1 · Notification Center"));
            TableLayoutPanel root = PanelUi.Rows(58, 42, 0, 84);
            root.Controls.Add(Explain(L(
                "Local alerts only - nothing leaves this PC. Checks: disk free %, SMART/disk health, " +
                "battery wear, temperature (only if the hardware exposes it), Windows Update install " +
                "failures, and startup items not in your approved baseline. Alerts are OFF until you " +
                "opt in on the Settings tab; Check Now runs one manual pass either way.",
                "Chỉ cảnh báo cục bộ - không gì rời khỏi máy này. Kiểm tra: % dung lượng trống, sức khỏe SMART/ổ đĩa, " +
                "chai pin, nhiệt độ (chỉ khi phần cứng công khai), lỗi cài Windows Update, và mục khởi động không nằm " +
                "trong baseline đã duyệt. Cảnh báo TẮT cho đến khi bạn bật ở tab Cài đặt; Kiểm tra ngay chạy một lượt thủ công.")), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton checkBtn = PanelUi.Button(I18n.T("Check Now"), 130, ButtonKind.Primary,
                () => RunCheckManual());
            FluentButton readBtn = PanelUi.Button(I18n.T("Mark Read"), 120, ButtonKind.Standard,
                () => MutateSelected(e => AlertCenterHelper.MarkRead(e.Id), "Marked read."));
            FluentButton snoozeBtn = PanelUi.Button(I18n.T("Snooze 24 h"), 130, ButtonKind.Standard,
                () => MutateSelected(e => AlertCenterHelper.Snooze(e.Id, 24),
                    "Snoozed for 24 hours."));
            FluentButton dismissBtn = PanelUi.Button(I18n.T("Dismiss"), 110, ButtonKind.Subtle,
                () => MutateSelected(e => AlertCenterHelper.Dismiss(e.Id),
                    "Dismissed (kept in history; same condition will not re-alert for 7 days)."));
            FluentButton allReadBtn = PanelUi.Button(I18n.T("Mark All Read"), 140, ButtonKind.Subtle,
                () =>
                {
                    AlertCenterHelper.MarkAllRead();
                    RefreshAlerts();
                    SetStatus("All alerts marked read.");
                });
            Hover(checkBtn,
                "What it does: runs every enabled threshold check once, now.\nCaution: none - read-only checks.",
                "Chạy mọi kiểm tra ngưỡng một lần, ngay bây giờ. Chỉ đọc.");
            Hover(snoozeBtn,
                "What it does: hides this alert for 24 hours. It returns if the condition is still true.",
                "Ẩn cảnh báo 24 giờ; sẽ hiện lại nếu điều kiện còn đúng.");
            bar.Controls.AddRange(new Control[]
                { checkBtn, readBtn, snoozeBtn, dismissBtn, allReadBtn });
            root.Controls.Add(bar, 0, 1);

            _alertList = PanelUi.ListView(
                new[] { I18n.T("When (local)"), I18n.T("Severity"), I18n.T("Category"), I18n.T("Alert"), I18n.T("State") },
                new[] { 150, 100, 140, 420, 220 });
            _alertList.SelectedIndexChanged += (s, e) => UpdateAlertDetail();
            root.Controls.Add(_alertList, 0, 2);

            _alertDetail = PanelUi.LogBox(
                I18n.T("Select an alert to see what it means and what to do."));
            root.Controls.Add(_alertDetail, 0, 3);
            page.Controls.Add(root);
            return page;
        }

        void RefreshAlerts()
        {
            if (_alertList == null) return;
            _alerts = AlertCenterHelper.LoadAll();
            PanelUi.Ui(this, () =>
            {
                _alertList.BeginUpdate();
                _alertList.Items.Clear();
                DateTime now = DateTime.UtcNow;
                foreach (AlertEntry e in _alerts)
                {
                    string state = e.Dismissed ? "Dismissed"
                        : e.SnoozedUntilUtc.HasValue && e.SnoozedUntilUtc.Value > now
                            ? "Snoozed until " + e.SnoozedUntilUtc.Value.ToLocalTime()
                                .ToString("MM-dd HH:mm", CultureInfo.InvariantCulture)
                            : e.Read ? "Read" : "UNREAD";
                    ListViewItem item = new ListViewItem(new[]
                    {
                        e.CreatedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm",
                            CultureInfo.InvariantCulture),
                        e.Severity,
                        e.Category,
                        e.Title,
                        state
                    });
                    item.Tag = e;
                    _alertList.Items.Add(item);
                }
                _alertList.EndUpdate();
                if (_alerts.Count == 0)
                    _alertDetail.Text = I18n.T("No alerts yet. Enable opt-in alerts on the " +
                        "Settings tab, or press Check Now for a one-off pass.");
            });
        }

        AlertEntry SelectedAlert()
        {
            if (_alertList.SelectedItems.Count != 1) return null;
            return _alertList.SelectedItems[0].Tag as AlertEntry;
        }

        void UpdateAlertDetail()
        {
            AlertEntry e = SelectedAlert();
            if (e == null) return;
            _alertDetail.Text = e.Severity + " · " + e.Category + " · " +
                e.CreatedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm",
                    CultureInfo.InvariantCulture) + "\r\n" + e.Title + "\r\n\r\n" + e.Detail;
        }

        void MutateSelected(Action<AlertEntry> action, string doneText)
        {
            AlertEntry e = SelectedAlert();
            if (e == null)
            {
                SetStatus("Select an alert first.");
                return;
            }
            action(e);
            RefreshAlerts();
            SetStatus(doneText);
        }

        void RunCheckManual()
        {
            if (_busy) return;
            _busy = true;
            SetStatus("Running threshold checks (read-only)...");
            Task.Run(() =>
            {
                AlertCheckResult result = AlertCenterHelper.RunChecks(true);
                PanelUi.Ui(this, () =>
                {
                    _busy = false;
                    RefreshAlerts();
                    string notes = string.Join("\r\n", result.Notes.ToArray());
                    _alertDetail.Text = "Check complete: " + result.NewAlerts +
                        " new alert(s), " + result.ActiveAlerts + " active.\r\n\r\n" + notes;
                    SetStatus("Check complete: " + result.NewAlerts + " new, " +
                        result.ActiveAlerts + " active alert(s).");
                });
            });
        }

        // ---------------------------------------------------------- settings

        TabPage BuildSettingsTab()
        {
            TabPage page = new TabPage(I18n.T("2 · Alert Settings (opt-in)"));
            TableLayoutPanel root = PanelUi.Rows(58, 0, 42, 84);
            root.Controls.Add(Explain(L(
                "Master switch defaults OFF - no checks, no balloons, no nagging until you opt in. " +
                "When on: check at app start + every interval while the app runs (no background " +
                "service, nothing while closed). Tray balloon is a separate opt-in and needs the " +
                "tray icon enabled.",
                "Công tắc chính mặc định TẮT - không kiểm tra, không bong bóng, không làm phiền cho đến khi bạn bật. " +
                "Khi bật: kiểm tra lúc mở ứng dụng + mỗi khoảng thời gian khi ứng dụng đang chạy (không dịch vụ nền, " +
                "không gì khi đã đóng). Bong bóng khay là lựa chọn riêng và cần biểu tượng khay được bật.")), 0, 0);

            FlowLayoutPanel form = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                Margin = new Padding(0)
            };
            _enabledCheck = PanelUi.Check(I18n.T("Enable threshold alerts (opt-in)"), false);
            _diskCheck = PanelUi.Check(I18n.T("Low disk free space - alert below % free:"), true);
            _diskPercent = Number(10, 1, 50);
            _smartCheck = PanelUi.Check(I18n.T("SMART / physical-disk health warning or unhealthy"), true);
            _batteryCheck = PanelUi.Check(I18n.T("Battery wear - alert at/above % wear:"), true);
            _batteryPercent = Number(30, 5, 90);
            _tempCheck = PanelUi.Check(I18n.T("High temperature (only if exposed) - alert at/above °C:"), true);
            _tempC = Number(75, 40, 110);
            _updateCheck = PanelUi.Check(I18n.T("Windows Update install failures - look back days:"), true);
            _updateDays = Number(14, 1, 90);
            _startupCheck = PanelUi.Check(
                I18n.T("New startup item not in approved baseline"), true);
            _balloonCheck = PanelUi.Check(
                I18n.T("Also show tray balloon for NEW alerts (needs tray icon on)"), false);
            Label intervalLabel = PanelUi.Label(
                I18n.T("Periodic check while app runs, every minutes:"), 9.5f,
                Typography.Weight.Regular, false);
            _intervalMinutes = Number(60, 15, 1440);
            Hover(_enabledCheck,
                "What it does: turns on start-up + periodic checks.\nCaution: off = no automatic checks at all.",
                "Bật kiểm tra khi mở ứng dụng và định kỳ. Tắt = không kiểm tra tự động.");
            Hover(_balloonCheck,
                "What it does: one tray balloon per check that raises new alerts.\nCaution: Windows may suppress balloons; the center is the source of truth.",
                "Hiện bong bóng khay hệ thống khi có cảnh báo mới.");
            form.Controls.AddRange(new Control[]
            {
                _enabledCheck,
                Row(_diskCheck, _diskPercent),
                _smartCheck,
                Row(_batteryCheck, _batteryPercent),
                Row(_tempCheck, _tempC),
                Row(_updateCheck, _updateDays),
                _startupCheck,
                _balloonCheck,
                Row(intervalLabel, _intervalMinutes)
            });
            root.Controls.Add(form, 0, 1);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton saveBtn = PanelUi.Button(I18n.T("Save Settings"), 150, ButtonKind.Primary,
                SaveSettingsFromUi);
            FluentButton baselineBtn = PanelUi.Button(
                I18n.T("Accept Current Startup as Baseline"), 300, ButtonKind.Standard,
                AcceptBaseline);
            bar.Controls.AddRange(new Control[] { saveBtn, baselineBtn });
            root.Controls.Add(bar, 0, 2);

            _settingsLog = PanelUi.LogBox(
                I18n.T("Startup baseline: first check records current startup items and alerts " +
                "only on NEW ones after that. Use Accept Current Startup as Baseline after " +
                "installing software you trust."));
            root.Controls.Add(_settingsLog, 0, 3);
            page.Controls.Add(root);
            return page;
        }

        static NumericUpDown Number(int value, int min, int max)
        {
            return new NumericUpDown
            {
                Minimum = min,
                Maximum = max,
                Value = Math.Max(min, Math.Min(max, value)),
                Width = Draw.SI(80),
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(Draw.SI(4), Draw.SI(4), Draw.SI(8), Draw.SI(4))
            };
        }

        static FlowLayoutPanel Row(Control first, Control second)
        {
            FlowLayoutPanel row = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                Margin = new Padding(0)
            };
            row.Controls.Add(first);
            row.Controls.Add(second);
            return row;
        }

        void LoadSettingsToUi()
        {
            AlertSettings s = AlertCenterHelper.LoadSettings();
            _enabledCheck.Checked = s.Enabled;
            _diskCheck.Checked = s.DiskFree;
            _diskPercent.Value = ClampTo(_diskPercent, s.DiskFreePercent);
            _smartCheck.Checked = s.Smart;
            _batteryCheck.Checked = s.BatteryWear;
            _batteryPercent.Value = ClampTo(_batteryPercent, s.BatteryWearPercent);
            _tempCheck.Checked = s.Temperature;
            _tempC.Value = ClampTo(_tempC, s.TemperatureC);
            _updateCheck.Checked = s.UpdateFailures;
            _updateDays.Value = ClampTo(_updateDays, s.UpdateFailureDays);
            _startupCheck.Checked = s.StartupBaseline;
            _balloonCheck.Checked = s.Balloon;
            _intervalMinutes.Value = ClampTo(_intervalMinutes, s.IntervalMinutes);
        }

        static decimal ClampTo(NumericUpDown box, int value)
        {
            return Math.Max(box.Minimum, Math.Min(box.Maximum, value));
        }

        void SaveSettingsFromUi()
        {
            AlertSettings s = new AlertSettings
            {
                Enabled = _enabledCheck.Checked,
                DiskFree = _diskCheck.Checked,
                DiskFreePercent = (int)_diskPercent.Value,
                Smart = _smartCheck.Checked,
                BatteryWear = _batteryCheck.Checked,
                BatteryWearPercent = (int)_batteryPercent.Value,
                Temperature = _tempCheck.Checked,
                TemperatureC = (int)_tempC.Value,
                UpdateFailures = _updateCheck.Checked,
                UpdateFailureDays = (int)_updateDays.Value,
                StartupBaseline = _startupCheck.Checked,
                Balloon = _balloonCheck.Checked,
                IntervalMinutes = (int)_intervalMinutes.Value
            };
            bool ok = AlertCenterHelper.SaveSettings(s);
            AuditChainHelper.Append("AlertSettingsSaved",
                "Alerts " + (s.Enabled ? "ENABLED" : "disabled") +
                ", balloon " + (s.Balloon ? "on" : "off") +
                ", interval " + s.IntervalMinutes + " min.");
            _settingsLog.Text = ok
                ? "Settings saved. " + (s.Enabled
                    ? "Checks run at next app start, every " + s.IntervalMinutes +
                      " minute(s) while running, and on Check Now."
                    : "Alerts are OFF: no automatic checks. Check Now still works manually.")
                : "Settings could not be saved - see error log.";
            SetStatus(ok ? "Alert settings saved." : "Alert settings save failed.");
            RefreshAudit();
        }

        void AcceptBaseline()
        {
            if (_busy) return;
            _busy = true;
            SetStatus("Reading startup items...");
            Task.Run(() =>
            {
                int count = AlertCenterHelper.AcceptCurrentStartupBaseline();
                PanelUi.Ui(this, () =>
                {
                    _busy = false;
                    _settingsLog.Text = "Baseline accepted: " + count +
                        " startup item(s) are now approved. Only NEW items after " +
                        "this point will alert.";
                    SetStatus("Startup baseline accepted (" + count + " item(s)).");
                    RefreshAudit();
                });
            });
        }

        // ---------------------------------------------------------- audit

        TabPage BuildAuditTab()
        {
            TabPage page = new TabPage(I18n.T("3 · Audit Log (hash-chained)"));
            TableLayoutPanel root = PanelUi.Rows(72, 42, 0, 96);
            root.Controls.Add(Explain(
                "Append-only JSONL log: each entry hash-chains to the previous one and is " +
                "HMAC-signed with a DPAPI-protected local key. Recorded: tweak change/undo, CIS " +
                "apply/restore, quarantine, secure erase, report dispatch, restore points, " +
                "playbook steps, alert/settings events. Details are redacted (no URLs, keys, " +
                "secrets). Honest limit: tamper-EVIDENT, not non-repudiation - the same Windows " +
                "user could delete log+key together; export a copy elsewhere for stronger proof. " +
                "| Nhật ký chống sửa đổi, không phải chữ ký pháp lý."), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton verifyBtn = PanelUi.Button(I18n.T("Verify Chain"), 150, ButtonKind.Primary,
                VerifyChain);
            FluentButton exportBtn = PanelUi.Button(I18n.T("Export Log Copy..."), 190,
                ButtonKind.Standard, ExportLog);
            FluentButton refreshBtn = PanelUi.Button(I18n.T("Refresh"), 110, ButtonKind.Subtle,
                () =>
                {
                    RefreshAudit();
                    SetStatus("Audit log refreshed.");
                });
            Hover(verifyBtn,
                "What it does: recomputes every hash, link and HMAC.\nCaution: none - read-only.",
                "Tính lại mọi hash và HMAC để kiểm chứng chuỗi. Chỉ đọc.");
            bar.Controls.AddRange(new Control[] { verifyBtn, exportBtn, refreshBtn });
            root.Controls.Add(bar, 0, 1);

            _auditList = PanelUi.ListView(
                new[] { "#", I18n.T("When (UTC)"), I18n.T("Actor"), I18n.T("Action"), I18n.T("Detail (redacted)"), I18n.T("Hash") },
                new[] { 60, 150, 120, 170, 420, 160 });
            _auditList.SelectedIndexChanged += (s, e) => UpdateAuditDetail();
            root.Controls.Add(_auditList, 0, 2);

            _auditDetail = PanelUi.LogBox(
                I18n.T("Select an entry, or press Verify Chain. Log file: ") +
                AuditChainHelper.LogPath);
            root.Controls.Add(_auditDetail, 0, 3);
            page.Controls.Add(root);
            return page;
        }

        void RefreshAudit()
        {
            if (_auditList == null) return;
            List<AuditChainEntry> entries = AuditChainHelper.LoadRecent(500);
            PanelUi.Ui(this, () =>
            {
                _auditList.BeginUpdate();
                _auditList.Items.Clear();
                foreach (AuditChainEntry e in entries)
                {
                    ListViewItem item = new ListViewItem(new[]
                    {
                        e.Seq.ToString(CultureInfo.InvariantCulture),
                        e.Utc,
                        e.Actor,
                        e.Action,
                        e.Detail,
                        e.Hash.Length > 12 ? e.Hash.Substring(0, 12) + "..." : e.Hash
                    });
                    item.Tag = e;
                    _auditList.Items.Add(item);
                }
                _auditList.EndUpdate();
            });
        }

        void UpdateAuditDetail()
        {
            if (_auditList.SelectedItems.Count != 1) return;
            AuditChainEntry e = _auditList.SelectedItems[0].Tag as AuditChainEntry;
            if (e == null) return;
            _auditDetail.Text =
                "#" + e.Seq + " · " + e.Utc + " · actor " + e.Actor + "\r\n" +
                "Action: " + e.Action + "\r\nDetail: " + e.Detail + "\r\n" +
                "PrevHash: " + e.PrevHash + "\r\nHash: " + e.Hash + "\r\n" +
                "HMAC: " + (e.Hmac.Length > 0 ? e.Hmac : "(none - key unavailable)");
        }

        void VerifyChain()
        {
            if (_busy) return;
            _busy = true;
            SetStatus("Verifying audit chain...");
            Task.Run(() =>
            {
                AuditVerifyResult result = AuditChainHelper.Verify();
                PanelUi.Ui(this, () =>
                {
                    _busy = false;
                    _auditDetail.Text = (result.Ok ? "[OK] " : "[FAIL] ") + result.Message +
                        "\r\n\r\nLog file: " + AuditChainHelper.LogPath +
                        "\r\nEntries shown: newest 500 of " + result.EntryCount + ".";
                    SetStatus(result.Ok
                        ? "Audit chain verified (" + result.EntryCount + " entries)."
                        : "AUDIT CHAIN BROKEN - see detail.");
                    RefreshAudit();
                });
            });
        }

        void ExportLog()
        {
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Title = "Export audit log copy",
                Filter = "JSON Lines (*.jsonl)|*.jsonl|All files (*.*)|*.*",
                FileName = "audit-chain-" +
                    DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture) +
                    ".jsonl"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string error;
                bool ok = AuditChainHelper.ExportCopy(dialog.FileName, out error);
                if (ok)
                {
                    AuditChainHelper.Append("AuditLogExported",
                        "Audit log copy exported by user.");
                    _auditDetail.Text = "Exported to:\r\n" + dialog.FileName +
                        "\r\n\r\nKeep this copy somewhere the audited PC cannot rewrite " +
                        "for stronger evidence. Verify on this PC any time with Verify Chain.";
                    SetStatus("Audit log exported.");
                    RefreshAudit();
                }
                else
                {
                    _auditDetail.Text = "Export failed: " + error;
                    SetStatus("Audit log export failed.");
                }
            }
        }

        TabPage _diagnosticsPage;

        // Ctrl+K deep link to Diagnostic Bundle / Snapshots.
        internal void SelectDiagnosticsSnapshots()
        {
            if (_tabs != null && _diagnosticsPage != null &&
                _tabs.TabPages.Contains(_diagnosticsPage))
                _tabs.SelectedTab = _diagnosticsPage;
        }

        TabPage BuildDiagnosticsTab()
        {
            TabPage page = _diagnosticsPage =
                new TabPage(I18n.T("4 · Diagnostics & Snapshots"));
            page.Controls.Add(new DiagnosticSnapshotPanel());
            return page;
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }
    }
}
