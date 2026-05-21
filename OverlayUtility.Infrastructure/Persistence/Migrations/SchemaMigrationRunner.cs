using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace OverlayUtility.Infrastructure.Persistence.Migrations;

/// <summary>
/// Runs <see cref="IMigration"/> instances in order, tracking applied versions in a
/// <c>schema_migrations</c> table.
/// </summary>
public sealed class SchemaMigrationRunner
{
    private readonly ILogger<SchemaMigrationRunner> _logger;

    public SchemaMigrationRunner(ILogger<SchemaMigrationRunner> logger)
    {
        _logger = logger;
    }

    public async Task RunAsync(
        SqliteConnection connection,
        IEnumerable<IMigration> migrations,
        CancellationToken cancellationToken)
    {
        await EnsureMigrationTableAsync(connection, cancellationToken);
        var appliedVersions = await LoadAppliedVersionsAsync(connection, cancellationToken);

        var ordered = migrations
            .OrderBy(migration => migration.Version)
            .ToList();

        foreach (var migration in ordered)
        {
            if (appliedVersions.Contains(migration.Version))
            {
                continue;
            }

            _logger.LogInformation(
                "Applying schema migration {Version}: {Description}",
                migration.Version,
                migration.Description);

            await ApplyMigrationAsync(connection, migration, cancellationToken);
        }
    }

    private static async Task ApplyMigrationAsync(
        SqliteConnection connection,
        IMigration migration,
        CancellationToken cancellationToken)
    {
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            await migration.ApplyAsync(connection, transaction, cancellationToken);

            await using var recordCommand = connection.CreateCommand();
            recordCommand.Transaction = transaction;
            recordCommand.CommandText =
                """
                INSERT INTO schema_migrations (version, description, applied_at_utc_ms)
                VALUES ($version, $description, $appliedAtUtcMs);
                """;
            recordCommand.Parameters.AddWithValue("$version", migration.Version);
            recordCommand.Parameters.AddWithValue("$description", migration.Description);
            recordCommand.Parameters.AddWithValue("$appliedAtUtcMs", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            await recordCommand.ExecuteNonQueryAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static async Task EnsureMigrationTableAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            CREATE TABLE IF NOT EXISTS schema_migrations (
                version INTEGER NOT NULL PRIMARY KEY,
                description TEXT NOT NULL,
                applied_at_utc_ms INTEGER NOT NULL
            );
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<HashSet<int>> LoadAppliedVersionsAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        var applied = new HashSet<int>();

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT version FROM schema_migrations;";

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            applied.Add(reader.GetInt32(0));
        }

        return applied;
    }
}
