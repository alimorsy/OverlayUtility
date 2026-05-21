namespace OverlayUtility.Core.Models;

/// <summary>
/// A widget projection for the overlay. The rendered content lives exclusively in
/// <see cref="StandardLayout"/> and <see cref="CompactLayout"/>; <see cref="Title"/> is
/// kept as a metadata field for tooltips and secondary surfaces (for example the internet
/// health dashboard) and is not the source of truth for the card body.
/// </summary>
public sealed record OverlayWidget(
    string Id,
    OverlayWidgetKind Kind,
    int Order,
    string Title,
    WidgetFetchState State,
    DateTimeOffset? LastUpdatedUtc,
    OverlayWidgetLayout StandardLayout,
    OverlayWidgetLayout CompactLayout,
    string? CommandTarget = null,
    OverlayWidgetInteraction? Interaction = null);
