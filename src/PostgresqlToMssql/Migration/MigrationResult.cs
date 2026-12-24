namespace PostgresqlToMssql.Migration;

internal sealed record TableFailure(string Table, string Error);

internal sealed record MigrationResult(int Succeeded, IReadOnlyList<TableFailure> Failures);
