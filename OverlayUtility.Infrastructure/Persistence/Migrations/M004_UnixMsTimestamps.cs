using Microsoft.Data.Sqlite;

namespace OverlayUtility.Infrastructure.Persistence.Migrations;

/// <summary>
/// Adds <c>*_utc_ms INTEGER</c> columns alongside the legacy ISO-8601 TEXT timestamp columns and
/// backfills them from the existing data. New writes target the integer columns; reads prefer
/// them and fall back to parsing the legacy text column when the integer column is NULL (for
/// rows written before the migration by a legacy build).
/// </summary>
public sealed class M004_UnixMsTimestamps : IMigration
{
    public int Version => 4;
    public string Description => "Add *_utc_ms INTEGER timestamp columns";

    private static readonly (string Table, string LegacyColumn, string NewColumn)[] Columns =
    {
        ("reminders", "due_at_utc", "due_at_utc_ms"),
        ("reminders", "last_fired_at_utc", "last_fired_at_utc_ms"),
        ("reminder_history", "fired_at_utc", "fired_at_utc_ms"),
        ("topic_watchers", "last_run_utc", "last_run_utc_ms"),
        ("topic_watchers", "last_success_utc", "last_success_utc_ms"),
        ("topic_watcher_results", "discovered_at_utc", "discovered_at_utc_ms"),
        ("scheduled_tasks", "last_started_at_utc", "last_started_at_utc_ms"),
        ("scheduled_tasks", "last_completed_at_utc", "last_completed_at_utc_ms"),
        ("scheduled_tasks", "last_succeeded_at_utc", "last_succeeded_at_utc_ms"),
        ("scheduled_tasks", "run_at_utc", "run_at_utc_ms"),
        ("scheduled_task_runs", "started_at_utc", "started_at_utc_ms"),
        ("scheduled_task_runs", "completed_at_utc", "completed_at_utc_ms"),
    };

    public async Task ApplyAsync(SqliteConnection connection, SqliteTransaction transaction, CancellationToken cancellationToken)
    {
        foreach (var (table, legacyColumn, newColumn) in Columns)
        {
            await MigrationExtensions.AddColumnIfMissingAsync(
                connection,
                transaction,
                tableName: table,
                columnName: newColumn,
                definition: "INTEGER NULL",
                cancellationToken);

            // Backfill the integer column from any rows that still have a legacy string value.
            // SQLite's strftime('%s', ...) emits seconds from a valid ISO-8601 timestamp; multiply
            // by 1000 to get milliseconds. Rows with a NULL legacy value leave the integer NULL.
            await MigrationExtensions.ExecuteAsync(
                connection,
                transaction,
                $"""
                UPDATE {table}
                SET {newColumn} = CAST(strftime('%s', {legacyColumn}) AS INTEGER) * 1000
                WHERE {newColumn} IS NULL AND {legacyColumn} IS NOT NULL;
                """,
                cancellationToken);
        }

        // Move the reminders due-at index onto the new INTEGER column and drop the now-unused
        // text-column index. Query plans are considerably tighter against integers.
        await MigrationExtensions.ExecuteAsync(
            connection,
            transaction,
            "DROP INDEX IF EXISTS ix_reminders_due_at_utc;",
            cancellationToken);

        await MigrationExtensions.ExecuteAsync(
            connection,
            transaction,
            "CREATE INDEX IF NOT EXISTS ix_reminders_due_at_utc_ms ON reminders (due_at_utc_ms);",
            cancellationToken);
    }
}
