namespace OverlayUtility.Core.Models;

public sealed record OverlayWidgetBadgeComponent(
    string Text,
    OverlayWidgetBadgeTone Tone) : OverlayWidgetComponent;
