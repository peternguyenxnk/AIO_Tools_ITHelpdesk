# AIO Tools IT Helpdesk — Design System & Aesthetics Direction

Status: final-review proposal + safe polish implemented locally in v1.0.3 Preview
(2026-12-19), pending CI + Windows screenshot smoke test. This document is the
single reference for future UI work; code tokens live in
`Optimizer/Theme/Palette.cs` , `Optimizer/Theme/Typography.cs` and
`Optimizer/Controls/PanelUi.cs` . No rendering hack may contradict it without an
owner-approved batch and a Build Issues Log entry.

## 1. Color system

- **Semantic tokens only.** Panels never hard-code surface/text colors; they use
`Palette` (`WindowBg`, `Sidebar` , `Layer1/2` , `ControlFill/Hover/Pressed` ,
`InputFill` , `Stroke/StrokeStrong` , `TextPrimary/Secondary/Disabled` ,
`Accent/AccentHover/AccentPressed/AccentText/OnAccent` , `Selection` ).
- **Severity tokens:** `Success` (PASS/OK/HEALTHY), `Warning`
(WARN/REVIEW/SKIPPED), `Danger` (FAIL/CRITICAL), `Info` (INFO only — it must
not share the warning amber, or informational rows read as problems).
`PanelUi.StatusColor` and gauge thresholds (amber ≥75 %, red ≥90 %) are the
only severity mapping; new panels reuse them.
- **Module accents** (`ModuleKind` + `Palette.ModuleColor` , contrast-checked
≥3:1 against `Layer1` ): Overview = user accent, Hardening = sky,
Security = violet, Monitoring = emerald, Utilities = amber,
Reporting = pink. Used for: sidebar selected bar + glyph, panel category
chip (`PanelUi.Header(..., module)`), chart series identity. Never for body
text, never as the only status signal (always pair with a text label).
- **Light/dark:** every token has a light and a dark value; dark is the
Obsidian/Slate palette (`#14171F` window, `#0F1219` sidebar). Accent text is
contrast-ensured (`ColorMath.EnsureContrast`, 4.5:1 for text, 3:1 for
large/graphic accents). User-chosen accent stays respected.

## 2. Typography scale

Segoe UI Variable (Win11) → Inter → Segoe UI; mono = Cascadia/JetBrains/Consolas
(`Typography`). Scale: display 17–21 pt (panel title, gauge value), section
13–16 pt, **body ≥10 pt**, caption/chip 9–9.5 pt, mono log 9.5 pt. Nothing
below 9 pt. Semibold for titles/buttons/selected nav; regular for body;
synthesized bold is replaced by the semibold family. Tab/sidebar titles are
single-line with end-ellipsis plus tooltip when collapsed/truncated — never
wrapped into two lines that shift layout.

## 3. Layout, cards, elevation

- Full-width balance: content docks/fills; last list column stretches
(`PanelUi.StretchLastColumn`); no fixed-width white strips on wide windows.
- Cards: radius 12 (`Palette.CardRadius`), controls/chips radius 6–7
(`Palette.ControlRadius`), 1 px `Stroke` border, subtle accent-tinted
gradient only on metric cards. WinForms has no real shadow: fake elevation =
border + one-step-lighter fill, never layered transparent bitmaps.
- Spacing on a 4 px grid (DPI-scaled via `Draw.SI` ); panel padding 12–16 px;
toolbar buttons 34 px high, 8 px gaps, wrap instead of clipping.
- Sidebar: 240 px expanded / 56 px collapsed, 40 px items, pinned menu button,
mouse-wheel scrolling with a thin thumb, keyboard Up/Down keeps the selected
item visible. Order: Overview → Hardening → Security → Monitoring →
Utilities → Reporting → Options.

## 4. Iconography

One glyph set (`SidebarNav.Glyph`, 16 px grid, 1.3 px round-cap strokes),
drawn in `TextPrimary` , module color when selected. Every tab gets a glyph
(no default-placeholder tabs). App icon (`optimizer.ico`) and in-app
`LogoArt` mask stay in sync. No emoji as UI icons; no mixed icon fonts.

## 5. Micro-animation & performance

- Allowed: hover/pressed fill change, selected-bar, gauge value updates on the
existing 1 s sampling timer, sparkline redraw. All owner-drawn controls are
double-buffered; paint allocates brushes/pens in `using` scopes only.
- Not allowed without a verified batch: per-frame animation timers, opacity
fades on child panels, `SetWindowRgn` /layered-window hacks, blur/acrylic
P/Invoke. Sampling stays off the UI thread; UI updates marshal through
`PanelUi.Ui` (queued until handle creation, never dropped).

## 6. Empty, loading, error states

