using AwesomeAssertions;
using WaveMP.Core.Recaps.Statistics;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Recaps.Tests.Statistics;

[TestFixture]
public class RecapPeriodsTests
{
    private static readonly DateOnly _today = new(2026, 11, 20);

    [TestCase(RecapPeriod.LastMonth, "2026-10-21")]
    [TestCase(RecapPeriod.LastThreeMonths, "2026-08-21")]
    [TestCase(RecapPeriod.LastYear, "2025-11-21")]
    [TestCase(RecapPeriod.CurrentYear, "2026-01-01")]
    public void RangeOf_PeriodThatEndsToday_StartsOnItsFirstDay(RecapPeriod period, string from)
    {
        RecapPeriods.RangeOf(period, _today).Should().Be(new RecapRange(DateOnly.Parse(from), _today));
    }

    [Test]
    public void RangeOf_AllTime_StartsWithTheFirstPlay()
    {
        RecapPeriods.RangeOf(RecapPeriod.AllTime, _today).Should().Be(new RecapRange(null, _today));
    }

    [Test]
    public void RangeOf_Custom_HasNoDaysOfTheServer()
    {
        RecapPeriods.RangeOf(RecapPeriod.Custom, _today).Should().BeNull();
    }

    [Test]
    public void RangeOf_LastDayOfALongMonth_StartsAfterTheLastDayOfTheShorterMonth()
    {
        RecapPeriods.RangeOf(RecapPeriod.LastMonth, new DateOnly(2026, 3, 31))!.From
            .Should().Be(new DateOnly(2026, 3, 1));
    }

    [Test]
    public void RangeOf_Moment_CountsTodayInTheTimeZone()
    {
        DateTimeOffset now = new(2026, 11, 20, 23, 0, 0, TimeSpan.Zero);
        var berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

        RecapPeriods.RangeOf(RecapPeriod.CurrentYear, now, berlin)!.To.Should().Be(new DateOnly(2026, 11, 21));
    }
}
