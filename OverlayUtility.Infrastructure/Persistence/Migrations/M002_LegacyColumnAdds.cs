using Microsoft.Data.Sqlite;

namespace OverlayUtility.Infrastructure.Persistence.Migrations;

/// <summary>
/// Idempotent recreation of the <c>theme</c> and <c>payload_json</c> column additions that
/// were previously performed by the ad-hoc <c>EnsureColumnExistsAsync</c> helper in
/// DatabaseInitializer. Legacy databases that already had these columns added in a
/// pre-migration-runner boot skip these ALTERs via the <c>MigrationExtensions.AddColumnIfMissing</c>
/// helper.
/// </summary>
public sealed class M002_LegacyColumnAdds : IMigration
{
    public int Version => 2;
    public string Description => "Legacy theme + payload_json column adds";

    public async Task ApplyAsync(SqliteConnection connection, SqliteTransaction transaction, CancellationToken cancellationToken)
    {
        await MigrationExtensions.AddColumnIfMissingAsync(
            connection,
            transaction,
            tableName: "overlay_preferences",
            columnName: "theme",
            definition: "INTEGER NOT NULL DEFAULT 0",
            cancellationToken);

        await MigrationExtensions.AddColumnIfMissingAsync(
            connection,
            transaction,
            tableName: "widget_configurations",
            columnName: "payload_json",
            definition: "TEXT NULL",
            cancellationToken);
    }
}
