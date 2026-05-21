namespace OverlayUtility.Core.Models;

public sealed record OverlayWidgetTextComponent(
    string Text,
    OverlayWidgetTextRole Role) : OverlayWidgetComponent;
