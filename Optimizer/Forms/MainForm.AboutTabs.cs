using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>Standing rule: every workspace has an About tab that
    /// explains all of its sub-tabs/features plus the underlying
    /// theory and international standards, so a new user understands
    /// what they are doing. A new feature updates its workspace About
    /// content (AboutContent.*.cs) in the same change.
    ///
    /// Injection is central so panels stay untouched: if a workspace
    /// already hosts a sub-tab TabControl, About is appended beside
    /// its sub-tabs; otherwise the existing content is wrapped into a
    /// first tab and About becomes the second. A workspace that
    /// already has its own About (its own AboutPanel, or a tab named
    /// or titled About) is skipped, so About never appears twice.
    ///
    /// About is selected once, here at startup, so it is the first
    /// thing seen when a workspace is first opened. After that the
    /// TabControl itself remembers the last sub-tab chosen in each
    /// workspace for the rest of the session, and anything that
    /// selects a sub-tab later - a user click or a Ctrl+K deep link -
    /// simply overrides this initial selection. Nothing here hooks
    /// selection changes, so deep links are never blocked or undone.
    /// Each workspace is isolated in try/catch: an About failure can
    /// never break the workspace itself.</summary>
    public sealed partial class MainForm {
        void InitAboutTabs()
        {
            foreach (TabPage page in tabCollection.TabPages)
            {
                try { AddAboutTab(page); }
                catch (Exception ex) { AppLog.Error("MainForm.AddAboutTab " + page.Name, ex); }
            }
        }

        void AddAboutTab(TabPage workspace)
        {
            AboutSection[] sections = AboutContent.For(workspace.Name);
            if (sections == null || sections.Length == 0) return;
            if (HasExistingAbout(workspace)) return;

            TabControl host = FindSubTabHost(workspace);
            if (host != null)
            {
                TabPage about = NewAboutPage(sections);
                host.TabPages.Add(about);
                // First-open default only; see class summary.
                host.SelectedTab = about;
                return;
            }

            // No sub-tabs yet: wrap current content as the first tab.
            var tabs = new MoonTabs
            {
                Dock = DockStyle.Fill,
                Alignment = TabAlignment.Top,
                Font = Typography.Get(10f, Typography.Weight.Semibold)
            };
            var main = new TabPage(AboutContent.Pick("Main", "Chính", "主要"))
            {
                Name = "aboutMainPage",
                AutoScroll = true
            };
            TabPage aboutPage = NewAboutPage(sections);
            var moved = new List<Control>();
            foreach (Control child in workspace.Controls) moved.Add(child);
            workspace.SuspendLayout();
            try
            {
                foreach (Control child in moved)
                {
                    workspace.Controls.Remove(child);
                    main.Controls.Add(child);
                }
                tabs.TabPages.Add(main);
                tabs.TabPages.Add(aboutPage);
                workspace.Controls.Add(tabs);
                // First-open default only; see class summary.
                tabs.SelectedTab = aboutPage;
            }
            finally { workspace.ResumeLayout(false); }
        }

        // A workspace may already ship its own About (for example a
        // hand-built catalog About tab). Detect it generically - an
        // AboutPanel anywhere inside, or any nested tab whose name
        // mentions About or whose title is About in EN/VI/zh-Hans -
        // and leave that workspace exactly as it is.
        bool HasExistingAbout(TabPage workspace)
        {
            var queue = new Queue<Control>();
            foreach (Control child in workspace.Controls) queue.Enqueue(child);
            while (queue.Count > 0)
            {
                Control current = queue.Dequeue();
                if (current is AboutPanel) return true;
                TabPage page = current as TabPage;
                if (page != null && IsAboutTab(page)) return true;
                foreach (Control child in current.Controls) queue.Enqueue(child);
            }
            return false;
        }

        static bool IsAboutTab(TabPage page)
        {
            if (!string.IsNullOrEmpty(page.Name) &&
                page.Name.IndexOf("about", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            string text = (page.Text ?? string.Empty).Trim();
            return string.Equals(text, "About", StringComparison.OrdinalIgnoreCase) ||
                text == "Giới thiệu" ||
                text == "关于";
        }

        TabPage NewAboutPage(AboutSection[] sections)
        {
            var page = new TabPage(AboutContent.Pick("About", "Giới thiệu", "关于"))
            {
                Name = "aboutTabPage",
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            page.Controls.Add(new AboutPanel(sections));
            return page;
        }

        // First TabControl below the workspace that hosts sub-tabs.
        // The main sidebar TabControl itself is never a candidate.
        TabControl FindSubTabHost(Control root)
        {
            var queue = new Queue<Control>();
            foreach (Control child in root.Controls) queue.Enqueue(child);
            while (queue.Count > 0)
            {
                Control current = queue.Dequeue();
                TabControl tabs = current as TabControl;
                if (tabs != null && !ReferenceEquals(tabs, tabCollection) &&
                    tabs.TabPages.Count > 0)
                    return tabs;
                foreach (Control child in current.Controls) queue.Enqueue(child);
            }
            return null;
        }
    }
}
