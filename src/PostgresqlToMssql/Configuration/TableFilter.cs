using System.Text.RegularExpressions;

namespace PostgresqlToMssql.Configuration;

/// <summary>
/// Include and exclude patterns. A pattern with a dot matches schema.table, otherwise the table
/// name in any schema. Matching is case-sensitive, like PostgreSQL names.
/// </summary>
internal sealed class TableFilter(IReadOnlyCollection<string> include, IReadOnlyCollection<string> exclude)
{
    public bool Matches(string schema, string table) =>
        (include.Count == 0 || include.Any(p => IsMatch(p, schema, table)))
        && !exclude.Any(p => IsMatch(p, schema, table));

    private static bool IsMatch(string pattern, string schema, string table)
    {
        var name = pattern.Contains('.', StringComparison.Ordinal) ? $"{schema}.{table}" : table;
        var regex = "^" + Regex.Escape(pattern).Replace(@"\*", ".*", StringComparison.Ordinal).Replace(@"\?", ".", StringComparison.Ordinal) + "$";
        return Regex.IsMatch(name, regex, RegexOptions.Singleline, TimeSpan.FromSeconds(1));
    }
}
