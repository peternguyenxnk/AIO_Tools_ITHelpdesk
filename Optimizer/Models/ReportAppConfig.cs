using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Mail;
using System.Text;
using System.Text.RegularExpressions;

namespace Optimizer {
    [Serializable]
    public sealed class ReportAppConfig {
        [JsonProperty("organization")]
        public string Organization { get; set; } = "MyLabs InfraOps";

        [JsonProperty("auditorReplyEmail")]
        public string AuditorReplyEmail { get; set; } = string.Empty;

        [JsonProperty("reportOutputFolder")]
        public string ReportOutputFolder { get; set; } = string.Empty;

        [JsonProperty("channels")]
        public ReportChannelsConfig Channels { get; set; } = new ReportChannelsConfig();

        public void EnsureDefaults()
        {
            if (Organization == null) Organization = "MyLabs InfraOps";
            if (AuditorReplyEmail == null) AuditorReplyEmail = string.Empty;
            if (ReportOutputFolder == null) ReportOutputFolder = string.Empty;
            if (Channels == null) Channels = new ReportChannelsConfig();
            if (Channels.MsTeams == null) Channels.MsTeams = new TeamsChannelConfig();
            if (Channels.Slack == null) Channels.Slack = new SlackChannelConfig();
            if (Channels.Discord == null) Channels.Discord = new DiscordChannelConfig();
            if (Channels.Telegram == null) Channels.Telegram = new TelegramChannelConfig();
            if (Channels.Email == null) Channels.Email = new EmailChannelConfig();
        }
    }

    [Serializable]
    public sealed class ReportChannelsConfig {
        [JsonProperty("msteams")]
        public TeamsChannelConfig MsTeams { get; set; } = new TeamsChannelConfig();

        [JsonProperty("slack")]
        public SlackChannelConfig Slack { get; set; } = new SlackChannelConfig();

        [JsonProperty("discord")]
        public DiscordChannelConfig Discord { get; set; } = new DiscordChannelConfig();

        [JsonProperty("telegram")]
        public TelegramChannelConfig Telegram { get; set; } = new TelegramChannelConfig();

        [JsonProperty("email")]
        public EmailChannelConfig Email { get; set; } = new EmailChannelConfig();
    }

    [Serializable]
    public sealed class TeamsChannelConfig {
        [JsonProperty("enabled")]
        public bool Enabled { get; set; }

        [JsonProperty("webhookUrl")]
        public string WebhookUrl { get; set; } = string.Empty;

        public bool IsValid(out string reason)
        {
            if (!Enabled)
            {
                reason = "Channel disabled.";
                return false;
            }
            if (!ConfigJsHelper.IsValidHttpsUrl(WebhookUrl))
            {
                reason = "Valid HTTPS Webhook URL is required.";
                return false;
            }
            reason = "Configured & active (Webhook).";
            return true;
        }
    }

    [Serializable]
    public sealed class SlackChannelConfig {
        [JsonProperty("enabled")]
        public bool Enabled { get; set; }

        [JsonProperty("webhookUrl")]
        public string WebhookUrl { get; set; } = string.Empty;

        [JsonProperty("botToken")]
        public string BotToken { get; set; } = string.Empty;

        [JsonProperty("channelId")]
        public string ChannelId { get; set; } = string.Empty;

        public bool HasValidBotConfig()
        {
            return !string.IsNullOrWhiteSpace(BotToken) &&
                   BotToken.Trim().StartsWith("xox", StringComparison.OrdinalIgnoreCase) &&
                   !string.IsNullOrWhiteSpace(ChannelId);
        }

        public bool HasValidWebhookConfig()
        {
            return ConfigJsHelper.IsValidHttpsUrl(WebhookUrl);
        }

        public bool IsValid(out string reason)
        {
            if (!Enabled)
            {
                reason = "Channel disabled.";
                return false;
            }
            bool hasBot = HasValidBotConfig();
            bool hasHook = HasValidWebhookConfig();

            if (!string.IsNullOrWhiteSpace(WebhookUrl) && !hasHook)
            {
                reason = "Slack Webhook URL must be a valid HTTPS URL.";
                return false;
            }
            if ((!string.IsNullOrWhiteSpace(BotToken) || !string.IsNullOrWhiteSpace(ChannelId)) && !hasBot)
            {
                reason = "Slack Bot mode requires a valid Bot Token (xoxb-...) and Channel ID.";
                return false;
            }
            if (!hasBot && !hasHook)
            {
                reason = "Provide an HTTPS Webhook URL and/or Bot Token + Channel ID.";
                return false;
            }

            if (hasBot && hasHook) reason = "Configured & active (Bot HTML upload + Webhook).";
            else if (hasBot) reason = "Configured & active (Bot HTML upload).";
            else reason = "Configured & active (Webhook summary).";
            return true;
        }
    }

