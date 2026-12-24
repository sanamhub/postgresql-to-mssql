using System.Globalization;
using System.Text.Json;
using PostgresqlToMssql.Cli;
using PostgresqlToMssql.Mapping;

namespace PostgresqlToMssql.Configuration;

/// <summary>Turns command line settings, environment variables and the config file into options.</summary>
internal static class OptionsResolver
{
    internal const string PostgreSqlVariable = "PG2MSSQL_POSTGRES";
    internal const string SqlServerVariable = "PG2MSSQL_SQLSERVER";
    private const string DefaultConfigFile = "connectionString.json";

    public static MigrationOptions Resolve(MigrateSettings settings, Func<string, string?> environment, string workingDirectory)
    {
        var file = ReadConfigFile(settings.Config, workingDirectory);

        return new MigrationOptions
        {
            PostgreSqlConnectionString = Required(environment(PostgreSqlVariable), file?.PostgreSqlConnectionString, PostgreSqlVariable),
            SqlServerConnectionString = Required(environment(SqlServerVariable), file?.SqlServerConnectionString, SqlServerVariable),
            SchemaSuffix = settings.SchemaSuffix ?? "_new",
            SchemaMap = ParseSchemaMap(settings.SchemaMap),
            Filter = new TableFilter(settings.Include, settings.Exclude),
            TablesOnly = settings.TablesOnly,
            NumericFallback = ParseNumeric(settings.Numeric),
            CommandTimeoutSeconds = settings.CommandTimeout is null or >= 0
                ? settings.CommandTimeout ?? 300
                : throw new ArgumentException("--command-timeout cannot be negative."),
        };
    }

    private static string Required(string? fromEnvironment, string? fromFile, string variable)
    {
        var value = string.IsNullOrWhiteSpace(fromEnvironment) ? fromFile : fromEnvironment;
        return string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"Missing connection string. Set {variable} or add it to {DefaultConfigFile}.")
            : value;
    }

    private static ConfigFile? ReadConfigFile(string? path, string workingDirectory)
    {
        var fullPath = Path.Combine(workingDirectory, path ?? DefaultConfigFile);
        if (!File.Exists(fullPath))
        {
            return path is null ? null : throw new ArgumentException($"Config file not found: {fullPath}");
        }

        return JsonSerializer.Deserialize<ConfigFile>(File.ReadAllText(fullPath));
    }

    private static Dictionary<string, string> ParseSchemaMap(IEnumerable<string> entries)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            var parts = entry.Split('=');
            if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0 || !map.TryAdd(parts[0], parts[1]))
            {
                throw new ArgumentException($"--schema-map expects source=destination, once per source. Got: {entry}");
            }
        }

        return map;
    }

    private static DecimalType? ParseNumeric(string? value)
    {
        if (value is null)
        {
            return null;
        }

        var parts = value.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length == 2
            && int.TryParse(parts[0], CultureInfo.InvariantCulture, out var precision)
            && int.TryParse(parts[1], CultureInfo.InvariantCulture, out var scale)
            && precision is >= 1 and <= DecimalType.MaxPrecision
            && scale >= 0 && scale <= precision)
        {
            return new DecimalType(precision, scale);
        }

        throw new ArgumentException($"--numeric expects precision,scale with precision 1 to 38 and scale 0 to precision. Got: {value}");
    }

    private sealed record ConfigFile(string? PostgreSqlConnectionString, string? SqlServerConnectionString);
}
