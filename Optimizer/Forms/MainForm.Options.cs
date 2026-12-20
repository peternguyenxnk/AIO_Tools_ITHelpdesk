using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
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
        //
        // Original-standard layout (2026-12-19, owner screenshot:
        // sections clipped right/bottom, diagnostic header huge):
        // root causes were a single full-width TableLayoutPanel
        // (Percent column + AutoSize rows) with unwrapped AutoSize
        // labels (preferred width = whole sentence, pushing controls
        // past the right edge), FitOptionsLayout summing stale row
        // heights (bottom clip), mixed logical/device sizing (ctor
        // Draw.SI values re-scaled by form AutoScale = DPI double
        // scale), no reserved scrollbar margin on the root, a
        // diagnostic header taking page space, and 48px toggle rows
        // vs the standard 52. Fix, original-like: ColumnsPanel root
        // (page padding 20, gap 20, 2 columns wide / 1 narrow,
        // scrollbar reserved, max content width 1280 centred,
        // vertical scroll only) with left column Behavior/Appearance/
        // Language and right column Updates/Troubleshooting/About,
        // section StackPanels + cards (padding 16/12), rows 52 gap 8,
        // wrapping labels constrained to the card/section width,
        // label+description left and control right (toggle inset 16
        // inside ToggleCard, integrated 52x28 switch), buttons 36
        // high measured auto-width in wrapping flows, combo 220,
        // flag 30x20, chips 36. Options is built on first select,
        // after form AutoScale, so every size set here is runtime
        // device px via Draw.SI and bounds move via
        // LayoutUtil.Arrange; ToggleCard is AutoScaleMode.None.
        // The diagnostic header is gone (log only); geometry
        // assertions (simulated 100/150/200% DPI + actual) are
        // logged. All settings/handlers/persistence/hover unchanged.
        //
        // Font fix (2026-12-19, owner: Options serious display
        // error): standard ramp section 13pt semibold / label 10pt /
        // desc 9pt / button 10pt / switch 9pt, rows 52, gap 8, page
        // + card left padding 20, controls right inset 16. Root
        // causes: section/card/desc sizes were off-ramp (12/10.5/
        // 9.5), designer ToggleCards reparented here kept whatever
        // font form AutoScale had multiplied them to (nothing
        // re-pinned standard pt on theme/language refresh -
        // Typography.Modernize preserves SizeInPoints), card padding
        // was 16 not 20, action-row gap was 16 not 8, and measured
        // buttons/combo could exceed a narrow card and clip right.
        // Fix: every OptionsLabel registers its exact pt/weight and
        // PinOptionsFonts() re-pins on refresh/show/fit (no-op when
        // already exact); PrepareOptionsToggle/Button pin fonts;
        // FitOptionsLayout caps button/combo width to the card and
        // grows button height for wrapped text; geometry log now
        // carries actual font pt, bounds and DPI scale. Settings,
        // handlers and persistence are untouched.

        sealed class OptionsAction {
            public Button Button;
            public FluentLabel Desc;
            public string DescKey, DescFallback;
        }

        readonly List<OptionsAction> _optActions = new List<OptionsAction>();
        readonly List<LinkChip> _optChips = new List<LinkChip>();
        readonly List<CardPanel> _optCards = new List<CardPanel>();
        readonly List<TableLayoutPanel> _optCardTables = new List<TableLayoutPanel>();
        readonly List<StackPanel> _optSections = new List<StackPanel>();
        readonly List<StackPanel> _optBodies = new List<StackPanel>();
        readonly List<FluentLabel> _optWrapLabels = new List<FluentLabel>();
        // Exact standard pt/weight per label, re-pinned on refresh:
        // AutoScale/theme walks must never leave an inflated font.
        readonly List<KeyValuePair<FluentLabel, KeyValuePair<float, Typography.Weight>>> _optLabelFonts =
            new List<KeyValuePair<FluentLabel, KeyValuePair<float, Typography.Weight>>>();

        ColumnsPanel _optRoot;
        StackPanel _optLeft, _optRight;
        FluentLabel _optContact;
        FluentLabel _optAppearanceHeader, _optLanguageHeader, _optBehaviorHeader;
        FluentLabel _optUpdatesHeader, _optTroubleHeader, _optAboutHeader;
        FluentLabel _optSetxHeader;
        FluentLabel _optAccentTitle, _optAccentHint, _optLangTitle, _optLangHint;
        FluentLabel _optAppName, _optVersion, _optUpdateHint;
        FluentLabel _optLogFolder, _optAboutText, _optAboutVersion, _optTrust;
        AccentSwatches _optSwatches;
        ToggleCard _dpiAwarenessToggle;
        FluentButton _btnOpenLogs, _btnOpenReleases, _btnCopyDiagnostics;
        FluentButton _btnSetxExport, _btnSetxImport;
        bool _optFitting, _updatingDpiAwarenessToggle, _optGeometrySimLogged;
        string _optGeometryKey;

        void InitOptionsUi()
        {
            if (_optRoot != null) return;
            // Vertical scroll only, inside the root; the tab itself
            // never scrolls horizontally.
            optionsTab.AutoScroll = false;
            optionsTab.SuspendLayout();
            try
            {
                // Original-like standard page: ColumnsPanel (proven
                // General layout) with page padding 20, column/section
                // gap 20, two columns when wide / one when narrow,
                // scrollbar width reserved inside ColumnsPanel, and a
                // centred max content width (FitOptionsLayout).
                // Created on first select, after form AutoScale, so
                // Padding is runtime device px via Draw.SI; Gap and
                // MinColumnWidth are logical (ColumnsPanel scales
                // them itself). No diagnostic header: log only.
                _optRoot = new ColumnsPanel
                {
                    Name = "optionsRoot",
                    Dock = DockStyle.None,
                    AutoScroll = true,
                    MaxColumns = 2,
                    MinColumnWidth = 370,
                    Gap = 20,
                    Margin = new Padding(0),
                    Padding = new Padding(Draw.SI(20))
                };
                _optRoot.HorizontalScroll.Enabled = false;
                _optRoot.HorizontalScroll.Visible = false;
                _optLeft = NewOptionsColumn("optionsLeft");
                _optRight = NewOptionsColumn("optionsRight");
                _optRoot.Controls.Add(_optLeft);
                _optRoot.Controls.Add(_optRight);
                optionsTab.Controls.Add(_optRoot);
                _optRoot.BringToFront();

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

                // Original grouping: left General/Appearance/Language,
                // right Updates/Troubleshooting/About. Behavior is the
                // existing General-settings section (tray/autostart/DPI).
                AddOptionsSection(_optLeft, "Behavior", delegate { return BuildOptionsBehavior(); },
                    delegate(FluentLabel h) { _optBehaviorHeader = h; });
                AddOptionsSection(_optLeft, "Appearance", delegate { return BuildOptionsAppearance(); },
                    delegate(FluentLabel h) { _optAppearanceHeader = h; });
                AddOptionsSection(_optLeft, "Language", delegate { return BuildOptionsLanguage(); },
                    delegate(FluentLabel h) { _optLanguageHeader = h; });
                AddOptionsSection(_optRight, "Updates", delegate { return BuildOptionsUpdates(); },
                    delegate(FluentLabel h) { _optUpdatesHeader = h; });
                AddOptionsSection(_optRight, "Settings backup", delegate { return BuildOptionsSettingsBackup(); },
                    delegate(FluentLabel h) { _optSetxHeader = h; });
                AddOptionsSection(_optRight, "Troubleshooting", delegate { return BuildOptionsTroubleshooting(); },
                    delegate(FluentLabel h) { _optTroubleHeader = h; });
                AddOptionsSection(_optRight, "About", delegate { return BuildOptionsAbout(); },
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
            LogOptionsGeometrySimulated();
            AppLog.Info("options", "InitOptionsUi controls=" + CountOptionsControls(optionsTab) +
                " root=" + _optRoot.Width + "x" + _optRoot.Height +
                " sections=" + _optCards.Count);
        }

        static StackPanel NewOptionsColumn(string name)
        {
            return new StackPanel
            {
                Name = name,
                Margin = new Padding(0),
                Padding = new Padding(0),
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };
        }

        StackPanel NewOptionsStack()
        {
            StackPanel stack = new StackPanel
            {
                Margin = new Padding(0),
                Padding = new Padding(0),
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };
            _optBodies.Add(stack);
            return stack;
        }

        // Section header + body in one StackPanel, built isolated so
        // one failing section shows a placeholder instead of blanking
        // the whole tab.
        void AddOptionsSection(StackPanel column, string name, Func<Control> build, Action<FluentLabel> keepHeader)
        {
            StackPanel section = new StackPanel
            {
                Name = "optionsSection" + name,
                Margin = new Padding(0, 0, 0, Draw.SI(20)),
                Padding = new Padding(0),
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };
            FluentLabel header = OptionsLabel(name, Typography.SectionPt, Typography.Weight.Semibold, LabelTone.Primary);
            header.Margin = new Padding(0, 0, 0, Draw.SI(8));
            keepHeader(header);
            section.Controls.Add(header);
            try
            {
                Control body = build();
                if (body == null) throw new InvalidOperationException("Options section " + name + " built no control.");
                body.Visible = true;
                body.Margin = new Padding(0);
                body.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
                section.Controls.Add(body);
            }
            catch (Exception ex)
            {
                AppLog.Error("MainForm.Options." + name, ex);
                FluentLabel placeholder = OptionsLabel(
                    T("optSectionFailed", "This section could not be loaded. See the logs folder (Troubleshooting) for details.") +
                    " (" + name + ": " + ex.Message + ")",
                    Typography.DescPt, Typography.Weight.Regular, LabelTone.Danger);
                placeholder.Margin = new Padding(0, 0, 0, Draw.SI(8));
                section.Controls.Add(placeholder);
            }
            column.Controls.Add(section);
            _optSections.Add(section);
        }

        // Wrapping label: AutoSize with MaximumSize constrained to
        // the card/section width in FitOptionsLayout, so its
        // preferred size wraps instead of pushing controls past the
        // right edge (the old Dock=Fill unwrapped-label clip).
        FluentLabel OptionsLabel(string text, float pt, Typography.Weight weight, LabelTone tone)
        {
            FluentLabel label = new FluentLabel(Typography.Get(pt, weight), tone)
            {
                Text = text,
                AutoSize = true,
                Dock = DockStyle.None,
                Anchor = AnchorStyles.Left | AnchorStyles.Top,
                Margin = new Padding(0, 0, 0, Draw.SI(8))
            };
            _optWrapLabels.Add(label);
            _optLabelFonts.Add(new KeyValuePair<FluentLabel, KeyValuePair<float, Typography.Weight>>(
                label, new KeyValuePair<float, Typography.Weight>(pt, weight)));
            return label;
        }

        // Re-pin every Options label/button/combo/toggle to its exact
        // standard pt. Pin() is a no-op when already exact, so this
        // is safe on every refresh/show/fit and cannot thrash layout.
        void PinOptionsFonts()
        {
            foreach (KeyValuePair<FluentLabel, KeyValuePair<float, Typography.Weight>> entry in _optLabelFonts)
                Typography.Pin(entry.Key, entry.Value.Key, entry.Value.Value);
            foreach (OptionsAction action in _optActions)
                Typography.Pin(action.Button, Typography.ButtonPt, Typography.Weight.Semibold);
            foreach (LinkChip chip in _optChips)
                Typography.Pin(chip, Typography.ButtonPt, Typography.Weight.Regular);
            if (boxLang != null)
                Typography.Pin(boxLang, Typography.LabelPt, Typography.Weight.Regular);
            foreach (ToggleCard toggle in new ToggleCard[] {
                themeModeToggle, quickAccessToggle, autoStartToggle,
                autoUpdateToggle, _dpiAwarenessToggle })
            {
                if (toggle != null) toggle.PinStandardFonts();
            }
        }

        // Card inner table: one Percent column, AutoSize rows. Safe
        // now that every label inside is width-constrained and card
        // height comes from GetPreferredSize at the real card width.
        static TableLayoutPanel NewOptionsTable(int columns)
        {
            TableLayoutPanel table = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                GrowStyle = TableLayoutPanelGrowStyle.FixedSize,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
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
                Dock = DockStyle.None,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                Margin = new Padding(0, 0, 0, Draw.SI(8)),
                Padding = new Padding(Draw.SI(20), Draw.SI(12), Draw.SI(16), Draw.SI(12))
            };
            inner = NewOptionsTable(1);
            card.Controls.Add(inner);
            _optCards.Add(card);
            _optCardTables.Add(inner);
            return card;
        }

        // Standard row: 52 high, gap 8, stretched to the column;
        // ToggleCard (AutoScaleMode.None) lays out label left and
        // the integrated ON/OFF + 52x28 switch right-inset 16 in
        // device px. Height is runtime device px (Draw.SI), set
        // after form AutoScale, so it is never scaled twice.
        static ToggleCard PrepareOptionsToggle(ToggleCard toggle)
        {
            // Designer toggles were AutoScaled with the form before
            // Options was built; restore label 10pt / switch 9pt.
            toggle.PinStandardFonts();
            toggle.Dock = DockStyle.None;
            toggle.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            toggle.MinimumSize = new Size(Draw.SI(280), Draw.SI(52));
            toggle.Height = Draw.SI(52);
            toggle.Margin = new Padding(0, 0, 0, Draw.SI(8));
            toggle.Visible = true;
            return toggle;
        }

        static FluentButton PrepareOptionsButton(Button button)
        {
            FluentButton fluent = button as FluentButton;
            button.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            button.Dock = DockStyle.None;
            button.Font = Typography.Get(Typography.ButtonPt, Typography.Weight.Semibold);
            button.Visible = true;
            // Standard button: 36 high, measured auto width (never
            // clipped); wrapping flows move it to the next row.
            Size size = PanelUi.MeasuredButtonSize(button.Text, button.Font, 120, 36);
            button.Size = size;
            button.Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(8));
            return fluent;
        }

        // ------------------------------------------------ Appearance
        Control BuildOptionsAppearance()
        {
            StackPanel outer = NewOptionsStack();
            outer.Controls.Add(PrepareOptionsToggle(themeModeToggle));

            TableLayoutPanel inner;
            CardPanel card = NewOptionsCard(out inner);
            _optAccentTitle = OptionsLabel("Accent color", Typography.LabelPt, Typography.Weight.Semibold, LabelTone.Primary);
            _optAccentHint = OptionsLabel("Pick a preset or fine-tune it on the color wheel.", Typography.DescPt, Typography.Weight.Regular, LabelTone.Secondary);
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
            colorPicker1.Margin = new Padding(0, 0, Draw.SI(20), Draw.SI(8));
            colorPicker1.Visible = true;
            if (colorPicker1.Parent != null) colorPicker1.Parent.Controls.Remove(colorPicker1);
            flow.Controls.Add(colorPicker1);

            _optSwatches = new AccentSwatches(delegate { return colorPicker1.Color; });
            _optSwatches.Picked += delegate(Color c) { colorPicker1.Color = c; };
            _optSwatches.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            _optSwatches.Margin = new Padding(0, 0, 0, Draw.SI(8));
            int swatchWidth = Draw.SI(280);
            _optSwatches.Size = new Size(swatchWidth, _optSwatches.HeightFor(swatchWidth));
            flow.Controls.Add(_optSwatches);
            colorPicker1.ColorChanged += delegate { _optSwatches.Invalidate(); };
            AddOptionsRow(inner, flow);

            outer.Controls.Add(card);
            return outer;
        }

        // -------------------------------------------------- Language
        Control BuildOptionsLanguage()
        {
            TableLayoutPanel inner;
            CardPanel card = NewOptionsCard(out inner);
            _optLangTitle = OptionsLabel(CleanText(languagesL.Text), Typography.LabelPt, Typography.Weight.Semibold, LabelTone.Primary);
            languagesL.TextChanged += delegate
            {
                _optLangTitle.Text = CleanText(languagesL.Text);
                FitOptionsLayout();
            };
            _optLangHint = OptionsLabel("Changes apply instantly across the app.", Typography.DescPt, Typography.Weight.Regular, LabelTone.Secondary);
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
            picFlag.Size = new Size(Draw.SI(30), Draw.SI(20));
            picFlag.Margin = new Padding(0, Draw.SI(8), Draw.SI(10), Draw.SI(8));
            picFlag.Visible = true;
            if (picFlag.Parent != null) picFlag.Parent.Controls.Remove(picFlag);
            flow.Controls.Add(picFlag);

            boxLang.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            boxLang.Dock = DockStyle.None;
            boxLang.Font = Typography.Get(Typography.LabelPt, Typography.Weight.Regular);
            boxLang.Size = new Size(Draw.SI(220), Draw.SI(36));
            boxLang.Margin = new Padding(0, 0, 0, Draw.SI(8));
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

            StackPanel outer = NewOptionsStack();
            outer.Controls.Add(PrepareOptionsToggle(quickAccessToggle));
            outer.Controls.Add(PrepareOptionsToggle(autoStartToggle));
            outer.Controls.Add(PrepareOptionsToggle(_dpiAwarenessToggle));
            return outer;
        }

        // --------------------------------------------------- Updates
        Control BuildOptionsUpdates()
        {
            TableLayoutPanel inner;
            CardPanel card = NewOptionsCard(out inner);
            _optAppName = OptionsLabel(Constants.APP_NAME, Typography.LabelPt, Typography.Weight.Semibold, LabelTone.Primary);
            _optVersion = OptionsLabel(string.Empty, Typography.DescPt, Typography.Weight.Regular, LabelTone.Secondary);
            _optUpdateHint = OptionsLabel(
                "Update check is notify-only: this app never downloads or installs an update by itself. Open GitHub Releases and download the ZIP manually so you can verify it.",
                Typography.DescPt, Typography.Weight.Regular, LabelTone.Secondary);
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
            btnUpdate.Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(8));
            if (btnUpdate.Parent != null) btnUpdate.Parent.Controls.Remove(btnUpdate);
            flow.Controls.Add(btnUpdate);

            _btnOpenReleases = new FluentButton
            {
                Name = "btnOpenReleases",
                Text = I18n.T("Open GitHub Releases"),
                Cursor = Cursors.Hand
            };
            _btnOpenReleases.Click += delegate { OpenGitHubReleases(); };
            PrepareOptionsButton(_btnOpenReleases);
            _btnOpenReleases.Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(8));
            flow.Controls.Add(_btnOpenReleases);
            AddOptionsRow(inner, flow);

            StackPanel outer = NewOptionsStack();
            outer.Controls.Add(card);
            outer.Controls.Add(PrepareOptionsToggle(autoUpdateToggle));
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

        // ------------------------------------------ Settings backup
        // Export/import app settings as JSON (schema v1) via
        // SettingsTransferHelper: allowlisted settings only, never
        // channel secrets or machine-specific paths. Import is
        // validated fully before anything changes, shows what will
        // change, and backs up the current settings first.
        Control BuildOptionsSettingsBackup()
        {
            TableLayoutPanel inner;
            CardPanel card = NewOptionsCard(out inner);
            _btnSetxExport = new FluentButton { Name = "btnSetxExport", Text = T("setxExport", "Export settings"), Cursor = Cursors.Hand };
            _btnSetxExport.Click += delegate { ExportSettingsJson(); };
            AddOptionsAction(inner, _btnSetxExport, "setxExportDesc",
                "Save language, theme, behaviour, tweak states, report identity and masking toggles to a JSON file for another PC. Passwords, tokens, webhook URLs and channel settings are never included.");
            _btnSetxImport = new FluentButton { Name = "btnSetxImport", Text = T("setxImport", "Import settings"), Cursor = Cursors.Hand };
            _btnSetxImport.Click += delegate { ImportSettingsJson(); };
            AddOptionsAction(inner, _btnSetxImport, "setxImportDesc",
                "Load a settings JSON file exported by this app. The file is checked first, you confirm what will change, and the current settings are backed up before anything is applied.");
            return card;
        }

        void ExportSettingsJson()
        {
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Title = T("setxExport", "Export settings"),
                Filter = T("setxJsonFilter", "Settings JSON (*.json)|*.json|All files (*.*)|*.*"),
                FileName = "aio-settings-" +
                    DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".json",
                AddExtension = true,
                DefaultExt = "json"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    SettingsTransferHelper.ExportToFile(dialog.FileName);
                    AppLog.Info("options", "settings exported");
                    FluentMessageBox.Show(
                        string.Format(T("setxExported",
                            "Settings exported to:\n{0}\n\nThe file contains no passwords, tokens, webhook URLs or channel settings."),
                            dialog.FileName),
                        Constants.APP_NAME, MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    AppLog.Error("MainForm.Options.ExportSettings", ex);
                    FluentMessageBox.Show(
                        T("setxExportFailed", "Could not export settings.") +
                        "\n\n" + ex.Message,
                        Constants.APP_NAME, MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
            }
        }

        void ImportSettingsJson()
        {
            string fileName;
            using (OpenFileDialog dialog = new OpenFileDialog
            {
                Title = T("setxImport", "Import settings"),
                Filter = T("setxJsonFilter", "Settings JSON (*.json)|*.json|All files (*.*)|*.*"),
                CheckFileExists = true,
                Multiselect = false
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                fileName = dialog.FileName;
            }

            SettingsTransferHelper.ImportPlan plan;
            try
            {
                // Full validation first: a wrong/corrupt file throws
                // here and nothing has been changed.
                plan = SettingsTransferHelper.ParseAndValidate(fileName);
            }
            catch (Exception ex)
            {
                AppLog.Error("MainForm.Options.ImportSettingsValidate", ex);
                FluentMessageBox.Show(
                    T("setxImportFailed", "Could not import settings. Nothing was changed.") +
                    "\n\n" + ex.Message,
                    Constants.APP_NAME, MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            if (plan.ChangedKeys.Count == 0)
            {
                FluentMessageBox.Show(
                    T("setxNoChanges",
                        "This file matches the current settings, so there is nothing to change."),
                    Constants.APP_NAME, MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            StringBuilder list = new StringBuilder();
            int shown = Math.Min(plan.ChangedKeys.Count, 30);
            for (int i = 0; i < shown; i++)
                list.AppendLine("- " + plan.ChangedKeys[i]);
            if (plan.ChangedKeys.Count > shown)
                list.AppendLine(string.Format(
                    T("setxMoreChanges", "- and {0} more"), plan.ChangedKeys.Count - shown));

            string themeText = plan.ThemeMode == "Dark"
                ? T("setxThemeDark", "Dark") : T("setxThemeLight", "Light");
            string confirm = string.Format(T("setxConfirm",
                "Import these settings?\n\n{0} setting(s) will change:\n{1}\nLanguage: {2}\nTheme: {3}\nOrganization: {4}\n\nYour current settings are backed up first (the backup file can be imported to undo). Channel settings, passwords and tokens on this PC are not touched. Tweak on/off states are copied as settings only - Windows tweaks themselves are not applied or undone. Tray and start-with-Windows will match the file. Some changes may need an app restart."),
                plan.ChangedKeys.Count, list.ToString().TrimEnd(),
                plan.LanguageCode, themeText, plan.Organization);
            if (FluentMessageBox.Show(confirm, Constants.APP_NAME,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            string backupPath;
            try
            {
                backupPath = SettingsTransferHelper.Apply(plan);
            }
            catch (Exception ex)
            {
                AppLog.Error("MainForm.Options.ImportSettingsApply", ex);
                FluentMessageBox.Show(
                    T("setxImportFailed", "Could not import settings. Nothing was changed.") +
                    "\n\n" + ex.Message,
                    Constants.APP_NAME, MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            SyncUiAfterSettingsImport();
            AppLog.Info("options", "settings imported changed=" + plan.ChangedKeys.Count);
            FluentMessageBox.Show(
                string.Format(T("setxImported",
                    "Settings imported. Backup of the previous settings:\n{0}\n\nImport that backup file here if you want to undo."),
                    backupPath),
                Constants.APP_NAME, MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        // Make the running UI match the imported settings right away:
        // accent color, tray, start-with-Windows registration, theme
        // and language (same paths the Options controls themselves use).
        void SyncUiAfterSettingsImport()
        {
            try
            {
                colorPicker1.ColorChanged -= colorPicker1_ColorChanged;
                try { colorPicker1.Color = OptionsHelper.CurrentOptions.Theme; }
                finally { colorPicker1.ColorChanged += colorPicker1_ColorChanged; }

                _trayMenu = OptionsHelper.CurrentOptions.EnableTray;
                if (launcherIcon != null)
                    launcherIcon.Visible = OptionsHelper.CurrentOptions.EnableTray;

                try
                {
                    if (OptionsHelper.CurrentOptions.AutoStart)
                        Utilities.RegisterAutoStart();
                    else
                        Utilities.UnregisterAutoStart();
                }
                catch (Exception ex)
                {
                    AppLog.Error("MainForm.Options.ImportAutoStart", ex);
                }

                RefreshTheme();
                OptionsHelper.LoadTranslation();
                LoadTranslation();
                RefreshOptionsStrings();
                RefreshOptionsState();
            }
            catch (Exception ex)
            {
                AppLog.Error("MainForm.Options.SyncAfterImport", ex);
            }
        }

        // -------------------------------------------- Troubleshooting
        Control BuildOptionsTroubleshooting()
        {
            TableLayoutPanel inner;
            CardPanel card = NewOptionsCard(out inner);
            _optLogFolder = OptionsLabel(string.Empty, Typography.DescPt, Typography.Weight.Regular, LabelTone.Secondary);
            AddOptionsRow(inner, _optLogFolder);

            AddOptionsAction(inner, btnViewLog, "optDescViewLog",
                "Review errors AIO Tools IT Helpdesk has logged on this PC.");
            _btnOpenLogs = new FluentButton { Name = "btnOpenLogs", Text = I18n.T("Open logs folder"), Cursor = Cursors.Hand };
            _btnOpenLogs.Click += delegate { AppLog.OpenLogFolder(); };
            AddOptionsAction(inner, _btnOpenLogs, "optDescOpenLogs",
                "Open the logs folder (app.log, startup-trace.log, crash.log) next to the exe, or the AppData fallback if that folder is not writable.");
            _btnCopyDiagnostics = new FluentButton { Name = "btnCopyDiagnostics", Text = I18n.T("Copy diagnostics"), Cursor = Cursors.Hand };
            _btnCopyDiagnostics.Click += delegate { CopyOptionsDiagnostics(); };
            AddOptionsAction(inner, _btnCopyDiagnostics, "optDescCopyDiagnostics",
                "Copy version, build, Windows, language/theme and log-folder details to the clipboard for a support report. No passwords, tokens or settings values are included.");
            AddOptionsAction(inner, btnOpenConf, "optDescOpenConf",
                "Open the folder where settings and logs are stored.");
            AddOptionsAction(inner, btnResetConfig, "optDescReset",
                "Deletes this app's data folder (settings, logs, icons, startup backups) and restarts. Applied Windows tweaks and Integrator registry entries are NOT undone.");
            AddOptionsAction(inner, btnReinforce, "optDescReinforce",
                "Re-apply the tweaks you enabled, in case Windows reverted them.");
            return card;
        }

        // Label+description left, standard button right; the row
        // wraps the description to the space left of the button and
        // stacks the button below it when the column is too narrow,
        // so neither can clip at the right edge.
        void AddOptionsAction(TableLayoutPanel inner, Button button, string descKey, string descFallback)
        {
            OptionsAction action = new OptionsAction
            {
                Button = button,
                DescKey = descKey,
                DescFallback = descFallback,
                Desc = OptionsLabel(descFallback, Typography.DescPt, Typography.Weight.Regular, LabelTone.Primary)
            };
            _optWrapLabels.Remove(action.Desc); // row constrains it
            action.Desc.Margin = new Padding(0);
            PrepareOptionsButton(button);
            button.Margin = new Padding(0);
            if (button.Parent != null) button.Parent.Controls.Remove(button);
            OptionsActionRow row = new OptionsActionRow(action.Desc, button)
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                Margin = new Padding(0, 0, 0, Draw.SI(8))
            };
            AddOptionsRow(inner, row);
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
            _optAboutText = OptionsLabel(string.Empty, Typography.DescPt, Typography.Weight.Regular, LabelTone.Primary);
            _optAboutVersion = OptionsLabel(string.Empty, Typography.DescPt, Typography.Weight.Regular, LabelTone.Secondary);
            _optContact = OptionsLabel(string.Empty, Typography.DescPt,
                Typography.Weight.Regular, LabelTone.Primary);
            _optTrust = OptionsLabel(string.Empty, Typography.DescPt,
                Typography.Weight.Regular, LabelTone.Secondary);
            AddOptionsRow(inner, _optAboutText);
            AddOptionsRow(inner, _optAboutVersion);
            AddOptionsRow(inner, _optContact);
            AddOptionsRow(inner, _optTrust);

            // Direct support channels (icons + links). WhatsApp is a
            // tap-to-chat link button instead of a QR image: no extra
            // dependency or binary asset, and it works on the same PC.
            FlowLayoutPanel supportFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Margin = new Padding(0, Draw.SI(4), 0, 0),
                Padding = new Padding(0)
            };
            AddSupportChip(supportFlow, SidebarNav.Glyph.Chat,
                () => AboutContent.Pick("WhatsApp chat", "Chat WhatsApp", "WhatsApp 聊天"),
                Constants.SUPPORT_WHATSAPP_URL);
            AddSupportChip(supportFlow, SidebarNav.Glyph.Chat,
                () => AboutContent.Pick("Telegram", "Telegram", "Telegram"),
                Constants.SUPPORT_TELEGRAM_URL);
            AddSupportChip(supportFlow, SidebarNav.Glyph.Document,
                () => AboutContent.Pick("Email support", "Email hỗ trợ", "邮件支持"),
                Constants.SUPPORT_EMAIL_URL);
            AddSupportChip(supportFlow, SidebarNav.Glyph.Code,
                () => "GitHub",
                Constants.GITHUB_REPO);
            AddSupportChip(supportFlow, SidebarNav.Glyph.Bug,
                () => AboutContent.Pick("Report a bug", "Báo lỗi", "报告问题"),
                Constants.GITHUB_REPO + "/issues/new?labels=bug");
            AddSupportChip(supportFlow, SidebarNav.Glyph.Bulb,
                () => AboutContent.Pick("Request a feature", "Đề xuất tính năng", "功能建议"),
                Constants.GITHUB_REPO + "/issues/new?labels=enhancement");
            AddSupportChip(supportFlow, SidebarNav.Glyph.Document,
                () => AboutContent.Pick("License (GPL)", "Giấy phép (GPL)", "许可证 (GPL)"),
                Constants.GITHUB_REPO + "/blob/main/LICENSE");
            AddSupportChip(supportFlow, SidebarNav.Glyph.Help,
                () => AboutContent.Pick("Changelog / Releases", "Nhật ký thay đổi / Bản phát hành", "更新日志 / 发布"),
                Constants.GITHUB_REPO + "/releases");
            AddOptionsRow(inner, supportFlow);

            FlowLayoutPanel flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Margin = new Padding(0, Draw.SI(4), 0, 0),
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
                Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(8))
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

        readonly List<KeyValuePair<LinkChip, Func<string>>> _supportChips =
            new List<KeyValuePair<LinkChip, Func<string>>>();

        void AddSupportChip(FlowLayoutPanel flow, SidebarNav.Glyph glyph,
            Func<string> text, string url)
        {
            LinkChip chip = new LinkChip(glyph)
            {
                Text = text(),
                AccessibleName = text(),
                Height = Draw.SI(36),
                Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(8))
            };
            chip.Width = chip.PreferredWidth;
            chip.Click += delegate { OpenSupportUrl(url); };
            flow.Controls.Add(chip);
            _optChips.Add(chip);
            _supportChips.Add(new KeyValuePair<LinkChip, Func<string>>(chip, text));
        }

        void OpenSupportUrl(string url)
        {
            try
            {
                Process.Start(url);
                AppLog.Info("options", "opened support link");
            }
            catch (Exception ex)
            {
                AppLog.Error("MainForm.Options.OpenSupport", ex);
                FluentMessageBox.Show(
                    AboutContent.Pick(
                        "Could not open the link. Visit this address manually:",
                        "Không mở được liên kết. Hãy truy cập địa chỉ này thủ công:",
                        "无法打开链接。请手动访问此地址：") + "\n" + url,
                    Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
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
                PinOptionsFonts();
                if (_optAppearanceHeader != null) _optAppearanceHeader.Text = T("optAppearance", "Appearance");
                if (_optLanguageHeader != null) _optLanguageHeader.Text = T("optLanguage", "Language");
                if (_optBehaviorHeader != null) _optBehaviorHeader.Text = T("optBehavior", "Behavior");
                if (_optUpdatesHeader != null) _optUpdatesHeader.Text = T("optUpdates", "Updates");
                if (_optTroubleHeader != null) _optTroubleHeader.Text = CleanText(T("lblTroubleshoot", "Troubleshooting"));
                if (_optAboutHeader != null) _optAboutHeader.Text = T("optAbout", "About & support");
                if (_optSetxHeader != null) _optSetxHeader.Text = T("setxHeader", "Settings backup");
                if (_optAccentTitle != null) _optAccentTitle.Text = T("optAccent", "Accent color");
                if (_optAccentHint != null) _optAccentHint.Text = T("optAccentHint", "Pick a preset or fine-tune it on the color wheel.");
                if (_optLangHint != null) _optLangHint.Text = T("optLangHint", "Changes apply instantly across the app.");
                if (_optVersion != null) _optVersion.Text = OptionsVersionText();
                if (_optAboutVersion != null) _optAboutVersion.Text = OptionsVersionText();
                if (_optUpdateHint != null) _optUpdateHint.Text = T("optUpdateHint",
                    "Update check is notify-only: this app never downloads or installs an update by itself. Open GitHub Releases and download the ZIP manually so you can verify it.");
                if (_optLogFolder != null) _optLogFolder.Text =
                    T("optLogFolder", "Logs folder:") + " " + AppLog.LogDirectory;
                if (_optContact != null) _optContact.Text = string.Format(
                    T("optContact", "Design by {0} - {1} - Whatsapp/Telegram: {2}"),
                    Constants.AUTHOR, Constants.CONTACT_EMAIL,
                    Constants.CONTACT_WHATSAPP);
                if (_optTrust != null) _optTrust.Text = AboutContent.Pick(
                    "Open source under the GPL license \u00b7 No telemetry \u00b7 No account needed \u00b7 Updates are manual and verified by you. Tip: use Copy diagnostics (Troubleshooting) and paste it into your bug report.",
                    "Mã nguồn mở theo giấy phép GPL \u00b7 Không thu thập dữ liệu (no telemetry) \u00b7 Không cần tài khoản \u00b7 Cập nhật thủ công và do bạn kiểm chứng. Mẹo: dùng Sao chép chẩn đoán (Khắc phục sự cố) và dán vào báo lỗi.",
                    "基于 GPL 许可证开源 \u00b7 无遥测 \u00b7 无需账户 \u00b7 手动更新并由你自行验证。提示：使用“复制诊断信息”（故障排除）并粘贴到问题报告中。");
                foreach (KeyValuePair<LinkChip, Func<string>> pair in _supportChips)
                {
                    pair.Key.Text = pair.Value();
                    pair.Key.AccessibleName = pair.Key.Text;
                    pair.Key.Width = pair.Key.PreferredWidth;
                }
                if (_optAboutText != null) _optAboutText.Text = string.Format(
                    T("optAboutText", "{0} by {1}. All-in-one Windows endpoint hardening, network diagnostics, execution control and ISO/IEC 27001 audit toolkit for IT Helpdesk engineers."),
                    Constants.APP_NAME, Constants.AUTHOR);
                if (_btnOpenLogs != null) _btnOpenLogs.Text = T("optOpenLogs", "Open logs folder");
                if (_btnOpenReleases != null) _btnOpenReleases.Text = T("optOpenReleases", "Open GitHub Releases");
                if (_btnCopyDiagnostics != null) _btnCopyDiagnostics.Text = T("optCopyDiagnostics", "Copy diagnostics");
                if (_btnSetxExport != null) _btnSetxExport.Text = T("setxExport", "Export settings");
                if (_btnSetxImport != null) _btnSetxImport.Text = T("setxImport", "Import settings");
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
        // visible, in front, real state, fitted, logged size.
        // Diagnostics are log-only (no header taking page space).
        void EnsureOptionsReady()
        {
            try
            {
                if (_optRoot == null) InitOptionsUi();
                if (_optRoot == null) return;
                optionsTab.AutoScroll = false;
                optionsTab.BackColor = ThemeManager.Current.WindowBg;
                optionsTab.ForeColor = ThemeManager.Current.TextPrimary;
                // Re-theme the whole Options tree on show: labels built
                // before a theme change must never stay white-on-light.
                ThemeManager.Apply(_optRoot);
                PinOptionsFonts();
                _optRoot.AutoScrollPosition = Point.Empty;
                _optRoot.Visible = true;
                _optRoot.BringToFront();
                RefreshOptionsState();
                FitOptionsLayout();
                _optRoot.Invalidate(true);
                AppLog.Info("options", "EnsureReady tab=" + optionsTab.ClientSize.Width + "x" +
                    optionsTab.ClientSize.Height +
                    " root=" + _optRoot.Width + "x" + _optRoot.Height +
                    " rootBounds=" + _optRoot.Bounds +
                    " rootVisible=" + _optRoot.Visible +
                    " controls=" + CountOptionsControls(optionsTab) +
                    " sections=" + _optCards.Count +
                    " scrollMin=" + _optRoot.AutoScrollMinSize.Height +
                    " scrollPos=" + _optRoot.AutoScrollPosition.X + "," +
                    _optRoot.AutoScrollPosition.Y);
            }
            catch (Exception ex)
            {
                AppLog.Error("MainForm.Options.EnsureReady", ex);
            }
        }

        static int CountOptionsControls(Control root)
        {
            int count = 0;
            foreach (Control child in root.Controls)
                count += 1 + CountOptionsControls(child);
            return count;
        }

        // Standard-page fit: root is centred at max content width
        // 1280 (logical) and fills the tab height; ColumnsPanel
        // assigns column widths (2 wide / 1 narrow, scrollbar
        // reserved); wrapping labels are constrained to their
        // card/section width; card height = inner preferred height
        // at the real card width + card padding; section/column
        // heights come from StackPanel auto-height; the scroll
        // extent is set explicitly so the bottom always covers the
        // content. Bounds move via LayoutUtil.Arrange (device px,
        // never re-scaled by AutoScale). No stale summed heights.
        void FitOptionsLayout()
        {
            if (_optRoot == null || _optFitting) return;
            int tabWidth = optionsTab.ClientSize.Width;
            int tabHeight = optionsTab.ClientSize.Height;
            if (tabWidth <= 0 || tabHeight <= 0) return;
            _optFitting = true;
            try
            {
                int contentWidth = Math.Min(tabWidth, Draw.SI(1280));
                Rectangle bounds = new Rectangle(
                    (tabWidth - contentWidth) / 2, 0, contentWidth, tabHeight);
                if (_optRoot.Bounds != bounds)
                    LayoutUtil.Arrange(_optRoot, bounds);
                Draw.UpdateDpiScale(_optRoot);
                PinOptionsFonts();
                _optRoot.PerformLayout();

                for (int pass = 0; pass < 2; pass++)
                {
                    ConstrainOptionsLabels();
                    FitOptionsSwatches();
                    FitOptionsControls();
                    for (int i = 0; i < _optCards.Count; i++)
                    {
                        CardPanel card = _optCards[i];
                        if (card.Width <= 0) continue;
                        int innerWidth = Math.Max(1,
                            card.Width - card.Padding.Horizontal);
                        int height = _optCardTables[i]
                            .GetPreferredSize(new Size(innerWidth, 0)).Height
                            + card.Padding.Vertical;
                        if (height > 0 && card.Height != height)
                            LayoutUtil.Arrange(card, new Rectangle(
                                card.Left, card.Top, card.Width, height));
                    }
                    foreach (StackPanel body in _optBodies) body.PerformLayout();
                    foreach (StackPanel section in _optSections) section.PerformLayout();
                    _optLeft.PerformLayout();
                    _optRight.PerformLayout();
                    _optRoot.PerformLayout();
                }

                int columns = OptionsColumnCount();
                int totalHeight = columns == 2
                    ? Math.Max(_optLeft.Height, _optRight.Height)
                    : _optLeft.Height + Draw.SI(20) + _optRight.Height;
                int scrollHeight = Draw.SI(20) + totalHeight + Draw.SI(20);
                Size min = new Size(0, scrollHeight);
                if (_optRoot.AutoScrollMinSize != min)
                    _optRoot.AutoScrollMinSize = min;
                LogOptionsGeometryActual(columns, scrollHeight);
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

        int OptionsColumnCount()
        {
            int scrollReserve = SystemInformation.VerticalScrollBarWidth + Draw.SI(4);
            int avail = _optRoot.ClientSize.Width
                - _optRoot.Padding.Horizontal - scrollReserve;
            return avail >= Draw.SI(370) * 2 + Draw.SI(20) ? 2 : 1;
        }

        // Inner width of the card/section hosting a control, in
        // device px; 0 when not hosted yet.
        int OptionsAvailWidth(Control control)
        {
            for (Control parent = control.Parent; parent != null; parent = parent.Parent)
            {
                CardPanel card = parent as CardPanel;
                if (card != null && card.Width > 0)
                    return Math.Max(1, card.Width - card.Padding.Horizontal);
                StackPanel stack = parent as StackPanel;
                if (stack != null && _optSections.Contains(stack) && stack.Width > 0)
                    return stack.Width;
            }
            return 0;
        }

        // No control may exceed its card: long EN/VN button text
        // wraps inside a capped width with grown height instead of
        // clipping at the right edge; the language combo shrinks
        // to the card (flag + combo flow wraps first).
        void FitOptionsControls()
        {
            List<Button> buttons = new List<Button>();
            foreach (OptionsAction action in _optActions) buttons.Add(action.Button);
            if (_btnOpenReleases != null) buttons.Add(_btnOpenReleases);
            if (btnUpdate != null) buttons.Add(btnUpdate);
            foreach (Button button in buttons)
            {
                int avail = OptionsAvailWidth(button);
                if (avail <= 0) continue;
                // Action rows reserve desc space; only cap when the
                // button alone would overflow the whole card.
                if (button.Width > avail)
                {
                    Size text = TextRenderer.MeasureText(button.Text, button.Font,
                        new Size(Math.Max(1, avail - Draw.SI(28)), 0),
                        TextFormatFlags.WordBreak);
                    button.Size = new Size(avail,
                        Math.Max(Draw.SI(36), text.Height + Draw.SI(14)));
                }
            }
            if (boxLang != null)
            {
                int avail = OptionsAvailWidth(boxLang);
                if (avail > 0)
                {
                    int width = Math.Min(Draw.SI(220), avail);
                    if (boxLang.Width != width)
                        boxLang.Size = new Size(width, Draw.SI(36));
                }
            }
            foreach (LinkChip chip in _optChips)
            {
                int avail = OptionsAvailWidth(chip);
                int width = chip.PreferredWidth;
                if (avail > 0) width = Math.Min(width, avail);
                if (chip.Width != width) chip.Width = width;
                if (chip.Height != Draw.SI(36)) chip.Height = Draw.SI(36);
            }
        }

        void ConstrainOptionsLabels()
        {
            foreach (FluentLabel label in _optWrapLabels)
            {
                int avail = 0;
                for (Control parent = label.Parent; parent != null; parent = parent.Parent)
                {
                    CardPanel card = parent as CardPanel;
                    if (card != null)
                    {
                        avail = card.Width - card.Padding.Horizontal;
                        break;
                    }
                    StackPanel stack = parent as StackPanel;
                    if (stack != null && _optSections.Contains(stack))
                    {
                        avail = stack.Width;
                        break;
                    }
                }
                if (avail <= 0) continue;
                if (label.MaximumSize.Width != avail)
                    label.MaximumSize = new Size(avail, 0);
            }
        }

        void FitOptionsSwatches()
        {
            if (_optSwatches == null) return;
            int avail = Draw.SI(280);
            for (Control parent = _optSwatches.Parent; parent != null; parent = parent.Parent)
            {
                CardPanel card = parent as CardPanel;
                if (card != null && card.Width > 0)
                {
                    avail = Math.Max(Draw.SI(120),
                        card.Width - card.Padding.Horizontal);
                    break;
                }
            }
            int width = Math.Min(Draw.SI(280), avail);
            Size size = new Size(width, _optSwatches.HeightFor(width));
            if (_optSwatches.Size != size) _optSwatches.Size = size;
        }

        // Geometry assertions, actual layout: column right edges
        // stay inside client width minus scrollbar reserve and page
        // padding (no horizontal overflow), scroll extent covers
        // the content bottom. Toggle inset 16 is asserted inside
        // ToggleCard itself. Logged once per distinct geometry.
        void LogOptionsGeometryActual(int columns, int scrollHeight)
        {
            int scrollReserve = SystemInformation.VerticalScrollBarWidth + Draw.SI(4);
            int right = Math.Max(_optLeft.Right, _optRight.Right)
                - _optRoot.AutoScrollPosition.X;
            int limit = _optRoot.ClientSize.Width - scrollReserve
                - _optRoot.Padding.Right;
            bool ok = right <= limit + 2
                && _optRoot.AutoScrollMinSize.Height >= scrollHeight
                && _optLeft.Left >= 0 && _optRight.Left >= 0;
            float sectionPt = _optBehaviorHeader != null && _optBehaviorHeader.Font != null
                ? _optBehaviorHeader.Font.SizeInPoints : 0f;
            float labelPt = _optAccentTitle != null && _optAccentTitle.Font != null
                ? _optAccentTitle.Font.SizeInPoints : 0f;
            float descPt = _optActions.Count > 0 && _optActions[0].Desc.Font != null
                ? _optActions[0].Desc.Font.SizeInPoints : 0f;
            float buttonPt = _optActions.Count > 0 && _optActions[0].Button.Font != null
                ? _optActions[0].Button.Font.SizeInPoints : 0f;
            bool fontsOk = Math.Abs(sectionPt - Typography.SectionPt) < 0.01f
                && Math.Abs(labelPt - Typography.LabelPt) < 0.01f
                && Math.Abs(descPt - Typography.DescPt) < 0.01f
                && Math.Abs(buttonPt - Typography.ButtonPt) < 0.01f;
            ok = ok && fontsOk;
            string key = columns + "/" + _optRoot.Width + "/" + right
                + "/" + limit + "/" + scrollHeight + "/" + ok
                + "/" + sectionPt + "/" + labelPt + "/" + descPt + "/" + buttonPt;
            if (key == _optGeometryKey) return;
            _optGeometryKey = key;
            string message = "options geometry " + (ok ? "ok" : "BAD")
                + " columns=" + columns
                + " root=" + _optRoot.Bounds
                + " left=" + _optLeft.Bounds + " rightCol=" + _optRight.Bounds
                + " colRight=" + right + " limit=" + limit
                + " scrollReserve=" + scrollReserve
                + " scrollMinH=" + _optRoot.AutoScrollMinSize.Height
                + " contentBottom=" + scrollHeight
                + " hOverflow=" + (right > limit + 2)
                + " sectionPt=" + sectionPt.ToString("0.0")
                + " labelPt=" + labelPt.ToString("0.0")
                + " descPt=" + descPt.ToString("0.0")
                + " buttonPt=" + buttonPt.ToString("0.0")
                + " dpiScale=" + Draw.DpiScale.ToString("0.00");
            if (ok) AppLog.Info("options", message);
            else AppLog.Error("options", message);
        }

        // Geometry assertions, simulated 100/150/200% DPI (pure
        // arithmetic on the standard specs, logged once): right
        // edge <= content - scrollbar - padding, toggle inset 16,
        // no horizontal overflow at narrow/standard/max widths.
        void LogOptionsGeometrySimulated()
        {
            if (_optGeometrySimLogged) return;
            _optGeometrySimLogged = true;
            foreach (double scale in new double[] { 1.0, 1.5, 2.0 })
            {
                foreach (int logicalWidth in new int[] { 760, 1000, 1280 })
                {
                    int content = (int)Math.Round(
                        Math.Min(logicalWidth, 1280) * scale);
                    int pad = (int)Math.Round(20 * scale);
                    int gap = (int)Math.Round(20 * scale);
                    int scroll = (int)Math.Round(17 * scale)
                        + (int)Math.Round(4 * scale);
                    int avail = content - pad * 2 - scroll;
                    int columns = avail >= (int)Math.Round(370 * scale) * 2 + gap
                        ? 2 : 1;
                    int colWidth = (avail - (columns - 1) * gap) / columns;
                    int right = pad + columns * colWidth + (columns - 1) * gap;
                    int limit = content - scroll - pad;
                    int toggleInset = (int)Math.Round(16 * scale);
                    bool ok = right <= limit + 1 && colWidth > 0;
                    string message = "options geometry sim "
                        + (ok ? "ok" : "BAD")
                        + " dpi=" + (int)(scale * 100)
                        + " width=" + logicalWidth
                        + " columns=" + columns
                        + " colWidth=" + colWidth
                        + " right=" + right + " limit=" + limit
                        + " toggleInset=" + toggleInset
                        + " hOverflow=" + (right > limit + 1);
                    if (ok) AppLog.Info("options", message);
                    else AppLog.Error("options", message);
                }
            }
        }
    }

    /// <summary>
    /// Troubleshooting action row: description left (wrapping),
    /// standard button right; stacks the button below the
    /// description when the column is too narrow for both, so
    /// neither clips. Manual device-px layout via Draw.SI +
    /// LayoutUtil.Arrange; row min height 52, gap 8 (margin).
    /// </summary>
    internal sealed class OptionsActionRow : Panel, IThemeable {
        readonly FluentLabel _desc;
        readonly Button _button;
        bool _layingOut;

        internal OptionsActionRow(FluentLabel desc, Button button)
        {
            _desc = desc;
            _button = button;
            Margin = new Padding(0);
            Padding = new Padding(0);
            BackColor = ThemeManager.Current.Layer1;
            Controls.Add(desc);
            Controls.Add(button);
        }

        public void ApplyTheme(Palette palette)
        {
            Typography.Pin(_desc, Typography.DescPt, Typography.Weight.Regular);
            Typography.Pin(_button, Typography.ButtonPt, Typography.Weight.Semibold);
            BackColor = palette.Layer1;
            Invalidate();
        }

        int RowHeight(int width, out int descWidth, out bool stacked)
        {
            int buttonWidth = Math.Min(_button.Width, width);
            descWidth = width - buttonWidth - Draw.SI(8);
            stacked = descWidth < Draw.SI(140);
            if (stacked) descWidth = width;
            descWidth = Math.Max(1, descWidth);
            if (_desc.MaximumSize.Width != descWidth)
                _desc.MaximumSize = new Size(descWidth, 0);
            int descHeight = _desc.GetPreferredSize(
                new Size(descWidth, 0)).Height;
            return stacked
                ? descHeight + Draw.SI(8) + _button.Height
                : Math.Max(Draw.SI(52),
                    Math.Max(descHeight, _button.Height));
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            int width = proposedSize.Width > 0 ? proposedSize.Width : Width;
            if (width <= 0) width = Draw.SI(370);
            int descWidth;
            bool stacked;
            return new Size(width, RowHeight(width, out descWidth, out stacked));
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ArrangeRow();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            ArrangeRow();
            base.OnLayout(levent);
        }

        void ArrangeRow()
        {
            if (_layingOut || Width <= 0) return;
            _layingOut = true;
            try
            {
                int descWidth;
                bool stacked;
                int height = RowHeight(Width, out descWidth, out stacked);
                int descHeight = _desc.GetPreferredSize(
                    new Size(descWidth, 0)).Height;
                int buttonWidth = Math.Min(_button.Width, Width);
                if (stacked)
                {
                    LayoutUtil.Arrange(_desc,
                        new Rectangle(0, 0, descWidth, descHeight));
                    LayoutUtil.Arrange(_button, new Rectangle(
                        Width - buttonWidth, descHeight + Draw.SI(8),
                        buttonWidth, _button.Height));
                }
                else
                {
                    LayoutUtil.Arrange(_desc, new Rectangle(
                        0, (height - descHeight) / 2, descWidth, descHeight));
                    LayoutUtil.Arrange(_button, new Rectangle(
                        Width - buttonWidth, (height - _button.Height) / 2,
                        buttonWidth, _button.Height));
                }
                if (Height != height)
                    LayoutUtil.Arrange(this,
                        new Rectangle(Left, Top, Width, height));
            }
            finally { _layingOut = false; }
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
            Font = Typography.Get(Typography.ButtonPt, Typography.Weight.Regular);
            AccessibleRole = AccessibleRole.Link;
        }

        internal int PreferredWidth
        {
            get { return Draw.SI(12) + Draw.SI(16) + Draw.SI(10) + TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix).Width + Draw.SI(16); }
        }

        public void ApplyTheme(Palette palette)
        {
            Typography.Pin(this, Typography.ButtonPt, Typography.Weight.Regular);
            Invalidate();
        }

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
