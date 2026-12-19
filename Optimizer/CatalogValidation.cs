using System;
using System.Collections.Generic;

namespace Optimizer {
    /// <summary>
    /// Pure hover-catalog validation (P1 unit-test extraction,
    /// 2026-12-19): the catalog must have no duplicate
    /// scope+normalized-label key (FeatureDescriptions.Find returns the
    /// first match, so a duplicate would silently shadow the later
    /// entry) and no empty EN/VN text. This is the logic the /selftest
    /// hover-catalog gate runs against the real catalog (via
    /// FeatureDescriptions.ValidateCatalog); Optimizer.Tests links this
    /// file and exercises it with synthetic entries, including the
    /// label normalization (leading glyphs, dynamic "(3)" counts,
    /// case) that decides what counts as a duplicate.
    /// </summary>
    internal struct CatalogEntryInput {
        internal string Scope;
        internal string[] Labels;
        internal string English;
        internal string Vietnamese;
    }

    internal static class CatalogValidation {
        internal static string NormalizeLabel(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            s = s.Trim().ToLowerInvariant();
            // strip leading channel glyphs / bullets
            while (s.Length > 0 && !char.IsLetterOrDigit(s[0]) && s[0] != '+')
                s = s.Substring(1).TrimStart();
            s = s.TrimEnd('.', '\u2026', ' ');
            // dynamic counts: "Apply Changes (3)"
            if (s.EndsWith(")"))
            {
                int open = s.LastIndexOf('(');
                int n;
                if (open > 0 && int.TryParse(s.Substring(open + 1, s.Length - open - 2), out n))
                    s = s.Substring(0, open).TrimEnd();
            }
            while (s.Contains("  ")) s = s.Replace("  ", " ");
            return s;
        }

        internal static bool Validate(IList<CatalogEntryInput> entries, out string detail)
        {
            System.Collections.Generic.HashSet<string> seen =
                new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            System.Collections.Generic.List<string> problems =
                new System.Collections.Generic.List<string>();
            int labelCount = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                CatalogEntryInput e = entries[i];
                if (string.IsNullOrWhiteSpace(e.English) || string.IsNullOrWhiteSpace(e.Vietnamese))
                    problems.Add("empty EN/VN text at entry " + i + " (" + e.Scope + ")");
                if (e.Labels == null || e.Labels.Length == 0)
                {
                    problems.Add("no labels at entry " + i + " (" + e.Scope + ")");
                    continue;
                }
                for (int j = 0; j < e.Labels.Length; j++)
                {
                    labelCount++;
                    string key = e.Scope + "\u001f" + NormalizeLabel(e.Labels[j]);
                    if (!seen.Add(key))
                        problems.Add("duplicate " + e.Scope + " label '" + e.Labels[j] + "'");
                }
            }
            if (problems.Count == 0)
            {
                detail = entries.Count + " entries, " + labelCount +
                    " label variants, no duplicates, EN+VN text present";
                return true;
            }
            int shown = Math.Min(problems.Count, 5);
            detail = string.Join("; ", problems.GetRange(0, shown).ToArray()) +
                (problems.Count > shown ? "; ... (+" + (problems.Count - shown) + " more)" : "");
            return false;
        }
    }
}
