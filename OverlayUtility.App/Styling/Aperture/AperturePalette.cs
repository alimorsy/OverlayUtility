using Avalonia.Media;

namespace OverlayUtility.App.Styling.Aperture;

/// <summary>
/// The Aperture color palette. Holds the load-bearing hex values for one
/// variant (Dark or Light) plus the variant-independent iridescent light-play
/// palette and semantic jewels that are shared across modes.
///
/// Values are sourced from <c>design/design_tokens.md</c> v0.1. Every token
/// documented there should have a property here or a static member on this
/// class — if you're adding a color, add it in both places.
/// </summary>
/// <remarks>
/// Structural philosophy from Phase 2:
/// <list type="bullet">
///   <item>The bulk material is cool-leaning near-neutral. No color bias at rest.</item>
///   <item>Iridescent color lives only in light-play (rim + specular), never in bulk surfaces.</item>
///   <item>Semantic jewels are desaturated relative to alarm colors. <see cref="SemanticEmergency"/>
///         is the one saturated red, reserved for true emergencies only.</item>
///   <item>The fallback palette is used when <c>Reduce Transparency</c> is on.</item>
/// </list>
/// </remarks>
public sealed record AperturePalette(
    ApertureVariant Variant,

    // ---- Bulk — shell
    Color ShellFill,
    double ShellFillAlpha,
    Color ShellRimRest,
    double ShellRimRestAlpha,

    // ---- Bulk — tile
    Color TileFill,
    double TileFillAlpha,
    Color TileStroke,
    double TileStrokeAlpha,

    // ---- Text
    Color TextPrimary,
    Color TextSecondary,
    Color TextTertiary,
    Color TextStale,

    // ---- Accessibility fallback (Reduce Transparency on)
    Color FallbackShellFill,
    Color FallbackTileFill,
    Color FallbackBorder)
{
    // --------------------------------------------------------------------
    // IRIDESCENT LIGHT-PLAY — variant-independent.
    // These colors live in the shell rim-light and the cursor-tracked
    // specular. Every value is under ~50% saturation: real thin-film
    // interference is surprisingly desaturated, and the perceptual "shimmer"
    // comes from the color shifting across the highlight, not from any one
    // saturated hue.
    // --------------------------------------------------------------------

    /// <summary>Soft off-white with a whisper of color. The neutral anchor of the light-play palette.</summary>
    public static Color LightPearl { get; } = Color.Parse("#F0E8F2");

    /// <summary>Pale teal, mother-of-pearl. One pole of the dichroic shift.</summary>
    public static Color LightNacre { get; } = Color.Parse("#9FC5CA");

    /// <summary>Soft violet/mauve. The opposite pole from <see cref="LightNacre"/>.</summary>
    public static Color LightOpal { get; } = Color.Parse("#B5A8D8");

    /// <summary>Soft pink highlight. The warm edge of the shimmer.</summary>
    public static Color LightRose { get; } = Color.Parse("#E4B5C0");

    // --------------------------------------------------------------------
    // SEMANTIC JEWELS — variant-independent.
    // Used for tile rim-light in active/alerting states, never for bulk
    // surfaces or text. Each is desaturated ~30% from its "alarm" equivalent.
    // --------------------------------------------------------------------

    /// <summary>OK / active / healthy. Desaturated emerald.</summary>
    public static Color SemanticEmerald { get; } = Color.Parse("#4E9E78");

    /// <summary>Warning / notice. Amber-gold.</summary>
    public static Color SemanticCitrine { get; } = Color.Parse("#D4A94E");

    /// <summary>Informational / neutral notice. Desaturated blue.</summary>
    public static Color SemanticSapphire { get; } = Color.Parse("#5484BE");

    /// <summary>Critical / important but not an emergency. Desaturated ruby.</summary>
    public static Color SemanticRuby { get; } = Color.Parse("#BE4E64");

    /// <summary>Reserved for true emergencies only. The one saturated red in the system.</summary>
    public static Color SemanticEmergency { get; } = Color.Parse("#E43848");

    // --------------------------------------------------------------------
    // STATIC VARIANTS
    // --------------------------------------------------------------------

    public static AperturePalette Dark { get; } = new(
        Variant:            ApertureVariant.Dark,
        ShellFill:          Color.Parse("#12161E"),
        ShellFillAlpha:     0.72,
        ShellRimRest:       Color.Parse("#3A4050"),
        ShellRimRestAlpha:  0.55,
        TileFill:           Color.Parse("#1C202A"),
        TileFillAlpha:      0.82,
        TileStroke:         Color.Parse("#2A2F3C"),
        TileStrokeAlpha:    0.60,
        TextPrimary:        Color.Parse("#E8EAF0"),
        TextSecondary:      Color.Parse("#A0A5B2"),
        TextTertiary:       Color.Parse("#6A7080"),
        TextStale:          Color.Parse("#5C6270"),
        FallbackShellFill:  Color.Parse("#161A24"),
        FallbackTileFill:   Color.Parse("#1E232E"),
        FallbackBorder:     Color.Parse("#3A4050"));

    public static AperturePalette Light { get; } = new(
        Variant:            ApertureVariant.Light,
        ShellFill:          Color.Parse("#F0F4FA"),
        ShellFillAlpha:     0.72,
        ShellRimRest:       Color.Parse("#D0D5E0"),
        ShellRimRestAlpha:  0.60,
        TileFill:           Color.Parse("#FAFCFF"),
        TileFillAlpha:      0.82,
        TileStroke:         Color.Parse("#E4E7EE"),
        TileStrokeAlpha:    0.70,
        TextPrimary:        Color.Parse("#1A1F2A"),
        TextSecondary:      Color.Parse("#5A6070"),
        TextTertiary:       Color.Parse("#8A9098"),
        TextStale:          Color.Parse("#9DA3B0"),
        FallbackShellFill:  Color.Parse("#F4F6FC"),
        FallbackTileFill:   Color.Parse("#FFFFFF"),
        FallbackBorder:     Color.Parse("#C8CCD4"));

    public static AperturePalette ForVariant(ApertureVariant variant) => variant switch
    {
        ApertureVariant.Light => Light,
        _ => Dark,
    };
}
