using System.Collections;
using System.Data.SqlTypes;
using PostgresqlToMssql.Mapping;

namespace PostgresqlToMssql.Tests;

public class TypeMapperTests
{
    private static SourceColumn Column(string type) => new("c", "pg_catalog", type);

    [Theory]
    [InlineData("bool", "bit")]
    [InlineData("int2", "smallint")]
    [InlineData("int4", "int")]
    [InlineData("int8", "bigint")]
    [InlineData("oid", "bigint")]
    [InlineData("float4", "real")]
    [InlineData("float8", "float")]
    [InlineData("money", "money")]
    [InlineData("text", "nvarchar(max)")]
    [InlineData("uuid", "uniqueidentifier")]
    [InlineData("bytea", "varbinary(max)")]
    [InlineData("date", "date")]
    public void Map_NativeType_SelectsTheColumnAsItIs(string source, string expected)
    {
        var mapping = TypeMapper.Map(Column(source));

        Assert.Equal(expected, mapping.SqlServerType);
        Assert.Equal("\"c\"", mapping.SelectExpression);
    }

    [Theory]
    [InlineData("interval")]
    [InlineData("timetz")]
    [InlineData("_int4")]
    [InlineData("jsonb")]
    [InlineData("varbit")]
    [InlineData("point")]
    public void Map_TypeWithoutCounterpart_IsReadAsText(string source)
    {
        var mapping = TypeMapper.Map(Column(source));

        Assert.Equal("nvarchar(max)", mapping.SqlServerType);
        Assert.Equal("\"c\"::text AS \"c\"", mapping.SelectExpression);
    }

    [Fact]
    public void Map_UserTypeSharingABuiltInName_IsReadAsText() =>
        Assert.Equal("nvarchar(max)", TypeMapper.Map(new SourceColumn("c", "public", "int4")).SqlServerType);

    [Theory]
    [InlineData("varchar", 20, "nvarchar(20)")]
    [InlineData("varchar", 4000, "nvarchar(4000)")]
    [InlineData("varchar", 4001, "nvarchar(max)")]
    [InlineData("varchar", null, "nvarchar(max)")]
    [InlineData("bpchar", 3, "nchar(3)")]
    [InlineData("bpchar", null, "nvarchar(max)")]
    public void Map_CharacterType_KeepsTheLength(string source, int? length, string expected) =>
        Assert.Equal(expected, TypeMapper.Map(Column(source) with { CharacterLength = length }).SqlServerType);

    [Theory]
    [InlineData("time", 3, "time(3)")]
    [InlineData("timestamp", null, "datetime2(6)")]
    [InlineData("timestamptz", 0, "datetimeoffset(0)")]
    public void Map_TimeType_KeepsThePrecision(string source, int? precision, string expected) =>
        Assert.Equal(expected, TypeMapper.Map(Column(source) with { DateTimePrecision = precision }).SqlServerType);

    [Theory]
    [InlineData(16, 2, "decimal(16,2)")]
    [InlineData(38, 38, "decimal(38,38)")]
    [InlineData(3, 5, "decimal(5,5)")] // PostgreSQL allows scale above precision
    [InlineData(2, 2045, "decimal(5,0)")] // numeric(2,-3)
    [InlineData(39, 2, "nvarchar(max)")]
    [InlineData(null, null, "nvarchar(max)")]
    public void Map_Numeric_NeverLosesDigits(int? precision, int? scale, string expected) =>
        Assert.Equal(expected, TypeMapper.Map(Column("numeric") with { NumericPrecision = precision, NumericScale = scale }).SqlServerType);

    [Fact]
    public void Map_NumericFallback_AppliesOnlyToColumnsThatCannotBeDeclared()
    {
        var fallback = new DecimalType(38, 10);
        var declared = Column("numeric") with { NumericPrecision = 10, NumericScale = 2 };

        Assert.Equal("decimal(38,10)", TypeMapper.Map(Column("numeric"), fallback).SqlServerType);
        Assert.Equal("decimal(10,2)", TypeMapper.Map(declared, fallback).SqlServerType);
    }

    [Theory]
    [InlineData("0", "0")]
    [InlineData("-0.50", "-0.5")]
    [InlineData("12345678901234567890123456789012.123456", "12345678901234567890123456789012.123456")]
    [InlineData("1.2000000000", "1.2")]
    public void Parse_ValueThatFits_IsExact(string text, string expected) =>
        Assert.Equal(SqlDecimal.Parse(expected), new DecimalType(38, 6).Parse(text));

    [Theory]
    [InlineData("1.234")]
    [InlineData("1000")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("-Infinity")]
    public void Parse_ValueThatDoesNotFit_ThrowsInsteadOfRounding(string text) =>
        Assert.Throws<OverflowException>(() => new DecimalType(5, 2).Parse(text));

    [Fact]
    public void Map_Converters_ProduceTypesSqlClientAccepts()
    {
        object Convert(SourceColumn column, object value) => TypeMapper.Map(column).Convert!(value);

        Assert.Equal(new DateTime(2024, 2, 29), Convert(Column("date"), new DateOnly(2024, 2, 29)));
        Assert.Equal(new TimeSpan(23, 59, 0), Convert(Column("time"), new TimeOnly(23, 59)));
        Assert.Equal(4294967295L, Convert(Column("oid"), uint.MaxValue));
        Assert.Equal(true, Convert(Column("bit") with { CharacterLength = 1 }, new BitArray(1, true)));
        Assert.Equal(
            new DateTimeOffset(2024, 1, 1, 6, 0, 0, TimeSpan.Zero),
            Convert(Column("timestamptz"), new DateTime(2024, 1, 1, 6, 0, 0, DateTimeKind.Utc)));
    }
}
