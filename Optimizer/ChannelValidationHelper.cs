using System;
using System.Text.RegularExpressions;

namespace Optimizer {
    /// <summary>
    /// Per-channel format validation for Report &amp; Dispatch (Batch B, item 4).
    ///
    /// Validate NEVER sends anything and NEVER returns secret values: details only
    /// say whether a secret is set (masked) and whether its shape looks right.
    /// The shape rules mirror the existing IsValid() checks in ReportAppConfig.cs
    /// (the same rules the send path already enforced), except that "enabled" is
    /// reported separately so a correctly filled but disabled channel still shows
    /// CONFIGURED instead of looking broken.
    /// </summary>
    internal enum ChannelConfigStatus {
        Missing,
        Invalid,
        Configured
    }

    internal sealed class ChannelValidationResult {
        public string ChannelKey { get; set; }
        public string ChannelName { get; set; }
        public ChannelConfigStatus Status { get; set; }
        public bool Enabled { get; set; }
        public string Detail { get; set; }

        public string BadgeText
        {
            get
            {
                if (Status == ChannelConfigStatus.Configured)
                    return Enabled ? "CONFIGURED" : "CONFIGURED (DISABLED)";
                if (Status == ChannelConfigStatus.Invalid) return "INVALID";
                return "MISSING";
            }
        }
    }

