using PostgresqlToMssql.Cli;

namespace PostgresqlToMssql.Tests;

public class CliTests
{
    [Theory]
    [InlineData("--table-only")] // a typo must not silently copy views
    [InlineData("--config", "does-not-exist.json")]
    [InlineData("--command-timeout", "soon")]
    public async Task Run_BadArguments_ExitsWithTwo(params string[] args) =>
        Assert.Equal(2, await CliApp.Create().RunAsync(args, TestContext.Current.CancellationToken));
}
