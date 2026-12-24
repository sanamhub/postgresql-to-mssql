using System.Data.Common;
using Microsoft.Data.SqlClient;
using PostgresqlToMssql.Mapping;

namespace PostgresqlToMssql.SqlServer;

internal sealed class SqlServerWriter(string connectionString, int commandTimeoutSeconds)
{
    public async Task EnsureSchemaAsync(string schema, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = new SqlCommand(
            "IF SCHEMA_ID(@name) IS NULL BEGIN DECLARE @sql nvarchar(400) = N'CREATE SCHEMA ' + QUOTENAME(@name); EXEC (@sql); END",
            connection)
        {
            CommandTimeout = commandTimeoutSeconds,
        };
        command.Parameters.AddWithValue("@name", schema);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// Creates the table and fills it in one transaction, so a failed table leaves nothing behind.
    /// Fails if the table already exists.
    /// </summary>
    public async Task<long> CopyTableAsync(
        string schema,
        string table,
        IReadOnlyList<ColumnMapping> columns,
        DbDataReader rows,
        CancellationToken cancellationToken)
    {
        var destination = $"{SqlIdentifier.SqlServer(schema)}.{SqlIdentifier.SqlServer(table)}";

        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

        await using (var create = new SqlCommand(CreateTableSql(destination, columns), connection, transaction))
        {
            create.CommandTimeout = commandTimeoutSeconds;
            await create.ExecuteNonQueryAsync(cancellationToken);
        }

        using var bulkCopy = new SqlBulkCopy(connection, SqlBulkCopyOptions.KeepNulls, transaction)
        {
            DestinationTableName = destination,
            BulkCopyTimeout = commandTimeoutSeconds,
            EnableStreaming = true,
        };

        await using var converted = new ConvertingDataReader(rows, [.. columns.Select(c => c.Convert)]);
        await bulkCopy.WriteToServerAsync(converted, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return bulkCopy.RowsCopied64;
    }

    internal static string CreateTableSql(string destination, IReadOnlyList<ColumnMapping> columns)
    {
        var definitions = columns.Select(c => $"{SqlIdentifier.SqlServer(c.Name)} {c.SqlServerType} {(c.Nullable ? "NULL" : "NOT NULL")}");
        return $"CREATE TABLE {destination} ({string.Join(", ", definitions)});";
    }

    public async Task<SqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqlConnection(connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