    internal static class ChannelValidationHelper {
        internal static ChannelValidationResult Validate(string channelKey, ReportAppConfig config)
        {
            if (config == null) config = new ReportAppConfig();
            config.EnsureDefaults();

            switch ((channelKey ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "msteams": return ValidateTeams(config.Channels.MsTeams);
                case "slack": return ValidateSlack(config.Channels.Slack);
                case "discord": return ValidateDiscord(config.Channels.Discord);
                case "telegram": return ValidateTelegram(config.Channels.Telegram);
                case "email": return ValidateEmail(config.Channels.Email);
                default:
                    return Make(channelKey, channelKey, ChannelConfigStatus.Invalid, false,
                        "Unknown channel key.");
            }
        }

        static ChannelValidationResult ValidateTeams(TeamsChannelConfig cfg)
        {
            if (string.IsNullOrWhiteSpace(cfg.WebhookUrl))
                return Make("msteams", "MS Teams", ChannelConfigStatus.Missing, cfg.Enabled,
                    "No webhook URL yet. Paste the Teams incoming-webhook HTTPS URL (it stays masked).");
            string shape = WebhookShapeProblem(cfg.WebhookUrl);
            if (shape != null)
                return Make("msteams", "MS Teams", ChannelConfigStatus.Invalid, cfg.Enabled, shape);
            return Make("msteams", "MS Teams", ChannelConfigStatus.Configured, cfg.Enabled,
                "Webhook URL set (masked), HTTPS shape OK." + DisabledNote(cfg.Enabled));
        }

        static ChannelValidationResult ValidateSlack(SlackChannelConfig cfg)
        {
            bool hasHook = !string.IsNullOrWhiteSpace(cfg.WebhookUrl);
            bool hasToken = !string.IsNullOrWhiteSpace(cfg.BotToken);
            bool hasChannel = !string.IsNullOrWhiteSpace(cfg.ChannelId);
            if (!hasHook && !hasToken && !hasChannel)
                return Make("slack", "Slack", ChannelConfigStatus.Missing, cfg.Enabled,
                    "Nothing set yet. Add a webhook URL, or a bot token (xoxb-...) plus channel ID.");
            if (hasHook)
            {
                string shape = WebhookShapeProblem(cfg.WebhookUrl);
                if (shape != null)
                    return Make("slack", "Slack", ChannelConfigStatus.Invalid, cfg.Enabled, shape);
            }
            if (hasToken || hasChannel)
            {
                if (!hasToken || !cfg.BotToken.Trim().StartsWith("xox", StringComparison.OrdinalIgnoreCase))
                    return Make("slack", "Slack", ChannelConfigStatus.Invalid, cfg.Enabled,
                        "Bot token is missing or does not start with xox (expected xoxb-...). Value stays masked.");
                if (!hasChannel)
                    return Make("slack", "Slack", ChannelConfigStatus.Invalid, cfg.Enabled,
                        "Bot token is set (masked) but the channel ID is missing.");
            }
            string mode = hasHook && hasToken ? "Webhook + Bot upload"
                : hasToken ? "Bot upload" : "Webhook summary";
            return Make("slack", "Slack", ChannelConfigStatus.Configured, cfg.Enabled,
                "Configured (" + mode + "); secrets set and masked." + DisabledNote(cfg.Enabled));
        }

        static ChannelValidationResult ValidateDiscord(DiscordChannelConfig cfg)
        {
            bool hasToken = !string.IsNullOrWhiteSpace(cfg.BotToken);
            bool hasChannel = !string.IsNullOrWhiteSpace(cfg.ChannelId);
            if (!hasToken && !hasChannel)
                return Make("discord", "Discord", ChannelConfigStatus.Missing, cfg.Enabled,
                    "Nothing set yet. Add the bot token and the numeric channel ID.");
            if (!hasToken || cfg.BotToken.Trim().Length < 20)
                return Make("discord", "Discord", ChannelConfigStatus.Invalid, cfg.Enabled,
                    "Bot token is missing or too short to be a Discord bot token. Value stays masked.");
            if (!Regex.IsMatch((cfg.ChannelId ?? string.Empty).Trim(), @"^\d{15,22}$"))
                return Make("discord", "Discord", ChannelConfigStatus.Invalid, cfg.Enabled,
                    "Channel ID must be a 15-22 digit snowflake ID (right-click channel, Copy Channel ID).");
            return Make("discord", "Discord", ChannelConfigStatus.Configured, cfg.Enabled,
                "Bot token set (masked), channel ID shape OK." + DisabledNote(cfg.Enabled));
        }

        static ChannelValidationResult ValidateTelegram(TelegramChannelConfig cfg)
        {
            bool hasToken = !string.IsNullOrWhiteSpace(cfg.BotToken);
            bool hasChat = !string.IsNullOrWhiteSpace(cfg.ChatId);
            if (!hasToken && !hasChat)
                return Make("telegram", "Telegram", ChannelConfigStatus.Missing, cfg.Enabled,
                    "Nothing set yet. Add the BotFather token and the chat ID.");
            if (!Regex.IsMatch((cfg.BotToken ?? string.Empty).Trim(), @"^\d{5,15}:[A-Za-z0-9_-]{20,}$"))
                return Make("telegram", "Telegram", ChannelConfigStatus.Invalid, cfg.Enabled,
                    "Bot token must look like <bot_id>:<secret> from BotFather. Value stays masked.");
            if (!IsValidTelegramChatId(cfg.ChatId))
                return Make("telegram", "Telegram", ChannelConfigStatus.Invalid, cfg.Enabled,
                    "Chat ID must be numeric (e.g. -100123456789) or a public @channel name.");
            return Make("telegram", "Telegram", ChannelConfigStatus.Configured, cfg.Enabled,
                "Bot token set (masked), chat ID shape OK." + DisabledNote(cfg.Enabled));
        }

        static ChannelValidationResult ValidateEmail(EmailChannelConfig cfg)
        {
            bool any = !string.IsNullOrWhiteSpace(cfg.SmtpHost) ||
                       !string.IsNullOrWhiteSpace(cfg.FromAddress) ||
                       !string.IsNullOrWhiteSpace(cfg.ToAddresses) ||
                       !string.IsNullOrWhiteSpace(cfg.Username);
            if (!any)
                return Make("email", "Email (SMTP)", ChannelConfigStatus.Missing, cfg.Enabled,
                    "Nothing set yet. Add SMTP host/port, From and at least one To address.");
            string host = (cfg.SmtpHost ?? string.Empty).Trim();
            if (host.Length == 0 || host.IndexOf(' ') >= 0 ||
                (host.IndexOf('.') < 0 && !string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)))
                return Make("email", "Email (SMTP)", ChannelConfigStatus.Invalid, cfg.Enabled,
                    "SMTP host must be a host name like smtp.example.org (no spaces).");
            if (cfg.SmtpPort < 1 || cfg.SmtpPort > 65535)
                return Make("email", "Email (SMTP)", ChannelConfigStatus.Invalid, cfg.Enabled,
                    "SMTP port must be between 1 and 65535 (587 is the usual submission port).");
            if (!ConfigJsHelper.IsValidEmail(cfg.FromAddress))
                return Make("email", "Email (SMTP)", ChannelConfigStatus.Invalid, cfg.Enabled,
                    "From must be a valid email address.");
            System.Collections.Generic.List<string> recipients = cfg.GetParsedRecipients();
            if (recipients.Count == 0)
                return Make("email", "Email (SMTP)", ChannelConfigStatus.Invalid, cfg.Enabled,
                    "Add at least one recipient (To) email address.");
            foreach (string rcpt in recipients)
            {
                if (!ConfigJsHelper.IsValidEmail(rcpt))
                    return Make("email", "Email (SMTP)", ChannelConfigStatus.Invalid, cfg.Enabled,
                        "One recipient address is not a valid email format.");
            }
            if (!string.IsNullOrWhiteSpace(cfg.ReplyToAddress) && !ConfigJsHelper.IsValidEmail(cfg.ReplyToAddress))
                return Make("email", "Email (SMTP)", ChannelConfigStatus.Invalid, cfg.Enabled,
                    "Reply-To is not a valid email format.");
            string note = string.Empty;
            if (!string.IsNullOrWhiteSpace(cfg.Username) && string.IsNullOrEmpty(cfg.Password))
                note = " Warning: username is set but password is empty (masked field).";
            return Make("email", "Email (SMTP)", ChannelConfigStatus.Configured, cfg.Enabled,
                "SMTP shape OK, " + recipients.Count + " recipient(s), password " +
                (string.IsNullOrEmpty(cfg.Password) ? "not set." : "set (masked).") + note + DisabledNote(cfg.Enabled));
        }

