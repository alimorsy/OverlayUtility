namespace OverlayUtility.Core.Models;

public sealed record ScheduledTaskRun(
    string Id,
    string TaskId,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset CompletedAtUtc,
    bool Success,
    string Summary,
    string? Details);
