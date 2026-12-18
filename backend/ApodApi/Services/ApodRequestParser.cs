using System.Globalization;
using ApodApi.Errors;

namespace ApodApi.Services;

public static class ApodRequestParser
{
    /// <summary>Parses an optional yyyy-MM-dd date; null or blank means "today".</summary>
    public static DateOnly? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return date;
        }

        throw new ApodRequestException($"'{value}' is not a valid date. Use the format YYYY-MM-DD.");
    }
}
