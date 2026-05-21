using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace OverlayUtility.App.Styling.Glass;

/// <summary>
/// Builds the brushes, materials, and shadow stacks that compose a Liquid Glass
/// surface. Every glass element in the app is a stack of layers produced here:
///
///   1. Acrylic backdrop (real blur via the compositor)
///   2. Vertical "thickness" gradient (top brighter than bottom)
///   3. Diagonal "lensing" gradient (top-left brighter than bottom-right)
///   4. Inner rim — fakes inset shadow with a 1px gradient stroke
///   5. Outer rim — specular highlight, 1px gradient stroke
///   6. Two-shadow stack: tight contact + diffuse ambient
///
/// Layer 1 is the only thing that needs the compositor. Everything else is
/// software brushes so they render correctly even when transparency hints fall
/// back. The factories below intentionally avoid pure white / pure black to
/// dodge the most common "fake glass" anti-pattern.
/// </summary>
public static class LiquidGlassMaterials
{
    private static readonly RelativePoint TopCenter = new(0.5, 0.0, RelativeUnit.Relative);
    private static readonly RelativePoint BottomCenter = new(0.5, 1.0, RelativeUnit.Relative);
    private static readonly RelativePoint TopLeft = new(0.0, 0.0, RelativeUnit.Relative);
    private static readonly RelativePoint BottomRight = new(1.0, 1.0, RelativeUnit.Relative);

    /// <summary>
    /// The compositor-backed acrylic layer. Tint is kept low so the desktop
    /// bleeds through; opacity scales with elevation so larger surfaces feel
    /// thicker. PlatformTransparencyCompensationLevel near 0.85 keeps the
    /// fallback color from flashing during window resize.
    /// </summary>
    public static ExperimentalAcrylicMaterial CreateAcrylic(LiquidGlassPalette palette, GlassElevation elevation)
    {
        var (tintOpacity, materialOpacity) = elevation switch
        {
            GlassElevation.Tile => (0.32, 0.55),
            GlassElevation.Tool => (0.34, 0.58),
            GlassElevation.Card => (0.36, 0.62),
            GlassElevation.Sheet => (0.40, 0.68),
            GlassElevation.Window => (0.44, 0.72),
            GlassElevation.Notification => (0.42, 0.70),
            _ => (0.36, 0.62),
        };

        // Light variant has more luminance to reflect, so the tint can be
        // pushed slightly without losing the underlying texture. Dark variant
        // intentionally undershoots to keep the desktop visible through it.
        if (palette.Variant == LiquidGlassVariant.Light)
        {
            tintOpacity *= 1.08;
            materialOpacity *= 1.05;
        }

        return new ExperimentalAcrylicMaterial
        {
            BackgroundSource = AcrylicBackgroundSource.Digger,
            TintColor = palette.BaseTint,
            TintOpacity = tintOpacity,
            MaterialOpacity = materialOpacity,
            FallbackColor = WithAlpha(palette.BaseTint, palette.Variant == LiquidGlassVariant.Light ? 0xCC : 0xE6),
            PlatformTransparencyCompensationLevel = 0.85,
        };
    }

    /// <summary>
    /// Vertical "thickness" gradient. Always brighter at the top because the
    /// human eye reads top-light as physically convex. Tuned per elevation so
    /// large surfaces don't go washed-out.
    /// </summary>
    public static LinearGradientBrush CreateThicknessGradient(LiquidGlassPalette palette, GlassElevation elevation)
    {
        var (top, mid, bottom) = palette.Variant == LiquidGlassVariant.Light
            ? elevation switch
            {
                GlassElevation.Tile => (0x42, 0x12, 0x06),
                GlassElevation.Tool => (0x4A, 0x14, 0x06),
                GlassElevation.Card => (0x3A, 0x10, 0x05),
                GlassElevation.Sheet => (0x32, 0x0E, 0x04),
                GlassElevation.Window => (0x2C, 0x0C, 0x04),
                GlassElevation.Notification => (0x40, 0x10, 0x06),
                _ => (0x36, 0x10, 0x05),
            }
            : elevation switch
            {
                GlassElevation.Tile => (0x26, 0x0C, 0x04),
                GlassElevation.Tool => (0x2C, 0x0E, 0x05),
                GlassElevation.Card => (0x22, 0x0A, 0x03),
                GlassElevation.Sheet => (0x1E, 0x09, 0x03),
                GlassElevation.Window => (0x1A, 0x08, 0x03),
                GlassElevation.Notification => (0x28, 0x0C, 0x04),
                _ => (0x22, 0x0A, 0x03),
            };

        return new LinearGradientBrush
        {
            StartPoint = TopCenter,
            EndPoint = BottomCenter,
            GradientStops = new GradientStops
            {
                new GradientStop(WithAlpha(palette.HighlightWarm, top), 0.0),
                new GradientStop(WithAlpha(palette.HighlightWarm, mid), 0.45),
                new GradientStop(WithAlpha(palette.HighlightCool, bottom), 1.0),
            },
        };
    }

