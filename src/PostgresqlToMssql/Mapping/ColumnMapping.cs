namespace PostgresqlToMssql.Mapping;

/// <param name="SqlServerType">Type used in CREATE TABLE.</param>
/// <param name="SelectExpression">What to select from PostgreSQL for this column.</param>
/// <param name="Convert">Applied to each non-null value before it is written.</param>
internal sealed record ColumnMapping(
    string Name,
    string SqlServerType,
    bool Nullable,
    string SelectExpression,
    Func<object, object>? Convert = null);
