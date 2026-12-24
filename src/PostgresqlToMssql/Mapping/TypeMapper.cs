using System.Collections;

namespace PostgresqlToMssql.Mapping;

/// <summary>
/// Maps a PostgreSQL column to a SQL Server column. Anything without an exact counterpart is read
/// as text, so no value is silently changed. See docs/adr/0001-lossless-type-mapping.md.
/// </summary>
internal static class TypeMapper
{
    private const int MaxNVarChar = 4000;
    private const string Text = "nvarchar(max)";

    public static ColumnMapping Map(SourceColumn column, DecimalType? numericFallback = null)
    {
        var builtIn = column.TypeSchema == "pg_catalog" ? column.TypeName : null;

        return builtIn switch
        {
            "bool" => Native("bit"),
            "int2" => Native("smallint"),
            "int4" => Native("int"),
            "int8" => Native("bigint"),
            // PostgreSQL oid is unsigned 32 bit, which does not fit int.
            "oid" => Native("bigint", value => Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture)),
            "float4" => Native("real"),
            "float8" => Native("float"),
            "money" => Native("money"),
            "numeric" => Numeric(column, numericFallback),
            "text" => Native(Text),
            "varchar" => Native(Sized("nvarchar", column.CharacterLength)),
            "bpchar" => Native(Sized("nchar", column.CharacterLength)),
            "uuid" => Native("uniqueidentifier"),
            "bytea" => Native("varbinary(max)"),
            "bit" when column.CharacterLength == 1 => Native("bit", ToBoolean),
            "date" => Native("date", value => value is DateOnly date ? date.ToDateTime(TimeOnly.MinValue) : value),
            "time" => Native($"time({column.DateTimePrecision ?? 6})", value => value is TimeOnly time ? time.ToTimeSpan() : value),
            "timestamp" => Native($"datetime2({column.DateTimePrecision ?? 6})"),
            // Npgsql returns timestamptz as UTC.
            "timestamptz" => Native(
                $"datetimeoffset({column.DateTimePrecision ?? 6})",
                value => value is DateTime utc ? new DateTimeOffset(utc, TimeSpan.Zero) : value),
            // interval, timetz, arrays, json, geometry, enums and every other type.
            _ => AsText(Text),
        };

        ColumnMapping Native(string type, Func<object, object>? convert = null) =>
            new(column.Name, type, column.Nullable, SqlIdentifier.PostgreSql(column.Name), convert);

        ColumnMapping AsText(string type, Func<object, object>? convert = null)
        {
            var name = SqlIdentifier.PostgreSql(column.Name);
            return new(column.Name, type, column.Nullable, $"{name}::text AS {name}", convert);
        }

        ColumnMapping Numeric(SourceColumn source, DecimalType? fallback) =>
            (Declared(source) ?? fallback) is { } type
                // Read as text: System.Decimal stops at 29 digits, SQL Server goes to 38.
                ? AsText(type.ToString(), value => type.Parse((string)value))
                : AsText(Text);
    }

    /// <summary>The SQL Server decimal holding every value of the declared numeric, if there is one.</summary>
    private static DecimalType? Declared(SourceColumn column)
    {
        if (column.NumericPrecision is not { } precision || column.NumericScale is not { } scale)
        {
            return null;
        }

        // PostgreSQL 15 allows negative scale, which information_schema reports as 2048 + scale.
        if (scale >= 1024)
        {
            scale -= 2048;
        }

        // SQL Server needs 0 <= scale <= precision.
        var fraction = Math.Max(scale, 0);
        var total = Math.Max(precision - Math.Min(scale, 0), fraction);
        return total <= DecimalType.MaxPrecision ? new DecimalType(total, fraction) : null;
    }

    private static string Sized(string type, int? length) =>
        length is >= 1 and <= MaxNVarChar ? $"{type}({length})" : Text;

    private static object ToBoolean(object value) => value is BitArray bits ? bits[0] : value;
}
