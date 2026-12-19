using System;
using System.Drawing;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// History &amp; Recovery host (owner merge, 2026-12-19): the
    /// former standalone "Dashboard &amp; History" and "Restore &amp;
    /// Undo" tabs live in ONE sidebar entry, "History &amp; Recovery"
    /// (nav 27 -&gt; 26), with subtabs
    /// "System &amp; Scan History" | "Restore &amp; Undo".
    ///
    /// Architecture (host wrapper, no feature rewrite, same pattern
    /// as MainForm.Hardware.cs / MainForm.AppsStartup.cs):
    /// - The host page keeps its internal name restoreUndoTab, so
    ///   nav order (Hardening group, after CIS Benchmark), the
    ///   History glyph, module classification and the Overview
    ///   "restore" deep link (which selects restoreUndoTab) are
    ///   unchanged; only its display text becomes
    ///   History &amp; Recovery / Lịch sử &amp; Khôi phục.
    /// - "System &amp; Scan History" IS the dashboardTab page
    ///   itself, moved from tabCollection into the inner MoonTabs.
    ///   The DashboardPanel inside it keeps its System History and
    ///   Scan History Timeline subtabs, handlers and hover keys.
    ///   Its former Real-Time Dashboard live-gauge subtab was
    ///   removed in this merge (Overview already shows live
    ///   CPU/RAM/disk/network); SystemDashboardHelper is shared
    ///   with Overview and is kept untouched.
    /// - "Restore &amp; Undo" is a new subtab page holding the
    ///   existing RestoreUndoPanel reparented unchanged: Undo
    ///   History, Global Restore Defaults and System Restore
    ///   Points keep their handlers, hover tips and theme.
    /// - Default subtab is Restore &amp; Undo, so the existing
    ///   Overview restore entry point (untouched) still lands on
    ///   Restore &amp; Undo exactly as before the merge. Menu /
    ///   deep-link entry points open the correct subtab via
    ///   ShowSystemHistorySubTab / ShowScanHistorySubTab /
    ///   ShowRestoreUndoSubTab.
    /// - No disable gate exists for either former tab, so the host
    ///   is never removed; if a panel init failed, both tabs are
    ///   left standalone (fail-safe, never blank the other one).
    /// </summary>
    public sealed partial class MainForm {
        MoonTabs _historyRecoveryTabs;
        TabPage _restoreUndoSubTab;
        bool _historyRecoveryHostReady;

        void InitHistoryRecoveryHost()
        {
            if (_historyRecoveryHostReady) return;
            if (restoreUndoTab == null || _restoreUndoPanel == null ||
                dashboardTab == null || _dashboardPanel == null ||
                !tabCollection.TabPages.Contains(restoreUndoTab) ||
                !tabCollection.TabPages.Contains(dashboardTab))
            {
                // A failed panel init must never blank the other
                // one: leave both standalone tabs as they are.
                AppLog.Warn("ui", "History & Recovery host not built (restore=" +
                    (restoreUndoTab != null) + " restorePanel=" +
                    (_restoreUndoPanel != null) + " dashboard=" +
                    (dashboardTab != null) + " dashboardPanel=" +
                    (_dashboardPanel != null) + "); tabs left standalone");
                return;
            }

            _restoreUndoSubTab = new TabPage
            {
                Name = "restoreUndoSubTab",
                AutoScroll = false,
                Padding = new Padding(0),
                BackColor = ThemeManager.Current.WindowBg
            };
            // Text BEFORE Add: a detached page's Text setter only
            // stores the value (phantom-page / index -1 rule).
            _restoreUndoSubTab.Text = RestoreUndoSubTabText();
            _restoreUndoPanel.Dock = DockStyle.Fill;
            // Reparents the panel out of the host page unchanged.
            _restoreUndoSubTab.Controls.Add(_restoreUndoPanel);

            _historyRecoveryTabs = new MoonTabs
            {
                Name = "historyRecoveryTabs",
                Dock = DockStyle.Fill,
                Padding = new Point(0, 0),
                SizeMode = TabSizeMode.Fixed,
                Font = Typography.Get(10f, Typography.Weight.Semibold),
                BackColor = ThemeManager.Current.WindowBg,
                ForeColor = ThemeManager.Current.TextPrimary
            };

            // Put the inner tabs into the host FIRST (holding the
            // Restore & Undo subtab), so that panel is never left
            // parentless if the History move below were to fail
            // (SafeInit would log and continue).
            restoreUndoTab.SuspendLayout();
            try
            {
                restoreUndoTab.AutoScroll = false;
                restoreUndoTab.Padding = new Padding(0);
                restoreUndoTab.Controls.Add(_historyRecoveryTabs);
                _historyRecoveryTabs.BringToFront();
            }
            finally { restoreUndoTab.ResumeLayout(false); }

            // Move the Dashboard & History page in as the first
            // subtab. Remove (never Insert/RemoveAt pre-handle) is
            // the same operation InitHardwareHost uses.
            tabCollection.TabPages.Remove(dashboardTab);
            dashboardTab.BackColor = ThemeManager.Current.WindowBg;
            dashboardTab.Padding = new Padding(0);
            // Parent is null here, so this Text set cannot throw.
            dashboardTab.Text = HistorySubTabText();
            _historyRecoveryTabs.TabPages.Add(dashboardTab);
            _historyRecoveryTabs.TabPages.Add(_restoreUndoSubTab);
            // Default: Restore & Undo (see class summary - keeps
            // the untouched Overview restore link landing as
            // before). Sidebar users can switch to History in one
            // click; the View menu opens History directly.
            _historyRecoveryTabs.SelectedTab = _restoreUndoSubTab;
            _historyRecoveryTabs.SelectedIndexChanged += (s, e) =>
            {
                TabPage opened = _historyRecoveryTabs.SelectedTab;
                if (opened == null) return;
                AppLog.Info("panel", "open historyRecovery/" + opened.Name);
            };

            _historyRecoveryHostReady = true;
            RefreshHistoryRecoveryLanguage();
            sidebarNav.RefreshItems();
            AppLog.Info("ui", "Dashboard & History merged into History & Recovery host; subtabs=" +
                _historyRecoveryTabs.TabPages.Count +
                " mainTabs=" + tabCollection.TabPages.Count);
        }

        string HistoryRecoveryHostText()
        {
            return SoftwareText("historyRecoveryTab",
                IsVietnameseUi() ? "Lịch sử & Khôi phục" : "History & Recovery");
        }

        string HistorySubTabText()
        {
            return SoftwareText("historySubTab",
                IsVietnameseUi() ? "Lịch sử hệ thống & quét" : "System & Scan History");
        }

        string RestoreUndoSubTabText()
        {
            return SoftwareText("restoreUndoSubTab",
                IsVietnameseUi() ? "Khôi phục & Hoàn tác" : "Restore & Undo");
        }

        // Host + subtab titles follow the UI language. Translate()
        // skips the restoreUndoTab/dashboardTab keys (their
        // translation values are the old standalone names) and
        // calls this after the generic loop, for EN and VN alike.
        // Other languages use the translation keys above when
        // present, else English (same rule as Hardware).
        void RefreshHistoryRecoveryLanguage()
        {
            if (!_historyRecoveryHostReady) return;
            SafeSetTabText(restoreUndoTab, HistoryRecoveryHostText());
            if (_historyRecoveryTabs.TabPages.Contains(dashboardTab))
                dashboardTab.Text = HistorySubTabText();
            if (_restoreUndoSubTab != null &&
                _historyRecoveryTabs.TabPages.Contains(_restoreUndoSubTab))
                _restoreUndoSubTab.Text = RestoreUndoSubTabText();
            if (_historyRecoveryTabs.TabPages.Count > 0)
                FixTabHeaderWidth(_historyRecoveryTabs);
            UpdatePageTitle();
        }

        // Menu entry point that used to select the standalone
        // Dashboard & History tab now opens the host on its
        // System & Scan History subtab (System History page).
        bool ShowSystemHistorySubTab()
        {
            if (!_historyRecoveryHostReady)
            {
                if (dashboardTab == null ||
                    !tabCollection.TabPages.Contains(dashboardTab)) return false;
                tabCollection.SelectedTab = dashboardTab;
                if (_dashboardPanel != null) _dashboardPanel.ShowSystemHistory();
                return tabCollection.SelectedTab == dashboardTab;
            }
            if (!_historyRecoveryTabs.TabPages.Contains(dashboardTab) ||
                !tabCollection.TabPages.Contains(restoreUndoTab))
                return false;
            tabCollection.SelectedTab = restoreUndoTab;
            _historyRecoveryTabs.SelectedTab = dashboardTab;
            if (_dashboardPanel != null) _dashboardPanel.ShowSystemHistory();
            return tabCollection.SelectedTab == restoreUndoTab &&
                   _historyRecoveryTabs.SelectedTab == dashboardTab;
        }

        // Deep link to the Scan History Timeline page of the
        // System & Scan History subtab.
        bool ShowScanHistorySubTab()
        {
            if (!_historyRecoveryHostReady)
            {
                if (dashboardTab == null ||
                    !tabCollection.TabPages.Contains(dashboardTab)) return false;
                tabCollection.SelectedTab = dashboardTab;
                if (_dashboardPanel != null) _dashboardPanel.ShowScanHistory();
                return tabCollection.SelectedTab == dashboardTab;
            }
            if (!_historyRecoveryTabs.TabPages.Contains(dashboardTab) ||
                !tabCollection.TabPages.Contains(restoreUndoTab))
                return false;
            tabCollection.SelectedTab = restoreUndoTab;
            _historyRecoveryTabs.SelectedTab = dashboardTab;
            if (_dashboardPanel != null) _dashboardPanel.ShowScanHistory();
            return tabCollection.SelectedTab == restoreUndoTab &&
                   _historyRecoveryTabs.SelectedTab == dashboardTab;
        }

        // Deep link to the Restore & Undo subtab (Undo History /
        // Global Restore Defaults / System Restore Points).
        bool ShowRestoreUndoSubTab()
        {
            if (!_historyRecoveryHostReady)
            {
                if (restoreUndoTab == null ||
                    !tabCollection.TabPages.Contains(restoreUndoTab)) return false;
                tabCollection.SelectedTab = restoreUndoTab;
                return tabCollection.SelectedTab == restoreUndoTab;
            }
            if (_restoreUndoSubTab == null ||
                !_historyRecoveryTabs.TabPages.Contains(_restoreUndoSubTab) ||
                !tabCollection.TabPages.Contains(restoreUndoTab))
                return false;
            tabCollection.SelectedTab = restoreUndoTab;
            _historyRecoveryTabs.SelectedTab = _restoreUndoSubTab;
            return tabCollection.SelectedTab == restoreUndoTab &&
                   _historyRecoveryTabs.SelectedTab == _restoreUndoSubTab;
        }
    }
}
