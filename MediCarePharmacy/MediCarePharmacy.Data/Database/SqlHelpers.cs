using MediCarePharmacy.Models.Exceptions;
using Microsoft.Data.SqlClient;

namespace MediCarePharmacy.Data.Database;

/// <summary>Null-safe column readers for SqlDataReader.</summary>
public static class DataReaderExtensions
{
    public static string Str(this SqlDataReader r, string column)
    {
        var i = r.GetOrdinal(column);
        return r.IsDBNull(i) ? string.Empty : Convert.ToString(r.GetValue(i)) ?? string.Empty;
    }

    public static string? StrN(this SqlDataReader r, string column)
    {
        var i = r.GetOrdinal(column);
        return r.IsDBNull(i) ? null : Convert.ToString(r.GetValue(i));
    }

    public static int Int(this SqlDataReader r, string column)
    {
        var i = r.GetOrdinal(column);
        return r.IsDBNull(i) ? 0 : Convert.ToInt32(r.GetValue(i));
    }

    public static int? IntN(this SqlDataReader r, string column)
    {
        var i = r.GetOrdinal(column);
        return r.IsDBNull(i) ? null : Convert.ToInt32(r.GetValue(i));
    }

    public static long Long(this SqlDataReader r, string column)
    {
        var i = r.GetOrdinal(column);
        return r.IsDBNull(i) ? 0 : Convert.ToInt64(r.GetValue(i));
    }

    public static decimal Dec(this SqlDataReader r, string column)
    {
        var i = r.GetOrdinal(column);
        return r.IsDBNull(i) ? 0m : Convert.ToDecimal(r.GetValue(i));
    }

    public static DateTime Date(this SqlDataReader r, string column)
    {
        var i = r.GetOrdinal(column);
        return r.IsDBNull(i) ? DateTime.MinValue : Convert.ToDateTime(r.GetValue(i));
    }

    public static DateTime? DateN(this SqlDataReader r, string column)
    {
        var i = r.GetOrdinal(column);
        return r.IsDBNull(i) ? null : Convert.ToDateTime(r.GetValue(i));
    }

    public static bool Bool(this SqlDataReader r, string column)
    {
        var i = r.GetOrdinal(column);
        return !r.IsDBNull(i) && Convert.ToBoolean(r.GetValue(i));
    }
}

public static class SqlText
{
    /// <summary>Builds a safe "contains" LIKE pattern (wildcards in user input are escaped). Returns null for empty input.</summary>
    public static string? Like(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var escaped = value.Trim().Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
        return "%" + escaped + "%";
    }

    public static object? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>Converts SQL constraint violations into user-friendly business exceptions.</summary>
public static class SqlErrorTranslator
{
    public static bool IsConstraintViolation(SqlException ex) => ex.Number is 2627 or 2601 or 547;

    public static BusinessRuleException Translate(SqlException ex)
    {
        if (ex.Number is 2627 or 2601)
            return new BusinessRuleException("A record with the same unique value (ID, code, name, phone or invoice number) already exists.", ex);

        if (ex.Number == 547 && ex.Message.Contains("CHECK", StringComparison.OrdinalIgnoreCase))
            return new BusinessRuleException("The values entered break a data rule (for example a negative quantity or price, or an expiry date before the manufacturing date).", ex);

        if (ex.Number == 547)
            return new BusinessRuleException("This record is used by other records (for example sales, purchases or batches) and cannot be deleted.", ex);

        return new BusinessRuleException("The database rejected the operation.", ex);
    }
}
