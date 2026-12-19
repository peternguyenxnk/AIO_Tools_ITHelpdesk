using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Lazy panel construction (v1.0.3 P0 startup batch).
    ///
    /// Only the Overview home tab is built eagerly in the MainForm
    /// constructor. Every other code-created panel tab (plus the Hardware
    /// panel inside the designer Hardware tab and the Network Toolbox
    /// sub-tab) is registered here as a lightweight placeholder TabPage
    /// with a factory; the real panel is constructed on first open
    /// (tabCollection / netTools SelectedIndexChanged), then swapped in
    /// for the placeholder. Navigation order, labels, glyphs, module
    /// accents and sidebar selection are unchanged because the TabPages
    /// themselves still exist from startup - only the heavy panel
    /// controls inside them are deferred.
    ///
    /// Isolation: a factory failure never kills the app and never leaves
    /// a blank tab - the placeholder stays, shows a bilingual error with
    /// a Retry button, and the full stack trace goes to AppLog (same
    /// contract as SafeInit for eager phases). After construction the
    /// panel gets the same post-processing eager panels got at startup:
    /// ThemeManager.Apply (current theme, so a theme switch before first
    /// open is honored) and FeatureDescriptions/TweakDescriptions hover
    /// attachment (language is chosen at hover time, EN/VN).
    ///
    /// Timing: ctor start, Overview ready, ctor complete and every
    /// lazy first-open duration are traced through AppLog.Trace
    /// (startup-trace.log, mirrored to app.log) so startup cost is
    /// measured on the owner's machine instead of guessed.
    ///
    /// References audit (why deferring is safe): panel fields are only
    /// read inside their own Init/factory code; Report dispatch config,
    /// CIS restore, the YARA report store (YaraScannerHelper.ReportStore)
    /// and scheduled report/YARA CLI runs live in helpers/Program.cs and
    /// never touch these panels. Panel timers that start in a panel
    /// constructor (Dashboard sampling, Network Monitor refresh, Report
    /// delivery retry on HandleCreated) already only took effect once
    /// the tab was first selected, because a non-selected TabPage has
    /// no handle; lazy construction preserves that timing.
    /// </summary>
    public sealed partial class MainForm {
        sealed class LazyPanelEntry {
            internal string Name;
            internal Func<Control> Factory;
            internal LazyPanelPlaceholder Placeholder;
            internal bool Created;
            internal bool Creating;
            internal bool Failed;
        }

        readonly Dictionary<TabPage, LazyPanelEntry> _lazyPanels =
            new Dictionary<TabPage, LazyPanelEntry>();
        Stopwatch _startupStopwatch;
        bool _lazyNavigationHooked;

        internal int LazyPanelCount { get { return _lazyPanels.Count; } }

        void StartStartupTiming()
        {
            _startupStopwatch = Stopwatch.StartNew();
            AppLog.Trace("MainForm ctor: start");
        }

        long StartupElapsedMs()
        {
            return _startupStopwatch == null ? 0 : _startupStopwatch.ElapsedMilliseconds;
        }

        void TraceOverviewReady()
        {
            AppLog.Trace("MainForm ctor: Overview ready (" +
                StartupElapsedMs().ToString(CultureInfo.InvariantCulture) +
                " ms from ctor start, overviewPanel=" +
                (_overviewPanel != null ? "created" : "FAILED - see SafeInit log") + ")");
        }

        void TraceCtorComplete()
        {
            int deferred = 0;
            foreach (LazyPanelEntry entry in _lazyPanels.Values)
                if (!entry.Created) deferred++;
            AppLog.Trace("MainForm ctor: complete (" +
                StartupElapsedMs().ToString(CultureInfo.InvariantCulture) +
                " ms from ctor start, initFailures=" + _initFailures.Count +
                ", lazyPanelsDeferred=" + deferred + "/" + _lazyPanels.Count + ")");
        }

        static bool LazyIsVietnamese()
        {
            return OptionsHelper.CurrentOptions != null &&
                   OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
        }

        // Registers every deferred panel tab. TabPages are created and
        // added in exactly the same order the eager Init*Tab methods
        // added them; ReorderTabsForNavigation later applies the
        // logical navigation order by page name, unchanged.
        void RegisterLazyPanelTabs()
        {
            HookLazyNavigation();

            executionControlTab = AddLazyPanelTab("executionControlTab", () =>
            {
                ExecutionControlPanel panel = new ExecutionControlPanel();
                _executionControlPanel = panel;
                return panel;
            });
            cisBenchmarkTab = AddLazyPanelTab("cisBenchmarkTab", () =>
            {
                CisBenchmarkPanel panel = new CisBenchmarkPanel();
                _cisBenchmarkPanel = panel;
                return panel;
            });
            restoreUndoTab = AddLazyPanelTab("restoreUndoTab", () =>
            {
                RestoreUndoPanel panel = new RestoreUndoPanel(
                    UndoTweakEntry, PreviewGlobalRestoreDefaults, ExecuteGlobalRestoreDefaults);
                _restoreUndoPanel = panel;
                return panel;
            });
            browserAccountTab = AddLazyPanelTab("browserAccountTab", () =>
            {
                BrowserAccountSecurityPanel panel = new BrowserAccountSecurityPanel();
                _browserAccountPanel = panel;
                return panel;
            });
            secureEraseTab = AddLazyPanelTab("secureEraseTab", () =>
            {
                SecureErasePanel panel = new SecureErasePanel();
                _secureErasePanel = panel;
                return panel;
            });
            deviceDriverTab = AddLazyPanelTab("deviceDriverTab", () =>
            {
                DeviceDriverPanel panel = new DeviceDriverPanel();
                _deviceDriverPanel = panel;
                return panel;
            });
            networkMonitorTab = AddLazyPanelTab("networkMonitorTab", () =>
            {
                NetworkMonitorPanel panel = new NetworkMonitorPanel();
                _networkMonitorPanel = panel;
                return panel;
            });
            dashboardTab = AddLazyPanelTab("dashboardTab", () =>
            {
                DashboardPanel panel = new DashboardPanel();
                _dashboardPanel = panel;
                return panel;
            });
            yaraScannerTab = AddLazyPanelTab("yaraScannerTab", () =>
            {
                YaraScannerPanel panel = new YaraScannerPanel();
                _yaraScannerPanel = panel;
                return panel;
            });
            diagnosticsTab = AddLazyPanelTab("diagnosticsTab", () =>
            {
                DiagnosticsPanel panel = new DiagnosticsPanel();
                _diagnosticsPanel = panel;
                return panel;
            });
            applicationConfigTab = AddLazyPanelTab("applicationConfigTab", () =>
            {
                ApplicationConfigPanel panel = new ApplicationConfigPanel();
                _applicationConfigPanel = panel;
                return panel;
            });
            alertsAuditTab = AddLazyPanelTab("alertsAuditTab", () =>
            {
                NotificationAuditPanel panel = new NotificationAuditPanel();
                _alertsAuditPanel = panel;
                return panel;
            });
            softwareLicenseTab = AddLazyPanelTab("softwareLicenseTab", () =>
            {
                SoftwareLicensePanel panel = new SoftwareLicensePanel();
                _softwareLicensePanel = panel;
                return panel;
            });
            playbooksTab = AddLazyPanelTab("playbooksTab", () =>
            {
                PlaybooksPanel panel = new PlaybooksPanel();
                panel.NavigateRequested += NavigateToPlaybookTarget;
                _playbooksPanel = panel;
                return panel;
            });
            cloudTab = AddLazyPanelTab("cloudTab", () =>
            {
                CloudReadinessPanel panel = new CloudReadinessPanel();
                _cloudPanel = panel;
                return panel;
            });
            utilitiesTab = AddLazyPanelTab("utilitiesTab", () =>
            {
                UtilitiesPanel panel = new UtilitiesPanel();
                _utilitiesPanel = panel;
                return panel;
            });

            RegisterLazyHardwarePanel();

            AppLog.Trace("MainForm ctor: lazy panels registered (" +
                _lazyPanels.Count + " deferred, Overview eager)");
        }

        // Grouped Hardware inventory replaces the single long designer
        // tree. Designer controls stay in place (hidden, cheap) so
        // existing tree/save/copy handlers and translations keep
        // working; only the HardwarePanel itself is deferred.
        void RegisterLazyHardwarePanel()
        {
            if (indiciumTab == null) return;
            foreach (Control control in indiciumTab.Controls)
                control.Visible = false;
            RegisterLazyPanel(indiciumTab, "indiciumTab (HardwarePanel)", () =>
            {
                HardwarePanel panel = new HardwarePanel();
                panel.NavigateRequested += target =>
                {
                    if (diagnosticsTab != null) tabCollection.SelectedTab = diagnosticsTab;
                };
                return panel;
            });
        }

        TabPage AddLazyPanelTab(string name, Func<Control> factory)
        {
            TabPage tab = new TabPage();
            tab.Name = name;
            tab.SuspendLayout();
            tab.AutoScroll = true;
            tab.ResumeLayout(false);
            tabCollection.TabPages.Add(tab);
            tab.Text = Translate(name);
            RegisterLazyPanel(tab, name, factory);
            return tab;
        }

        // Shared registration for main tabs and sub-tabs (Network
        // Toolbox). The placeholder is added immediately so the tab is
        // never blank, even before first open or after a failure.
        void RegisterLazyPanel(TabPage page, string name, Func<Control> factory)
        {
            if (page == null || factory == null) return;
            if (_lazyPanels.ContainsKey(page)) return;

            LazyPanelEntry entry = new LazyPanelEntry
            {
                Name = name,
                Factory = factory
            };
            LazyPanelPlaceholder placeholder = new LazyPanelPlaceholder();
            placeholder.SetLoadingText(page.Text, LazyIsVietnamese());
            placeholder.RetryRequested += () =>
            {
                entry.Failed = false;
                EnsureLazyPanel(page);
            };
            entry.Placeholder = placeholder;
            _lazyPanels[page] = entry;

            page.Controls.Add(placeholder);
            placeholder.BringToFront();
            // Beginner hover for the placeholder Retry button (EN/VN
            // catalog entry, scope MainForm); language is picked at
            // hover time, so a later language switch stays correct.
            try { FeatureDescriptions.Apply(placeholder); }
            catch (Exception ex) { AppLog.Error("MainForm.LazyPanel.Hover." + name, ex); }
        }

        void HookLazyNavigation()
        {
            if (_lazyNavigationHooked) return;
            _lazyNavigationHooked = true;
            tabCollection.SelectedIndexChanged += (s, e) =>
                EnsureLazyPanel(tabCollection.SelectedTab);
            if (netTools != null)
                netTools.SelectedIndexChanged += (s, e) =>
                    EnsureLazyPanel(netTools.SelectedTab);
        }

        // First-open construction. Synchronous on the UI thread (panel
        // constructors build WinForms controls), with the placeholder
        // painted first so the user sees a loading state instead of a
        // frozen previous tab. Failures are isolated exactly like
        // SafeInit: logged with full stack, placeholder shows a
        // bilingual error + Retry, the rest of the app keeps working.
        void EnsureLazyPanel(TabPage page)
        {
            if (page == null) return;
            LazyPanelEntry entry;
            if (!_lazyPanels.TryGetValue(page, out entry)) return;
            if (entry.Created || entry.Creating || entry.Failed) return;

            entry.Creating = true;
            Stopwatch stopwatch = Stopwatch.StartNew();
            AppLog.Trace("Lazy panel first open: " + entry.Name + " start (" +
                StartupElapsedMs().ToString(CultureInfo.InvariantCulture) +
                " ms from ctor start)");
            try
            {
                if (entry.Placeholder != null && !entry.Placeholder.IsDisposed)
                {
                    entry.Placeholder.SetLoadingText(page.Text, LazyIsVietnamese());
                    // Paint the loading placeholder once before the
                    // synchronous construction blocks the UI thread.
                    try { entry.Placeholder.Update(); } catch { }
                }

                Control panel = entry.Factory();
                if (panel == null)
                    throw new InvalidOperationException(
                        "Lazy panel factory returned null for " + entry.Name);

                page.SuspendLayout();
                try
                {
                    if (entry.Placeholder != null)
                    {
                        page.Controls.Remove(entry.Placeholder);
                        entry.Placeholder.Dispose();
                        entry.Placeholder = null;
                    }
                    page.Controls.Add(panel);
                    panel.BringToFront();
                }
                finally { page.ResumeLayout(true); }

                entry.Created = true;

                // Same post-processing eager panels received at startup:
                // current theme + beginner hovers. Isolated so a theming
                // or hover failure cannot take the panel down with it.
                try { ThemeManager.Apply(panel); }
                catch (Exception ex) { AppLog.Error("MainForm.LazyPanel.Theme." + entry.Name, ex); }
                try
                {
                    TweakDescriptions.Apply(panel);
                    FeatureDescriptions.Apply(panel);
                }
                catch (Exception ex) { AppLog.Error("MainForm.LazyPanel.Hover." + entry.Name, ex); }

                stopwatch.Stop();
                AppLog.Trace("Lazy panel first open: " + entry.Name + " ok (durationMs=" +
                    stopwatch.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture) +
                    ", " + StartupElapsedMs().ToString(CultureInfo.InvariantCulture) +
                    " ms from ctor start)");
                AppLog.Info("panel", "lazy-open " + entry.Name + " durationMs=" +
                    stopwatch.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture));
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                entry.Failed = true;
                _initFailures.Add(entry.Name);
                AppLog.Error("MainForm.LazyPanel." + entry.Name, ex);
                AppLog.Trace("Lazy panel first open: " + entry.Name +
                    " FAILED (placeholder kept, Retry available): " +
                    ex.GetType().Name + ": " + ex.Message);
                if (entry.Placeholder != null && !entry.Placeholder.IsDisposed)
                    entry.Placeholder.SetErrorText(page.Text, LazyIsVietnamese());
            }
            finally
            {
                entry.Creating = false;
            }
        }

        // Language switch before first open: placeholders (loading /
        // error / Retry label) follow the new language. Created panels
        // keep their existing language behavior, unchanged.
        void RefreshLazyPlaceholders()
        {
            bool vn = LazyIsVietnamese();
            foreach (KeyValuePair<TabPage, LazyPanelEntry> pair in _lazyPanels)
            {
                LazyPanelEntry entry = pair.Value;
                if (entry.Created || entry.Placeholder == null ||
                    entry.Placeholder.IsDisposed) continue;
                if (entry.Failed)
                    entry.Placeholder.SetErrorText(pair.Key.Text, vn);
                else
                    entry.Placeholder.SetLoadingText(pair.Key.Text, vn);
            }
        }

        /// <summary>
        /// Themed placeholder shown until a lazy panel is first opened,
        /// and kept (with Retry) if construction fails - a lazy tab is
        /// never blank. Texts are bilingual EN/VN; the Retry button has
        /// a beginner hover entry in FeatureDescriptions (MainForm scope).
        /// </summary>
        sealed class LazyPanelPlaceholder : Panel, IThemeable {
            readonly Label _message;
            readonly FluentButton _retry;

            internal event Action RetryRequested;

            internal LazyPanelPlaceholder()
            {
                DoubleBuffered = true;
                Dock = DockStyle.Fill;
                Padding = new Padding(Draw.SI(24));

                TableLayoutPanel layout = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 1,
                    RowCount = 2
                };
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

                _message = new Label
                {
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = Typography.Get(12f, Typography.Weight.Semibold),
                    AutoSize = false
                };
                layout.Controls.Add(_message, 0, 0);

                _retry = new FluentButton
                {
                    // Label set from the start so the FeatureDescriptions
                    // hover catalog matches it at registration time.
                    Text = "Retry loading this tab",
                    Kind = ButtonKind.Primary,
                    Anchor = AnchorStyles.None,
                    AutoSize = false,
                    Size = new Size(Draw.SI(260), Draw.SI(40)),
                    Font = Typography.Get(10.5f, Typography.Weight.Semibold),
                    Visible = false
                };
                _retry.Click += (s, e) =>
                {
                    Action handler = RetryRequested;
                    if (handler != null) handler();
                };
                layout.Controls.Add(_retry, 0, 1);

                Controls.Add(layout);
                ApplyTheme(ThemeManager.Current);
            }

            internal void SetLoadingText(string tabTitle, bool vietnamese)
            {
                string title = string.IsNullOrEmpty(tabTitle) ? string.Empty : tabTitle.Trim();
                _message.Text = vietnamese
                    ? "Đang tải " + title + "…\nTab này chỉ được tạo khi mở lần đầu để ứng dụng khởi động nhanh hơn."
                    : "Loading " + title + "…\nThis tab is built on first open so the app starts faster.";
                _retry.Text = vietnamese ? "Thử tải lại tab này" : "Retry loading this tab";
                _retry.Visible = false;
            }

            internal void SetErrorText(string tabTitle, bool vietnamese)
            {
                string title = string.IsNullOrEmpty(tabTitle) ? string.Empty : tabTitle.Trim();
                _message.Text = vietnamese
                    ? "Không tải được " + title + ".\nPhần còn lại của ứng dụng vẫn dùng bình thường. Chi tiết lỗi đã ghi vào logs (app.log / startup-trace.log)."
                    : "Could not load " + title + ".\nThe rest of the app still works. The error details were written to the logs (app.log / startup-trace.log).";
                _retry.Text = vietnamese ? "Thử tải lại tab này" : "Retry loading this tab";
                _retry.Visible = true;
            }

            public void ApplyTheme(Palette palette)
            {
                if (palette == null) return;
                BackColor = palette.WindowBg;
                _message.BackColor = palette.WindowBg;
                _message.ForeColor = palette.TextSecondary;
                _retry.ApplyTheme(palette);
            }
        }
    }
}
