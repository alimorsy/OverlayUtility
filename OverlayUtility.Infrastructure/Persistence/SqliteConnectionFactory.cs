using Microsoft.Data.Sqlite;
using OverlayUtility.Core.Interfaces;

namespace OverlayUtility.Infrastructure.Persistence;

public sealed class SqliteConnectionFactory
{
    private readonly IAppDataDirectoryProvider _appDataDirectoryProvider;

    public SqliteConnectionFactory(IAppDataDirectoryProvider appDataDirectoryProvider)
    {
        _appDataDirectoryProvider = appDataDirectoryProvider;
    }

    public SqliteConnection CreateConnection()
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = _appDataDirectoryProvider.GetDatabasePath(),
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = true,
        };

        return new SqliteConnection(builder.ConnectionString);
    }

    /// <summary>
    /// Opens a connection and applies the per-connection pragmas that hosted services rely on:
    /// WAL journaling, non-default synchronous mode, a 5s busy timeout to tolerate overlapping
    /// writers, and enforced foreign-key constraints.
    /// </summary>
    public async Task<SqliteConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await ApplyConnectionPragmasAsync(connection, cancellationToken);
        return connection;
    }

    internal static async Task ApplyConnectionPragmasAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            PRAGMA journal_mode = WAL;
            PRAGMA synchronous = NORMAL;
            PRAGMA busy_timeout = 5000;
            PRAGMA foreign_keys = ON;
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
