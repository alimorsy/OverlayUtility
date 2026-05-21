using OverlayUtility.Core.Diagnostics;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Infrastructure.Services;

public sealed class ScheduledTaskScheduler : IScheduledTaskScheduler, IDisposable
{
    private readonly IAppErrorReporter _errorReporter;
    private readonly IReadOnlyDictionary<ScheduledTaskHandlerKind, IScheduledTaskHandler> _handlers;
    private readonly IRunHistoryStore _runHistoryStore;
    private readonly ISettingsStore _settingsStore;
    private readonly SemaphoreSlim _syncRoot = new(1, 1);
    private readonly TimeProvider _timeProvider;
    private bool _disposed;

    public ScheduledTaskScheduler(
        IEnumerable<IScheduledTaskHandler> handlers,
        ISettingsStore settingsStore,
        IRunHistoryStore runHistoryStore,
        TimeProvider timeProvider,
        IAppErrorReporter errorReporter)
    {
        _handlers = handlers.ToDictionary(handler => handler.Kind);
        _settingsStore = settingsStore;
        _runHistoryStore = runHistoryStore;
        _timeProvider = timeProvider;
        _errorReporter = errorReporter;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _syncRoot.Dispose();
        _disposed = true;
    }

    public async Task CheckAsync(CancellationToken cancellationToken)
    {
        await _syncRoot.WaitAsync(cancellationToken);
        try
        {
            var now = _timeProvider.GetUtcNow();
            var definitions = await _settingsStore.GetScheduledTasksAsync(cancellationToken);

            foreach (var definition in definitions.Where(definition => definition.Enabled && IsDue(definition, now)))
            {
                await ExecuteDueTaskAsync(definition, cancellationToken);
            }
        }
        finally
        {
            _syncRoot.Release();
        }
    }

    private async Task ExecuteDueTaskAsync(ScheduledTaskDefinition definition, CancellationToken cancellationToken)
    {
        var startedAtUtc = _timeProvider.GetUtcNow();
        var startedDefinition = definition.WithRunStarted(startedAtUtc);
        await _settingsStore.UpsertScheduledTaskAsync(startedDefinition, cancellationToken);

        ScheduledTaskExecutionResult result;

        try
        {
            if (!_handlers.TryGetValue(definition.HandlerKind, out var handler))
            {
                result = new ScheduledTaskExecutionResult(
                    Success: false,
                    Summary: $"No scheduled-task handler is registered for '{definition.HandlerKind}'.");
            }
            else
            {
                result = await handler.ExecuteAsync(startedDefinition, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _errorReporter.Report(
                source: "ScheduledTaskScheduler",
                operation: $"Execute scheduled task '{definition.Name}'",
                exception: ex,
                severity: ErrorSeverity.Warning);
            result = new ScheduledTaskExecutionResult(
                Success: false,
                Summary: $"Task '{definition.Name}' failed.",
                Details: ex.ToString());
        }

        var completedAtUtc = _timeProvider.GetUtcNow();
        var completedDefinition = startedDefinition.WithRunCompleted(completedAtUtc, result.Success);

        if (definition.Schedule.Kind == ScheduledTaskScheduleKind.OnceUtc)
        {
            completedDefinition = completedDefinition with { Enabled = false };
        }

        await _settingsStore.UpsertScheduledTaskAsync(completedDefinition, cancellationToken);
        await _runHistoryStore.AppendScheduledTaskRunAsync(
            new ScheduledTaskRun(
                Id: Guid.NewGuid().ToString("N"),
                TaskId: definition.Id,
                StartedAtUtc: startedAtUtc,
                CompletedAtUtc: completedAtUtc,
                Success: result.Success,
                Summary: result.Summary,
                Details: result.Details),
            cancellationToken);
    }

    private DateTimeOffset GetMostRecentDueInstantUtc(ScheduledTaskDefinition definition, DateTimeOffset nowUtc)
    {
        return definition.Schedule.Kind switch
        {
            ScheduledTaskScheduleKind.OnceUtc when definition.Schedule.RunAtUtc.HasValue => definition.Schedule.RunAtUtc.Value,
            ScheduledTaskScheduleKind.DailyLocalTime when definition.Schedule.LocalTime.HasValue => ResolveMostRecentDailyOccurrenceUtc(
                definition.Schedule.LocalTime.Value,
                nowUtc),
            _ => DateTimeOffset.MaxValue,
        };
    }

    /// <summary>
    /// Returns the most recent daily occurrence at or before <paramref name="nowUtc"/>. This
    /// yields catch-up semantics: if the process was suspended across one or more scheduled
    /// wall-clock times, the first check on wake will fire the most recent missed occurrence
    /// exactly once (because <c>LastCompletedAtUtc</c> will be strictly less than the returned
    /// instant). Without this, the prior implementation always resolved to "today's occurrence"
    /// and could silently skip a day.
    /// </summary>
    private static DateTimeOffset ResolveMostRecentDailyOccurrenceUtc(TimeOnly localTime, DateTimeOffset nowUtc)
    {
        var localNow = TimeZoneInfo.ConvertTime(nowUtc, TimeZoneInfo.Local);
        var localToday = localNow.Date + localTime.ToTimeSpan();
        var localMostRecent = localToday > localNow.DateTime
            ? localToday.AddDays(-1)
            : localToday;

        // Stepping forward past a spring-forward DST hole keeps the conversion legal; the
        // missed-by-DST occurrence effectively fires one hour later in local time that day.
        if (TimeZoneInfo.Local.IsInvalidTime(localMostRecent))
        {
            localMostRecent = localMostRecent.AddHours(1);
        }

        var scheduledUtc = TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(localMostRecent, DateTimeKind.Unspecified),
            TimeZoneInfo.Local);

        return new DateTimeOffset(scheduledUtc, TimeSpan.Zero);
    }

    private bool IsDue(ScheduledTaskDefinition definition, DateTimeOffset nowUtc)
    {
        var scheduledInstantUtc = GetMostRecentDueInstantUtc(definition, nowUtc);
        if (scheduledInstantUtc == DateTimeOffset.MaxValue || scheduledInstantUtc > nowUtc)
        {
            return false;
        }

        return definition.LastCompletedAtUtc is null || definition.LastCompletedAtUtc < scheduledInstantUtc;
    }
}
