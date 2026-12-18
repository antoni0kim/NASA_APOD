using ApodApi.Errors;

namespace ApodApi.Services;

/// <summary>Splits the APOD archive into pages of one month (30 days), newest first.</summary>
public static class ApodPaging
{
    /// <summary>The first Astronomy Picture of the Day.</summary>
    public static readonly DateOnly FirstApodDate = new(1995, 6, 16);

    public const int DaysPerPage = 30;

    public static int GetTotalPages(DateOnly today)
    {
        if (today < FirstApodDate)
        {
            return 0;
        }
        return (today.DayNumber - FirstApodDate.DayNumber) / DaysPerPage + 1;
    }

    public static (DateOnly Start, DateOnly End) GetRange(int page, DateOnly today)
    {
        if (page < 1)
        {
            throw new ApodRequestException("Page must be 1 or greater.");
        }

        var totalPages = GetTotalPages(today);
        if (page > totalPages)
        {
            throw new ApodNotFoundException($"Page {page} does not exist. There are {totalPages} pages.");
        }

        var end = today.AddDays(-(page - 1) * DaysPerPage);
        var start = end.AddDays(-(DaysPerPage - 1));
        return (start < FirstApodDate ? FirstApodDate : start, end);
    }
}
