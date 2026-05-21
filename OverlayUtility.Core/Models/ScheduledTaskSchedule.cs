namespace OverlayUtility.Core.Models;

public sealed record ScheduledTaskSchedule
{
    public ScheduledTaskScheduleKind Kind { get; }
    public DateTimeOffset? RunAtUtc { get; }
    public TimeOnly? LocalTime { get; }

    public ScheduledTaskSchedule(ScheduledTaskScheduleKind Kind, DateTimeOffset? RunAtUtc, TimeOnly? LocalTime)
    {
        switch (Kind)
        {
            case ScheduledTaskScheduleKind.OnceUtc when RunAtUtc is null:
                throw new ArgumentException("OnceUtc schedule requires a non-null RunAtUtc.", nameof(RunAtUtc));
            case ScheduledTaskScheduleKind.DailyLocalTime when LocalTime is null:
                throw new ArgumentException("DailyLocalTime schedule requires a non-null LocalTime.", nameof(LocalTime));
        }

        this.Kind = Kind;
        this.RunAtUtc = RunAtUtc;
        this.LocalTime = LocalTime;
    }

    public static ScheduledTaskSchedule Once(DateTimeOffset runAtUtc) => new(
        ScheduledTaskScheduleKind.OnceUtc,
        runAtUtc,
        null);

    public static ScheduledTaskSchedule DailyAt(TimeOnly localTime) => new(
        ScheduledTaskScheduleKind.DailyLocalTime,
        null,
        localTime);
}
