using System;
using System.Drawing;

namespace Optimizer {
    /// <summary>
    /// Semantic color tokens modelled after the Windows 11 (Fluent) design language.
    /// </summary>
    /// <summary>Sidebar/panel feature families, in navigation order (Overview first).</summary>
    public enum ModuleKind { Overview, Hardening, Security, Monitoring, Maintenance, Reporting, Utilities }

    public sealed class Palette {
        // Fluent Enterprise Studio default accent (Royal Blue #2563EB)
        internal static readonly Color DefaultAccent = Color.FromArgb(37, 99, 235);

        public ThemeMode Mode { get; private set; }
        public bool IsDark { get { return Mode == ThemeMode.Dark; } }

        public Color WindowBg { get; private set; }
        public Color Sidebar { get; private set; }
        public Color Layer1 { get; private set; }
        public Color Layer1Hover { get; private set; }
        public Color Layer2 { get; private set; }
        public Color ControlFill { get; private set; }
        public Color ControlHover { get; private set; }
        public Color ControlPressed { get; private set; }
        public Color InputFill { get; private set; }
        public Color Stroke { get; private set; }
        public Color StrokeStrong { get; private set; }
        public Color TextPrimary { get; private set; }
        public Color TextSecondary { get; private set; }
        public Color TextDisabled { get; private set; }
        public Color Accent { get; private set; }
        public Color AccentHover { get; private set; }
        public Color AccentPressed { get; private set; }
        public Color AccentText { get; private set; }
        public Color OnAccent { get; private set; }
        public Color Selection { get; private set; }
        public Color ToggleOff { get; private set; }
        // One toggle language everywhere (General redesign 2026-12-19):
        // ON is always this Fluent blue, OFF always neutral slate -
        // never the user accent (purple) or a black knob, in either theme.
        public Color ToggleOn { get; private set; }
        public Color ToggleOnHover { get; private set; }
        public Color ToggleOnPressed { get; private set; }
        public Color ToggleOnText { get; private set; }
        public Color ToggleOnKnob { get; private set; }
        public Color ToggleOffTrack { get; private set; }
        public Color ToggleOffKnob { get; private set; }
        public Color Danger { get; private set; }
        // Semantic severity tokens (final review 1.0.3): one source for PASS/WARN/INFO
        // everywhere instead of per-panel literals. Danger above is the FAIL token.
        public Color Success { get; private set; }
        public Color Warning { get; private set; }
        public Color Info { get; private set; }

        // Shared geometry tokens: cards 12, controls/chips 6-7 (see docs/DESIGN_SYSTEM.md).
        internal const int CardRadius = 12;
        internal const int ControlRadius = 6;

        /// <summary>Feature-family accent, contrast-checked against Layer1 for text use.</summary>
        internal Color ModuleColor(ModuleKind kind)
        {
            Color raw;
            switch (kind)
            {
                case ModuleKind.Hardening: raw = Color.FromArgb(56, 189, 248); break;   // sky
                case ModuleKind.Security: raw = Color.FromArgb(167, 139, 250); break;   // violet
                case ModuleKind.Monitoring: raw = Color.FromArgb(52, 211, 153); break;  // emerald
                case ModuleKind.Utilities: raw = Color.FromArgb(251, 191, 36); break;   // amber
                case ModuleKind.Maintenance: raw = Color.FromArgb(45, 212, 191); break; // teal
                case ModuleKind.Reporting: raw = Color.FromArgb(244, 114, 182); break;  // pink
                default: raw = Accent; break;                                            // Overview = user accent
            }
            return ColorMath.EnsureContrast(raw, Layer1, 3.0, IsDark ? Color.White : Color.Black);
        }

