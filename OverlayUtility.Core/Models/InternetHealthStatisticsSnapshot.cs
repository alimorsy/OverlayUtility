namespace OverlayUtility.Core.Models;

public sealed record InternetHealthStatisticsSnapshot(
    string ProbeKey,
    string Target,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? LastProbeAtUtc,
    DateTimeOffset? LastSuccessfulProbeUtc,
    bool IsOnline,
    double? CurrentLatencyMilliseconds,
    int ConsecutiveFailureCount,
    InternetHealthAggregate LastMinute,
    InternetHealthAggregate LastFifteenMinutes,
    InternetHealthAggregate LastHour,
    InternetHealthAggregate Lifetime)
{
    public static InternetHealthStatisticsSnapshot Empty(string probeKey, string target) => new(
        ProbeKey: probeKey,
        Target: target,
        StartedAtUtc: null,
        LastProbeAtUtc: null,
        LastSuccessfulProbeUtc: null,
        IsOnline: false,
        CurrentLatencyMilliseconds: null,
        ConsecutiveFailureCount: 0,
        LastMinute: new InternetHealthAggregate(0, 0, 0, null),
        LastFifteenMinutes: new InternetHealthAggregate(0, 0, 0, null),
        LastHour: new InternetHealthAggregate(0, 0, 0, null),
        Lifetime: new InternetHealthAggregate(0, 0, 0, null));
}
