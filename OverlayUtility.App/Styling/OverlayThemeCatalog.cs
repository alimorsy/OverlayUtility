using OverlayUtility.App.Styling.Aperture;
using OverlayUtility.App.Styling.Glass;
using OverlayUtility.Core.Models;

namespace OverlayUtility.App.Styling;

/// <summary>
/// User-facing catalog of Liquid Glass variants. The actual resource brushes
/// and shadows live in <see cref="LiquidGlassThemeBuilder"/>; this file only
/// owns the display metadata and the lookup contract that the rest of the app
/// already depends on.
///
/// During the Aperture migration (Phase 5), this class also merges the
/// Aperture token set into every produced <see cref="OverlayThemeDefinition"/>
/// so both design systems coexist in <c>Application.Resources</c> until
/// Liquid Glass is removed in Stage 8.
/// </summary>
public static class OverlayThemeCatalog
{
    public static IReadOnlyList<OverlayThemeOption> Options { get; } =
    [
        new OverlayThemeOption(
            OverlayTheme.Default,
            "Liquid Glass · Dark",
            "Deep neutral glass with cool specular rims and a quiet ambient halo. Tuned for any wallpaper but happiest over rich, dark scenes."),
        new OverlayThemeOption(
            OverlayTheme.LiquidGlass,
            "Liquid Glass · Light",
            "Bright frosted glass with warm rims, lensing, and a soft bloom. Best over photographic or pale desktops where dark glass would feel heavy."),
    ];

    public static OverlayThemeDefinition CreateDefinition(OverlayTheme theme)
    {
        var liquidGlassDefinition = LiquidGlassThemeBuilder.Build(theme);

        // Phase 5 Stage 1 — Aperture parallel install.
        // Emit the Aperture token set alongside Liquid Glass so both live in
        // Application.Current.Resources simultaneously. Nothing consumes the
        // Aperture tokens yet (they'll be referenced starting at Stage 3 when
        // the shell rebuilds). When Liquid Glass is deleted in Stage 8, the
        // Aperture tokens stand alone.
        var apertureVariant = theme switch
        {
            OverlayTheme.LiquidGlass => ApertureVariant.Light,
            _ => ApertureVariant.Dark,
        };
        var apertureResources = ApertureThemeBuilder.Build(apertureVariant);

        var merged = new Dictionary<string, object>(
            capacity: liquidGlassDefinition.Resources.Count + apertureResources.Count);
        foreach (var pair in liquidGlassDefinition.Resources)
        {
            merged[pair.Key] = pair.Value;
        }
        foreach (var pair in apertureResources)
        {
            merged[pair.Key] = pair.Value;
        }

        return liquidGlassDefinition with { Resources = merged };
    }

    public static OverlayThemeOption GetOption(OverlayTheme theme)
    {
        return Options.First(option => option.Theme == theme);
    }
}
