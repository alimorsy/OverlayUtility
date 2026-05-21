using Microsoft.Extensions.Logging;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Infrastructure.Persistence;
using OverlayUtility.Infrastructure.Persistence.Migrations;

namespace OverlayUtility.Infrastructure.Services;

/// <summary>
/// Owns first-launch SQLite initialization. Delegates the schema work to
/// <see cref="SchemaMigrationRunner"/>, which executes every registered <see cref="IMigration"/>
/// in version order inside a transaction and records what has been applied in
/// <c>schema_migrations</c>. Idempotent across restarts and across upgrades from a pre-runner
/// database.
/// </summary>
public sealed class DatabaseInitializer : IDatabaseInitializer
{
    private readonly ILogger<DatabaseInitializer> _logger;
    private readonly SchemaMigrationRunner _migrationRunner;
    private readonly IEnumerable<IMigration> _migrations;
    private readonly SqliteConnectionFactory _sqliteConnectionFactory;

    public DatabaseInitializer(
        SqliteConnectionFactory sqliteConnectionFactory,
        SchemaMigrationRunner migrationRunner,
        IEnumerable<IMigration> migrations,
        ILogger<DatabaseInitializer> logger)
    {
        _sqliteConnectionFactory = sqliteConnectionFactory;
        _migrationRunner = migrationRunner;
        _migrations = migrations;
        _logger = logger;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await using var connection = await _sqliteConnectionFactory.OpenConnectionAsync(cancellationToken);
        await _migrationRunner.RunAsync(connection, _migrations, cancellationToken);
        _logger.LogInformation("SQLite schema initialized.");
    }
}