    [Serializable]
    public sealed class DiscordChannelConfig {
        [JsonProperty("enabled")]
        public bool Enabled { get; set; }

        [JsonProperty("botToken")]
        public string BotToken { get; set; } = string.Empty;

        [JsonProperty("channelId")]
        public string ChannelId { get; set; } = string.Empty;

        public bool IsValid(out string reason)
        {
            if (!Enabled)
            {
                reason = "Channel disabled.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(BotToken) || BotToken.Trim().Length < 20)
            {
                reason = "Valid Discord Bot Token is required.";
                return false;
            }
            string cid = (ChannelId ?? string.Empty).Trim();
            if (!Regex.IsMatch(cid, @"^\d{15,22}$"))
            {
                reason = "Discord Channel ID must be a 15-22 digit snowflake ID.";
                return false;
            }
            reason = "Configured & active (Bot HTML upload).";
            return true;
        }
    }

    [Serializable]
    public sealed class TelegramChannelConfig {
        [JsonProperty("enabled")]
        public bool Enabled { get; set; }

        [JsonProperty("botToken")]
        public string BotToken { get; set; } = string.Empty;

        [JsonProperty("chatId")]
        public string ChatId { get; set; } = string.Empty;

        public bool IsValid(out string reason)
        {
            if (!Enabled)
            {
                reason = "Channel disabled.";
                return false;
            }
            string token = (BotToken ?? string.Empty).Trim();
            if (!Regex.IsMatch(token, @"^\d{5,15}:[A-Za-z0-9_-]{20,}$"))
            {
                reason = "Telegram Bot Token must match <bot_id>:<secret> format.";
                return false;
            }
            if (!ChannelValidationHelper.IsValidTelegramChatId(ChatId))
            {
                reason = "Telegram Chat ID must be numeric (e.g. -100123456789) or a public @channel name.";
                return false;
            }
            reason = "Configured & active (Bot HTML upload).";
            return true;
        }
    }

    [Serializable]
    public sealed class EmailChannelConfig {
        [JsonProperty("enabled")]
        public bool Enabled { get; set; }

        [JsonProperty("smtpHost")]
        public string SmtpHost { get; set; } = string.Empty;

        [JsonProperty("smtpPort")]
        public int SmtpPort { get; set; } = 587;

        [JsonProperty("enableSsl")]
        public bool EnableSsl { get; set; } = true;

        [JsonProperty("username")]
        public string Username { get; set; } = string.Empty;

        [JsonProperty("password")]
        public string Password { get; set; } = string.Empty;

        [JsonProperty("fromAddress")]
        public string FromAddress { get; set; } = string.Empty;

        [JsonProperty("toAddresses")]
        public string ToAddresses { get; set; } = string.Empty;

        [JsonProperty("replyToAddress")]
        public string ReplyToAddress { get; set; } = string.Empty;

        public List<string> GetParsedRecipients()
        {
            List<string> list = new List<string>();
            if (string.IsNullOrWhiteSpace(ToAddresses)) return list;

            string[] parts = ToAddresses.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in parts)
            {
                string trimmed = raw.Trim();
                if (trimmed.Length > 0) list.Add(trimmed);
            }
            return list;
        }

        public bool IsValid(out string reason)
        {
            if (!Enabled)
            {
                reason = "Channel disabled.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(SmtpHost))
            {
                reason = "SMTP Host is required.";
                return false;
            }
            if (SmtpPort < 1 || SmtpPort > 65535)
            {
                reason = "SMTP Port must be between 1 and 65535.";
                return false;
            }
            if (!ConfigJsHelper.IsValidEmail(FromAddress))
            {
                reason = "Valid From email address is required.";
                return false;
            }
            List<string> recipients = GetParsedRecipients();
            if (recipients.Count == 0)
            {
                reason = "At least one recipient (To) email address is required.";
                return false;
            }
            foreach (string rcpt in recipients)
            {
                if (!ConfigJsHelper.IsValidEmail(rcpt))
                {
                    reason = "Invalid recipient email address: " + rcpt;
                    return false;
                }
            }
            if (!string.IsNullOrWhiteSpace(ReplyToAddress) && !ConfigJsHelper.IsValidEmail(ReplyToAddress))
            {
                reason = "Reply-To address is not a valid email format.";
                return false;
            }
            reason = "Configured & active (SMTP HTML attachment).";
            return true;
        }
    }

    internal static class ConfigJsHelper {
        internal static string ResolveConfigJsPath()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory ?? Environment.CurrentDirectory;
            string localPath = Path.Combine(exeDir, "config.js");
            if (File.Exists(localPath)) return localPath;

            string corePath = Path.Combine(CoreHelper.CoreFolder, "config.js");
            if (File.Exists(corePath)) return corePath;

            return localPath;
        }

