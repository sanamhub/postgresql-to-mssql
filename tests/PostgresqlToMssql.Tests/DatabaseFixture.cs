using Testcontainers.MsSql;
using Testcontainers.PostgreSql;

namespace PostgresqlToMssql.Tests;

/// <summary>
/// Real PostgreSQL (with PostGIS) and SQL Server containers. Without Docker the tests are skipped
/// on a developer machine and fail in CI, so CI cannot pass without running them.
/// </summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _postgres;
    private MsSqlContainer? _sqlServer;

    public string? SkipReason { get; private set; }

    public string PostgreSql => _postgres!.GetConnectionString();

    public string SqlServer => _sqlServer!.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        try
        {
            _postgres = new PostgreSqlBuilder("postgis/postgis:17-3.5").Build();
            _sqlServer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
            await Task.WhenAll(_postgres.StartAsync(), _sqlServer.StartAsync());
        }
        catch (Exception ex) when (Environment.GetEnvironmentVariable("CI") != "true")
        {
            SkipReason = $"Integration tests need Docker: {ex.Message}";
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_postgres is not null)
        {
            await _postgres.DisposeAsync();
        }

        if (_sqlServer is not null)
        {
            await _sqlServer.DisposeAsync();
        }
    }
}