    /// <summary>
    /// Diagonal "lensing" gradient. Carries the illusion that light is bending
    /// more strongly through one side of the glass than the other. The bias is
    /// always top-left → bottom-right to match the implied light source.
    /// </summary>
    public static LinearGradientBrush CreateLensingGradient(LiquidGlassPalette palette, GlassElevation elevation)
    {
        var (start, end) = palette.Variant == LiquidGlassVariant.Light
            ? elevation switch
            {
                GlassElevation.Tile => (0x1E, 0x00),
                GlassElevation.Tool => (0x24, 0x00),
                GlassElevation.Card => (0x18, 0x00),
                GlassElevation.Sheet => (0x14, 0x00),
                GlassElevation.Window => (0x10, 0x00),
                GlassElevation.Notification => (0x1C, 0x00),
                _ => (0x18, 0x00),
            }
            : elevation switch
            {
                GlassElevation.Tile => (0x14, 0x00),
                GlassElevation.Tool => (0x18, 0x00),
                GlassElevation.Card => (0x10, 0x00),
                GlassElevation.Sheet => (0x0E, 0x00),
                GlassElevation.Window => (0x0C, 0x00),
                GlassElevation.Notification => (0x14, 0x00),
                _ => (0x10, 0x00),
            };

        return new LinearGradientBrush
        {
            StartPoint = TopLeft,
            EndPoint = BottomRight,
            GradientStops = new GradientStops
            {
                new GradientStop(WithAlpha(palette.HighlightWarm, start), 0.0),
                new GradientStop(WithAlpha(palette.HighlightWarm, 0x00), 0.55),
                new GradientStop(WithAlpha(palette.HighlightCool, end), 1.0),
            },
        };
    }

    /// <summary>
    /// Outer specular rim — the single most load-bearing visual ingredient.
    /// 1px diagonal gradient that goes bright in the top-left and fades to
    /// transparent in the bottom-right. Never pure white.
    /// </summary>
    public static LinearGradientBrush CreateSpecularRim(LiquidGlassPalette palette, GlassElevation elevation)
    {
        var brightest = palette.Variant == LiquidGlassVariant.Light ? 0xE0 : 0xC8;
        var midpoint = palette.Variant == LiquidGlassVariant.Light ? 0x6A : 0x52;
        var fade = palette.Variant == LiquidGlassVariant.Light ? 0x14 : 0x0C;

        // Smaller surfaces want a punchier rim; larger surfaces back off so the
        // edge doesn't dominate at width.
        if (elevation is GlassElevation.Sheet or GlassElevation.Window)
        {
            brightest = (int)(brightest * 0.85);
            midpoint = (int)(midpoint * 0.85);
        }

        return new LinearGradientBrush
        {
            StartPoint = TopLeft,
            EndPoint = BottomRight,
            GradientStops = new GradientStops
            {
                new GradientStop(WithAlpha(palette.RimLight, brightest), 0.0),
                new GradientStop(WithAlpha(palette.RimLight, midpoint), 0.30),
                new GradientStop(WithAlpha(palette.RimLight, fade), 0.70),
                new GradientStop(WithAlpha(palette.RimLight, 0x00), 1.0),
            },
        };
    }

