namespace OverlayUtility.Core.Models;

public sealed record OverlayWidgetIndicator(
    OverlayWidgetIndicatorVisual Visual,
    OverlayWidgetIndicatorTone Tone,
    string ToolTip);
