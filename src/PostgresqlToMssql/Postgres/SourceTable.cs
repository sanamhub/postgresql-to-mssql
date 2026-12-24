namespace PostgresqlToMssql.Postgres;

internal sealed record SourceTable(string Schema, string Name)
{
    public override string ToString() => $"{Schema}.{Name}";
}
