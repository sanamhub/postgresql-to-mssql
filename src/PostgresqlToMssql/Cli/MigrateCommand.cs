using System.Globalization;
using PostgresqlToMssql.Configuration;
using PostgresqlToMssql.Migration;
using Spectre.Console;
using Spectre.Console.Cli;

namespace PostgresqlToMssql.Cli;

internal sealed class MigrateCommand : AsyncCommand<MigrateSettings>
{
    private const int TableFailed = 1;
    internal const int CouldNotRun = 2;

    public override async Task<int> ExecuteAsync(CommandContext context, MigrateSettings settings, CancellationToken cancellationToken)
    {
        try
        {
            var options = OptionsResolver.Resolve(settings, Environment.GetEnvironmentVariable, Directory.GetCurrentDirectory());

            AnsiConsole.Write(new FigletText("pgsql to mssql").Color(Color.Blue));
            var result = await new Migrator(options, Log).RunAsync(cancellationToken);

            Report(result);
            return result.Failures.Count == 0 ? 0 : TableFailed;
        }
        catch (OperationCanceledException)
        {
            AnsiConsole.MarkupLine("[yellow]Cancelled.[/]");
            return CouldNotRun;
        }
#pragma warning disable CA1031 // Last chance handler: report and exit non-zero.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            AnsiConsole.MarkupLineInterpolated(CultureInfo.InvariantCulture, $"[red]{ex.Message}[/]");
            return CouldNotRun;
        }
    }

    private static void Log(string message) => AnsiConsole.WriteLine($"{DateTime.Now:HH:mm:ss} {message}");

    private static void Report(MigrationResult result)
    {
        if (result.Failures.Count == 0)
        {
            AnsiConsole.MarkupLineInterpolated(CultureInfo.InvariantCulture, $"[green]Copied {result.Succeeded} tables.[/]");
            return;
        }

        var table = new Table().Border(TableBorder.Rounded).AddColumn("Table").AddColumn("Error");
        foreach (var failure in result.Failures)
        {
            table.AddRow(Markup.Escape(failure.Table), Markup.Escape(failure.Error));
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLineInterpolated(CultureInfo.InvariantCulture, $"[red]{result.Failures.Count} tables failed, {result.Succeeded} copied.[/]");
    }
}
