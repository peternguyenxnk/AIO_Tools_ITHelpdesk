using System;
using System.Drawing;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Reports, Alerts &amp; Audit host (owner merge, 2026-12-19):
    /// the former standalone "Report &amp; Dispatch" and "Alerts &amp;
    /// Audit" tabs live in ONE sidebar entry,
    /// "Reports, Alerts &amp; Audit" (nav 26 -&gt; 25), with subtabs
    /// "Reports &amp; Dispatch" | "Alerts &amp; Audit" |
    /// "Monitoring" (Phase C lazy page, attached by
    /// AttachMonitoringTab only once this host exists).
    ///
    /// Architecture (host wrapper, no feature rewrite, same pattern
    /// as MainForm.HistoryRecovery.cs / MainForm.Network.cs):
    /// - The host page keeps its internal name applicationConfigTab,
    ///   so the REPORTING &amp; CONFIG group position (merged entry +
    ///   Cloud Readiness), the Send glyph and every existing
    ///   reference to the page keep working; only its display text
    ///   becomes Reports, Alerts &amp; Audit.
    /// - "Reports &amp; Dispatch" is a new subtab page holding the
    ///   existing ApplicationConfigPanel reparented unchanged:
    ///   report generation, Teams/Slack/Discord/Telegram/Email
    ///   dispatch, scheduled reports and delivery log keep their
    ///   handlers, hover tips, gates and theme.
    /// - "Alerts &amp; Audit" IS the alertsAuditTab page itself,
    ///   moved from tabCollection into the inner MoonTabs. The
    ///   NotificationAuditPanel inside it (alert center, alert
    ///   settings, audit chain) is untouched; the background alert
    ///   timer in MainForm keeps running regardless of which
    ///   subtab is visible.
    /// - Default subtab is Reports &amp; Dispatch. Deep links open
    ///   the correct subtab: Tools menu "Report &amp; Dispatch" and
    ///   playbook evidence steps via ShowReportsDispatchSubTab,
    ///   Tools menu "Alerts &amp; Audit" and playbook alert steps
    ///   via ShowAlertsAuditSubTab.
    /// - No disable gate exists for either former tab, so the host
    ///   is never removed; if a panel init failed, both tabs are
    ///   left standalone (fail-safe, never blank the other one).
    /// </summary>
    public sealed partial class MainForm {
        MoonTabs _reportsAlertsTabs;
        TabPage _reportsDispatchSubTab;
        bool _reportsAlertsHostReady;

        void InitReportsAlertsHost()
        {
            if (_reportsAlertsHostReady) return;
            if (applicationConfigTab == null || _applicationConfigPanel == null ||
                alertsAuditTab == null || _alertsAuditPanel == null ||
                !tabCollection.TabPages.Contains(applicationConfigTab) ||
                !tabCollection.TabPages.Contains(alertsAuditTab))
            {
                // A failed panel init must never blank the other
                // one: leave both standalone tabs as they are.
                AppLog.Warn("ui", "Reports, Alerts & Audit host not built (report=" +
                    (applicationConfigTab != null) + " reportPanel=" +
                    (_applicationConfigPanel != null) + " alerts=" +
                    (alertsAuditTab != null) + " alertsPanel=" +
                    (_alertsAuditPanel != null) + "); tabs left standalone");
                return;
            }

            _reportsDispatchSubTab = new TabPage
            {
                Name = "reportsDispatchSubTab",
                AutoScroll = false,
                Padding = new Padding(0),
                BackColor = ThemeManager.Current.WindowBg
            };
            // Text BEFORE Add: a detached page's Text setter only
            // stores the value (phantom-page / index -1 rule).
            _reportsDispatchSubTab.Text = ReportsDispatchSubTabText();
            _applicationConfigPanel.Dock = DockStyle.Fill;
            // Reparents the panel out of the host page unchanged.
            _reportsDispatchSubTab.Controls.Add(_applicationConfigPanel);

            _reportsAlertsTabs = new MoonTabs
            {
                Name = "reportsAlertsTabs",
                Dock = DockStyle.Fill,
                Padding = new Point(0, 0),
                SizeMode = TabSizeMode.Fixed,
                Font = Typography.Get(10f, Typography.Weight.Semibold),
                BackColor = ThemeManager.Current.WindowBg,
                ForeColor = ThemeManager.Current.TextPrimary
            };

            // Put the inner tabs into the host FIRST (holding the
            // Reports & Dispatch subtab), so that panel is never
            // left parentless if the Alerts move below were to fail
            // (SafeInit would log and continue).
            applicationConfigTab.SuspendLayout();
            try
            {
                applicationConfigTab.AutoScroll = false;
                applicationConfigTab.Padding = new Padding(0);
                applicationConfigTab.Controls.Add(_reportsAlertsTabs);
                _reportsAlertsTabs.BringToFront();
            }
            finally { applicationConfigTab.ResumeLayout(false); }

            // Move the Alerts & Audit page in as the second subtab.
            // Remove (never Insert/RemoveAt pre-handle) is the same
            // operation InitHistoryRecoveryHost uses.
            tabCollection.TabPages.Remove(alertsAuditTab);
            alertsAuditTab.BackColor = ThemeManager.Current.WindowBg;
            alertsAuditTab.Padding = new Padding(0);
            // Parent is null here, so this Text set cannot throw.
            alertsAuditTab.Text = AlertsAuditSubTabText();
            _reportsAlertsTabs.TabPages.Add(_reportsDispatchSubTab);
            _reportsAlertsTabs.TabPages.Add(alertsAuditTab);
            // Phase C Monitoring as third sub-tab (lazy page;
            // panel builds on first selection, nothing is sent
            // automatically - manual HTTPS send only).
            AttachMonitoringTab();
            _reportsAlertsTabs.SelectedTab = _reportsDispatchSubTab;
            _reportsAlertsTabs.SelectedIndexChanged += (s, e) =>
            {
                TabPage opened = _reportsAlertsTabs.SelectedTab;
                if (opened == null) return;
                AppLog.Info("panel", "open reportsAlerts/" + opened.Name);
            };

            _reportsAlertsHostReady = true;
            RefreshReportsAlertsLanguage();
            sidebarNav.RefreshItems();
            AppLog.Info("ui", "Report & Dispatch + Alerts & Audit merged into " +
                "Reports, Alerts & Audit host; subtabs=" +
                _reportsAlertsTabs.TabPages.Count +
                " mainTabs=" + tabCollection.TabPages.Count);
        }

        string ReportsAlertsHostText()
        {
            return SoftwareText("reportsAlertsAuditTab",
                IsVietnameseUi() ? "Báo cáo, Cảnh báo & Kiểm toán"
                                 : "Reports, Alerts & Audit");
        }

        string ReportsDispatchSubTabText()
        {
            return SoftwareText("reportsDispatchSubTab",
                IsVietnameseUi() ? "Báo cáo & Gửi đi" : "Reports & Dispatch");
        }

        string AlertsAuditSubTabText()
        {
            return SoftwareText("alertsAuditSubTab",
                IsVietnameseUi() ? "Cảnh báo & Kiểm toán" : "Alerts & Audit");
        }

        // Host + subtab titles follow the UI language. Translate()
        // skips the applicationConfigTab/alertsAuditTab keys (their
        // translation values are the old standalone names) and
        // calls this after the generic loop, for EN and VN alike.
        // Other languages use the translation keys above when
        // present, else English (same rule as History & Recovery).
        void RefreshReportsAlertsLanguage()
        {
            if (!_reportsAlertsHostReady) return;
            SafeSetTabText(applicationConfigTab, ReportsAlertsHostText());
            if (_reportsDispatchSubTab != null &&
                _reportsAlertsTabs.TabPages.Contains(_reportsDispatchSubTab))
                _reportsDispatchSubTab.Text = ReportsDispatchSubTabText();
            if (_reportsAlertsTabs.TabPages.Contains(alertsAuditTab))
                alertsAuditTab.Text = AlertsAuditSubTabText();
            if (_monitoringTab != null &&
                _reportsAlertsTabs.TabPages.Contains(_monitoringTab))
                _monitoringTab.Text =
                    NavL3("Monitoring", "Giám sát", "监控");
            if (_reportsAlertsTabs.TabPages.Count > 0)
                FixTabHeaderWidth(_reportsAlertsTabs);
            UpdatePageTitle();
        }

        // Deep link to Reports & Dispatch (report generation,
        // dispatch channels, scheduled reports, delivery log).
        // Used by the Tools menu and playbook evidence steps.
        bool ShowReportsDispatchSubTab()
        {
            if (!_reportsAlertsHostReady)
            {
                if (applicationConfigTab == null ||
                    !tabCollection.TabPages.Contains(applicationConfigTab)) return false;
                tabCollection.SelectedTab = applicationConfigTab;
                return tabCollection.SelectedTab == applicationConfigTab;
            }
            if (_reportsDispatchSubTab == null ||
                !_reportsAlertsTabs.TabPages.Contains(_reportsDispatchSubTab) ||
                !tabCollection.TabPages.Contains(applicationConfigTab))
                return false;
            tabCollection.SelectedTab = applicationConfigTab;
            _reportsAlertsTabs.SelectedTab = _reportsDispatchSubTab;
            return tabCollection.SelectedTab == applicationConfigTab &&
                   _reportsAlertsTabs.SelectedTab == _reportsDispatchSubTab;
        }

        // Deep link to Alerts & Audit (alert center, alert
        // settings, audit chain). Used by the Tools menu and
        // playbook alert steps.
        bool ShowAlertsAuditSubTab()
        {
            if (!_reportsAlertsHostReady)
            {
                if (alertsAuditTab == null ||
                    !tabCollection.TabPages.Contains(alertsAuditTab)) return false;
                tabCollection.SelectedTab = alertsAuditTab;
                return tabCollection.SelectedTab == alertsAuditTab;
            }
            if (!_reportsAlertsTabs.TabPages.Contains(alertsAuditTab) ||
                !tabCollection.TabPages.Contains(applicationConfigTab))
                return false;
            tabCollection.SelectedTab = applicationConfigTab;
            _reportsAlertsTabs.SelectedTab = alertsAuditTab;
            return tabCollection.SelectedTab == applicationConfigTab &&
                   _reportsAlertsTabs.SelectedTab == alertsAuditTab;
        }
    }
}
