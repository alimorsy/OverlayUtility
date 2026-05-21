using Microsoft.Data.Sqlite;

namespace OverlayUtility.Infrastructure.Persistence.Migrations;

/// <summary>
/// A single forward-only schema migration. Implementations must be idempotent with respect to
/// object creation (prefer <c>CREATE TABLE IF NOT EXISTS</c>, <c>CREATE INDEX IF NOT EXISTS</c>,
/// and column probes) so that legacy databases that predate the migration runner can adopt it
/// seamlessly.
/// </summary>
public interface IMigration
{
    /// <summary>
    /// Monotonically increasing migration version. The runner applies migrations in ascending
    /// order and records the highest applied version in <c>schema_migrations</c>.
    /// </summary>
    int Version { get; }

    /// <summary>
    /// Short human-readable description recorded alongside the version for diagnostics.
    /// </summary>
    string Description { get; }

    /// <summary>
    /// Applies the migration inside a transaction opened by the runner. Implementations must
    /// set <see cref="SqliteCommand.Transaction"/> on every command they create — Microsoft.Data.Sqlite
    /// requires the property to be set whenever the underlying connection has an active
    /// transaction, otherwise the statement does not participate in the transaction's session
    /// state and DDL fails to take effect on legacy databases.
    /// </summary>
    Task ApplyAsync(SqliteConnection connection, SqliteTransaction transaction, CancellationToken cancellationToken);
}
