using OverlayUtility.Core.Diagnostics;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Infrastructure.Services;

public sealed class ReminderScheduler : IReminderScheduler
{
    private readonly IAppErrorReporter _errorReporter;
    private readonly INotificationService _notificationService;
    private readonly IRunHistoryStore _runHistoryStore;
    private readonly ISettingsStore _settingsStore;
    private readonly TimeProvider _timeProvider;

    public ReminderScheduler(
        ISettingsStore settingsStore,
        IRunHistoryStore runHistoryStore,
        INotificationService notificationService,
        IAppErrorReporter errorReporter,
        TimeProvider timeProvider)
    {
        _settingsStore = settingsStore;
        _runHistoryStore = runHistoryStore;
        _notificationService = notificationService;
        _errorReporter = errorReporter;
        _timeProvider = timeProvider;
    }

    public async Task CheckAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var reminders = await _settingsStore.GetRemindersAsync(cancellationToken);

        foreach (var reminder in reminders.Where(reminder => reminder.Enabled && reminder.DueAtUtc <= now))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (reminder.LastFiredAtUtc is not null && reminder.LastFiredAtUtc >= reminder.DueAtUtc)
            {
                continue;
            }

            try
            {
                var updatedReminder = reminder with
                {
                    LastFiredAtUtc = now,
                };

                updatedReminder = reminder.Recurrence switch
                {
                    ReminderRecurrence.OneTime => updatedReminder with { Enabled = false },
                    ReminderRecurrence.Daily => updatedReminder with { DueAtUtc = MoveToFuture(reminder.DueAtUtc, now, TimeSpan.FromDays(1)) },
                    ReminderRecurrence.Weekly => updatedReminder with { DueAtUtc = MoveToFuture(reminder.DueAtUtc, now, TimeSpan.FromDays(7)) },
                    _ => updatedReminder,
                };

                // Claim the fire FIRST via the store's optimistic update. If a concurrent
                // scheduler tick already fired this reminder, the precondition fails and we
                // skip — notify + append-history never happen, so the user never sees a
                // duplicate notification. The cost is that notification is now behind a DB
                // round-trip; in practice SQLite in WAL mode handles this in <1ms.
                var claimed = await _settingsStore.TryCommitReminderFireAsync(
                    updatedReminder,
                    expectedLastFiredAtUtc: reminder.LastFiredAtUtc,
                    cancellationToken);

                if (!claimed)
                {
                    continue;
                }

                await _notificationService.NotifyAsync(reminder.Title, reminder.Message, cancellationToken);

                await _runHistoryStore.AppendReminderHistoryAsync(
                    new ReminderHistory(
                        Id: Guid.NewGuid().ToString("N"),
                        ReminderId: reminder.Id,
                        FiredAtUtc: now,
                        Message: reminder.Message),
                    cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Per-reminder failures do not abort the loop: another reminder might still
                // fire successfully. The error is reported so the Diagnostics UI surfaces it.
                _errorReporter.Report(
                    source: "ReminderScheduler",
                    operation: $"Fire reminder '{reminder.Title}'",
                    exception: ex,
                    severity: ErrorSeverity.Warning);
            }
        }
    }

    private static DateTimeOffset MoveToFuture(DateTimeOffset dueAtUtc, DateTimeOffset nowUtc, TimeSpan step)
    {
        if (dueAtUtc > nowUtc)
        {
            return dueAtUtc;
        }

        // Closed-form: compute how many full steps fit between dueAtUtc and nowUtc, then
        // jump forward by that count + 1. The previous while-loop was O(n) in the number of
        // missed occurrences — a daily reminder that hasn't fired in 3 years would loop
        // ~1095 times. This is O(1).
        var elapsed = (nowUtc - dueAtUtc).Ticks;
        var stepTicks = step.Ticks;
        var stepsNeeded = (elapsed / stepTicks) + 1;
        return dueAtUtc.AddTicks(stepsNeeded * stepTicks);
    }
}
