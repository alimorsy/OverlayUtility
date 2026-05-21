using OverlayUtility.Core.Models;

namespace OverlayUtility.Core.Interfaces;

/// <summary>
/// Append-mostly run history. Holds the records the background workers produce as they fire:
/// reminder history, topic watcher results, scheduled task runs. Kept separate from
/// <see cref="ISettingsStore"/> because the access patterns are different — these tables grow
/// unboundedly and are typically queried by id or appended to, never bulk-loaded by the
/// Settings UI in the same way the configuration entities are.
/// </summary>
public interface IRunHistoryStore
{
    // Reminder history
    Task AppendReminderHistoryAsync(ReminderHistory history, CancellationToken cancellationToken);
    Task<IReadOnlyList<ReminderHistory>> GetReminderHistoryAsync(CancellationToken cancellationToken);

    // Topic watcher results
    Task<IReadOnlyList<TopicWatcherResult>> GetTopicWatcherResultsAsync(string watcherId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TopicWatcherResult>> GetAllTopicWatcherResultsAsync(CancellationToken cancellationToken);
    Task UpsertTopicWatcherResultAsync(TopicWatcherResult result, CancellationToken cancellationToken);

    // Scheduled task runs
    Task AppendScheduledTaskRunAsync(ScheduledTaskRun run, CancellationToken cancellationToken);
    Task<IReadOnlyList<ScheduledTaskRun>> GetScheduledTaskRunsAsync(string taskId, CancellationToken cancellationToken);
}
