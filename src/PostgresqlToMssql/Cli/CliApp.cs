using System.Globalization;
using Spectre.Console;
using Spectre.Console.Cli;

namespace PostgresqlToMssql.Cli;

internal static class CliApp
{
    public static CommandApp<MigrateCommand> Create()
    {
        var app = new CommandApp<MigrateCommand>();
        app.Configure(config =>
        {
            config.SetApplicationName("pg2mssql");
            config.UseStrictParsing();
            config.SetExceptionHandler((ex, _) =>
            {
                AnsiConsole.MarkupLineInterpolated(CultureInfo.InvariantCulture, $"[red]{ex.Message}[/]");
                return MigrateCommand.CouldNotRun;
            });
            config.AddExample("--tables-only", "--exclude", "public.audit_*");
            config.AddExample("--schema-map", "public=dbo", "--numeric", "38,10");
        });
        return app;
    }
}
