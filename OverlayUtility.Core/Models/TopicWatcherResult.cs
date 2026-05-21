namespace OverlayUtility.Core.Models;

public sealed record TopicWatcherResult(
    string Id,
    string WatcherId,
    string ExternalId,
    string Title,
    string Url,
    DateTimeOffset DiscoveredAtUtc,
    bool IsNotified);
