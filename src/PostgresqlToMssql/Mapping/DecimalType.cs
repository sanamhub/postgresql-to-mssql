using System.Data.SqlTypes;

namespace PostgresqlToMssql.Mapping;

internal readonly record struct DecimalType(int Precision, int Scale)
{
    public const int MaxPrecision = 38;

    public override string ToString() => $"decimal({Precision},{Scale})";

    /// <summary>
    /// Converts PostgreSQL numeric text. Throws instead of rounding, because SqlBulkCopy rounds
    /// extra decimal places without saying so.
    /// </summary>
    public SqlDecimal Parse(string text)
    {
        var digits = text.AsSpan().TrimStart('-');
        var point = digits.IndexOf('.');
        var whole = (point < 0 ? digits : digits[..point]).TrimStart('0');
        var fraction = point < 0 ? default : digits[(point + 1)..].TrimEnd('0');

        if (whole.ContainsAnyExceptInRange('0', '9') || whole.Length > Precision - Scale || fraction.Length > Scale)
        {
            throw new OverflowException($"numeric value {text} does not fit {this} without loss.");
        }

        var sign = text.StartsWith('-') ? "-" : "";
        var trimmed = fraction.IsEmpty ? $"{sign}{(whole.IsEmpty ? "0" : whole)}" : $"{sign}{(whole.IsEmpty ? "0" : whole)}.{fraction}";
        return SqlDecimal.Parse(trimmed);
    }
}
