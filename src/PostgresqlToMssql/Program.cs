using System.Globalization;
using PostgresqlToMssql.Cli;
using Spectre.Console;
using Spectre.Console.Cli;

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

var app = new CommandApp<MigrateCommand>();
app.Configure(config =>
{
    config.SetApplicationName("pg2mssql");
    config.UseStrictParsing();
    config.SetExceptionHandler((ex, _) =>
    {
        AnsiConsole.MarkupLineInterpolated(CultureInfo.InvariantCulture, $"[red]{ex.Message}[/]");
        return 2;
    });
    config.AddExample("--tables-only", "--exclude", "public.audit_*");
    config.AddExample("--schema-map", "public=dbo", "--numeric", "38,10");
});

return await app.RunAsync(args, cancellation.Token);
