namespace OverlayUtility.App.Styling.Glass;

/// <summary>
/// Apple's Liquid Glass behaves differently per surface size: thinner glass
/// for small chips, thicker for sheets. This enum drives shadow stacks,
/// rim intensity, and tint depth in <see cref="LiquidGlassMaterials"/>.
/// </summary>
public enum GlassElevation
{
    Tile,
    Tool,
    Card,
    Sheet,
    Window,
    Notification,
}
