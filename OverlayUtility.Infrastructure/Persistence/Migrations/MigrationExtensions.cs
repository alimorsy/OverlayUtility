using Microsoft.Data.Sqlite;

namespace OverlayUtility.Infrastructure.Persistence.Migrations;

/// <summary>
/// Shared helpers that individual migrations can use without reinventing the SQLite-specific
/// introspection each time. Every helper takes a <see cref="SqliteTransaction"/> and sets it
/// on the commands it creates so the statements participate in the runner's transaction.
/// </summary>
internal static class MigrationExtensions
{
    /// <summary>
    /// Adds a column via <c>ALTER TABLE</c> if it is not already present, using
    /// <c>PRAGMA table_info</c> to probe the current schema. Safe to run multiple times.
    /// </summary>
    public static async Task AddColumnIfMissingAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string tableName,
        string columnName,
        string definition,
        CancellationToken cancellationToken)
    {
        if (await ColumnExistsAsync(connection, transaction, tableName, columnName, cancellationToken))
        {
            return;
        }

        await using var alterCommand = connection.CreateCommand();
        alterCommand.Transaction = transaction;
        alterCommand.CommandText = $"ALTER TABLE {tableName} ADD COLUMN {columnName} {definition};";
        await alterCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    public static async Task<bool> ColumnExistsAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string tableName,
        string columnName,
        CancellationToken cancellationToken)
    {
        await using var pragmaCommand = connection.CreateCommand();
        pragmaCommand.Transaction = transaction;
        pragmaCommand.CommandText = $"PRAGMA table_info({tableName});";

        await using var reader = await pragmaCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Convenience helper for migrations that just need to run a single static SQL command
    /// inside the runner's transaction.
    /// </summary>
    public static async Task ExecuteAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string sql,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// Drops a column via <c>ALTER TABLE</c> if it is currently present. SQLite 3.35+ supports
    /// <c>DROP COLUMN</c> directly; the column must not be referenced by an index, foreign key,
    /// trigger, generated column, or check constraint.
    /// </summary>
    public static async Task DropColumnIfExistsAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string tableName,
        string columnName,
        CancellationToken cancellationToken)
    {
        if (!await ColumnExistsAsync(connection, transaction, tableName, columnName, cancellationToken))
        {
            return;
        }

        await ExecuteAsync(
            connection,
            transaction,
            $"ALTER TABLE {tableName} DROP COLUMN {columnName};",
            cancellationToken);
    }
}