        internal static bool IsValidTelegramChatId(string chatId)
        {
            string id = (chatId ?? string.Empty).Trim();
            if (id.Length == 0) return false;
            if (Regex.IsMatch(id, @"^-?\d{5,20}$")) return true;
            return Regex.IsMatch(id, @"^@[A-Za-z0-9_]{5,32}$");
        }

        // Generic webhook shape only: absolute HTTPS URL with a host and a
        // non-root path. No vendor host allow-list is invented here.
        static string WebhookShapeProblem(string url)
        {
            if (!ConfigJsHelper.IsValidHttpsUrl(url))
                return "Webhook URL must be a valid HTTPS URL. Value stays masked.";
            Uri parsed = null;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out parsed) || parsed == null)
                return "Webhook URL could not be parsed. Value stays masked.";
            if (string.IsNullOrWhiteSpace(parsed.AbsolutePath) || parsed.AbsolutePath == "/")
                return "Webhook URL looks incomplete (no path after the host). Copy the full URL. Value stays masked.";
            return null;
        }

        static string DisabledNote(bool enabled)
        {
            return enabled ? string.Empty : " Channel is disabled: tick Enable before sending.";
        }

        static ChannelValidationResult Make(string key, string name, ChannelConfigStatus status, bool enabled, string detail)
        {
            return new ChannelValidationResult
            {
                ChannelKey = key ?? string.Empty,
                ChannelName = name ?? string.Empty,
                Status = status,
                Enabled = enabled,
                Detail = detail ?? string.Empty
            };
        }
    }
}
