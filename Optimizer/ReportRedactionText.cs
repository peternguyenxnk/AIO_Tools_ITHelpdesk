using System;
using System.Text.RegularExpressions;

namespace Optimizer {
    /// <summary>
    /// Pure report-text redaction (P1 unit-test extraction, 2026-12-19):
    /// masks the enabled categories (IP addresses, usernames, Wi-Fi
    /// SSID/passwords, device serials) in arbitrary report text - plain
    /// summary, canonical digest input, or final HTML sweep. Pattern-
    /// based, so it also covers values embedded by other sections
    /// (HOSTS entries, NIC DNS servers, YARA target paths under
    /// C:\Users\...). The current account name is a parameter (the
    /// caller passes Environment.UserName) so tests are deterministic
    /// and never depend on the account running them. Options/persist-
    /// ence stay in ReportRedactionHelper, which delegates here.
    /// </summary>
    internal static class ReportRedactionText {
        internal static string Redact(string text, bool maskIpAddresses,
            bool maskUsernames, bool maskWifi, bool maskSerials, string currentUserName)
        {
            if (string.IsNullOrEmpty(text)) return text ?? string.Empty;
            string result = text;

            if (maskWifi)
            {
                // Labeled Wi-Fi values first (SSID / password / WPA key).
                result = Regex.Replace(result,
                    @"(?i)\b(SSID|Wi-?Fi\s+password|WPA\s*key|key\s+content)\b(\s*[:=]\s*)\S+",
                    "$1$2[Wi-Fi redacted]");
                // Generic password assignments anywhere in the report.
                result = Regex.Replace(result,
                    @"(?i)\b(password|passwd|pwd)\b(\s*[:=]\s*)\S+",
                    "$1$2[redacted]");
            }

            if (maskSerials)
            {
                result = Regex.Replace(result,
                    @"(?i)\b(serial(?:\s+number)?|S/N|service\s+tag)\b(\s*[:=]\s*)[A-Za-z0-9][A-Za-z0-9\-]*",
                    "$1$2[serial redacted]");
            }

            if (maskUsernames)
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
                string userName = currentUserName;
                if (!string.IsNullOrWhiteSpace(userName) && userName.Length >= 2)
                {
                    result = Regex.Replace(result,
                        @"\b" + Regex.Escape(userName) + @"\b",
                        "[user redacted]", RegexOptions.IgnoreCase);
                }
            }

            if (maskIpAddresses)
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
