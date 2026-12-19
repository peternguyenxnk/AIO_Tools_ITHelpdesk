using System;
using System.Text.RegularExpressions;

namespace Optimizer {
    /// <summary>
    /// Pure published-name rules (owner naming convention, P1 unit-test
    /// extraction 2026-12-19): version is X.Y.Z (a leading v is
    /// stripped); the exe inside the ZIP is always clean
    /// AIO_Helpdesk_&lt;Version&gt;.exe; CI/preview ZIPs carry a build
    /// stamp AIO_Helpdesk_&lt;Version&gt;_b&lt;YYYYMMDD.HHmm&gt;.&lt;run&gt;.zip
    /// (UTC + GitHub run number) so repeated downloads never collide;
    /// the GitHub Release asset stays clean AIO_Helpdesk_&lt;Version&gt;.zip.
    /// scripts/verify-package.ps1 enforces the same patterns in
    /// PowerShell (case-insensitive -match, mirrored here with
    /// IgnoreCase); Optimizer.Tests asserts both the patterns and that
    /// the script/workflow still carry the same fragments.
    /// SelfTestHelper uses TryParsePublishedExeVersion/NormalizeVersion.
    /// </summary>
    internal static class BuildStampNaming {
        internal static string NormalizeVersion(string version)
        {
            if (string.IsNullOrEmpty(version)) return version;
            string v = version.Trim();
            if (v.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                v = v.Substring(1);
            return v;
        }

        internal static bool IsVersion(string version)
        {
            return version != null &&
                Regex.IsMatch(version, @"^\d+\.\d+\.\d+$");
        }

        internal static bool TryParsePublishedExeVersion(string exeName, out string version)
        {
            version = null;
            if (string.IsNullOrEmpty(exeName)) return false;
            Match m = Regex.Match(exeName,
                @"^AIO_Helpdesk_(\d+\.\d+\.\d+)\.exe$", RegexOptions.IgnoreCase);
            if (!m.Success) return false;
            version = m.Groups[1].Value;
            return true;
        }

        internal static bool IsCleanZipName(string zipName, string version)
        {
            if (string.IsNullOrEmpty(zipName) || !IsVersion(version)) return false;
            return Regex.IsMatch(zipName,
                "^AIO_Helpdesk_" + Regex.Escape(version) + @"\.zip$",
                RegexOptions.IgnoreCase);
        }

        internal static bool IsStampedZipName(string zipName, string version)
        {
            if (string.IsNullOrEmpty(zipName) || !IsVersion(version)) return false;
            return Regex.IsMatch(zipName,
                "^AIO_Helpdesk_" + Regex.Escape(version) +
                @"_b\d{8}\.\d{4}\.\d+\.zip$",
                RegexOptions.IgnoreCase);
        }
    }
}
