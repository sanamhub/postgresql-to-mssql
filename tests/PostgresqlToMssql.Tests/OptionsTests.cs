using PostgresqlToMssql.Cli;
using PostgresqlToMssql.Configuration;
using PostgresqlToMssql.Mapping;
using PostgresqlToMssql.SqlServer;

namespace PostgresqlToMssql.Tests;

public sealed class OptionsTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("pg2mssql").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static string? FromEnvironment(string name) => name + "-value";

    private MigrationOptions Resolve(MigrateSettings settings, Func<string, string?>? environment = null) =>
        OptionsResolver.Resolve(settings, environment ?? FromEnvironment, _directory);

    private void WriteConfig(string name) => File.WriteAllText(
        Path.Combine(_directory, name),
        """{ "PostgreSqlConnectionString": "pg-file", "SqlServerConnectionString": "ms-file" }""");

    [Fact]
    public void Resolve_Defaults_MatchThePreviousBehaviour()
    {
        var options = Resolve(new MigrateSettings());

        Assert.Equal("public_new", options.DestinationSchema("public"));
        Assert.False(options.TablesOnly);
        Assert.Equal(300, options.CommandTimeoutSeconds);
        Assert.Null(options.NumericFallback);
    }

    [Fact]
    public void Resolve_SchemaMap_WinsOverSuffix()
    {
        var options = Resolve(new MigrateSettings { SchemaMap = ["public=dbo"], SchemaSuffix = "" });

        Assert.Equal("dbo", options.DestinationSchema("public"));
        Assert.Equal("sales", options.DestinationSchema("sales"));
    }

    [Fact]
    public void Resolve_ConfigFile_IsUsedWhenEnvironmentIsEmpty()
    {
        WriteConfig("connectionString.json");

        var options = Resolve(new MigrateSettings(), _ => null);

        Assert.Equal("pg-file", options.PostgreSqlConnectionString);
        Assert.Equal("ms-file", options.SqlServerConnectionString);
    }

    [Fact]
    public void Resolve_Environment_WinsOverConfigFile()
    {
        WriteConfig("other.json");

        var options = Resolve(new MigrateSettings { Config = "other.json" });

        Assert.Equal("PG2MSSQL_POSTGRES-value", options.PostgreSqlConnectionString);
    }

    [Fact]
    public void Resolve_NoConnectionString_Throws() =>
        Assert.Contains("PG2MSSQL_POSTGRES", Assert.Throws<ArgumentException>(() => Resolve(new MigrateSettings(), _ => null)).Message);

    [Fact]
    public void Resolve_MissingNamedConfigFile_Throws() =>
        Assert.Throws<ArgumentException>(() => Resolve(new MigrateSettings { Config = "nope.json" }));

    [Theory]
    [InlineData("public")]
    [InlineData("=dbo")]
    [InlineData("public=")]
    public void Resolve_BadSchemaMap_Throws(string entry) =>
        Assert.Throws<ArgumentException>(() => Resolve(new MigrateSettings { SchemaMap = [entry] }));

    [Theory]
    [InlineData("39,0")]
    [InlineData("10,11")]
    [InlineData("10")]
    [InlineData("a,b")]
    public void Resolve_BadNumeric_Throws(string value) =>
        Assert.Throws<ArgumentException>(() => Resolve(new MigrateSettings { Numeric = value }));

    [Fact]
    public void Resolve_Numeric_IsParsed() =>
        Assert.Equal(new DecimalType(38, 10), Resolve(new MigrateSettings { Numeric = "38, 10" }).NumericFallback);

    [Fact]
    public void Resolve_NegativeTimeout_Throws() =>
        Assert.Throws<ArgumentException>(() => Resolve(new MigrateSettings { CommandTimeout = -1 }));

    [Theory]
    [InlineData("users", null, "public", "users", true)]
    [InlineData("user*", null, "public", "Users", false)]
    [InlineData("sales.*", null, "sales", "orders", true)]
    [InlineData("sales.*", null, "public", "orders", false)]
    [InlineData(null, "audit_?", "public", "audit_1", false)]
    [InlineData("*", "public.secret", "public", "secret", false)]
    public void TableFilter_AppliesIncludeThenExclude(string? include, string? exclude, string schema, string table, bool expected)
    {
        var filter = new TableFilter(include is null ? [] : [include], exclude is null ? [] : [exclude]);

        Assert.Equal(expected, filter.Matches(schema, table));
    }

    [Fact]
    public void Identifiers_EscapeTheirClosingQuote()
    {
        Assert.Equal("\"a\"\"b\"", SqlIdentifier.PostgreSql("a\"b"));
        Assert.Equal("[a]]; DROP TABLE x;--]", SqlIdentifier.SqlServer("a]; DROP TABLE x;--"));
    }

    [Fact]
    public void CreateTableSql_QuotesNamesAndKeepsNullability()
    {
        ColumnMapping[] columns = [new("Id", "int", false, ""), new("a]b", "date", true, "")];

        Assert.Equal(
            "CREATE TABLE [s].[t] ([Id] int NOT NULL, [a]]b] date NULL);",
            SqlServerWriter.CreateTableSql("[s].[t]", columns));
    }
}
