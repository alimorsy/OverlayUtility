namespace OverlayUtility.App.Styling.Aperture;

/// <summary>
/// Names of the dynamic resources that XAML and code-behind look up to render
/// Aperture surfaces. Every key here is populated by
/// <see cref="ApertureThemeBuilder.Build(ApertureVariant)"/> and merged into
/// <c>Application.Current.Resources</c> alongside the existing Liquid Glass
/// keys during the Phase 5 parallel-install migration.
///
/// Keys are flat pascal-case strings (like the Liquid Glass convention) to
/// avoid XAML parsing risk from dotted names. All names are prefixed with
/// <c>Aperture</c> to prevent collision with Liquid Glass keys during the
/// co-existence period.
/// </summary>
public static class ApertureThemeResourceKeys
{
    // -------------------------------------------------
    // Shell — the outer translucent glass container.
    // -------------------------------------------------
    public const string ShellMaterial = "ApertureShellMaterial";
    public const string ShellFillBrush = "ApertureShellFillBrush";
    public const string ShellThicknessBrush = "ApertureShellThicknessBrush";
    public const string ShellLensingBrush = "ApertureShellLensingBrush";
    public const string ShellSpecularStaticBrush = "ApertureShellSpecularStaticBrush";
    public const string ShellSpecularCursorBrush = "ApertureShellSpecularCursorBrush";
    public const string ShellRimStaticBrush = "ApertureShellRimStaticBrush";
    public const string ShellRimGradientBrush = "ApertureShellRimGradientBrush";
    public const string ShellShadowEffect = "ApertureShellShadowEffect";
    public const string ShellCornerRadius = "ApertureShellCornerRadius";

    // -------------------------------------------------
    // Tile — the frosted acrylic data chip.
    // -------------------------------------------------
    public const string TileMaterial = "ApertureTileMaterial";
    public const string TileFillBrush = "ApertureTileFillBrush";
    public const string TileStrokeBrush = "ApertureTileStrokeBrush";
    public const string TileShadowRestEffect = "ApertureTileShadowRestEffect";
    public const string TileShadowHoverEffect = "ApertureTileShadowHoverEffect";
    public const string TileCornerRadius = "ApertureTileCornerRadius";

    // -------------------------------------------------
    // Text — four roles for the typography system.
    // -------------------------------------------------
    public const string TextPrimaryBrush = "ApertureTextPrimaryBrush";
    public const string TextSecondaryBrush = "ApertureTextSecondaryBrush";
    public const string TextTertiaryBrush = "ApertureTextTertiaryBrush";
    public const string TextStaleBrush = "ApertureTextStaleBrush";

    // -------------------------------------------------
    // Iridescent light-play — rim-light and specular.
    // -------------------------------------------------
    public const string LightPearlBrush = "ApertureLightPearlBrush";
    public const string LightNacreBrush = "ApertureLightNacreBrush";
    public const string LightOpalBrush = "ApertureLightOpalBrush";
    public const string LightRoseBrush = "ApertureLightRoseBrush";

    // -------------------------------------------------
    // Semantic jewels — used for tile rim-light in active/alerting states.
    // -------------------------------------------------
    public const string SemanticEmeraldBrush = "ApertureSemanticEmeraldBrush";
    public const string SemanticCitrineBrush = "ApertureSemanticCitrineBrush";
    public const string SemanticSapphireBrush = "ApertureSemanticSapphireBrush";
    public const string SemanticRubyBrush = "ApertureSemanticRubyBrush";
    public const string SemanticEmergencyBrush = "ApertureSemanticEmergencyBrush";

    // -------------------------------------------------
    // Accessibility fallback — used when Reduce Transparency is on.
    // -------------------------------------------------
    public const string FallbackShellFillBrush = "ApertureFallbackShellFillBrush";
    public const string FallbackTileFillBrush = "ApertureFallbackTileFillBrush";
    public const string FallbackBorderBrush = "ApertureFallbackBorderBrush";

    /// <summary>
    /// Every key this class declares. Used by <see cref="ApertureThemeBuilder"/>
    /// at build-time to assert completeness, and by debugging tools that want
    /// to enumerate the Aperture token set.
    /// </summary>
    public static IReadOnlyList<string> AllKeys { get; } =
    [
        ShellMaterial,
        ShellFillBrush,
        ShellThicknessBrush,
        ShellLensingBrush,
        ShellSpecularStaticBrush,
        ShellSpecularCursorBrush,
        ShellRimStaticBrush,
        ShellRimGradientBrush,
        ShellShadowEffect,
        ShellCornerRadius,
        TileMaterial,
        TileFillBrush,
        TileStrokeBrush,
        TileShadowRestEffect,
        TileShadowHoverEffect,
        TileCornerRadius,
        TextPrimaryBrush,
        TextSecondaryBrush,
        TextTertiaryBrush,
        TextStaleBrush,
        LightPearlBrush,
        LightNacreBrush,
        LightOpalBrush,
        LightRoseBrush,
        SemanticEmeraldBrush,
        SemanticCitrineBrush,
        SemanticSapphireBrush,
        SemanticRubyBrush,
        SemanticEmergencyBrush,
        FallbackShellFillBrush,
        FallbackTileFillBrush,
        FallbackBorderBrush,
    ];
}
