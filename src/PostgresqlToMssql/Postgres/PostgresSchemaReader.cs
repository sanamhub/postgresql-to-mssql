using Npgsql;
using PostgresqlToMssql.Mapping;

namespace PostgresqlToMssql.Postgres;

internal sealed class PostgresSchemaReader(NpgsqlDataSource source, int commandTimeoutSeconds)
{
    public async Task<IReadOnlyList<SourceTable>> GetTablesAsync(bool tablesOnly, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT table_schema, table_name
            FROM information_schema.tables
            WHERE table_schema <> 'information_schema'
              AND table_schema !~ '^pg_'
              AND (NOT $1 OR table_type = 'BASE TABLE')
            ORDER BY table_schema, table_name
            """;

        await using var command = CreateCommand(sql, tablesOnly);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var tables = new List<SourceTable>();
        while (await reader.ReadAsync(cancellationToken))
        {
            tables.Add(new SourceTable(reader.GetString(0), reader.GetString(1)));
        }

        return tables;
    }

    public async Task<IReadOnlyList<SourceColumn>> GetColumnsAsync(SourceTable table, CancellationToken cancellationToken)
    {
        // Views do not guarantee NOT NULL, even over a NOT NULL domain, so they stay nullable.
        const string sql = """
            SELECT c.column_name, c.udt_schema, c.udt_name, c.character_maximum_length,
                   c.numeric_precision, c.numeric_scale, c.datetime_precision,
                   c.is_nullable = 'YES' OR t.table_type = 'VIEW'
            FROM information_schema.columns c
            JOIN information_schema.tables t USING (table_schema, table_name)
            WHERE c.table_schema = $1 AND c.table_name = $2
            ORDER BY c.ordinal_position
            """;

        await using var command = CreateCommand(sql, table.Schema, table.Name);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var columns = new List<SourceColumn>();
        while (await reader.ReadAsync(cancellationToken))
        {
            columns.Add(new SourceColumn(reader.GetString(0), reader.GetString(1), reader.GetString(2))
            {
                CharacterLength = Number(3),
                NumericPrecision = Number(4),
                NumericScale = Number(5),
                DateTimePrecision = Number(6),
                Nullable = reader.GetBoolean(7),
            });
        }

        return columns;

        int? Number(int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetInt32(ordinal);
    }

    private NpgsqlCommand CreateCommand(string sql, params object[] values)
    {
        var command = source.CreateCommand(sql);
        command.CommandTimeout = commandTimeoutSeconds;
        foreach (var value in values)
        {
            command.Parameters.Add(new NpgsqlParameter { Value = value });
        }

        return command;
    }
}
