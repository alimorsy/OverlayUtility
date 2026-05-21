using Avalonia.Controls;
using Avalonia.Media.Transformation;
using Avalonia.Threading;

namespace OverlayUtility.App.Styling.Glass;

/// <summary>
/// Liquid Glass motion constants and helpers. Apple's design language calls for
/// elements to "materialize" rather than fade — opacity rises in lockstep with a
/// small scale-up so the surface feels like it's solidifying out of the air.
///
/// Layout animations (slide, widget materialize) share the same easing family
/// (QuadraticEaseOut) and sit within the same 240–320 ms timing budget so every
/// motion in the overlay feels like it comes from the same physical system.
/// </summary>
public static class GlassWindowMotion
{
    private const string DefaultRootName = "ShellRoot";

    /// <summary>Duration of the window materialize entrance (opacity + scale).</summary>
    public const int MaterializeDurationMs = 320;

    /// <summary>Duration of widget position slide when layout changes.</summary>
    public const int LayoutSlideDurationMs = 300;

    /// <summary>Duration of new-widget materialize (opacity + scale at slot).</summary>
    public const int LayoutMaterializeDurationMs = 260;

    /// <summary>Duration of the window width + position resize tween.</summary>
    public const int WindowResizeDurationMs = 320;

    public static void Materialize(Window window, string rootName = DefaultRootName)
    {
        var root = window.FindControl<ContentControl>(rootName);
        if (root is null)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            root.Opacity = 1;
            root.RenderTransform = TransformOperations.Parse("scale(1)");
        }, DispatcherPriority.Render);
    }
}