- Empty list/table: one secondary-text sentence saying what will appear and
which button produces it (never a blank grid). Loading: status label +
disabled action buttons + `WaitCursor` only on the panel, never a frozen
window. Error: status chip FAIL/ERROR + log line with the exception message,
secrets redacted; the app never claims success it did not verify.
- N/A is a first-class state: `—` value + reason text (sensor not exposed,
not installed, not verifiable), excluded from scores with the exclusion
printed beside the score.

## 7. Charts

Severity bars: hatched warn/crit zones, amber→red gradient past thresholds,
value + unit always printed. Sparklines: 60 samples, translucent fill under a
1.8 px round-join line, last-point dot, baseline always drawn. Dual charts
share a time axis and label both series; GiB primary units, decimal GB stated
once. Chart colors = module accent or severity token, nothing else.

## 8. Implemented in the 1.0.3 final review (safe polish)

Semantic `Success/Warning/Info` tokens + `ModuleKind` /`ModuleColor` +
geometry tokens in `Palette` ; `PanelUi.StatusColor` on tokens (INFO ≠ WARN),
body fonts lifted to ≥10 pt (combo/check/list-header), gauge detail 9.5 pt,
module-aware header chip; sidebar scrolling (wheel + thumb + keyboard
ensure-visible + clip under pinned menu) and module-colored selected
bar/glyph; logical tab reorder at startup; Cloud tab glyph; status-bar font
8.5 → 9.5 pt; EN/VN tab keys for Alerts/Software/Playbooks.

Utilities batch (2026-12-19, pending CI + screenshot smoke): the new
Utilities tab uses the amber module accent (`ModuleKind.Utilities`) on the
sidebar bar/glyph and the `PanelUi.Header(..., ModuleKind.Utilities)` chip,
with one `MoonTabs` sub-tab per feature (PDF Tools / Screenshot /
Compression). No new colors, fonts, timers or rendering hacks were added;
the screenshot region overlay is a plain borderless form over a dimmed
frozen capture (no layered-window/blur P/Invoke).

## 9. Future (owner-approved batches only)

Group headers inside the sidebar, animated gauge interpolation on the
existing timer, card hover elevation, per-module header gradient, high-DPI
screenshot pass at 100/125/150 %, RTL layout review with native speakers.
Each needs Windows screenshot evidence before/after.

## 10. Anti-overlap / anti-clip prevention (2026-12-19)

Root cause of the recurring clipped/overlapping text (Integrator Fonts
preview 'The...' cut with huge blank, General cards, License rows):
absolute bounds that ignore measured text size (preview was
`pw x listH-28` / fixed 100 px at fixed 16 pt with no re-layout on
font change), and an `AutoSize` label placed with absolute bounds
ignores the allocated
width/height and sizes to its single-line preferred size, so it clips
at the card edge or runs under its neighbour; fixed-height rows/boxes
(fixed 24/28 px caption offsets, fixed 100 px preview, fixed-height
cards) clip wrapped text at 150-200 % DPI or with long VN strings;
and `Dock=Fill` inside an AutoSize row collapses to 0 height.

Rules for every panel:

- Never place an `AutoSize` label without a `MaximumSize` width cap;
  allocate its measured wrapped height
  (`GetPreferredSize(new Size(width, 0))` or
  `PanelUi.PreferredTextHeight(control, width)`), never a fixed height.
- The measured bottom of one element drives the next element's top;
  no assumed caption/header offsets.
- Font previews and other user-font text use a bounded size
  (Integrator Fonts: 16 pt wide / 14 pt / 12 pt floor, stepping down
  when the measured wrapped height is excessive) so decorative or
  symbol fonts shrink instead of clipping. Preview text is
  `TextPrimary` on the card surface in both light and dark themes.
- A list/card may fill available height only up to a cap; measured
  content taller than the cap grows the card and the page scrolls —
  scrolling happens only when measured content actually needs it.
- End each manual layout pass with
  `PanelUi.AuditGeometry(card, "Panel.Name")` (log-only, never moves
  controls): it flags children outside the parent, overlapping
  siblings, and wrapped text taller than its allocation, once per
  distinct issue. Pass `allowOverlap` (or `Tag = "overlay"`) only for
  intentional overlays such as an empty-state label over a list.
  `PanelUi.AssertGeometry` adds a `Debug.Assert` for development.

Banned patterns in new/changed layout code: fixed-height text rows,
absolute bounds for wrapping text, `AutoSize` without `MaximumSize`,
`Dock=Fill` in AutoSize rows, and height arithmetic that ignores the
measured height of the element above. Existing instances outside a
batch's owned files are reported, not silently rewritten.

Status: implemented locally in Integrator Fonts + `PanelUi` guard;
pending CI + Windows screenshot smoke (100/150 % DPI, light/dark,
wide and stacked widths, a decorative font selected). No Windows
verification is claimed until that smoke passes.
