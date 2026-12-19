using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using System.Threading.Tasks;

namespace Optimizer {
    internal sealed class ChannelDeliveryResult {
        public string ChannelName { get; set; }
        public bool Success { get; set; }
        public string Message { get; set; }
    }

    internal static class ReportDeliveryService {
        static readonly HttpClient _http = CreateHttpClient();

        static HttpClient CreateHttpClient()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch { }

            HttpClient client = new HttpClient();
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("AIO-Tools-ITHelpdesk-AuditReporter/1.0");
            return client;
        }

        internal static async Task<ChannelDeliveryResult> SendTeamsAsync(TeamsChannelConfig cfg, GeneratedAuditReport report)
        {
            string reason = "Invalid MS Teams configuration.";
            if (cfg == null || !cfg.IsValid(out reason))
            {
                return Fail("MS Teams", reason);
            }

            try
            {
                var card = new
                {
                    @type = "MessageCard",
                    @context = "https://schema.org/extensions",
                    themeColor = report.ExceptionsCount == 0 ? "22C55E" : "F59E0B",
                    summary = "ISO 27001 Endpoint Audit: " + report.HostName,
                    title = "ISO/IEC 27001 Endpoint Audit Report — " + report.ReportId,
                    sections = new[]
                    {
                        new
                        {
                            activityTitle = "Organization: " + report.Organization,
                            activitySubtitle = "UTC: " + report.GeneratedUtc.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture),
                            facts = new[]
                            {
                                new { name = "Endpoint Hostname", value = report.HostName },
                                new { name = "Operator", value = report.OperatorName },
                                new { name = "Operating System", value = report.OsSummary },
                                new { name = "Saved-option controls set (not live-probed)", value = report.ActiveControlsCount.ToString(CultureInfo.InvariantCulture) },
                                new { name = "Audit Exceptions / Warnings", value = report.ExceptionsCount.ToString(CultureInfo.InvariantCulture) },
                                new { name = "HTML Artifact Path", value = Path.GetFileName(report.FilePath) },
                                new { name = "SHA-256 Digest (canonical payload, not a signature)", value = report.Sha256Digest },
                                new { name = "Attachment", value = "None - summary card only; HTML stays at the local path above" }
                            },
                            markdown = true
                        }
                    }
                };

                string payload = JsonConvert.SerializeObject(card);
                using (StringContent content = new StringContent(payload, Encoding.UTF8, "application/json"))
                using (HttpResponseMessage resp = await _http.PostAsync(cfg.WebhookUrl.Trim(), content).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode)
                    {
                        return Fail("MS Teams", "HTTP " + (int)resp.StatusCode + " returned by Teams webhook.");
                    }
                }

