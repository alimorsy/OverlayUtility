namespace OverlayUtility.Core.Models;

public sealed record ScheduledTaskDefinition(
    string Id,
    string Name,
    ScheduledTaskHandlerKind HandlerKind,
    string ConfigurationPath,
    bool Enabled,
    ScheduledTaskSchedule Schedule,
    DateTimeOffset? LastStartedAtUtc,
    DateTimeOffset? LastCompletedAtUtc,
    DateTimeOffset? LastSucceededAtUtc)
{
    public ScheduledTaskDefinition WithRunStarted(DateTimeOffset startedAtUtc)
        => this with { LastStartedAtUtc = startedAtUtc };

    public ScheduledTaskDefinition WithRunCompleted(DateTimeOffset completedAtUtc, bool success)
        => this with
        {
            LastCompletedAtUtc = completedAtUtc,
            LastSucceededAtUtc = success ? completedAtUtc : LastSucceededAtUtc,
        };
}
