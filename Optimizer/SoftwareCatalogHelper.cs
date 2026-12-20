using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Optimizer {
    /// <summary>Export formats for the installed-software table.
    /// Excel is an Excel-compatible HTML table saved as .xls, which
    /// Excel/LibreOffice open natively; no third-party library and no
    /// binary workbook is fabricated.</summary>
    internal enum SoftwareExportFormat {
        Txt,
        Html,
        Csv,
        Xml,
        Excel
    }

    /// <summary>Local-only group/note for one installed program. Stored
    /// on this machine only; never written to the registry.</summary>
    internal sealed class SoftwareNote {
        public string Group = string.Empty;
        public string Note = string.Empty;
    }

    /// <summary>
    /// Pure logic behind the detailed installed-software table:
    /// diacritic-insensitive search, source/group filtering, export
    /// rendering (TXT/HTML/CSV/XML/Excel-compatible) with optional
    /// redaction of user/machine/path details, and the local
    /// group/note store plus action log. Rendering and parsing are
    /// deterministic and covered by core tests; only Load/Save/Append
    /// touch disk, under the app-data folder.
    /// </summary>
    internal static class SoftwareCatalogHelper {
        internal static readonly string[] Columns = {
            "Name", "Publisher", "Version", "Installed", "SizeBytes",
            "Architecture", "Scope", "Source", "Purpose", "Group",
            "Note", "InstallLocation", "Website"
        };

        internal static string ExtensionFor(SoftwareExportFormat format)
        {
            switch (format) {
                case SoftwareExportFormat.Html: return ".html";
                case SoftwareExportFormat.Csv: return ".csv";
                case SoftwareExportFormat.Xml: return ".xml";
                case SoftwareExportFormat.Excel: return ".xls";
                default: return ".txt";
            }
        }

        internal static string FilterFor(SoftwareExportFormat format)
        {
            switch (format) {
                case SoftwareExportFormat.Html: return "HTML (*.html)|*.html";
                case SoftwareExportFormat.Csv: return "CSV (*.csv)|*.csv";
                case SoftwareExportFormat.Xml: return "XML (*.xml)|*.xml";
                case SoftwareExportFormat.Excel:
                    return "Excel-compatible (*.xls)|*.xls";
                default: return "Text (*.txt)|*.txt";
            }
        }

        /// <summary>Stable local key for groups/notes. The registry key
        /// path is the most stable identity for desktop programs; UWP
        /// rows fall back to name/publisher/version.</summary>
        internal static string StableKey(InstalledSoftware entry)
        {
            if (entry == null) return string.Empty;
            if (!string.IsNullOrWhiteSpace(entry.RegistryKeyPath))
                return "reg|" + entry.RegistryKeyPath.Trim().ToLowerInvariant();
            return (entry.Source == SoftwareSource.Uwp ? "uwp|" : "app|") +
                Lower(entry.Name) + "|" + Lower(entry.Publisher) + "|" +
                Lower(entry.Version);
        }

        static string Lower(string value)
        {
            return (value ?? string.Empty).Trim().ToLowerInvariant();
        }

        /// <summary>Lowercase + strip diacritics so "phan mem" finds
        /// "Phần mềm" and "duong" finds "Đường".</summary>
        internal static string NormalizeForSearch(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            string decomposed = value.Replace('đ', 'd').Replace('Đ', 'D')
                .Normalize(NormalizationForm.FormD);
            StringBuilder sb = new StringBuilder(decomposed.Length);
            foreach (char c in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) !=
                    UnicodeCategory.NonSpacingMark)
                    sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        internal static bool Matches(InstalledSoftware entry, string query,
            string sourceFilter, string groupFilter,
            IDictionary<string, SoftwareNote> notes)
        {
            if (entry == null) return false;
            if (!string.IsNullOrEmpty(sourceFilter) &&
                !string.Equals(sourceFilter, "All", StringComparison.OrdinalIgnoreCase))
            {
                string source = entry.Source == SoftwareSource.Uwp ? "UWP" : "Desktop";
                if (!string.Equals(source, sourceFilter, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            SoftwareNote note = NoteFor(entry, notes);
            if (!string.IsNullOrEmpty(groupFilter) &&
                !string.Equals(groupFilter, "All", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(note.Group, groupFilter, StringComparison.CurrentCultureIgnoreCase))
                return false;
            if (string.IsNullOrWhiteSpace(query)) return true;
            string haystack = NormalizeForSearch(string.Join(" ", new[] {
                entry.Name, entry.Publisher, entry.Version, entry.Purpose,
                entry.Architecture, entry.Scope, note.Group, note.Note
            }));
            foreach (string token in NormalizeForSearch(query)
                         .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (haystack.IndexOf(token, StringComparison.Ordinal) < 0)
                    return false;
            }
            return true;
        }

        internal static SoftwareNote NoteFor(InstalledSoftware entry,
            IDictionary<string, SoftwareNote> notes)
        {
            SoftwareNote note;
            if (notes != null && entry != null &&
                notes.TryGetValue(StableKey(entry), out note) && note != null)
                return note;
            return new SoftwareNote();
        }

        /// <summary>Replace the current user name and machine name in a
        /// value (paths, notes) when redaction is requested.</summary>
        internal static string Redact(string value, string userName,
            string machineName)
        {
            if (string.IsNullOrEmpty(value)) return value ?? string.Empty;
            string result = value;
            if (!string.IsNullOrEmpty(userName))
                result = ReplaceIgnoreCase(result, userName, "<user>");
            if (!string.IsNullOrEmpty(machineName))
                result = ReplaceIgnoreCase(result, machineName, "<machine>");
            return result;
        }

        static string ReplaceIgnoreCase(string value, string find, string replacement)
        {
            StringBuilder sb = new StringBuilder();
            int index = 0;
            while (true)
            {
                int found = value.IndexOf(find, index,
                    StringComparison.OrdinalIgnoreCase);
                if (found < 0)
                {
                    sb.Append(value.Substring(index));
                    return sb.ToString();
                }
                sb.Append(value.Substring(index, found - index));
                sb.Append(replacement);
                index = found + find.Length;
            }
        }

        internal static string[] RowValues(InstalledSoftware entry,
            SoftwareNote note, bool redact, string userName, string machineName)
        {
            note = note ?? new SoftwareNote();
            string[] values = {
                entry.Name, entry.Publisher, entry.Version,
                entry.InstalledOn.HasValue
                    ? entry.InstalledOn.Value.ToString("yyyy-MM-dd",
                        CultureInfo.InvariantCulture)
                    : string.Empty,
                entry.SizeBytes.HasValue
                    ? entry.SizeBytes.Value.ToString(CultureInfo.InvariantCulture)
                    : string.Empty,
                entry.Architecture, entry.Scope,
                entry.Source == SoftwareSource.Uwp ? "UWP" : "Desktop",
                entry.Purpose, note.Group, note.Note,
                entry.InstallLocation, entry.Website
            };
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = values[i] ?? string.Empty;
                if (redact) values[i] = Redact(values[i], userName, machineName);
            }
            return values;
        }

        internal static string EscapeCsv(string value)
        {
            value = value ?? string.Empty;
            if (value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0)
                return value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        internal static string EscapeXml(string value)
        {
            return (value ?? string.Empty)
                .Replace("&", "&amp;").Replace("<", "&lt;")
                .Replace(">", "&gt;").Replace("\"", "&quot;")
                .Replace("'", "&apos;");
        }

        internal static string EscapeHtml(string value)
        {
            return EscapeXml(value);
        }

        /// <summary>Render the export. generatedUtc/machine are passed
        /// in so tests are deterministic; machine is omitted when
        /// redaction is on.</summary>
        internal static string BuildExport(SoftwareExportFormat format,
            IList<InstalledSoftware> rows,
            IDictionary<string, SoftwareNote> notes,
            DateTime generatedUtc, string machineName, bool redact,
            string userName)
        {
            rows = rows ?? new List<InstalledSoftware>();
            List<string[]> table = new List<string[]>();
            foreach (InstalledSoftware entry in rows)
                table.Add(RowValues(entry, NoteFor(entry, notes), redact,
                    userName, machineName));
            string stamp = generatedUtc.ToString("yyyy-MM-dd HH:mm:ss 'UTC'",
                CultureInfo.InvariantCulture);
            string machine = redact ? "<redacted>" : (machineName ?? string.Empty);

            switch (format) {
                case SoftwareExportFormat.Csv: {
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine(string.Join(",", Array.ConvertAll(Columns, EscapeCsv)));
                    foreach (string[] row in table)
                        sb.AppendLine(string.Join(",", Array.ConvertAll(row, EscapeCsv)));
                    return sb.ToString();
                }
                case SoftwareExportFormat.Xml: {
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
                    sb.AppendLine("<InstalledSoftware generated=\"" +
                        EscapeXml(stamp) + "\" machine=\"" + EscapeXml(machine) +
                        "\" count=\"" + table.Count.ToString(CultureInfo.InvariantCulture) + "\">");
                    foreach (string[] row in table)
                    {
                        sb.AppendLine("  <Program>");
                        for (int i = 0; i < Columns.Length; i++)
                            sb.AppendLine("    <" + Columns[i] + ">" +
                                EscapeXml(row[i]) + "</" + Columns[i] + ">");
                        sb.AppendLine("  </Program>");
                    }
                    sb.AppendLine("</InstalledSoftware>");
                    return sb.ToString();
                }
                case SoftwareExportFormat.Html:
                case SoftwareExportFormat.Excel: {
                    bool excel = format == SoftwareExportFormat.Excel;
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("<!DOCTYPE html>");
                    sb.AppendLine("<html><head><meta charset=\"utf-8\">" +
                        "<title>Installed Software</title>");
                    if (excel)
                        sb.AppendLine("<!--[if gte mso 9]><xml><x:ExcelWorkbook>" +
                            "<x:ExcelWorksheets><x:ExcelWorksheet>" +
                            "<x:Name>Installed Software</x:Name>" +
                            "</x:ExcelWorksheet></x:ExcelWorksheets>" +
                            "</x:ExcelWorkbook></xml><![endif]-->");
                    sb.AppendLine("<style>body{font-family:Segoe UI,Arial,sans-serif}" +
                        "table{border-collapse:collapse}th,td{border:1px solid #999;" +
                        "padding:4px 8px;text-align:left;vertical-align:top}" +
                        "th{background:#e8eef7}</style></head><body>");
                    sb.AppendLine("<h1>Installed Software</h1>");
                    sb.AppendLine("<p>Generated " + EscapeHtml(stamp) +
                        " · Machine " + EscapeHtml(machine) + " · " +
                        table.Count.ToString(CultureInfo.InvariantCulture) +
                        " program(s)</p>");
                    sb.AppendLine("<table><thead><tr>");
                    foreach (string column in Columns)
                        sb.Append("<th>").Append(EscapeHtml(column)).Append("</th>");
                    sb.AppendLine("</tr></thead><tbody>");
                    foreach (string[] row in table)
                    {
                        sb.Append("<tr>");
                        foreach (string cell in row)
                            sb.Append("<td>").Append(EscapeHtml(cell)).Append("</td>");
                        sb.AppendLine("</tr>");
                    }
                    sb.AppendLine("</tbody></table></body></html>");
                    return sb.ToString();
                }
                default: {
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("Installed Software");
                    sb.AppendLine("Generated " + stamp + " · Machine " + machine +
                        " · " + table.Count.ToString(CultureInfo.InvariantCulture) +
                        " program(s)");
                    sb.AppendLine(new string('-', 72));
                    foreach (string[] row in table)
                    {
                        for (int i = 0; i < Columns.Length; i++)
                        {
                            if (row[i].Length == 0) continue;
                            sb.AppendLine(Columns[i] + ": " + row[i]);
                        }
                        sb.AppendLine(new string('-', 72));
                    }
                    return sb.ToString();
                }
            }
        }

        // ===== Local group/note store (TSV of Base64 fields) =====

        static string NotesPath
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder,
                "software-notes.tsv"); }
        }

        static string ActionLogPath
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder,
                "software-actions.log"); }
        }

        internal static string SerializeNotes(
            IDictionary<string, SoftwareNote> notes)
        {
            StringBuilder sb = new StringBuilder();
            if (notes == null) return string.Empty;
            List<string> keys = new List<string>(notes.Keys);
            keys.Sort(StringComparer.Ordinal);
            foreach (string key in keys)
            {
                SoftwareNote note = notes[key] ?? new SoftwareNote();
                if (string.IsNullOrWhiteSpace(note.Group) &&
                    string.IsNullOrWhiteSpace(note.Note))
                    continue;
                sb.Append(Encode(key)).Append('\t')
                  .Append(Encode(note.Group)).Append('\t')
                  .Append(Encode(note.Note)).Append('\n');
            }
            return sb.ToString();
        }

        internal static Dictionary<string, SoftwareNote> ParseNotes(string text)
        {
            Dictionary<string, SoftwareNote> result =
                new Dictionary<string, SoftwareNote>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(text)) return result;
            foreach (string line in text.Split('\n'))
            {
                string[] parts = line.TrimEnd('\r').Split('\t');
                if (parts.Length != 3) continue;
                string key = Decode(parts[0]);
                if (string.IsNullOrEmpty(key)) continue;
                result[key] = new SoftwareNote {
                    Group = Decode(parts[1]),
                    Note = Decode(parts[2])
                };
            }
            return result;
        }

        static string Encode(string value)
        {
            return Convert.ToBase64String(
                Encoding.UTF8.GetBytes(value ?? string.Empty));
        }

        static string Decode(string value)
        {
            try {
                return Encoding.UTF8.GetString(
                    Convert.FromBase64String(value ?? string.Empty));
            }
            catch { return string.Empty; }
        }

        internal static Dictionary<string, SoftwareNote> LoadNotes()
        {
            try {
                if (File.Exists(NotesPath))
                    return ParseNotes(File.ReadAllText(NotesPath, Encoding.UTF8));
            }
            catch (Exception ex) {
                Logger.LogError("SoftwareCatalogHelper.LoadNotes",
                    ex.Message, ex.StackTrace);
            }
            return new Dictionary<string, SoftwareNote>(StringComparer.Ordinal);
        }

        internal static bool SaveNotes(IDictionary<string, SoftwareNote> notes)
        {
            try {
                Directory.CreateDirectory(SecretProtectionHelper.AppDataFolder);
                File.WriteAllText(NotesPath, SerializeNotes(notes),
                    new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex) {
                Logger.LogError("SoftwareCatalogHelper.SaveNotes",
                    ex.Message, ex.StackTrace);
                return false;
            }
        }

        /// <summary>Append one line to the local software action log and
        /// mirror it into the hash-chained audit log. Best-effort: a log
        /// failure never blocks the user's action.</summary>
        internal static void AppendActionLog(string action, string detail)
        {
            try {
                Directory.CreateDirectory(SecretProtectionHelper.AppDataFolder);
                File.AppendAllText(ActionLogPath,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss",
                        CultureInfo.InvariantCulture) + "\t" + action +
                    "\t" + (detail ?? string.Empty).Replace('\t', ' ')
                        .Replace('\r', ' ').Replace('\n', ' ') +
                    Environment.NewLine, new UTF8Encoding(false));
            }
            catch { /* best-effort local log */ }
            try { AuditChainHelper.Append(action, detail ?? string.Empty); }
            catch { /* audit mirror is best-effort here */ }
        }
    }
}
