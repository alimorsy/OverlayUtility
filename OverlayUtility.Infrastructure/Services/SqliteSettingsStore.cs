using System.Data;
using System.Globalization;
using System.Text.Json;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using OverlayUtility.Core.Hotkeys;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using OverlayUtility.Infrastructure.Persistence;

namespace OverlayUtility.Infrastructure.Services;

/// <summary>
/// Dapper-backed implementation of <see cref="ISettingsStore"/>. Each entity has a small
/// constant <c>SELECT</c> column list that aliases snake_case database columns to the
/// PascalCase properties on the Core record types so Dapper's default name matching does the
/// right thing without per-call mapping. Type handlers registered by
/// <see cref="DapperBootstrap"/> handle <see cref="DateTimeOffset"/> ↔ Unix milliseconds and
/// <see cref="WidgetPayload"/> ↔ JSON conversions.
/// </summary>
public sealed class SqliteSettingsStore : ISettingsStore
{
    private readonly SqliteConnectionFactory _connectionFactory;
    private readonly IRunHistoryStore _runHistoryStore;
    private readonly IGlobalHotkeyService _globalHotkeyService;
    private readonly ITrayService _trayService;
    private readonly IAudioOutputService _audioOutputService;
    private readonly IAppDataDirectoryProvider _appDataDirectoryProvider;
    private readonly ILogger<SqliteSettingsStore> _logger;

    public SqliteSettingsStore(
        SqliteConnectionFactory connectionFactory,
        IRunHistoryStore runHistoryStore,
        IGlobalHotkeyService globalHotkeyService,
        ITrayService trayService,
        IAudioOutputService audioOutputService,
        IAppDataDirectoryProvider appDataDirectoryProvider,
        ILogger<SqliteSettingsStore> logger)
    {
        _connectionFactory = connectionFactory;
        _runHistoryStore = runHistoryStore;
        _globalHotkeyService = globalHotkeyService;
        _trayService = trayService;
        _audioOutputService = audioOutputService;
        _appDataDirectoryProvider = appDataDirectoryProvider;
        _logger = logger;
    }

    // -------- Overlay preferences --------

    public async Task<bool> PreferencesExistAsync(CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var count = await connection.ExecuteScalarAsync<long?>(new CommandDefinition(
            "SELECT 1 FROM overlay_preferences WHERE id = 1 LIMIT 1;",
            cancellationToken: cancellationToken));
        return count.HasValue;
    }

    public async Task<OverlayPreferences> LoadPreferencesAsync(CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<PreferencesRow>(new CommandDefinition(
            """
            SELECT
                is_visible        AS IsVisible,
                is_anchored       AS IsAnchored,
                right_margin      AS RightMargin,
                top_margin        AS TopMargin,
                floating_x        AS FloatingX,
                floating_y        AS FloatingY,
                display_mode      AS DisplayMode,
                theme             AS Theme
            FROM overlay_preferences
            WHERE id = 1;
            """,
            cancellationToken: cancellationToken));

        return MapPreferencesRow(row);
    }

