using System.Text.Json;
using Microsoft.Data.SqlClient;
using Npgsql;
using PostgresqlToMssql.Cli;
using PostgresqlToMssql.Configuration;
using PostgresqlToMssql.Migration;

namespace PostgresqlToMssql.Tests;

/// <summary>Round trips through real databases. Each test uses its own source schema.</summary>
public sealed class MigrationTests(DatabaseFixture databases) : IClassFixture<DatabaseFixture>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private async Task SeedAsync(string sql)
    {
        Assert.SkipWhen(databases.SkipReason is not null, databases.SkipReason ?? "");
        await using var source = NpgsqlDataSource.Create(databases.PostgreSql);
        await using var command = source.CreateCommand(sql);
        await command.ExecuteNonQueryAsync(Cancellation);
    }

    private Task<MigrationResult> MigrateAsync(string schema, Func<MigrationOptions, MigrationOptions>? configure = null)
    {
        var options = new MigrationOptions
        {
            PostgreSqlConnectionString = databases.PostgreSql,
            SqlServerConnectionString = databases.SqlServer,
            Filter = new TableFilter([schema + ".*"], []),
        };
        return new Migrator(configure?.Invoke(options) ?? options, TestContext.Current.SendDiagnosticMessage).RunAsync(Cancellation);
    }

    private async Task<List<object?[]>> QueryAsync(string sql)
    {
        await using var connection = new SqlConnection(databases.SqlServer);
        await connection.OpenAsync(Cancellation);
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(Cancellation);

        var rows = new List<object?[]>();
        while (await reader.ReadAsync(Cancellation))
        {
            var row = new object?[reader.FieldCount];
            for (var i = 0; i < row.Length; i++)
            {
                // GetDecimal cannot hold 38 digits, so decimals are compared as SQL Server prints them.
                row[i] = reader.IsDBNull(i) ? null
                    : reader.GetDataTypeName(i) == "decimal" ? reader.GetSqlDecimal(i).ToString()
                    : reader.GetValue(i);
            }

            rows.Add(row);
        }

        return rows;
    }

    private Task<List<object?[]>> ColumnsAsync(string schema, string table) => QueryAsync($"""
        SELECT COLUMN_NAME, DATA_TYPE, IS_NULLABLE FROM INFORMATION_SCHEMA.COLUMNS
        WHERE TABLE_SCHEMA = '{schema}' AND TABLE_NAME = '{table}' ORDER BY ORDINAL_POSITION
        """);

    [Fact]
    public async Task Migrate_CommonTypes_RoundTripsValuesAndNulls()
    {
        await SeedAsync("""
            CREATE SCHEMA types;
            CREATE TABLE types.t (
                id int PRIMARY KEY, small smallint, big bigint, flag boolean, ratio double precision,
                amount numeric(16,2), huge numeric(38,6), free numeric, price money,
                name character varying(20), code character(3), body text,
                day date, clock time without time zone, at timestamp without time zone, atz timestamptz,
                span interval, key uuid, blob bytea, one bit(1), many bit(4), tags int[], doc jsonb, o oid);
            INSERT INTO types.t VALUES (
                1, -32768, 9223372036854775807, true, 1.5,
                12345678901234.56, 12345678901234567890123456789012.123456, 0.000000000000000000000000000000000000000001, 19.99,
                'नेपाल 😀', 'ab', 'Zürich ''quoted'' "text"',
                '2024-02-29', '23:59:59.123456', '2024-02-29 23:59:59.123456', '2024-01-01 05:45:00+05:45',
                '2 days 03:00:00', '6f9619ff-8b86-d011-b42d-00c04fc964ff', '\x00ff', B'1', B'1010', '{1,2,3}', '{"a": 1}', 4294967295);
            INSERT INTO types.t (id) VALUES (2);
            """);

        var result = await MigrateAsync("types");

        Assert.Empty(result.Failures);
        var rows = await QueryAsync("SELECT * FROM types_new.t ORDER BY id");
        object?[] expected =
        [
            1, (short)-32768, 9223372036854775807L, true, 1.5,
            "12345678901234.56", "12345678901234567890123456789012.123456", "0.000000000000000000000000000000000000000001", 19.99m,
            "नेपाल 😀", "ab ", "Zürich 'quoted' \"text\"",
            new DateTime(2024, 2, 29), new TimeSpan(0, 23, 59, 59).Add(TimeSpan.FromMicroseconds(123456)),
            new DateTime(2024, 2, 29, 23, 59, 59).AddMicroseconds(123456), new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero),
            "2 days 03:00:00", new Guid("6f9619ff-8b86-d011-b42d-00c04fc964ff"), new byte[] { 0, 255 }, true, "1010",
            "{1,2,3}", "{\"a\": 1}", 4294967295L,
        ];
        Assert.Equal(expected, rows[0]);
        Assert.Equal(2, rows[1][0]);
        Assert.All(rows[1].Skip(1), Assert.Null);
    }

    [Fact]
    public async Task Migrate_UnsupportedTypes_AreCopiedAsText()
    {
        await SeedAsync("""
            CREATE EXTENSION IF NOT EXISTS postgis;
            CREATE SCHEMA other;
            CREATE TYPE other.mood AS ENUM ('happy');
            CREATE TABLE other.t (place public.geometry(Point, 4326), mood other.mood, spot point);
            INSERT INTO other.t VALUES (public.ST_SetSRID(public.ST_MakePoint(1, 2), 4326), 'happy', '(1,2)');
            """);

        var result = await MigrateAsync("other");

        Assert.Empty(result.Failures);
        var row = Assert.Single(await QueryAsync("SELECT * FROM other_new.t"));
        Assert.Equal(["0101000020E6100000000000000000F03F0000000000000040", "happy", "(1,2)"], row);
    }

    [Fact]
    public async Task Migrate_QuotedNames_AreKeptWithNullability()
    {
        await SeedAsync("""
            CREATE SCHEMA "Mixed Case";
            CREATE DOMAIN "Mixed Case".positive AS numeric(10,3) NOT NULL;
            CREATE TABLE "Mixed Case"."Order ]; DROP" ("Id" int NOT NULL, "a]b""c" text, "select" "Mixed Case".positive);
            INSERT INTO "Mixed Case"."Order ]; DROP" VALUES (1, 'x', 1.125);
            """);

        var result = await MigrateAsync("Mixed Case", o => o with { SchemaMap = new Dictionary<string, string> { ["Mixed Case"] = "Dest ]x" } });

        Assert.Empty(result.Failures);
        var row = Assert.Single(await QueryAsync("SELECT * FROM [Dest ]]x].[Order ]]; DROP]"));
        Assert.Equal([1, "x", "1.125"], row);
        var columns = await ColumnsAsync("Dest ]x", "Order ]; DROP");
        Assert.Equal(["Id", "a]b\"c", "select"], columns.Select(c => c[0]));
        Assert.Equal(["NO", "YES", "NO"], columns.Select(c => c[2]));
    }

    [Fact]
    public async Task Migrate_BadTable_FailsAloneAndLeavesNothing()
    {
        await SeedAsync("""
            CREATE SCHEMA bad;
            CREATE TABLE bad.a_rounds (n numeric);
            INSERT INTO bad.a_rounds VALUES (1.005);
            CREATE TABLE bad.b_infinite (at timestamp);
            INSERT INTO bad.b_infinite VALUES ('infinity');
            CREATE TABLE bad.c_good (n int);
            INSERT INTO bad.c_good VALUES (1);
            """);

        var result = await MigrateAsync("bad", o => o with { NumericFallback = new(10, 2) });

        Assert.Equal(["bad.a_rounds", "bad.b_infinite"], result.Failures.Select(f => f.Table));
        Assert.Equal(1, result.Succeeded);
        var tables = await QueryAsync("SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = 'bad_new'");
        Assert.Equal("c_good", Assert.Single(tables)[0]);

        // A second run does not append to or replace what is already there.
        var again = await MigrateAsync("bad", o => o with { Filter = new TableFilter(["bad.c_good"], []) });
        Assert.Single(again.Failures);
        Assert.Single(await QueryAsync("SELECT * FROM bad_new.c_good"));
    }

    [Fact]
    public async Task Cli_ExitCode_ReportsWhetherEveryTableWasCopied()
    {
        await SeedAsync("""
            CREATE SCHEMA cli;
            CREATE TABLE cli.t (n int);
            """);
        var config = Path.GetTempFileName();
        await File.WriteAllTextAsync(
            config,
            JsonSerializer.Serialize(new { PostgreSqlConnectionString = databases.PostgreSql, SqlServerConnectionString = databases.SqlServer }),
            Cancellation);
        string[] args = ["--config", config, "--include", "cli.*"];

        try
        {
            Assert.Equal(0, await CliApp.Create().RunAsync(args, Cancellation));
            // The table exists now, so the second run fails it.
            Assert.Equal(1, await CliApp.Create().RunAsync(args, Cancellation));
        }
        finally
        {
            File.Delete(config);
        }
    }

    [Fact]
    public async Task Migrate_Views_AreCopiedUnlessTablesOnly()
    {
        await SeedAsync("""
            CREATE SCHEMA seen;
            CREATE TABLE seen.t (n int NOT NULL);
            INSERT INTO seen.t SELECT generate_series(1, 20000);
            CREATE VIEW seen.v AS SELECT n FROM seen.t;
            """);

        var all = await MigrateAsync("seen");
        var tablesOnly = await MigrateAsync("seen", o => o with { TablesOnly = true, SchemaSuffix = "_only" });

        Assert.Equal(2, all.Succeeded);
        Assert.Equal(1, tablesOnly.Succeeded);
        Assert.Equal(20000, Assert.Single(await QueryAsync("SELECT COUNT(*) FROM seen_new.v"))[0]);
        Assert.Equal("NO", (await ColumnsAsync("seen_new", "t"))[0][2]);
    }
}
