namespace OverlayUtility.Infrastructure.Configuration;

/// <summary>
/// Polling cadences for the hosted services that keep the overlay fresh. Bound from
/// configuration (section <c>OverlayUtility:Background</c>) and resolved via
/// <c>IOptions&lt;OverlayBackgroundOptions&gt;</c>.
/// </summary>
public sealed class OverlayBackgroundOptions
{
    public const string SectionName = "OverlayUtility:Background";

    /// <summary>
    /// Interval at which <c>OverlayControlService</c> wakes the coordinator. This is the
    /// upper bound on how often widgets can refresh; individual widgets still honour their
    /// own poll intervals.
    /// </summary>
    public TimeSpan OverlayRefreshInterval { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Interval at which the reminder scheduler scans for due reminders.
    /// </summary>
    public TimeSpan ReminderCheckInterval { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Interval at which the scheduled-task runner checks for due tasks.
    /// </summary>
    public TimeSpan ScheduledTaskCheckInterval { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Interval at which the topic watcher runner polls. Individual watchers still observe
    /// their configured per-watcher frequency on top of this.
    /// </summary>
    public TimeSpan TopicWatcherCheckInterval { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Interval at which <c>HotkeyRegistrationService</c> reconciles configured bindings with
    /// the active global hotkey service.
    /// </summary>
    public TimeSpan HotkeyReconcileInterval { get; set; } = TimeSpan.FromSeconds(15);
}
