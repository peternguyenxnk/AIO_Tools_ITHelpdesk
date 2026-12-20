using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Application Config &amp; ISO/IEC 27001 Multi-Channel Audit Report Dispatcher.
    /// Platform tabs are pre-built on the frontend for editing config.js, while
    /// the Send Report delivery bar strictly hides any unconfigured or invalid channel.
    /// </summary>
    public sealed class ApplicationConfigPanel : UserControl, IThemeable {
        ReportAppConfig _config = new ReportAppConfig();
        string _configPath = string.Empty;
        bool _isBusy;
        readonly ToolTip _toolTip = new ToolTip();
        readonly Timer _retryTimer = new Timer();
        ReportRedactionOptions _redaction = new ReportRedactionOptions();

        // Top dispatch card (Send ISO 27001 Audit Report)
        Panel _dispatchPanel;
        Label _dispatchTitleLabel;
        Label _configStatusLabel;
        Label _noValidChannelHint;
        FlowLayoutPanel _activeChannelsFlow;
        CheckBox _sendTeamsChk, _sendSlackChk, _sendDiscordChk, _sendTelegramChk, _sendEmailChk;
        TextBox _operatorNoteBox;
        Label _noteLabel;
        FluentButton _exportHtmlBtn;
        FluentButton _exportPdfBtn;
        FluentButton _exportQuickBtn;
        FluentButton _exportCmdbBtn;
        Label _cmdbFormatLabel;
        MoonRadio _cmdbCsvRadio;
        MoonRadio _cmdbJsonRadio;
        FlowLayoutPanel _cmdbFormatFlow;
        TableLayoutPanel _rootGrid;
        FlowLayoutPanel _actionFlow;
        FluentButton _sendSelectedBtn;
        FluentButton _reloadBtn;
        FluentButton _saveBtn;
        CheckBox _revealSecretsChk;
        TextBox _statusLogBox;

        // General metadata fields
        TextBox _orgBox;
        TextBox _auditorEmailBox;
        Label _orgLabel;
        Label _auditorEmailLabel;

        // Platform sub-tabs under Report & Dispatch (MoonTabs: auto-sized, highlighted headers)
        MoonTabs _platformTabs;

        // 1. MS Teams
        CheckBox _teamsEnabledChk;
        TextBox _teamsWebhookBox;
        Label _teamsValidationLbl;
        Label _teamsBadgeLbl;
        Label _teamsResultLbl;
        FluentButton _validateTeamsBtn;
        FluentButton _testTeamsBtn;

        // 2. Slack
        CheckBox _slackEnabledChk;
        TextBox _slackWebhookBox;
        TextBox _slackBotTokenBox;
        TextBox _slackChannelIdBox;
        Label _slackValidationLbl;
        Label _slackBadgeLbl;
        Label _slackResultLbl;
        FluentButton _validateSlackBtn;
        FluentButton _testSlackBtn;

        // 3. Discord
        CheckBox _discordEnabledChk;
        TextBox _discordBotTokenBox;
        TextBox _discordChannelIdBox;
        Label _discordValidationLbl;
        Label _discordBadgeLbl;
        Label _discordResultLbl;
        FluentButton _validateDiscordBtn;
        FluentButton _testDiscordBtn;

        // 4. Telegram
        CheckBox _telegramEnabledChk;
        TextBox _telegramBotTokenBox;
        TextBox _telegramChatIdBox;
        Label _telegramValidationLbl;
        Label _telegramBadgeLbl;
        Label _telegramResultLbl;
        FluentButton _validateTelegramBtn;
        FluentButton _testTelegramBtn;

        // 5. Email (SMTP)
        CheckBox _emailEnabledChk;
        TextBox _emailSmtpHostBox;
        TextBox _emailSmtpPortBox;
        CheckBox _emailSslChk;
        TextBox _emailUserBox;
        TextBox _emailPassBox;
        TextBox _emailFromBox;
        TextBox _emailToBox;
        TextBox _emailReplyToBox;
        Label _emailValidationLbl;
        Label _emailBadgeLbl;
        Label _emailResultLbl;
        FluentButton _validateEmailBtn;
        FluentButton _testEmailBtn;

        // 6. Delivery log & offline retry queue (Batch B item 5)
        PanelUi.BufferedListView _deliveryList;
        FluentButton _retrySelectedBtn;
        FluentButton _retryDueBtn;
        FluentButton _clearFinishedBtn;
        FluentButton _clearAllBtn;
        Label _deliveryHintLbl;

        // 8. Asset inventory / diff / weekly schedule (Batch C items 8-10)
        AssetSchedulePanel _assetPanel;

        // 7. Privacy (redaction) & secret protection (Batch B items 6-7)
        CheckBox _maskIpsChk;
        CheckBox _maskUsernamesChk;
        CheckBox _maskWifiChk;
        CheckBox _maskSerialsChk;
        Label _secretStatusLbl;
        FluentButton _protectSecretsBtn;
        FluentButton _restorePlaintextBtn;

        readonly List<Label> _allLabels = new List<Label>();
        readonly List<TextBox> _allInputs = new List<TextBox>();
        readonly List<TextBox> _secretInputs = new List<TextBox>();
        readonly List<CheckBox> _allChecks = new List<CheckBox>();
        readonly List<MoonRadio> _allRadios = new List<MoonRadio>();
        readonly List<FluentButton> _allButtons = new List<FluentButton>();
        readonly List<Label> _badgeLabels = new List<Label>();

        public ApplicationConfigPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;

            BuildUi();
            _redaction = ReportRedactionHelper.Load();
            LoadRedactionIntoUi();
            ReloadFromConfigJs(false);
            RefreshDeliveryList();
            RefreshSecretStatus();
            int queued = DeliveryLogStore.QueuedCount();
            if (queued > 0)
            {
                AppendLog("[INFO] " + queued + " report deliver(ies) queued for offline retry. " +
                          "They retry automatically when due while this panel is open, or use Delivery Log tab > Retry due now.");
            }
            // Offline retry: check once a minute while the panel exists.
            // Started on HandleCreated (never sample/send before the handle
            // exists - Dashboard Batch 0 lesson).
            _retryTimer.Interval = 60000;
            _retryTimer.Tick += (s, e) => RetryDueAsync(false);
            HandleCreated += (s, e) => { if (!_retryTimer.Enabled) _retryTimer.Start(); };
            ApplyTheme(ThemeManager.Current);
        }

        void BuildUi()
        {
            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(Draw.SI(12))
            };
            _rootGrid = root;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(212)));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(96))); 
            Controls.Add(root);

            // Row 0: ISO 27001 Report Dispatch & Global Config Toolbar
            _dispatchPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(Draw.SI(12), Draw.SI(8), Draw.SI(12), Draw.SI(8)),
                BorderStyle = BorderStyle.FixedSingle
            };
            root.Controls.Add(_dispatchPanel, 0, 0);
            BuildDispatchSection(_dispatchPanel);

            // Row 1: Platform sub-tabs under Report & Dispatch
            _platformTabs = new MoonTabs
            {
                Dock = DockStyle.Fill,
                Alignment = TabAlignment.Top,
                Font = Typography.Get(10.5f, Typography.Weight.Semibold)
            };
            _platformTabs.TabPages.Add(BuildTeamsTab());
            _platformTabs.TabPages.Add(BuildSlackTab());
            _platformTabs.TabPages.Add(BuildDiscordTab());
            _platformTabs.TabPages.Add(BuildTelegramTab());
            _platformTabs.TabPages.Add(BuildEmailTab());
            _platformTabs.TabPages.Add(BuildDeliveryTab());
            _platformTabs.TabPages.Add(BuildPrivacyTab());
            _platformTabs.TabPages.Add(BuildAssetTab());
            root.Controls.Add(_platformTabs, 0, 1);

            // Row 2: Activity / Audit Delivery Log
            _statusLogBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Font = Typography.GetMono(9.5f, FontStyle.Regular),
                BorderStyle = BorderStyle.FixedSingle
            };
            root.Controls.Add(_statusLogBox, 0, 2);
        }

        void BuildDispatchSection(Panel host)
        {
            TableLayoutPanel grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 4
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Draw.SI(165)));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Draw.SI(165)));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(34)));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(40)));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(46)));
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // action toolbar wraps, never clipped
            host.Controls.Add(grid);

            _dispatchTitleLabel = MakeLabel("ISO/IEC 27001 HTML Audit Report & Channel Dispatch", true);
            grid.Controls.Add(_dispatchTitleLabel, 0, 0);
            grid.SetColumnSpan(_dispatchTitleLabel, 2);

            _configStatusLabel = MakeLabel("config.js: checking...", false);
            _configStatusLabel.TextAlign = ContentAlignment.MiddleRight;
            _configStatusLabel.Dock = DockStyle.Fill;
            grid.Controls.Add(_configStatusLabel, 2, 0);
            grid.SetColumnSpan(_configStatusLabel, 2);

            // Row 1: Org + Auditor Reply-To + Note
            _orgLabel = MakeLabel("Organization:", false);
            _orgBox = MakeInput(false);
            _orgBox.TextChanged += (s, e) => OnEditorChanged();
            _auditorEmailLabel = MakeLabel("Audit Reply Email:", false);
            _auditorEmailBox = MakeInput(false);
            _auditorEmailBox.TextChanged += (s, e) => OnEditorChanged();

            grid.Controls.Add(_orgLabel, 0, 1);
            grid.Controls.Add(_orgBox, 1, 1);
            grid.Controls.Add(_auditorEmailLabel, 2, 1);
            grid.Controls.Add(_auditorEmailBox, 3, 1);

            // Row 2: Active Delivery Channels (strictly hides unconfigured/invalid channels!)
            Label targetLbl = MakeLabel("Active Channels:", false);
            grid.Controls.Add(targetLbl, 0, 2);

            _activeChannelsFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoScroll = true
            };
            _sendTeamsChk = MakeCheck("\u25A6 MS Teams", true);
            _sendSlackChk = MakeCheck("# Slack", true);
            _sendDiscordChk = MakeCheck("\u25C6 Discord", true);
            _sendTelegramChk = MakeCheck("\u2708 Telegram", true);
            _sendEmailChk = MakeCheck("\u2709 Email (SMTP)", true);
            _noValidChannelHint = MakeLabel("No valid channel configured in config.js yet (unconfigured channels are hidden).", false);
            _noValidChannelHint.Margin = new Padding(0, Draw.SI(6), 0, 0);

            _activeChannelsFlow.Controls.AddRange(new Control[]
            {
                _sendTeamsChk, _sendSlackChk, _sendDiscordChk, _sendTelegramChk, _sendEmailChk, _noValidChannelHint
            });
            grid.Controls.Add(_activeChannelsFlow, 1, 2);

            _noteLabel = MakeLabel("Audit Note:", false);
            _operatorNoteBox = MakeInput(false);
            grid.Controls.Add(_noteLabel, 2, 2);
            grid.Controls.Add(_operatorNoteBox, 3, 2);

            // Row 3: Action buttons
            FlowLayoutPanel actionFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Padding = new Padding(0, Draw.SI(4), 0, 0)
            };
            _actionFlow = actionFlow;
            // The dispatch card height follows the wrapped toolbar
            // (see AdjustDispatchHeight), so wrapped rows are never
            // clipped at narrow widths or high DPI.
            actionFlow.SizeChanged += (s, e) => AdjustDispatchHeight();

            _saveBtn = MakeButton("Save config.js", ButtonKind.Primary, 130, () => SaveToConfigJs());
            _reloadBtn = MakeButton("Reload config.js", ButtonKind.Standard, 130, () => ReloadFromConfigJs(true));
            _exportHtmlBtn = MakeButton("Export & View HTML", ButtonKind.Standard, 155, () => ExportAndPreviewReport());
            _exportPdfBtn = MakeButton("Export PDF (print)", ButtonKind.Standard, 160, () => ExportPdfGuidance());
            _exportQuickBtn = MakeButton(I18n.T("Export Quick Report"), ButtonKind.Standard, 170, () => ExportQuickReport());
            _exportCmdbBtn = MakeButton(I18n.T("Export CMDB"), ButtonKind.Standard, 140, () => ExportCmdbRecord());
            _exportCmdbBtn.Margin = new Padding(0);

            // Explicit CMDB format choice beside the export button:
            // label + CSV/JSON radios + button travel as one measured,
            // auto-sized group, so the selector can never be split from
            // the button or overlap neighbours when the toolbar wraps.
            // CSV/JSON are format names and stay untranslated.
            _cmdbFormatLabel = MakeLabel(I18n.T("CMDB format:"), false);
            _cmdbFormatLabel.Margin = new Padding(0, Draw.SI(8), Draw.SI(6), 0);
            _cmdbCsvRadio = MakeRadio("CSV", true);
            _cmdbJsonRadio = MakeRadio("JSON", false);
            _cmdbFormatFlow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(4)),
                Padding = new Padding(0)
            };
            _cmdbFormatFlow.Controls.AddRange(new Control[]
            {
                _cmdbFormatLabel, _cmdbCsvRadio, _cmdbJsonRadio, _exportCmdbBtn
            });
            _sendSelectedBtn = MakeButton("Send Audit Report", ButtonKind.Primary, 155, () => SendToSelectedChannelsAsync());

            _revealSecretsChk = MakeCheck("Show tokens/passwords", false);
            _revealSecretsChk.Margin = new Padding(Draw.SI(12), Draw.SI(8), 0, 0);
            _revealSecretsChk.CheckedChanged += (s, e) => UpdateSecretMasking();

            actionFlow.Controls.AddRange(new Control[]
            {
                _saveBtn, _reloadBtn, _exportHtmlBtn, _exportPdfBtn, _exportQuickBtn, _cmdbFormatFlow, _sendSelectedBtn, _revealSecretsChk
            });
            grid.Controls.Add(actionFlow, 0, 3);
            grid.SetColumnSpan(actionFlow, 4);
        }

        TabPage BuildTeamsTab()
        {
            TabPage tab = new TabPage("\u25A6  MS Teams") { UseVisualStyleBackColor = true, Padding = new Padding(Draw.SI(14)) };
            TableLayoutPanel g = CreateFormGrid(5);

            _teamsEnabledChk = MakeCheck("Enable Microsoft Teams Webhook Reporting", false);
            _teamsEnabledChk.CheckedChanged += (s, e) => OnEditorChanged();
            _teamsWebhookBox = MakeInput(true);
            _teamsWebhookBox.TextChanged += (s, e) => OnEditorChanged();
            _teamsValidationLbl = MakeLabel("", false);
            _teamsBadgeLbl = MakeBadge();
            _teamsResultLbl = MakeLabel("No test sent yet.", false);
            _validateTeamsBtn = MakeButton("Validate (no send)", ButtonKind.Standard, 160, () => ValidateChannel("msteams", true));
            _testTeamsBtn = MakeButton("Test Send", ButtonKind.Standard, 130, () => RunSingleTestAsync("msteams"));
            SetTip(_validateTeamsBtn, "Checks the webhook URL shape only. Nothing is sent and the URL stays masked.");
            SetTip(_testTeamsBtn, "Sends one clearly labeled [TEST] message to this Teams channel. No audit data is included.");

            AddFormRow(g, 0, "Status:", _teamsEnabledChk);
            AddFormRow(g, 1, "Webhook URL (HTTPS):", _teamsWebhookBox);
            AddFormRow(g, 2, "Validation:", _teamsValidationLbl);
            AddFormRow(g, 3, "Action:", MakeActionFlow(_teamsBadgeLbl, _validateTeamsBtn, _testTeamsBtn));
            AddFormRow(g, 4, "Last result:", _teamsResultLbl);

            tab.Controls.Add(g);
            return tab;
        }

        TabPage BuildSlackTab()
        {
            TabPage tab = new TabPage(I18n.T("#  Slack")) { UseVisualStyleBackColor = true, Padding = new Padding(Draw.SI(14)) };
            TableLayoutPanel g = CreateFormGrid(7);

            _slackEnabledChk = MakeCheck("Enable Slack Reporting (Webhook and/or Bot File Upload)", false);
            _slackEnabledChk.CheckedChanged += (s, e) => OnEditorChanged();
            _slackWebhookBox = MakeInput(true);
            _slackWebhookBox.TextChanged += (s, e) => OnEditorChanged();
            _slackBotTokenBox = MakeInput(true);
            _slackBotTokenBox.TextChanged += (s, e) => OnEditorChanged();
            _slackChannelIdBox = MakeInput(false);
            _slackChannelIdBox.TextChanged += (s, e) => OnEditorChanged();
            _slackValidationLbl = MakeLabel("", false);
            _slackBadgeLbl = MakeBadge();
            _slackResultLbl = MakeLabel("No test sent yet.", false);
            _validateSlackBtn = MakeButton("Validate (no send)", ButtonKind.Standard, 160, () => ValidateChannel("slack", true));
            _testSlackBtn = MakeButton("Test Send", ButtonKind.Standard, 130, () => RunSingleTestAsync("slack"));
            SetTip(_validateSlackBtn, "Checks webhook/token/channel shape only. Nothing is sent and secrets stay masked.");
            SetTip(_testSlackBtn, "Sends one clearly labeled [TEST] message/file to Slack. No audit data is included.");

            AddFormRow(g, 0, "Status:", _slackEnabledChk);
            AddFormRow(g, 1, "Webhook URL (optional):", _slackWebhookBox);
            AddFormRow(g, 2, "Bot Token (xoxb-...):", _slackBotTokenBox);
            AddFormRow(g, 3, "Channel ID (e.g. C012345):", _slackChannelIdBox);
            AddFormRow(g, 4, "Validation:", _slackValidationLbl);
            AddFormRow(g, 5, "Action:", MakeActionFlow(_slackBadgeLbl, _validateSlackBtn, _testSlackBtn));
            AddFormRow(g, 6, "Last result:", _slackResultLbl);

            tab.Controls.Add(g);
            return tab;
        }

        TabPage BuildDiscordTab()
        {
            TabPage tab = new TabPage("\u25C6  Discord") { UseVisualStyleBackColor = true, Padding = new Padding(Draw.SI(14)) };
            TableLayoutPanel g = CreateFormGrid(6);

            _discordEnabledChk = MakeCheck("Enable Discord Bot HTML Report Upload", false);
            _discordEnabledChk.CheckedChanged += (s, e) => OnEditorChanged();
            _discordBotTokenBox = MakeInput(true);
            _discordBotTokenBox.TextChanged += (s, e) => OnEditorChanged();
            _discordChannelIdBox = MakeInput(false);
            _discordChannelIdBox.TextChanged += (s, e) => OnEditorChanged();
            _discordValidationLbl = MakeLabel("", false);
            _discordBadgeLbl = MakeBadge();
            _discordResultLbl = MakeLabel("No test sent yet.", false);
            _validateDiscordBtn = MakeButton("Validate (no send)", ButtonKind.Standard, 160, () => ValidateChannel("discord", true));
            _testDiscordBtn = MakeButton("Test Send", ButtonKind.Standard, 130, () => RunSingleTestAsync("discord"));
            SetTip(_validateDiscordBtn, "Checks bot token presence and channel ID shape only. Nothing is sent and the token stays masked.");
            SetTip(_testDiscordBtn, "Sends one clearly labeled [TEST] message/file to this Discord channel. No audit data is included.");

            AddFormRow(g, 0, "Status:", _discordEnabledChk);
            AddFormRow(g, 1, "Bot Token", _discordBotTokenBox);
            AddFormRow(g, 2, "Channel ID (15-22 digits):", _discordChannelIdBox);
            AddFormRow(g, 3, "Validation:", _discordValidationLbl);
            AddFormRow(g, 4, "Action:", MakeActionFlow(_discordBadgeLbl, _validateDiscordBtn, _testDiscordBtn));
            AddFormRow(g, 5, "Last result:", _discordResultLbl);

            tab.Controls.Add(g);
            return tab;
        }

        TabPage BuildTelegramTab()
        {
            TabPage tab = new TabPage("\u2708  Telegram") { UseVisualStyleBackColor = true, Padding = new Padding(Draw.SI(14)) };
            TableLayoutPanel g = CreateFormGrid(6);

            _telegramEnabledChk = MakeCheck("Enable Telegram Bot HTML Report Upload (sendDocument)", false);
            _telegramEnabledChk.CheckedChanged += (s, e) => OnEditorChanged();
            _telegramBotTokenBox = MakeInput(true);
            _telegramBotTokenBox.TextChanged += (s, e) => OnEditorChanged();
            _telegramChatIdBox = MakeInput(false);
            _telegramChatIdBox.TextChanged += (s, e) => OnEditorChanged();
            _telegramValidationLbl = MakeLabel("", false);
            _telegramBadgeLbl = MakeBadge();
            _telegramResultLbl = MakeLabel("No test sent yet.", false);
            _validateTelegramBtn = MakeButton("Validate (no send)", ButtonKind.Standard, 160, () => ValidateChannel("telegram", true));
            _testTelegramBtn = MakeButton("Test Send", ButtonKind.Standard, 130, () => RunSingleTestAsync("telegram"));
            SetTip(_validateTelegramBtn, "Checks bot token format (<id>:<secret>) and chat ID shape only. Nothing is sent and the token stays masked.");
            SetTip(_testTelegramBtn, "Sends one clearly labeled [TEST] document to this Telegram chat. No audit data is included.");

            AddFormRow(g, 0, "Status:", _telegramEnabledChk);
            AddFormRow(g, 1, "Bot Token (<id>:<secret>):", _telegramBotTokenBox);
            AddFormRow(g, 2, "Chat ID (-100... or @chan):", _telegramChatIdBox);
            AddFormRow(g, 3, "Validation:", _telegramValidationLbl);
            AddFormRow(g, 4, "Action:", MakeActionFlow(_telegramBadgeLbl, _validateTelegramBtn, _testTelegramBtn));
            AddFormRow(g, 5, "Last result:", _telegramResultLbl);

            tab.Controls.Add(g);
            return tab;
        }

        TabPage BuildEmailTab()
        {
            TabPage tab = new TabPage("\u2709  Email (SMTP)")  { UseVisualStyleBackColor = true, Padding = new Padding(Draw.SI(14)), AutoScroll = true };
            TableLayoutPanel g = CreateFormGrid(10);

            _emailEnabledChk = MakeCheck("Enable SMTP Email HTML Report Attachment", false);
            _emailEnabledChk.CheckedChanged += (s, e) => OnEditorChanged();

            FlowLayoutPanel hostPortFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };
            _emailSmtpHostBox = MakeInput(false);
            _emailSmtpHostBox.Width = Draw.SI(240);
            _emailSmtpHostBox.TextChanged += (s, e) => OnEditorChanged();
            Label portLbl = MakeLabel("Port:", false);
            portLbl.Margin = new Padding(Draw.SI(10), Draw.SI(5), Draw.SI(4), 0);
            _emailSmtpPortBox = MakeInput(false);
            _emailSmtpPortBox.Width = Draw.SI(70);
            _emailSmtpPortBox.TextChanged += (s, e) => OnEditorChanged();
            _emailSslChk = MakeCheck("TLS / SSL", true);
            _emailSslChk.Margin = new Padding(Draw.SI(10), Draw.SI(4), 0, 0);
            _emailSslChk.CheckedChanged += (s, e) => OnEditorChanged();
            hostPortFlow.Controls.AddRange(new Control[] { _emailSmtpHostBox, portLbl, _emailSmtpPortBox, _emailSslChk });

            _emailUserBox = MakeInput(false);
            _emailUserBox.TextChanged += (s, e) => OnEditorChanged();
            _emailPassBox = MakeInput(true);
            _emailPassBox.TextChanged += (s, e) => OnEditorChanged();
            _emailFromBox = MakeInput(false);
            _emailFromBox.TextChanged += (s, e) => OnEditorChanged();
            _emailToBox = MakeInput(false);
            _emailToBox.TextChanged += (s, e) => OnEditorChanged();
            _emailReplyToBox = MakeInput(false);
            _emailReplyToBox.TextChanged += (s, e) => OnEditorChanged();
            _emailValidationLbl = MakeLabel("", false);
            _emailBadgeLbl = MakeBadge();
            _emailResultLbl = MakeLabel("No test sent yet.", false);
            _validateEmailBtn = MakeButton("Validate (no send)", ButtonKind.Standard, 160, () => ValidateChannel("email", true));
            _testEmailBtn = MakeButton("Test Send", ButtonKind.Standard, 130, () => RunSingleTestAsync("email"));
            SetTip(_validateEmailBtn, "Checks SMTP host/port and address formats only. No email is sent and the password stays masked.");
            SetTip(_testEmailBtn, "Sends one clearly labeled [TEST] email with a small test attachment. No audit data is included.");

            AddFormRow(g, 0, "Status:", _emailEnabledChk);
            AddFormRow(g, 1, "SMTP Host & Port:", hostPortFlow);
            AddFormRow(g, 2, "SMTP Username:", _emailUserBox);
            AddFormRow(g, 3, "SMTP Password", _emailPassBox);
            AddFormRow(g, 4, "From Email:", _emailFromBox);
            AddFormRow(g, 5, "To Emails (, or ;):", _emailToBox);
            AddFormRow(g, 6, "Reply-To Application:", _emailReplyToBox);
            AddFormRow(g, 7, "Validation:", _emailValidationLbl);
            AddFormRow(g, 8, "Action:", MakeActionFlow(_emailBadgeLbl, _validateEmailBtn, _testEmailBtn));
            AddFormRow(g, 9, "Last result:", _emailResultLbl);

            tab.Controls.Add(g);
            return tab;
        }

        TabPage BuildDeliveryTab()
        {
            TabPage tab = new TabPage(I18n.T("Delivery Log & Retry")) { UseVisualStyleBackColor = true, Padding = new Padding(Draw.SI(14)) };
            TableLayoutPanel g = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(Draw.SI(6))
            };
            g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            g.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            g.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // action toolbar wraps, never clipped
            g.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(34)));

            _deliveryList = PanelUi.ListView(
                new[] { I18n.T("Time (local)"), I18n.T("Channel"), I18n.T("Kind"), I18n.T("Status"), I18n.T("Attempts"), I18n.T("Next retry"), I18n.T("Detail (no secrets, no report body)") },
                new[] { 150, 130, 80, 90, 80, 150, 420 });
            g.Controls.Add(_deliveryList, 0, 0);

            FlowLayoutPanel actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Padding = new Padding(0, Draw.SI(6), 0, 0)
            };
            _retrySelectedBtn = MakeButton("Retry selected", ButtonKind.Primary, 150, () => RetrySelectedAsync());
            _retryDueBtn = MakeButton("Retry due now", ButtonKind.Standard, 150, () => RetryDueAsync(true));
            _clearFinishedBtn = MakeButton("Clear finished", ButtonKind.Standard, 150, () => ClearFinishedDeliveries());
            _clearAllBtn = MakeButton("Clear all", ButtonKind.Standard, 120, () => ClearAllDeliveries());
            SetTip(_retrySelectedBtn, "Retries the selected queued/failed report delivery now, ignoring its backoff time. The HTML file must still exist locally.");
            SetTip(_retryDueBtn, "Retries every queued delivery whose backoff time has passed.");
            SetTip(_clearFinishedBtn, "Removes succeeded/failed log rows. Queued retries are kept.");
            SetTip(_clearAllBtn, "Removes the whole delivery log, including queued retries that have not been sent yet.");
            actions.Controls.AddRange(new Control[] { _retrySelectedBtn, _retryDueBtn, _clearFinishedBtn, _clearAllBtn });
            g.Controls.Add(actions, 0, 1);

            _deliveryHintLbl = MakeLabel(
                "Failed report sends queue here with backoff (1, 2, 4, 8 min, max 5 attempts) and survive restart. " +
                "The log stores no secrets and no report body; retry re-reads the local HTML file.", false);
            g.Controls.Add(_deliveryHintLbl, 0, 2);

            tab.Controls.Add(g);
            return tab;
        }

        TabPage BuildPrivacyTab()
        {
            TabPage tab = new TabPage(I18n.T("Privacy & Secrets")) { UseVisualStyleBackColor = true, Padding = new Padding(Draw.SI(14)), AutoScroll = true };
            TableLayoutPanel g = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 6,
                Padding = new Padding(Draw.SI(6))
            };
            g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            g.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(36)));
            g.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(150)));
            g.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(36)));
            g.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(44)));
            g.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // secret actions wrap, never clipped
            g.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            Label redactTitle = MakeLabel("Report redaction (applied before the SHA-256 digest, state printed in the report)", true);
            g.Controls.Add(redactTitle, 0, 0);

            FlowLayoutPanel checks = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false
            };
            _maskIpsChk = MakeCheck("Mask IP addresses (NIC DNS servers, HOSTS entries)", true);
            _maskUsernamesChk = MakeCheck("Mask usernames (operator account, C:\\Users\\... paths)", true);
            _maskWifiChk = MakeCheck("Mask Wi-Fi SSID / passwords if present in report text", true);
            _maskSerialsChk = MakeCheck("Mask device serial numbers if present in report text", true);
            SetTip(_maskIpsChk, "Beginner tip: keep ON when sending to chat channels. Turn OFF only for a full internal network audit.");
            SetTip(_maskUsernamesChk, "Beginner tip: hides who ran the audit and profile paths. Keep ON for external sharing.");
            SetTip(_maskWifiChk, "Beginner tip: Wi-Fi names/passwords should never travel in a chat report. Keep ON.");
            SetTip(_maskSerialsChk, "Beginner tip: serials identify a specific machine. Keep ON unless asset tracking needs them.");
            _maskIpsChk.CheckedChanged += (s, e) => OnRedactionChanged();
            _maskUsernamesChk.CheckedChanged += (s, e) => OnRedactionChanged();
            _maskWifiChk.CheckedChanged += (s, e) => OnRedactionChanged();
            _maskSerialsChk.CheckedChanged += (s, e) => OnRedactionChanged();
            checks.Controls.AddRange(new Control[] { _maskIpsChk, _maskUsernamesChk, _maskWifiChk, _maskSerialsChk });
            g.Controls.Add(checks, 0, 1);

            Label secretTitle = MakeLabel("Channel secret protection (Windows DPAPI, current user only)", true);
            g.Controls.Add(secretTitle, 0, 2);

            _secretStatusLbl = MakeLabel("Secret storage: checking...", false);
            g.Controls.Add(_secretStatusLbl, 0, 3);

            FlowLayoutPanel secretActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true
            };
            _protectSecretsBtn = MakeButton("Protect secrets now (DPAPI)", ButtonKind.Primary, 230, () => SaveToConfigJs());
            _restorePlaintextBtn = MakeButton("Restore plaintext to config.js", ButtonKind.Standard, 240, () => RestorePlaintextSecrets());
            SetTip(_protectSecretsBtn, "Saves config.js with tokens/passwords encrypted by Windows DPAPI for your Windows account and blanked in config.js.");
            SetTip(_restorePlaintextBtn, "Rollback: writes tokens/passwords back into config.js as plaintext and deletes the protected store. Only do this if you must move config.js by hand.");
            secretActions.Controls.AddRange(new Control[] { _protectSecretsBtn, _restorePlaintextBtn });
            g.Controls.Add(secretActions, 0, 4);

            Label explain = MakeLabel(
                "How it works: Save encrypts webhook URLs, bot tokens and the SMTP password with Windows DPAPI " +
                "(only your Windows account on this PC can decrypt them) and blanks them in config.js. " +
                "An old plaintext config.js still loads; the next Save migrates it. Copying config.js to another " +
                "PC/user does not copy secrets - re-enter them there. Secrets are never written to logs.", false);
            explain.AutoSize = false;
            explain.Dock = DockStyle.Fill;
            explain.TextAlign = ContentAlignment.TopLeft;
            g.Controls.Add(explain, 0, 5);

            tab.Controls.Add(g);
            return tab;
        }

        TabPage BuildAssetTab()
        {
            // Batch C items 8-10 live in their own panel (classified
            // sub-tabs: Asset Inventory / Change Diff / Weekly Schedule)
            // so this file stays focused on channels + dispatch.
            TabPage tab = new TabPage(I18n.T("Asset & Schedule")) { UseVisualStyleBackColor = true, Padding = new Padding(Draw.SI(10)) };
            _assetPanel = new AssetSchedulePanel();
            tab.Controls.Add(_assetPanel);
            return tab;
        }

        Label MakeBadge()
        {
            Label badge = new Label
            {
                Text = I18n.T("MISSING"),
                AutoSize = true,
                Font = Typography.Get(9.5f, Typography.Weight.Semibold),
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(Draw.SI(8), Draw.SI(4), Draw.SI(8), Draw.SI(4)),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(12), 0)
            };
            _badgeLabels.Add(badge);
            return badge;
        }

        FlowLayoutPanel MakeActionFlow(Label badge, FluentButton validateBtn, FluentButton testBtn)
        {
            FlowLayoutPanel flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true
            };
            flow.Controls.AddRange(new Control[] { badge, validateBtn, testBtn });
            return flow;
        }

        void SetTip(Control control, string text)
        {
            if (control != null) _toolTip.SetToolTip(control, text);
        }

        TableLayoutPanel CreateFormGrid(int rows)
        {
            TableLayoutPanel g = new TableLayoutPanel
            {
                // Fill (not Top+AutoSize): percent editor column must use the full tab width
                // instead of hugging the left with empty space on the right.
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = rows,
                Padding = new Padding(Draw.SI(6), Draw.SI(6), Draw.SI(18), Draw.SI(6))
            };
            g.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Draw.SI(235)));
            g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < rows; i++)
            {
                // Auto-height form rows: a fixed 42px row clipped
                // wrapped action buttons/labels at high DPI.
                g.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }
            return g;
        }

        void AddFormRow(TableLayoutPanel g, int row, string labelText, Control editor)
        {
            string display = labelText.EndsWith(":", StringComparison.Ordinal) ? labelText : (labelText + ":");
            Label lbl = MakeLabel(display, false);
            lbl.Margin = new Padding(0, Draw.SI(6), Draw.SI(8), 0);
            if (editor is TextBox) editor.Dock = DockStyle.Fill;
            g.Controls.Add(lbl, 0, row);
            g.Controls.Add(editor, 1, row);
        }

        Label MakeLabel(string text, bool bold)
        {
            Label lbl = new Label
            {
                Text = text,
                AutoSize = true,
                Font = Typography.Get(bold ? 12f : 10.2f, bold ? Typography.Weight.Semibold : Typography.Weight.Regular)
            };
            _allLabels.Add(lbl);
            return lbl;
        }

        TextBox MakeInput(bool isSecret)
        {
            TextBox tb = new TextBox
            {
                Font = Typography.Get(10.5f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(4), 0, Draw.SI(4)),
                BorderStyle = BorderStyle.FixedSingle
            };
            if (isSecret)
            {
                tb.UseSystemPasswordChar = true;
                _secretInputs.Add(tb);
            }
            _allInputs.Add(tb);
            return tb;
        }

        CheckBox MakeCheck(string text, bool defaultChecked)
        {
            CheckBox chk = new CheckBox
            {
                Text = text,
                AutoSize = true,
                Checked = defaultChecked,
                Font = Typography.Get(10.2f, Typography.Weight.Regular)
            };
            _allChecks.Add(chk);
            return chk;
        }

        MoonRadio MakeRadio(string text, bool defaultChecked)
        {
            MoonRadio radio = new MoonRadio
            {
                Text = text,
                AutoSize = true,
                Checked = defaultChecked,
                Font = Typography.Get(10.2f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(7), Draw.SI(8), 0)
            };
            _allRadios.Add(radio);
            return radio;
        }

        // Grow/shrink the dispatch card to the wrapped action toolbar:
        // fixed rows (34+40+46) + measured toolbar height + card
        // padding, never below the original card height. Recomputed on
        // every toolbar resize (window width, DPI, language switch);
        // setting the row height re-fires SizeChanged with the same
        // width, which recomputes the same height and stops.
        void AdjustDispatchHeight()
        {
            if (_rootGrid == null || _actionFlow == null) return;
            if (_actionFlow.Width <= 0) return;
            int toolbarHeight = _actionFlow.GetPreferredSize(
                new Size(_actionFlow.Width, 0)).Height;
            int needed = Draw.SI(34 + 40 + 46 + 16) + toolbarHeight + Draw.SI(4);
            if (needed < Draw.SI(212)) needed = Draw.SI(212);
            if (Math.Abs(_rootGrid.RowStyles[0].Height - needed) > 1)
                _rootGrid.RowStyles[0].Height = needed;
        }

        FluentButton MakeButton(string text, ButtonKind kind, int width, Action onClick)
        {
            Font font = Typography.Get(10f, Typography.Weight.Semibold);
            Size size = PanelUi.MeasuredButtonSize(text, font, width + 18, 36);
            FluentButton btn = new FluentButton
            {
                Text = text,
                Kind = kind,
                Width = size.Width,
                Height = size.Height,
                Font = font,
                Margin = new Padding(0, 0, Draw.SI(8), Draw.SI(4))
            };
            btn.Click += (s, e) => { if (!_isBusy) onClick(); };
            _allButtons.Add(btn);
            return btn;
        }

        bool _suppressEvents;

        void ReloadFromConfigJs(bool logNotice)
        {
            _suppressEvents = true;
            try
            {
                string warn = string.Empty;
                _config = ConfigJsHelper.Load(out _configPath, out warn);

                _orgBox.Text = _config.Organization;
                _auditorEmailBox.Text = _config.AuditorReplyEmail;

                _teamsEnabledChk.Checked = _config.Channels.MsTeams.Enabled;
                _teamsWebhookBox.Text = _config.Channels.MsTeams.WebhookUrl;

                _slackEnabledChk.Checked = _config.Channels.Slack.Enabled;
                _slackWebhookBox.Text = _config.Channels.Slack.WebhookUrl;
                _slackBotTokenBox.Text = _config.Channels.Slack.BotToken;
                _slackChannelIdBox.Text = _config.Channels.Slack.ChannelId;

                _discordEnabledChk.Checked = _config.Channels.Discord.Enabled;
                _discordBotTokenBox.Text = _config.Channels.Discord.BotToken;
                _discordChannelIdBox.Text = _config.Channels.Discord.ChannelId;

                _telegramEnabledChk.Checked = _config.Channels.Telegram.Enabled;
                _telegramBotTokenBox.Text = _config.Channels.Telegram.BotToken;
                _telegramChatIdBox.Text = _config.Channels.Telegram.ChatId;

                _emailEnabledChk.Checked = _config.Channels.Email.Enabled;
                _emailSmtpHostBox.Text = _config.Channels.Email.SmtpHost;
                _emailSmtpPortBox.Text = _config.Channels.Email.SmtpPort.ToString(CultureInfo.InvariantCulture);
                _emailSslChk.Checked = _config.Channels.Email.EnableSsl;
                _emailUserBox.Text = _config.Channels.Email.Username;
                _emailPassBox.Text = _config.Channels.Email.Password;
                _emailFromBox.Text = _config.Channels.Email.FromAddress;
                _emailToBox.Text = _config.Channels.Email.ToAddresses;
                _emailReplyToBox.Text = _config.Channels.Email.ReplyToAddress;

                _configStatusLabel.Text = File.Exists(_configPath)
                    ? ("Loaded: " + Path.GetFileName(_configPath))
                    : "config.js not saved yet";

                if (!string.IsNullOrWhiteSpace(warn))
                {
                    AppendLog("[INFO] " + warn);
                }
                else if (logNotice)
                {
                    AppendLog("[OK] Reloaded channel settings from " + _configPath);
                }
            }
            finally
            {
                _suppressEvents = false;
            }

            RefreshValidationAndDeliveryVisibility();
            RefreshSecretStatus();
        }

        void SyncUiToModel()
        {
            _config.EnsureDefaults();
            _config.Organization = (_orgBox.Text ?? string.Empty).Trim();
            if (_config.Organization.Length == 0) _config.Organization = "MyLabs InfraOps";
            _config.AuditorReplyEmail = (_auditorEmailBox.Text ?? string.Empty).Trim();

            _config.Channels.MsTeams.Enabled = _teamsEnabledChk.Checked;
            _config.Channels.MsTeams.WebhookUrl = (_teamsWebhookBox.Text ?? string.Empty).Trim();

            _config.Channels.Slack.Enabled = _slackEnabledChk.Checked;
            _config.Channels.Slack.WebhookUrl = (_slackWebhookBox.Text ?? string.Empty).Trim();
            _config.Channels.Slack.BotToken = (_slackBotTokenBox.Text ?? string.Empty).Trim();
            _config.Channels.Slack.ChannelId = (_slackChannelIdBox.Text ?? string.Empty).Trim();

            _config.Channels.Discord.Enabled = _discordEnabledChk.Checked;
            _config.Channels.Discord.BotToken = (_discordBotTokenBox.Text ?? string.Empty).Trim();
            _config.Channels.Discord.ChannelId = (_discordChannelIdBox.Text ?? string.Empty).Trim();

            _config.Channels.Telegram.Enabled = _telegramEnabledChk.Checked;
            _config.Channels.Telegram.BotToken = (_telegramBotTokenBox.Text ?? string.Empty).Trim();
            _config.Channels.Telegram.ChatId = (_telegramChatIdBox.Text ?? string.Empty).Trim();

            _config.Channels.Email.Enabled = _emailEnabledChk.Checked;
            _config.Channels.Email.SmtpHost = (_emailSmtpHostBox.Text ?? string.Empty).Trim();
            int port = 0;
            _config.Channels.Email.SmtpPort = int.TryParse((_emailSmtpPortBox.Text ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out port) ? port : 0;
            _config.Channels.Email.EnableSsl = _emailSslChk.Checked;
            _config.Channels.Email.Username = (_emailUserBox.Text ?? string.Empty).Trim();
            _config.Channels.Email.Password = _emailPassBox.Text ?? string.Empty;
            _config.Channels.Email.FromAddress = (_emailFromBox.Text ?? string.Empty).Trim();
            _config.Channels.Email.ToAddresses = (_emailToBox.Text ?? string.Empty).Trim();
            _config.Channels.Email.ReplyToAddress = (_emailReplyToBox.Text ?? string.Empty).Trim();
        }

        void OnEditorChanged()
        {
            if (_suppressEvents) return;
            SyncUiToModel();
            RefreshValidationAndDeliveryVisibility();
        }

        void RefreshValidationAndDeliveryVisibility()
        {
            string rTeams = string.Empty;
            string rSlack = string.Empty;
            string rDiscord = string.Empty;
            string rTelegram = string.Empty;
            string rEmail = string.Empty;
            bool vTeams = _config.Channels.MsTeams.IsValid(out rTeams);
            bool vSlack = _config.Channels.Slack.IsValid(out rSlack);
            bool vDiscord = _config.Channels.Discord.IsValid(out rDiscord);
            bool vTelegram = _config.Channels.Telegram.IsValid(out rTelegram);
            bool vEmail = _config.Channels.Email.IsValid(out rEmail);

            // Badges/detail come from the format validator (item 4): they also
            // explain a correctly filled but disabled channel, which IsValid
            // alone would only call "disabled".
            ApplyValidation("msteams", _teamsBadgeLbl, _teamsValidationLbl);
            ApplyValidation("slack", _slackBadgeLbl, _slackValidationLbl);
            ApplyValidation("discord", _discordBadgeLbl, _discordValidationLbl);
            ApplyValidation("telegram", _telegramBadgeLbl, _telegramValidationLbl);
            ApplyValidation("email", _emailBadgeLbl, _emailValidationLbl);

            // Core requirement: unconfigured or invalid channels MUST NOT appear in the delivery UI!
            _sendTeamsChk.Visible = vTeams;
            _sendSlackChk.Visible = vSlack;
            _sendDiscordChk.Visible = vDiscord;
            _sendTelegramChk.Visible = vTelegram;
            _sendEmailChk.Visible = vEmail;

            int validCount = (vTeams ? 1 : 0) + (vSlack ? 1 : 0) + (vDiscord ? 1 : 0) + (vTelegram ? 1 : 0) + (vEmail ? 1 : 0);
            _noValidChannelHint.Visible = validCount == 0;
            _sendSelectedBtn.Visible = validCount > 0;
        }

        ChannelValidationResult ApplyValidation(string channelKey, Label badge, Label detail)
        {
            ChannelValidationResult result = ChannelValidationHelper.Validate(channelKey, _config);
            if (badge != null)
            {
                badge.Text = result.BadgeText;
                Palette palette = ThemeManager.Current;
                Color fg = result.Status == ChannelConfigStatus.Configured
                    ? PanelUi.StatusColor("PASS", palette)
                    : result.Status == ChannelConfigStatus.Invalid
                        ? PanelUi.StatusColor("FAIL", palette)
                        : PanelUi.StatusColor("WARN", palette);
                badge.ForeColor = fg;
                badge.BackColor = Color.FromArgb(36, fg);
            }
            if (detail != null) detail.Text = result.Detail;
            return result;
        }

        Label BadgeFor(string channelKey)
        {
            switch (channelKey)
            {
                case "msteams": return _teamsBadgeLbl;
                case "slack": return _slackBadgeLbl;
                case "discord": return _discordBadgeLbl;
                case "telegram": return _telegramBadgeLbl;
                case "email": return _emailBadgeLbl;
                default: return null;
            }
        }

        Label ResultLabelFor(string channelKey)
        {
            switch (channelKey)
            {
                case "msteams": return _teamsResultLbl;
                case "slack": return _slackResultLbl;
                case "discord": return _discordResultLbl;
                case "telegram": return _telegramResultLbl;
                case "email": return _emailResultLbl;
                default: return null;
            }
        }

        Label DetailLabelFor(string channelKey)
        {
            switch (channelKey)
            {
                case "msteams": return _teamsValidationLbl;
                case "slack": return _slackValidationLbl;
                case "discord": return _discordValidationLbl;
                case "telegram": return _telegramValidationLbl;
                case "email": return _emailValidationLbl;
                default: return null;
            }
        }

        // Validate button (item 4): format checks only, nothing is sent.
        ChannelValidationResult ValidateChannel(string channelKey, bool logIt)
        {
            SyncUiToModel();
            ChannelValidationResult result = ApplyValidation(
                channelKey, BadgeFor(channelKey), DetailLabelFor(channelKey));
            RefreshValidationAndDeliveryVisibility();
            if (logIt)
            {
                AppendLog("[VALIDATE] " + result.ChannelName + ": " + result.BadgeText +
                          " - " + result.Detail + " (nothing sent)");
                Label resultLbl = ResultLabelFor(channelKey);
                if (resultLbl != null)
                    resultLbl.Text = "Validate: " + result.BadgeText + " (nothing sent).";
            }
            return result;
        }

        void SaveToConfigJs()
        {
            try
            {
                SyncUiToModel();
                if (string.IsNullOrWhiteSpace(_configPath))
                {
                    _configPath = ConfigJsHelper.ResolveConfigJsPath();
                }
                string saveStatus = string.Empty;
                ConfigJsHelper.SaveWithStatus(_config, _configPath, out saveStatus);
                _configStatusLabel.Text = "Saved: " + Path.GetFileName(_configPath);
                RefreshValidationAndDeliveryVisibility();
                RefreshSecretStatus();
                AppendLog("[OK] " + saveStatus + " (" + _configPath + ")");
                FluentMessageBox.Show(this, saveStatus + "\n" + _configPath, "Report & Dispatch", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                AppendLog("[ERROR] Save config.js failed: " + ex.Message);
                FluentMessageBox.Show(this, "Failed to save config.js:\n" + ex.Message, "Application Config", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Batch G: comprehensive report collection (WMI/registry/process
        // probes) runs off the UI thread with progress in the status log.
        // Progress callbacks arrive on a worker thread, so they are
        // marshaled back before touching any control.
        Action<string> ReportProgress()
        {
            return delegate(string message)
            {
                if (IsDisposed) return;
                try
                {
                    if (InvokeRequired)
                    {
                        BeginInvoke(new Action(delegate
                        {
                            if (!IsDisposed) AppendLog("[REPORT] " + message);
                        }));
                    }
                    else AppendLog("[REPORT] " + message);
                }
                catch (ObjectDisposedException) { /* panel closed mid-report */ }
                catch (InvalidOperationException) { /* handle not created yet */ }
            };
        }

        async void ExportAndPreviewReport()
        {
            SetBusy(true);
            try
            {
                SyncUiToModel();
                GeneratedAuditReport report = await AuditReportGenerator
                    .BuildAndSaveAsync(_config, _operatorNoteBox.Text, ReportProgress());
                AppendLog("[OK] Generated ISO 27001 HTML report: " + report.FilePath + " (SHA-256: " + report.Sha256Digest.Substring(0, 16) + "...) | Redaction: " + report.RedactionSummary);

                try
                {
                    Process.Start(new ProcessStartInfo(report.FilePath) { UseShellExecute = true });
                }
                catch
                {
                    FluentMessageBox.Show(this, "ISO 27001 HTML Audit Report saved to:\n" + report.FilePath, "Audit Report Exported", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                AppendLog("[ERROR] Report generation failed: " + ex.Message);
                FluentMessageBox.Show(this, "Report generation failed:\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetBusy(false);
            }
        }


        // Quick Report: one-page summary beside the full ISO report,
        // which is unchanged. Save dialog first, then collect async.
        async void ExportQuickReport()
        {
            string fileName;
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Title = I18n.T("Export Quick Report"),
                Filter = "HTML (*.html)|*.html",
                FileName = "QuickReport_" + Environment.MachineName + "_" +
                    DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".html"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                fileName = dialog.FileName;
            }
            SetBusy(true);
            try
            {
                SyncUiToModel();
                QuickReportHelper.QuickReportResult result = await QuickReportHelper
                    .BuildAndSaveAsync(_config, fileName, ReportProgress(),
                        System.Threading.CancellationToken.None);
                AppendLog("[OK] Generated quick report: " + result.FilePath +
                    " | Verdict: " + result.Verdict + " | Score: " + result.Score +
                    "/100 | SHA-256: " + result.Sha256Digest.Substring(0, 16) + "...");
                try
                {
                    Process.Start(new ProcessStartInfo(result.FilePath) { UseShellExecute = true });
                }
                catch
                {
                    FluentMessageBox.Show(this,
                        I18n.T("Quick report saved to:") + "\n" + result.FilePath,
                        I18n.T("Export Quick Report"),
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                AppendLog("[ERROR] Quick report failed: " + ex.Message);
                FluentMessageBox.Show(this,
                    I18n.T("Quick report failed:") + "\n" + ex.Message,
                    I18n.T("Export Quick Report"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetBusy(false);
            }
        }

        // CMDB export: one flat asset record beside the HTML/Quick
        // reports, which are unchanged. The format is chosen with the
        // CSV/JSON radios beside the button; the selection drives the
        // save dialog filter, default extension and file name, and both
        // formats carry the same underlying record. Redaction follows
        // the Privacy toggles, like the other exports.
        async void ExportCmdbRecord()
        {
            bool json = _cmdbJsonRadio != null && _cmdbJsonRadio.Checked;
            string extension = json ? ".json" : ".csv";
            string fileName;
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Title = I18n.T("Export CMDB (CSV/JSON)"),
                Filter = json ? "JSON (*.json)|*.json" : "CSV (*.csv)|*.csv",
                DefaultExt = json ? "json" : "csv",
                AddExtension = true,
                FileName = "Cmdb_" + Environment.MachineName + "_" +
                    DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + extension
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                // Keep content and extension in the selected format even
                // if a different extension was typed by hand.
                fileName = Path.ChangeExtension(dialog.FileName, extension);
            }
            SetBusy(true);
            try
            {
                CmdbExportHelper.CmdbExportResult result = await CmdbExportHelper
                    .BuildAndSaveAsync(fileName, json, ReportProgress());
                AppendLog("[OK] Generated CMDB " + (result.Json ? "JSON" : "CSV") +
                    " record: " + result.FilePath + " | Asset: " +
                    result.AssetIdShort + " | Redaction: " + result.RedactionSummary);
                FluentMessageBox.Show(this,
                    I18n.T("CMDB record saved to:") + "\n" + result.FilePath,
                    I18n.T("Export CMDB (CSV/JSON)"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                AppendLog("[ERROR] CMDB export failed: " + ex.Message);
                FluentMessageBox.Show(this,
                    I18n.T("CMDB export failed:") + "\n" + ex.Message,
                    I18n.T("Export CMDB (CSV/JSON)"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetBusy(false);
            }
        }

        // R2 PDF export (WAITING_LIST 1.10): guidance, no PDF library.
        // Generates the same print-ready HTML report, opens it in the
        // browser, and shows exact Microsoft Print to PDF steps.
        async void ExportPdfGuidance()
        {
            SetBusy(true);
            try
            {
                SyncUiToModel();
                GeneratedAuditReport report = await AuditReportGenerator
                    .BuildAndSaveAsync(_config, _operatorNoteBox.Text, ReportProgress());
                AppendLog("[OK] Generated HTML report for PDF print: " + report.FilePath);
                string error;
                if (!PdfExportHelper.OpenReportForPrint(report.FilePath, out error))
                {
                    FluentMessageBox.Show(this, error, "Export PDF",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                FluentMessageBox.Show(this,
                    PdfExportHelper.InstructionsEn() + "\r\n\r\n" +
                    PdfExportHelper.InstructionsVn(),
                    "Export PDF - print to PDF", MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                AppendLog("[ERROR] PDF export guidance failed: " + ex.Message);
                FluentMessageBox.Show(this, "PDF export failed:\n" + ex.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetBusy(false);
            }
        }

        // Test Send (item 4): one clearly labeled [TEST] message with no
        // audit data, result shown on the channel tab and in the delivery log.
        async void RunSingleTestAsync(string channelKey)
        {
            ChannelValidationResult validation = ValidateChannel(channelKey, false);
            Label resultLbl = ResultLabelFor(channelKey);
            if (validation.Status != ChannelConfigStatus.Configured || !validation.Enabled)
            {
                string blocked = "Test not sent: " + validation.BadgeText + " - " + validation.Detail;
                if (resultLbl != null) resultLbl.Text = blocked;
                AppendLog("[TEST] " + validation.ChannelName + ": " + blocked);
                return;
            }

            SetBusy(true);
            try
            {
                GeneratedAuditReport testReport = ReportDeliveryService.BuildTestReport(channelKey, _config);
                ChannelDeliveryResult res = await ReportDeliveryService.SendChannelAsync(
                    channelKey, _config, testReport, true);
                string line = (res.Success ? "[OK] " : "[FAIL] ") + res.ChannelName + " test: " + res.Message;
                AppendLog(line);
                if (resultLbl != null && !resultLbl.IsDisposed)
                    resultLbl.Text = "Test Send " + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) +
                                     ": " + (res.Success ? "OK - " : "FAILED - ") + res.Message;
                RefreshDeliveryList();
            }
            catch (Exception ex)
            {
                AppendLog("[FAIL] Test send error (" + channelKey + "): " + ex.GetType().Name);
                if (resultLbl != null && !resultLbl.IsDisposed)
                    resultLbl.Text = "Test Send FAILED: " + ex.GetType().Name;
            }
            finally
            {
                SetBusy(false);
            }
        }

        async void SendToSelectedChannelsAsync()
        {
            SyncUiToModel();
            RefreshValidationAndDeliveryVisibility();

            List<string> channelKeys = new List<string>();
            if (_sendTeamsChk.Visible && _sendTeamsChk.Checked) channelKeys.Add("msteams");
            if (_sendSlackChk.Visible && _sendSlackChk.Checked) channelKeys.Add("slack");
            if (_sendDiscordChk.Visible && _sendDiscordChk.Checked) channelKeys.Add("discord");
            if (_sendTelegramChk.Visible && _sendTelegramChk.Checked) channelKeys.Add("telegram");
            if (_sendEmailChk.Visible && _sendEmailChk.Checked) channelKeys.Add("email");

            if (channelKeys.Count == 0)
            {
                FluentMessageBox.Show(this, "Select at least one active delivery channel.", "Send Audit Report", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            SetBusy(true);
            try
            {
                GeneratedAuditReport report = await AuditReportGenerator
                    .BuildAndSaveAsync(_config, _operatorNoteBox.Text, ReportProgress());
                AppendLog("[OK] Built audit artifact " + report.ReportId + " -> " + Path.GetFileName(report.FilePath) +
                          " | Redaction: " + report.RedactionSummary);

                int okCount = 0;
                List<string> lines = new List<string>();
                foreach (string channelKey in channelKeys)
                {
                    // Real sends are delivery-logged; failures queue for
                    // offline retry with backoff (item 5).
                    ChannelDeliveryResult res = await ReportDeliveryService.SendChannelAsync(
                        channelKey, _config, report, false);
                    if (res.Success) okCount++;
                    string line = (res.Success ? "[OK] " : "[FAIL] ") + res.ChannelName + ": " + res.Message +
                                  (res.Success ? string.Empty : " (queued in Delivery Log for retry)");
                    lines.Add(line);
                    AppendLog(line);
                    Label resultLbl = ResultLabelFor(channelKey);
                    if (resultLbl != null && !resultLbl.IsDisposed)
                        resultLbl.Text = "Report send " + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) +
                                         ": " + (res.Success ? "OK - " : "FAILED (queued) - ") + res.Message;
                }
                RefreshDeliveryList();

                FluentMessageBox.Show(this,
                    "Report: " + report.ReportId + "\nLocal HTML: " + report.FilePath +
                    "\nRedaction: " + report.RedactionSummary + "\n\n" + string.Join("\n", lines),
                    string.Format(CultureInfo.InvariantCulture, "Audit Delivery ({0}/{1} succeeded)", okCount, channelKeys.Count),
                    MessageBoxButtons.OK,
                    okCount == channelKeys.Count ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                AppendLog("[ERROR] Audit delivery failed: " + ex.GetType().Name + " - " + ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }

        // ---- Delivery log & retry queue UI (item 5) ----

        void RefreshDeliveryList()
        {
            if (_deliveryList == null || _deliveryList.IsDisposed) return;
            _deliveryList.BeginUpdate();
            try
            {
                _deliveryList.Items.Clear();
                foreach (DeliveryLogEntry entry in DeliveryLogStore.LoadAll())
                {
                    string chip = entry.Status == "Succeeded" ? "OK"
                        : entry.Status == "Queued" ? "WARN" : "FAIL";
                    string detail = entry.Status + ": " + entry.Detail +
                        (string.IsNullOrWhiteSpace(entry.ReportId) ? string.Empty : " [" + entry.ReportId + "]");
                    ListViewItem item = new ListViewItem(
                        entry.LastAttemptUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
                    item.SubItems.Add(entry.ChannelName);
                    item.SubItems.Add(entry.Kind);
                    item.SubItems.Add(chip);
                    item.SubItems.Add(entry.Attempts.ToString(CultureInfo.InvariantCulture) +
                                      "/" + DeliveryLogStore.MaxAttempts.ToString(CultureInfo.InvariantCulture));
                    item.SubItems.Add(entry.NextRetryUtc.HasValue
                        ? entry.NextRetryUtc.Value.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture)
                        : "-");
                    item.SubItems.Add(detail);
                    item.Tag = entry.Id;
                    _deliveryList.Items.Add(item);
                }
            }
            finally
            {
                _deliveryList.EndUpdate();
            }
        }

        async void RetrySelectedAsync()
        {
            if (_deliveryList == null || _deliveryList.SelectedItems.Count == 0)
            {
                FluentMessageBox.Show(this, "Select a queued or failed delivery row first.", "Delivery Log", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string id = _deliveryList.SelectedItems[0].Tag as string;
            DeliveryLogEntry entry = DeliveryLogStore.Find(id);
            if (entry == null) { RefreshDeliveryList(); return; }
            if (entry.Status == "Succeeded")
            {
                FluentMessageBox.Show(this, "That delivery already succeeded; nothing to retry.", "Delivery Log", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            SyncUiToModel();
            SetBusy(true);
            try
            {
                ChannelDeliveryResult res = await ReportDeliveryService.RetryEntryAsync(entry, _config);
                AppendLog((res.Success ? "[OK] " : "[FAIL] ") + "Retry " + res.ChannelName + ": " + res.Message);
            }
            catch (Exception ex)
            {
                AppendLog("[FAIL] Retry error: " + ex.GetType().Name);
            }
            finally
            {
                SetBusy(false);
                RefreshDeliveryList();
            }
        }

        async void RetryDueAsync(bool manual)
        {
            if (_isBusy || IsDisposed || !IsHandleCreated) return;
            List<DeliveryLogEntry> due = DeliveryLogStore.DueEntries(DateTime.UtcNow);
            if (due.Count == 0)
            {
                if (manual) AppendLog("[INFO] No queued deliveries are due for retry yet.");
                return;
            }

            SyncUiToModel();
            SetBusy(true);
            try
            {
                foreach (DeliveryLogEntry entry in due)
                {
                    if (IsDisposed) break;
                    ChannelDeliveryResult res = await ReportDeliveryService.RetryEntryAsync(entry, _config);
                    AppendLog((res.Success ? "[OK] " : "[FAIL] ") + "Auto-retry " + res.ChannelName + ": " + res.Message);
                }
            }
            catch (Exception ex)
            {
                AppendLog("[FAIL] Auto-retry error: " + ex.GetType().Name);
            }
            finally
            {
                SetBusy(false);
                RefreshDeliveryList();
            }
        }

        void ClearFinishedDeliveries()
        {
            DeliveryLogStore.ClearFinished();
            RefreshDeliveryList();
            AppendLog("[OK] Cleared finished delivery log rows (queued retries kept).");
        }

        void ClearAllDeliveries()
        {
            DialogResult answer = FluentMessageBox.Show(this,
                "Clear the whole delivery log, including queued retries that have not been sent yet?",
                "Delivery Log", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes) return;
            DeliveryLogStore.ClearAll();
            RefreshDeliveryList();
            AppendLog("[OK] Delivery log cleared.");
        }

        // ---- Redaction & secret protection UI (items 6-7) ----

        void LoadRedactionIntoUi()
        {
            _suppressEvents = true;
            try
            {
                if (_maskIpsChk != null) _maskIpsChk.Checked = _redaction.MaskIpAddresses;
                if (_maskUsernamesChk != null) _maskUsernamesChk.Checked = _redaction.MaskUsernames;
                if (_maskWifiChk != null) _maskWifiChk.Checked = _redaction.MaskWifi;
                if (_maskSerialsChk != null) _maskSerialsChk.Checked = _redaction.MaskSerials;
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        void OnRedactionChanged()
        {
            if (_suppressEvents) return;
            _redaction.MaskIpAddresses = _maskIpsChk.Checked;
            _redaction.MaskUsernames = _maskUsernamesChk.Checked;
            _redaction.MaskWifi = _maskWifiChk.Checked;
            _redaction.MaskSerials = _maskSerialsChk.Checked;
            ReportRedactionHelper.Save(_redaction);
            AppendLog("[INFO] Report redaction updated: " + _redaction.Describe() +
                      " (applies to the next generated report, before its SHA-256 digest).");
        }

        void RefreshSecretStatus()
        {
            if (_secretStatusLbl == null || _secretStatusLbl.IsDisposed) return;
            int protectedCount = SecretProtectionHelper.ProtectedSecretCount();
            bool plaintextInEditor = SecretProtectionHelper.HasPlaintextSecrets(_config);
            if (protectedCount > 0)
            {
                _secretStatusLbl.Text = "Secret storage: " + protectedCount +
                    " secret(s) DPAPI-protected for this Windows user; config.js secret fields are blank. " +
                    "Values stay masked in this panel.";
            }
            else if (plaintextInEditor)
            {
                _secretStatusLbl.Text = I18n.T("Secret storage: secrets are currently plaintext (legacy config.js or unsaved edits). " +
                    "Click 'Protect secrets now (DPAPI)' / Save to migrate them.");
            }
            else
            {
                _secretStatusLbl.Text = I18n.T("Secret storage: no channel secrets set yet. After you add tokens/passwords and Save, " +
                    "they are DPAPI-protected and blanked in config.js.");
            }
        }

        void RestorePlaintextSecrets()
        {
            DialogResult answer = FluentMessageBox.Show(this,
                "Restore channel secrets into config.js as PLAINTEXT and delete the DPAPI protected store?\n\n" +
                "Only do this for manual migration. Never commit config.js afterwards.",
                "Privacy & Secrets", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes) return;
            try
            {
                SyncUiToModel();
                if (string.IsNullOrWhiteSpace(_configPath))
                    _configPath = ConfigJsHelper.ResolveConfigJsPath();
                ConfigJsHelper.SavePlaintextForRollback(_config, _configPath);
                SecretProtectionHelper.ClearProtectedSecrets();
                RefreshSecretStatus();
                AppendLog("[WARN] Secrets restored to plaintext config.js by explicit rollback; DPAPI store cleared. Never commit config.js.");
            }
            catch (Exception ex)
            {
                AppendLog("[ERROR] Plaintext rollback failed: " + ex.GetType().Name + " - " + ex.Message);
            }
        }

        void UpdateSecretMasking()
        {
            bool mask = !_revealSecretsChk.Checked;
            foreach (TextBox tb in _secretInputs)
            {
                tb.UseSystemPasswordChar = mask;
            }
        }

        void SetBusy(bool busy)
        {
            _isBusy = busy;
            foreach (FluentButton btn in _allButtons)
            {
                btn.Enabled = !busy;
            }
            foreach (MoonRadio radio in _allRadios)
            {
                radio.Enabled = !busy;
            }
        }

        void AppendLog(string line)
        {
            if (_statusLogBox == null || _statusLogBox.IsDisposed) return;
            string stamped = "[" + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "] " + line;
            if (_statusLogBox.TextLength == 0) _statusLogBox.Text = stamped;
            else _statusLogBox.AppendText(Environment.NewLine + stamped);
        }

        public void ApplyTheme(Palette palette)
        {
            BackColor = palette.WindowBg;
            ForeColor = palette.TextPrimary;

            if (_dispatchPanel != null)
            {
                _dispatchPanel.BackColor = palette.Layer1;
            }

            if (_platformTabs != null)
            {
                foreach (TabPage page in _platformTabs.TabPages)
                {
                    page.BackColor = palette.WindowBg;
                    page.ForeColor = palette.TextPrimary;
                }
            }

            foreach (Label lbl in _allLabels)
            {
                lbl.ForeColor = lbl == _noValidChannelHint || lbl == _configStatusLabel
                    ? palette.TextSecondary
                    : palette.TextPrimary;
            }

            foreach (CheckBox chk in _allChecks)
            {
                chk.ForeColor = palette.TextPrimary;
            }

            if (_cmdbFormatFlow != null)
            {
                _cmdbFormatFlow.BackColor = palette.Layer1;
            }
            foreach (MoonRadio radio in _allRadios)
            {
                radio.ApplyTheme(palette);
            }

            foreach (TextBox tb in _allInputs)
            {
                tb.BackColor = palette.InputFill;
                tb.ForeColor = palette.TextPrimary;
            }

            if (_statusLogBox != null)
            {
                _statusLogBox.BackColor = palette.ControlFill;
                _statusLogBox.ForeColor = palette.TextSecondary;
            }

            foreach (FluentButton btn in _allButtons)
            {
                btn.ApplyTheme(palette);
            }

            if (_assetPanel != null)
            {
                _assetPanel.ApplyTheme(palette);
            }

            if (_deliveryList != null)
            {
                _deliveryList.BackColor = palette.Layer1;
                _deliveryList.ForeColor = palette.TextPrimary;
                _deliveryList.Invalidate();
            }

            // Badges carry semantic colors; refresh them after the generic
            // label pass above so theme switches keep CONFIGURED/INVALID/
            // MISSING readable in both themes.
            if (_config != null && _teamsBadgeLbl != null)
            {
                RefreshValidationAndDeliveryVisibility();
            }

            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _retryTimer.Stop();
                _retryTimer.Dispose();
                _toolTip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
