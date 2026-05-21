namespace OverlayUtility.Core.Models;

public sealed record ProbeSample(
    string Id,
    DateTimeOffset MeasuredAtUtc,
    bool IsSuccess,
    double? LatencyMilliseconds);