    /// <summary>
    /// Inner rim — fakes an inset shadow because Avalonia's BoxShadow does not
    /// support inset. A 1px gradient stroke applied to a Border inset by 1px
    /// from the outer rim. Direction is reversed: brighter at the bottom-right
    /// to imply light has wrapped around the back of the glass.
    /// </summary>
    public static LinearGradientBrush CreateInnerRim(LiquidGlassPalette palette)
    {
        var bright = palette.Variant == LiquidGlassVariant.Light ? 0x44 : 0x32;
        var dark = palette.Variant == LiquidGlassVariant.Light ? 0x14 : 0x10;

        return new LinearGradientBrush
        {
            StartPoint = BottomRight,
            EndPoint = TopLeft,
            GradientStops = new GradientStops
            {
                new GradientStop(WithAlpha(palette.RimLight, bright), 0.0),
                new GradientStop(WithAlpha(palette.RimLight, bright / 2), 0.45),
                new GradientStop(WithAlpha(palette.RimLight, dark), 1.0),
            },
        };
    }

    /// <summary>
    /// The drop shadow that every glass surface uses. Returns a
    /// <see cref="DropShadowEffect"/> rather than a <see cref="BoxShadows"/>
    /// because BoxShadow on the nested-Border templates does not reliably
    /// follow <c>CornerRadius</c> — the shadow falls back to the rectangular
    /// bounds and renders as a visible square frame around each rounded
    /// surface. DropShadowEffect is a bitmap-level post-effect that captures
    /// the rendered visual and applies a blurred offset of the captured
    /// silhouette, so the shadow always matches the rounded shape of
    /// whatever it is attached to. Templates apply this to a dedicated
    /// shadow-caster <see cref="Avalonia.Controls.Border"/> (see
    /// <c>GlassSurfaces.axaml</c> / <c>GlassControls.axaml</c>) whose only
    /// job is to provide a rounded empty silhouette for the effect to
    /// capture — including anything more (the acrylic border especially)
    /// would reintroduce rectangular bleed via the acrylic's own render.
    ///
    /// The trade-off is that DropShadowEffect does not stack the way
    /// BoxShadows can, so we emit one ambient shadow per elevation instead
    /// of the contact + ambient pair. In practice the single soft shadow
    /// reads cleaner than the stacked version.
    /// </summary>
    public static DropShadowEffect CreateDropShadowEffect(LiquidGlassPalette palette, GlassElevation elevation)
    {
        var (blurRadius, opacity, offsetY) = elevation switch
        {
            GlassElevation.Tile => (20.0, 0.38, 6.0),
            GlassElevation.Tool => (16.0, 0.36, 4.0),
            GlassElevation.Card => (32.0, 0.42, 12.0),
            GlassElevation.Sheet => (48.0, 0.48, 20.0),
            GlassElevation.Window => (60.0, 0.52, 26.0),
            GlassElevation.Notification => (42.0, 0.46, 18.0),
            _ => (20.0, 0.40, 8.0),
        };

        return new DropShadowEffect
        {
            BlurRadius = blurRadius,
            Color = palette.ShadowAmbient,
            Opacity = opacity,
            OffsetX = 0,
            OffsetY = offsetY,
        };
    }

