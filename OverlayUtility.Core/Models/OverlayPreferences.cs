namespace OverlayUtility.Core.Models;

public sealed record OverlayPreferences(
    bool IsVisible,
    OverlayWindowState WindowState,
    OverlayWidgetDisplayMode DisplayMode,
    OverlayTheme Theme)
{
    public static OverlayPreferences Default() => new(
        IsVisible: true,
        WindowState: OverlayWindowState.Default(),
        DisplayMode: OverlayWidgetDisplayMode.Standard,
        Theme: OverlayTheme.Default);
}
