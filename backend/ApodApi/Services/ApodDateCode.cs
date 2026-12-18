using System.Globalization;

namespace ApodApi.Services;

/// <summary>The legacy APOD date code (YYMMDD) used by the APOD Basic JSON route and date filters.</summary>
public static class ApodDateCode
{
    /// <summary>Two-digit years repeat after a century, so codes are only unambiguous from the first APOD onwards.</summary>
    public static readonly DateOnly LastUnambiguousDate = ApodPaging.FirstApodDate.AddYears(100).AddDays(-1);

    public static string Format(DateOnly date)
    {
        if (date < ApodPaging.FirstApodDate || date > LastUnambiguousDate)
        {
            throw new ArgumentOutOfRangeException(nameof(date), date,
                $"APOD date codes only cover {ApodPaging.FirstApodDate:yyyy-MM-dd} to {LastUnambiguousDate:yyyy-MM-dd}.");
        }
        return date.ToString("yyMMdd", CultureInfo.InvariantCulture);
    }
}