    /// <summary>
    /// Legacy two-stack BoxShadow factory. No longer wired into the theme
    /// builder — kept only for reference and as a fallback for code paths
    /// that consume BoxShadows directly (e.g. NotificationWindow's
    /// programmatic content builder). New code should use
    /// <see cref="CreateDropShadowEffect"/>.
    /// </summary>
    public static BoxShadows CreateShadowStack(LiquidGlassPalette palette, GlassElevation elevation)
    {
        var ambient = palette.ShadowAmbient;
        var contact = palette.ShadowContact;

        return elevation switch
        {
            GlassElevation.Tile => new BoxShadows(
                new BoxShadow { OffsetX = 0, OffsetY = 1, Blur = 3, Spread = 0, Color = WithAlpha(contact, 0x40) },
                new[] { new BoxShadow { OffsetX = 0, OffsetY = 8, Blur = 22, Spread = 0, Color = WithAlpha(ambient, 0x35) } }),

            GlassElevation.Tool => new BoxShadows(
                new BoxShadow { OffsetX = 0, OffsetY = 1, Blur = 3, Spread = 0, Color = WithAlpha(contact, 0x4A) },
                new[] { new BoxShadow { OffsetX = 0, OffsetY = 6, Blur = 18, Spread = 0, Color = WithAlpha(ambient, 0x33) } }),

            GlassElevation.Card => new BoxShadows(
                new BoxShadow { OffsetX = 0, OffsetY = 2, Blur = 6, Spread = 0, Color = WithAlpha(contact, 0x40) },
                new[] { new BoxShadow { OffsetX = 0, OffsetY = 14, Blur = 36, Spread = 0, Color = WithAlpha(ambient, 0x3A) } }),

            GlassElevation.Sheet => new BoxShadows(
                new BoxShadow { OffsetX = 0, OffsetY = 4, Blur = 12, Spread = 0, Color = WithAlpha(contact, 0x4A) },
                new[] { new BoxShadow { OffsetX = 0, OffsetY = 24, Blur = 56, Spread = 0, Color = WithAlpha(ambient, 0x42) } }),

            GlassElevation.Window => new BoxShadows(
                new BoxShadow { OffsetX = 0, OffsetY = 6, Blur = 16, Spread = 0, Color = WithAlpha(contact, 0x52) },
                new[] { new BoxShadow { OffsetX = 0, OffsetY = 32, Blur = 72, Spread = 0, Color = WithAlpha(ambient, 0x4A) } }),

            GlassElevation.Notification => new BoxShadows(
                new BoxShadow { OffsetX = 0, OffsetY = 4, Blur = 10, Spread = 0, Color = WithAlpha(contact, 0x4A) },
                new[] { new BoxShadow { OffsetX = 0, OffsetY = 22, Blur = 48, Spread = 0, Color = WithAlpha(ambient, 0x44) } }),

            _ => new BoxShadows(new BoxShadow { OffsetX = 0, OffsetY = 8, Blur = 24, Spread = 0, Color = WithAlpha(ambient, 0x40) }),
        };
    }

    /// <summary>
    /// A solid color brush for foreground/text use, applied at the requested
    /// alpha. Wraps Color.WithAlpha to keep call sites declarative.
    /// </summary>
    public static SolidColorBrush SolidWithAlpha(Color color, int alpha)
    {
        return new SolidColorBrush(WithAlpha(color, alpha));
    }

    public static SolidColorBrush Solid(Color color)
    {
        return new SolidColorBrush(color);
    }

    /// <summary>
    /// A "glow" brush used for primary tint accents — a vertical gradient that
    /// is brighter at the top so the accent feels lit from above.
    /// </summary>
    public static LinearGradientBrush CreateAccentTint(Color accent, int topAlpha, int bottomAlpha)
    {
        return new LinearGradientBrush
        {
            StartPoint = TopCenter,
            EndPoint = BottomCenter,
            GradientStops = new GradientStops
            {
                new GradientStop(WithAlpha(accent, topAlpha), 0.0),
                new GradientStop(WithAlpha(accent, bottomAlpha), 1.0),
            },
        };
    }

    /// <summary>
    /// A radial halo used as a single ambient light blob, replacing the cyan
    /// "decoration" pattern. Subtle, anchored to one corner so the eye reads
    /// it as a window-light reflection rather than a sticker.
    /// </summary>
    public static RadialGradientBrush CreateAmbientHalo(LiquidGlassPalette palette, double centerX, double centerY, double radius, int peakAlpha)
    {
        return new RadialGradientBrush
        {
            Center = new RelativePoint(centerX, centerY, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(centerX, centerY, RelativeUnit.Relative),
            RadiusX = new RelativeScalar(radius, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(radius, RelativeUnit.Relative),
            GradientStops = new GradientStops
            {
                new GradientStop(WithAlpha(palette.HighlightWarm, peakAlpha), 0.0),
                new GradientStop(WithAlpha(palette.HighlightCool, (byte)(peakAlpha / 3)), 0.55),
                new GradientStop(WithAlpha(palette.HighlightCool, 0x00), 1.0),
            },
        };
    }

    /// <summary>
    /// Returns a copy of the supplied color with its alpha channel replaced.
    /// Accepts <see cref="int"/> rather than <see cref="byte"/> so call sites
    /// can pass hex literals (which default to int) without explicit casts.
    /// Out-of-range values are clamped.
    /// </summary>
    public static Color WithAlpha(Color color, int alpha)
    {
        var clamped = (byte)System.Math.Clamp(alpha, 0, 255);
        return Color.FromArgb(clamped, color.R, color.G, color.B);
    }
}
