using System;
using System.Drawing;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Apps &amp; Startup host (owner merge, 2026-12-19): the former
    /// standalone Startup tab lives inside the Uninstall Software tab
    /// as a subtab, so the sidebar shows ONE "Apps &amp; Startup" entry
    /// (nav 31 -&gt; 30) with subtabs "Installed Apps" | "Startup Apps"
    /// (the central About tab is injected first, before both, and
    /// Installed Apps stays the default; see MainForm.AboutTabs.cs).
    ///
    /// Architecture (host wrapper, no feature rewrite):
    /// - The host page keeps its internal name modernAppsTab, so nav
    ///   order, glyphs, module classification and saved state are
    ///   unchanged; only its display text becomes Apps &amp; Startup.
    /// - "Installed Apps" is a new subtab page holding the existing
    ///   uninstall root panel (_uninstallSoftwareRoot) reparented
    ///   unchanged: search, list, sort, toolbar, footer, handlers.
    /// - "Startup Apps" IS the designer startupTab page itself, moved
    ///   from tabCollection into the inner MoonTabs. Every startup
    ///   control (search / filter / status / sort, cards panel,
    ///   backup strip, footer, hover tips) keeps its parent, handlers
    ///   and i18n names, and LayoutStartupTab keeps measuring
    ///   startupTab.ClientSize - now the subtab size.
    /// - Disable/OS gates compose: removing one subtab never removes
    ///   the other; the host leaves the sidebar only when both
    ///   functional subtabs are gone - About alone does not keep it
    ///   (see RemoveInstalledAppsSubTab / RemoveStartupAppsSubTab).
    /// </summary>
    public sealed partial class MainForm {
        MoonTabs _appsStartupTabs;
        TabPage _installedAppsSubTab;
        bool _appsStartupHostReady;

        void InitAppsStartupHost()
        {
            if (_appsStartupHostReady) return;
            if (_uninstallSoftwareRoot == null) return;

            _installedAppsSubTab = new TabPage
            {
                Name = "installedAppsSubTab",
                AutoScroll = false,
                Padding = new Padding(0),
                BackColor = ThemeManager.Current.WindowBg
            };
            // Text BEFORE Add: a detached page's Text setter only
            // stores the value (phantom-page / index -1 rule).
            _installedAppsSubTab.Text = InstalledAppsSubTabText();
            _uninstallSoftwareRoot.Dock = DockStyle.Fill;
            _installedAppsSubTab.Controls.Add(_uninstallSoftwareRoot);

            _appsStartupTabs = new MoonTabs
            {
                Name = "appsStartupTabs",
                Dock = DockStyle.Fill,
                Padding = new Point(0, 0),
                SizeMode = TabSizeMode.Fixed,
                Font = Typography.Get(10f, Typography.Weight.Semibold),
                BackColor = ThemeManager.Current.WindowBg,
                ForeColor = ThemeManager.Current.TextPrimary
            };
            _appsStartupTabs.TabPages.Add(_installedAppsSubTab);

            // Put the inner tabs into the host FIRST, so Installed
            // Apps is never left parentless if the Startup move
            // below were to fail (SafeInit would log and continue).
            modernAppsTab.SuspendLayout();
            try
            {
                modernAppsTab.AutoScroll = false;
                modernAppsTab.Padding = new Padding(0);
                modernAppsTab.Controls.Clear();
                modernAppsTab.Controls.Add(_appsStartupTabs);
            }
            finally { modernAppsTab.ResumeLayout(false); }

            // Move the designer Startup page in as the second subtab.
            // Remove (never Insert/RemoveAt pre-handle) is the same
            // operation CombineGeneralAndWindowsFeatures uses.
            if (tabCollection.TabPages.Contains(startupTab))
                tabCollection.TabPages.Remove(startupTab);
            startupTab.BackColor = ThemeManager.Current.WindowBg;
            // Parent is null here, so this Text set cannot throw.
            startupTab.Text = StartupAppsSubTabText();
            _appsStartupTabs.TabPages.Add(startupTab);
            _appsStartupTabs.SelectedIndex = 0;
            _appsStartupTabs.SelectedIndexChanged += (s, e) =>
            {
                TabPage opened = _appsStartupTabs.SelectedTab;
                if (opened == null) return;
                AppLog.Info("panel", "open appsStartup/" + opened.Name);
                // Startup controls are positioned by LayoutStartupTab
                // against the page size; re-run it on subtab switch
                // (the page Layout event also fires on resize).
                if (opened == startupTab) LayoutStartupTab();
            };

            _appsStartupHostReady = true;
            RefreshAppsStartupLanguage();
            AppLog.Info("ui", "Startup merged into Apps & Startup host; subtabs=" +
                _appsStartupTabs.TabPages.Count +
                " mainTabs=" + tabCollection.TabPages.Count);
        }

        string AppsStartupHostText()
        {
            return SoftwareText("appsStartupTab",
                IsVietnameseUi() ? "Ứng dụng & Khởi động" : "Apps & Startup");
        }

        string InstalledAppsSubTabText()
        {
            return SoftwareText("installedAppsSubTab",
                IsVietnameseUi() ? "Ứng dụng đã cài đặt" : "Installed Apps");
        }

        string StartupAppsSubTabText()
        {
            return SoftwareText("startupAppsSubTab",
                IsVietnameseUi() ? "Ứng dụng khởi động" : "Startup Apps");
        }

        // Host + subtab titles follow the UI language. Translate()
        // skips the modernAppsTab/startupTab keys (their translation
        // values are the old standalone names) and calls this after
        // the generic loop, for EN and VN alike. Other languages use
        // the translation keys above when present, else English.
        void RefreshAppsStartupLanguage()
        {
            if (!_appsStartupHostReady) return;
            SafeSetTabText(modernAppsTab, AppsStartupHostText());
            if (_installedAppsSubTab != null &&
                _appsStartupTabs.TabPages.Contains(_installedAppsSubTab))
                _installedAppsSubTab.Text = InstalledAppsSubTabText();
            if (_appsStartupTabs.TabPages.Contains(startupTab))
                startupTab.Text = StartupAppsSubTabText();
            if (_appsStartupTabs.TabPages.Count > 0)
                FixTabHeaderWidth(_appsStartupTabs);
            UpdatePageTitle();
        }

        // OS / disable gates for Uninstall Software remove only the
        // Installed Apps subtab; Startup Apps stays reachable in the
        // host. The host itself is removed only when empty.
        void RemoveInstalledAppsSubTab()
        {
            if (!_appsStartupHostReady)
            {
                tabCollection.TabPages.Remove(modernAppsTab);
                return;
            }
            if (_installedAppsSubTab != null &&
                _appsStartupTabs.TabPages.Contains(_installedAppsSubTab))
                _appsStartupTabs.TabPages.Remove(_installedAppsSubTab);
            RemoveAppsStartupHostIfEmpty();
        }

        // DisableStartupTool removes only the Startup Apps subtab;
        // Installed Apps stays reachable in the host.
        void RemoveStartupAppsSubTab()
        {
            if (!_appsStartupHostReady)
            {
                tabCollection.TabPages.Remove(startupTab);
                return;
            }
            if (_appsStartupTabs.TabPages.Contains(startupTab))
                _appsStartupTabs.TabPages.Remove(startupTab);
            RemoveAppsStartupHostIfEmpty();
        }

        void RemoveAppsStartupHostIfEmpty()
        {
            // About is first in the strip: it neither keeps the
            // host alive on its own nor is a valid fallback
            // selection (SelectedIndex = 0 would land on About).
            if (NonAboutTabCount(_appsStartupTabs) == 0 &&
                tabCollection.TabPages.Contains(modernAppsTab))
            {
                tabCollection.TabPages.Remove(modernAppsTab);
                sidebarNav.RefreshItems();
            }
            else if (_appsStartupTabs.TabPages.Count > 0)
            {
                // Keep a valid functional subtab selected.
                if (_appsStartupTabs.SelectedIndex < 0)
                {
                    TabPage first = FirstNonAboutPage(_appsStartupTabs);
                    if (first != null) _appsStartupTabs.SelectedTab = first;
                }
                FixTabHeaderWidth(_appsStartupTabs);
            }
        }

        // Tray / playbook entry points that used to select the
        // standalone Startup tab now open the host on its Startup
        // Apps subtab. Returns false when that subtab is disabled.
        bool ShowStartupAppsSubTab()
        {
            if (!_appsStartupHostReady)
            {
                if (!tabCollection.TabPages.Contains(startupTab)) return false;
                tabCollection.SelectedTab = startupTab;
                return tabCollection.SelectedTab == startupTab;
            }
            if (!_appsStartupTabs.TabPages.Contains(startupTab) ||
                !tabCollection.TabPages.Contains(modernAppsTab))
                return false;
            tabCollection.SelectedTab = modernAppsTab;
            _appsStartupTabs.SelectedTab = startupTab;
            LayoutStartupTab();
            return tabCollection.SelectedTab == modernAppsTab &&
                   _appsStartupTabs.SelectedTab == startupTab;
        }
    }
}
