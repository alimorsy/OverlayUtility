using Dapper;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using OverlayUtility.Infrastructure.Persistence;

namespace OverlayUtility.Infrastructure.Services;

/// <summary>
/// Dapper-backed implementation of <see cref="IRunHistoryStore"/>. Append-mostly: reminder
/// fires, topic watcher results, scheduled task runs. SELECTs go through small Row records
/// because Dapper's positional-record materialization does literal type matching against the
/// IDataReader's reported column types and does not consult registered type handlers.
/// </summary>
public sealed class SqliteRunHistoryStore : IRunHistoryStore
{
    private readonly SqliteConnectionFactory _connectionFactory;

    public SqliteRunHistoryStore(SqliteConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // -------- Reminder history --------

    public async Task AppendReminderHistoryAsync(ReminderHistory history, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO reminder_history (id, reminder_id, fired_at_utc_ms, message)
            VALUES (@Id, @ReminderId, @FiredAtUtc, @Message);
            """,
            new
            {
                history.Id,
                history.ReminderId,
                FiredAtUtc = history.FiredAtUtc.ToUnixTimeMilliseconds(),
                history.Message,
            },
            cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<ReminderHistory>> GetReminderHistoryAsync(CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<ReminderHistoryRow>(new CommandDefinition(
            """
            SELECT
                id              AS Id,
                reminder_id     AS ReminderId,
                fired_at_utc_ms AS FiredAtUtc,
                message         AS Message
            FROM reminder_history
            ORDER BY fired_at_utc_ms DESC;
            """,
            cancellationToken: cancellationToken));
        return rows.Select(MapReminderHistoryRow).ToList();
    }

    private sealed record ReminderHistoryRow(
        string Id,
        string ReminderId,
        long FiredAtUtc,
        string Message);

    private static ReminderHistory MapReminderHistoryRow(ReminderHistoryRow row)
    {
        return new ReminderHistory(
            Id: row.Id,
            ReminderId: row.ReminderId,
            FiredAtUtc: DateTimeOffset.FromUnixTimeMilliseconds(row.FiredAtUtc),
            Message: row.Message);
    }

    // -------- Topic watcher results --------

    private const string TopicWatcherResultSelect =
        """
        SELECT
            id                   AS Id,
            watcher_id           AS WatcherId,
            external_id          AS ExternalId,
            title                AS Title,
            url                  AS Url,
            discovered_at_utc_ms AS DiscoveredAtUtc,
            is_notified          AS IsNotified
        FROM topic_watcher_results
        """;

    public async Task<IReadOnlyList<TopicWatcherResult>> GetTopicWatcherResultsAsync(string watcherId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<TopicWatcherResultRow>(new CommandDefinition(
            $"{TopicWatcherResultSelect} WHERE watcher_id = @WatcherId ORDER BY discovered_at_utc_ms DESC;",
            new { WatcherId = watcherId },
            cancellationToken: cancellationToken));
        return rows.Select(MapTopicWatcherResultRow).ToList();
    }

    public async Task<IReadOnlyList<TopicWatcherResult>> GetAllTopicWatcherResultsAsync(CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<TopicWatcherResultRow>(new CommandDefinition(
            $"{TopicWatcherResultSelect} ORDER BY discovered_at_utc_ms DESC;",
            cancellationToken: cancellationToken));
        return rows.Select(MapTopicWatcherResultRow).ToList();
    }

    public async Task UpsertTopicWatcherResultAsync(TopicWatcherResult result, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO topic_watcher_results (
                id, watcher_id, external_id, title, url, discovered_at_utc_ms, is_notified)
            VALUES (@Id, @WatcherId, @ExternalId, @Title, @Url, @DiscoveredAtUtc, @IsNotified)
            ON CONFLICT(id) DO UPDATE SET
                watcher_id           = excluded.watcher_id,
                external_id          = excluded.external_id,
                title                = excluded.title,
                url                  = excluded.url,
                discovered_at_utc_ms = excluded.discovered_at_utc_ms,
                is_notified          = excluded.is_notified;
            """,
            new
            {
                result.Id,
                result.WatcherId,
                result.ExternalId,
                result.Title,
                result.Url,
                DiscoveredAtUtc = result.DiscoveredAtUtc.ToUnixTimeMilliseconds(),
                IsNotified = result.IsNotified ? 1 : 0,
            },
            cancellationToken: cancellationToken));
    }

    private sealed record TopicWatcherResultRow(
        string Id,
        string WatcherId,
        string ExternalId,
        string Title,
        string Url,
        long DiscoveredAtUtc,
        long IsNotified);

    private static TopicWatcherResult MapTopicWatcherResultRow(TopicWatcherResultRow row)
    {
        return new TopicWatcherResult(
            Id: row.Id,
            WatcherId: row.WatcherId,
            ExternalId: row.ExternalId,
            Title: row.Title,
            Url: row.Url,
            DiscoveredAtUtc: DateTimeOffset.FromUnixTimeMilliseconds(row.DiscoveredAtUtc),
            IsNotified: row.IsNotified != 0);
    }

    // -------- Scheduled task runs --------

    public async Task AppendScheduledTaskRunAsync(ScheduledTaskRun run, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO scheduled_task_runs (
                id, task_id, started_at_utc_ms, completed_at_utc_ms, success, summary, details)
            VALUES (@Id, @TaskId, @StartedAtUtc, @CompletedAtUtc, @Success, @Summary, @Details);
            """,
            new
            {
                run.Id,
                run.TaskId,
                StartedAtUtc = run.StartedAtUtc.ToUnixTimeMilliseconds(),
                CompletedAtUtc = run.CompletedAtUtc.ToUnixTimeMilliseconds(),
                Success = run.Success ? 1 : 0,
                run.Summary,
                run.Details,
            },
            cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<ScheduledTaskRun>> GetScheduledTaskRunsAsync(string taskId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<ScheduledTaskRunRow>(new CommandDefinition(
            """
            SELECT
                id                  AS Id,
                task_id             AS TaskId,
                started_at_utc_ms   AS StartedAtUtc,
                completed_at_utc_ms AS CompletedAtUtc,
                success             AS Success,
                summary             AS Summary,
                details             AS Details
            FROM scheduled_task_runs
            WHERE task_id = @TaskId
            ORDER BY started_at_utc_ms DESC;
            """,
            new { TaskId = taskId },
            cancellationToken: cancellationToken));
        return rows.Select(MapScheduledTaskRunRow).ToList();
    }

    private sealed record ScheduledTaskRunRow(
        string Id,
        string TaskId,
        long StartedAtUtc,
        long CompletedAtUtc,
        long Success,
        string Summary,
        string? Details);

    private static ScheduledTaskRun MapScheduledTaskRunRow(ScheduledTaskRunRow row)
    {
        return new ScheduledTaskRun(
            Id: row.Id,
            TaskId: row.TaskId,
            StartedAtUtc: DateTimeOffset.FromUnixTimeMilliseconds(row.StartedAtUtc),
            CompletedAtUtc: DateTimeOffset.FromUnixTimeMilliseconds(row.CompletedAtUtc),
            Success: row.Success != 0,
            Summary: row.Summary,
            Details: row.Details);
    }
}
