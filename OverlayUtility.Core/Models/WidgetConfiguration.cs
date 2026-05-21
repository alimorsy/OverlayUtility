namespace OverlayUtility.Core.Models;

public sealed record WidgetConfiguration(
    string Id,
    OverlayWidgetKind Kind,
    string DisplayName,
    WidgetPayload Payload,
    bool Enabled,
    int PollIntervalSeconds,
    int SortOrder)
{
    public static WidgetConfiguration CreateDefault(
        string id,
        OverlayWidgetKind kind,
        string displayName,
        int sortOrder,
        WidgetPayload? payload = null,
        int pollIntervalSeconds = 30)
        => new(
            Id: id,
            Kind: kind,
            DisplayName: displayName,
            Payload: payload ?? WidgetPayload.None,
            Enabled: true,
            PollIntervalSeconds: pollIntervalSeconds,
            SortOrder: sortOrder);
}
