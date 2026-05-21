using OverlayUtility.Core.Models;

namespace OverlayUtility.Core.Interfaces;

/// <summary>
/// Single persistence facade for everything the user can configure: overlay preferences,
/// widgets, launch actions, hotkey bindings, reminders, topic watchers, and scheduled task
/// definitions. Replaces the previous one-repository-per-table layer; the access patterns
/// were uniform enough that the granularity wasn't paying for itself.
///
/// Append-mostly run history (reminder fires, topic watcher hits, scheduled task runs) lives
/// behind <see cref="IRunHistoryStore"/>.
/// </summary>
public interface ISettingsStore
{
    // Overlay preferences (single row)
    Task<OverlayPreferences> LoadPreferencesAsync(CancellationToken cancellationToken);
    Task<bool> PreferencesExistAsync(CancellationToken cancellationToken);
    Task SavePreferencesAsync(OverlayPreferences preferences, CancellationToken cancellationToken);

    // Widgets
    Task<IReadOnlyList<WidgetConfiguration>> GetWidgetsAsync(CancellationToken cancellationToken);
    Task UpsertWidgetAsync(WidgetConfiguration configuration, CancellationToken cancellationToken);

    /// <summary>
    /// Upserts a batch of configurations in a single transaction. Used by the overlay command
    /// dispatcher when a re-order or bulk edit needs to persist multiple rows atomically.
    /// </summary>
    Task UpsertWidgetsAsync(IReadOnlyList<WidgetConfiguration> configurations, CancellationToken cancellationToken);
    Task DeleteWidgetAsync(string id, CancellationToken cancellationToken);

    /// <summary>
    /// Atomic delete + sibling reindex. Used by <c>OverlayControlCoordinator.RemoveWidgetAsync</c>
    /// to close the race where the DELETE succeeded but the reindex UPSERTs failed — both
    /// operations now share a single transaction, so a partial failure leaves the store in a
    /// consistent state and the in-memory coordinator view never diverges from the DB.
    /// </summary>
    Task DeleteAndReindexWidgetsAsync(
        string idToDelete,
        IReadOnlyList<WidgetConfiguration> reindexedSiblings,
        CancellationToken cancellationToken);

    // Launch actions
    Task<IReadOnlyList<LaunchAction>> GetLaunchActionsAsync(CancellationToken cancellationToken);
    Task<LaunchAction?> GetLaunchActionByIdAsync(string id, CancellationToken cancellationToken);
    Task UpsertLaunchActionAsync(LaunchAction action, CancellationToken cancellationToken);
    Task DeleteLaunchActionAsync(string id, CancellationToken cancellationToken);

    // Hotkey bindings — UpsertHotkeyBindingAsync enforces the gesture-uniqueness rule that
    // used to live in SettingsWorkspaceService.
    Task<IReadOnlyList<HotkeyBinding>> GetHotkeyBindingsAsync(CancellationToken cancellationToken);
    Task UpsertHotkeyBindingAsync(HotkeyBinding binding, CancellationToken cancellationToken);
    Task DeleteHotkeyBindingAsync(string id, CancellationToken cancellationToken);

    // Reminders (definitions only — fires live in IRunHistoryStore)
    Task<IReadOnlyList<Reminder>> GetRemindersAsync(CancellationToken cancellationToken);
    Task UpsertReminderAsync(Reminder reminder, CancellationToken cancellationToken);
    Task DeleteReminderAsync(string id, CancellationToken cancellationToken);

    /// <summary>
    /// Conditional update used by <c>ReminderScheduler</c> to close the fire-twice race:
    /// the UPDATE only succeeds if the row's <c>LastFiredAtUtc</c> still matches
    /// <paramref name="expectedLastFiredAtUtc"/>. If another scheduler tick already fired the
    /// reminder and bumped the timestamp, the update returns <c>false</c> and the caller
    /// should skip this iteration instead of firing a duplicate notification.
    /// </summary>
    /// <returns><c>true</c> if the row was updated; <c>false</c> if the precondition failed.</returns>
    Task<bool> TryCommitReminderFireAsync(
        Reminder reminder,
        DateTimeOffset? expectedLastFiredAtUtc,
        CancellationToken cancellationToken);

    // Topic watchers (definitions only — discovered results live in IRunHistoryStore)
    Task<IReadOnlyList<TopicWatcher>> GetTopicWatchersAsync(CancellationToken cancellationToken);
    Task UpsertTopicWatcherAsync(TopicWatcher watcher, CancellationToken cancellationToken);
    Task DeleteTopicWatcherAsync(string id, CancellationToken cancellationToken);

    // Scheduled task definitions (runs live in IRunHistoryStore)
    Task<IReadOnlyList<ScheduledTaskDefinition>> GetScheduledTasksAsync(CancellationToken cancellationToken);
    Task UpsertScheduledTaskAsync(ScheduledTaskDefinition definition, CancellationToken cancellationToken);
    Task DeleteScheduledTaskAsync(string id, CancellationToken cancellationToken);

    /// <summary>
    /// One-shot aggregated load for the Settings UI. Issues all queries against a single
    /// SQLite connection so the Settings window does not pay seven round-trips on open.
    /// </summary>
    Task<SettingsSnapshot> LoadSnapshotAsync(CancellationToken cancellationToken);
}
