using Newtonsoft.Json;
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Optimizer {
    /// <summary>
    /// Report redaction options (Batch B, item 7).
    ///
    /// Toggles mask IP addresses, usernames, Wi-Fi SSID/passwords and device
    /// serials in generated reports. AuditReportGenerator applies redaction to
    /// the report inputs and to the canonical text BEFORE computing the
    /// SHA-256 digest, and states the redaction state inside the report, so a
    /// redacted report still verifies against its own digest.
    ///
    /// Defaults are privacy-first (all masking ON) because reports are usually
    /// dispatched to chat channels; untick a toggle for a full internal audit.
    /// Choices persist locally as non-secret settings in the per-user
    /// app-data folder (%APPDATA%\AIO_Tools_ITHelpdesk\report-redaction.json).
    /// </summary>
    internal sealed class ReportRedactionOptions {
        [JsonProperty("maskIpAddresses")]
        public bool MaskIpAddresses { get; set; } = true;

        [JsonProperty("maskUsernames")]
        public bool MaskUsernames { get; set; } = true;

        [JsonProperty("maskWifi")]
        public bool MaskWifi { get; set; } = true;

        [JsonProperty("maskSerials")]
        public bool MaskSerials { get; set; } = true;

        internal string Describe()
        {
            return Describe(false);
        }

        internal string Describe(bool vietnamese)
        {
            if (vietnamese)
                return "IP " + OnOff(MaskIpAddresses, true) +
                       ", tên người dùng " + OnOff(MaskUsernames, true) +
                       ", SSID/mật khẩu Wi-Fi " + OnOff(MaskWifi, true) +
                       ", số sê-ri/MAC " + OnOff(MaskSerials, true) +
                       ", tên máy theo tên người dùng (che = ẩn)";
            return "IPs " + OnOff(MaskIpAddresses, false) +
                   ", usernames " + OnOff(MaskUsernames, false) +
                   ", Wi-Fi SSID/passwords " + OnOff(MaskWifi, false) +
                   ", serials/MACs " + OnOff(MaskSerials, false) + ", hostname with usernames (masked = hidden)";
        }

        static string OnOff(bool masked, bool vietnamese)
        {
            if (vietnamese) return masked ? "đã che" : "hiển thị";
            return masked ? "masked" : "shown";
        }
    }

    internal static class ReportRedactionHelper {
        internal static string SettingsPath
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "report-redaction.json"); }
        }

        internal static ReportRedactionOptions Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    string json = File.ReadAllText(SettingsPath, Encoding.UTF8);
                    ReportRedactionOptions loaded = JsonConvert.DeserializeObject<ReportRedactionOptions>(json);
                    if (loaded != null) return loaded;
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("ReportRedactionHelper.Load",
                    "Redaction settings could not be read; privacy-first defaults used.", ex.GetType().Name);
            }
            return new ReportRedactionOptions();
        }

        internal static void Save(ReportRedactionOptions options)
        {
            if (options == null) return;
            try
            {
                Directory.CreateDirectory(SecretProtectionHelper.AppDataFolder);
                string json = JsonConvert.SerializeObject(options, Formatting.Indented);
                File.WriteAllText(SettingsPath, json, new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Logger.LogError("ReportRedactionHelper.Save",
                    "Redaction settings could not be saved.", ex.GetType().Name);
            }
        }

        /// <summary>
        /// Masks the enabled categories in arbitrary report text (plain summary,
        /// canonical digest input, or final HTML sweep). Pattern-based, so it
        /// also covers values embedded by other sections (HOSTS entries, NIC
        /// DNS servers, YARA target paths under C:\Users\...).
        /// </summary>
        internal static string Redact(string text, ReportRedactionOptions options)
        {
            if (string.IsNullOrEmpty(text) || options == null) return text ?? string.Empty;
            string result = text;

            if (options.MaskWifi)
            {
                // Labeled Wi-Fi values first (SSID / password / WPA key).
                // SSIDs can contain spaces: consume to end of line/tag.
                result = Regex.Replace(result,
                    @"(?i)\b(SSID)\b(\s*[:=]\s*)[^\r\n<>|]+",
                    "$1$2[Wi-Fi redacted]");
                result = Regex.Replace(result,
                    @"(?i)\b(Wi-?Fi\s+password|WPA\s*key|key\s+content)\b(\s*[:=]\s*)\S+",
                    "$1$2[Wi-Fi redacted]");
                // Generic password assignments anywhere in the report.
                result = Regex.Replace(result,
                    @"(?i)\b(password|passwd|pwd)\b(\s*[:=]\s*)\S+",
                    "$1$2[redacted]");
            }

            if (options.MaskSerials)
            {
                result = Regex.Replace(result,
                    @"(?i)\b(serial(?:\s+number)?|S/N|service\s+tag)\b(\s*[:=]\s*)[A-Za-z0-9][A-Za-z0-9\-]*",
                    "$1$2[serial redacted]");
                // MAC addresses (colon or hyphen form) are device identifiers.
                result = Regex.Replace(result,
                    @"\b(?:[0-9A-Fa-f]{2}[:-]){5}[0-9A-Fa-f]{2}\b",
                    "[MAC redacted]");
            }

            if (options.MaskUsernames)
            {
                // Profile paths: C:\Users\<name>\ and /home/<name>/
                result = Regex.Replace(result,
                    @"(?i)([A-Za-z]:\\Users\\)[^\\/\s""<>]+",
                    "$1[user redacted]");
                result = Regex.Replace(result,
                    @"(?i)(/home/)[^/\s""<>]+",
                    "$1[user redacted]");
                // DOMAIN\user operator form only: not preceded/followed by a
                // path separator, so tools\\yara64.exe and registry paths stay.
                result = Regex.Replace(result,
                    @"(?<![\\\\/:A-Za-z0-9_\-\.])[A-Za-z0-9_\-\.]+\\[A-Za-z0-9_\-]+(?![\\\\A-Za-z0-9_\-\.])",
                    "[user redacted]");
                // The current account name as a standalone word.
                string hostName = Environment.MachineName;
                if (!string.IsNullOrWhiteSpace(hostName) && hostName.Length >= 2)
                {
                    result = Regex.Replace(result,
                        @"\b" + Regex.Escape(hostName) + @"\b",
                        "[host redacted]", RegexOptions.IgnoreCase);
                }
                string userName = Environment.UserName;
                if (!string.IsNullOrWhiteSpace(userName) && userName.Length >= 2)
                {
                    result = Regex.Replace(result,
                        @"\b" + Regex.Escape(userName) + @"\b",
                        "[user redacted]", RegexOptions.IgnoreCase);
                }
            }

            if (options.MaskIpAddresses)
            {
                // IPv4 (also covers HOSTS entries and DNS server lists).
                result = Regex.Replace(result,
                    @"\b(?:\d{1,3}\.){3}\d{1,3}\b",
                    "[IP redacted]");
                // IPv6 full form and ::-compressed form.
                result = Regex.Replace(result,
                    @"\b(?:[0-9A-Fa-f]{1,4}:){7}[0-9A-Fa-f]{1,4}\b",
                    "[IP redacted]");
                result = Regex.Replace(result,
                    @"\b[0-9A-Fa-f]{0,4}(?::[0-9A-Fa-f]{0,4})*::[0-9A-Fa-f:]*\b",
                    "[IP redacted]");
                result = Regex.Replace(result,
                    @"(?<![0-9A-Fa-f:])::[0-9A-Fa-f][0-9A-Fa-f:]*",
                    "[IP redacted]");
            }

            return result;
        }
    }
}
