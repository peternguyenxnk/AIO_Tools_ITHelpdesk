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
                                new { name = "Active Hardening Controls", value = report.ActiveControlsCount.ToString(CultureInfo.InvariantCulture) },
                                new { name = "Audit Exceptions / Warnings", value = report.ExceptionsCount.ToString(CultureInfo.InvariantCulture) },
                                new { name = "HTML Artifact Path", value = Path.GetFileName(report.FilePath) },
                                new { name = "SHA-256 Digest", value = report.Sha256Digest }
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

                return Ok("MS Teams", "Audit summary card delivered via Teams webhook.");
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
                string fileName = Path.GetFileName(report.FilePath);

                using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, url))
                using (MultipartFormDataContent form = new MultipartFormDataContent())
                {
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bot", cfg.BotToken.Trim());

                    string jsonPayload = JsonConvert.SerializeObject(new { content = report.PlainSummary });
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
                        if (!resp.IsSuccessStatusCode)
                        {
                            return Fail("Telegram", "Telegram Bot API returned HTTP " + (int)resp.StatusCode + ".");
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
