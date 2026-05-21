namespace OverlayUtility.App.Styling.Aperture;

/// <summary>
/// Aperture's non-color tokens: spacing, radius, motion, opacity, typography,
/// shadow, icon, sizing, z-layers. Every numeric constant that the design
/// system spec (<c>design/design_tokens.md</c>) lists should live here, not in
/// scattered XAML literals.
///
/// Kept separate from <see cref="AperturePalette"/> because these values are
/// variant-independent — they don't flip with dark/light mode.
/// </summary>
public static class ApertureTokens
{
    // ------------------------------------------------------------------
    // SPACING — multiples of 2, with 4 as the base grain.
    // ------------------------------------------------------------------
    public static class Spacing
    {
        public const double S0 = 0;
        public const double S1 = 2;
        public const double S2 = 4;
        public const double S3 = 8;
        public const double S4 = 12;
        public const double S5 = 16;
        public const double S6 = 24;
        public const double S7 = 32;
        public const double S8 = 48;
    }

    // ------------------------------------------------------------------
    // CORNER RADIUS — concentric: outer shell slightly larger than inner tile.
    // ------------------------------------------------------------------
    public static class Radius
    {
        public const double Sm = 6;
        public const double Md = 12;  // tile
        public const double Lg = 16;  // shell
        public const double Pill = 9999;
    }

    // ------------------------------------------------------------------
    // TYPOGRAPHY — five roles. Sans for labels/body/captions. Mono for values/units.
    // ------------------------------------------------------------------
    public static class Typography
    {
        // Value — primary datum (mono)
        public const double ValueSize = 28;
        public const int ValueWeight = 500;
        public const double ValueLineHeight = 1.05;
        public const double ValueLetterSpacing = -0.01;  // em

        // Label — tile caption (sans, uppercase, letter-spaced)
        public const double LabelSize = 10;
        public const int LabelWeight = 500;
        public const double LabelLineHeight = 1.2;
        public const double LabelLetterSpacing = 0.08;  // em

        // Body — settings text, tooltips
        public const double BodySize = 13;
        public const int BodyWeight = 400;
        public const double BodyLineHeight = 1.5;

        // Caption — timestamps, metadata
        public const double CaptionSize = 11;
        public const int CaptionWeight = 400;
        public const double CaptionLineHeight = 1.3;

        // Unit — the "%" after "68" (mono, smaller than value)
        public const double UnitSize = 14;
        public const int UnitWeight = 400;
        public const double UnitLineHeight = 1.05;
    }

    // ------------------------------------------------------------------
    // MOTION — spring-based, tight parameters. 150-300ms band for most.
    // Never fires on data updates.
    // ------------------------------------------------------------------
    public static class Motion
    {
        // Duration bands (milliseconds)
        public const int HoverDurationMs = 180;
        public const int PressDurationMs = 140;
        public const int AppearDurationMs = 240;
        public const int DismissDurationMs = 200;
        public const int ReorderDurationMs = 260;
        public const int AlertPulseDurationMs = 320;
        public const int CursorGlowDurationMs = 240;

        // Spring parameters — (stiffness, damping, mass). Avalonia 11 does
        // not natively support springs; these values are preserved here so
        // Stage 4's custom easing / animation loops have the ground truth.
        public const double HoverStiffness = 180;
        public const double HoverDamping = 28;
        public const double HoverMass = 1.0;

        public const double PressStiffness = 220;
        public const double PressDamping = 25;
        public const double PressMass = 0.9;

        public const double AppearStiffness = 160;
        public const double AppearDamping = 22;
        public const double AppearMass = 1.0;

        public const double DismissStiffness = 200;
        public const double DismissDamping = 26;
        public const double DismissMass = 1.0;

        public const double ReorderStiffness = 170;
        public const double ReorderDamping = 24;
        public const double ReorderMass = 1.0;

        // Alert pulse has intentionally looser damping to allow a slight
        // overshoot — overshoot is pre-attentively attention-catching,
        // which is what we want when escalating.
        public const double AlertPulseStiffness = 140;
        public const double AlertPulseDamping = 18;
        public const double AlertPulseMass = 1.0;
    }

    // ------------------------------------------------------------------
    // OPACITY — per state.
    // ------------------------------------------------------------------
    public static class Opacity
    {
        public const double ShellRest = 0.72;
        public const double ShellDrag = 0.88;

        public const double TileRest = 0.82;
        public const double TileHover = 0.86;
        public const double TilePress = 0.90;

        public const double ValueFresh = 1.00;
        public const double ValueStale = 0.55;
        public const double Label = 0.85;
        public const double Caption = 0.65;

        public const double RimRest = 0.50;
        public const double RimProximity = 0.75;
        public const double RimActive = 0.90;
        public const double Specular = 0.60;

        public const double ShellReducedTransparency = 0.96;
        public const double TileReducedTransparency = 1.00;
    }

    // ------------------------------------------------------------------
    // SHADOW — three relationships. Static (not adaptive to content below).
    // ------------------------------------------------------------------
    public static class Shadow
    {
        // Shell lifts off backdrop.
        public const double ShellOffsetY = 8;
        public const double ShellBlur = 24;
        public const double ShellAlphaDark = 0.28;
        public const double ShellAlphaLight = 0.12;

        // Tile at rest on shell.
        public const double TileRestOffsetY = 2;
        public const double TileRestBlur = 6;
        public const double TileRestAlphaDark = 0.18;
        public const double TileRestAlphaLight = 0.08;

        // Tile lifted on hover. Reduced from the 6/14 spec because the
        // tile's bottom edge was getting clipped against the shell's
        // rounded mask when the shadow extended too far below. The lift
        // cue still reads thanks to the scale transform; the shadow now
        // contributes weight without escaping the shell.
        public const double TileHoverOffsetY = 3;
        public const double TileHoverBlur = 9;
        public const double TileHoverAlphaDark = 0.30;
        public const double TileHoverAlphaLight = 0.16;
    }

    // ------------------------------------------------------------------
    // ICONS — Lucide family, inheriting text color.
    // ------------------------------------------------------------------
    public static class Icon
    {
        public const double SizeSm = 14;
        public const double SizeMd = 16;
        public const double SizeLg = 20;
        public const double StrokeWidth = 1.5;
    }

    // ------------------------------------------------------------------
    // DIMENSIONS — toolbar form factor (2026-04-27).
    // Compact target shell ≈ 80px tall (Chrome toolbar+bookmarks band).
    // Standard target shell ≈ 160px tall (≈ 2× compact).
    // The actual layout numbers live in OverlayLayoutMetrics; these
    // constants are the documented contract surface for design docs.
    // ------------------------------------------------------------------
    public static class Dimensions
    {
        public const double CompactTileWidth = 96;
        public const double CompactTileHeight = 60;
        public const double StandardTileWidth = 132;
        public const double StandardTileHeight = 124;

        public const double CompactShellHeight = 84;
        public const double StandardShellHeight = 156;
        public const double CompactShellPaddingV = 12;
        public const double StandardShellPaddingV = 16;
        public const double ShellPaddingH = 20;

        public const double ShellEdgeSafeMargin = 12;
    }

    // ------------------------------------------------------------------
    // Z-LAYERS — conceptual ordering; not CSS z-index.
    // ------------------------------------------------------------------
    public static class ZLayer
    {
        public const int Shell = 1;
        public const int TileRest = 2;
        public const int TileHover = 3;
        public const int TileDrag = 4;
        public const int Specular = 5;
        public const int Tooltip = 10;
    }
}
