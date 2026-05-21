namespace OverlayUtility.Core.Models;

public sealed record ScheduledTaskExecutionResult(
    bool Success,
    string Summary,
    string? Details = null);
