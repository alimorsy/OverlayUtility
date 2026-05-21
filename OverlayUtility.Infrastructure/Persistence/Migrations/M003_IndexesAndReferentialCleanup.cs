using Microsoft.Data.Sqlite;

namespace OverlayUtility.Infrastructure.Persistence.Migrations;

/// <summary>
/// Adds the indexes needed by hosted-service hot paths and the referential-cleanup triggers that
/// replace the missing foreign keys on legacy tables. SQLite cannot add true FK constraints via
/// <c>ALTER TABLE</c>, so the post-delete triggers keep child rows in sync instead.
/// </summary>
public sealed class M003_IndexesAndReferentialCleanup : IMigration
{
    public int Version => 3;
    public string Description => "Indexes and referential cleanup triggers";

    public async Task ApplyAsync(SqliteConnection connection, SqliteTransaction transaction, CancellationToken cancellationToken)
    {
        foreach (var sql in EnumerateCommands())
        {
            await MigrationExtensions.ExecuteAsync(connection, transaction, sql, cancellationToken);
        }
    }

    private static IEnumerable<string> EnumerateCommands()
    {
        // Reminder scheduler scans enabled + due reminders every 30s. An index on due_at_utc
        // lets the scheduler short-circuit when nothing is due.
        yield return
            """
            CREATE INDEX IF NOT EXISTS ix_reminders_due_at_utc
            ON reminders (due_at_utc);
            """;

        // SettingsWorkspaceService used to fan out GetResultsAsync per-watcher; even after the
        // N+1 fix, a covering index keeps the grouped query cheap.
        yield return
            """
            CREATE INDEX IF NOT EXISTS ix_topic_watcher_results_watcher_id
            ON topic_watcher_results (watcher_id);
            """;

        // Scheduled-task run history is queried by task_id (most-recent-first).
        yield return
            """
            CREATE INDEX IF NOT EXISTS ix_scheduled_task_runs_task_id
            ON scheduled_task_runs (task_id);
            """;

        // Clean up child rows automatically when a parent row is deleted. SQLite's ALTER TABLE
        // cannot add a REFERENCES clause retroactively, so triggers approximate ON DELETE CASCADE
        // for reminder_history / topic_watcher_results / scheduled_task_runs.
        yield return
            """
            CREATE TRIGGER IF NOT EXISTS trg_reminders_after_delete
            AFTER DELETE ON reminders
            FOR EACH ROW
            BEGIN
                DELETE FROM reminder_history WHERE reminder_id = OLD.id;
            END;
            """;

        yield return
            """
            CREATE TRIGGER IF NOT EXISTS trg_topic_watchers_after_delete
            AFTER DELETE ON topic_watchers
            FOR EACH ROW
            BEGIN
                DELETE FROM topic_watcher_results WHERE watcher_id = OLD.id;
            END;
            """;

        yield return
            """
            CREATE TRIGGER IF NOT EXISTS trg_scheduled_tasks_after_delete
            AFTER DELETE ON scheduled_tasks
            FOR EACH ROW
            BEGIN
                DELETE FROM scheduled_task_runs WHERE task_id = OLD.id;
            END;
            """;
    }
}
