using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using OverlayUtility.App.Services;

namespace OverlayUtility.App.Styling.Aperture;

/// <summary>
/// Drives a cursor-responsive radial specular glow on an Aperture shell
/// window. The glow (a bright soft spot inside the shell) re-centers on
/// the cursor position, producing a visible "light source" the user is
/// dragging across the glass.
///
/// Implementation: swap the window's <c>Resources</c> entry for
/// <see cref="ApertureThemeResourceKeys.ShellSpecularCursorBrush"/> on
/// every <c>PointerMoved</c>. The ControlTheme binds to this resource via
/// <c>DynamicResource</c>, so the Border background updates automatically.
/// </summary>
public static class ApertureCursorParallax
{
    public static void AttachToShell(Window window, IOverlayThemeService themeService)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(themeService);

        var state = new ParallaxState
        {
            Variant = ResolveVariant(themeService.CurrentDefinition.RequestedThemeVariant),
        };

        ApplyRestBrush(window, state);
        themeService.ThemeChanged += definition =>
        {
            state.Variant = ResolveVariant(definition.RequestedThemeVariant);
            ApplyRestBrush(window, state);
        };

        window.AddHandler(InputElement.PointerExitedEvent, (_, _) =>
        {
            ApplyRestBrush(window, state);
        }, RoutingStrategies.Tunnel);

        window.AddHandler(InputElement.PointerMovedEvent, (_, args) =>
        {
            var width = window.Bounds.Width;
            var height = window.Bounds.Height;
            if (width <= 0 || height <= 0)
            {
                return;
            }

            var position = args.GetPosition(window);
            var normX01 = Math.Clamp(position.X / width, 0.0, 1.0);
            var normY01 = Math.Clamp(position.Y / height, 0.0, 1.0);

            var cursorCenter = new RelativePoint(normX01, normY01, RelativeUnit.Relative);
            window.Resources[ApertureThemeResourceKeys.ShellSpecularCursorBrush] =
                ApertureThemeBuilder.CreateCursorSpecular(state.Variant, cursorCenter);
        }, RoutingStrategies.Tunnel);
    }

    private static void ApplyRestBrush(Window window, ParallaxState state)
    {
        // At rest: centered radial glow (no cursor to target).
        var center = new RelativePoint(0.5, 0.5, RelativeUnit.Relative);
        window.Resources[ApertureThemeResourceKeys.ShellSpecularCursorBrush] =
            ApertureThemeBuilder.CreateCursorSpecular(state.Variant, center);
    }

    private static ApertureVariant ResolveVariant(ThemeVariant variant)
    {
        return variant == ThemeVariant.Light ? ApertureVariant.Light : ApertureVariant.Dark;
    }

    private sealed class ParallaxState
    {
        public ApertureVariant Variant { get; set; } = ApertureVariant.Dark;
    }
}
