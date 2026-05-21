using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace OverlayUtility.App.Styling.Aperture;

/// <summary>
/// Builds the Aperture design-system resource dictionary for a given variant.
/// Mirrors the <see cref="Glass.LiquidGlassThemeBuilder"/> pattern during the
/// parallel-install migration — both builders' outputs are merged into the
/// same <c>Application.Resources</c> dictionary so they can coexist until
/// Liquid Glass is removed in Stage 8.
///
/// Every key declared in <see cref="ApertureThemeResourceKeys"/> must be
/// emitted by this builder. An internal <c>Debug.Assert</c> verifies
/// completeness on every call.
/// </summary>
public static class ApertureThemeBuilder
{
    // Rim opacity values — tuned above the original spec (0.50/0.75) because
    // at 1-2px border thickness on a dark shell, anything below ~0.80 is
    // imperceptible. See design/design_tokens.md §1.7 "Live questions" —
    // this is the resolution of the "Dark-mode shell opacity" bullet.
    internal const double RestRimOpacity = 0.85;
    internal const double ActiveRimOpacity = 1.0;

    /// <summary>
    /// Build the Aperture resource dictionary for the given variant. The
    /// returned dictionary is keyed by the string constants in
    /// <see cref="ApertureThemeResourceKeys"/>.
    /// </summary>
    public static IReadOnlyDictionary<string, object> Build(ApertureVariant variant)
    {
        var palette = AperturePalette.ForVariant(variant);
        var dict = new Dictionary<string, object>(capacity: 32);

        // -------------------- Shell bulk --------------------
        dict[ApertureThemeResourceKeys.ShellMaterial] =
            CreateShellMaterial(palette);
        dict[ApertureThemeResourceKeys.ShellFillBrush] =
            CreateSolidBrush(palette.ShellFill, palette.ShellFillAlpha);
        dict[ApertureThemeResourceKeys.ShellThicknessBrush] =
            CreateThicknessGradient(variant);
        dict[ApertureThemeResourceKeys.ShellLensingBrush] =
            CreateLensingGradient(variant);
        dict[ApertureThemeResourceKeys.ShellSpecularStaticBrush] =
            CreateStaticSpecular(variant);
        dict[ApertureThemeResourceKeys.ShellSpecularCursorBrush] =
            CreateCursorSpecular(variant, new RelativePoint(0.5, 0.5, RelativeUnit.Relative));
        dict[ApertureThemeResourceKeys.ShellRimStaticBrush] =
            CreateSolidBrush(palette.ShellRimRest, palette.ShellRimRestAlpha);
        dict[ApertureThemeResourceKeys.ShellRimGradientBrush] =
            CreateRimGradient(RestRimOpacity);
        dict[ApertureThemeResourceKeys.ShellShadowEffect] =
            CreateShellShadow(variant);
        dict[ApertureThemeResourceKeys.ShellCornerRadius] =
            new CornerRadius(ApertureTokens.Radius.Lg);

        // -------------------- Tile bulk --------------------
        dict[ApertureThemeResourceKeys.TileMaterial] =
            CreateTileMaterial(palette);
        dict[ApertureThemeResourceKeys.TileFillBrush] =
            CreateSolidBrush(palette.TileFill, palette.TileFillAlpha);
        dict[ApertureThemeResourceKeys.TileStrokeBrush] =
            CreateSolidBrush(palette.TileStroke, palette.TileStrokeAlpha);
        dict[ApertureThemeResourceKeys.TileShadowRestEffect] =
            CreateTileShadow(variant, hover: false);
        dict[ApertureThemeResourceKeys.TileShadowHoverEffect] =
            CreateTileShadow(variant, hover: true);
        dict[ApertureThemeResourceKeys.TileCornerRadius] =
            new CornerRadius(ApertureTokens.Radius.Md);

        // -------------------- Text --------------------
        dict[ApertureThemeResourceKeys.TextPrimaryBrush] =
            CreateSolidBrush(palette.TextPrimary);
        dict[ApertureThemeResourceKeys.TextSecondaryBrush] =
            CreateSolidBrush(palette.TextSecondary);
        dict[ApertureThemeResourceKeys.TextTertiaryBrush] =
            CreateSolidBrush(palette.TextTertiary);
        dict[ApertureThemeResourceKeys.TextStaleBrush] =
            CreateSolidBrush(palette.TextStale);

        // -------------------- Iridescent light-play (variant-independent) --------------------
        dict[ApertureThemeResourceKeys.LightPearlBrush] =
            CreateSolidBrush(AperturePalette.LightPearl);
        dict[ApertureThemeResourceKeys.LightNacreBrush] =
            CreateSolidBrush(AperturePalette.LightNacre);
        dict[ApertureThemeResourceKeys.LightOpalBrush] =
            CreateSolidBrush(AperturePalette.LightOpal);
        dict[ApertureThemeResourceKeys.LightRoseBrush] =
            CreateSolidBrush(AperturePalette.LightRose);

        // -------------------- Semantic jewels (variant-independent) --------------------
        dict[ApertureThemeResourceKeys.SemanticEmeraldBrush] =
            CreateSolidBrush(AperturePalette.SemanticEmerald);
        dict[ApertureThemeResourceKeys.SemanticCitrineBrush] =
            CreateSolidBrush(AperturePalette.SemanticCitrine);
        dict[ApertureThemeResourceKeys.SemanticSapphireBrush] =
            CreateSolidBrush(AperturePalette.SemanticSapphire);
        dict[ApertureThemeResourceKeys.SemanticRubyBrush] =
            CreateSolidBrush(AperturePalette.SemanticRuby);
        dict[ApertureThemeResourceKeys.SemanticEmergencyBrush] =
            CreateSolidBrush(AperturePalette.SemanticEmergency);

        // -------------------- Accessibility fallback (Reduce Transparency) --------------------
        dict[ApertureThemeResourceKeys.FallbackShellFillBrush] =
            CreateSolidBrush(palette.FallbackShellFill);
        dict[ApertureThemeResourceKeys.FallbackTileFillBrush] =
            CreateSolidBrush(palette.FallbackTileFill);
        dict[ApertureThemeResourceKeys.FallbackBorderBrush] =
            CreateSolidBrush(palette.FallbackBorder);

        // -------------------- Completeness assertion --------------------
        // Debug-only: catches the case where someone adds a key constant
        // but forgets to populate it. In release builds this check is elided.
        AssertAllKeysPopulated(dict);

        return dict;
    }

