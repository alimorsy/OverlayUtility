namespace OverlayUtility.Core.Models;

public sealed record TopicWatcher(
    string Id,
    string Name,
    string Query,
    TopicWatcherProviderType ProviderType,
    bool Enabled,
    int FrequencyHours,
    DateTimeOffset? LastRunUtc,
    DateTimeOffset? LastSuccessUtc);
