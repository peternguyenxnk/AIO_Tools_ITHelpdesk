using System;
using System.Drawing;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Network host (owner merge, 2026-12-19): the former standalone
    /// Network Monitor and Hosts tabs live inside the Network tab as
    /// subtabs, so the sidebar shows ONE "Network" entry
    /// (nav 29 -&gt; 27) with subtabs "Toolbox" | "Monitor" | "Hosts"
    /// (the central About tab is injected first, before all three,
    /// and Toolbox stays the default; see MainForm.AboutTabs.cs).
    ///
    /// Architecture (host wrapper, no feature rewrite, same pattern
    /// as MainForm.Hardware.cs / MainForm.AppsStartup.cs):
    /// - The host page keeps its internal name pingerTab, so nav
    ///   order, the Pulse glyph, module classification (Monitoring)
    ///   and saved state are unchanged; its display text stays
    ///   Network / Mạng via the pingerTab translation.
    /// - "Toolbox" is a new subtab page holding the existing
    ///   netTools MoonTabs reparented unchanged: DNS switcher page,
    ///   Pinger page and the Tools page (NetworkToolsPanel with
    ///   Overview / Traceroute / DNS Lookup / Port Checker /
    ///   Quick Fix / Public IP / Speed Test / Wake-on-LAN /
    ///   Scan History). Every control keeps its parent, handlers,
    ///   hover tips and i18n names.
    /// - "Monitor" IS the networkMonitorTab page itself, moved from
    ///   tabCollection into the inner MoonTabs. The
    ///   NetworkMonitorPanel inside it (Adapters + throughput
    ///   chart, Connections, Listening Ports, Process Sockets, ARP,
    ///   DNS Cache, Wi-Fi Analyzer, LAN Scanner, live 2 s
    ///   auto-refresh, filter and actions) keeps its parent,
    ///   handlers and i18n names.
    /// - "Hosts" IS the designer hostsEditorTab page itself, moved
    ///   the same way. The hosts editor (entries list, add/remove/
    ///   block, search, lock/read-only, backup-before-overwrite,
    ///   restore default) keeps its parent, handlers and i18n
    ///   names, and LayoutHostsTab keeps measuring
    ///   hostsEditorTab.ClientSize - now the subtab size.
    /// - Disable gates compose: DisablePinger removes only the
    ///   Toolbox subtab (and the tray Network item);
    ///   DisableHostsEditor removes only the Hosts subtab (and the
    ///   tray Hosts item). There is no disable gate for Monitor
    ///   today; the host leaves the sidebar only when every
    ///   functional subtab is gone - About alone does not keep it.
    /// - Deep links (menu Tools, tray Network/Hosts, Overview
    ///   widget, playbook steps, NetworkToolsPanel LAN/Wi-Fi/
    ///   Connections buttons) open the host on the correct subtab
    ///   via ShowNetworkToolboxSubTab / ShowNetworkMonitorSubTab /
    ///   ShowHostsSubTab.
    /// - Failsafe: if any of the three pages/panels failed to
    ///   initialise, nothing is moved and all three tabs stay
    ///   standalone exactly as before.
    /// </summary>
    public sealed partial class MainForm {
        MoonTabs _networkTabs;
        TabPage _networkToolboxSubTab;
        bool _networkHostReady;

        void InitNetworkHost()
        {
            if (_networkHostReady) return;
            if (pingerTab == null || netTools == null ||
                networkMonitorTab == null || _networkMonitorPanel == null ||
                hostsEditorTab == null ||
                !tabCollection.TabPages.Contains(pingerTab) ||
                !tabCollection.TabPages.Contains(networkMonitorTab) ||
                !tabCollection.TabPages.Contains(hostsEditorTab))
            {
                // A failed panel init must never blank the others:
                // leave all three standalone tabs as they are.
                AppLog.Warn("ui", "Network host not built (pinger=" +
                    (pingerTab != null) + " netTools=" +
                    (netTools != null) + " monitor=" +
                    (networkMonitorTab != null) + " monitorPanel=" +
                    (_networkMonitorPanel != null) + " hosts=" +
                    (hostsEditorTab != null) + "); tabs left standalone");
                return;
            }

            _networkToolboxSubTab = new TabPage
            {
                Name = "networkToolboxSubTab",
                AutoScroll = false,
                Padding = new Padding(0),
                BackColor = ThemeManager.Current.WindowBg
            };
            // Text BEFORE Add: a detached page's Text setter only
            // stores the value (phantom-page / index -1 rule).
            _networkToolboxSubTab.Text = NetworkToolboxSubTabText();
            netTools.Dock = DockStyle.Fill;
            // Reparents netTools (DNS | Pinger | Tools) unchanged.
            _networkToolboxSubTab.Controls.Add(netTools);

            _networkTabs = new MoonTabs
            {
                Name = "networkTabs",
                Dock = DockStyle.Fill,
                Padding = new Point(0, 0),
                SizeMode = TabSizeMode.Fixed,
                Font = Typography.Get(10f, Typography.Weight.Semibold),
                BackColor = ThemeManager.Current.WindowBg,
                ForeColor = ThemeManager.Current.TextPrimary
            };
            _networkTabs.TabPages.Add(_networkToolboxSubTab);

            // Put the inner tabs into the host FIRST, so Toolbox is
            // never left parentless if a move below were to fail
            // (SafeInit would log and continue).
            pingerTab.SuspendLayout();
            try
            {
                pingerTab.AutoScroll = false;
                pingerTab.Padding = new Padding(0);
                pingerTab.Controls.Add(_networkTabs);
                _networkTabs.BringToFront();
            }
            finally { pingerTab.ResumeLayout(false); }

            // Move the Monitor page in as the second subtab.
            // Remove (never Insert/RemoveAt pre-handle) is the same
            // operation InitHardwareHost uses for diagnosticsTab.
            tabCollection.TabPages.Remove(networkMonitorTab);
            networkMonitorTab.BackColor = ThemeManager.Current.WindowBg;
            // Parent is null here, so this Text set cannot throw.
            networkMonitorTab.Text = NetworkMonitorSubTabText();
            _networkTabs.TabPages.Add(networkMonitorTab);

            // Move the Hosts page in as the third subtab, the same
            // way InitAppsStartupHost moves startupTab.
            tabCollection.TabPages.Remove(hostsEditorTab);
            hostsEditorTab.BackColor = ThemeManager.Current.WindowBg;
            hostsEditorTab.Text = NetworkHostsSubTabText();
            _networkTabs.TabPages.Add(hostsEditorTab);

            _networkTabs.SelectedIndex = 0;
            _networkTabs.SelectedIndexChanged += (s, e) =>
            {
                TabPage opened = _networkTabs.SelectedTab;
                if (opened == null) return;
                AppLog.Info("panel", "open network/" + opened.Name);
                // Hosts controls are positioned by LayoutHostsTab
                // against the page size; re-run it on subtab switch
                // (the page Layout event also fires on resize).
                if (opened == hostsEditorTab) LayoutHostsTab();
            };

            _networkHostReady = true;
            RefreshNetworkLanguage();
            AppLog.Info("ui", "Network Monitor + Hosts merged into Network host; subtabs=" +
                _networkTabs.TabPages.Count +
                " mainTabs=" + tabCollection.TabPages.Count);
        }

        string NetworkHostText()
        {
            return SoftwareText("pingerTab",
                IsVietnameseUi() ? "Mạng" : "Network");
        }

        string NetworkToolboxSubTabText()
        {
            return SoftwareText("networkToolboxSubTab",
                IsVietnameseUi() ? "Hộp công cụ" : "Toolbox");
        }

        string NetworkMonitorSubTabText()
        {
            return SoftwareText("networkMonitorSubTab",
                IsVietnameseUi() ? "Giám sát" : "Monitor");
        }

        string NetworkHostsSubTabText()
        {
            return SoftwareText("hostsEditorSubTab", "Hosts");
        }

        // Host + subtab titles follow the UI language. Translate()
        // skips the networkMonitorTab / networkToolboxSubTab /
        // networkMonitorSubTab / hostsEditorSubTab keys (the first
        // value is the old standalone "Network Monitor" name) and
        // calls this after the generic loop, for EN and VN alike.
        // Other languages use the translation keys above when
        // present, else English (same rule as Hardware).
        void RefreshNetworkLanguage()
        {
            if (!_networkHostReady) return;
            SafeSetTabText(pingerTab, NetworkHostText());
            if (_networkToolboxSubTab != null &&
                _networkTabs.TabPages.Contains(_networkToolboxSubTab))
                _networkToolboxSubTab.Text = NetworkToolboxSubTabText();
            if (networkMonitorTab != null &&
                _networkTabs.TabPages.Contains(networkMonitorTab))
                networkMonitorTab.Text = NetworkMonitorSubTabText();
            if (_networkTabs.TabPages.Contains(hostsEditorTab))
                hostsEditorTab.Text = NetworkHostsSubTabText();
            // The inner Tools page (NetworkToolsPanel) is labelled
            // "Tools" so it is not confused with the outer Toolbox
            // subtab that also holds the DNS and Pinger pages.
            if (_networkToolsPage != null &&
                netTools.TabPages.Contains(_networkToolsPage))
                _networkToolsPage.Text =
                    IsVietnameseUi() ? "Công cụ" : "Tools";
            if (_networkTabs.TabPages.Count > 0)
                FixTabHeaderWidth(_networkTabs);
            FixTabHeaderWidth(netTools);
            UpdatePageTitle();
        }

        // DisablePinger removes only the Toolbox subtab; Monitor
        // and Hosts stay reachable in the host. The host itself is
        // removed only when empty.
        void RemoveNetworkToolboxSubTab()
        {
            if (!_networkHostReady)
            {
                tabCollection.TabPages.Remove(pingerTab);
                return;
            }
            if (_networkToolboxSubTab != null &&
                _networkTabs.TabPages.Contains(_networkToolboxSubTab))
                _networkTabs.TabPages.Remove(_networkToolboxSubTab);
            RemoveNetworkHostIfEmpty();
        }

        // DisableHostsEditor removes only the Hosts subtab;
        // Toolbox and Monitor stay reachable in the host.
        void RemoveHostsSubTab()
        {
            if (!_networkHostReady)
            {
                tabCollection.TabPages.Remove(hostsEditorTab);
                return;
            }
            if (_networkTabs.TabPages.Contains(hostsEditorTab))
                _networkTabs.TabPages.Remove(hostsEditorTab);
            RemoveNetworkHostIfEmpty();
        }

        void RemoveNetworkHostIfEmpty()
        {
            // About is first in the strip: it neither keeps the
            // host alive on its own nor is a valid fallback
            // selection (SelectedIndex = 0 would land on About).
            if (NonAboutTabCount(_networkTabs) == 0 &&
                tabCollection.TabPages.Contains(pingerTab))
            {
                tabCollection.TabPages.Remove(pingerTab);
                sidebarNav.RefreshItems();
            }
            else if (_networkTabs.TabPages.Count > 0)
            {
                // Keep a valid functional subtab selected.
                if (_networkTabs.SelectedIndex < 0)
                {
                    TabPage first = FirstNonAboutPage(_networkTabs);
                    if (first != null) _networkTabs.SelectedTab = first;
                }
                FixTabHeaderWidth(_networkTabs);
            }
        }

        // True when the given page is the one the user is looking
        // at (host selected + that subtab selected; standalone
        // page selected in the failsafe layout).
        bool NetworkPageIsSelected(TabPage page)
        {
            if (page == null) return false;
            if (!_networkHostReady)
                return tabCollection.SelectedTab == page;
            return tabCollection.SelectedTab == pingerTab &&
                   _networkTabs.SelectedTab == page;
        }

        // Tray / menu entry points that used to select the
        // standalone Network tab now open the host on its Toolbox
        // subtab. openToolsPage also selects the inner Tools page
        // (NetworkToolsPanel: traceroute / lookup / port / quick
        // fix / public IP / speed / Wake-on-LAN / scan history);
        // the tray entry leaves the inner DNS/Pinger/Tools choice
        // as the user left it. Returns false when disabled.
        bool ShowNetworkToolboxSubTab(bool openToolsPage = false)
        {
            if (!_networkHostReady)
            {
                if (!tabCollection.TabPages.Contains(pingerTab)) return false;
                tabCollection.SelectedTab = pingerTab;
                if (openToolsPage && _networkToolsPage != null &&
                    netTools.TabPages.Contains(_networkToolsPage))
                    netTools.SelectedTab = _networkToolsPage;
                return tabCollection.SelectedTab == pingerTab;
            }
            if (!_networkTabs.TabPages.Contains(_networkToolboxSubTab) ||
                !tabCollection.TabPages.Contains(pingerTab))
                return false;
            tabCollection.SelectedTab = pingerTab;
            _networkTabs.SelectedTab = _networkToolboxSubTab;
            if (openToolsPage && _networkToolsPage != null &&
                netTools.TabPages.Contains(_networkToolsPage))
                netTools.SelectedTab = _networkToolsPage;
            return tabCollection.SelectedTab == pingerTab &&
                   _networkTabs.SelectedTab == _networkToolboxSubTab;
        }

        // Menu / Overview / playbook / NetworkToolsPanel entry
        // points that used to select the standalone Network
        // Monitor tab now open the host on its Monitor subtab,
        // optionally on one monitor section (lan / wifi /
        // connections / adapters / ports / processes / arp / dns).
        bool ShowNetworkMonitorSubTab(string section = null)
        {
            if (!_networkHostReady)
            {
                if (networkMonitorTab == null ||
                    !tabCollection.TabPages.Contains(networkMonitorTab))
                    return false;
                tabCollection.SelectedTab = networkMonitorTab;
                if (_networkMonitorPanel != null)
                    _networkMonitorPanel.ShowSection(section);
                return tabCollection.SelectedTab == networkMonitorTab;
            }
            if (!_networkTabs.TabPages.Contains(networkMonitorTab) ||
                !tabCollection.TabPages.Contains(pingerTab))
                return false;
            tabCollection.SelectedTab = pingerTab;
            _networkTabs.SelectedTab = networkMonitorTab;
            if (_networkMonitorPanel != null)
                _networkMonitorPanel.ShowSection(section);
            return tabCollection.SelectedTab == pingerTab &&
                   _networkTabs.SelectedTab == networkMonitorTab;
        }

        // Tray / menu entry points that used to select the
        // standalone Hosts tab now open the host on its Hosts
        // subtab. Returns false when that subtab is disabled.
        bool ShowHostsSubTab()
        {
            if (!_networkHostReady)
            {
                if (!tabCollection.TabPages.Contains(hostsEditorTab))
                    return false;
                tabCollection.SelectedTab = hostsEditorTab;
                LayoutHostsTab();
                return tabCollection.SelectedTab == hostsEditorTab;
            }
            if (!_networkTabs.TabPages.Contains(hostsEditorTab) ||
                !tabCollection.TabPages.Contains(pingerTab))
                return false;
            tabCollection.SelectedTab = pingerTab;
            _networkTabs.SelectedTab = hostsEditorTab;
            LayoutHostsTab();
            return tabCollection.SelectedTab == pingerTab &&
                   _networkTabs.SelectedTab == hostsEditorTab;
        }
    }
}