                return Ok("MS Teams", "Audit SUMMARY card delivered via Teams webhook (summary only - the HTML report is not attached; Teams webhooks cannot attach files).");
            }
            catch (Exception ex)
            {
                Logger.LogError("ReportDeliveryService.SendTeamsAsync", "Teams webhook delivery failed (URL redacted).", ex.GetType().Name);
                return Fail("MS Teams", "Delivery error: " + RedactSecrets(ex.Message, cfg.WebhookUrl));
            }
        }

        internal static async Task<ChannelDeliveryResult> SendSlackAsync(SlackChannelConfig cfg, GeneratedAuditReport report)
        {
            string reason = "Invalid Slack configuration.";
            if (cfg == null || !cfg.IsValid(out reason))
            {
                return Fail("Slack", reason);
            }

            List<string> outcomes = new List<string>();
            try
            {
                if (cfg.HasValidBotConfig())
                {
                    byte[] fileBytes = Encoding.UTF8.GetBytes(report.HtmlContent);
                    string fileName = Path.GetFileName(report.FilePath);
                    string token = cfg.BotToken.Trim();

                    // Step 1: files.getUploadURLExternal
                    using (HttpRequestMessage req1 = new HttpRequestMessage(HttpMethod.Post, "https://slack.com/api/files.getUploadURLExternal"))
                    {
                        req1.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                        req1.Content = new FormUrlEncodedContent(new[]
                        {
                            new KeyValuePair<string, string>("filename", fileName),
                            new KeyValuePair<string, string>("length", fileBytes.Length.ToString(CultureInfo.InvariantCulture))
                        });

                        string uploadUrl = null;
                        string fileId = null;
                        using (HttpResponseMessage res1 = await _http.SendAsync(req1).ConfigureAwait(false))
                        {
                            string body1 = await res1.Content.ReadAsStringAsync().ConfigureAwait(false);
                            JObject j1 = JObject.Parse(body1);
                            if (j1["ok"] == null || !j1["ok"].Value<bool>())
                            {
                                string err = j1["error"] != null ? j1["error"].ToString() : "unknown_error";
                                return Fail("Slack", "Slack getUploadURLExternal failed: " + err);
                            }
                            uploadUrl = j1["upload_url"].ToString();
                            fileId = j1["file_id"].ToString();
                        }

                        // Step 2: Upload raw HTML bytes
                        using (ByteArrayContent bin = new ByteArrayContent(fileBytes))
                        {
                            bin.Headers.ContentType = new MediaTypeHeaderValue("text/html");
                            using (HttpResponseMessage res2 = await _http.PostAsync(uploadUrl, bin).ConfigureAwait(false))
                            {
                                if (!res2.IsSuccessStatusCode)
                                {
                                    return Fail("Slack", "Slack binary upload HTTP " + (int)res2.StatusCode);
                                }
                            }
                        }

                        // Step 3: files.completeUploadExternal
                        var completePayload = new
                        {
                            files = new[] { new { id = fileId, title = "ISO 27001 Audit " + report.ReportId } },
                            channel_id = cfg.ChannelId.Trim(),
                            initial_comment = report.PlainSummary
                        };
                        using (HttpRequestMessage req3 = new HttpRequestMessage(HttpMethod.Post, "https://slack.com/api/files.completeUploadExternal"))
                        {
                            req3.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                            req3.Content = new StringContent(JsonConvert.SerializeObject(completePayload), Encoding.UTF8, "application/json");
                            using (HttpResponseMessage res3 = await _http.SendAsync(req3).ConfigureAwait(false))
                            {
                                string body3 = await res3.Content.ReadAsStringAsync().ConfigureAwait(false);
                                JObject j3 = JObject.Parse(body3);
                                if (j3["ok"] == null || !j3["ok"].Value<bool>())
                                {
                                    string err3 = j3["error"] != null ? j3["error"].ToString() : "unknown_error";
                                    return Fail("Slack", "Slack completeUploadExternal failed: " + err3);
                                }
                            }
                        }
                    }
                    outcomes.Add("HTML report uploaded via Slack Bot");
                }

                if (cfg.HasValidWebhookConfig())
                {
                    string hookPayload = JsonConvert.SerializeObject(new { text = report.PlainSummary });
                    using (StringContent content = new StringContent(hookPayload, Encoding.UTF8, "application/json"))
                    using (HttpResponseMessage resp = await _http.PostAsync(cfg.WebhookUrl.Trim(), content).ConfigureAwait(false))
                    {
                        if (!resp.IsSuccessStatusCode)
                        {
                            if (outcomes.Count > 0)
                                return Ok("Slack", string.Join(" + ", outcomes) +
                                    ". Webhook summary failed (HTTP " + (int)resp.StatusCode +
                                    ") but the report was already delivered, so this is NOT queued for retry (a retry would duplicate the upload).");
                            return Fail("Slack", "Slack webhook returned HTTP " + (int)resp.StatusCode);
                        }
                    }
                    outcomes.Add("summary sent via Slack Webhook");
                }

                return Ok("Slack", string.Join(" + ", outcomes) + ".");
            }
            catch (Exception ex)
            {
                Logger.LogError("ReportDeliveryService.SendSlackAsync", "Slack delivery failed (credentials redacted).", ex.GetType().Name);
                return Fail("Slack", "Delivery error: " + RedactSecrets(ex.Message, cfg.BotToken, cfg.WebhookUrl));
            }
        }

        internal static async Task<ChannelDeliveryResult> SendDiscordAsync(DiscordChannelConfig cfg, GeneratedAuditReport report)
        {
            string reason = "Invalid Discord configuration.";
            if (cfg == null || !cfg.IsValid(out reason))
            {
                return Fail("Discord", reason);
            }

            try
            {
                string url = "https://discord.com/api/v10/channels/" + cfg.ChannelId.Trim() + "/messages";
                byte[] htmlBytes = Encoding.UTF8.GetBytes(report.HtmlContent);
                if (htmlBytes.Length > 25 * 1024 * 1024)
                    return Fail("Discord", "HTML report is " + (htmlBytes.Length / (1024 * 1024)) +
                        " MiB, over Discord's 25 MiB bot upload cap; not sent. Use another channel or reduce report size.");
                string fileName = Path.GetFileName(report.FilePath);

                using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, url))
                using (MultipartFormDataContent form = new MultipartFormDataContent())
                {
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bot", cfg.BotToken.Trim());

                    string discordContent = report.PlainSummary.Length > 1900
                        ? report.PlainSummary.Substring(0, 1900) + "\n[summary truncated to Discord's 2000-character cap; full text is in the attached HTML]"
                        : report.PlainSummary;
                    string jsonPayload = JsonConvert.SerializeObject(new { content = discordContent });
                    StringContent jsonPart = new StringContent(jsonPayload, Encoding.UTF8, "application/json");
                    form.Add(jsonPart, "payload_json");

                    ByteArrayContent filePart = new ByteArrayContent(htmlBytes);
                    filePart.Headers.ContentType = new MediaTypeHeaderValue("text/html");
                    form.Add(filePart, "files[0]", fileName);

                    req.Content = form;
                    using (HttpResponseMessage resp = await _http.SendAsync(req).ConfigureAwait(false))
                    {
                        if (!resp.IsSuccessStatusCode)
                        {
                            return Fail("Discord", "Discord API returned HTTP " + (int)resp.StatusCode + ".");
                        }
                    }
                }

                return Ok("Discord", "HTML audit report attached to Discord channel " + cfg.ChannelId.Trim() + ".");
            }
            catch (Exception ex)
            {
                Logger.LogError("ReportDeliveryService.SendDiscordAsync", "Discord delivery failed (token redacted).", ex.GetType().Name);
                return Fail("Discord", "Delivery error: " + RedactSecrets(ex.Message, cfg.BotToken));
            }
        }

        internal static async Task<ChannelDeliveryResult> SendTelegramAsync(TelegramChannelConfig cfg, GeneratedAuditReport report)
        {
            string reason = "Invalid Telegram configuration.";
            if (cfg == null || !cfg.IsValid(out reason))
            {
                return Fail("Telegram", reason);
            }

            try
            {
                string token = cfg.BotToken.Trim();
                string url = "https://api.telegram.org/bot" + token + "/sendDocument";
                byte[] htmlBytes = Encoding.UTF8.GetBytes(report.HtmlContent);
                if (htmlBytes.Length > 50 * 1024 * 1024)
                    return Fail("Telegram", "HTML report exceeds Telegram's 50 MiB bot document cap; not sent.");
                string fileName = Path.GetFileName(report.FilePath);
                string caption = report.PlainSummary.Length > 1000
                    ? report.PlainSummary.Substring(0, 1000)
                    : report.PlainSummary;

                using (MultipartFormDataContent form = new MultipartFormDataContent())
                {
                    form.Add(new StringContent(cfg.ChatId.Trim(), Encoding.UTF8), "chat_id");
                    form.Add(new StringContent(caption, Encoding.UTF8), "caption");

                    ByteArrayContent filePart = new ByteArrayContent(htmlBytes);
                    filePart.Headers.ContentType = new MediaTypeHeaderValue("text/html");
                    form.Add(filePart, "document", fileName);

                    using (HttpResponseMessage resp = await _http.PostAsync(url, form).ConfigureAwait(false))
                    {
                        string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                        bool ok = false;
                        string description = string.Empty;
                        try
                        {
                            JObject j = JObject.Parse(body);
                            ok = j["ok"] != null && j["ok"].Value<bool>();
                            if (j["description"] != null) description = j["description"].ToString();
                        }
                        catch { /* non-JSON body: treated as failure below */ }
                        if (!resp.IsSuccessStatusCode || !ok)
                        {
                            return Fail("Telegram", "Telegram Bot API rejected the send (HTTP " +
                                (int)resp.StatusCode + (description.Length > 0 ? ": " + description : ", ok=false") + ").");
                        }
                    }
                }

                return Ok("Telegram", "HTML audit report sent to Telegram chat " + cfg.ChatId.Trim() + ".");
            }
            catch (Exception ex)
            {
                Logger.LogError("ReportDeliveryService.SendTelegramAsync", "Telegram delivery failed (token URL redacted).", ex.GetType().Name);
                return Fail("Telegram", "Delivery error: " + RedactSecrets(ex.Message, cfg.BotToken));
            }
        }

        internal static Task<ChannelDeliveryResult> SendEmailAsync(EmailChannelConfig cfg, ReportAppConfig rootCfg, GeneratedAuditReport report)
        {
            return Task.Run(() =>
            {
                string reason = "Invalid SMTP configuration.";
                if (cfg == null || !cfg.IsValid(out reason))
                {
                    return Fail("Email (SMTP)", reason);
                }

                try
                {
                    using (MailMessage mail = new MailMessage())
                    {
                        mail.From = new MailAddress(cfg.FromAddress.Trim());
                        foreach (string rcpt in cfg.GetParsedRecipients())
                        {
                            mail.To.Add(new MailAddress(rcpt));
                        }

                        string replyTo = !string.IsNullOrWhiteSpace(cfg.ReplyToAddress)
                            ? cfg.ReplyToAddress.Trim()
                            : (rootCfg != null && !string.IsNullOrWhiteSpace(rootCfg.AuditorReplyEmail) ? rootCfg.AuditorReplyEmail.Trim() : string.Empty);

                        if (!string.IsNullOrWhiteSpace(replyTo) && ConfigJsHelper.IsValidEmail(replyTo))
                        {
                            mail.ReplyToList.Add(new MailAddress(replyTo));
                        }

                        mail.Subject = string.Format(CultureInfo.InvariantCulture, "[ISO 27001 Audit] {0} — {1} ({2} exception(s))",
                            report.HostName, report.ReportId, report.ExceptionsCount);
                        mail.Body = "<pre style=\"font-family:Consolas,monospace;font-size:13px\">" +
                                    WebUtility.HtmlEncode(report.PlainSummary) +
                                    "</pre><p>Full interactive ISO/IEC 27001:2022 HTML audit artifact is attached.</p>";
                        mail.IsBodyHtml = true;
                        mail.BodyEncoding = Encoding.UTF8;
                        mail.SubjectEncoding = Encoding.UTF8;

                        byte[] htmlBytes = Encoding.UTF8.GetBytes(report.HtmlContent);
                        MemoryStream ms = new MemoryStream(htmlBytes);
                        ContentType ct = new ContentType("text/html; charset=utf-8");
                        ct.Name = Path.GetFileName(report.FilePath);
                        Attachment attachment = new Attachment(ms, ct);
                        mail.Attachments.Add(attachment);

                        using (SmtpClient smtp = new SmtpClient(cfg.SmtpHost.Trim(), cfg.SmtpPort))
                        {
                            smtp.EnableSsl = cfg.EnableSsl;
                            smtp.DeliveryMethod = SmtpDeliveryMethod.Network;
                            smtp.Timeout = 30000;
                            if (!string.IsNullOrWhiteSpace(cfg.Username))
                            {
                                smtp.UseDefaultCredentials = false;
                                smtp.Credentials = new NetworkCredential(cfg.Username.Trim(), cfg.Password ?? string.Empty);
                            }
                            smtp.Send(mail);
                        }
                    }

                    return Ok("Email (SMTP)", "HTML audit report emailed to " + cfg.GetParsedRecipients().Count + " recipient(s).");
                }
                catch (Exception ex)
                {
                    Logger.LogError("ReportDeliveryService.SendEmailAsync", "SMTP delivery failed (credentials redacted).", ex.GetType().Name);
                    return Fail("Email (SMTP)", "SMTP error: " + RedactSecrets(ex.Message, cfg.Password));
                }
            });
        }

        /// <summary>
        /// Single dispatch entry point used by the panel for test sends, real
        /// sends and queue retries (Batch B items 4-5). Every attempt is
        /// recorded in the persistent delivery log; a failed REAL report send
        /// is queued for offline retry with backoff, a failed TEST send is
        /// only logged. Payload formats are exactly the existing per-channel
        /// methods above (Teams MessageCard, Slack webhook/bot upload,
        /// Discord bot message, Telegram sendDocument, SMTP attachment).
        /// </summary>
        internal static async Task<ChannelDeliveryResult> SendChannelAsync(
            string channelKey, ReportAppConfig rootCfg, GeneratedAuditReport report, bool isTest)
        {
            AppLog.Info("dispatch", (isTest ? "test send" : "send") + " start channel=" + (channelKey ?? "?"));
            ChannelDeliveryResult result = await DispatchAsync(channelKey, rootCfg, report).ConfigureAwait(false);
            AppLog.Info("dispatch", (isTest ? "test send" : "send") + " finish channel=" + (channelKey ?? "?") + " success=" + result.Success);
            DeliveryLogStore.RecordAttempt(channelKey, result, report, isTest);
            // R2: dispatch audit entry - channel + outcome only, never the
            // webhook URL/token/recipient (detail is redacted again inside).
            AuditChainHelper.Append(isTest ? "ReportDispatchTest" : "ReportDispatch",
                (channelKey ?? string.Empty) + " " +
                (result.Success ? "SUCCESS" : "FAILED") + ": " +
                (result.Message ?? string.Empty));
            return result;
        }

        /// <summary>Retries one queued/failed delivery-log entry (manual or due).</summary>
        internal static async Task<ChannelDeliveryResult> RetryEntryAsync(
            DeliveryLogEntry entry, ReportAppConfig rootCfg)
        {
            if (entry == null) return Fail("Delivery Queue", "No delivery entry selected.");
            if (entry.Kind != "Report")
                return Fail(entry.ChannelName, "Test sends are not queued for retry; use Test Send again.");
            if (!DeliveryLogStore.TryClaimRetry(entry.Id))
                return Fail(entry.ChannelName,
                    "Retry not sent: this entry is already claimed by another process (GUI/silent) or already succeeded. Not resending avoids a duplicate delivery.");

            GeneratedAuditReport report = null;
            string rebuildError = string.Empty;
            if (!TryRebuildReport(entry, out report, out rebuildError))
            {
                ChannelDeliveryResult missing = Fail(entry.ChannelName, rebuildError);
                DeliveryLogStore.RecordRetryOutcome(entry.Id, missing);
                return missing;
            }

            ChannelDeliveryResult result = await DispatchAsync(entry.ChannelKey, rootCfg, report).ConfigureAwait(false);
            DeliveryLogStore.RecordRetryOutcome(entry.Id, result);
            return result;
        }

        static async Task<ChannelDeliveryResult> DispatchAsync(
            string channelKey, ReportAppConfig rootCfg, GeneratedAuditReport report)
        {
            if (rootCfg == null) rootCfg = new ReportAppConfig();
            rootCfg.EnsureDefaults();
            switch ((channelKey ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "msteams": return await SendTeamsAsync(rootCfg.Channels.MsTeams, report).ConfigureAwait(false);
                case "slack": return await SendSlackAsync(rootCfg.Channels.Slack, report).ConfigureAwait(false);
                case "discord": return await SendDiscordAsync(rootCfg.Channels.Discord, report).ConfigureAwait(false);
                case "telegram": return await SendTelegramAsync(rootCfg.Channels.Telegram, report).ConfigureAwait(false);
                case "email": return await SendEmailAsync(rootCfg.Channels.Email, rootCfg, report).ConfigureAwait(false);
                default: return Fail(channelKey ?? "Unknown", "Unknown channel key.");
            }
        }

        /// <summary>
        /// Clearly labeled test payload (Batch B item 4): no audit data, no
        /// hostname/operator/IPs. Reuses the normal channel payload shapes so
        /// a passing test proves the real dispatch path, not a side channel.
        /// </summary>
        internal static GeneratedAuditReport BuildTestReport(string channelKey, ReportAppConfig rootCfg)
        {
            DateTime utcNow = DateTime.UtcNow;
            string org = (rootCfg != null && !string.IsNullOrWhiteSpace(rootCfg.Organization))
                ? rootCfg.Organization.Trim() : "MyLabs InfraOps";
            string summary =
                "[TEST] AIO Tools IT Helpdesk channel test (" + (channelKey ?? "channel") + "). " +
                "This is only a connectivity test - no audit report data is included. " +
                "UTC: " + utcNow.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture) +
                " | Org: " + org;
            string html =
                "<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\">" +
                "<title>AIO Tools IT Helpdesk - Channel Test</title></head><body>" +
                "<h1>[TEST] Channel connectivity test</h1><p>" + WebUtility.HtmlEncode(summary) + "</p>" +
                "<p>No audit report data is included in this test message.</p></body></html>";
            return new GeneratedAuditReport
            {
                ReportId = "TEST-" + utcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture),
                GeneratedUtc = utcNow,
                GeneratedLocal = utcNow.ToLocalTime(),
                Organization = org,
                HostName = "[TEST]",
                OperatorName = "[TEST]",
                OsSummary = "[TEST]",
                ToolVersion = "test",
                ActiveControlsCount = 0,
                ExceptionsCount = 0,
                Sha256Digest = "test-no-digest",
                FilePath = "AIO-Tools-Channel-Test.html",
                HtmlContent = html,
                PlainSummary = summary,
                RedactionSummary = "Test message: no audit data."
            };
        }

        // Rebuilds a sendable report for a queued entry from its local HTML
        // artifact + stored metadata. The queue itself stores no report body
        // and no secrets (see DeliveryLogStore).
        static bool TryRebuildReport(DeliveryLogEntry entry, out GeneratedAuditReport report, out string error)
        {
            report = null;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(entry.ReportFilePath) || !File.Exists(entry.ReportFilePath))
            {
                error = "Retry cannot run: the local report file is missing (" +
                        Path.GetFileName(entry.ReportFilePath ?? string.Empty) +
                        "). Generate and send a fresh report.";
                return false;
            }
            try
            {
                string html = File.ReadAllText(entry.ReportFilePath, Encoding.UTF8);
                string summary =
                    "[ISO/IEC 27001 Endpoint Audit] " + entry.ReportId + " (retry delivery)" +
                    Environment.NewLine +
                    "Org: " + entry.Organization + " | Host: " + entry.HostName +
                    " | Operator: " + entry.OperatorName + Environment.NewLine +
                    "SHA-256: " + entry.Sha256Digest;
                report = new GeneratedAuditReport
                {
                    ReportId = entry.ReportId,
                    GeneratedUtc = entry.GeneratedUtc,
                    GeneratedLocal = entry.GeneratedUtc.ToLocalTime(),
                    Organization = entry.Organization,
                    HostName = entry.HostName,
                    OperatorName = entry.OperatorName,
                    OsSummary = entry.OsSummary,
                    ToolVersion = string.Empty,
                    ActiveControlsCount = entry.ActiveControlsCount,
                    ExceptionsCount = entry.ExceptionsCount,
                    Sha256Digest = entry.Sha256Digest,
                    FilePath = entry.ReportFilePath,
                    HtmlContent = html,
                    PlainSummary = summary,
                    RedactionSummary = "Retry of a previously generated report; see the HTML artifact."
                };
                return true;
            }
            catch (Exception ex)
            {
                Logger.LogError("ReportDeliveryService.TryRebuildReport",
                    "Queued report file could not be read for retry.", ex.GetType().Name);
                error = "Retry cannot run: the local report file could not be read (" + ex.GetType().Name + ").";
                return false;
            }
        }

        static ChannelDeliveryResult Ok(string channel, string msg)
        {
            return new ChannelDeliveryResult { ChannelName = channel, Success = true, Message = msg };
        }

        static ChannelDeliveryResult Fail(string channel, string msg)
        {
            return new ChannelDeliveryResult { ChannelName = channel, Success = false, Message = msg };
        }

        static string RedactSecrets(string message, params string[] secrets)
        {
            if (string.IsNullOrEmpty(message)) return "Unknown error.";
            string sanitized = message;
            if (secrets != null)
            {
                foreach (string s in secrets)
                {
                    if (!string.IsNullOrWhiteSpace(s) && s.Trim().Length >= 6)
                    {
                        sanitized = sanitized.Replace(s.Trim(), "***REDACTED***");
                    }
                }
            }
            return sanitized;
        }
    }
}