    public async Task SavePreferencesAsync(OverlayPreferences preferences, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO overlay_preferences (
                id, is_visible, is_anchored, right_margin, top_margin,
                floating_x, floating_y, display_mode, theme)
            VALUES (1, @IsVisible, @IsAnchored, @RightMargin, @TopMargin,
                    @FloatingX, @FloatingY, @DisplayMode, @Theme)
            ON CONFLICT(id) DO UPDATE SET
                is_visible   = excluded.is_visible,
                is_anchored  = excluded.is_anchored,
                right_margin = excluded.right_margin,
                top_margin   = excluded.top_margin,
                floating_x   = excluded.floating_x,
                floating_y   = excluded.floating_y,
                display_mode = excluded.display_mode,
                theme        = excluded.theme;
            """,
            new
            {
                IsVisible = preferences.IsVisible ? 1 : 0,
                IsAnchored = preferences.WindowState.IsAnchored ? 1 : 0,
                preferences.WindowState.RightMargin,
                preferences.WindowState.TopMargin,
                FloatingX = (object?)preferences.WindowState.FloatingPosition?.X ?? DBNull.Value,
                FloatingY = (object?)preferences.WindowState.FloatingPosition?.Y ?? DBNull.Value,
                DisplayMode = (int)preferences.DisplayMode,
                Theme = (int)preferences.Theme,
            },
            cancellationToken: cancellationToken));
    }

    // Dapper's positional-record materialization does literal type matching against the
    // IDataReader's reported field types and does NOT consult registered type handlers when
    // selecting a constructor. SQLite reports every INTEGER column as Int64 and every TEXT
    // column as String, so every Row record below uses long/string only and the projection
    // helpers do the cast/convert to the domain shape.
    private sealed record PreferencesRow(
        long IsVisible,
        long IsAnchored,
        long RightMargin,
        long TopMargin,
        long? FloatingX,
        long? FloatingY,
        long DisplayMode,
        long Theme);

    private static OverlayPreferences MapPreferencesRow(PreferencesRow? row)
    {
        if (row is null)
        {
            return OverlayPreferences.Default();
        }

        return new OverlayPreferences(
            IsVisible: row.IsVisible != 0,
            WindowState: new OverlayWindowState(
                IsAnchored: row.IsAnchored != 0,
                RightMargin: (int)row.RightMargin,
                TopMargin: (int)row.TopMargin,
                FloatingPosition: row.FloatingX.HasValue && row.FloatingY.HasValue
                    ? new OverlayPoint((int)row.FloatingX.Value, (int)row.FloatingY.Value)
                    : null),
            DisplayMode: (OverlayWidgetDisplayMode)row.DisplayMode,
            Theme: (OverlayTheme)row.Theme);
    }

    // -------- Widgets --------

    private const string WidgetSelect =
        """
        SELECT
            id                       AS Id,
            kind                     AS Kind,
            display_name             AS DisplayName,
            payload_json             AS Payload,
            enabled                  AS Enabled,
            poll_interval_seconds    AS PollIntervalSeconds,
            sort_order               AS SortOrder
        FROM widget_configurations
        """;

    public async Task<IReadOnlyList<WidgetConfiguration>> GetWidgetsAsync(CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<WidgetRow>(new CommandDefinition(
            $"{WidgetSelect} ORDER BY sort_order ASC;",
            cancellationToken: cancellationToken));
        return rows.Select(MapWidgetRow).ToList();
    }

    private sealed record WidgetRow(
        string Id,
        long Kind,
        string DisplayName,
        string? Payload,
        long Enabled,
        long PollIntervalSeconds,
        long SortOrder);

    private WidgetConfiguration MapWidgetRow(WidgetRow row)
    {
        return new WidgetConfiguration(
            Id: row.Id,
            Kind: (OverlayWidgetKind)row.Kind,
            DisplayName: row.DisplayName,
            Payload: ParseWidgetPayload(row.Payload),
            Enabled: row.Enabled != 0,
            PollIntervalSeconds: (int)row.PollIntervalSeconds,
            SortOrder: (int)row.SortOrder);
    }

    private WidgetPayload ParseWidgetPayload(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return WidgetPayload.None;
        }

        try
        {
            return JsonSerializer.Deserialize<WidgetPayload>(json, DapperBootstrap.PayloadJsonOptions)
                ?? WidgetPayload.None;
        }
        catch (JsonException ex)
        {
            // Corrupt payload means the widget will silently load with empty configuration —
            // the user may think their settings were wiped. Log a warning with a bounded
            // snippet of the raw JSON so diagnostics has a trail even though we recover.
            var snippet = json.Length <= 200 ? json : json[..200] + "…";
            _logger.LogWarning(ex, "Corrupt widget payload JSON; falling back to empty payload. Snippet: {Snippet}", snippet);
            return WidgetPayload.None;
        }
    }

    public async Task UpsertWidgetAsync(WidgetConfiguration configuration, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            WidgetUpsertSql,
            ToWidgetParameters(configuration),
            cancellationToken: cancellationToken));
    }

    public async Task UpsertWidgetsAsync(IReadOnlyList<WidgetConfiguration> configurations, CancellationToken cancellationToken)
    {
        if (configurations.Count == 0)
        {
            return;
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            // Dapper batches automatically when given an enumerable parameter; the underlying
            // SQLite driver still issues one statement per row, but they share the connection
            // and transaction so the round-trip cost collapses.
            await connection.ExecuteAsync(new CommandDefinition(
                WidgetUpsertSql,
                configurations.Select(ToWidgetParameters).ToArray(),
                transaction: transaction,
                cancellationToken: cancellationToken));
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task DeleteWidgetAsync(string id, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM widget_configurations WHERE id = @Id;",
            new { Id = id },
            cancellationToken: cancellationToken));
    }

    public async Task DeleteAndReindexWidgetsAsync(
        string idToDelete,
        IReadOnlyList<WidgetConfiguration> reindexedSiblings,
        CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "DELETE FROM widget_configurations WHERE id = @Id;",
                new { Id = idToDelete },
                transaction: transaction,
                cancellationToken: cancellationToken));

            if (reindexedSiblings.Count > 0)
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    WidgetUpsertSql,
                    reindexedSiblings.Select(ToWidgetParameters).ToArray(),
                    transaction: transaction,
                    cancellationToken: cancellationToken));
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private const string WidgetUpsertSql =
        """
        INSERT INTO widget_configurations (
            id, kind, display_name, payload_json, enabled, poll_interval_seconds, sort_order)
        VALUES (@Id, @Kind, @DisplayName, @Payload, @Enabled, @PollIntervalSeconds, @SortOrder)
        ON CONFLICT(id) DO UPDATE SET
            kind                  = excluded.kind,
            display_name          = excluded.display_name,
            payload_json          = excluded.payload_json,
            enabled               = excluded.enabled,
            poll_interval_seconds = excluded.poll_interval_seconds,
            sort_order            = excluded.sort_order;
        """;

    private static object ToWidgetParameters(WidgetConfiguration configuration)
    {
        return new
        {
            configuration.Id,
            Kind = (int)configuration.Kind,
            configuration.DisplayName,
            configuration.Payload,
            Enabled = configuration.Enabled ? 1 : 0,
            configuration.PollIntervalSeconds,
            configuration.SortOrder,
        };
    }

    // -------- Launch actions --------

    private const string LaunchActionSelect =
        """
        SELECT
            id          AS Id,
            label       AS Label,
            action_type AS ActionType,
            target      AS Target,
            arguments   AS Arguments,
            enabled     AS Enabled,
            icon_path   AS IconPath
        FROM launch_actions
        """;

    public async Task<IReadOnlyList<LaunchAction>> GetLaunchActionsAsync(CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<LaunchActionRow>(new CommandDefinition(
            $"{LaunchActionSelect} ORDER BY label ASC;",
            cancellationToken: cancellationToken));
        return rows.Select(MapLaunchActionRow).ToList();
    }

    public async Task<LaunchAction?> GetLaunchActionByIdAsync(string id, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<LaunchActionRow>(new CommandDefinition(
            $"{LaunchActionSelect} WHERE id = @Id LIMIT 1;",
            new { Id = id },
            cancellationToken: cancellationToken));
        return row is null ? null : MapLaunchActionRow(row);
    }

    private sealed record LaunchActionRow(
        string Id,
        string Label,
        long ActionType,
        string Target,
        string? Arguments,
        long Enabled,
        string? IconPath);

    private static LaunchAction MapLaunchActionRow(LaunchActionRow row)
    {
        return new LaunchAction(
            Id: row.Id,
            Label: row.Label,
            ActionType: (LaunchActionType)row.ActionType,
            Target: row.Target,
            Arguments: row.Arguments,
            Enabled: row.Enabled != 0,
            IconPath: row.IconPath);
    }

    public async Task UpsertLaunchActionAsync(LaunchAction action, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO launch_actions (id, label, action_type, target, arguments, enabled, icon_path)
            VALUES (@Id, @Label, @ActionType, @Target, @Arguments, @Enabled, @IconPath)
            ON CONFLICT(id) DO UPDATE SET
                label       = excluded.label,
                action_type = excluded.action_type,
                target      = excluded.target,
                arguments   = excluded.arguments,
                enabled     = excluded.enabled,
                icon_path   = excluded.icon_path;
            """,
            new
            {
                action.Id,
                action.Label,
                ActionType = (int)action.ActionType,
                action.Target,
                action.Arguments,
                Enabled = action.Enabled ? 1 : 0,
                action.IconPath,
            },
            cancellationToken: cancellationToken));
    }

    public async Task DeleteLaunchActionAsync(string id, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM launch_actions WHERE id = @Id;",
            new { Id = id },
            cancellationToken: cancellationToken));
    }

    // -------- Hotkey bindings --------

    private const string HotkeySelect =
        """
        SELECT
            id           AS Id,
            command_kind AS CommandKind,
            gesture      AS Gesture,
            action_id    AS ActionId,
            enabled      AS Enabled
        FROM hotkey_bindings
        """;

    public async Task<IReadOnlyList<HotkeyBinding>> GetHotkeyBindingsAsync(CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<HotkeyBindingRow>(new CommandDefinition(
            $"{HotkeySelect} ORDER BY gesture ASC;",
            cancellationToken: cancellationToken));
        return rows.Select(MapHotkeyBindingRow).ToList();
    }

    private sealed record HotkeyBindingRow(
        string Id,
        long CommandKind,
        string Gesture,
        string? ActionId,
        long Enabled);

    private static HotkeyBinding MapHotkeyBindingRow(HotkeyBindingRow row)
    {
        return new HotkeyBinding(
            Id: row.Id,
            CommandKind: (HotkeyCommandKind)row.CommandKind,
            Gesture: row.Gesture,
            ActionId: row.ActionId,
            Enabled: row.Enabled != 0);
    }

    public async Task UpsertHotkeyBindingAsync(HotkeyBinding binding, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(binding.Gesture))
        {
            throw new InvalidOperationException("Hotkey gesture cannot be empty.");
        }

        if (binding.CommandKind == HotkeyCommandKind.LaunchAction && string.IsNullOrWhiteSpace(binding.ActionId))
        {
            throw new InvalidOperationException("LaunchAction hotkeys must specify an action id.");
        }

        if (binding.Enabled)
        {
            // Reject duplicate enabled gestures up front so the platform hotkey service never
            // sees two enabled bindings claiming the same key combination.
            var existing = await GetHotkeyBindingsAsync(cancellationToken);
            var normalized = HotkeyGestureNormalizer.Normalize(binding.Gesture);
            var clash = existing.FirstOrDefault(other =>
                other.Id != binding.Id
                && other.Enabled
                && HotkeyGestureNormalizer.Normalize(other.Gesture) == normalized);

            if (clash is not null)
            {
                throw new InvalidOperationException(
                    $"Hotkey '{binding.Gesture}' is already used by binding '{clash.Id}'.");
            }
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO hotkey_bindings (id, command_kind, gesture, action_id, enabled)
            VALUES (@Id, @CommandKind, @Gesture, @ActionId, @Enabled)
            ON CONFLICT(id) DO UPDATE SET
                command_kind = excluded.command_kind,
                gesture      = excluded.gesture,
                action_id    = excluded.action_id,
                enabled      = excluded.enabled;
            """,
            new
            {
                binding.Id,
                CommandKind = (int)binding.CommandKind,
                binding.Gesture,
                binding.ActionId,
                Enabled = binding.Enabled ? 1 : 0,
            },
            cancellationToken: cancellationToken));
    }

    public async Task DeleteHotkeyBindingAsync(string id, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM hotkey_bindings WHERE id = @Id;",
            new { Id = id },
            cancellationToken: cancellationToken));
    }

    // -------- Reminders --------

    private const string ReminderSelect =
        """
        SELECT
            id                    AS Id,
            title                 AS Title,
            message               AS Message,
            due_at_utc_ms         AS DueAtUtc,
            recurrence            AS Recurrence,
            enabled               AS Enabled,
            last_fired_at_utc_ms  AS LastFiredAtUtc
        FROM reminders
        """;

    public async Task<IReadOnlyList<Reminder>> GetRemindersAsync(CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<ReminderRow>(new CommandDefinition(
            $"{ReminderSelect} ORDER BY due_at_utc_ms ASC;",
            cancellationToken: cancellationToken));
        return rows.Select(MapReminderRow).ToList();
    }

    private sealed record ReminderRow(
        string Id,
        string Title,
        string Message,
        long DueAtUtc,
        long Recurrence,
        long Enabled,
        long? LastFiredAtUtc);

    private static Reminder MapReminderRow(ReminderRow row)
    {
        return new Reminder(
            Id: row.Id,
            Title: row.Title,
            Message: row.Message,
            DueAtUtc: DateTimeOffset.FromUnixTimeMilliseconds(row.DueAtUtc),
            Recurrence: (ReminderRecurrence)row.Recurrence,
            Enabled: row.Enabled != 0,
            LastFiredAtUtc: row.LastFiredAtUtc.HasValue
                ? DateTimeOffset.FromUnixTimeMilliseconds(row.LastFiredAtUtc.Value)
                : null);
    }

    public async Task UpsertReminderAsync(Reminder reminder, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO reminders (id, title, message, due_at_utc_ms, recurrence, enabled, last_fired_at_utc_ms)
            VALUES (@Id, @Title, @Message, @DueAtUtc, @Recurrence, @Enabled, @LastFiredAtUtc)
            ON CONFLICT(id) DO UPDATE SET
                title                = excluded.title,
                message              = excluded.message,
                due_at_utc_ms        = excluded.due_at_utc_ms,
                recurrence           = excluded.recurrence,
                enabled              = excluded.enabled,
                last_fired_at_utc_ms = excluded.last_fired_at_utc_ms;
            """,
            new
            {
                reminder.Id,
                reminder.Title,
                reminder.Message,
                DueAtUtc = reminder.DueAtUtc.ToUnixTimeMilliseconds(),
                Recurrence = (int)reminder.Recurrence,
                Enabled = reminder.Enabled ? 1 : 0,
                LastFiredAtUtc = reminder.LastFiredAtUtc?.ToUnixTimeMilliseconds(),
            },
            cancellationToken: cancellationToken));
    }

    public async Task DeleteReminderAsync(string id, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM reminders WHERE id = @Id;",
            new { Id = id },
            cancellationToken: cancellationToken));
    }

    public async Task<bool> TryCommitReminderFireAsync(
        Reminder reminder,
        DateTimeOffset? expectedLastFiredAtUtc,
        CancellationToken cancellationToken)
    {
        // Optimistic lock: only bump the reminder row if its last_fired_at_utc_ms still
        // matches the value the scheduler saw when it decided to fire. A concurrent tick
        // that already fired the reminder will have advanced the column, so this update
        // returns 0 rows and the caller must skip the duplicate notification.
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rowsAffected = await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE reminders
            SET last_fired_at_utc_ms = @NewLastFired,
                due_at_utc_ms        = @DueAt,
                enabled              = @Enabled
            WHERE id = @Id
              AND (
                (@ExpectedLastFired IS NULL AND last_fired_at_utc_ms IS NULL)
                OR last_fired_at_utc_ms = @ExpectedLastFired
              );
            """,
            new
            {
                reminder.Id,
                NewLastFired = reminder.LastFiredAtUtc?.ToUnixTimeMilliseconds(),
                DueAt = reminder.DueAtUtc.ToUnixTimeMilliseconds(),
                Enabled = reminder.Enabled ? 1 : 0,
                ExpectedLastFired = expectedLastFiredAtUtc?.ToUnixTimeMilliseconds(),
            },
            cancellationToken: cancellationToken));

        return rowsAffected > 0;
    }

    // -------- Topic watchers --------

    private const string TopicWatcherSelect =
        """
        SELECT
            id                    AS Id,
            name                  AS Name,
            query_text            AS Query,
            provider_type         AS ProviderType,
            enabled               AS Enabled,
            frequency_hours       AS FrequencyHours,
            last_run_utc_ms       AS LastRunUtc,
            last_success_utc_ms   AS LastSuccessUtc
        FROM topic_watchers
        """;

    public async Task<IReadOnlyList<TopicWatcher>> GetTopicWatchersAsync(CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<TopicWatcherRow>(new CommandDefinition(
            $"{TopicWatcherSelect} ORDER BY name ASC;",
            cancellationToken: cancellationToken));
        return rows.Select(MapTopicWatcherRow).ToList();
    }

    private sealed record TopicWatcherRow(
        string Id,
        string Name,
        string Query,
        long ProviderType,
        long Enabled,
        long FrequencyHours,
        long? LastRunUtc,
        long? LastSuccessUtc);

    private static TopicWatcher MapTopicWatcherRow(TopicWatcherRow row)
    {
        return new TopicWatcher(
            Id: row.Id,
            Name: row.Name,
            Query: row.Query,
            ProviderType: (TopicWatcherProviderType)row.ProviderType,
            Enabled: row.Enabled != 0,
            FrequencyHours: (int)row.FrequencyHours,
            LastRunUtc: row.LastRunUtc.HasValue
                ? DateTimeOffset.FromUnixTimeMilliseconds(row.LastRunUtc.Value)
                : null,
            LastSuccessUtc: row.LastSuccessUtc.HasValue
                ? DateTimeOffset.FromUnixTimeMilliseconds(row.LastSuccessUtc.Value)
                : null);
    }

    public async Task UpsertTopicWatcherAsync(TopicWatcher watcher, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO topic_watchers (
                id, name, query_text, provider_type, enabled, frequency_hours,
                last_run_utc_ms, last_success_utc_ms)
            VALUES (@Id, @Name, @Query, @ProviderType, @Enabled, @FrequencyHours,
                    @LastRunUtc, @LastSuccessUtc)
            ON CONFLICT(id) DO UPDATE SET
                name                = excluded.name,
                query_text          = excluded.query_text,
                provider_type       = excluded.provider_type,
                enabled             = excluded.enabled,
                frequency_hours     = excluded.frequency_hours,
                last_run_utc_ms     = excluded.last_run_utc_ms,
                last_success_utc_ms = excluded.last_success_utc_ms;
            """,
            new
            {
                watcher.Id,
                watcher.Name,
                watcher.Query,
                ProviderType = (int)watcher.ProviderType,
                Enabled = watcher.Enabled ? 1 : 0,
                watcher.FrequencyHours,
                LastRunUtc = watcher.LastRunUtc?.ToUnixTimeMilliseconds(),
                LastSuccessUtc = watcher.LastSuccessUtc?.ToUnixTimeMilliseconds(),
            },
            cancellationToken: cancellationToken));
    }

    public async Task DeleteTopicWatcherAsync(string id, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM topic_watchers WHERE id = @Id;",
            new { Id = id },
            cancellationToken: cancellationToken));
    }

    // -------- Scheduled task definitions --------

    private const string ScheduledTaskSelect =
        """
        SELECT
            id                       AS Id,
            name                     AS Name,
            handler_kind             AS HandlerKind,
            configuration_path       AS ConfigurationPath,
            enabled                  AS Enabled,
            schedule_kind            AS ScheduleKind,
            run_at_utc_ms            AS RunAtUtcMs,
            local_time               AS LocalTime,
            last_started_at_utc_ms   AS LastStartedAtUtc,
            last_completed_at_utc_ms AS LastCompletedAtUtc,
            last_succeeded_at_utc_ms AS LastSucceededAtUtc
        FROM scheduled_tasks
        """;

    public async Task<IReadOnlyList<ScheduledTaskDefinition>> GetScheduledTasksAsync(CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<ScheduledTaskRow>(new CommandDefinition(
            $"{ScheduledTaskSelect} ORDER BY name ASC;",
            cancellationToken: cancellationToken));
        return rows.Select(MapScheduledTaskRow).ToList();
    }

    public async Task UpsertScheduledTaskAsync(ScheduledTaskDefinition definition, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO scheduled_tasks (
                id, name, handler_kind, configuration_path, enabled, schedule_kind,
                run_at_utc_ms, local_time,
                last_started_at_utc_ms, last_completed_at_utc_ms, last_succeeded_at_utc_ms)
            VALUES (
                @Id, @Name, @HandlerKind, @ConfigurationPath, @Enabled, @ScheduleKind,
                @RunAtUtc, @LocalTime,
                @LastStartedAtUtc, @LastCompletedAtUtc, @LastSucceededAtUtc)
            ON CONFLICT(id) DO UPDATE SET
                name                     = excluded.name,
                handler_kind             = excluded.handler_kind,
                configuration_path       = excluded.configuration_path,
                enabled                  = excluded.enabled,
                schedule_kind            = excluded.schedule_kind,
                run_at_utc_ms            = excluded.run_at_utc_ms,
                local_time               = excluded.local_time,
                last_started_at_utc_ms   = excluded.last_started_at_utc_ms,
                last_completed_at_utc_ms = excluded.last_completed_at_utc_ms,
                last_succeeded_at_utc_ms = excluded.last_succeeded_at_utc_ms;
            """,
            new
            {
                definition.Id,
                definition.Name,
                HandlerKind = (int)definition.HandlerKind,
                definition.ConfigurationPath,
                Enabled = definition.Enabled ? 1 : 0,
                ScheduleKind = (int)definition.Schedule.Kind,
                RunAtUtc = definition.Schedule.RunAtUtc?.ToUnixTimeMilliseconds(),
                LocalTime = definition.Schedule.LocalTime?.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                LastStartedAtUtc = definition.LastStartedAtUtc?.ToUnixTimeMilliseconds(),
                LastCompletedAtUtc = definition.LastCompletedAtUtc?.ToUnixTimeMilliseconds(),
                LastSucceededAtUtc = definition.LastSucceededAtUtc?.ToUnixTimeMilliseconds(),
            },
            cancellationToken: cancellationToken));
    }

    public async Task DeleteScheduledTaskAsync(string id, CancellationToken cancellationToken)
    {
        // The trg_scheduled_tasks_after_delete trigger added in M003 cleans up scheduled_task_runs.
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM scheduled_tasks WHERE id = @Id;",
            new { Id = id },
            cancellationToken: cancellationToken));
    }

    private sealed record ScheduledTaskRow(
        string Id,
        string Name,
        long HandlerKind,
        string ConfigurationPath,
        long Enabled,
        long ScheduleKind,
        long? RunAtUtcMs,
        string? LocalTime,
        long? LastStartedAtUtc,
        long? LastCompletedAtUtc,
        long? LastSucceededAtUtc);

    private static ScheduledTaskDefinition MapScheduledTaskRow(ScheduledTaskRow row)
    {
        return new ScheduledTaskDefinition(
            Id: row.Id,
            Name: row.Name,
            HandlerKind: (ScheduledTaskHandlerKind)row.HandlerKind,
            ConfigurationPath: row.ConfigurationPath,
            Enabled: row.Enabled != 0,
            Schedule: new ScheduledTaskSchedule(
                Kind: (ScheduledTaskScheduleKind)row.ScheduleKind,
                RunAtUtc: row.RunAtUtcMs.HasValue
                    ? DateTimeOffset.FromUnixTimeMilliseconds(row.RunAtUtcMs.Value)
                    : null,
                LocalTime: string.IsNullOrEmpty(row.LocalTime) ? null : TimeOnly.Parse(row.LocalTime, CultureInfo.InvariantCulture)),
            LastStartedAtUtc: row.LastStartedAtUtc.HasValue
                ? DateTimeOffset.FromUnixTimeMilliseconds(row.LastStartedAtUtc.Value)
                : null,
            LastCompletedAtUtc: row.LastCompletedAtUtc.HasValue
                ? DateTimeOffset.FromUnixTimeMilliseconds(row.LastCompletedAtUtc.Value)
                : null,
            LastSucceededAtUtc: row.LastSucceededAtUtc.HasValue
                ? DateTimeOffset.FromUnixTimeMilliseconds(row.LastSucceededAtUtc.Value)
                : null);
    }

    // -------- Aggregated load --------

    public async Task<SettingsSnapshot> LoadSnapshotAsync(CancellationToken cancellationToken)
    {
        // Run every read on a single shared connection so we don't pay the open/PRAGMA cost
        // seven times when the Settings UI opens.
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        var preferences = await LoadPreferencesViaConnectionAsync(connection, cancellationToken);
        var widgets = (await connection.QueryAsync<WidgetRow>(new CommandDefinition(
            $"{WidgetSelect} ORDER BY sort_order ASC;",
            cancellationToken: cancellationToken))).Select(MapWidgetRow).ToList();
        var launchActions = (await connection.QueryAsync<LaunchActionRow>(new CommandDefinition(
            $"{LaunchActionSelect} ORDER BY label ASC;",
            cancellationToken: cancellationToken))).Select(MapLaunchActionRow).ToList();
        var hotkeys = (await connection.QueryAsync<HotkeyBindingRow>(new CommandDefinition(
            $"{HotkeySelect} ORDER BY gesture ASC;",
            cancellationToken: cancellationToken))).Select(MapHotkeyBindingRow).ToList();
        var reminders = (await connection.QueryAsync<ReminderRow>(new CommandDefinition(
            $"{ReminderSelect} ORDER BY due_at_utc_ms ASC;",
            cancellationToken: cancellationToken))).Select(MapReminderRow).ToList();
        var topicWatchers = (await connection.QueryAsync<TopicWatcherRow>(new CommandDefinition(
            $"{TopicWatcherSelect} ORDER BY name ASC;",
            cancellationToken: cancellationToken))).Select(MapTopicWatcherRow).ToList();

        var reminderHistory = await _runHistoryStore.GetReminderHistoryAsync(cancellationToken);
        var topicWatcherResults = await _runHistoryStore.GetAllTopicWatcherResultsAsync(cancellationToken);

        return new SettingsSnapshot(
            Preferences: preferences,
            Widgets: widgets,
            LaunchActions: launchActions,
            Reminders: reminders,
            ReminderHistory: reminderHistory,
            TopicWatchers: topicWatchers,
            TopicWatcherResults: topicWatcherResults,
            HotkeyBindings: hotkeys,
            HotkeysSupported: _globalHotkeyService.IsSupported,
            TraySupported: _trayService.IsSupported,
            AudioMuteSupported: _audioOutputService.IsSupported,
            AppDataDirectory: _appDataDirectoryProvider.GetAppDataDirectory());
    }

    private static async Task<OverlayPreferences> LoadPreferencesViaConnectionAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        var row = await connection.QuerySingleOrDefaultAsync<PreferencesRow>(new CommandDefinition(
            """
            SELECT
                is_visible        AS IsVisible,
                is_anchored       AS IsAnchored,
                right_margin      AS RightMargin,
                top_margin        AS TopMargin,
                floating_x        AS FloatingX,
                floating_y        AS FloatingY,
                display_mode      AS DisplayMode,
                theme             AS Theme
            FROM overlay_preferences
            WHERE id = 1;
            """,
            cancellationToken: cancellationToken));
        return MapPreferencesRow(row);
    }
}
