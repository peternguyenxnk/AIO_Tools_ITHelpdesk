using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Optimizer {
    /// <summary>One INF driver package found while previewing a
    /// backup/restore folder. Fields Windows/INF does not state stay
    /// empty and are shown as N/A; nothing is guessed.</summary>
    internal sealed class InfPackagePreview {
        public string InfPath = string.Empty;
        public string RelativePath = string.Empty;
        public string Provider = string.Empty;
        public string ClassName = string.Empty;
        public string DriverVer = string.Empty;
        public string CatalogFile = string.Empty;
        public bool HasCatalog;
    }

    /// <summary>
    /// Standard-Windows driver backup/restore support logic: preview
    /// the INF packages in a folder before anything is installed,
    /// build safe pnputil arguments, and render a backup manifest.
    /// Only the inbox pnputil tool is used; no third-party driver
    /// packs are downloaded, bundled or recommended here. Parsing and
    /// argument building are deterministic and core-tested.
    /// </summary>
    internal static class DriverBackupHelper {
        internal const int MaxPreviewPackages = 500;

        /// <summary>A folder path is usable only when it cannot break
        /// out of the quoted pnputil argument.</summary>
        internal static bool IsSafeFolder(string folder)
        {
            return !string.IsNullOrWhiteSpace(folder) &&
                folder.IndexOfAny(new[] { '"', '\r', '\n' }) < 0;
        }

        internal static string ExportArguments(string folder)
        {
            if (!IsSafeFolder(folder)) return null;
            return "/export-driver * \"" + folder.Trim() + "\"";
        }

        internal static string AddArguments(string folder)
        {
            if (!IsSafeFolder(folder)) return null;
            return "/add-driver \"" + folder.Trim() +
                "\\*.inf\" /subdirs /install";
        }

        /// <summary>Scan a folder tree for INF packages and read the
        /// [Version] facts (Provider, Class, DriverVer, CatalogFile)
        /// as plain text. Read-only; capped so a huge tree cannot hang
        /// the UI. Unreadable files are skipped, not fatal.</summary>
        internal static List<InfPackagePreview> ScanInfPackages(string folder)
        {
            List<InfPackagePreview> result = new List<InfPackagePreview>();
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
                return result;
            string root = Path.GetFullPath(folder);
            foreach (string inf in EnumerateInfFiles(root))
            {
                if (result.Count >= MaxPreviewPackages) break;
                InfPackagePreview preview = new InfPackagePreview {
                    InfPath = inf,
                    RelativePath = inf.StartsWith(root, StringComparison.OrdinalIgnoreCase)
                        ? inf.Substring(root.Length).TrimStart('\\', '/')
                        : Path.GetFileName(inf)
                };
                try {
                    ParseInfVersion(File.ReadAllText(inf), preview);
                }
                catch { /* unreadable INF still counts as a package */ }
                if (!string.IsNullOrEmpty(preview.CatalogFile))
                {
                    string catalog = Path.Combine(
                        Path.GetDirectoryName(inf) ?? root,
                        Path.GetFileName(preview.CatalogFile));
                    preview.HasCatalog = File.Exists(catalog);
                }
                result.Add(preview);
            }
            result.Sort((a, b) => string.Compare(a.RelativePath,
                b.RelativePath, StringComparison.CurrentCultureIgnoreCase));
            return result;
        }

        static IEnumerable<string> EnumerateInfFiles(string root)
        {
            Stack<string> pending = new Stack<string>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                string dir = pending.Pop();
                string[] files = null;
                try { files = Directory.GetFiles(dir, "*.inf"); }
                catch { /* skip unreadable folder */ }
                if (files != null)
                    foreach (string file in files) yield return file;
                string[] subdirs = null;
                try { subdirs = Directory.GetDirectories(dir); }
                catch { /* skip unreadable folder */ }
                if (subdirs != null)
                    foreach (string sub in subdirs) pending.Push(sub);
            }
        }

        /// <summary>Parse the [Version] section of INF text. Values
        /// like %ProviderName% are kept verbatim (the string table is
        /// not resolved) so the preview never invents a vendor.</summary>
        internal static void ParseInfVersion(string infText,
            InfPackagePreview preview)
        {
            if (string.IsNullOrEmpty(infText) || preview == null) return;
            bool inVersion = false;
            foreach (string rawLine in infText.Split('\n'))
            {
                string line = rawLine.Trim().TrimEnd('\r');
                int comment = line.IndexOf(';');
                if (comment >= 0) line = line.Substring(0, comment).Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    inVersion = string.Equals(line, "[Version]",
                        StringComparison.OrdinalIgnoreCase);
                    continue;
                }
                if (!inVersion) continue;
                int equals = line.IndexOf('=');
                if (equals <= 0) continue;
                string key = line.Substring(0, equals).Trim();
                string value = line.Substring(equals + 1).Trim()
                    .Trim('"').Trim();
                if (string.Equals(key, "Provider", StringComparison.OrdinalIgnoreCase))
                    preview.Provider = value;
                else if (string.Equals(key, "Class", StringComparison.OrdinalIgnoreCase))
                    preview.ClassName = value;
                else if (string.Equals(key, "DriverVer", StringComparison.OrdinalIgnoreCase))
                    preview.DriverVer = value;
                else if (string.Equals(key, "CatalogFile", StringComparison.OrdinalIgnoreCase) ||
                         key.StartsWith("CatalogFile.", StringComparison.OrdinalIgnoreCase))
                    preview.CatalogFile = value;
            }
        }

        /// <summary>Total files/bytes under a backup folder, for the
        /// post-export summary. Best-effort; unreadable entries are
        /// skipped.</summary>
        internal static void SummarizeFolder(string folder,
            out int fileCount, out long totalBytes)
        {
            fileCount = 0;
            totalBytes = 0;
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
                return;
            Stack<string> pending = new Stack<string>();
            pending.Push(folder);
            while (pending.Count > 0)
            {
                string dir = pending.Pop();
                try {
                    foreach (string file in Directory.GetFiles(dir))
                    {
                        fileCount++;
                        try { totalBytes += new FileInfo(file).Length; }
                        catch { /* size unknown for this file */ }
                    }
                }
                catch { /* skip unreadable folder */ }
                try {
                    foreach (string sub in Directory.GetDirectories(dir))
                        pending.Push(sub);
                }
                catch { /* skip unreadable folder */ }
            }
        }

        internal static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return bytes.ToString(CultureInfo.InvariantCulture) + " B";
            double value = bytes;
            string[] units = { "KiB", "MiB", "GiB", "TiB" };
            int unit = -1;
            while (value >= 1024 && unit < units.Length - 1)
            {
                value /= 1024;
                unit++;
            }
            return value.ToString("0.0", CultureInfo.InvariantCulture) +
                " " + units[unit];
        }

        static string OrNa(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "N/A" : value;
        }

        /// <summary>Human preview shown before a restore is confirmed:
        /// every package that pnputil would be asked to install.</summary>
        internal static string PreviewText(IList<InfPackagePreview> packages,
            int maxLines)
        {
            if (packages == null || packages.Count == 0)
                return "No .inf driver packages found in this folder.";
            StringBuilder sb = new StringBuilder();
            sb.Append(packages.Count.ToString(CultureInfo.InvariantCulture))
              .Append(" INF package(s):");
            int shown = Math.Min(packages.Count, Math.Max(1, maxLines));
            for (int i = 0; i < shown; i++)
            {
                InfPackagePreview p = packages[i];
                sb.Append("\r\n• ").Append(p.RelativePath)
                  .Append(" | Provider: ").Append(OrNa(p.Provider))
                  .Append(" | Class: ").Append(OrNa(p.ClassName))
                  .Append(" | DriverVer: ").Append(OrNa(p.DriverVer))
                  .Append(" | Catalog: ")
                  .Append(string.IsNullOrEmpty(p.CatalogFile)
                      ? "N/A"
                      : p.CatalogFile + (p.HasCatalog ? " (present)" : " (missing)"));
            }
            if (packages.Count > shown)
                sb.Append("\r\n… and ")
                  .Append((packages.Count - shown).ToString(CultureInfo.InvariantCulture))
                  .Append(" more package(s).");
            return sb.ToString();
        }

        /// <summary>Manifest written into a driver backup folder so a
        /// later restore can be previewed and audited.</summary>
        internal static string BuildManifestText(
            IList<InfPackagePreview> packages, DateTime generatedUtc,
            string machineName, int fileCount, long totalBytes)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Driver backup manifest");
            sb.AppendLine("Generated " + generatedUtc.ToString(
                "yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture) +
                " · Machine " + (machineName ?? string.Empty));
            sb.AppendLine("Method: pnputil /export-driver * (standard Windows tool)");
            sb.AppendLine("Files: " + fileCount.ToString(CultureInfo.InvariantCulture) +
                " · Size: " + FormatBytes(totalBytes) +
                " · INF packages: " +
                (packages == null ? 0 : packages.Count).ToString(CultureInfo.InvariantCulture));
            sb.AppendLine(new string('-', 72));
            sb.AppendLine(PreviewText(packages, MaxPreviewPackages));
            return sb.ToString();
        }
    }
}
