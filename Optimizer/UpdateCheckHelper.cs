using System;
using System.Collections.Generic;
using System.Globalization;

namespace Optimizer {
    /// <summary>
    /// P1 auto-update readiness (2026-12-19): pure, network-free logic
    /// for the opt-in GitHub Releases update check. No WinForms, no
    /// file/network I/O, no secrets, so Optimizer.Tests links this file
    /// directly. The network/download side lives in UpdateService;
    /// this helper only parses/compares version strings, picks the
    /// release asset to offer, and reads SHA256SUMS text.
    ///
    /// Version rules: an optional leading "v" is stripped, a
    /// "-prerelease"/"+build" suffix is ignored for comparison (the
    /// release workflow only publishes X.Y.Z), missing components
    /// count as 0 ("1.2" == "1.2.0"), and anything that is not
    /// dot-separated non-negative integers is rejected instead of
    /// being guessed at.
    /// </summary>
    internal static class UpdateCheckHelper {
        /// <summary>Parse "v1.0.3", "1.0.3", "1.2" into 3 components.</summary>
        internal static bool TryParseVersion(string value, out int[] parts)
        {
            parts = null;
            if (string.IsNullOrWhiteSpace(value)) return false;

            string text = value.Trim();
            if (text.Length > 0 && (text[0] == 'v' || text[0] == 'V'))
                text = text.Substring(1);

            int suffix = text.IndexOfAny(new char[] { '-', '+' });
            if (suffix >= 0) text = text.Substring(0, suffix);
            if (text.Length == 0) return false;

            string[] pieces = text.Split('.');
            if (pieces.Length > 4) return false;

            int[] parsed = new int[3];
            for (int i = 0; i < pieces.Length; i++)
            {
                int component;
                if (!int.TryParse(pieces[i], NumberStyles.None,
                        CultureInfo.InvariantCulture, out component) ||
                    component < 0)
                    return false;
                if (i < 3) parsed[i] = component;
                // A 4th component (assembly revision) is accepted but
                // does not affect release comparison (X.Y.Z only).
            }

            parts = parsed;
            return true;
        }

        /// <summary>Normalized "X.Y.Z" or null when unparseable.</summary>
        internal static string NormalizeVersion(string value)
        {
            int[] parts;
            if (!TryParseVersion(value, out parts)) return null;
            return string.Format(CultureInfo.InvariantCulture,
                "{0}.{1}.{2}", parts[0], parts[1], parts[2]);
        }

        /// <summary>
        /// Compare two version strings: &lt;0 when left is older, 0 when
        /// equal, &gt;0 when left is newer. Returns null when either
        /// side cannot be parsed (caller must not guess).
        /// </summary>
        internal static int? CompareVersions(string left, string right)
        {
            int[] a, b;
            if (!TryParseVersion(left, out a) ||
                !TryParseVersion(right, out b))
                return null;

            for (int i = 0; i < 3; i++)
            {
                if (a[i] != b[i]) return a[i] < b[i] ? -1 : 1;
            }
            return 0;
        }

        /// <summary>True only when latest is parseable and newer.</summary>
        internal static bool IsNewer(string latest, string current)
        {
            int? comparison = CompareVersions(latest, current);
            return comparison.HasValue && comparison.Value > 0;
        }

        /// <summary>Published clean ZIP asset name for a version.</summary>
        internal static string ExpectedZipAssetName(string version)
        {
            string normalized = NormalizeVersion(version);
            return normalized == null
                ? null
                : "AIO_Helpdesk_" + normalized + ".zip";
        }

        /// <summary>
        /// Pick the asset to offer for download from a release's asset
        /// names: the exact clean ZIP for the release version first,
        /// then any AIO_Helpdesk_*.zip. Returns null when the release
        /// carries no usable ZIP (caller shows the release page link
        /// instead of downloading something unexpected).
        /// </summary>
        internal static string SelectZipAsset(
            IEnumerable<string> assetNames, string version)
        {
            if (assetNames == null) return null;
            string expected = ExpectedZipAssetName(version);
            string fallback = null;

            foreach (string name in assetNames)
            {
                if (string.IsNullOrWhiteSpace(name)) continue;
                string trimmed = name.Trim();
                if (expected != null && string.Equals(trimmed, expected,
                        StringComparison.OrdinalIgnoreCase))
                    return trimmed;
                if (fallback == null &&
                    trimmed.StartsWith("AIO_Helpdesk_",
                        StringComparison.OrdinalIgnoreCase) &&
                    trimmed.EndsWith(".zip",
                        StringComparison.OrdinalIgnoreCase))
                    fallback = trimmed;
            }
            return fallback;
        }

        /// <summary>True for the checksum asset names we publish.</summary>
        internal static bool IsSha256SumsAsset(string assetName)
        {
            if (string.IsNullOrWhiteSpace(assetName)) return false;
            string name = assetName.Trim();
            return string.Equals(name, "SHA256SUMS.txt",
                       StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "SHA256SUMS",
                       StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Find the expected SHA-256 (lowercase hex) for one file in
        /// SHA256SUMS text. Accepts the GNU coreutils layout the
        /// packaging script emits ("&lt;hash&gt;  &lt;name&gt;", optionally
        /// "*&lt;name&gt;" or a path ending in the name). Returns null
        /// when the file is not listed or the hash is malformed.
        /// </summary>
        internal static string FindSha256ForFile(
            string sumsText, string fileName)
        {
            if (string.IsNullOrWhiteSpace(sumsText) ||
                string.IsNullOrWhiteSpace(fileName))
                return null;

            string[] lines = sumsText.Split(
                new char[] { '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries);
            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();
                if (line.Length < 66) continue;

                string hash = line.Substring(0, 64);
                if (!IsHex(hash)) continue;

                string rest = line.Substring(64).Trim();
                if (rest.StartsWith("*", StringComparison.Ordinal))
                    rest = rest.Substring(1).Trim();
                if (rest.Length == 0) continue;

                string listedName = rest.Replace('\\', '/');
                int slash = listedName.LastIndexOf('/');
                if (slash >= 0) listedName = listedName.Substring(slash + 1);

                if (string.Equals(listedName, fileName.Trim(),
                        StringComparison.OrdinalIgnoreCase))
                    return hash.ToLowerInvariant();
            }
            return null;
        }

        static bool IsHex(string value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool ok = (c >= '0' && c <= '9') ||
                          (c >= 'a' && c <= 'f') ||
                          (c >= 'A' && c <= 'F');
                if (!ok) return false;
            }
            return value.Length > 0;
        }
    }
}