    // =================================================================
    // Factories
    // =================================================================

    private static IImmutableBrush CreateSolidBrush(Color color, double alpha = 1.0)
    {
        if (alpha >= 1.0)
        {
            return new ImmutableSolidColorBrush(color);
        }

        var alphaByte = (byte)Math.Clamp(Math.Round(255.0 * alpha), 0, 255);
        var premultiplied = Color.FromArgb(alphaByte, color.R, color.G, color.B);
        return new ImmutableSolidColorBrush(premultiplied);
    }

    /// <summary>
    /// The cursor-gated iridescent rim, expressed as a diagonal linear gradient
    /// from pearl → nacre → opal → rose. The caller specifies an opacity
    /// multiplier so the same factory produces rest-state rims (0.50) and
    /// cursor-proximity rims (0.75+).
    ///
    /// At runtime, <c>ApertureCursorParallax</c> replaces this brush in the
    /// window's Resources with a fresh instance whose endpoints are shifted
    /// toward the cursor position and whose opacity is bumped to the
    /// proximity tier.
    /// </summary>
    internal static LinearGradientBrush CreateRimGradient(double opacityMultiplier)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
        };
        brush.GradientStops.Add(new GradientStop(ApplyOpacity(AperturePalette.LightPearl, opacityMultiplier), 0.0));
        brush.GradientStops.Add(new GradientStop(ApplyOpacity(AperturePalette.LightNacre, opacityMultiplier), 0.35));
        brush.GradientStops.Add(new GradientStop(ApplyOpacity(AperturePalette.LightOpal, opacityMultiplier), 0.65));
        brush.GradientStops.Add(new GradientStop(ApplyOpacity(AperturePalette.LightRose, opacityMultiplier), 1.0));
        return brush;
    }

    /// <summary>
    /// Build the compositor-backed acrylic material for a tile. Tiles are
    /// more opaque than the shell (effective ~0.82 vs shell's 0.72) because
    /// they carry data text that needs legibility over arbitrary backdrops.
    /// The philosophy (design_system.md) is that tiles protect legibility
    /// through opacity; the shell carries the translucent-glass identity.
    /// </summary>
    private static ExperimentalAcrylicMaterial CreateTileMaterial(AperturePalette palette)
    {
        var (tintOpacity, materialOpacity) = palette.Variant == ApertureVariant.Light
            ? (0.60, 0.88)
            : (0.58, 0.84);

        return new ExperimentalAcrylicMaterial
        {
            BackgroundSource = AcrylicBackgroundSource.Digger,
            TintColor = palette.TileFill,
            TintOpacity = tintOpacity,
            MaterialOpacity = materialOpacity,
            FallbackColor = palette.FallbackTileFill,
            PlatformTransparencyCompensationLevel = 0.85,
        };
    }

    /// <summary>
    /// Build the compositor-backed acrylic material for the shell. Tint and
    /// material opacity are tuned per variant to approximate the shell fill
    /// values in the design tokens (~0.72 effective opacity in dark mode).
    /// BackgroundSource.Digger digs through the window's own content so the
    /// desktop (or the app behind the overlay) is blurred into the glass.
    /// </summary>
    private static ExperimentalAcrylicMaterial CreateShellMaterial(AperturePalette palette)
    {
        // Aggressively transparent — the shell leans on the highlight stack
        // (thickness, corner, specular, cursor glow) to sell glass, while
        // letting the backdrop bleed through strongly. Brings the widget
        // closer to "window onto content" than the previous "tinted chrome."
        var (tintOpacity, materialOpacity) = palette.Variant == ApertureVariant.Light
            ? (0.24, 0.45)
            : (0.20, 0.40);

        return new ExperimentalAcrylicMaterial
        {
            BackgroundSource = AcrylicBackgroundSource.Digger,
            TintColor = palette.ShellFill,
            TintOpacity = tintOpacity,
            MaterialOpacity = materialOpacity,
            FallbackColor = palette.FallbackShellFill,
            PlatformTransparencyCompensationLevel = 0.85,
        };
    }

    private static Color ApplyOpacity(Color color, double opacity)
    {
        var clamped = Math.Clamp(opacity, 0.0, 1.0);
        var alphaByte = (byte)Math.Clamp(Math.Round(255.0 * clamped), 0, 255);
        return Color.FromArgb(alphaByte, color.R, color.G, color.B);
    }

    // =================================================================
    // Specular and gradient layers — restored from Liquid Glass at a
    // reduced intensity. Aperture without these reads as a flat grey
    // panel; the thickness + lensing + static specular stack is what
    // sells "glass" visually on a desktop widget.
    // =================================================================

    /// <summary>
    /// Vertical thickness gradient — brighter at top, fading downward.
    /// The strongest "this is convex glass lit from above" cue the human
    /// eye uses. Tuned aggressively; the previous intensity was
    /// imperceptible on a dark shell.
    /// </summary>
    internal static LinearGradientBrush CreateThicknessGradient(ApertureVariant variant)
    {
        var topAlpha = variant == ApertureVariant.Light ? (byte)0x48 : (byte)0x3E;
        var midAlpha = variant == ApertureVariant.Light ? (byte)0x16 : (byte)0x12;
        var bottomAlpha = (byte)0x00;

        var brush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0.5, 0.0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0.5, 1.0, RelativeUnit.Relative),
        };
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(topAlpha, 0xFF, 0xFF, 0xFF), 0.0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(midAlpha, 0xFF, 0xFF, 0xFF), 0.40));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(bottomAlpha, 0xFF, 0xFF, 0xFF), 1.0));
        return brush;
    }

    /// <summary>
    /// Corner-anchored highlight — a soft radial bright spot centered at the
    /// top-left corner, falling off across the shell. This is the main
    /// "glass surface lit from upper-left" optical cue. It replaces the
    /// earlier linear lensing gradient, which was too diffuse to register
    /// visually on a small widget.
    /// </summary>
    internal static RadialGradientBrush CreateLensingGradient(ApertureVariant variant)
    {
        var peakAlpha = variant == ApertureVariant.Light ? (byte)0x88 : (byte)0x58;
        var midAlpha = variant == ApertureVariant.Light ? (byte)0x20 : (byte)0x14;

        return new RadialGradientBrush
        {
            Center = new RelativePoint(-0.05, -0.05, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(-0.05, -0.05, RelativeUnit.Relative),
            RadiusX = new RelativeScalar(0.90, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(1.10, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(peakAlpha, 0xFF, 0xFF, 0xFF), 0.0),
                new GradientStop(Color.FromArgb(midAlpha, 0xFF, 0xFF, 0xFF), 0.30),
                new GradientStop(Color.FromArgb(0x08, 0xFF, 0xFF, 0xFF), 0.65),
                new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 1.0),
            },
        };
    }

    /// <summary>
    /// Static specular highlight — a bright 1px edge in the top-left corner
    /// that stays put at rest. This is the "always-on" Fresnel-style
    /// rim-light that tells the eye "this is a piece of glass with a fixed
    /// light source." The cursor-tracked cousin (<see cref="CreateCursorSpecular"/>)
    /// adds a moving glow on top when the pointer enters.
    /// </summary>
    internal static LinearGradientBrush CreateStaticSpecular(ApertureVariant variant)
    {
        var peakAlpha = variant == ApertureVariant.Light ? (byte)0xC8 : (byte)0xA4;
        var midAlpha = variant == ApertureVariant.Light ? (byte)0x3C : (byte)0x28;

        var brush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
        };
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(peakAlpha, 0xFF, 0xFF, 0xFF), 0.0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(midAlpha, 0xFF, 0xFF, 0xFF), 0.30));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x08, 0xFF, 0xFF, 0xFF), 0.70));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 1.0));
        return brush;
    }

    /// <summary>
    /// Cursor-tracked specular glow — a soft radial highlight whose center
    /// is the current cursor position. <see cref="ApertureCursorParallax"/>
    /// rebuilds this brush on every pointer-move and swaps it into the
    /// window's Resources dictionary.
    ///
    /// Uses ABSOLUTE pixel radii (not relative) so the glow stays circular
    /// regardless of the shell's aspect ratio. With Relative units, on a
    /// 320×140 shell, equal relative radii produced a horizontal oval; here
    /// 90px × 90px is a perfect circle on every shell size.
    ///
    /// Peak alpha tuned softer than the prior pass — 0x70 dark / 0x88 light
    /// — to avoid the "harsh white spotlight" feel.
    /// </summary>
    internal static RadialGradientBrush CreateCursorSpecular(ApertureVariant variant, RelativePoint center)
    {
        var peakAlpha = variant == ApertureVariant.Light ? (byte)0x88 : (byte)0x70;
        var midAlpha = variant == ApertureVariant.Light ? (byte)0x28 : (byte)0x1C;
        const double radiusPx = 90.0;

        return new RadialGradientBrush
        {
            Center = center,
            GradientOrigin = center,
            RadiusX = new RelativeScalar(radiusPx, RelativeUnit.Absolute),
            RadiusY = new RelativeScalar(radiusPx, RelativeUnit.Absolute),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(peakAlpha, 0xFF, 0xFF, 0xFF), 0.0),
                new GradientStop(Color.FromArgb(midAlpha, 0xFF, 0xFF, 0xFF), 0.40),
                new GradientStop(Color.FromArgb(0x06, 0xFF, 0xFF, 0xFF), 0.80),
                new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 1.0),
            },
        };
    }

    private static DropShadowEffect CreateShellShadow(ApertureVariant variant)
    {
        var alpha = variant == ApertureVariant.Dark
            ? ApertureTokens.Shadow.ShellAlphaDark
            : ApertureTokens.Shadow.ShellAlphaLight;
        return CreateDropShadow(
            offsetY: ApertureTokens.Shadow.ShellOffsetY,
            blur: ApertureTokens.Shadow.ShellBlur,
            alpha: alpha);
    }

    private static DropShadowEffect CreateTileShadow(ApertureVariant variant, bool hover)
    {
        var offsetY = hover
            ? ApertureTokens.Shadow.TileHoverOffsetY
            : ApertureTokens.Shadow.TileRestOffsetY;
        var blur = hover
            ? ApertureTokens.Shadow.TileHoverBlur
            : ApertureTokens.Shadow.TileRestBlur;
        var alpha = hover
            ? (variant == ApertureVariant.Dark
                ? ApertureTokens.Shadow.TileHoverAlphaDark
                : ApertureTokens.Shadow.TileHoverAlphaLight)
            : (variant == ApertureVariant.Dark
                ? ApertureTokens.Shadow.TileRestAlphaDark
                : ApertureTokens.Shadow.TileRestAlphaLight);
        return CreateDropShadow(offsetY, blur, alpha);
    }

    private static DropShadowEffect CreateDropShadow(double offsetY, double blur, double alpha)
    {
        var alphaByte = (byte)Math.Clamp(Math.Round(255.0 * alpha), 0, 255);
        return new DropShadowEffect
        {
            OffsetX = 0,
            OffsetY = offsetY,
            BlurRadius = blur,
            Color = Color.FromArgb(alphaByte, 0, 0, 0),
            Opacity = 1.0, // alpha is baked into the color so Opacity stays at 1
        };
    }

    // =================================================================
    // Completeness assertion
    // =================================================================

    [Conditional("DEBUG")]
    private static void AssertAllKeysPopulated(IReadOnlyDictionary<string, object> dict)
    {
        foreach (var key in ApertureThemeResourceKeys.AllKeys)
        {
            Debug.Assert(
                dict.ContainsKey(key),
                $"Aperture resource key '{key}' was declared in ApertureThemeResourceKeys but not populated by ApertureThemeBuilder.Build.");
        }
    }
}
