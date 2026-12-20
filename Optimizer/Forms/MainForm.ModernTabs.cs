using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>Shared plumbing for the card-based Cleaner, Network and Hosts tabs.</summary>
    public sealed partial class MainForm {
        ToolTip _modernTips;

        static string T(string key, string fallback)
        {
            try
            {
                JObject list = (object)OptionsHelper.TranslationList as JObject;
                string value = list == null ? null : (string)list[key];
                return string.IsNullOrEmpty(value) ? fallback : value;
            }
            catch
            {
                return fallback;
            }
        }

        static void Place(Control c, int x, int y, int w, int h)
        {
            Rectangle r = new Rectangle(x, y, Math.Max(0, w), Math.Max(0, h));
            // Auto-sized controls must go through Bounds so DefaultLayout's cached anchor position is updated.
            if (c.AutoSize) { if (c.Location != r.Location || c.Size != r.Size) c.Bounds = r; }
            else LayoutUtil.Arrange(c, r);
        }

        static void Reparent(Control c, Control parent)
        {
            if (c.Parent == parent) return;
            if (c.Parent != null) c.Parent.Controls.Remove(c);
            c.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            c.Dock = DockStyle.None;
            parent.Controls.Add(c);
        }

        static int TextWidth(Control c)
        {
            return TextRenderer.MeasureText(c.Text, c.Font, Size.Empty, TextFormatFlags.NoPrefix).Width;
        }

        void UI(Action a)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(a); } catch (InvalidOperationException) { }
        }

        static CardPanel NewCard(Control parent)
        {
            CardPanel card = new CardPanel();
            parent.Controls.Add(card);
            return card;
        }

        static FluentLabel NewLabel(Control parent, float pt, Typography.Weight weight, LabelTone tone)
        {
            FluentLabel l = new FluentLabel(Typography.Get(pt, weight), tone) { AutoSize = false };
            parent.Controls.Add(l);
            return l;
        }

        static void SetCue(TextBox box, string text)
        {
            box.Tag = text;
            if (box.IsHandleCreated)
            {
                StartupNative.SendMessage(box.Handle, StartupNative.EM_SETCUEBANNER, (IntPtr)1, text);
                return;
            }
            EventHandler h = null;
            h = (s, e) =>
            {
                box.HandleCreated -= h;
                StartupNative.SendMessage(box.Handle, StartupNative.EM_SETCUEBANNER, (IntPtr)1, box.Tag as string ?? text);
            };
            box.HandleCreated += h;
        }

        static string CleanText(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            s = s.Replace("&&", "&").Replace("\r", string.Empty).Replace("\n", " ");
            while (s.Contains("  ")) s = s.Replace("  ", " ");
            return s.Trim().TrimStart('•').Trim();
        }

        /// <summary>Modern label that follows a (hidden) designer control's translated text.</summary>
        static FluentLabel Mirror(Control source, Control parent, float pt, Typography.Weight weight, LabelTone tone, Action changed = null)
        {
            FluentLabel l = NewLabel(parent, pt, weight, tone);
            l.Text = CleanText(source.Text);
            source.TextChanged += (s, e) =>
            {
                l.Text = CleanText(source.Text);
                if (changed != null) changed();
            };
            return l;
        }

        static LinkLabel NewLink(Control parent)
        {
            LinkLabel l = new LinkLabel
            {
                AutoSize = true,
                LinkBehavior = LinkBehavior.HoverUnderline,
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                UseMnemonic = false
            };
            parent.Controls.Add(l);
            return l;
        }

        static int WrapHeight(Control c, string text, int width)
        {
            return TextRenderer.MeasureText(text, c.Font, new Size(Math.Max(1, width), 0), TextFormatFlags.WordBreak).Height;
        }

        void InitModernTabs()
        {
            _modernTips = new ToolTip { InitialDelay = 400, ReshowDelay = 100, AutoPopDelay = 10000 };

            SafeInit("InitCleanerUi", InitCleanerUi);
            SafeInit("InitFileHandlesUi", InitFileHandlesUi);
            SafeInit("InitDiskActivityUi", InitDiskActivityUi);
            SafeInit("InitDnsUi", InitDnsUi);
            SafeInit("InitPingerUi", InitPingerUi);
            SafeInit("InitNetworkToolsUi", InitNetworkToolsUi);
            SafeInit("InitHostsUi", InitHostsUi);
            SafeInit("InitAppsUi", InitAppsUi);
            SafeInit("InitIntegratorUi", InitIntegratorUi);
            SafeInit("InitRegistryUi", InitRegistryUi);
            SafeInit("InitOptionsUi", InitOptionsUi);
            // CombineNavigationWorkspaces deliberately does NOT run
            // here: Secure Erase, Software License, Utilities and
            // Portable Apps are created later in the ctor, and
            // grouping before they exist silently left them (and
            // the whole Apps group) ungrouped. The ctor calls it
            // after those tabs exist, before SuppC/SetupNavigation/
            // About injection.
            SafeInit("RefreshModernTabStrings", RefreshModernTabStrings);
        }

        // ---- Combined navigation hosts (UI 1.1, issues 8-10) ----
        // Navigation wrapper only: the existing TabPages (and all code
        // behind them) are moved unchanged into an inner tab strip of
        // one host page, so the sidebar shows one entry per group.
        // Pages are found by their designer Name (plus the known
        // software/portable fields); a group with fewer than two
        // pages found is left exactly as it was.
        TabPage _cleanupFilesHostTab;
        TabPage _recoveryTab;
        TabPage _appsHostTab;
        TabPage _securityHostTab;
        Label _secureEraseWarning;

        static string NavL3(string en, string vi, string zh)
        {
            if (OptionsHelper.CurrentOptions != null &&
                OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.CN) return zh;
            if (OptionsHelper.CurrentOptions != null &&
                OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN) return vi;
            return en;
        }

        static string SecureEraseWarningText()
        {
            return NavL3(
                "!  SECURE ERASE: this section permanently destroys data. It is separate from Cleanup - check every target twice before confirming.",
                "!  XÓA AN TOÀN: mục này hủy dữ liệu vĩnh viễn. Nó tách riêng khỏi Dọn dẹp - kiểm tra kỹ từng mục tiêu hai lần trước khi xác nhận.",
                "!  安全擦除：此部分会永久销毁数据。它与清理分开 - 确认前请仔细核对每个目标两次。");
        }

        TabControl MainTabControl()
        {
            // Always the sidebar strip. Known constituent pages move
            // into inner strips during grouping, so deriving the main
            // strip from their Parent would return an inner strip on
            // the second grouping pass (10-group navigation).
            return tabCollection;
        }

        static TabPage FindMainPage(TabControl main, string[] names,
            string[] nameContains, List<TabPage> exclude)
        {
            foreach (TabPage page in main.TabPages)
            {
                if (exclude.Contains(page)) continue;
                foreach (string name in names)
                    if (string.Equals(page.Name, name, StringComparison.OrdinalIgnoreCase))
                        return page;
            }
            if (nameContains != null)
                foreach (TabPage page in main.TabPages)
                {
                    if (exclude.Contains(page)) continue;
                    string n = (page.Name ?? string.Empty).ToLowerInvariant();
                    bool all = true;
                    foreach (string part in nameContains)
                        if (!n.Contains(part)) { all = false; break; }
                    if (all) return page;
                }
            return null;
        }

        void CombineNavigationWorkspaces()
        {
            TabControl main = MainTabControl();
            if (main == null) return;
            if (_cleanupFilesHostTab != null && _appsHostTab != null &&
                main.TabPages.Contains(_cleanupFilesHostTab) &&
                main.TabPages.Contains(_appsHostTab))
            {
                // Hosts formed but constituent pages stranded on
                // the main strip (production screenshot): move
                // them into their hosts, never leave orphans.
                foreach (TabPage page in new[] { appsTab, modernAppsTab,
                    softwareLicenseTab, portableAppsTab, _microsoft365Tab })
                    if (page != null && main.TabPages.Contains(page))
                        MovePageToGroup(_appsHostTab, page, null);
                foreach (TabPage page in new[] { cleanerTab,
                    fileHandlesTab, secureEraseTab, registryFixerTab,
                    integratorTab })
                    if (page != null && main.TabPages.Contains(page))
                        MovePageToGroup(_cleanupFilesHostTab, page, null);
                if (utilitiesTab != null &&
                    main.TabPages.Contains(utilitiesTab))
                    main.TabPages.Remove(utilitiesTab);
                return;
            }
            // Repair path: hosts that exist but fell off the main
            // strip go back on it (production menu screenshot).
            if (_cleanupFilesHostTab != null &&
                !main.TabPages.Contains(_cleanupFilesHostTab))
                main.TabPages.Add(_cleanupFilesHostTab);
            if (_appsHostTab != null &&
                !main.TabPages.Contains(_appsHostTab))
                main.TabPages.Add(_appsHostTab);

            // Issue 8: Cleanup + File handling + Secure Erase.
            List<TabPage> cleanup = new List<TabPage>();
            TabPage cleaner = FindMainPage(main,
                new[] { "cleanerTab", "cleanupTab", "cleanTab" },
                new[] { "clean" }, cleanup);
            if (cleaner == null) cleaner = cleanerTab;
            if (cleaner != null) cleanup.Add(cleaner);
            TabPage files = FindMainPage(main,
                new[] { "fileHandlesTab", "fileHandlingTab", "fileHandlerTab", "filesTab" },
                new[] { "file", "handl" }, cleanup);
            if (files == null) files = fileHandlesTab;
            if (files != null && !cleanup.Contains(files)) cleanup.Add(files);
            TabPage secure = FindMainPage(main,
                new[] { "secureEraseTab", "secureErasePage", "eraserTab" },
                new[] { "secure", "erase" }, cleanup);
            if (secure == null) secure = secureEraseTab;
            if (secure != null && !cleanup.Contains(secure)) cleanup.Add(secure);
            // Utilities tools as visible Utilities & Files sub-tabs
            // (PDF basic, File Compressor, Copy Queue, ISO, Hex,
            // USB History, Screenshot, Hash) instead of a hidden
            // separate Utilities workspace. Only extracted when the
            // group will really form, so a failed grouping never
            // strands the pages.
            if (cleanup.Count >= 2 && _utilitiesPanel != null)
            {
                foreach (TabPage tool in _utilitiesPanel.ExtractToolPages())
                    if (!cleanup.Contains(tool)) cleanup.Add(tool);
                if (utilitiesTab != null && utilitiesTab.Parent == main)
                    main.TabPages.Remove(utilitiesTab);
            }
            // File Recovery (Recycle Bin + Shadow Copy) belongs to
            // Utilities & Files, beside Cleanup/File handling/Secure
            // Erase - never an orphan top-level tab. Its About
            // sections merge into this host's single global About
            // (AboutContent constituents: recoveryTab).
            if (_recoveryTab == null)
            {
            _recoveryTab = new TabPage(NavL3("File Recovery",
                "Khôi phục file", "文件恢复")) { Name = "recoveryTab" };
            _recoveryTab.Controls.Add(new FileRecoveryPanel());
            }
            if (!cleanup.Contains(_recoveryTab)) cleanup.Add(_recoveryTab);
            if (_cleanupFilesHostTab == null)
            _cleanupFilesHostTab = CombineGroup(main, "cleanupFilesHostTab",
                NavL3("Utilities & Files", "Tiện ích & Tệp", "实用工具与文件"),
                cleanup, secure);

            // Issues 9+10: Apps + Software/License + Portable Apps.
            List<TabPage> apps = new List<TabPage>();
            TabPage appsPage = FindMainPage(main,
                new[] { "appsTab", "applicationsTab", "appTab" }, null, apps);
            if (appsPage == null) appsPage = appsTab;
            if (appsPage != null) apps.Add(appsPage);
            // Installed Apps / Startup (Apps & Startup host) belongs
            // to the same Apps group, beside Download/Winget.
            if (modernAppsTab != null && !apps.Contains(modernAppsTab)) apps.Add(modernAppsTab);
            if (softwareLicenseTab != null && !apps.Contains(softwareLicenseTab)) apps.Add(softwareLicenseTab);
            if (portableAppsTab != null && !apps.Contains(portableAppsTab)) apps.Add(portableAppsTab);
            // Microsoft 365 Repair (1.1) is an Apps sub-tab; its
            // lazy placeholder page was created by
            // InitPhaseBSubTabs and is not on the main strip.
            if (_microsoft365Tab != null &&
                !apps.Contains(_microsoft365Tab)) apps.Add(_microsoft365Tab);
            if (_appsHostTab == null)
            _appsHostTab = CombineGroup(main, "appsHostTab",
                NavL3("Software", "Phần mềm", "软件"), apps, null);
        }


        // ---- Approved 10-group navigation (HTML sample, Option A) ----
        // Sidebar shows exactly ten groups: Overview | Apps |
        // Utilities & Files | Network | Hardware & Diagnostics |
        // Devices & Driver | Security | History & Recovery |
        // Reports | Options. Existing workspace pages move unchanged
        // into group hosts / inner strips; no feature is removed.
        // Runs after SuppC (all sub-tabs exist), before
        // SetupNavigation and About injection.
        void MovePageToGroup(TabPage host, TabPage page, string deepLink)
        {
            TabControl inner = InnerTabsOf(host);
            if (inner == null || page == null || inner.TabPages.Contains(page))
                return;
            TabPage was = inner.SelectedTab;
            inner.TabPages.Add(page);
            if (was != null && inner.TabPages.Contains(was))
                inner.SelectedTab = was;
            TabPage captured = page;
            Action go = () => SelectWorkspacePage(captured);
            CommandPaletteForm.RegisterDeepLink(captured.Name, go);
            if (!string.IsNullOrEmpty(deepLink))
                CommandPaletteForm.RegisterDeepLink(deepLink, go);
        }

        void CombineTenGroups()
        {
            TabControl main = MainTabControl();
            if (main == null) main = tabCollection;
            if (_securityHostTab != null &&
                main.TabPages.Contains(_securityHostTab) &&
                !main.TabPages.Contains(registryFixerTab) &&
                !main.TabPages.Contains(integratorTab) &&
                !main.TabPages.Contains(universalTab)) return;
            if (_securityHostTab != null &&
                !main.TabPages.Contains(_securityHostTab))
                main.TabPages.Add(_securityHostTab);

            // Utilities & Files also owns Registry + Integrator.
            MovePageToGroup(_cleanupFilesHostTab, registryFixerTab, "registry");
            MovePageToGroup(_cleanupFilesHostTab, integratorTab, "integrator");

            // Hardware & Diagnostics also owns Folder Activity.
            if (_hardwareTabs != null && diskActivityTab != null &&
                !_hardwareTabs.TabPages.Contains(diskActivityTab))
            {
                TabPage was = _hardwareTabs.SelectedTab;
                _hardwareTabs.TabPages.Add(diskActivityTab);
                if (was != null) _hardwareTabs.SelectedTab = was;
                CommandPaletteForm.RegisterDeepLink("diskActivityTab",
                    () => SelectWorkspacePage(diskActivityTab));
                CommandPaletteForm.RegisterDeepLink("folder activity",
                    () => SelectWorkspacePage(diskActivityTab));
            }

            // Reports also owns Cloud Readiness (Monitoring already
            // lives in the same inner strip).
            MovePageToGroup(applicationConfigTab, cloudTab, "cloud readiness");

            // Security host: General tweaks, Advanced (/unsafe only,
            // present only then), Execution/App Install Control, CIS,
            // Browser & Account, YARA, Playbooks.
            List<TabPage> security = new List<TabPage>();
            TabPage[] securityPages =
            {
                universalTab, advancedTab, executionControlTab,
                cisBenchmarkTab, browserAccountTab, yaraScannerTab,
                playbooksTab
            };
            foreach (TabPage page in securityPages)
                if (page != null && !security.Contains(page))
                    security.Add(page);
            if (_securityHostTab == null)
                _securityHostTab = CombineGroup(main, "securityHostTab",
                    NavL3("Security", "Bảo mật", "安全"), security, null);
            else
                foreach (TabPage page in security)
                    MovePageToGroup(_securityHostTab, page, null);

            TabControl securityInner = InnerTabsOf(_securityHostTab);
            if (securityInner != null)
                securityInner.SelectedIndexChanged += (s2, e2) =>
                    UpdatePageTitle();
            RefreshTenGroupTitles();
            AppLog.Info("tabs", "10-group navigation combined; mainTabs=" +
                tabCollection.TabPages.Count);
        }

        void RefreshTenGroupTitles()
        {
            if (_securityHostTab != null)
                SafeSetTabText(_securityHostTab,
                    NavL3("Security", "Bảo mật", "安全"));
            if (indiciumTab != null)
                SafeSetTabText(indiciumTab, NavL3(
                    "Hardware & Diagnostics", "Phần cứng & Chẩn đoán",
                    "硬件与诊断"));
            if (pingerTab != null)
                SafeSetTabText(pingerTab,
                    NavL3("Network", "Mạng", "网络"));
            if (deviceDriverTab != null)
                SafeSetTabText(deviceDriverTab, NavL3(
                    "Devices & Driver", "Thiết bị & Driver", "设备与驱动"));
            if (restoreUndoTab != null)
                SafeSetTabText(restoreUndoTab, NavL3(
                    "History & Recovery", "Lịch sử & Khôi phục",
                    "历史与恢复"));
            if (applicationConfigTab != null)
                SafeSetTabText(applicationConfigTab,
                    NavL3("Reports", "Báo cáo", "报告"));
            if (_projectAboutTab != null)
                SafeSetTabText(_projectAboutTab,
                    NavL3("About", "Giới thiệu", "关于"));
        }

        TabPage CombineGroup(TabControl main, string hostName, string hostText,
            List<TabPage> pages, TabPage warningPage)
        {
            if (pages == null || pages.Count < 2) return null;
            int insertAt = int.MaxValue;
            foreach (TabPage page in pages)
            {
                // Utility tool pages come from the Utilities strip,
                // not the main strip: IndexOf would be -1.
                int index = main.TabPages.IndexOf(page);
                if (index >= 0) insertAt = Math.Min(insertAt, index);
            }
            if (insertAt == int.MaxValue) insertAt = main.TabPages.Count;
            TabPage wasSelected = main.SelectedTab;

            TabPage host = new TabPage(hostText) { Name = hostName };
            MoonTabs inner = PanelUi.Tabs(pages.ToArray());
            inner.Dock = DockStyle.Fill;

            if (warningPage != null)
            {
                // Secure Erase keeps a distinct, always-visible warning
                // strip above the inner tabs whenever it is selected;
                // its own page/code is untouched.
                Palette palette = ThemeManager.Current;
                _secureEraseWarning = new Label
                {
                    Dock = DockStyle.Top,
                    // AutoSize + wrap: the strip grows to as many
                    // lines as the text needs at the current width
                    // (narrow window / long VN text) instead of the
                    // old fixed 40 px height clipping it. SI(40)
                    // stays as the minimum strip height.
                    AutoSize = true,
                    MinimumSize = new Size(0, Draw.SI(40)),
                    TextAlign = ContentAlignment.MiddleLeft,
                    Padding = new Padding(Draw.SI(12), Draw.SI(6), Draw.SI(12), Draw.SI(6)),
                    Font = Typography.Get(9.5f, Typography.Weight.Semibold),
                    ForeColor = palette.Danger,
                    BackColor = palette.Layer2,
                    Text = SecureEraseWarningText(),
                    Visible = false
                };
                inner.SelectedIndexChanged += (s, e) =>
                    _secureEraseWarning.Visible = inner.SelectedTab == warningPage;
                host.Controls.Add(inner);
                host.Controls.Add(_secureEraseWarning);
            }
            else
            {
                host.Controls.Add(inner);
            }

            // Moving a TabPage into the inner strip removes it from
            // the main strip (and therefore from the sidebar, which
            // mirrors the main strip). Inner controls, handlers and
            // state move with the page object unchanged.
            main.TabPages.Insert(Math.Min(insertAt, main.TabPages.Count), host);
            if (wasSelected != null && pages.Contains(wasSelected))
            {
                inner.SelectedTab = wasSelected;
                main.SelectedTab = host;
            }
            else if (wasSelected != null && main.TabPages.Contains(wasSelected))
            {
                main.SelectedTab = wasSelected;
            }

            // Ctrl+K deep links: old entries may still name an inner
            // page; route them to host + inner page instead.
            foreach (TabPage page in pages)
            {
                TabPage captured = page;
                Action go = () =>
                {
                    inner.SelectedTab = captured;
                    main.SelectedTab = host;
                };
                CommandPaletteForm.RegisterDeepLink(captured.Name, go);
                CommandPaletteForm.RegisterDeepLink(captured.Text, go);
                string n = (captured.Name ?? string.Empty).ToLowerInvariant();
                if (n.Contains("secure")) CommandPaletteForm.RegisterDeepLink("secure erase", go);
                else if (n.Contains("portable")) CommandPaletteForm.RegisterDeepLink("portable apps", go);
                else if (n.Contains("software") || n.Contains("license"))
                    CommandPaletteForm.RegisterDeepLink("software license", go);
                else if (n.Contains("clean")) CommandPaletteForm.RegisterDeepLink("cleanup", go);
                else if (n.Contains("file") && n.Contains("handl"))
                    CommandPaletteForm.RegisterDeepLink("file handling", go);
                else if (n.Contains("recovery"))
                    CommandPaletteForm.RegisterDeepLink("file recovery", go);
                else if (n.Contains("pdf")) CommandPaletteForm.RegisterDeepLink("pdf tools", go);
                else if (n.Contains("compressor")) CommandPaletteForm.RegisterDeepLink("file compressor", go);
                else if (n.Contains("copyqueue")) CommandPaletteForm.RegisterDeepLink("copy queue", go);
                else if (n.Contains("usb")) CommandPaletteForm.RegisterDeepLink("usb history", go);
                else if (n.Contains("iso")) CommandPaletteForm.RegisterDeepLink("iso tools", go);
                else if (n.Contains("hex")) CommandPaletteForm.RegisterDeepLink("hex viewer", go);
                else if (n.Contains("microsoft365"))
                    CommandPaletteForm.RegisterDeepLink("microsoft 365", go);
            }
            return host;
        }

        // Select a workspace page whether it is top-level or nested
        // inside a combined host (issues 8-10). Returns false only
        // when the page is not hosted anywhere.
        bool SelectWorkspacePage(TabPage page)
        {
            if (page == null) return false;
            TabControl parent = page.Parent as TabControl;
            if (parent == null || !parent.TabPages.Contains(page)) return false;
            parent.SelectedTab = page;
            if (!ReferenceEquals(parent, tabCollection))
            {
                TabPage host = parent.Parent as TabPage;
                if (host != null) return SelectWorkspacePage(host);
            }
            return parent.SelectedTab == page;
        }

        void RemoveWorkspacePage(TabPage page)
        {
            TabControl parent = page == null ? null : page.Parent as TabControl;
            if (parent != null && parent.TabPages.Contains(page))
                parent.TabPages.Remove(page);
        }

        TabPage _networkToolsPage;

        void InitNetworkToolsUi()
        {
            // Inner page of the Toolbox subtab; labelled "Tools"
            // (RefreshNetworkLanguage localises it) so it is not
            // confused with the outer Toolbox subtab.
            _networkToolsPage = new TabPage(I18n.T("Tools"));
            _networkToolsPage.Name = "networkToolsPage";
            // Lazy: constructing the 9-tab toolbox during MainForm
            // ctor hung startup (build 166, DPI 200%). Build it on
            // first selection so the window always shows fast.
            Label placeholder = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = System.Drawing.ContentAlignment.MiddleCenter,
                Text = I18n.T("Loading...")
            };
            _networkToolsPage.Controls.Add(placeholder);
            bool built = false;
            netTools.SelectedIndexChanged += (sender, e) =>
            {
                if (built || netTools.SelectedTab != _networkToolsPage) return;
                built = true;
                AppLog.Trace("NetworkToolsPanel lazy build start");
                try
                {
                    NetworkToolsPanel panel = new NetworkToolsPanel();
                    panel.NavigateRequested += target => ShowNetworkMonitorSubTab(target);
                    _networkToolsPage.Controls.Clear();
                    _networkToolsPage.Controls.Add(panel);
                    AppLog.Trace("NetworkToolsPanel lazy build ok");
                }
                catch (Exception ex)
                {
                    AppLog.Error("NetworkToolsPanel.LazyBuild", ex);
                    placeholder.Text = I18n.T("Could not load this tab. See logs.");
                }
            };
            netTools.TabPages.Add(_networkToolsPage);
            AppLog.Trace("InitNetworkToolsUi ok (lazy placeholder)");
        }

        // Ctrl+K entries for supplementary batch D, each jumping to
        // its real host + sub-tab (placement map: File Recovery ->
        // Utilities & Files; Disk Benchmark + Partitions -> Hardware /
        // Disk Health; RAM guidance -> Hardware / Diagnostics;
        // official link catalog -> Apps / Portable Apps).
        void AddSuppPaletteEntries(List<CommandPaletteEntry> entries)
        {
            if (_cleanupFilesHostTab != null && _recoveryTab != null)
                entries.Add(new CommandPaletteEntry {
                    Title = NavL3("File Recovery", "Khôi phục file", "文件恢复"),
                    Detail = NavL3("Utilities & Files", "Tiện ích & Tệp", "实用工具与文件"),
                    Keywords = "file recovery recycle bin shadow copy previous versions restore deleted khoi phuc tep thung rac ban sao bong phien ban truoc",
                    Go = () => SelectWorkspacePage(_recoveryTab)
                });
            if (_diskHealthSubTab != null && _diskHealthPanel != null)
            {
                entries.Add(new CommandPaletteEntry {
                    Title = NavL3("Disk Benchmark", "Đo tốc độ ổ cứng", "磁盘基准测试"),
                    Detail = NavL3("Hardware / Disk Health", "Phần cứng / Sức khỏe ổ cứng", "硬件 / 磁盘健康"),
                    Keywords = "disk benchmark speed test sequential random 4k iops latency do toc do o cung hieu nang",
                    Go = () => { _diskHealthPanel.SelectSubTab(1); SelectWorkspacePage(_diskHealthSubTab); }
                });
                entries.Add(new CommandPaletteEntry {
                    Title = NavL3("Partition Viewer", "Xem phân vùng", "分区查看器"),
                    Detail = NavL3("Hardware / Disk Health", "Phần cứng / Sức khỏe ổ cứng", "硬件 / 磁盘健康"),
                    Keywords = "partition viewer gpt mbr efi msr recovery bitlocker phan vung xem phan vung",
                    Go = () => { _diskHealthPanel.SelectSubTab(2); SelectWorkspacePage(_diskHealthSubTab); }
                });
            }
            if (diagnosticsTab != null && _diagnosticsPanel != null)
                entries.Add(new CommandPaletteEntry {
                    Title = NavL3("RAM Test Guidance", "Hướng dẫn test RAM", "内存测试指南"),
                    Detail = NavL3("Hardware / Diagnostics", "Phần cứng / Chẩn đoán", "硬件 / 诊断"),
                    Keywords = "ram test memory diagnostic memtest86 memtest kiem tra ram bo nho",
                    Go = () => { _diagnosticsPanel.SelectRamGuidance(); SelectWorkspacePage(diagnosticsTab); }
                });
            if (portableAppsTab != null)
                entries.Add(new CommandPaletteEntry {
                    Title = NavL3("Official Link Catalog", "Danh mục link chính thức", "官方链接目录"),
                    Detail = NavL3("Software / Portable Apps", "Phần mềm / Portable Apps", "软件 / 便携应用"),
                    Keywords = "official links catalog rufus sumatrapdf notepad++ vlc everything cpu-z hwinfo malwarebytes eset macrium danh muc link chinh thuc tai phan mem",
                    Go = () => SelectWorkspacePage(portableAppsTab)
                });
        }

        // ---- Phase B/C (1.1) lazy sub-tabs ----
        // Printer -> Devices & Drivers, Microsoft 365 -> Apps,
        // App Install Control -> Execution Control (Security),
        // Central Monitoring -> Reports, Alerts & Audit (Phase C,
        // manual HTTPS send only; see MonitoringHelper safety
        // rules). Each page starts as a placeholder; the real
        // panel is constructed on first selection (or first
        // Ctrl+K jump), so startup never pays for WMI/registry
        // diagnostics.
        TabPage _printerTab;
        TabPage _microsoft365Tab;
        TabPage _appInstallTab;
        TabPage _monitoringTab;
        Action _ensurePrinterPanel;
        Action _ensureMicrosoft365Panel;
        Action _ensureAppInstallPanel;
        Action _ensureMonitoringPanel;

        TabPage MakeLazyPage(string name, string title,
            Func<Control> factory, out Action ensure)
        {
            TabPage page = new TabPage(title)
            {
                Name = name,
                AutoScroll = true,
                BackColor = ThemeManager.Current.WindowBg
            };
            Label placeholder = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Text = I18n.T("Loading...")
            };
            page.Controls.Add(placeholder);
            bool built = false;
            Action build = () =>
            {
                if (built) return;
                built = true;
                AppLog.Trace(name + " lazy build start");
                try
                {
                    Control panel = factory();
                    panel.Dock = DockStyle.Fill;
                    page.Controls.Clear();
                    page.Controls.Add(panel);
                    AppLog.Trace(name + " lazy build ok");
                }
                catch (Exception ex)
                {
                    AppLog.Error(name + ".LazyBuild", ex);
                    placeholder.Text =
                        I18n.T("Could not load this tab. See logs.");
                }
            };
            ensure = build;
            // Build on first selection: the placeholder becomes
            // visible only when its page (and host) is selected.
            placeholder.VisibleChanged += (sender, e) =>
            {
                if (placeholder.Visible) build();
            };
            return page;
        }

        void InitPhaseBSubTabs()
        {
            _printerTab = MakeLazyPage("printerTab",
                NavL3("Printer", "Máy in", "打印机"),
                () => new PrinterPanel(), out _ensurePrinterPanel);
            if (_deviceDriverPanel != null)
                _deviceDriverPanel.AddPrinterTab(_printerTab);

            _microsoft365Tab = MakeLazyPage("microsoft365Tab",
                NavL3("Microsoft 365", "Microsoft 365", "Microsoft 365"),
                () => new Microsoft365Panel(),
                out _ensureMicrosoft365Panel);

            _appInstallTab = MakeLazyPage("appInstallControlTab",
                NavL3("App Install", "Kiểm soát cài đặt", "应用安装控制"),
                () => new AppInstallControlPanel(),
                out _ensureAppInstallPanel);
            if (_executionControlPanel != null)
                _executionControlPanel.AddAppInstallTab(_appInstallTab);
        }

        bool ShowPrinterSubTab()
        {
            if (deviceDriverTab == null || _deviceDriverPanel == null)
                return false;
            bool opened = SelectWorkspacePage(deviceDriverTab);
            _deviceDriverPanel.ShowPrinterTab();
            if (_ensurePrinterPanel != null) _ensurePrinterPanel();
            return opened;
        }

        bool ShowAppInstallSubTab()
        {
            if (executionControlTab == null ||
                _executionControlPanel == null) return false;
            bool opened = SelectWorkspacePage(executionControlTab);
            _executionControlPanel.ShowAppInstallTab();
            if (_ensureAppInstallPanel != null) _ensureAppInstallPanel();
            return opened;
        }

        // Phase C: Monitoring joins the existing Reports, Alerts
        // & Audit host as its third sub-tab. Called by
        // InitReportsAlertsHost only after that host really
        // formed, so the page can never become an orphan; if the
        // host failed to build, Monitoring is simply absent (and
        // its Ctrl+K entries are skipped) instead of stranded.
        void AttachMonitoringTab()
        {
            if (_monitoringTab != null || _reportsAlertsTabs == null)
                return;
            _monitoringTab = MakeLazyPage("monitoringTab",
                NavL3("Monitoring", "Giám sát", "监控"),
                () => new MonitoringPanel(),
                out _ensureMonitoringPanel);
            _reportsAlertsTabs.TabPages.Add(_monitoringTab);
        }

        bool ShowMonitoringSubTab()
        {
            if (!_reportsAlertsHostReady || _monitoringTab == null ||
                _reportsAlertsTabs == null ||
                !_reportsAlertsTabs.TabPages.Contains(_monitoringTab) ||
                applicationConfigTab == null ||
                !tabCollection.TabPages.Contains(applicationConfigTab))
                return false;
            tabCollection.SelectedTab = applicationConfigTab;
            _reportsAlertsTabs.SelectedTab = _monitoringTab;
            if (_ensureMonitoringPanel != null)
                _ensureMonitoringPanel();
            return tabCollection.SelectedTab == applicationConfigTab &&
                   _reportsAlertsTabs.SelectedTab == _monitoringTab;
        }

        void AddPhaseBPaletteEntries(List<CommandPaletteEntry> entries)
        {
            if (_printerTab != null)
            {
                entries.Add(new CommandPaletteEntry {
                    Title = NavL3("Printer & Print Spooler",
                        "Máy in & Print Spooler", "打印机与打印后台处理程序"),
                    Detail = NavL3("Devices & Driver / Printer",
                        "Thiết bị & Driver / Máy in", "设备与驱动 / 打印机"),
                    Keywords = "printer spooler print queue default test page cancel jobs network may in hang doi in mac dinh trang test huy job 打印机 打印队列",
                    Go = () => ShowPrinterSubTab()
                });
                entries.Add(new CommandPaletteEntry {
                    Title = NavL3("Restart Print Spooler",
                        "Khởi động lại Print Spooler", "重启打印后台处理程序"),
                    Detail = NavL3("Devices & Driver / Printer",
                        "Thiết bị & Driver / Máy in", "设备与驱动 / 打印机"),
                    Keywords = "restart spooler stuck queue may in ket khoi dong lai spooler",
                    Go = () => ShowPrinterSubTab()
                });
            }
            if (_microsoft365Tab != null)
            {
                entries.Add(new CommandPaletteEntry {
                    Title = NavL3("Microsoft 365 Repair Center",
                        "Trung tâm sửa Microsoft 365",
                        "Microsoft 365 修复中心"),
                    Detail = NavL3("Software / Microsoft 365",
                        "Phần mềm / Microsoft 365", "软件 / Microsoft 365"),
                    Keywords = "microsoft 365 office outlook teams onedrive signature rules cache repair sua office chu ky cache",
                    Go = () => { SelectWorkspacePage(_microsoft365Tab);
                        if (_ensureMicrosoft365Panel != null)
                            _ensureMicrosoft365Panel(); }
                });
                entries.Add(new CommandPaletteEntry {
                    Title = NavL3("Outlook Signature + Rules Backup",
                        "Backup chữ ký + rules Outlook",
                        "Outlook 签名与规则备份"),
                    Detail = NavL3("Software / Microsoft 365",
                        "Phần mềm / Microsoft 365", "软件 / Microsoft 365"),
                    Keywords = "outlook signature backup rules rwz restore chu ky sao luu khoi phuc",
                    Go = () => { SelectWorkspacePage(_microsoft365Tab);
                        if (_ensureMicrosoft365Panel != null)
                            _ensureMicrosoft365Panel(); }
                });
                entries.Add(new CommandPaletteEntry {
                    Title = NavL3("Clear Teams / Office Cache",
                        "Dọn cache Teams / Office",
                        "清理 Teams / Office 缓存"),
                    Detail = NavL3("Software / Microsoft 365",
                        "Phần mềm / Microsoft 365", "软件 / Microsoft 365"),
                    Keywords = "teams office cache clear reset excel word outlook don cache",
                    Go = () => { SelectWorkspacePage(_microsoft365Tab);
                        if (_ensureMicrosoft365Panel != null)
                            _ensureMicrosoft365Panel(); }
                });
            }
            if (_appInstallTab != null)
            {
                entries.Add(new CommandPaletteEntry {
                    Title = NavL3("App Install Control",
                        "Kiểm soát cài ứng dụng", "应用安装控制"),
                    Detail = NavL3("Security / App Install",
                        "Bảo mật / Kiểm soát cài đặt",
                        "安全 / 应用安装控制"),
                    Keywords = "app install control block msi store winget msix appx applocker policy chan cai dat ung dung",
                    Go = () => ShowAppInstallSubTab()
                });
                entries.Add(new CommandPaletteEntry {
                    Title = NavL3("Export AppLocker Audit Policy",
                        "Xuất policy AppLocker Audit",
                        "导出 AppLocker 审核策略"),
                    Detail = NavL3("Security / App Install",
                        "Bảo mật / Kiểm soát cài đặt",
                        "安全 / 应用安装控制"),
                    Keywords = "applocker auditonly export policy xml xuat policy",
                    Go = () => ShowAppInstallSubTab()
                });
            }
            if (_monitoringTab != null)
            {
                entries.Add(new CommandPaletteEntry {
                    Title = NavL3("Central Monitoring / Grafana",
                        "Giám sát tập trung / Grafana",
                        "集中监控 / Grafana"),
                    Detail = NavL3(
                        "Reports / Monitoring",
                        "Báo cáo / Giám sát",
                        "报告 / 监控"),
                    Keywords = "monitoring grafana central inventory https endpoint token send payload preview giam sat tap trung gui thong tin may 监控 清单 发送",
                    Go = () => ShowMonitoringSubTab()
                });
                entries.Add(new CommandPaletteEntry {
                    Title = NavL3("Preview Monitoring Payload",
                        "Xem trước dữ liệu giám sát",
                        "预览监控数据"),
                    Detail = NavL3(
                        "Reports / Monitoring",
                        "Báo cáo / Giám sát",
                        "报告 / 监控"),
                    Keywords = "monitoring payload preview json privacy masked serial ip xem truoc du lieu gui 监控 预览",
                    Go = () => ShowMonitoringSubTab()
                });
            }
        }

        void RefreshModernTabStrings()
        {
            // Each tab isolated: one Refresh* failure must never skip
            // the tabs after it (empty-Options root cause: Options was
            // chained after nine other refreshes in one SafeInit).
            SafeInit("RefreshCleanerStrings", RefreshCleanerStrings);
            SafeInit("RefreshFileHandlesStrings", RefreshFileHandlesStrings);
            SafeInit("RefreshDiskActivityStrings", RefreshDiskActivityStrings);
            SafeInit("RefreshDnsStrings", RefreshDnsStrings);
            SafeInit("RefreshPingerStrings", RefreshPingerStrings);
            SafeInit("RefreshHostsStrings", RefreshHostsStrings);
            SafeInit("RefreshAppsStrings", RefreshAppsStrings);
            SafeInit("RefreshIntegratorStrings", RefreshIntegratorStrings);
            SafeInit("RefreshRegistryStrings", RefreshRegistryStrings);
            SafeInit("RefreshOptionsStrings", RefreshOptionsStrings);
            SafeInit("RefreshExecutionControlStrings", RefreshExecutionControlStrings);
        }

        void RefreshExecutionControlStrings()
        {
            if (overviewTab != null)
                SafeSetTabText(overviewTab, Translate("overviewTab"));
            if (_overviewPanel != null)
                _overviewPanel.RefreshLanguage();
            if (executionControlTab != null)
                SafeSetTabText(executionControlTab, Translate("executionControlTab"));
            if (cisBenchmarkTab != null)
                SafeSetTabText(cisBenchmarkTab, Translate("cisBenchmarkTab"));
            if (deviceDriverTab != null)
                SafeSetTabText(deviceDriverTab, Translate("deviceDriverTab"));
            // Monitor is a subtab of the Network host now;
            // RefreshNetworkLanguage owns host + subtab titles
            // (guarded until the host is built).
            RefreshNetworkLanguage();
            // History is a subtab of the History & Recovery host
            // now; RefreshHistoryRecoveryLanguage owns host +
            // subtab titles (guarded until the host is built).
            RefreshHistoryRecoveryLanguage();
            if (yaraScannerTab != null)
                SafeSetTabText(yaraScannerTab, Translate("yaraScannerTab"));
            // Diagnostics is a subtab of the Hardware host now;
            // RefreshHardwareLanguage owns host + subtab titles
            // (guarded until the host is built).
            RefreshHardwareLanguage();
            // Alerts is a subtab of the Reports, Alerts & Audit
            // host now; RefreshReportsAlertsLanguage owns host +
            // subtab titles (guarded until the host is built).
            RefreshReportsAlertsLanguage();
            if (_cleanupFilesHostTab != null)
                SafeSetTabText(_cleanupFilesHostTab, NavL3("Utilities & Files", "Tiện ích & Tệp", "实用工具与文件"));
            if (_appsHostTab != null)
                SafeSetTabText(_appsHostTab, NavL3("Software", "Phần mềm", "软件"));
            RefreshTenGroupTitles();
            if (_secureEraseWarning != null)
                _secureEraseWarning.Text = SecureEraseWarningText();
            if (_recoveryTab != null)
                SafeSetTabText(_recoveryTab, NavL3("File Recovery",
                    "Khôi phục file", "文件恢复"));
            if (softwareLicenseTab != null)
                SafeSetTabText(softwareLicenseTab, Translate("softwareLicenseTab"));
            if (playbooksTab != null)
                SafeSetTabText(playbooksTab, Translate("playbooksTab"));
            if (utilitiesTab != null)
                SafeSetTabText(utilitiesTab, Translate("utilitiesTab"));
            if (portableAppsTab != null)
                SafeSetTabText(portableAppsTab, Translate("portableAppsTab"));
            if (_portableAppsPanel != null)
                _portableAppsPanel.RefreshLanguage();
            if (_printerTab != null)
                SafeSetTabText(_printerTab,
                    NavL3("Printer", "Máy in", "打印机"));
            if (_microsoft365Tab != null)
                SafeSetTabText(_microsoft365Tab,
                    NavL3("Microsoft 365", "Microsoft 365",
                        "Microsoft 365"));
            if (_appInstallTab != null)
                SafeSetTabText(_appInstallTab,
                    NavL3("App Install", "Kiểm soát cài đặt",
                        "应用安装控制"));
            if (_monitoringTab != null)
                SafeSetTabText(_monitoringTab,
                    NavL3("Monitoring", "Giám sát", "监控"));
        }
    }
}
