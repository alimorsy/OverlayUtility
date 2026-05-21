using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using OverlayUtility.App.Services;

namespace OverlayUtility.App.Styling.Glass;

/// <summary>
/// Drives a cursor-following specular highlight for a window's outer rim.
///
/// The static specular gradient on the shell already does most of the heavy
/// lifting, but Apple's Liquid Glass goes one step further: the rim shifts as
/// the user's pointer moves, the way a real piece of glass catches light from
/// the angle the viewer is looking from. We approximate that with a per-window
/// override of <c>OverlayShellOuterRimBrush</c> — a fresh
/// <see cref="LinearGradientBrush"/> whose endpoints get nudged toward / away
/// from the pointer position.
///
/// The displacement is intentionally tiny (≈18% of the surface) so the effect
/// reads as "alive" without drawing the eye away from content.
/// </summary>
public static class GlassCursorParallax
{
    private const string ShellOuterRimKey = "OverlayShellOuterRimBrush";
    private const double MaxOffset = 0.18;

    public static void AttachToShell(Window window, IOverlayThemeService themeService)
    {
        var state = new ParallaxState();

        ApplyBrushFor(window, state, themeService.CurrentDefinition);
        themeService.ThemeChanged += definition => ApplyBrushFor(window, state, definition);

        window.AddHandler(InputElement.PointerMovedEvent, (sender, args) =>
        {
            if (state.Brush is null)
            {
                return;
            }

            var position = args.GetPosition(window);
            var width = window.Bounds.Width;
            var height = window.Bounds.Height;
            if (width <= 0 || height <= 0)
            {
                return;
            }

            // Pointer position normalized to (-0.5, 0.5) and clamped — keeps the
            // gradient stable when the cursor briefly drifts off the window.
            var normX = System.Math.Clamp((position.X / width) - 0.5, -0.5, 0.5);
            var normY = System.Math.Clamp((position.Y / height) - 0.5, -0.5, 0.5);

            // Push the highlight to the *opposite* side of the cursor. The
            // mental model: the "light source" follows the cursor, so the
            // brightest part of the rim is at the side away from it.
            var dx = -normX * MaxOffset;
            var dy = -normY * MaxOffset;

            state.Brush.StartPoint = new RelativePoint(0.0 + dx, 0.0 + dy, RelativeUnit.Relative);
            state.Brush.EndPoint = new RelativePoint(1.0 + dx, 1.0 + dy, RelativeUnit.Relative);
        }, RoutingStrategies.Tunnel);
    }

    private static void ApplyBrushFor(Window window, ParallaxState state, OverlayThemeDefinition definition)
    {
        var variant = definition.RequestedThemeVariant == ThemeVariant.Light
            ? LiquidGlassVariant.Light
            : LiquidGlassVariant.Dark;

        var palette = LiquidGlassPalette.ForVariant(variant);
        var brush = LiquidGlassMaterials.CreateSpecularRim(palette, GlassElevation.Window);

        state.Brush = brush;
        window.Resources[ShellOuterRimKey] = brush;
    }

    private sealed class ParallaxState
    {
        public LinearGradientBrush? Brush { get; set; }
    }
}
