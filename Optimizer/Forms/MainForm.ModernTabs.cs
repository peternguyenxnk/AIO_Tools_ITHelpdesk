using Newtonsoft.Json.Linq;
using System;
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
            SafeInit("RefreshModernTabStrings", RefreshModernTabStrings);
        }

        TabPage _networkToolsPage;

        void InitNetworkToolsUi()
        {
            // Inner page of the Toolbox subtab; labelled "Tools"
            // (RefreshNetworkLanguage localises it) so it is not
            // confused with the outer Toolbox subtab.
            _networkToolsPage = new TabPage(I18n.T("Tools"));
            _networkToolsPage.Name = "networkToolsPage";
            NetworkToolsPanel panel = new NetworkToolsPanel();
            panel.NavigateRequested += target =>
            {
                // LAN Scanner / Wi-Fi Analyzer / Connections live
                // in Network > Monitor, on their own section.
                ShowNetworkMonitorSubTab(target);
            };
            _networkToolsPage.Controls.Add(panel);
            netTools.TabPages.Add(_networkToolsPage);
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
            if (printerTab != null)
                SafeSetTabText(printerTab, Translate("printerTab"));
            if (microsoft365Tab != null)
                SafeSetTabText(microsoft365Tab, Translate("microsoft365Tab"));
            if (installControlTab != null)
                SafeSetTabText(installControlTab, Translate("installControlTab"));
            if (monitoringTab != null)
                SafeSetTabText(monitoringTab, Translate("monitoringTab"));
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
            if (softwareLicenseTab != null)
                SafeSetTabText(softwareLicenseTab, Translate("softwareLicenseTab"));
            if (playbooksTab != null)
                SafeSetTabText(playbooksTab, Translate("playbooksTab"));
            if (utilitiesTab != null)
                SafeSetTabText(utilitiesTab, Translate("utilitiesTab"));
        }
    }
}
