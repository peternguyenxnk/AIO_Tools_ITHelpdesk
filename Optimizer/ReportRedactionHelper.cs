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
            return "IPs " + OnOff(MaskIpAddresses) +
                   ", usernames " + OnOff(MaskUsernames) +
                   ", Wi-Fi SSID/passwords " + OnOff(MaskWifi) +
                   ", serials " + OnOff(MaskSerials) + " (masked = hidden)";
        }

        static string OnOff(bool masked)
        {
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
            if (options == null) return text ?? string.Empty;
            return ReportRedactionText.Redact(text,
                options.MaskIpAddresses, options.MaskUsernames,
                options.MaskWifi, options.MaskSerials,
                options.MaskUsernames ? Environment.UserName : null);
        }
    }
}
