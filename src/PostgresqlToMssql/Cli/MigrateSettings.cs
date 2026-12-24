using System.ComponentModel;
using Spectre.Console.Cli;

namespace PostgresqlToMssql.Cli;

internal sealed class MigrateSettings : CommandSettings
{
    [CommandOption("--config <PATH>")]
    [Description("JSON file with the connection strings. Default: ./connectionString.json. Environment variables win.")]
    public string? Config { get; init; }

    [CommandOption("--schema-suffix <SUFFIX>")]
    [Description("Appended to each source schema name. Default: _new.")]
    public string? SchemaSuffix { get; init; }

    [CommandOption("--schema-map <SOURCE=DESTINATION>")]
    [Description("Destination schema for one source schema, used instead of the suffix. Repeatable.")]
    public string[] SchemaMap { get; init; } = [];

    [CommandOption("--include <PATTERN>")]
    [Description("Copy only matching tables (table or schema.table, * and ? allowed). Repeatable.")]
    public string[] Include { get; init; } = [];

    [CommandOption("--exclude <PATTERN>")]
    [Description("Skip matching tables. Repeatable. Wins over --include.")]
    public string[] Exclude { get; init; } = [];

    [CommandOption("--tables-only")]
    [Description("Skip views and foreign tables.")]
    public bool TablesOnly { get; init; }

    [CommandOption("--numeric <PRECISION,SCALE>")]
    [Description("Type for numeric columns that SQL Server cannot declare as they are. Default: nvarchar(max).")]
    public string? Numeric { get; init; }

    [CommandOption("--command-timeout <SECONDS>")]
    [Description("Timeout for each database read and write. 0 means no limit. Default: 300.")]
    public int? CommandTimeout { get; init; }
}
