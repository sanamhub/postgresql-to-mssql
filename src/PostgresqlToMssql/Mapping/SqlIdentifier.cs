namespace PostgresqlToMssql.Mapping;

/// <summary>Quotes names that have to be written into SQL text, where parameters are not allowed.</summary>
internal static class SqlIdentifier
{
    public static string PostgreSql(string name) => $"\"{name.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    public static string SqlServer(string name) => $"[{name.Replace("]", "]]", StringComparison.Ordinal)}]";
}
