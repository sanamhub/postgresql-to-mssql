using PostgresqlToMssql.Mapping;

namespace PostgresqlToMssql.Configuration;

internal sealed record MigrationOptions
{
    public required string PostgreSqlConnectionString { get; init; }

    public required string SqlServerConnectionString { get; init; }

    public string SchemaSuffix { get; init; } = "_new";

    public IReadOnlyDictionary<string, string> SchemaMap { get; init; } = new Dictionary<string, string>();

    public TableFilter Filter { get; init; } = new([], []);

    public bool TablesOnly { get; init; }

    /// <summary>Used for numeric columns SQL Server cannot declare. Null keeps them as text.</summary>
    public DecimalType? NumericFallback { get; init; }

    public int CommandTimeoutSeconds { get; init; } = 300;

    public string DestinationSchema(string sourceSchema) =>
        SchemaMap.TryGetValue(sourceSchema, out var mapped) ? mapped : sourceSchema + SchemaSuffix;
}
