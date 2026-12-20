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
    /// first tab and About becomes the second. Each workspace is
    /// isolated in try/catch: an About failure can never break the
    /// workspace itself.</summary>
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

            TabControl host = FindSubTabHost(workspace);
            if (host != null)
            {
                foreach (TabPage existing in host.TabPages)
                    if (existing.Name == "aboutTabPage") return;
                host.TabPages.Add(NewAboutPage(sections));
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
                tabs.TabPages.Add(NewAboutPage(sections));
                workspace.Controls.Add(tabs);
            }
            finally { workspace.ResumeLayout(false); }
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
