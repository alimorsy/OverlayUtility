using Microsoft.Data.Sqlite;

namespace OverlayUtility.Infrastructure.Persistence.Migrations;

/// <summary>
/// Initial schema. Idempotent via <c>CREATE TABLE IF NOT EXISTS</c> so databases that pre-date
/// the migration runner adopt it without disruption.
/// </summary>
public sealed class M001_InitialSchema : IMigration
{
    public int Version => 1;
    public string Description => "Initial schema";

    public async Task ApplyAsync(SqliteConnection connection, SqliteTransaction transaction, CancellationToken cancellationToken)
    {
        foreach (var sql in EnumerateCommands())
        {
            await MigrationExtensions.ExecuteAsync(connection, transaction, sql, cancellationToken);
        }
    }

    private static IEnumerable<string> EnumerateCommands()
    {
        yield return
            """
            CREATE TABLE IF NOT EXISTS overlay_preferences (
                id INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
                is_visible INTEGER NOT NULL,
                is_anchored INTEGER NOT NULL,
                anchor INTEGER NOT NULL,
                right_margin INTEGER NOT NULL,
                top_margin INTEGER NOT NULL,
                floating_x INTEGER NULL,
                floating_y INTEGER NULL,
                display_mode INTEGER NOT NULL,
                theme INTEGER NOT NULL DEFAULT 0
            );
            """;

        yield return
            """
            CREATE TABLE IF NOT EXISTS widget_configurations (
                id TEXT NOT NULL PRIMARY KEY,
                kind INTEGER NOT NULL,
                display_name TEXT NOT NULL,
                symbol_or_target TEXT NULL,
                provider_key TEXT NULL,
                enabled INTEGER NOT NULL,
                poll_interval_seconds INTEGER NOT NULL,
                sort_order INTEGER NOT NULL,
                payload_json TEXT NULL
            );
            """;

        yield return
            """
            CREATE TABLE IF NOT EXISTS launch_actions (
                id TEXT NOT NULL PRIMARY KEY,
                label TEXT NOT NULL,
                action_type INTEGER NOT NULL,
                target TEXT NOT NULL,
                arguments TEXT NULL,
                enabled INTEGER NOT NULL,
                icon_path TEXT NULL
            );
            """;

        yield return
            """
            CREATE TABLE IF NOT EXISTS hotkey_bindings (
                id TEXT NOT NULL PRIMARY KEY,
                command_kind INTEGER NOT NULL,
                gesture TEXT NOT NULL,
                action_id TEXT NULL,
                enabled INTEGER NOT NULL
            );
            """;

        yield return
            """
            CREATE TABLE IF NOT EXISTS reminders (
                id TEXT NOT NULL PRIMARY KEY,
                title TEXT NOT NULL,
                message TEXT NOT NULL,
                due_at_utc TEXT NOT NULL,
                recurrence INTEGER NOT NULL,
                enabled INTEGER NOT NULL,
                last_fired_at_utc TEXT NULL
            );
            """;

        yield return
            """
            CREATE TABLE IF NOT EXISTS reminder_history (
                id TEXT NOT NULL PRIMARY KEY,
                reminder_id TEXT NOT NULL,
                fired_at_utc TEXT NOT NULL,
                message TEXT NOT NULL
            );
            """;

        yield return
            """
            CREATE TABLE IF NOT EXISTS topic_watchers (
                id TEXT NOT NULL PRIMARY KEY,
                name TEXT NOT NULL,
                query_text TEXT NOT NULL,
                provider_type INTEGER NOT NULL,
                enabled INTEGER NOT NULL,
                frequency_hours INTEGER NOT NULL,
                last_run_utc TEXT NULL,
                last_success_utc TEXT NULL
            );
            """;

        yield return
            """
            CREATE TABLE IF NOT EXISTS topic_watcher_results (
                id TEXT NOT NULL PRIMARY KEY,
                watcher_id TEXT NOT NULL,
                external_id TEXT NOT NULL,
                title TEXT NOT NULL,
                url TEXT NOT NULL,
                discovered_at_utc TEXT NOT NULL,
                is_notified INTEGER NOT NULL
            );
            """;

        yield return
            """
            CREATE UNIQUE INDEX IF NOT EXISTS ux_topic_watcher_results_external
            ON topic_watcher_results (watcher_id, external_id);
            """;

        yield return
            """
            CREATE TABLE IF NOT EXISTS scheduled_tasks (
                id TEXT NOT NULL PRIMARY KEY,
                name TEXT NOT NULL,
                handler_kind INTEGER NOT NULL,
                configuration_path TEXT NOT NULL,
                enabled INTEGER NOT NULL,
                schedule_kind INTEGER NOT NULL,
                run_at_utc TEXT NULL,
                local_time TEXT NULL,
                last_started_at_utc TEXT NULL,
                last_completed_at_utc TEXT NULL,
                last_succeeded_at_utc TEXT NULL
            );
            """;

        yield return
            """
            CREATE TABLE IF NOT EXISTS scheduled_task_runs (
                id TEXT NOT NULL PRIMARY KEY,
                task_id TEXT NOT NULL,
                started_at_utc TEXT NOT NULL,
                completed_at_utc TEXT NOT NULL,
                success INTEGER NOT NULL,
                summary TEXT NOT NULL,
                details TEXT NULL
            );
            """;
    }
}
