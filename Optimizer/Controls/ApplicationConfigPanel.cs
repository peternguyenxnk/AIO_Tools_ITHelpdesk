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
        FluentButton _testTeamsBtn;

        // 2. Slack
        CheckBox _slackEnabledChk;
        TextBox _slackWebhookBox;
        TextBox _slackBotTokenBox;
        TextBox _slackChannelIdBox;
        Label _slackValidationLbl;
        FluentButton _testSlackBtn;

        // 3. Discord
        CheckBox _discordEnabledChk;
        TextBox _discordBotTokenBox;
        TextBox _discordChannelIdBox;
        Label _discordValidationLbl;
        FluentButton _testDiscordBtn;

        // 4. Telegram
        CheckBox _telegramEnabledChk;
        TextBox _telegramBotTokenBox;
        TextBox _telegramChatIdBox;
        Label _telegramValidationLbl;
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
        FluentButton _testEmailBtn;

        readonly List<Label> _allLabels = new List<Label>();
        readonly List<TextBox> _allInputs = new List<TextBox>();
        readonly List<TextBox> _secretInputs = new List<TextBox>();
        readonly List<CheckBox> _allChecks = new List<CheckBox>();
        readonly List<FluentButton> _allButtons = new List<FluentButton>();

        public ApplicationConfigPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;

            BuildUi();
            ReloadFromConfigJs(false);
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
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(52))); 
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
                WrapContents = false,
                Padding = new Padding(0, Draw.SI(4), 0, 0)
            };

            _saveBtn = MakeButton("Save config.js", ButtonKind.Primary, 130, () => SaveToConfigJs());
            _reloadBtn = MakeButton("Reload config.js", ButtonKind.Standard, 130, () => ReloadFromConfigJs(true));
            _exportHtmlBtn = MakeButton("Export & View HTML", ButtonKind.Standard, 155, () => ExportAndPreviewReport());
            _sendSelectedBtn = MakeButton("Send Audit Report", ButtonKind.Primary, 155, () => SendToSelectedChannelsAsync());

            _revealSecretsChk = MakeCheck("Show tokens/passwords", false);
            _revealSecretsChk.Margin = new Padding(Draw.SI(12), Draw.SI(8), 0, 0);
            _revealSecretsChk.CheckedChanged += (s, e) => UpdateSecretMasking();

            actionFlow.Controls.AddRange(new Control[]
            {
                _saveBtn, _reloadBtn, _exportHtmlBtn, _sendSelectedBtn, _revealSecretsChk
            });
            grid.Controls.Add(actionFlow, 0, 3);
            grid.SetColumnSpan(actionFlow, 4);
        }

        TabPage BuildTeamsTab()
        {
            TabPage tab = new TabPage("\u25A6  MS Teams") { UseVisualStyleBackColor = true, Padding = new Padding(Draw.SI(14)) };
            TableLayoutPanel g = CreateFormGrid(4);

            _teamsEnabledChk = MakeCheck("Enable Microsoft Teams Webhook Reporting", false);
            _teamsEnabledChk.CheckedChanged += (s, e) => OnEditorChanged();
            _teamsWebhookBox = MakeInput(true);
            _teamsWebhookBox.TextChanged += (s, e) => OnEditorChanged();
            _teamsValidationLbl = MakeLabel("", false);
            _testTeamsBtn = MakeButton("Test MS Teams Delivery", ButtonKind.Standard, 190, () => RunSingleTestAsync("msteams"));

            AddFormRow(g, 0, "Status:", _teamsEnabledChk);
            AddFormRow(g, 1, "Webhook URL (HTTPS):", _teamsWebhookBox);
            AddFormRow(g, 2, "Validation:", _teamsValidationLbl);
            AddFormRow(g, 3, "Action:", _testTeamsBtn);

            tab.Controls.Add(g);
            return tab;
        }

        TabPage BuildSlackTab()
        {
            TabPage tab = new TabPage("#  Slack") { UseVisualStyleBackColor = true, Padding = new Padding(Draw.SI(14)) };
            TableLayoutPanel g = CreateFormGrid(6);

            _slackEnabledChk = MakeCheck("Enable Slack Reporting (Webhook and/or Bot File Upload)", false);
            _slackEnabledChk.CheckedChanged += (s, e) => OnEditorChanged();
            _slackWebhookBox = MakeInput(true);
            _slackWebhookBox.TextChanged += (s, e) => OnEditorChanged();
            _slackBotTokenBox = MakeInput(true);
            _slackBotTokenBox.TextChanged += (s, e) => OnEditorChanged();
            _slackChannelIdBox = MakeInput(false);
            _slackChannelIdBox.TextChanged += (s, e) => OnEditorChanged();
            _slackValidationLbl = MakeLabel("", false);
            _testSlackBtn = MakeButton("Test Slack Delivery", ButtonKind.Standard, 190, () => RunSingleTestAsync("slack"));

            AddFormRow(g, 0, "Status:", _slackEnabledChk);
            AddFormRow(g, 1, "Webhook URL (optional):", _slackWebhookBox);
            AddFormRow(g, 2, "Bot Token (xoxb-...):", _slackBotTokenBox);
            AddFormRow(g, 3, "Channel ID (e.g. C012345):", _slackChannelIdBox);
            AddFormRow(g, 4, "Validation:", _slackValidationLbl);
            AddFormRow(g, 5, "Action:", _testSlackBtn);

            tab.Controls.Add(g);
            return tab;
        }

        TabPage BuildDiscordTab()
        {
            TabPage tab = new TabPage("\u25C6  Discord") { UseVisualStyleBackColor = true, Padding = new Padding(Draw.SI(14)) };
            TableLayoutPanel g = CreateFormGrid(5);

            _discordEnabledChk = MakeCheck("Enable Discord Bot HTML Report Upload", false);
            _discordEnabledChk.CheckedChanged += (s, e) => OnEditorChanged();
            _discordBotTokenBox = MakeInput(true);
            _discordBotTokenBox.TextChanged += (s, e) => OnEditorChanged();
            _discordChannelIdBox = MakeInput(false);
            _discordChannelIdBox.TextChanged += (s, e) => OnEditorChanged();
            _discordValidationLbl = MakeLabel("", false);
            _testDiscordBtn = MakeButton("Test Discord Bot", ButtonKind.Standard, 190, () => RunSingleTestAsync("discord"));

            AddFormRow(g, 0, "Status:", _discordEnabledChk);
            AddFormRow(g, 1, "Bot Token", _discordBotTokenBox);
            AddFormRow(g, 2, "Channel ID (15-22 digits):", _discordChannelIdBox);
            AddFormRow(g, 3, "Validation:", _discordValidationLbl);
            AddFormRow(g, 4, "Action:", _testDiscordBtn);

            tab.Controls.Add(g);
            return tab;
        }

        TabPage BuildTelegramTab()
        {
            TabPage tab = new TabPage("\u2708  Telegram") { UseVisualStyleBackColor = true, Padding = new Padding(Draw.SI(14)) };
            TableLayoutPanel g = CreateFormGrid(5);

            _telegramEnabledChk = MakeCheck("Enable Telegram Bot HTML Report Upload (sendDocument)", false);
            _telegramEnabledChk.CheckedChanged += (s, e) => OnEditorChanged();
            _telegramBotTokenBox = MakeInput(true);
            _telegramBotTokenBox.TextChanged += (s, e) => OnEditorChanged();
            _telegramChatIdBox = MakeInput(false);
            _telegramChatIdBox.TextChanged += (s, e) => OnEditorChanged();
            _telegramValidationLbl = MakeLabel("", false);
            _testTelegramBtn = MakeButton("Test Telegram Bot", ButtonKind.Standard, 190, () => RunSingleTestAsync("telegram"));

            AddFormRow(g, 0, "Status:", _telegramEnabledChk);
            AddFormRow(g, 1, "Bot Token (<id>:<secret>):", _telegramBotTokenBox);
            AddFormRow(g, 2, "Chat ID (-100... or @chan):", _telegramChatIdBox);
            AddFormRow(g, 3, "Validation:", _telegramValidationLbl);
            AddFormRow(g, 4, "Action:", _testTelegramBtn);

            tab.Controls.Add(g);
            return tab;
        }

        TabPage BuildEmailTab()
        {
            TabPage tab = new TabPage("\u2709  Email (SMTP)")  { UseVisualStyleBackColor = true, Padding = new Padding(Draw.SI(14)), AutoScroll = true };
            TableLayoutPanel g = CreateFormGrid(9);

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
            _testEmailBtn = MakeButton("Test Email Delivery", ButtonKind.Standard, 190, () => RunSingleTestAsync("email"));

            AddFormRow(g, 0, "Status:", _emailEnabledChk);
            AddFormRow(g, 1, "SMTP Host & Port:", hostPortFlow);
            AddFormRow(g, 2, "SMTP Username:", _emailUserBox);
            AddFormRow(g, 3, "SMTP Password", _emailPassBox);
            AddFormRow(g, 4, "From Email:", _emailFromBox);
            AddFormRow(g, 5, "To Emails (, or ;):", _emailToBox);
            AddFormRow(g, 6, "Reply-To Application:", _emailReplyToBox);
            AddFormRow(g, 7, "Validation:", _emailValidationLbl);
            AddFormRow(g, 8, "Action:", _testEmailBtn);

            tab.Controls.Add(g);
            return tab;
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
                g.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(42)));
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

        FluentButton MakeButton(string text, ButtonKind kind, int width, Action onClick)
        {
            FluentButton btn = new FluentButton
            {
                Text = text,
                Kind = kind,
                Width = Draw.SI(width + 18),
                Height = Draw.SI(36),
                Font = Typography.Get(10f, Typography.Weight.Semibold),
                Margin = new Padding(0, 0, Draw.SI(8), 0)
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

            _teamsValidationLbl.Text = rTeams;
            _slackValidationLbl.Text = rSlack;
            _discordValidationLbl.Text = rDiscord;
            _telegramValidationLbl.Text = rTelegram;
            _emailValidationLbl.Text = rEmail;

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

        void SaveToConfigJs()
        {
            try
            {
                SyncUiToModel();
                if (string.IsNullOrWhiteSpace(_configPath))
                {
                    _configPath = ConfigJsHelper.ResolveConfigJsPath();
                }
                ConfigJsHelper.Save(_config, _configPath);
                _configStatusLabel.Text = "Saved: " + Path.GetFileName(_configPath);
                RefreshValidationAndDeliveryVisibility();
                AppendLog("[OK] Saved configuration to " + _configPath);
                FluentMessageBox.Show(this, "Saved channel configuration to:\n" + _configPath, "Application Config", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                AppendLog("[ERROR] Save config.js failed: " + ex.Message);
                FluentMessageBox.Show(this, "Failed to save config.js:\n" + ex.Message, "Application Config", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void ExportAndPreviewReport()
        {
            try
            {
                SyncUiToModel();
                GeneratedAuditReport report = AuditReportGenerator.BuildAndSave(_config, _operatorNoteBox.Text);
                AppendLog("[OK] Generated ISO 27001 HTML report: " + report.FilePath + " (SHA-256: " + report.Sha256Digest.Substring(0, 16) + "...)");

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
        }

        async void RunSingleTestAsync(string channelKey)
        {
            SyncUiToModel();
            RefreshValidationAndDeliveryVisibility();

            SetBusy(true);
            try
            {
                GeneratedAuditReport report = AuditReportGenerator.BuildAndSave(_config, "[Channel Test] " + _operatorNoteBox.Text);
                ChannelDeliveryResult res = null;

                switch (channelKey)
                {
                    case "msteams":
                        res = await ReportDeliveryService.SendTeamsAsync(_config.Channels.MsTeams, report);
                        break;
                    case "slack":
                        res = await ReportDeliveryService.SendSlackAsync(_config.Channels.Slack, report);
                        break;
                    case "discord":
                        res = await ReportDeliveryService.SendDiscordAsync(_config.Channels.Discord, report);
                        break;
                    case "telegram":
                        res = await ReportDeliveryService.SendTelegramAsync(_config.Channels.Telegram, report);
                        break;
                    case "email":
                        res = await ReportDeliveryService.SendEmailAsync(_config.Channels.Email, _config, report);
                        break;
                    default:
                        return;
                }

                AppendLog((res.Success ? "[OK] " : "[FAIL] ") + res.ChannelName + ": " + res.Message);
                FluentMessageBox.Show(this, res.ChannelName + ": " + res.Message,
                    res.Success ? "Channel Test Passed" : "Channel Test Failed",
                    MessageBoxButtons.OK, res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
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

            List<Func<GeneratedAuditReport, Task<ChannelDeliveryResult>>> tasks = new List<Func<GeneratedAuditReport, Task<ChannelDeliveryResult>>>();
            if (_sendTeamsChk.Visible && _sendTeamsChk.Checked)
                tasks.Add(r => ReportDeliveryService.SendTeamsAsync(_config.Channels.MsTeams, r));
            if (_sendSlackChk.Visible && _sendSlackChk.Checked)
                tasks.Add(r => ReportDeliveryService.SendSlackAsync(_config.Channels.Slack, r));
            if (_sendDiscordChk.Visible && _sendDiscordChk.Checked)
                tasks.Add(r => ReportDeliveryService.SendDiscordAsync(_config.Channels.Discord, r));
            if (_sendTelegramChk.Visible && _sendTelegramChk.Checked)
                tasks.Add(r => ReportDeliveryService.SendTelegramAsync(_config.Channels.Telegram, r));
            if (_sendEmailChk.Visible && _sendEmailChk.Checked)
                tasks.Add(r => ReportDeliveryService.SendEmailAsync(_config.Channels.Email, _config, r));

            if (tasks.Count == 0)
            {
                FluentMessageBox.Show(this, "Select at least one active delivery channel.", "Send Audit Report", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            SetBusy(true);
            try
            {
                GeneratedAuditReport report = AuditReportGenerator.BuildAndSave(_config, _operatorNoteBox.Text);
                AppendLog("[OK] Built audit artifact " + report.ReportId + " -> " + Path.GetFileName(report.FilePath));

                int okCount = 0;
                List<string> lines = new List<string>();
                foreach (Func<GeneratedAuditReport, Task<ChannelDeliveryResult>> job in tasks)
                {
                    ChannelDeliveryResult res = await job(report);
                    if (res.Success) okCount++;
                    string line = (res.Success ? "[OK] " : "[FAIL] ") + res.ChannelName + ": " + res.Message;
                    lines.Add(line);
                    AppendLog(line);
                }

                FluentMessageBox.Show(this,
                    "Report: " + report.ReportId + "\nLocal HTML: " + report.FilePath + "\n\n" + string.Join("\n", lines),
                    string.Format(CultureInfo.InvariantCulture, "Audit Delivery ({0}/{1} succeeded)", okCount, tasks.Count),
                    MessageBoxButtons.OK,
                    okCount == tasks.Count ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            finally
            {
                SetBusy(false);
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

            Invalidate();
        }
    }
}
