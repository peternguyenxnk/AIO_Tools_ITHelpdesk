using System;
using System.Drawing;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Hardware host (owner merge, 2026-12-19): the former standalone
    /// Hardware Diagnostics tab lives inside the Hardware tab as a
    /// subtab, so the sidebar shows ONE "Hardware" entry
    /// (nav 30 -> 29) with subtabs "Inventory" | "Diagnostics" |
    /// "Disk Health" (the central About tab is injected first,
    /// before all three, and Inventory stays the default; see
    /// MainForm.AboutTabs.cs).
    ///
    /// Architecture (host wrapper, no feature rewrite, same pattern
    /// as MainForm.AppsStartup.cs):
    /// - The host page keeps its internal name indiciumTab, so nav
    ///   order, the Chip glyph, module classification (Monitoring)
    ///   and saved state are unchanged; its display text stays
    ///   Hardware / Phần cứng via the indiciumTab translation.
    /// - "Inventory" is a new subtab page holding the existing
    ///   HardwarePanel reparented unchanged: header, Refresh /
    ///   Save Report / Copy All toolbar, its seven grouped subtabs
    ///   (Overview / CPU / RAM / Storage / Graphics &amp; Board /
    ///   Network &amp; Devices / Battery &amp; Power), status line,
    ///   hover tips, theme and typography. The hidden designer
    ///   controls stay in the host page behind the inner tabs
    ///   (Visible=false), so the legacy tree/save/copy handlers
    ///   and translations keep working exactly as before.
    /// - "Diagnostics" IS the diagnosticsTab page itself, moved
    ///   from tabCollection into the inner MoonTabs. The
    ///   DiagnosticsPanel inside it (six classified sections:
    ///   Profiles, CPU &amp; RAM Stress, Disk &amp; SMART,
    ///   Network &amp; Battery, GPU &amp; 2D Render, Peripherals,
    ///   plus results table, log, cancel/export/clear) keeps its
    ///   parent, handlers and i18n names.
    /// - Disable gate composes: DisableIndicium removes only the
    ///   Inventory subtab (and the tray Hardware item); Diagnostics
    ///   stays reachable in the host. There is no disable gate for
    ///   Diagnostics today; the host leaves the sidebar only when
    ///   every functional subtab is gone - About alone does not
    ///   keep it.
    /// - Deep links (menu Tools, tray, Overview widget, playbook
    ///   step, HardwarePanel Storage buttons) open the host on the
    ///   correct subtab via ShowHardwareInventorySubTab /
    ///   ShowDiagnosticsSubTab.
    /// </summary>
    public sealed partial class MainForm {
        MoonTabs _hardwareTabs;
        TabPage _hardwareInventorySubTab;
        TabPage _diskHealthSubTab;
        HardwarePanel _hardwarePanel;
        DiskHealthPanel _diskHealthPanel;
        bool _hardwareHostReady;

        void InitHardwareHost()
        {
            if (_hardwareHostReady) return;
            if (indiciumTab == null || _hardwarePanel == null ||
                diagnosticsTab == null ||
                !tabCollection.TabPages.Contains(indiciumTab) ||
                !tabCollection.TabPages.Contains(diagnosticsTab))
            {
                // A failed panel init must never blank the other
                // one: leave both standalone tabs as they are.
                AppLog.Warn("ui", "Hardware host not built (indicium=" +
                    (indiciumTab != null) + " panel=" +
                    (_hardwarePanel != null) + " diagnostics=" +
                    (diagnosticsTab != null) + "); tabs left standalone");
                return;
            }

            _hardwareInventorySubTab = new TabPage
            {
                Name = "hardwareInventorySubTab",
                AutoScroll = false,
                Padding = new Padding(0),
                BackColor = ThemeManager.Current.WindowBg
            };
            // Text BEFORE Add: a detached page's Text setter only
            // stores the value (phantom-page / index -1 rule).
            _hardwareInventorySubTab.Text = HardwareInventorySubTabText();
            _hardwarePanel.Dock = DockStyle.Fill;
            // Reparents the panel out of the host page unchanged.
            _hardwareInventorySubTab.Controls.Add(_hardwarePanel);

            _hardwareTabs = new MoonTabs
            {
                Name = "hardwareTabs",
                Dock = DockStyle.Fill,
                Padding = new Point(0, 0),
                SizeMode = TabSizeMode.Fixed,
                Font = Typography.Get(10f, Typography.Weight.Semibold),
                BackColor = ThemeManager.Current.WindowBg,
                ForeColor = ThemeManager.Current.TextPrimary
            };
            _hardwareTabs.TabPages.Add(_hardwareInventorySubTab);

            // Put the inner tabs into the host FIRST, so Inventory
            // is never left parentless if the Diagnostics move
            // below were to fail (SafeInit would log and continue).
            // Hidden designer controls stay behind the inner tabs.
            indiciumTab.SuspendLayout();
            try
            {
                indiciumTab.AutoScroll = false;
                indiciumTab.Padding = new Padding(0);
                indiciumTab.Controls.Add(_hardwareTabs);
                _hardwareTabs.BringToFront();
            }
            finally { indiciumTab.ResumeLayout(false); }

            // Move the Diagnostics page in as the second subtab.
            // Remove (never Insert/RemoveAt pre-handle) is the same
            // operation InitAppsStartupHost uses for startupTab.
            tabCollection.TabPages.Remove(diagnosticsTab);
            diagnosticsTab.BackColor = ThemeManager.Current.WindowBg;
            // Parent is null here, so this Text set cannot throw.
            diagnosticsTab.Text = HardwareDiagnosticsSubTabText();
            _hardwareTabs.TabPages.Add(diagnosticsTab);

            // Disk Health subtab (read-only wear/health, own panel).
            _diskHealthPanel = new DiskHealthPanel { Dock = DockStyle.Fill };
            _diskHealthSubTab = new TabPage
            {
                Name = "diskHealthSubTab",
                AutoScroll = false,
                Padding = new Padding(0),
                BackColor = ThemeManager.Current.WindowBg
            };
            _diskHealthSubTab.Text = DiskHealthSubTabText();
            _diskHealthSubTab.Controls.Add(_diskHealthPanel);
            _hardwareTabs.TabPages.Add(_diskHealthSubTab);
            _hardwareTabs.SelectedIndex = 0;
            _hardwareTabs.SelectedIndexChanged += (s, e) =>
            {
                TabPage opened = _hardwareTabs.SelectedTab;
                if (opened == null) return;
                AppLog.Info("panel", "open hardware/" + opened.Name);
            };

            _hardwareHostReady = true;
            RefreshHardwareLanguage();
            AppLog.Info("ui", "Hardware Diagnostics merged into Hardware host; subtabs=" +
                _hardwareTabs.TabPages.Count +
                " mainTabs=" + tabCollection.TabPages.Count);
        }

        string HardwareHostText()
        {
            return SoftwareText("indiciumTab",
                IsVietnameseUi() ? "Phần cứng" : I18n.T("Hardware"));
        }

        string HardwareInventorySubTabText()
        {
            return SoftwareText("hardwareInventorySubTab",
                IsVietnameseUi() ? "Kiểm kê" : "Inventory");
        }

        string DiskHealthSubTabText()
        {
            return IsVietnameseUi() ? "Sức khỏe ổ cứng"
                : OptionsHelper.CurrentOptions != null &&
                  OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.CN
                    ? "磁盘健康" : "Disk Health";
        }

        string HardwareDiagnosticsSubTabText()
        {
            return SoftwareText("hardwareDiagnosticsSubTab",
                IsVietnameseUi() ? "Chẩn đoán" : "Diagnostics");
        }

        // Host + subtab titles follow the UI language. Translate()
        // skips the diagnosticsTab key (its translation value is
        // the old standalone "Hardware Diagnostics" name) and calls
        // this after the generic loop, for EN and VN alike. Other
        // languages use the translation keys above when present,
        // else English (same rule as Apps & Startup).
        void RefreshHardwareLanguage()
        {
            if (!_hardwareHostReady) return;
            SafeSetTabText(indiciumTab, HardwareHostText());
            if (_hardwareInventorySubTab != null &&
                _hardwareTabs.TabPages.Contains(_hardwareInventorySubTab))
                _hardwareInventorySubTab.Text = HardwareInventorySubTabText();
            if (_hardwareTabs.TabPages.Contains(diagnosticsTab))
                diagnosticsTab.Text = HardwareDiagnosticsSubTabText();
            if (_diskHealthSubTab != null &&
                _hardwareTabs.TabPages.Contains(_diskHealthSubTab))
                _diskHealthSubTab.Text = DiskHealthSubTabText();
            if (_hardwareTabs.TabPages.Count > 0)
                FixTabHeaderWidth(_hardwareTabs);
            UpdatePageTitle();
        }

        // DisableIndicium removes only the Inventory subtab;
        // Diagnostics stays reachable in the host. The host itself
        // is removed only when empty.
        void RemoveHardwareInventorySubTab()
        {
            if (!_hardwareHostReady)
            {
                tabCollection.TabPages.Remove(indiciumTab);
                return;
            }
            if (_hardwareInventorySubTab != null &&
                _hardwareTabs.TabPages.Contains(_hardwareInventorySubTab))
                _hardwareTabs.TabPages.Remove(_hardwareInventorySubTab);
            RemoveHardwareHostIfEmpty();
        }

        void RemoveHardwareHostIfEmpty()
        {
            // About is first in the strip: it neither keeps the
            // host alive on its own nor is a valid fallback
            // selection (SelectedIndex = 0 would land on About).
            if (NonAboutTabCount(_hardwareTabs) == 0 &&
                tabCollection.TabPages.Contains(indiciumTab))
            {
                tabCollection.TabPages.Remove(indiciumTab);
                sidebarNav.RefreshItems();
            }
            else if (_hardwareTabs.TabPages.Count > 0)
            {
                // Keep a valid functional subtab selected.
                if (_hardwareTabs.SelectedIndex < 0)
                {
                    TabPage first = FirstNonAboutPage(_hardwareTabs);
                    if (first != null) _hardwareTabs.SelectedTab = first;
                }
                FixTabHeaderWidth(_hardwareTabs);
            }
        }

        // Tray entry point that used to select the standalone
        // Hardware tab now opens the host on its Inventory subtab.
        // Returns false when that subtab is disabled.
        bool ShowHardwareInventorySubTab()
        {
            if (!_hardwareHostReady)
            {
                if (!tabCollection.TabPages.Contains(indiciumTab)) return false;
                tabCollection.SelectedTab = indiciumTab;
                return tabCollection.SelectedTab == indiciumTab;
            }
            if (!_hardwareTabs.TabPages.Contains(_hardwareInventorySubTab) ||
                !tabCollection.TabPages.Contains(indiciumTab))
                return false;
            tabCollection.SelectedTab = indiciumTab;
            _hardwareTabs.SelectedTab = _hardwareInventorySubTab;
            return tabCollection.SelectedTab == indiciumTab &&
                   _hardwareTabs.SelectedTab == _hardwareInventorySubTab;
        }

        // Menu / Overview / playbook / HardwarePanel entry points
        // that used to select the standalone Hardware Diagnostics
        // tab now open the host on its Diagnostics subtab.
        bool ShowDiagnosticsSubTab()
        {
            if (!_hardwareHostReady)
            {
                if (diagnosticsTab == null ||
                    !tabCollection.TabPages.Contains(diagnosticsTab)) return false;
                tabCollection.SelectedTab = diagnosticsTab;
                return tabCollection.SelectedTab == diagnosticsTab;
            }
            if (!_hardwareTabs.TabPages.Contains(diagnosticsTab) ||
                !tabCollection.TabPages.Contains(indiciumTab))
                return false;
            tabCollection.SelectedTab = indiciumTab;
            _hardwareTabs.SelectedTab = diagnosticsTab;
            return tabCollection.SelectedTab == indiciumTab &&
                   _hardwareTabs.SelectedTab == diagnosticsTab;
        }
    }
}
