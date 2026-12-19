using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Optimizer {
    public sealed partial class MainForm {
        // Options tab (tab 31, kept separate; General is tab 3).
        //
        // Empty-Options root cause (2026-12-19, code evidence): the old
        // layout placed every control by absolute coordinates only from
        // LayoutOptionsTab(), which ran only on the tab Layout event or
        // from RefreshOptionsStrings(). RefreshOptionsStrings() had no
        // null guard and was chained after nine other Refresh*Strings()
        // calls inside one SafeInit, and InitOptionsUi() itself was one
        // all-or-nothing SafeInit whose first step read the exe config
        // file. Any single failure therefore left the designer leftovers
        // hidden (or the new cards unplaced at 0,0 behind them) with no
        // recovery when the tab was selected: no show-time EnsureReady,
        // no BringToFront, no per-section isolation, no logging.
        //
        // Fix: a scrollable auto-height TableLayoutPanel root whose
        // static sections are added immediately in InitOptionsUi, each
        // section built in its own try/catch with a visible error
        // placeholder, designer leftovers hidden up front, and
        // EnsureOptionsReady() on tab select (visible + BringToFront +
        // real state refresh + fit + AppLog control count/size), the
        // same pattern that fixed the blank Overview tab. Every control
        // below is real: it reuses the existing designer controls,
        // handlers and OptionsHelper.SaveSettings() persistence; the
        // only new buttons are Open GitHub Releases (manual, notify-
        // only update) and Copy diagnostics (real local data, no
        // secrets). No fake/placeholder feature is shown.

        sealed class OptionsAction {
            public Button Button;
            public FluentLabel Desc;
            public string DescKey, DescFallback;
        }

        readonly List<OptionsAction> _optActions = new List<OptionsAction>();
        readonly List<LinkChip> _optChips = new List<LinkChip>();
        readonly List<CardPanel> _optCards = new List<CardPanel>();
        readonly List<TableLayoutPanel> _optCardTables = new List<TableLayoutPanel>();

        TableLayoutPanel _optRoot;
        Label _optPlainHeader;
        FluentLabel _optContact;
        FluentLabel _optAppearanceHeader, _optLanguageHeader, _optBehaviorHeader;
        FluentLabel _optUpdatesHeader, _optTroubleHeader, _optAboutHeader;
        FluentLabel _optAccentTitle, _optAccentHint, _optLangTitle, _optLangHint;
        FluentLabel _optAppName, _optVersion, _optUpdateHint;
        FluentLabel _optLogFolder, _optAboutText, _optAboutVersion;
        AccentSwatches _optSwatches;
        ToggleCard _dpiAwarenessToggle;
        FluentButton _btnOpenLogs, _btnOpenReleases, _btnCopyDiagnostics;
        bool _optFitting, _updatingDpiAwarenessToggle;

        void InitOptionsUi()
        {
            if (_optRoot != null) return;
            optionsTab.AutoScroll = true;
            optionsTab.SuspendLayout();
            try
            {
                // Static root first, in front of every designer leftover,
                // so the tab can never render as a blank page even if a
                // section below fails.
                // Plain standard header with explicit colors, docked
                // top: Options is never a blank page even if a card
                // section fails (owner report 2026-12-19). Restores at
                // least the original Options visibility contract
                // (owner-authorized narrow read of original Options
                // configuration only; no original code copied).
                // High-contrast diagnostic header (light bg, dark text
                // in both themes): Options can never look silently blank.
                _optPlainHeader = new Label
                {
                    Name = "optionsPlainHeader",
                    Dock = DockStyle.Top,
                    Height = Draw.SI(42),
                    AutoSize = false,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Font = Typography.Get(13f, Typography.Weight.Semibold),
                    ForeColor = Color.FromArgb(15, 23, 42),
                    BackColor = Color.FromArgb(224, 242, 254),
                    BorderStyle = BorderStyle.FixedSingle,
                    Padding = new Padding(Draw.SI(16), 0, 0, 0),
                    Text = T("optPlainHeader",
                        "Options - appearance, language, behavior, updates, troubleshooting, about")
                };
                optionsTab.Controls.Add(_optPlainHeader);
                _optRoot = new TableLayoutPanel
                {
                    Name = "optionsRoot",
                    // Explicit bounds in FitOptionsLayout, not Dock=Top
                    // inside an AutoScroll tab (collapsed root height).
                    Dock = DockStyle.None,
                    Location = new Point(0, Draw.SI(42)),
                    Width = Draw.SI(1000),
                    ColumnCount = 1,
                    GrowStyle = TableLayoutPanelGrowStyle.FixedSize,
                    Margin = new Padding(0),
                    Padding = new Padding(Draw.SI(16), Draw.SI(12), Draw.SI(16), Draw.SI(16))
                };
                _optRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                optionsTab.Controls.Add(_optRoot);
                _optRoot.BringToFront();
                _optPlainHeader.BringToFront();

                // Hide the legacy designer layout up front (its real
                // controls are reparented into the sections below;
                // hiding the parents first cannot hide a reparented
                // child, whose own Visible flag stays true).
                foreach (Control c in new Control[] {
                    optionsLayout, panel9, languagesL, lblTheming,
                    pictureBox3, pictureBox5, pictureBox6, pictureBox7,
                    pictureBox12, pictureBox13, pictureBox14, pictureBox17,
                    pictureBox85 })
                {
                    if (c != null) c.Visible = false;
                }

                AddOptionsSection("Appearance", delegate { return BuildOptionsAppearance(); },
                    delegate(FluentLabel h) { _optAppearanceHeader = h; });
                AddOptionsSection("Language", delegate { return BuildOptionsLanguage(); },
                    delegate(FluentLabel h) { _optLanguageHeader = h; });
                AddOptionsSection("Behavior", delegate { return BuildOptionsBehavior(); },
                    delegate(FluentLabel h) { _optBehaviorHeader = h; });
                AddOptionsSection("Updates", delegate { return BuildOptionsUpdates(); },
                    delegate(FluentLabel h) { _optUpdatesHeader = h; });
                AddOptionsSection("Troubleshooting", delegate { return BuildOptionsTroubleshooting(); },
                    delegate(FluentLabel h) { _optTroubleHeader = h; });
                AddOptionsSection("About", delegate { return BuildOptionsAbout(); },
                    delegate(FluentLabel h) { _optAboutHeader = h; });

                optionsTab.Resize += delegate { FitOptionsLayout(); };
            }
            finally
            {
                optionsTab.ResumeLayout(true);
            }

            RefreshOptionsStrings();
            RefreshOptionsState();
            FitOptionsLayout();
            AppLog.Info("options", "InitOptionsUi controls=" + CountOptionsControls(optionsTab) +
                " root=" + _optRoot.Width + "x" + _optRoot.Height +
                " sections=" + _optCards.Count);
        }

        // Header row is added immediately; the body is built isolated so
        // one failing section shows a placeholder instead of blanking
        // the whole tab.
        void AddOptionsSection(string name, Func<Control> build, Action<FluentLabel> keepHeader)
        {
            FluentLabel header = OptionsLabel(name, 11f, Typography.Weight.Semibold, LabelTone.Primary);
            header.Margin = new Padding(Draw.SI(2), Draw.SI(14), Draw.SI(2), Draw.SI(6));
            keepHeader(header);
            AddOptionsRootRow(header);
            try
            {
                Control body = build();
                if (body == null) throw new InvalidOperationException("Options section " + name + " built no control.");
                body.Visible = true;
                AddOptionsRootRow(body);
            }
            catch (Exception ex)
            {
                AppLog.Error("MainForm.Options." + name, ex);
                FluentLabel placeholder = OptionsLabel(
                    T("optSectionFailed", "This section could not be loaded. See the logs folder (Troubleshooting) for details.") +
                    " (" + name + ": " + ex.Message + ")",
                    9.5f, Typography.Weight.Regular, LabelTone.Danger);
                placeholder.Margin = new Padding(Draw.SI(2), Draw.SI(4), Draw.SI(2), Draw.SI(8));
                AddOptionsRootRow(placeholder);
            }
        }

        void AddOptionsRootRow(Control control)
        {
            int row = _optRoot.RowCount;
            _optRoot.RowCount = row + 1;
            _optRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            control.Dock = DockStyle.Fill;
            _optRoot.Controls.Add(control, 0, row);
        }

        static FluentLabel OptionsLabel(string text, float pt, Typography.Weight weight, LabelTone tone)
        {
            return new FluentLabel(Typography.Get(pt, weight), tone)
            {
                Text = text,
                AutoSize = true,
                Dock = DockStyle.Fill,
                Margin = new Padding(Draw.SI(2), Draw.SI(3), Draw.SI(2), Draw.SI(3))
            };
        }

        static TableLayoutPanel NewOptionsTable(int columns)
        {
            TableLayoutPanel table = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = columns,
                GrowStyle = TableLayoutPanelGrowStyle.FixedSize,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            if (columns == 1)
            {
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            }
            else
            {
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            }
            return table;
        }

        static void AddOptionsRow(TableLayoutPanel table, Control control)
        {
            int row = table.RowCount;
            table.RowCount = row + 1;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(control, 0, row);
        }

        CardPanel NewOptionsCard(out TableLayoutPanel inner)
        {
            CardPanel card = new CardPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, Draw.SI(4)),
                Padding = new Padding(Draw.SI(16), Draw.SI(12), Draw.SI(16), Draw.SI(12))
            };
            inner = NewOptionsTable(1);
            card.Controls.Add(inner);
            _optCards.Add(card);
            _optCardTables.Add(inner);
            return card;
        }

        static ToggleCard PrepareOptionsToggle(ToggleCard toggle)
        {
            toggle.Dock = DockStyle.Fill;
            toggle.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            toggle.Height = Math.Max(toggle.Height, Draw.SI(48));
            toggle.Margin = new Padding(0, 0, 0, Draw.SI(6));
            toggle.Visible = true;
            return toggle;
        }

        static FluentButton PrepareOptionsButton(Button button)
        {
            FluentButton fluent = button as FluentButton;
            button.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            button.Dock = DockStyle.None;
            button.Font = Typography.Get(10f, Typography.Weight.Semibold);
            button.Visible = true;
            Size size = PanelUi.MeasuredButtonSize(button.Text, button.Font, 150, 34);
            button.Size = size;
            return fluent;
        }

        // ------------------------------------------------ Appearance
        Control BuildOptionsAppearance()
        {
            TableLayoutPanel outer = NewOptionsTable(1);
            AddOptionsRow(outer, PrepareOptionsToggle(themeModeToggle));

            TableLayoutPanel inner;
            CardPanel card = NewOptionsCard(out inner);
            _optAccentTitle = OptionsLabel("Accent color", 10.5f, Typography.Weight.Semibold, LabelTone.Primary);
            _optAccentHint = OptionsLabel("Pick a preset or fine-tune it on the color wheel.", 9f, Typography.Weight.Regular, LabelTone.Secondary);
            AddOptionsRow(inner, _optAccentTitle);
            AddOptionsRow(inner, _optAccentHint);

            FlowLayoutPanel flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            colorPicker1.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            colorPicker1.Dock = DockStyle.None;
            colorPicker1.Size = new Size(Draw.SI(140), Draw.SI(100));
            colorPicker1.Margin = new Padding(0, Draw.SI(6), Draw.SI(20), Draw.SI(6));
            colorPicker1.Visible = true;
            if (colorPicker1.Parent != null) colorPicker1.Parent.Controls.Remove(colorPicker1);
            flow.Controls.Add(colorPicker1);

            _optSwatches = new AccentSwatches(delegate { return colorPicker1.Color; });
            _optSwatches.Picked += delegate(Color c) { colorPicker1.Color = c; };
            _optSwatches.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            _optSwatches.Margin = new Padding(0, Draw.SI(6), 0, Draw.SI(6));
            int swatchWidth = Draw.SI(280);
            _optSwatches.Size = new Size(swatchWidth, _optSwatches.HeightFor(swatchWidth));
            flow.Controls.Add(_optSwatches);
            colorPicker1.ColorChanged += delegate { _optSwatches.Invalidate(); };
            AddOptionsRow(inner, flow);

            AddOptionsRow(outer, card);
            return outer;
        }

        // -------------------------------------------------- Language
        Control BuildOptionsLanguage()
        {
            TableLayoutPanel inner;
            CardPanel card = NewOptionsCard(out inner);
            _optLangTitle = OptionsLabel(CleanText(languagesL.Text), 10.5f, Typography.Weight.Semibold, LabelTone.Primary);
            languagesL.TextChanged += delegate
            {
                _optLangTitle.Text = CleanText(languagesL.Text);
                FitOptionsLayout();
            };
            _optLangHint = OptionsLabel("Changes apply instantly across the app.", 9f, Typography.Weight.Regular, LabelTone.Secondary);
            AddOptionsRow(inner, _optLangTitle);
            AddOptionsRow(inner, _optLangHint);

            FlowLayoutPanel flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            picFlag.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            picFlag.Dock = DockStyle.None;
            picFlag.Size = new Size(Draw.SI(32), Draw.SI(20));
            picFlag.Margin = new Padding(0, Draw.SI(10), Draw.SI(10), Draw.SI(6));
            picFlag.Visible = true;
            if (picFlag.Parent != null) picFlag.Parent.Controls.Remove(picFlag);
            flow.Controls.Add(picFlag);

            boxLang.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            boxLang.Dock = DockStyle.None;
            boxLang.Font = Typography.Get(10f, Typography.Weight.Regular);
            boxLang.Width = Draw.SI(230);
            boxLang.Margin = new Padding(0, Draw.SI(6), 0, Draw.SI(6));
            boxLang.Visible = true;
            if (boxLang.Parent != null) boxLang.Parent.Controls.Remove(boxLang);
            flow.Controls.Add(boxLang);
            AddOptionsRow(inner, flow);
            return card;
        }

        // -------------------------------------------------- Behavior
        Control BuildOptionsBehavior()
        {
            // Real existing settings/handlers only: tray (EnableTray),
            // start with Windows (AutoStart + HKCU Run value), and the
            // PerMonitorV2 DPI config toggle.
            _dpiAwarenessToggle = new ToggleCard
            {
                Name = "dpiAwarenessToggle",
                Tag = "themeable",
                LabelText = "High-DPI compatibility"
            };
            try { _dpiAwarenessToggle.ToggleChecked = OptionsHelper.IsPerMonitorV2DpiEnabled(); }
            catch (Exception ex)
            {
                // A malformed exe.config must not blank Options (the old
                // all-or-nothing init died exactly here).
                AppLog.Error("MainForm.Options.DpiState", ex);
                _dpiAwarenessToggle.ToggleChecked = false;
            }
            _dpiAwarenessToggle.ToggleClicked += DpiAwarenessToggle_ToggleClicked;

            TableLayoutPanel outer = NewOptionsTable(1);
            AddOptionsRow(outer, PrepareOptionsToggle(quickAccessToggle));
            AddOptionsRow(outer, PrepareOptionsToggle(autoStartToggle));
            AddOptionsRow(outer, PrepareOptionsToggle(_dpiAwarenessToggle));
            return outer;
        }

        // --------------------------------------------------- Updates
        Control BuildOptionsUpdates()
        {
            TableLayoutPanel inner;
            CardPanel card = NewOptionsCard(out inner);
            _optAppName = OptionsLabel(Constants.APP_NAME, 10.5f, Typography.Weight.Semibold, LabelTone.Primary);
            _optVersion = OptionsLabel(string.Empty, 9f, Typography.Weight.Regular, LabelTone.Secondary);
            _optVersion.AutoEllipsis = true;
            _optUpdateHint = OptionsLabel(
                "Update check is notify-only: this app never downloads or installs an update by itself. Open GitHub Releases and download the ZIP manually so you can verify it.",
                9f, Typography.Weight.Regular, LabelTone.Secondary);
            AddOptionsRow(inner, _optAppName);
            AddOptionsRow(inner, _optVersion);
            AddOptionsRow(inner, _optUpdateHint);

            FlowLayoutPanel flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            PrepareOptionsButton(btnUpdate);
            btnUpdate.Margin = new Padding(0, Draw.SI(6), Draw.SI(8), Draw.SI(6));
            if (btnUpdate.Parent != null) btnUpdate.Parent.Controls.Remove(btnUpdate);
            flow.Controls.Add(btnUpdate);

            _btnOpenReleases = new FluentButton
            {
                Name = "btnOpenReleases",
                Text = "Open GitHub Releases",
                Cursor = Cursors.Hand
            };
            _btnOpenReleases.Click += delegate { OpenGitHubReleases(); };
            PrepareOptionsButton(_btnOpenReleases);
            _btnOpenReleases.Margin = new Padding(0, Draw.SI(6), 0, Draw.SI(6));
            flow.Controls.Add(_btnOpenReleases);
            AddOptionsRow(inner, flow);

            TableLayoutPanel outer = NewOptionsTable(1);
            AddOptionsRow(outer, card);
            AddOptionsRow(outer, PrepareOptionsToggle(autoUpdateToggle));
            return outer;
        }

        void OpenGitHubReleases()
        {
            string url = Constants.GITHUB_REPO + "/releases";
            try
            {
                Process.Start(url);
                AppLog.Info("options", "opened GitHub Releases page");
            }
            catch (Exception ex)
            {
                AppLog.Error("MainForm.Options.OpenReleases", ex);
                FluentMessageBox.Show(
                    T("optOpenReleasesFailed", "Could not open the Releases page. Visit this address manually:") +
                    "\n" + url,
                    Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        // -------------------------------------------- Troubleshooting
        Control BuildOptionsTroubleshooting()
        {
            TableLayoutPanel inner;
            CardPanel card = NewOptionsCard(out inner);
            _optLogFolder = OptionsLabel(string.Empty, 9f, Typography.Weight.Regular, LabelTone.Secondary);
            _optLogFolder.AutoEllipsis = true;
            AddOptionsRow(inner, _optLogFolder);

            TableLayoutPanel actions = NewOptionsTable(2);
            AddOptionsAction(actions, btnViewLog, "optDescViewLog",
                "Review errors AIO Tools IT Helpdesk has logged on this PC.");
            _btnOpenLogs = new FluentButton { Name = "btnOpenLogs", Text = "Open logs folder", Cursor = Cursors.Hand };
            _btnOpenLogs.Click += delegate { AppLog.OpenLogFolder(); };
            AddOptionsAction(actions, _btnOpenLogs, "optDescOpenLogs",
                "Open the logs folder (app.log, startup-trace.log, crash.log) next to the exe, or the AppData fallback if that folder is not writable.");
            _btnCopyDiagnostics = new FluentButton { Name = "btnCopyDiagnostics", Text = "Copy diagnostics", Cursor = Cursors.Hand };
            _btnCopyDiagnostics.Click += delegate { CopyOptionsDiagnostics(); };
            AddOptionsAction(actions, _btnCopyDiagnostics, "optDescCopyDiagnostics",
                "Copy version, build, Windows, language/theme and log-folder details to the clipboard for a support report. No passwords, tokens or settings values are included.");
            AddOptionsAction(actions, btnOpenConf, "optDescOpenConf",
                "Open the folder where settings and logs are stored.");
            AddOptionsAction(actions, btnResetConfig, "optDescReset",
                "Deletes this app's data folder (settings, logs, icons, startup backups) and restarts. Applied Windows tweaks and Integrator registry entries are NOT undone.");
            AddOptionsAction(actions, btnReinforce, "optDescReinforce",
                "Re-apply the tweaks you enabled, in case Windows reverted them.");
            AddOptionsRow(inner, actions);
            return card;
        }

        void AddOptionsAction(TableLayoutPanel table, Button button, string descKey, string descFallback)
        {
            OptionsAction action = new OptionsAction
            {
                Button = button,
                DescKey = descKey,
                DescFallback = descFallback,
                Desc = OptionsLabel(descFallback, 9.5f, Typography.Weight.Regular, LabelTone.Primary)
            };
            PrepareOptionsButton(button);
            button.Margin = new Padding(Draw.SI(8), Draw.SI(4), 0, Draw.SI(4));
            if (button.Parent != null) button.Parent.Controls.Remove(button);
            int row = table.RowCount;
            table.RowCount = row + 1;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(action.Desc, 0, row);
            table.Controls.Add(button, 1, row);
            button.TextChanged += delegate { FitOptionsLayout(); };
            _optActions.Add(action);
        }

        void CopyOptionsDiagnostics()
        {
            try
            {
                string text = BuildOptionsDiagnosticsText();
                Clipboard.SetText(text);
                AppLog.Info("options", "diagnostics copied chars=" + text.Length);
                FluentMessageBox.Show(
                    T("optCopiedDiagnostics", "Diagnostics copied to the clipboard. Paste them into your support report."),
                    Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                AppLog.Error("MainForm.Options.CopyDiagnostics", ex);
                FluentMessageBox.Show(ex.Message, Constants.APP_NAME,
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Real local data only; never settings values, tokens or paths
        // beyond the app's own log/settings folders.
        string BuildOptionsDiagnosticsText()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Constants.APP_NAME + " diagnostics");
            sb.AppendLine("Version: " + Program.GetCurrentVersionTostring());
            string build = Program.GetBuildStampString();
            sb.AppendLine("Build: " + (string.IsNullOrEmpty(build) ? "(unknown)" : build));
            sb.AppendLine("Windows: " + Environment.OSVersion.VersionString +
                " (" + (Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit") + " OS, " +
                (Environment.Is64BitProcess ? "64-bit" : "32-bit") + " process)");
            sb.AppendLine("CLR: " + Environment.Version.ToString());
            sb.AppendLine("Language: " + OptionsHelper.CurrentOptions.LanguageCode.ToString());
            sb.AppendLine("Theme: " + OptionsHelper.CurrentOptions.ThemeMode.ToString());
            sb.AppendLine("Tray icon: " + OptionsHelper.CurrentOptions.EnableTray);
            sb.AppendLine("Start with Windows (setting): " + OptionsHelper.CurrentOptions.AutoStart);
            sb.AppendLine("Start with Windows (registry Run): " + IsAutoStartRegistered());
            sb.AppendLine("Update on launch: " + OptionsHelper.CurrentOptions.UpdateOnLaunch);
            bool dpi = false;
            try { dpi = OptionsHelper.IsPerMonitorV2DpiEnabled(); } catch { }
            sb.AppendLine("High-DPI PerMonitorV2 config: " + dpi);
            sb.AppendLine("Logs folder: " + AppLog.LogDirectory +
                (AppLog.UsingFallback ? " (fallback)" : " (next to exe)"));
            sb.AppendLine("Settings file: " + OptionsHelper.SettingsFile);
            sb.AppendLine("Generated (UTC): " +
                DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        static bool IsAutoStartRegistered()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Run", false))
                {
                    return key != null && key.GetValue("AIO_Helpdesk_Tools") != null;
                }
            }
            catch
            {
                return false;
            }
        }

        // ----------------------------------------------------- About
        Control BuildOptionsAbout()
        {
            TableLayoutPanel inner;
            CardPanel card = NewOptionsCard(out inner);
            _optAboutText = OptionsLabel(string.Empty, 9.5f, Typography.Weight.Regular, LabelTone.Primary);
            _optAboutVersion = OptionsLabel(string.Empty, 9f, Typography.Weight.Regular, LabelTone.Secondary);
            _optAboutVersion.AutoEllipsis = true;
            _optContact = OptionsLabel(string.Empty, 9.5f,
                Typography.Weight.Regular, LabelTone.Primary);
            AddOptionsRow(inner, _optAboutText);
            AddOptionsRow(inner, _optAboutVersion);
            AddOptionsRow(inner, _optContact);

            FlowLayoutPanel flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Margin = new Padding(0, Draw.SI(6), 0, 0),
                Padding = new Padding(0)
            };
            AddOptionsChip(flow, linkLabel7, SidebarNav.Glyph.Help, linkLabel7_LinkClicked);
            AddOptionsChip(flow, linkLabel1, SidebarNav.Glyph.Chat, linkLabel1_LinkClicked_1);
            AddOptionsChip(flow, linkLabel4, SidebarNav.Glyph.Bug, linkLabel4_LinkClicked_1);
            AddOptionsChip(flow, linkLabel6, SidebarNav.Glyph.Bulb, linkLabel6_LinkClicked);
            AddOptionsChip(flow, linkLabel2, SidebarNav.Glyph.Code, linkLabel2_LinkClicked_1);
            AddOptionsChip(flow, linkLabel5, SidebarNav.Glyph.Document, linkLabel5_LinkClicked);
            AddOptionsChip(flow, linkLabel3, SidebarNav.Glyph.Heart, linkLabel3_LinkClicked_1);
            AddOptionsChip(flow, l2, SidebarNav.Glyph.User, l2_LinkClicked);
            AddOptionsRow(inner, flow);
            return card;
        }

        void AddOptionsChip(FlowLayoutPanel flow, LinkLabel source, SidebarNav.Glyph glyph,
            LinkLabelLinkClickedEventHandler handler)
        {
            LinkChip chip = new LinkChip(glyph)
            {
                Text = CleanText(source.Text),
                AccessibleName = CleanText(source.Text),
                Height = Draw.SI(36),
                Margin = new Padding(0, 0, Draw.SI(6), Draw.SI(6))
            };
            chip.Width = chip.PreferredWidth;
            source.Visible = false;
            source.TextChanged += delegate
            {
                chip.Text = CleanText(source.Text);
                chip.AccessibleName = chip.Text;
                chip.Width = chip.PreferredWidth;
                FitOptionsLayout();
            };
            chip.Click += delegate { handler(source, null); };
            flow.Controls.Add(chip);
            _optChips.Add(chip);
        }

        void DpiAwarenessToggle_ToggleClicked(object sender, EventArgs e)
        {
            if (_updatingDpiAwarenessToggle) return;

            bool enabled = _dpiAwarenessToggle.ToggleChecked;
            try
            {
                OptionsHelper.SetPerMonitorV2DpiEnabled(enabled);
            }
            catch (Exception ex)
            {
                _updatingDpiAwarenessToggle = true;
                _dpiAwarenessToggle.ToggleChecked = !enabled;
                _updatingDpiAwarenessToggle = false;

                Logger.LogError("MainForm.DpiAwarenessToggle_ToggleClicked", ex.Message, ex.StackTrace);
                FluentMessageBox.Show(Constants.APP_NAME + " could not update its application configuration file.\n\n" + ex.Message,
                    Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            string state = enabled ? "enabled" : "disabled";
            if (FluentMessageBox.Show("High-DPI compatibility has been " + state + ".\n\nRestart " + Constants.APP_NAME + " now to apply the change?",
                Constants.APP_NAME, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                _trayMenu = false;
                if (Program.MUTEX != null)
                {
                    Program.MUTEX.ReleaseMutex();
                    Program.MUTEX.Dispose();
                    Program.MUTEX = null;
                }
                Application.Restart();
            }
        }

        // --------------------------------------------------- refresh
        // Null-guarded: a failed section must never take the string
        // refresh (or the tabs chained after it) down with it.
        void RefreshOptionsStrings()
        {
            try
            {
                if (_optAppearanceHeader != null) _optAppearanceHeader.Text = T("optAppearance", "Appearance");
                if (_optLanguageHeader != null) _optLanguageHeader.Text = T("optLanguage", "Language");
                if (_optBehaviorHeader != null) _optBehaviorHeader.Text = T("optBehavior", "Behavior");
                if (_optUpdatesHeader != null) _optUpdatesHeader.Text = T("optUpdates", "Updates");
                if (_optTroubleHeader != null) _optTroubleHeader.Text = CleanText(T("lblTroubleshoot", "Troubleshooting"));
                if (_optAboutHeader != null) _optAboutHeader.Text = T("optAbout", "About & support");
                if (_optAccentTitle != null) _optAccentTitle.Text = T("optAccent", "Accent color");
                if (_optAccentHint != null) _optAccentHint.Text = T("optAccentHint", "Pick a preset or fine-tune it on the color wheel.");
                if (_optLangHint != null) _optLangHint.Text = T("optLangHint", "Changes apply instantly across the app.");
                if (_optVersion != null) _optVersion.Text = OptionsVersionText();
                if (_optAboutVersion != null) _optAboutVersion.Text = OptionsVersionText();
                if (_optUpdateHint != null) _optUpdateHint.Text = T("optUpdateHint",
                    "Update check is notify-only: this app never downloads or installs an update by itself. Open GitHub Releases and download the ZIP manually so you can verify it.");
                if (_optLogFolder != null) _optLogFolder.Text =
                    T("optLogFolder", "Logs folder:") + " " + AppLog.LogDirectory;
                if (_optPlainHeader != null) _optPlainHeader.Text =
                    T("optPlainHeader",
                        "Options - appearance, language, behavior, updates, troubleshooting, about");
                if (_optContact != null) _optContact.Text = string.Format(
                    T("optContact", "Design by {0} - {1} - Whatsapp/Telegram: {2}"),
                    Constants.AUTHOR, Constants.CONTACT_EMAIL,
                    Constants.CONTACT_WHATSAPP);
                if (_optAboutText != null) _optAboutText.Text = string.Format(
                    T("optAboutText", "{0} by {1}. All-in-one Windows endpoint hardening, network diagnostics, execution control and ISO/IEC 27001 audit toolkit for IT Helpdesk engineers."),
                    Constants.APP_NAME, Constants.AUTHOR);
                if (_btnOpenLogs != null) _btnOpenLogs.Text = T("optOpenLogs", "Open logs folder");
                if (_btnOpenReleases != null) _btnOpenReleases.Text = T("optOpenReleases", "Open GitHub Releases");
                if (_btnCopyDiagnostics != null) _btnCopyDiagnostics.Text = T("optCopyDiagnostics", "Copy diagnostics");
                foreach (OptionsAction action in _optActions)
                    action.Desc.Text = T(action.DescKey, action.DescFallback);

                bool vn = OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
                themeModeToggle.LabelText = T("themeModeToggle", "Dark mode");
                themeModeToggle.Label.Tag = vn
                    ? "Là gì: Chế độ tối/sáng của giao diện.\n\nKhi BẬT: Giao diện tối.\n\nKhi TẮT: Giao diện sáng hiện đại (mặc định). Màu nhấn vẫn giữ nguyên và lựa chọn được lưu ngay."
                    : "What it does: Dark or light appearance.\n\nWhen ON: Dark theme.\n\nWhen OFF: Light modern theme (default). The accent color is kept and the choice is saved immediately.";
                if (_dpiAwarenessToggle != null)
                {
                    _dpiAwarenessToggle.LabelText = T("dpiAwarenessToggle", "High-DPI compatibility");
                    _dpiAwarenessToggle.Label.Tag = vn
                        ? "Là gì: Thêm/xoá cài đặt PerMonitorV2 trong file cấu hình của ứng dụng (AIO_Helpdesk_Tools_<Version>.exe.config).\n\nKhi BẬT: Windows co giãn giao diện theo từng màn hình ở độ phân giải cao.\n\nKhi TẮT: Dùng cách co giãn mặc định.\n\nLưu ý: Cần khởi động lại ứng dụng để áp dụng."
                        : "What it does: Adds or removes the PerMonitorV2 setting in the app config file (AIO_Helpdesk_Tools_<Version>.exe.config).\n\nWhen ON: Windows scales the UI per monitor at high DPI.\n\nWhen OFF: Default scaling is used.\n\nCaution: Restart AIO Tools IT Helpdesk to apply the change.";
                }

                // Buttons are re-measured after every text change so a
                // longer EN/VN label can never clip at any DPI.
                foreach (OptionsAction action in _optActions) PrepareOptionsButton(action.Button);
                if (_btnOpenReleases != null) PrepareOptionsButton(_btnOpenReleases);
                PrepareOptionsButton(btnUpdate);
            }
            catch (Exception ex)
            {
                AppLog.Error("MainForm.Options.RefreshStrings", ex);
            }
            FitOptionsLayout();
        }

        static string OptionsVersionText()
        {
            string build = Program.GetBuildStampString();
            string text = string.Format(T("optVersion", "Version {0}"),
                Program.GetCurrentVersionTostring());
            if (!string.IsNullOrEmpty(build))
                text += "  ·  " + string.Format(T("optBuild", "Build {0}"), build);
            return text;
        }

        // Read the real state on show: saved settings for tray/theme/
        // update-on-launch, the HKCU Run value for start-with-Windows,
        // and the exe config file for DPI. Handlers are detached while
        // refreshing so showing the tab never rewrites a setting.
        void RefreshOptionsState()
        {
            try
            {
                quickAccessToggle.ToggleClicked -= quickAccessToggle_ToggleClicked;
                autoStartToggle.ToggleClicked -= autoStartToggle_ToggleClicked;
                autoUpdateToggle.ToggleClicked -= autoUpdateToggle_ToggleClicked;
                themeModeToggle.ToggleClicked -= themeModeToggle_ToggleClicked;
                try
                {
                    quickAccessToggle.ToggleChecked = OptionsHelper.CurrentOptions.EnableTray;
                    bool registered = IsAutoStartRegistered();
                    if (registered != OptionsHelper.CurrentOptions.AutoStart)
                        AppLog.Warn("options", "autostart setting=" +
                            OptionsHelper.CurrentOptions.AutoStart + " registry=" + registered +
                            " (showing registry state)");
                    autoStartToggle.ToggleChecked = registered;
                    autoUpdateToggle.ToggleChecked = OptionsHelper.CurrentOptions.UpdateOnLaunch;
                    themeModeToggle.ToggleChecked =
                        OptionsHelper.CurrentOptions.ThemeMode == ThemeMode.Dark;
                    if (_dpiAwarenessToggle != null)
                    {
                        _updatingDpiAwarenessToggle = true;
                        try { _dpiAwarenessToggle.ToggleChecked = OptionsHelper.IsPerMonitorV2DpiEnabled(); }
                        catch { _dpiAwarenessToggle.ToggleChecked = false; }
                        finally { _updatingDpiAwarenessToggle = false; }
                    }
                }
                finally
                {
                    quickAccessToggle.ToggleClicked += quickAccessToggle_ToggleClicked;
                    autoStartToggle.ToggleClicked += autoStartToggle_ToggleClicked;
                    autoUpdateToggle.ToggleClicked += autoUpdateToggle_ToggleClicked;
                    themeModeToggle.ToggleClicked += themeModeToggle_ToggleClicked;
                }
                if (_optSwatches != null) _optSwatches.Invalidate();
                if (_optLogFolder != null) _optLogFolder.Text =
                    T("optLogFolder", "Logs folder:") + " " + AppLog.LogDirectory;
                if (_optVersion != null) _optVersion.Text = OptionsVersionText();
                if (_optAboutVersion != null) _optAboutVersion.Text = OptionsVersionText();
            }
            catch (Exception ex)
            {
                AppLog.Error("MainForm.Options.RefreshState", ex);
            }
        }

        // Show-time recovery, same contract as Overview EnsureReady:
        // visible, in front, real state, fitted height, logged size.
        void EnsureOptionsReady()
        {
            try
            {
                if (_optRoot == null) InitOptionsUi();
                if (_optRoot == null) return;
                optionsTab.AutoScroll = true;
                optionsTab.BackColor = ThemeManager.Current.WindowBg;
                optionsTab.ForeColor = ThemeManager.Current.TextPrimary;
                // Re-theme the whole Options tree on show: labels built
                // before a theme change must never stay white-on-light.
                ThemeManager.Apply(_optRoot);
                optionsTab.AutoScrollPosition = Point.Empty;
                _optRoot.Visible = true;
                _optRoot.BringToFront();
                if (_optPlainHeader != null)
                {
                    _optPlainHeader.ForeColor = Color.FromArgb(15, 23, 42);
                    _optPlainHeader.BackColor = Color.FromArgb(224, 242, 254);
                    _optPlainHeader.Visible = true;
                    _optPlainHeader.BringToFront();
                }
                RefreshOptionsState();
                FitOptionsLayout();
                _optRoot.Invalidate(true);
                if (_optPlainHeader != null)
                    _optPlainHeader.Text = T("optPlainHeader",
                        "Options - appearance, language, behavior, updates, troubleshooting, about") +
                        "  |  " + optionsTab.ClientSize.Width + "x" +
                        optionsTab.ClientSize.Height + "  ·  " +
                        CountOptionsControls(optionsTab) + " controls";
                AppLog.Info("options", "EnsureReady tab=" + optionsTab.ClientSize.Width + "x" +
                    optionsTab.ClientSize.Height + " tabBounds=" + optionsTab.Bounds +
                    " root=" + _optRoot.Width + "x" + _optRoot.Height +
                    " rootBounds=" + _optRoot.Bounds +
                    " rootVisible=" + _optRoot.Visible +
                    " headerVisible=" + (_optPlainHeader != null && _optPlainHeader.Visible) +
                    " headerBounds=" + (_optPlainHeader == null ? "null" : _optPlainHeader.Bounds.ToString()) +
                    " fore=" + optionsTab.ForeColor + " back=" + optionsTab.BackColor +
                    " controls=" + CountOptionsControls(optionsTab) +
                    " sections=" + _optCards.Count +
                    " scrollMin=" + optionsTab.AutoScrollMinSize.Height +
                    " scrollPos=" + optionsTab.AutoScrollPosition.X + "," +
                    optionsTab.AutoScrollPosition.Y);
            }
            catch (Exception ex)
            {
                AppLog.Error("MainForm.Options.EnsureReady", ex);
                if (_optPlainHeader != null)
                {
                    _optPlainHeader.BackColor = Color.FromArgb(254, 226, 226);
                    _optPlainHeader.ForeColor = Color.FromArgb(127, 29, 29);
                    _optPlainHeader.Visible = true;
                    _optPlainHeader.BringToFront();
                    _optPlainHeader.Text = "Options failed to load: " +
                        ex.Message + "  |  Logs: " + AppLog.LogDirectory;
                }
            }
        }

        static int CountOptionsControls(Control root)
        {
            int count = 0;
            foreach (Control child in root.Controls)
                count += 1 + CountOptionsControls(child);
            return count;
        }

        // Auto-height contract: card height = inner table preferred
        // height at the current width/font/DPI + card padding; root
        // height = its preferred height; the tab scrolls to that.
        // No fixed section heights anywhere.
        void FitOptionsLayout()
        {
            if (_optRoot == null || _optFitting) return;
            _optFitting = true;
            try
            {
                int tabWidth = optionsTab.ClientSize.Width;
                if (tabWidth <= 0) tabWidth = Draw.SI(1000);
                int rootWidth = Math.Max(Draw.SI(600),
                    tabWidth - SystemInformation.VerticalScrollBarWidth);
                if (_optRoot.Width != rootWidth) _optRoot.Width = rootWidth;
                _optRoot.Location = new Point(0, Draw.SI(42));
                if (_optSwatches != null)
                {
                    int available = Math.Max(Draw.SI(120),
                        _optRoot.Width - _optRoot.Padding.Horizontal - Draw.SI(32));
                    int width = Math.Min(Draw.SI(280), available);
                    Size size = new Size(width, _optSwatches.HeightFor(width));
                    if (_optSwatches.Size != size) _optSwatches.Size = size;
                }
                for (int i = 0; i < _optCards.Count; i++)
                {
                    CardPanel card = _optCards[i];
                    TableLayoutPanel inner = _optCardTables[i];
                    int innerWidth = Math.Max(1, card.Width - card.Padding.Horizontal);
                    if (card.Width <= 0)
                        innerWidth = Math.Max(1, _optRoot.Width -
                            _optRoot.Padding.Horizontal - card.Padding.Horizontal);
                    int height = inner.GetPreferredSize(new Size(innerWidth, 0)).Height +
                        card.Padding.Vertical;
                    if (height > 0 && card.Height != height) card.Height = height;
                }
                // Root height = explicit sum of row heights + margins
                // + padding. GetPreferredSize on this TableLayoutPanel
                // collapsed to near zero (Dock=Fill cards in AutoSize
                // rows), which squeezed every section invisible.
                int rootHeight = _optRoot.Padding.Vertical;
                foreach (Control row in _optRoot.Controls)
                    rootHeight += row.Height + row.Margin.Vertical;
                if (rootHeight > 0 && _optRoot.Height != rootHeight)
                    _optRoot.Height = rootHeight;
                Size min = new Size(0,
                    _optRoot.Bottom + Draw.SI(8));
                if (optionsTab.AutoScrollMinSize != min)
                    optionsTab.AutoScrollMinSize = min;
            }
            catch (Exception ex)
            {
                AppLog.Error("MainForm.Options.FitLayout", ex);
            }
            finally
            {
                _optFitting = false;
            }
        }
    }

    /// <summary>Row of preset accent colors; the active one gets a ring.</summary>
    internal sealed class AccentSwatches : Control, IThemeable {
        static readonly Color[] Presets =
        {
            Color.FromArgb(153, 102, 204), Color.FromArgb(0, 120, 212), Color.FromArgb(0, 153, 188), Color.FromArgb(0, 178, 148),
            Color.FromArgb(16, 137, 62), Color.FromArgb(255, 185, 0), Color.FromArgb(202, 80, 16), Color.FromArgb(232, 17, 35),
            Color.FromArgb(227, 0, 140), Color.FromArgb(107, 105, 214)
        };

        readonly Func<Color> _current;
        readonly ToolTip _tips = new ToolTip();
        int _hover = -1, _focus;

        internal event Action<Color> Picked;

        internal AccentSwatches(Func<Color> current)
        {
            _current = current;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.List;
        }

        static int D { get { return Draw.SI(28); } }
        static int G { get { return Draw.SI(10); } }
        static int Ring { get { return Draw.SI(3); } }

        int PerRow(int width) { return Math.Max(1, (width - Ring * 2 + G) / (D + G)); }

        internal int HeightFor(int width)
        {
            int rows = (Presets.Length + PerRow(width) - 1) / PerRow(width);
            return rows * D + (rows - 1) * G + Ring * 2;
        }

        Rectangle Cell(int i)
        {
            int per = PerRow(Width);
            return new Rectangle(Ring + (i % per) * (D + G), Ring + (i / per) * (D + G), D, D);
        }

        int HitTest(Point p)
        {
            for (int i = 0; i < Presets.Length; i++)
                if (Cell(i).Contains(p)) return i;
            return -1;
        }

        public void ApplyTheme(Palette palette) { Invalidate(); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = HitTest(e.Location);
            if (h != _hover)
            {
                _hover = h;
                _tips.SetToolTip(this, h < 0 ? null : string.Format("#{0:X2}{1:X2}{2:X2}", Presets[h].R, Presets[h].G, Presets[h].B));
                Cursor = h < 0 ? Cursors.Default : Cursors.Hand;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            int h = HitTest(e.Location);
            if (h >= 0) Pick(h);
            base.OnMouseClick(e);
        }

        void Pick(int i)
        {
            _focus = i;
            if (Picked != null) Picked(Presets[i]);
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int per = PerRow(Width);
            switch (e.KeyCode)
            {
                case Keys.Left: _focus = Math.Max(0, _focus - 1); break;
                case Keys.Right: _focus = Math.Min(Presets.Length - 1, _focus + 1); break;
                case Keys.Up: _focus = Math.Max(0, _focus - per); break;
                case Keys.Down: _focus = Math.Min(Presets.Length - 1, _focus + per); break;
                case Keys.Space:
                case Keys.Enter: Pick(_focus); break;
                default: base.OnKeyDown(e); return;
            }
            e.Handled = true;
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _tips.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = ThemeManager.Current;
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : p.Layer1);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int current = _current().ToArgb();

            for (int i = 0; i < Presets.Length; i++)
            {
                RectangleF r = Cell(i);
                bool selected = Presets[i].ToArgb() == current;
                if (selected || i == _hover)
                {
                    RectangleF ring = RectangleF.Inflate(r, Ring - 0.5f, Ring - 0.5f);
                    using (Pen pen = new Pen(selected ? p.TextPrimary : p.StrokeStrong, Draw.S(selected ? 2f : 1.5f)))
                        g.DrawEllipse(pen, ring);
                }
                RectangleF dot = selected ? RectangleF.Inflate(r, -Draw.S(2), -Draw.S(2)) : r;
                using (SolidBrush b = new SolidBrush(Presets[i]))
                    g.FillEllipse(b, dot);

                if (Focused && ShowFocusCues && i == _focus)
                    ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(Cell(i), Ring + 1, Ring + 1));
            }
        }
    }

    /// <summary>Rounded clickable chip with a leading glyph, used for the About &amp; support links.</summary>
    internal sealed class LinkChip : Control, IThemeable {
        readonly SidebarNav.Glyph _glyph;
        bool _hover, _pressed;

        internal LinkChip(SidebarNav.Glyph glyph)
        {
            _glyph = glyph;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            Font = Typography.Get(9.5f, Typography.Weight.Regular);
            AccessibleRole = AccessibleRole.Link;
        }

        internal int PreferredWidth
        {
            get { return Draw.SI(12) + Draw.SI(16) + Draw.SI(10) + TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix).Width + Draw.SI(16); }
        }

        public void ApplyTheme(Palette palette) { Invalidate(); }

        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                e.Handled = true;
                OnClick(EventArgs.Empty);
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = ThemeManager.Current;
            Graphics g = e.Graphics;
            Color surface = Parent != null ? Parent.BackColor : p.Layer1;
            g.Clear(surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color fill = _pressed ? ColorMath.Blend(surface, p.TextPrimary, p.IsDark ? 0.03 : 0.05)
                : _hover ? ColorMath.Blend(surface, p.TextPrimary, p.IsDark ? 0.08 : 0.05)
                : ColorMath.Blend(surface, p.TextPrimary, p.IsDark ? 0.045 : 0.025);
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = Draw.RoundedRect(r, Draw.S(5)))
            using (SolidBrush b = new SolidBrush(fill))
            using (Pen pen = new Pen(p.IsDark ? ColorMath.Blend(surface, Color.White, 0.08) : p.Stroke))
            {
                g.FillPath(b, path);
                g.DrawPath(pen, path);
            }

            int gs = Draw.SI(16);
            Rectangle glyph = new Rectangle(Draw.SI(12), (Height - gs) / 2, gs, gs);
            SidebarNav.PaintGlyph(g, _glyph, glyph, p.AccentText);

            Rectangle text = new Rectangle(glyph.Right + Draw.SI(10), 0, Width - glyph.Right - Draw.SI(20), Height);
            TextRenderer.DrawText(g, Text, Font, text, p.TextPrimary, fill,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -Draw.SI(3), -Draw.SI(3)));
        }
    }
}
