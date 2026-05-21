using Microsoft.Data.Sqlite;

namespace OverlayUtility.Infrastructure.Persistence.Migrations;

/// <summary>
/// Drops columns that are no longer part of the domain model:
///
/// - <c>overlay_preferences.anchor</c> — leftover from the Layer 1 collapse of the single-value
///   <c>OverlayAnchor</c> enum.
/// - <c>widget_configurations.symbol_or_target</c> and <c>provider_key</c> — leftover from the
///   Layer 1 introduction of the discriminated <see cref="OverlayUtility.Core.Models.WidgetPayload"/>.
/// - The legacy ISO-8601 <c>*_utc</c> TEXT timestamp columns now that M004's backfill has
///   populated their <c>*_utc_ms</c> INTEGER counterparts and the Dapper-based stores read and
///   write only the integer columns.
///
/// SQLite 3.35+ supports <c>ALTER TABLE DROP COLUMN</c> as long as the column is not part of an
/// index, foreign key, trigger, or generated column. None of the columns dropped here are
/// referenced by any of those, so the drops succeed inside the migration's transaction.
/// </summary>
public sealed class M005_DropDeadAndLegacyColumns : IMigration
{
    public int Version => 5;
    public string Description => "Drop dead Layer 1 columns and legacy ISO timestamp columns";

    public async Task ApplyAsync(SqliteConnection connection, SqliteTransaction transaction, CancellationToken cancellationToken)
    {
        // Layer 1 leftovers
        await MigrationExtensions.DropColumnIfExistsAsync(connection, transaction, "overlay_preferences", "anchor", cancellationToken);
        await MigrationExtensions.DropColumnIfExistsAsync(connection, transaction, "widget_configurations", "symbol_or_target", cancellationToken);
        await MigrationExtensions.DropColumnIfExistsAsync(connection, transaction, "widget_configurations", "provider_key", cancellationToken);

        // Reminders
        await MigrationExtensions.DropColumnIfExistsAsync(connection, transaction, "reminders", "due_at_utc", cancellationToken);
        await MigrationExtensions.DropColumnIfExistsAsync(connection, transaction, "reminders", "last_fired_at_utc", cancellationToken);

        // Reminder history
        await MigrationExtensions.DropColumnIfExistsAsync(connection, transaction, "reminder_history", "fired_at_utc", cancellationToken);

        // Topic watchers
        await MigrationExtensions.DropColumnIfExistsAsync(connection, transaction, "topic_watchers", "last_run_utc", cancellationToken);
        await MigrationExtensions.DropColumnIfExistsAsync(connection, transaction, "topic_watchers", "last_success_utc", cancellationToken);

        // Topic watcher results
        await MigrationExtensions.DropColumnIfExistsAsync(connection, transaction, "topic_watcher_results", "discovered_at_utc", cancellationToken);

        // Scheduled tasks
        await MigrationExtensions.DropColumnIfExistsAsync(connection, transaction, "scheduled_tasks", "run_at_utc", cancellationToken);
        await MigrationExtensions.DropColumnIfExistsAsync(connection, transaction, "scheduled_tasks", "last_started_at_utc", cancellationToken);
        await MigrationExtensions.DropColumnIfExistsAsync(connection, transaction, "scheduled_tasks", "last_completed_at_utc", cancellationToken);
        await MigrationExtensions.DropColumnIfExistsAsync(connection, transaction, "scheduled_tasks", "last_succeeded_at_utc", cancellationToken);

        // Scheduled task runs
        await MigrationExtensions.DropColumnIfExistsAsync(connection, transaction, "scheduled_task_runs", "started_at_utc", cancellationToken);
        await MigrationExtensions.DropColumnIfExistsAsync(connection, transaction, "scheduled_task_runs", "completed_at_utc", cancellationToken);
    }
}
