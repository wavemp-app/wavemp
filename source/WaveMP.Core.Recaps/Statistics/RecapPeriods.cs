using WaveMP.Data.Entities;

namespace WaveMP.Core.Recaps.Statistics;

/// <summary>
/// The days of the periods of the statistics and the recaps. Every period but <see cref="RecapPeriod.Custom"/> ends
/// today in the time zone of the client: the last month, three months and year start the day after the same day of
/// the earlier month or year (2026-10-21 to 2026-11-20; the 31st becomes the last day of a shorter month), the current
/// year on January 1, all time with the first play.
/// </summary>
public static class RecapPeriods
{
    /// <summary>
    /// The days of a period that ends on the day; <c>null</c> for <see cref="RecapPeriod.Custom"/>, whose days the
    /// client chooses.
    /// </summary>
    public static RecapRange? RangeOf(RecapPeriod period, DateOnly today)
    {
        return period switch
        {
            RecapPeriod.LastMonth => new RecapRange(today.AddMonths(-1).AddDays(1), today),
            RecapPeriod.LastThreeMonths => new RecapRange(today.AddMonths(-3).AddDays(1), today),
            RecapPeriod.LastYear => new RecapRange(today.AddMonths(-12).AddDays(1), today),
            RecapPeriod.CurrentYear => new RecapRange(new DateOnly(today.Year, 1, 1), today),
            RecapPeriod.AllTime => new RecapRange(null, today),
            _ => null,
        };
    }

    /// <summary>
    /// The days of a period as of now in the time zone; <c>null</c> for <see cref="RecapPeriod.Custom"/>.
    /// </summary>
    public static RecapRange? RangeOf(RecapPeriod period, DateTimeOffset now, TimeZoneInfo timeZone)
    {
        return RangeOf(period, StatisticsTimeZones.DayOf(now, timeZone));
    }
}
