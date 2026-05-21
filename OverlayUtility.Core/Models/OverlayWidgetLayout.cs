namespace OverlayUtility.Core.Models;

public sealed record OverlayWidgetLayout(
    IReadOnlyList<OverlayWidgetRow> Rows,
    OverlayWidgetIndicator? TopRightIndicator = null)
{
    public static OverlayWidgetLayout Empty() => new(Array.Empty<OverlayWidgetRow>());
}
