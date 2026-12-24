namespace PostgresqlToMssql.Mapping;

/// <summary>A column as information_schema.columns describes it. Domains report their base type.</summary>
internal sealed record SourceColumn(string Name, string TypeSchema, string TypeName)
{
    public int? CharacterLength { get; init; }

    public int? NumericPrecision { get; init; }

    public int? NumericScale { get; init; }

    public int? DateTimePrecision { get; init; }

    public bool Nullable { get; init; } = true;
}
