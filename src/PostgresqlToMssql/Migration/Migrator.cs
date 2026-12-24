using Npgsql;
using PostgresqlToMssql.Configuration;
using PostgresqlToMssql.Mapping;
using PostgresqlToMssql.Postgres;
using PostgresqlToMssql.SqlServer;

namespace PostgresqlToMssql.Migration;

/// <summary>Copies every selected table. A failed table is recorded and the rest carry on.</summary>
internal sealed class Migrator(MigrationOptions options, Action<string> log)
{
    static Migrator()
    {
        // Without this, -infinity and infinity become 0001-01-01 and 9999-12-31.
        AppContext.SetSwitch("Npgsql.DisableDateTimeInfinityConversions", true);
    }

    public async Task<MigrationResult> RunAsync(CancellationToken cancellationToken)
    {
        await using var source = NpgsqlDataSource.Create(options.PostgreSqlConnectionString);
        var reader = new PostgresSchemaReader(source, options.CommandTimeoutSeconds);
        var writer = new SqlServerWriter(options.SqlServerConnectionString, options.CommandTimeoutSeconds);

        // Fail on a bad SQL Server connection before doing any work.
        await using (await writer.OpenAsync(cancellationToken))
        {
        }

        var tables = (await reader.GetTablesAsync(options.TablesOnly, cancellationToken))
            .Where(t => options.Filter.Matches(t.Schema, t.Name))
            .ToList();
        log($"Found {tables.Count} tables to copy.");

        var failures = new List<TableFailure>();
        foreach (var table in tables)
        {
            var destination = options.DestinationSchema(table.Schema);
            try
            {
                var rows = await CopyAsync(source, reader, writer, table, destination, cancellationToken);
                log($"Copied {table} to {destination}.{table.Name} ({rows} rows).");
            }
#pragma warning disable CA1031 // One bad table must not stop the others; it is reported at the end.
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
#pragma warning restore CA1031
            {
                failures.Add(new TableFailure(table.ToString(), ex.Message));
                log($"Failed {table}: {ex.Message}");
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new MigrationResult(tables.Count - failures.Count, failures);
    }

    private async Task<long> CopyAsync(
        NpgsqlDataSource source,
        PostgresSchemaReader reader,
        SqlServerWriter writer,
        SourceTable table,
        string destinationSchema,
        CancellationToken cancellationToken)
    {
        var columns = (await reader.GetColumnsAsync(table, cancellationToken))
            .Select(c => TypeMapper.Map(c, options.NumericFallback))
            .ToList();
        if (columns.Count == 0)
        {
            throw new InvalidOperationException("The table has no columns, which SQL Server does not allow.");
        }

        await writer.EnsureSchemaAsync(destinationSchema, cancellationToken);

        var select = $"SELECT {string.Join(", ", columns.Select(c => c.SelectExpression))} " +
            $"FROM {SqlIdentifier.PostgreSql(table.Schema)}.{SqlIdentifier.PostgreSql(table.Name)}";
        await using var command = source.CreateCommand(select);
        command.CommandTimeout = options.CommandTimeoutSeconds;
        await using var rows = await command.ExecuteReaderAsync(cancellationToken);

        return await writer.CopyTableAsync(destinationSchema, table.Name, columns, rows, cancellationToken);
    }
}