        internal static ReportAppConfig Load(out string loadedPath, out string loadWarning)
        {
            loadedPath = ResolveConfigJsPath();
            loadWarning = string.Empty;

            if (!File.Exists(loadedPath))
            {
                ReportAppConfig fresh = new ReportAppConfig();
                fresh.EnsureDefaults();
                string protectWarning = string.Empty;
                int applied = SecretProtectionHelper.ApplyToConfig(fresh, out protectWarning);
                loadWarning = !string.IsNullOrWhiteSpace(protectWarning)
                    ? protectWarning
                    : (applied > 0
                        ? "config.js not found yet, but " + applied + " DPAPI-protected secret(s) were loaded. Configure channels and click 'Save config.js'."
                        : "config.js not found yet. Configure channels below and click 'Save config.js'.");
                return fresh;
            }

            try
            {
                string raw = File.ReadAllText(loadedPath, Encoding.UTF8);
                string json = ExtractJsonObjectFromJs(raw);
                if (string.IsNullOrWhiteSpace(json))
                {
                    loadWarning = "config.js does not contain a valid JSON configuration object. " +
                        "Showing empty defaults; do NOT click Save until you fix or back up config.js, or the file will be overwritten.";
                    ReportAppConfig fallback = new ReportAppConfig();
                    fallback.EnsureDefaults();
                    string pw = string.Empty;
                    SecretProtectionHelper.ApplyToConfig(fallback, out pw);
                    if (!string.IsNullOrWhiteSpace(pw)) loadWarning += " " + pw;
                    return fallback;
                }

                ReportAppConfig parsed = JsonConvert.DeserializeObject<ReportAppConfig>(json);
                if (parsed == null) parsed = new ReportAppConfig();
                parsed.EnsureDefaults();

                // DPAPI (Batch B item 6): a legacy plaintext config.js still
                // loads as before, but protected secrets (when present) take
                // preference. Values are never logged.
                bool plaintextSecrets = SecretProtectionHelper.HasPlaintextSecrets(parsed);
                string protectWarning = string.Empty;
                int applied = SecretProtectionHelper.ApplyToConfig(parsed, out protectWarning);
                if (!string.IsNullOrWhiteSpace(protectWarning))
                {
                    loadWarning = protectWarning;
                }
                else if (applied > 0)
                {
                    loadWarning = "Loaded " + applied + " channel secret(s) from DPAPI protected storage (CurrentUser); config.js holds no plaintext secrets for them.";
                }
                else if (plaintextSecrets)
                {
                    loadWarning = "Plaintext channel secret(s) detected in config.js. Click 'Save config.js' to migrate them to DPAPI protected storage (they will be blanked in config.js).";
                }
                return parsed;
            }
            catch (Exception ex)
            {
                Logger.LogError("ConfigJsHelper.Load", "Failed to parse config.js (details redacted if sensitive).", ex.GetType().Name);
                loadWarning = "Syntax error in config.js: " + ex.Message +
                    " Showing empty defaults; do NOT click Save until you fix or back up config.js, or the file will be overwritten.";
                ReportAppConfig fallback = new ReportAppConfig();
                fallback.EnsureDefaults();
                string pw2 = string.Empty;
                SecretProtectionHelper.ApplyToConfig(fallback, out pw2);
                if (!string.IsNullOrWhiteSpace(pw2)) loadWarning += " " + pw2;
                return fallback;
            }
        }

        internal static void Save(ReportAppConfig config, string targetPath)
        {
            string status = string.Empty;
            SaveWithStatus(config, targetPath, out status);
        }

        /// <summary>
        /// Saves config.js with DPAPI migration (Batch B item 6): secret
        /// fields are encrypted to the per-user protected store first and
        /// blanked in config.js. If DPAPI protection fails, the previous
        /// plaintext behaviour is kept and the status says so — a failed
        /// migration must never lose a secret. Status never contains values.
        /// </summary>
        internal static void SaveWithStatus(ReportAppConfig config, string targetPath, out string status)
        {
            if (config == null) throw new ArgumentNullException("config");
            config.EnsureDefaults();
            status = string.Empty;

            int secretCount = SecretProtectionHelper.CollectSecrets(config).Count;
            if (secretCount == 0)
            {
                // No secrets to protect; also clear any stale protected values
                // so a removed token does not come back on next load.
                try { SecretProtectionHelper.ClearProtectedSecrets(); }
                catch (Exception ex)
                {
                    Logger.LogError("ConfigJsHelper.SaveWithStatus",
                        "Stale protected secrets could not be cleared.", ex.GetType().Name);
                }
                WriteConfigJs(config, targetPath,
                    "// Channel secrets are stored DPAPI-protected per Windows user; secret fields stay blank here.");
                status = "Saved config.js (no channel secrets set).";
                return;
            }

            try
            {
                int protectedCount = SecretProtectionHelper.ProtectAndStore(config);
                ReportAppConfig blanked = SecretProtectionHelper.CloneWithSecretsBlanked(config);
                WriteConfigJs(blanked, targetPath,
                    "// Channel secrets are DPAPI-protected per Windows user (see SECURITY.md); secret fields stay blank here.");
                status = "Saved config.js; " + protectedCount +
                         " secret(s) moved to DPAPI protected storage and blanked in config.js.";
            }
            catch (Exception ex)
            {
                Logger.LogError("ConfigJsHelper.SaveWithStatus",
                    "DPAPI protection failed; config.js kept in legacy plaintext form so no secret is lost.",
                    ex.GetType().Name);
                WriteConfigJs(config, targetPath,
                    "// WARNING: DPAPI protection failed on save; secrets remain plaintext here. Never commit this file.");
                status = "Saved config.js in legacy plaintext form because DPAPI protection failed (" +
                         ex.GetType().Name + "). No secret was lost; try Save again.";
            }
        }

