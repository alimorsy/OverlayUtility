namespace OverlayUtility.Core.Models;

public sealed record OverlayWidgetInteraction(
    OverlayWidgetInteractionKind Kind,
    string? Target = null)
{
    public static OverlayWidgetInteraction None { get; } = new(OverlayWidgetInteractionKind.None);
}
