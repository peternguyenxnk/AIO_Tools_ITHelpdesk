using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Maps the legacy "Segoe UI / Segoe UI Semibold + Bold" designer fonts to a modern type ramp:
    /// Segoe UI Variable on Windows 11, plain Segoe UI elsewhere. Font instances are cached and shared.
    /// </summary>
    internal static class Typography {
        internal enum Weight { Regular, Semibold, Display }

        // Standard type ramp (owner, 2026-12-19). Point sizes are
        // NEVER multiplied by Draw.SI/DpiScale: a pt size already
        // renders at the window DPI. WinForms AutoScale, however,
        // multiplies explicit control fonts by its scale factor on
        // every pass, and Modernize/WithStyle below preserve
        // SizeInPoints - so an inflated font (the huge VN General
        // labels / Options text) survived every theme/language
        // refresh. Hosts therefore re-pin these exact sizes in
        // ScaleControl, ApplyTheme and OnHandleCreated via Pin().
        internal const float TitlePt = 18f;
        internal const float SectionPt = 13f;
        internal const float LabelPt = 10f;
        internal const float DescPt = 9f;
        internal const float ButtonPt = 10f;
        internal const float SwitchPt = 9f;

        /// <summary>
        /// Forces a control back to an exact standard point size,
        /// preserving underline/italic. Idempotent; a no-op when
        /// the font already matches, so it cannot thrash layout.
        /// </summary>
        internal static void Pin(Control c, float pt, Weight weight)
        {
            if (c == null) return;
            FontStyle extra = c.Font != null
                ? c.Font.Style & (FontStyle.Italic | FontStyle.Underline | FontStyle.Strikeout)
                : FontStyle.Regular;
            Font target = Get(pt, weight, extra);
            if (!ReferenceEquals(c.Font, target)) c.Font = target;
        }

        static readonly Dictionary<string, Font> _cache = new Dictionary<string, Font>(StringComparer.Ordinal);
        static readonly bool _variable = IsInstalled("Segoe UI Variable Text");
        static readonly bool _inter = IsInstalled("Inter");
        static readonly string _monoFamily = IsInstalled("Cascadia Mono") ? "Cascadia Mono" : (IsInstalled("JetBrains Mono") ? "JetBrains Mono" : "Consolas");

        const string VarText = "Segoe UI Variable Text";
        const string VarTextSemibold = "Segoe UI Variable Text Semibold";
        const string VarDisplaySemibold = "Segoe UI Variable Display Semib";

        static bool IsInstalled(string family)
        {
            try
            {
                using (InstalledFontCollection fonts = new InstalledFontCollection())
                {
                    FontFamily[] families = fonts.Families;
                    try
                    {
                        foreach (FontFamily fontFamily in families)
                        {
                            if (string.Equals(fontFamily.Name, family, StringComparison.OrdinalIgnoreCase)) return true;
                        }
                    }
                    finally
                    {
                        foreach (FontFamily fontFamily in families)
                        {
                            if (fontFamily != null) fontFamily.Dispose();
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        static string FamilyFor(Weight weight)
        {
            switch (weight)
            {
                case Weight.Display: return _variable ? VarDisplaySemibold : (_inter ? "Inter SemiBold" : "Segoe UI Semibold");
                case Weight.Semibold: return _variable ? VarTextSemibold : (_inter ? "Inter SemiBold" : "Segoe UI Semibold");
                default: return _variable ? VarText : (_inter ? "Inter" : "Segoe UI");
            }
        }

        internal static Font GetMono(float sizeInPoints, FontStyle style = FontStyle.Regular)
        {
            string key = "M|" + _monoFamily + "|" + sizeInPoints.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + (int)style;
            Font font;
            if (!_cache.TryGetValue(key, out font))
            {
                font = new Font(_monoFamily, sizeInPoints, style, GraphicsUnit.Point);
                _cache[key] = font;
            }
            return font;
        }

        internal static Font Get(float sizeInPoints, Weight weight, FontStyle extra = FontStyle.Regular)
        {
            string family = FamilyFor(weight);
            extra &= FontStyle.Italic | FontStyle.Underline | FontStyle.Strikeout;
            string key = family + "|" + sizeInPoints.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + (int)extra;

            Font font;
            if (!_cache.TryGetValue(key, out font))
            {
                font = new Font(family, sizeInPoints, extra, GraphicsUnit.Point);
                _cache[key] = font;
            }
            return font;
        }

        /// <summary>Semibold counterpart of a font (replaces synthesized bold).</summary>
        internal static Font Emphasize(Font font)
        {
            return Get(font.SizeInPoints, Weight.Semibold, font.Style);
        }

        /// <summary>Cached equivalent of <c>new Font(font, style)</c>.</summary>
        internal static Font WithStyle(Font font, FontStyle style)
        {
            if (font.Style == style) return font;
            string key = "S|" + font.FontFamily.Name + "|" + font.SizeInPoints.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + (int)style;
            Font result;
            if (!_cache.TryGetValue(key, out result))
            {
                result = new Font(font.FontFamily, font.SizeInPoints, style, GraphicsUnit.Point);
                _cache[key] = result;
            }
            return result;
        }

        static bool IsLegacy(Font f)
        {
            string name = f.FontFamily.Name;
            return name == "Segoe UI" || name == "Segoe UI Semibold"
                || name == "Microsoft Sans Serif" || name == "Tahoma"
                || name == "Arial" || name == "Calibri" || name == "Verdana";
        }

        static bool IsModern(Font f)
        {
            string name = f.FontFamily.Name;
            return name.StartsWith("Segoe UI Variable", StringComparison.Ordinal);
        }

        /// <summary>
        /// Remaps a single control's font. Idempotent: modern or non-Segoe fonts (e.g. Consolas) are left alone.
        /// </summary>
        internal static void Modernize(Control c)
        {
            Font f = c.Font;
            if (f == null || IsModern(f) || !IsLegacy(f)) return;

            bool heavy = f.FontFamily.Name == "Segoe UI Semibold" || f.Bold;
            float size = f.SizeInPoints;
            Weight weight;

            if (heavy && size >= 14f) weight = Weight.Display;
            else if (heavy && WantsEmphasis(c)) weight = Weight.Semibold;
            else weight = Weight.Regular;

            Font target = Get(size, weight, f.Style);
            if (!ReferenceEquals(target, f) &&
                !(target.FontFamily.Name == f.FontFamily.Name && target.Style == f.Style && target.SizeInPoints == size))
            {
                c.Font = target;
            }
        }

        internal static void Modernize(ToolStripItem item)
        {
            Font f = item.Font;
            if (f == null || IsModern(f) || !IsLegacy(f)) return;

            bool heavy = f.FontFamily.Name == "Segoe UI Semibold" || f.Bold;
            Weight weight = heavy && f.SizeInPoints >= 14f
                ? Weight.Display
                : (heavy ? Weight.Semibold : Weight.Regular);
            Font target = Get(f.SizeInPoints, weight, f.Style);
            if (target.FontFamily.Name != f.FontFamily.Name || target.Style != f.Style) item.Font = target;
        }

        static bool WantsEmphasis(Control c)
        {
            if (c is CheckBox || c is RadioButton) return false;
            if (c is ButtonBase || c is TabControl || c is LinkLabel) return true;
            if (c is Label)
            {
                TextRole role = ThemeManager.GetRole(c);
                return role == TextRole.Title || role == TextRole.Accent;
            }
            return false;
        }
    }
}
