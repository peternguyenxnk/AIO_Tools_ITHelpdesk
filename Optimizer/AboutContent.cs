using System.Collections.Generic;

namespace Optimizer {
    /// <summary>One About section: a sub-tab/feature explanation plus the
    /// underlying theory and standards, in English, Vietnamese and
    /// Simplified Chinese. Standing rule: every workspace has an About
    /// tab, and a new feature updates its workspace About content in
    /// the same change that adds the feature.</summary>
    internal sealed class AboutSection {
        internal readonly string TitleEn, TitleVi, TitleZh;
        internal readonly string BodyEn, BodyVi, BodyZh;

        internal AboutSection(string titleEn, string titleVi, string titleZh,
            string bodyEn, string bodyVi, string bodyZh)
        {
            TitleEn = titleEn; TitleVi = titleVi; TitleZh = titleZh;
            BodyEn = bodyEn; BodyVi = bodyVi; BodyZh = bodyZh;
        }

        internal string Title
        {
            get
            {
                LanguageCode lang = AboutContent.CurrentLanguage;
                if (lang == LanguageCode.VN && !string.IsNullOrEmpty(TitleVi)) return TitleVi;
                if (lang == LanguageCode.CN && !string.IsNullOrEmpty(TitleZh)) return TitleZh;
                return TitleEn;
            }
        }

        internal string Body
        {
            get
            {
                LanguageCode lang = AboutContent.CurrentLanguage;
                if (lang == LanguageCode.VN && !string.IsNullOrEmpty(BodyVi)) return BodyVi;
                if (lang == LanguageCode.CN && !string.IsNullOrEmpty(BodyZh)) return BodyZh;
                return BodyEn;
            }
        }
    }

    /// <summary>About content registry keyed by workspace TabPage name.
    /// Content lives in AboutContent.*.cs partial files grouped by
    /// sidebar family so feature work only touches its own group file.</summary>
    internal static partial class AboutContent {
        internal static LanguageCode CurrentLanguage
        {
            get
            {
                return OptionsHelper.CurrentOptions != null
                    ? OptionsHelper.CurrentOptions.LanguageCode
                    : LanguageCode.EN;
            }
        }

        internal static string Pick(string en, string vi, string zh)
        {
            LanguageCode lang = CurrentLanguage;
            if (lang == LanguageCode.VN && !string.IsNullOrEmpty(vi)) return vi;
            if (lang == LanguageCode.CN && !string.IsNullOrEmpty(zh)) return zh;
            return en;
        }

        static AboutSection S(string titleEn, string titleVi, string titleZh,
            string bodyEn, string bodyVi, string bodyZh)
        {
            return new AboutSection(titleEn, titleVi, titleZh, bodyEn, bodyVi, bodyZh);
        }

        // Lazy: content tables are built on first use, never in a static
        // initializer (a throw there would poison the type for the
        // whole session, the I18n incident pattern).
        static Dictionary<string, AboutSection[]> _map;

        internal static AboutSection[] For(string workspaceName)
        {
            if (string.IsNullOrEmpty(workspaceName)) return null;
            if (_map == null)
            {
                var map = new Dictionary<string, AboutSection[]>();
                AddMonitoring(map);
                AddHardening(map);
                AddMaintenance(map);
                AddTroubleshoot(map);
                AddPhaseB(map);
                AddPhaseC(map);
                _map = map;
            }
            // Combined navigation hosts (issues 8-10) show the About
            // sections of every constituent workspace, in order.
            string[] constituents = null;
            if (workspaceName == "cleanupFilesHostTab")
                constituents = new[] { "cleanerTab", "fileHandlesTab", "secureEraseTab", "utilitiesTab", "recoveryTab", "registryFixerTab", "integratorTab" };
            else if (workspaceName == "appsHostTab")
                constituents = new[] { "appsTab", "modernAppsTab", "softwareLicenseTab", "portableAppsTab", "microsoft365Tab" };
            else if (workspaceName == "securityHostTab")
                constituents = new[] { "universalTab", "advancedTab", "executionControlTab", "cisBenchmarkTab", "browserAccountTab", "yaraScannerTab", "playbooksTab" };
            else if (workspaceName == "indiciumTab")
                constituents = new[] { "indiciumTab", "diskActivityTab" };
            else if (workspaceName == "applicationConfigTab")
                constituents = new[] { "applicationConfigTab", "cloudTab" };
            if (constituents != null)
            {
                var all = new List<AboutSection>();
                foreach (string key in constituents)
                {
                    AboutSection[] part;
                    if (_map.TryGetValue(key, out part) && part != null)
                        all.AddRange(part);
                    AboutSection[] supp = SuppCSectionsFor(key);
                    if (supp != null) all.AddRange(supp);
                }
                return all.Count > 0 ? all.ToArray() : null;
            }
            // Hardware Diagnostics is its own top-level workspace;
            // its About content (incl. RAM test guidance) lives with
            // the Hardware sections, so alias instead of duplicating.
            string lookupKey = workspaceName == "diagnosticsTab"
                ? "indiciumTab" : workspaceName;
            AboutSection[] sections;
            bool found = _map.TryGetValue(lookupKey, out sections);
            AboutSection[] extra = SuppCSectionsFor(workspaceName);
            if (extra == null) return found ? sections : null;
            var merged = new List<AboutSection>();
            if (found && sections != null) merged.AddRange(sections);
            merged.AddRange(extra);
            return merged.ToArray();
        }
    }
}