        /// <summary>
        /// Explicit rollback: writes current values (including secrets) back
        /// to config.js in plaintext. The caller clears the protected store
        /// afterwards so the plaintext file is authoritative again.
        /// </summary>
        internal static void SavePlaintextForRollback(ReportAppConfig config, string targetPath)
        {
            if (config == null) throw new ArgumentNullException("config");
            config.EnsureDefaults();
            WriteConfigJs(config, targetPath,
                "// WARNING: plaintext secrets restored by explicit rollback. Never commit this file.");
        }

        static void WriteConfigJs(ReportAppConfig config, string targetPath, string headerNote)
        {
            string path = string.IsNullOrWhiteSpace(targetPath) ? ResolveConfigJsPath() : targetPath;
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string jsonBody = JsonConvert.SerializeObject(config, Formatting.Indented);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("// AIO_Tools_ITHelpdesk local channel configuration (excluded from Git via .gitignore)");
            sb.AppendLine(headerNote);
            sb.AppendLine("// Only channels with enabled=true and valid parameters appear in the Send Report UI.");
            sb.Append("module.exports = ");
            sb.Append(jsonBody);
            sb.AppendLine(";");

            string tempFile = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                byte[] utf8NoBom = new UTF8Encoding(false).GetBytes(sb.ToString());
                using (FileStream fs = new FileStream(tempFile, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    fs.Write(utf8NoBom, 0, utf8NoBom.Length);
                    fs.Flush(true);
                }

                if (File.Exists(path))
                {
                    File.Replace(tempFile, path, null);
                }
                else
                {
                    File.Move(tempFile, path);
                }
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }

        internal static string ExtractJsonObjectFromJs(string rawJs)
        {
            if (string.IsNullOrWhiteSpace(rawJs)) return string.Empty;

            StringBuilder stripped = new StringBuilder(rawJs.Length);
            bool inDouble = false;
            bool inSingle = false;
            bool escaped = false;
            int i = 0;

            while (i < rawJs.Length)
            {
                char c = rawJs[i];
                char next = (i + 1 < rawJs.Length) ? rawJs[i + 1] : '\0';

                if (inDouble || inSingle)
                {
                    stripped.Append(c);
                    if (escaped)
                    {
                        escaped = false;
                    }
                    else if (c == '\\')
                    {
                        escaped = true;
                    }
                    else if (inDouble && c == '"')
                    {
                        inDouble = false;
                    }
                    else if (inSingle && c == '\'')
                    {
                        inSingle = false;
                    }
                    i++;
                    continue;
                }

                if (c == '/' && next == '/')
                {
                    i += 2;
                    while (i < rawJs.Length && rawJs[i] != '\n') i++;
                    continue;
                }

                if (c == '/' && next == '*')
                {
                    i += 2;
                    while (i + 1 < rawJs.Length && !(rawJs[i] == '*' && rawJs[i + 1] == '/')) i++;
                    i += 2;
                    continue;
                }

                if (c == '"') inDouble = true;
                else if (c == '\'') inSingle = true;

                stripped.Append(c);
                i++;
            }

            string clean = stripped.ToString();
            int firstBrace = clean.IndexOf('{');
            int lastBrace = clean.LastIndexOf('}');
            if (firstBrace < 0 || lastBrace <= firstBrace) return string.Empty;

            return clean.Substring(firstBrace, lastBrace - firstBrace + 1);
        }

        internal static bool IsValidHttpsUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            Uri parsed = null;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out parsed)) return false;
            return string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
                   !string.IsNullOrWhiteSpace(parsed.Host);
        }

        internal static bool IsValidEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return false;
            try
            {
                MailAddress addr = new MailAddress(email.Trim());
                return string.Equals(addr.Address, email.Trim(), StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
    }
}
