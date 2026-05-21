using Microsoft.Extensions.Logging.Abstractions;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using OverlayUtility.Infrastructure.Persistence;
using OverlayUtility.Infrastructure.Persistence.Migrations;
using OverlayUtility.Infrastructure.Services;
using OverlayUtility.Infrastructure.Tests.Fakes;

namespace OverlayUtility.Infrastructure.Tests;

/// <summary>
/// End-to-end round-trip coverage for <see cref="SqliteSettingsStore"/> against a real SQLite
/// database (temporary file). Replaces the old per-table SqliteOverlayPreferencesRepositoryTests
/// and exercises the Dapper type handlers (DateTimeOffset ↔ Unix milliseconds, WidgetPayload ↔
/// JSON) over a small but representative slice of every entity the store owns.
/// </summary>
public sealed class SqliteSettingsStoreRoundTripTests : IDisposable
{
    private readonly string _tempDirectory;

    public SqliteSettingsStoreRoundTripTests()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "OverlayUtility.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
    }

    [Fact]
    public async Task Preferences_RoundTrip_Theme_DisplayMode_AndFloatingPosition()
    {
        var store = await CreateStoreAsync();

        var expected = new OverlayPreferences(
            IsVisible: false,
            WindowState: new OverlayWindowState(
                IsAnchored: true,
                RightMargin: 44,
                TopMargin: 96,
                FloatingPosition: new OverlayPoint(320, 240)),
            DisplayMode: OverlayWidgetDisplayMode.Compact,
            Theme: OverlayTheme.LiquidGlass);

        await store.SavePreferencesAsync(expected, CancellationToken.None);
        var actual = await store.LoadPreferencesAsync(CancellationToken.None);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public async Task Widget_RoundTrip_PreservesPayloadJson()
    {
        var store = await CreateStoreAsync();

        var widget = WidgetConfiguration.CreateDefault(
            id: "fx-1",
            kind: OverlayWidgetKind.FxRate,
            displayName: "USD/EGP",
            sortOrder: 0,
            payload: new MarketWidgetPayload("USD:EGP", "EGP", "frankfurter"),
            pollIntervalSeconds: 60);

        await store.UpsertWidgetAsync(widget, CancellationToken.None);
        var loaded = Assert.Single(await store.GetWidgetsAsync(CancellationToken.None));

        Assert.Equal(widget, loaded);
        var payload = Assert.IsType<MarketWidgetPayload>(loaded.Payload);
        Assert.Equal("USD:EGP", payload.Symbol);
        Assert.Equal("EGP", payload.QuoteCurrency);
        Assert.Equal("frankfurter", payload.ProviderKey);
    }

    [Fact]
    public async Task UpsertWidgetsAsync_BatchPath_PersistsEveryPayloadCorrectly()
    {
        // Closes the test-coverage gap identified during the widget add/remove investigation:
        // the single-row UpsertWidgetAsync path had a real-SQLite test, but the batch
        // UpsertWidgetsAsync path (used by OverlayControlCoordinator.PersistChangedConfigurationsLockedAsync
        // whenever sibling widgets are renumbered) was only exercised via the InMemorySettingsStore
        // fake. A Dapper anonymous-parameter handler regression on the batch path would slip
        // past the existing tests silently. This test writes a mixed batch of widgets with every
        // WidgetPayload subtype through the batch path, reads them back, and asserts each
        // payload round-trips intact.
        var store = await CreateStoreAsync();

        var widgets = new[]
        {
            WidgetConfiguration.CreateDefault(
                id: "clock-1",
                kind: OverlayWidgetKind.Clock,
                displayName: "Clock",
                sortOrder: 0,
                pollIntervalSeconds: 1),
            WidgetConfiguration.CreateDefault(
                id: "fx-1",
                kind: OverlayWidgetKind.FxRate,
                displayName: "USD/EGP",
                sortOrder: 1,
                payload: new MarketWidgetPayload("USD:EGP", "EGP", "frankfurter"),
                pollIntervalSeconds: 60),
            WidgetConfiguration.CreateDefault(
                id: "internet-1",
                kind: OverlayWidgetKind.InternetHealth,
                displayName: "Internet",
                sortOrder: 2,
                payload: new InternetWidgetPayload("https://example.com/ping"),
                pollIntervalSeconds: 10),
            WidgetConfiguration.CreateDefault(
                id: "launch-1",
                kind: OverlayWidgetKind.LaunchAction,
                displayName: "Open Notes",
                sortOrder: 3,
                payload: new LaunchActionWidgetPayload("notes-action-id"),
                pollIntervalSeconds: 60),
        };

        await store.UpsertWidgetsAsync(widgets, CancellationToken.None);

        var loaded = (await store.GetWidgetsAsync(CancellationToken.None))
            .OrderBy(configuration => configuration.SortOrder)
            .ToList();

        Assert.Equal(widgets.Length, loaded.Count);

        // Payload round-trip for the empty (clock) widget.
        Assert.IsType<EmptyWidgetPayload>(loaded[0].Payload);

        // Payload round-trip for the market widget — this is the critical assertion because
        // Dapper's anonymous-parameter path has to route the WidgetPayload reference through
        // DapperBootstrap.WidgetPayloadHandler.
        var marketPayload = Assert.IsType<MarketWidgetPayload>(loaded[1].Payload);
        Assert.Equal("USD:EGP", marketPayload.Symbol);
        Assert.Equal("EGP", marketPayload.QuoteCurrency);
        Assert.Equal("frankfurter", marketPayload.ProviderKey);

        var internetPayload = Assert.IsType<InternetWidgetPayload>(loaded[2].Payload);
        Assert.Equal("https://example.com/ping", internetPayload.Target);

        var launchPayload = Assert.IsType<LaunchActionWidgetPayload>(loaded[3].Payload);
        Assert.Equal("notes-action-id", launchPayload.ActionId);
    }

    [Fact]
    public async Task UpsertWidgetsAsync_EmptyBatch_IsNoOp()
    {
        var store = await CreateStoreAsync();
        await store.UpsertWidgetsAsync(Array.Empty<WidgetConfiguration>(), CancellationToken.None);
        var loaded = await store.GetWidgetsAsync(CancellationToken.None);
        Assert.Empty(loaded);
    }

    [Fact]
    public async Task UpsertWidgetsAsync_UpdatesExistingRows_WithoutDuplication()
    {
        var store = await CreateStoreAsync();

        var initial = WidgetConfiguration.CreateDefault(
            id: "clock-1",
            kind: OverlayWidgetKind.Clock,
            displayName: "Original Name",
            sortOrder: 0,
            pollIntervalSeconds: 1);
        await store.UpsertWidgetAsync(initial, CancellationToken.None);

        var updated = initial with { DisplayName = "Renamed Clock", PollIntervalSeconds = 5 };
        await store.UpsertWidgetsAsync(new[] { updated }, CancellationToken.None);

        var loaded = Assert.Single(await store.GetWidgetsAsync(CancellationToken.None));
        Assert.Equal("Renamed Clock", loaded.DisplayName);
        Assert.Equal(5, loaded.PollIntervalSeconds);
    }

    [Fact]
    public async Task Reminder_RoundTrip_TimestampsViaUnixMs()
    {
        var store = await CreateStoreAsync();

        var due = new DateTimeOffset(2026, 4, 10, 10, 0, 0, TimeSpan.Zero);
        var fired = new DateTimeOffset(2026, 4, 9, 10, 0, 5, TimeSpan.Zero);
        var reminder = new Reminder(
            Id: "stretch-1",
            Title: "Stretch",
            Message: "Take a break",
            DueAtUtc: due,
            Recurrence: ReminderRecurrence.Daily,
            Enabled: true,
            LastFiredAtUtc: fired);

        await store.UpsertReminderAsync(reminder, CancellationToken.None);
        var loaded = Assert.Single(await store.GetRemindersAsync(CancellationToken.None));

        Assert.Equal(reminder, loaded);
        Assert.Equal(due, loaded.DueAtUtc);
        Assert.Equal(fired, loaded.LastFiredAtUtc);
    }

    [Fact]
    public async Task LaunchAction_GetByIdAsync_ReturnsNullForUnknownId()
    {
        var store = await CreateStoreAsync();
        var missing = await store.GetLaunchActionByIdAsync("does-not-exist", CancellationToken.None);
        Assert.Null(missing);
    }

    [Fact]
    public async Task LoadSnapshotAsync_AggregatesAllEntities()
    {
        var store = await CreateStoreAsync();

        await store.SavePreferencesAsync(OverlayPreferences.Default(), CancellationToken.None);
        await store.UpsertWidgetAsync(
            WidgetConfiguration.CreateDefault("clock-1", OverlayWidgetKind.Clock, "Clock", 0, pollIntervalSeconds: 1),
            CancellationToken.None);
        await store.UpsertLaunchActionAsync(
            new LaunchAction("a-1", "Test", LaunchActionType.Url, "https://example.com", null, true, null),
            CancellationToken.None);

        var snapshot = await store.LoadSnapshotAsync(CancellationToken.None);

        Assert.NotNull(snapshot.Preferences);
        Assert.Single(snapshot.Widgets);
        Assert.Single(snapshot.LaunchActions);
    }

    private async Task<SqliteSettingsStore> CreateStoreAsync()
    {
        var appDataDirectoryProvider = new TestAppDataDirectoryProvider(_tempDirectory);
        var connectionFactory = new SqliteConnectionFactory(appDataDirectoryProvider);
        var migrationRunner = new SchemaMigrationRunner(NullLogger<SchemaMigrationRunner>.Instance);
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
            migrationRunner,
            migrations,
            NullLogger<DatabaseInitializer>.Instance);

        DapperBootstrap.Configure();
        await initializer.InitializeAsync(CancellationToken.None);

        var runHistory = new SqliteRunHistoryStore(connectionFactory);
        return new SqliteSettingsStore(
            connectionFactory,
            runHistory,
            new StubGlobalHotkeyService(),
            new StubTrayService(),
            new StubAudioOutputService(),
            appDataDirectoryProvider,
            NullLogger<SqliteSettingsStore>.Instance);
    }

    public void Dispose()
    {
        if (!Directory.Exists(_tempDirectory)) return;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                Directory.Delete(_tempDirectory, recursive: true);
                return;
            }
            catch (IOException)
            {
                if (attempt == 4) return;
                Thread.Sleep(60);
            }
            catch (UnauthorizedAccessException)
            {
                if (attempt == 4) return;
                Thread.Sleep(60);
            }
        }
    }
}
