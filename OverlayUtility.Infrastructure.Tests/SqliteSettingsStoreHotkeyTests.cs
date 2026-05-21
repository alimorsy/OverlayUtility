using Microsoft.Extensions.Logging.Abstractions;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using OverlayUtility.Infrastructure.Persistence;
using OverlayUtility.Infrastructure.Persistence.Migrations;
using OverlayUtility.Infrastructure.Services;
using OverlayUtility.Infrastructure.Tests.Fakes;

namespace OverlayUtility.Infrastructure.Tests;

/// <summary>
/// The hotkey gesture-uniqueness rule used to live in <c>SettingsWorkspaceService</c>; it now
/// lives in <see cref="SqliteSettingsStore.UpsertHotkeyBindingAsync"/>. These tests run against
/// a real SQLite store so the validation is exercised end-to-end through Dapper.
/// </summary>
public sealed class SqliteSettingsStoreHotkeyTests : IDisposable
{
    private readonly string _tempDirectory;

    public SqliteSettingsStoreHotkeyTests()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "OverlayUtility.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
    }

    [Fact]
    public async Task UpsertHotkeyBinding_Rejects_Duplicate_Enabled_Gestures()
    {
        var store = await CreateStoreAsync();
        await store.UpsertHotkeyBindingAsync(
            new HotkeyBinding(
                Id: "existing",
                CommandKind: HotkeyCommandKind.ToggleOverlay,
                Gesture: "Ctrl+Start+H",
                ActionId: null,
                Enabled: true),
            CancellationToken.None);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => store.UpsertHotkeyBindingAsync(
                new HotkeyBinding(
                    Id: "incoming",
                    CommandKind: HotkeyCommandKind.ToggleMute,
                    Gesture: " win + ctrl + h ",
                    ActionId: null,
                    Enabled: true),
                CancellationToken.None));

        Assert.Contains("already used", exception.Message);
    }

    [Fact]
    public async Task UpsertHotkeyBinding_Requires_ActionId_For_LaunchAction_Bindings()
    {
        var store = await CreateStoreAsync();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => store.UpsertHotkeyBindingAsync(
                new HotkeyBinding(
                    Id: "launch",
                    CommandKind: HotkeyCommandKind.LaunchAction,
                    Gesture: "Ctrl+Alt+L",
                    ActionId: null,
                    Enabled: true),
                CancellationToken.None));

        Assert.Contains("action id", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UpsertHotkeyBinding_Allows_Disabled_Duplicate_Gestures()
    {
        var store = await CreateStoreAsync();
        await store.UpsertHotkeyBindingAsync(
            new HotkeyBinding(
                Id: "primary",
                CommandKind: HotkeyCommandKind.ToggleOverlay,
                Gesture: "Ctrl+Alt+O",
                ActionId: null,
                Enabled: true),
            CancellationToken.None);

        // Disabled bindings can share a gesture; they're not registered with the platform
        // service so there's no real conflict.
        await store.UpsertHotkeyBindingAsync(
            new HotkeyBinding(
                Id: "secondary",
                CommandKind: HotkeyCommandKind.ToggleMute,
                Gesture: "Ctrl+Alt+O",
                ActionId: null,
                Enabled: false),
            CancellationToken.None);

        var bindings = await store.GetHotkeyBindingsAsync(CancellationToken.None);
        Assert.Equal(2, bindings.Count);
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
