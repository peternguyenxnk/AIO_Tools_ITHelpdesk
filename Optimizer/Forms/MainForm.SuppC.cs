using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>Supplementary batch C placement (no orphan top-level
    /// tabs; everything lives inside the regrouped UI11 hosts):
    /// - Autoruns-lite: Apps host, inside Apps &amp; Startup beside
    ///   Installed Apps | Startup Apps.
    /// - Wi-Fi analyzer: Network host, beside Toolbox | Monitor | Hosts.
    /// - Fast file search: Cleanup &amp; Files host, beside Cleanup |
    ///   File handling | Secure Erase.
    /// Runs after CombineNavigationWorkspaces and before
    /// InitAboutTabs, so the single global About tab per workspace
    /// is appended after these pages and covers them (see
    /// AboutContent.SuppC.cs). If a host was not built, that panel
    /// is skipped with a log line instead of becoming a stray
    /// top-level tab. Ctrl+K deep links route to host + subtab.</summary>
    public sealed partial class MainForm {
        TabPage _autorunsPage;
        TabPage _wifiAnalyzerPage;
        TabPage _fileSearchPage;
        AutorunsPanel _autorunsPanel;
        WifiAnalyzerPanel _wifiAnalyzerPanel;
        FastFileSearchPanel _fileSearchPanel;

        void InitSuppC()
        {
            // Autoruns-lite -> Apps & Startup subtabs.
            if (_appsStartupTabs != null) {
                _autorunsPanel = new AutorunsPanel();
                _autorunsPage = SuppCPage("autorunsLitePage", _autorunsPanel);
                _appsStartupTabs.TabPages.Add(_autorunsPage);
                RegisterSuppCLinks(_autorunsPage,
                    "autoruns", "autoruns-lite", "startup items",
                    "tự khởi động", "tu khoi dong", "自启动");
            } else AppLog.Warn("ui", "SuppC: Apps & Startup host missing; Autoruns-lite skipped");

            // Wi-Fi analyzer -> Network host subtabs.
            if (_networkTabs != null) {
                _wifiAnalyzerPanel = new WifiAnalyzerPanel();
                _wifiAnalyzerPage = SuppCPage("wifiAnalyzerPage", _wifiAnalyzerPanel);
                _networkTabs.TabPages.Add(_wifiAnalyzerPage);
                RegisterSuppCLinks(_wifiAnalyzerPage,
                    "wifi analyzer", "wi-fi analyzer", "wifi channels",
                    "phân tích wi-fi", "phan tich wifi", "kênh wi-fi", "Wi-Fi 分析");
            } else AppLog.Warn("ui", "SuppC: Network host missing; Wi-Fi analyzer skipped");

            // Fast file search -> Utilities & Files host subtabs.
            TabControl cleanupInner = InnerTabsOf(_cleanupFilesHostTab);
            if (cleanupInner != null) {
                _fileSearchPanel = new FastFileSearchPanel();
                _fileSearchPage = SuppCPage("fastFileSearchPage", _fileSearchPanel);
                cleanupInner.TabPages.Add(_fileSearchPage);
                RegisterSuppCLinks(_fileSearchPage,
                    "file search", "fast file search", "find file",
                    "tìm file", "tim file", "tìm tệp", "文件搜索");
            } else AppLog.Warn("ui", "SuppC: Utilities & Files host missing; file search skipped");

            RefreshSuppCLanguage();
        }


        // Explicit Ctrl+K entries: deep links alone only reroute an
        // existing entry, they do not make these pages findable.
        void AddSuppCPaletteEntries(List<CommandPaletteEntry> entries)
        {
            if (_autorunsPage != null)
                entries.Add(new CommandPaletteEntry {
                    Title = SuppCPanelBase.L3("Autoruns-lite", "Tự khởi động", "自启动项"),
                    Detail = SuppCPanelBase.L3("Apps & Startup", "Ứng dụng & Khởi động", "应用与启动"),
                    Keywords = "autoruns autoruns-lite startup items autostart run keys services tasks tu khoi dong",
                    Go = () => SelectWorkspacePage(_autorunsPage)
                });
            if (_wifiAnalyzerPage != null)
                entries.Add(new CommandPaletteEntry {
                    Title = SuppCPanelBase.L3("Wi-Fi Analyzer", "Phân tích Wi-Fi", "Wi-Fi 分析"),
                    Detail = SuppCPanelBase.L3("Network", "Mạng", "网络"),
                    Keywords = "wifi analyzer wi-fi channels congestion signal security phan tich wifi kenh wifi",
                    Go = () => SelectWorkspacePage(_wifiAnalyzerPage)
                });
            if (_fileSearchPage != null)
                entries.Add(new CommandPaletteEntry {
                    Title = SuppCPanelBase.L3("File Search", "Tìm file", "文件搜索"),
                    Detail = SuppCPanelBase.L3("Utilities & Files", "Tiện ích & Tệp", "实用工具与文件"),
                    Keywords = "file search fast file search find file tim file tim tep",
                    Go = () => SelectWorkspacePage(_fileSearchPage)
                });
        }

        TabPage SuppCPage(string name, Control panel)
        {
            var page = new TabPage {
                Name = name,
                AutoScroll = false,
                Padding = new Padding(0),
                BackColor = ThemeManager.Current.WindowBg
            };
            panel.Dock = DockStyle.Fill;
            page.Controls.Add(panel);
            return page;
        }

        static TabControl InnerTabsOf(TabPage host)
        {
            if (host == null) return null;
            foreach (Control child in host.Controls) {
                TabControl tabs = child as TabControl;
                if (tabs != null) return tabs;
            }
            return null;
        }

        void RegisterSuppCLinks(TabPage page, params string[] keys)
        {
            TabPage captured = page;
            Action go = () => SelectWorkspacePage(captured);
            foreach (string key in keys)
                CommandPaletteForm.RegisterDeepLink(key, go);
        }

        void RefreshSuppCLanguage()
        {
            if (_autorunsPage != null) {
                SafeSetTabText(_autorunsPage, SuppCPanelBase.L3(
                    "Autoruns-lite", "Tự khởi động", "自启动项"));
                _autorunsPanel.RefreshLanguage();
            }
            if (_wifiAnalyzerPage != null) {
                SafeSetTabText(_wifiAnalyzerPage, SuppCPanelBase.L3(
                    "Wi-Fi Analyzer", "Phân tích Wi-Fi", "Wi-Fi 分析"));
                _wifiAnalyzerPanel.RefreshLanguage();
            }
            if (_fileSearchPage != null) {
                SafeSetTabText(_fileSearchPage, SuppCPanelBase.L3(
                    "File Search", "Tìm file", "文件搜索"));
                _fileSearchPanel.RefreshLanguage();
            }
        }
    }
}
