using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using OverlayUtility.Infrastructure.Persistence;
using OverlayUtility.Infrastructure.Persistence.Migrations;
using OverlayUtility.Infrastructure.Services;
using OverlayUtility.Infrastructure.Tests.Fakes;

namespace OverlayUtility.Infrastructure.Tests;

/// <summary>
/// Regression coverage for the migration runner. Specifically asserts that running migrations
/// against a database that pre-dates the runner — i.e. one that already has the legacy
/// reminders/topic_watchers/scheduled_tasks tables but no <c>schema_migrations</c> table and no
/// <c>*_utc_ms</c> columns — brings the schema up to date. The original implementation silently
/// dropped the ALTER TABLE statements because the migration commands did not have their
/// <see cref="SqliteCommand.Transaction"/> property set, so they ran without participating in
/// the runner's transaction and the schema mutations failed to take effect on legacy DBs.
/// </summary>
public sealed class SchemaMigrationRunnerTests : IDisposable
{
    private static readonly int[] ExpectedMigrationVersions = [1, 2, 3, 4, 5];

    private readonly string _tempDirectory;

    public SchemaMigrationRunnerTests()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "OverlayUtility.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
    }

    [Fact]
    public async Task Initialize_BringsLegacySchema_UpToDateWithUtcMsColumns()
    {
        var appDataDirectoryProvider = new TestAppDataDirectoryProvider(_tempDirectory);
        var connectionFactory = new SqliteConnectionFactory(appDataDirectoryProvider);

        // Step 1: simulate the on-disk DB that pre-dates the migration runner. The schema looks
        // exactly like the original DatabaseInitializer's CREATE TABLE commands — no
        // schema_migrations table, no *_utc_ms columns, no payload_json column on widget_configurations.
        await using (var seedConnection = await connectionFactory.OpenConnectionAsync(CancellationToken.None))
        {
            foreach (var sql in EnumerateLegacySchemaCommands())
            {
                await using var command = seedConnection.CreateCommand();
                command.CommandText = sql;
                await command.ExecuteNonQueryAsync(CancellationToken.None);
            }

            // Insert a legacy reminder row that the new code will eventually need to read via
            // the new INTEGER columns. The backfill in M004 should populate due_at_utc_ms from
            // the existing TEXT timestamp, and the new repository should read it back correctly.
            await using var insert = seedConnection.CreateCommand();
            insert.CommandText =
                """
                INSERT INTO reminders (id, title, message, due_at_utc, recurrence, enabled, last_fired_at_utc)
                VALUES ('legacy-1', 'Legacy', 'Pre-migration row', '2026-04-10T10:00:00Z', 0, 1, NULL);
                """;
            await insert.ExecuteNonQueryAsync(CancellationToken.None);
        }

        // Step 2: run the new database initializer with the full migration set, exactly as the
        // production app does on first launch after upgrading.
        var runner = new SchemaMigrationRunner(NullLogger<SchemaMigrationRunner>.Instance);
        var migrations = new IMigration[]
        {
            new M001_InitialSchema(),
            new M002_LegacyColumnAdds(),
            new M003_IndexesAndReferentialCleanup(),
            new M004_UnixMsTimestamps(),
            new M005_DropDeadAndLegacyColumns(),
        };
        var initializer = new DatabaseInitializer(
            connectionFactory,
            runner,
            migrations,
            NullLogger<DatabaseInitializer>.Instance);

        await initializer.InitializeAsync(CancellationToken.None);

        // Step 3: assert the new columns exist, the legacy text columns are gone (M005), and
        // the M004 backfill populated the integer column from the legacy ISO string.
        await using var verifyConnection = await connectionFactory.OpenConnectionAsync(CancellationToken.None);

        Assert.True(await ColumnExistsAsync(verifyConnection, "reminders", "due_at_utc_ms"));
        Assert.True(await ColumnExistsAsync(verifyConnection, "reminders", "last_fired_at_utc_ms"));
        Assert.True(await ColumnExistsAsync(verifyConnection, "reminder_history", "fired_at_utc_ms"));
        Assert.True(await ColumnExistsAsync(verifyConnection, "topic_watchers", "last_run_utc_ms"));
        Assert.True(await ColumnExistsAsync(verifyConnection, "topic_watcher_results", "discovered_at_utc_ms"));
        Assert.True(await ColumnExistsAsync(verifyConnection, "scheduled_tasks", "last_started_at_utc_ms"));
        Assert.True(await ColumnExistsAsync(verifyConnection, "scheduled_task_runs", "started_at_utc_ms"));
        Assert.True(await ColumnExistsAsync(verifyConnection, "widget_configurations", "payload_json"));

        Assert.False(await ColumnExistsAsync(verifyConnection, "reminders", "due_at_utc"));
        Assert.False(await ColumnExistsAsync(verifyConnection, "overlay_preferences", "anchor"));
        Assert.False(await ColumnExistsAsync(verifyConnection, "widget_configurations", "symbol_or_target"));

        await using var probe = verifyConnection.CreateCommand();
        probe.CommandText = "SELECT due_at_utc_ms FROM reminders WHERE id = 'legacy-1';";
        var raw = await probe.ExecuteScalarAsync(CancellationToken.None);
        Assert.NotNull(raw);
        Assert.NotEqual(DBNull.Value, raw);
        var expectedMs = new DateTimeOffset(2026, 4, 10, 10, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
        Assert.Equal(expectedMs, Convert.ToInt64(raw, CultureInfo.InvariantCulture));

        // Step 4: the new SqliteSettingsStore (Dapper) should be able to read the legacy row
        // end-to-end through the new column. This is the regression that previously surfaced as
        // "no such column: due_at_utc_ms" against legacy databases.
        DapperBootstrap.Configure();
        var runHistory = new SqliteRunHistoryStore(connectionFactory);
        var settingsStore = new SqliteSettingsStore(
            connectionFactory,
            runHistory,
            new StubGlobalHotkeyService(),
            new StubTrayService(),
            new StubAudioOutputService(),
            appDataDirectoryProvider,
            NullLogger<SqliteSettingsStore>.Instance);
        var reminders = await settingsStore.GetRemindersAsync(CancellationToken.None);
        var legacyReminder = Assert.Single(reminders);
        Assert.Equal("legacy-1", legacyReminder.Id);
        Assert.Equal(new DateTimeOffset(2026, 4, 10, 10, 0, 0, TimeSpan.Zero), legacyReminder.DueAtUtc);
    }

    [Fact]
    public async Task Initialize_IsIdempotent_WhenRunTwiceAgainstTheSameDatabase()
    {
        var appDataDirectoryProvider = new TestAppDataDirectoryProvider(_tempDirectory);
        var connectionFactory = new SqliteConnectionFactory(appDataDirectoryProvider);
        var runner = new SchemaMigrationRunner(NullLogger<SchemaMigrationRunner>.Instance);
        var migrations = new IMigration[]
        {
            new M001_InitialSchema(),
            new M002_LegacyColumnAdds(),
            new M003_IndexesAndReferentialCleanup(),
            new M004_UnixMsTimestamps(),
            new M005_DropDeadAndLegacyColumns(),
        };
        var initializer = new DatabaseInitializer(
            connectionFactory,
            runner,
            migrations,
            NullLogger<DatabaseInitializer>.Instance);

        await initializer.InitializeAsync(CancellationToken.None);
        await initializer.InitializeAsync(CancellationToken.None);

        await using var verifyConnection = await connectionFactory.OpenConnectionAsync(CancellationToken.None);
        await using var versionCommand = verifyConnection.CreateCommand();
        versionCommand.CommandText = "SELECT version FROM schema_migrations ORDER BY version;";

        var versions = new List<int>();
        await using var reader = await versionCommand.ExecuteReaderAsync(CancellationToken.None);
        while (await reader.ReadAsync(CancellationToken.None))
        {
            versions.Add(reader.GetInt32(0));
        }

        Assert.Equal(ExpectedMigrationVersions, versions);
    }

    public void Dispose()
    {
        if (!Directory.Exists(_tempDirectory))
        {
            return;
        }

        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                Directory.Delete(_tempDirectory, recursive: true);
                return;
            }
            catch (IOException)
            {
                if (attempt == 4)
                {
                    return;
                }

                Thread.Sleep(60);
            }
            catch (UnauthorizedAccessException)
            {
                if (attempt == 4)
                {
                    return;
                }

                Thread.Sleep(60);
            }
        }
    }

    private static IEnumerable<string> EnumerateLegacySchemaCommands()
    {
        // Mirror of the pre-migration-runner DatabaseInitializer schema. Deliberately does NOT
        // include the new payload_json or *_utc_ms columns; the migration runner has to add them.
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
                sort_order INTEGER NOT NULL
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
    }

    private static async Task<bool> ColumnExistsAsync(SqliteConnection connection, string tableName, string columnName)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info({tableName});";

        await using var reader = await command.ExecuteReaderAsync(CancellationToken.None);
        while (await reader.ReadAsync(CancellationToken.None))
        {
            if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
