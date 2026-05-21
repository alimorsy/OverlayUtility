namespace OverlayUtility.Core.Models;

public sealed record OverlayWindowState(
    bool IsAnchored,
    int RightMargin,
    int TopMargin,
    OverlayPoint? FloatingPosition)
{
    public static OverlayWindowState Default() => new(
        IsAnchored: true,
        RightMargin: 16,
        TopMargin: 56,
        FloatingPosition: null);
}