        internal static Palette Create(ThemeMode mode, Color accent)
        {
            if (accent.IsEmpty || accent.A == 0) accent = DefaultAccent;
            accent = Color.FromArgb(255, accent);
            // Project-wide color harmony rule: replace legacy red/crimson accent
            // with unified Royal Blue (#2563EB) so red is reserved strictly for true FAIL/Danger states.
            if (accent.R > 165 && accent.R > accent.B + 35 && accent.R > accent.G + 35)
                accent = DefaultAccent;

            Palette p = new Palette { Mode = mode, Accent = accent };
            p.OnAccent = ColorMath.Contrast(accent, Color.Black) >= ColorMath.Contrast(accent, Color.White) ? Color.Black : Color.White;
            Color accentStateTarget = p.OnAccent == Color.White ? Color.Black : Color.White;

            if (mode == ThemeMode.Light)
            {
                // Style 1: Fluent Enterprise Studio (Light-First Pro)
                // Clean soft canvas, crisp white cards with subtle 1px hairlines,
                // high-contrast slate typography and unified Royal Blue accent.
                p.WindowBg = Color.FromArgb(245, 247, 250);        // #F5F7FA
                p.Sidebar = Color.FromArgb(238, 242, 246);         // #EEF2F6
                p.Layer1 = Color.FromArgb(255, 255, 255);          // #FFFFFF
                p.Layer1Hover = Color.FromArgb(248, 250, 252);     // #F8FAFC
                p.Layer2 = Color.FromArgb(241, 245, 249);          // #F1F5F9
                p.ControlFill = Color.FromArgb(255, 255, 255);     // #FFFFFF
                p.ControlHover = Color.FromArgb(241, 245, 249);    // #F1F5F9
                p.ControlPressed = Color.FromArgb(226, 232, 240);  // #E2E8F0
                p.InputFill = Color.FromArgb(255, 255, 255);       // #FFFFFF
                p.Stroke = Color.FromArgb(226, 232, 240);          // #E2E8F0
                p.StrokeStrong = Color.FromArgb(203, 213, 225);    // #CBD5E1
                p.TextPrimary = Color.FromArgb(15, 23, 42);        // #0F172A
                p.TextSecondary = Color.FromArgb(71, 85, 105);     // #475569
                p.TextDisabled = Color.FromArgb(148, 163, 184);    // #94A3B8
                p.Selection = Color.FromArgb(239, 246, 255);       // #EFF6FF
                p.ToggleOff = Color.FromArgb(203, 213, 225);       // #CBD5E1
                p.ToggleOn = Color.FromArgb(37, 99, 235);          // #2563EB
                p.ToggleOnHover = Color.FromArgb(29, 78, 216);     // #1D4ED8
                p.ToggleOnPressed = Color.FromArgb(30, 64, 175);   // #1E40AF
                p.ToggleOnText = Color.FromArgb(37, 99, 235);      // #2563EB
                p.ToggleOnKnob = Color.White;
                p.ToggleOffTrack = Color.FromArgb(203, 213, 225);  // #CBD5E1
                p.ToggleOffKnob = Color.White;
                p.Danger = Color.FromArgb(220, 38, 38);            // #DC2626
                p.Success = Color.FromArgb(22, 101, 52);           // #166534
                p.Warning = Color.FromArgb(146, 64, 14);           // #92400E
                p.Info = Color.FromArgb(3, 105, 161);              // #0369A1
                p.AccentHover = ColorMath.Blend(accent, accentStateTarget, 0.10);
                p.AccentPressed = ColorMath.Blend(accent, accentStateTarget, 0.20);
                p.AccentText = ColorMath.EnsureContrast(accent, p.Layer1, 4.5, Color.Black);
            }
            else
            {
                // Style 2: Obsidian Cyber-Ops (Dark-First Pro)
                // 3-layer Obsidian depth with crisp Linear-style borders and Electric Cyan accent.
                p.WindowBg = Color.FromArgb(16, 21, 32);           // #101520
                p.Sidebar = Color.FromArgb(11, 15, 23);            // #0B0F17
                p.Layer1 = Color.FromArgb(22, 29, 43);             // #161D2B
                p.Layer1Hover = Color.FromArgb(28, 37, 54);        // #1C2536
                p.Layer2 = Color.FromArgb(19, 26, 39);             // #131A27
                p.ControlFill = Color.FromArgb(28, 37, 54);        // #1C2536
                p.ControlHover = Color.FromArgb(36, 48, 69);       // #243045
                p.ControlPressed = Color.FromArgb(19, 26, 39);     // #131A27
                p.InputFill = Color.FromArgb(13, 18, 28);          // #0D121C
                p.Stroke = Color.FromArgb(36, 48, 69);             // #243045
                p.StrokeStrong = Color.FromArgb(54, 71, 102);      // #364766
                p.TextPrimary = Color.FromArgb(241, 245, 249);     // #F1F5F9
                p.TextSecondary = Color.FromArgb(148, 163, 184);   // #94A3B8
                p.TextDisabled = Color.FromArgb(100, 116, 139);    // #64748B
                p.Selection = Color.FromArgb(19, 37, 58);          // #13253A
                p.ToggleOff = Color.FromArgb(51, 65, 85);          // #334155
                p.ToggleOn = Color.FromArgb(2, 132, 199);          // #0284C7
                p.ToggleOnHover = Color.FromArgb(14, 165, 233);    // #0EA5E9
                p.ToggleOnPressed = Color.FromArgb(3, 105, 161);   // #0369A1
                p.ToggleOnText = Color.FromArgb(56, 189, 248);     // #38BDF8
                p.ToggleOnKnob = Color.FromArgb(240, 249, 255);    // #F0F9FF
                p.ToggleOffTrack = Color.FromArgb(30, 41, 59);     // #1E293B
                p.ToggleOffKnob = Color.FromArgb(148, 163, 184);   // #94A3B8
                p.Danger = Color.FromArgb(251, 113, 133);          // #FB7185
                p.Success = Color.FromArgb(52, 211, 153);          // #34D399
                p.Warning = Color.FromArgb(251, 191, 36);          // #FBBF24
                p.Info = Color.FromArgb(56, 189, 248);             // #38BDF8
                p.AccentHover = ColorMath.Blend(accent, accentStateTarget, 0.12);
                p.AccentPressed = ColorMath.Blend(accent, accentStateTarget, 0.22);
                p.AccentText = ColorMath.EnsureContrast(accent, p.Layer1, 4.5, Color.White);
            }

            return p;
        }
    }

    public static class ColorMath {
        internal static Color Blend(Color from, Color to, double amount)
        {
            amount = Math.Max(0, Math.Min(1, amount));
            return Color.FromArgb(
                (int)Math.Round(from.R + (to.R - from.R) * amount),
                (int)Math.Round(from.G + (to.G - from.G) * amount),
                (int)Math.Round(from.B + (to.B - from.B) * amount));
        }

        internal static double Luminance(Color c)
        {
            return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
        }

        private static double Channel(int value)
        {
            double v = value / 255.0;
            return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        internal static double Contrast(Color a, Color b)
        {
            double la = Luminance(a), lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        /// <summary>
        /// Moves a color towards <paramref name="direction"/> until it reaches the requested contrast against the background.
        /// </summary>
        internal static Color EnsureContrast(Color c, Color background, double ratio, Color direction)
        {
            Color result = c;
            for (int i = 1; i <= 20 && Contrast(result, background) < ratio; i++)
            {
                result = Blend(c, direction, i * 0.05);
            }
            return result;
        }
    }
}
