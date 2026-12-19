using System;
using System.Drawing;

namespace Optimizer {
    /// <summary>
    /// Semantic color tokens modelled after the Windows 11 (Fluent) design language.
    /// </summary>
    /// <summary>Sidebar/panel feature families, in navigation order (Overview first).</summary>
    public enum ModuleKind { Overview, Hardening, Security, Monitoring, Utilities, Reporting }

    public sealed class Palette {
        internal static readonly Color DefaultAccent = Color.FromArgb(56, 189, 248);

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
                case ModuleKind.Reporting: raw = Color.FromArgb(244, 114, 182); break;  // pink
                default: raw = Accent; break;                                            // Overview = user accent
            }
            return ColorMath.EnsureContrast(raw, Layer1, 3.0, IsDark ? Color.White : Color.Black);
        }

        internal static Palette Create(ThemeMode mode, Color accent)
        {
            if (accent.IsEmpty || accent.A == 0) accent = DefaultAccent;
            accent = Color.FromArgb(255, accent);

            Palette p = new Palette { Mode = mode, Accent = accent };
            p.OnAccent = ColorMath.Contrast(accent, Color.Black) >= ColorMath.Contrast(accent, Color.White) ? Color.Black : Color.White;
            Color accentStateTarget = p.OnAccent == Color.White ? Color.Black : Color.White;

            if (mode == ThemeMode.Light)
            {
                // Light modern (owner 2026-12-19): soft blue-grey
                // window, white cards, dark slate text - contrast
                // checked pairs (TextPrimary/WindowBg > 12:1,
                // TextSecondary/Layer1 > 6:1).
                p.WindowBg = Color.FromArgb(246, 248, 252);
                p.Sidebar = Color.FromArgb(237, 241, 247);
                p.Layer1 = Color.FromArgb(255, 255, 255);
                p.Layer1Hover = Color.FromArgb(241, 245, 249);
                p.Layer2 = Color.FromArgb(248, 250, 252);
                p.ControlFill = Color.FromArgb(255, 255, 255);
                p.ControlHover = Color.FromArgb(241, 245, 249);
                p.ControlPressed = Color.FromArgb(226, 232, 240);
                p.InputFill = Color.FromArgb(255, 255, 255);
                p.Stroke = Color.FromArgb(148, 163, 184);
                p.StrokeStrong = Color.FromArgb(100, 116, 139);
                p.TextPrimary = Color.FromArgb(15, 23, 42);
                p.TextSecondary = Color.FromArgb(71, 85, 105);
                p.TextDisabled = Color.FromArgb(100, 116, 139);
                p.Selection = Color.FromArgb(219, 234, 254);
                p.ToggleOff = Color.FromArgb(100, 116, 139);
                p.ToggleOn = Color.FromArgb(15, 108, 189);
                p.ToggleOnHover = Color.FromArgb(14, 94, 166);
                p.ToggleOnPressed = Color.FromArgb(12, 80, 143);
                p.ToggleOnText = Color.FromArgb(12, 80, 143);
                p.ToggleOnKnob = Color.White;
                p.ToggleOffTrack = Color.FromArgb(226, 232, 240);
                p.ToggleOffKnob = Color.FromArgb(71, 85, 105);
                p.Danger = Color.FromArgb(196, 43, 28);
                p.Success = Color.FromArgb(22, 101, 52);
                p.Warning = Color.FromArgb(146, 64, 14);
                p.Info = Color.FromArgb(3, 105, 161);
                p.AccentHover = ColorMath.Blend(accent, accentStateTarget, 0.10);
                p.AccentPressed = ColorMath.Blend(accent, accentStateTarget, 0.20);
                p.AccentText = ColorMath.EnsureContrast(accent, p.Layer1, 4.5, Color.Black);
            }
            else
            {
                // Pro Obsidian / Slate Dark Theme for IT Helpdesk & Engineering UI
                p.WindowBg = Color.FromArgb(20, 23, 31);        // #14171F
                p.Sidebar = Color.FromArgb(15, 18, 25);         // #0F1219
                p.Layer1 = Color.FromArgb(27, 32, 44);          // #1B202C
                p.Layer1Hover = Color.FromArgb(35, 42, 57);     // #232A39
                p.Layer2 = Color.FromArgb(23, 27, 38);          // #171B26
                p.ControlFill = Color.FromArgb(35, 42, 57);     // #232A39
                p.ControlHover = Color.FromArgb(45, 54, 72);    // #2D3648
                p.ControlPressed = Color.FromArgb(27, 33, 46);  // #1B212E
                p.InputFill = Color.FromArgb(17, 21, 30);       // #11151E
                p.Stroke = Color.FromArgb(45, 54, 72);          // #2D3648
                p.StrokeStrong = Color.FromArgb(71, 85, 105);   // #475569
                p.TextPrimary = Color.FromArgb(241, 245, 249);  // #F1F5F9
                p.TextSecondary = Color.FromArgb(148, 163, 184);// #94A3B8
                p.TextDisabled = Color.FromArgb(100, 116, 139); // #64748B
                p.Selection = Color.FromArgb(38, 53, 77);       // #26354D
                p.ToggleOff = Color.FromArgb(148, 163, 184);   // #94A3B8
                p.ToggleOn = Color.FromArgb(76, 194, 255);
                p.ToggleOnHover = Color.FromArgb(110, 207, 255);
                p.ToggleOnPressed = Color.FromArgb(56, 170, 235);
                p.ToggleOnText = Color.FromArgb(125, 211, 252);
                p.ToggleOnKnob = Color.FromArgb(8, 47, 73);
                p.ToggleOffTrack = Color.FromArgb(30, 41, 59);
                p.ToggleOffKnob = Color.FromArgb(203, 213, 225);
                p.Danger = Color.FromArgb(248, 113, 113);       // #F87171
                p.Success = Color.FromArgb(74, 222, 128);
                p.Warning = Color.FromArgb(251, 191, 36);
                p.Info = Color.FromArgb(56, 189, 248);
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
