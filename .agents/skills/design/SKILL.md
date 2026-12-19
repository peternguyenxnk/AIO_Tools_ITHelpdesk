---
name: design
description: >-
  UI/UX Design System skill (/design) for AIO Tools IT Helpdesk (C# WinForms .NET Framework 4.8).
  Provides two production-ready frontend design styles — Style 1: Fluent Enterprise Studio (Light-First Pro)
  and Style 2: Obsidian Cyber-Ops (Dark-First Pro) — with exact color tokens, GDI+ control specs,
  grouped sidebar/card geometry, responsive anti-clip layout rules, and strict frontend-only safety guardrails.
---

# AIO Tools IT Helpdesk — `/design` Skill

Use this skill whenever designing, restyling, auditing, or upgrading the WinForms frontend of **AIO Tools IT Helpdesk**.

## Ironclad Frontend-Only Safety Rules (100% Mandatory)

1. **Allowed Frontend Files ONLY:**
   - `Optimizer/Theme/Palette.cs`, `ThemeManager.cs`, `Typography.cs`, `WindowChrome.cs`, `TextBoxChrome.cs`, `GlyphTint.cs`
   - `Optimizer/Controls/SidebarNav.cs`, `ToggleCard.cs`, `MoonToggle.cs`, `ToggleCatalogPanel.cs`, `PanelUi.cs`, `LayoutPanels.cs`, `FluentButton.cs`, `ModernTabControls.cs`, `MoonMenuRenderer.cs`
   - Visual chrome / header / status bar styling in `Optimizer/Forms/MainForm.cs` (layout/paint only).
2. **Strictly Forbidden (Never Modify Logic/Execution):**
   - All `*Helper.cs`, `OptimizeHelper.cs`, `ToggleCatalog.cs`, `ToggleStateReader.cs`, `SilentOps.cs`, `CisBenchmarkHelper.cs`, `YaraScannerHelper.cs`, `Models/*`, `Program.cs`.
   - Never rename or remove public control properties, event handlers (`ToggleClicked`, `CheckedChanged`, etc.), `Tag` values, Registry/System logic, or VN/EN localization keys.
   - Always preserve `PinStandardFonts()` and DPI scaling (`Draw.SI`).
3. **C# / .NET Framework 4.8 Compatibility:**
   - Write strictly **C# 7.3 compatible** code (no `using var`, no target-typed `new()`, no switch expressions, no file-scoped namespaces).
   - No external NuGet UI libraries; use pure GDI+ (`SmoothingMode.AntiAlias`, `OptimizedDoubleBuffer`) and always wrap `Brush`/`Pen`/`GraphicsPath` in `using` blocks.
   - Never add per-frame animation timers or layered-window/acrylic P/Invoke hacks.

---

## Style 1: Fluent Enterprise Studio (Light-First Pro)

**Inspiration:** Windows 11 Dev Home × Stripe Dashboard × macOS System Settings.
**Best for:** Clean, trustworthy, high-craft Enterprise IT workstations and executive demos.

### Color Tokens (Light Mode)
| Token | Hex | RGB | Usage |
| :--- | :--- | :--- | :--- |
| `WindowBg` | `#F5F7FA` | `(245, 247, 250)` | Main content canvas |
| `Sidebar` | `#EEF2F6` | `(238, 242, 246)` | Left navigation rail & status bar |
| `Layer1` | `#FFFFFF` | `(255, 255, 255)` | Grouped card surface |
| `Layer1Hover` | `#F8FAFC` | `(248, 250, 252)` | Subtle row hover |
| `Layer2` | `#F1F5F9` | `(241, 245, 249)` | Secondary surface / divider hairline |
| `Stroke` | `#E2E8F0` | `(226, 232, 240)` | Crisp 1px card & control border |
| `StrokeStrong` | `#CBD5E1` | `(203, 213, 225)` | Hover border / strong divider |
| `TextPrimary` | `#0F172A` | `(15, 23, 42)` | Titles & primary labels |
| `TextSecondary` | `#475569` | `(71, 85, 105)` | Subtitles & secondary metadata |
| `TextDisabled` | `#94A3B8` | `(148, 163, 184)` | Obsolete / muted captions |
| `Accent` (Default) | `#2563EB` | `(37, 99, 235)` | Unified Royal Blue accent |
| `AccentHover` | `#1D4ED8` | `(29, 78, 216)` | Primary hover |
| `Selection` | `#EFF6FF` | `(239, 246, 255)` | Soft accent tint |
| `ToggleOn` | `#2563EB` | `(37, 99, 235)` | Active switch track |
| `ToggleOffTrack` | `#CBD5E1` | `(203, 213, 225)` | Inactive switch track |
| `ToggleOffKnob` | `#FFFFFF` | `(255, 255, 255)` | Clean white knob |
| `Success` | `#166534` | `(22, 101, 52)` | Pass / Admin badge text |
| `Warning` | `#92400E` | `(146, 64, 14)` | Caution / review |
| `Danger` | `#DC2626` | `(220, 38, 38)` | Fail / critical |

### Signature Visual Details
- **Unified Accent Discipline:** Page header title is `TextPrimary` (`#0F172A`) paired with an Accent icon in a soft tinted 8px rounded badge (`#EFF6FF` fill, `#BFDBFE` border) — never clash icon color vs. title color.
- **Monochrome Grouped Sidebar:** Group tabs by `ModuleKind` (`OVERVIEW`, `HARDENING`, `SECURITY`, `MONITORING`, `UTILITIES`, `REPORTING`) with subtle uppercase section headers (`8.5pt Semibold`, `#64748B`). Unselected icons are neutral slate (`#64748B`); active item gets a crisp white pill (`#FFFFFF` + 1px `#DCE4F0` border), accent icon (`#2563EB`), and a 3px rounded left accent indicator.
- **Grouped Surface Cards:** Rows within a section feel cohesive — `10px` radius, `1px` `#E2E8F0` border, clean `44-48px` row height, subtle left accent bar (`2.5px`) when ON.
- **Slim Pro Switch (`MoonToggle`):** `40x22` logical px pill track, `16px` smooth white knob, no noisy `"OFF"` text when inactive; crisp `"ON"` label in Accent color only when enabled (or `"OBSOLETE"` when disabled).
- **Engineering Status Bar:** Monospace (`Typography.GetMono`) for OS, arch, `.NET`, and `Host`; semantic green pill badge for `Administrator`.

---

## Style 2: Obsidian Cyber-Ops (Dark-First Pro)

**Inspiration:** Linear × Raycast × Modern SOC / Security Console.
**Best for:** Security-focused SysAdmin workflows (YARA Scanner, CIS Benchmark, Secure Erase, Execution Control) and deep dark-mode workspaces.

### Color Tokens (Dark Mode)
| Token | Hex | RGB | Usage |
| :--- | :--- | :--- | :--- |
| `Sidebar` | `#0B0F17` | `(11, 15, 23)` | Deepest navigation layer |
| `WindowBg` | `#101520` | `(16, 21, 32)` | Main canvas layer |
| `Layer1` | `#161D2B` | `(22, 29, 43)` | Elevated card surface |
| `Layer1Hover` | `#1C2536` | `(28, 37, 54)` | Row hover fill |
| `Layer2` | `#131A27` | `(19, 26, 39)` | Nested panel surface |
| `InputFill` | `#0D121C` | `(13, 18, 28)` | Command/filter input background |
| `Stroke` | `#243045` | `(36, 48, 69)` | Subtle Linear-style 1px border |
| `StrokeStrong` | `#364766` | `(54, 71, 102)` | Hover / focus border |
| `TextPrimary` | `#F1F5F9` | `(241, 245, 249)` | Crisp primary text |
| `TextSecondary` | `#94A3B8` | `(148, 163, 184)` | Secondary descriptions |
| `TextDisabled` | `#64748B` | `(100, 116, 139)` | Muted / obsolete text |
| `Accent` (Default) | `#38BDF8` | `(56, 189, 248)` | Electric Cyan signature accent |
| `Selection` | `#13253A` | `(19, 37, 58)` | Active pill tint |
| `ToggleOn` | `#0284C7` | `(2, 132, 199)` | Active switch track (with `#38BDF8` rim) |
| `ToggleOffTrack` | `#1E293B` | `(30, 41, 59)` | Inactive dark track |
| `ToggleOffKnob` | `#94A3B8` | `(148, 163, 184)` | Slate knob |
| `Success` | `#34D399` | `(52, 211, 153)` | Emerald pass / Admin badge |
| `Warning` | `#FBBF24` | `(251, 191, 36)` | Amber warning |
| `Danger` | `#FB7185` | `(251, 113, 133)` | Rose critical |

### Signature Visual Details
- **3-Layer Obsidian Depth:** Sidebar (`#0B0F17`) → Canvas (`#101520`) → Card (`#161D2B`), separated by crisp `#243045` 1px borders.
- **Monochrome Silver Icons + Cyan Active Glow:** Unselected sidebar icons use `#7C8BA1`; active item lights up with `#152234` pill, `#223A58` border, `#38BDF8` icon + 3px left bar.
- **Active Row Telemetry Cue:** Enabled toggle rows get a subtle `#38BDF8` 2.5px left accent strip and soft tint (`rgba(56, 189, 248, 0.05)`) so active hardening policies pop immediately on scan.

---

## Layout & Anti-Clip Engineering Checklist

1. **Responsive 2-Column Auto-Fit (`ToggleCatalogPanel` / `LayoutPanels`):**
   - Always compute available width from `ClientSize.Width - SystemInformation.VerticalScrollBarWidth - padding` so the right column **never** overflows or clips toggle switches.
   - Use 2 equal columns (`50% / 50%` with `16-20px` gutter) when viewport width >= `960px` logical; collapse cleanly to 1 full-width column when narrower.
2. **Typography Hierarchy (`Typography.cs`):**
   - Page Title: `17-18pt Display/Semibold`, `TextPrimary` (never discordant red/rainbow).
   - Section Header: `10-11pt Semibold` uppercase or `12-13pt Semibold`, `TextSecondary` / `TextPrimary`.
   - Row Label: `10pt Semibold`, `TextPrimary`.
   - Switch / Badge / Status: `9pt Semibold` or `Typography.GetMono(9f)`.
3. **Verification Before Completion:**
   - Confirm zero modifications to backend `*Helper.cs` or execution logic (`git diff --stat`).
   - Confirm all GDI+ objects are in `using` blocks and C# 7.3 syntax is clean.
