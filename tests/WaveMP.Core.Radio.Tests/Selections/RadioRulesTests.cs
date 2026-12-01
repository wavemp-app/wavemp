using AwesomeAssertions;
using WaveMP.Core.Radio.Selections;

namespace WaveMP.Core.Radio.Tests.Selections;

[TestFixture]
public class RadioRulesTests
{
    [Test]
    public void Familiarity_MorePlays_RisesFromTheFloorTowardsOne()
    {
        double never = RadioRules.Familiarity(0, RadioRules.PersonalFamiliarityFloor);
        double once = RadioRules.Familiarity(1, RadioRules.PersonalFamiliarityFloor);
        double often = RadioRules.Familiarity(20, RadioRules.PersonalFamiliarityFloor);

        never.Should().Be(RadioRules.PersonalFamiliarityFloor);
        once.Should().BeGreaterThan(never);
        often.Should().BeGreaterThan(once).And.BeLessThanOrEqualTo(1.0).And.BeGreaterThan(0.99);
    }

    [Test]
    public void Familiarity_SeedRadio_HasTheHigherFloor()
    {
        RadioRules.Familiarity(0, RadioRules.SeedFamiliarityFloor)
            .Should().BeGreaterThan(RadioRules.Familiarity(0, RadioRules.PersonalFamiliarityFloor));
    }

    [TestCase(0, 0, 1.0)]
    [TestCase(0, 3, 0.25)]
    [TestCase(5, 1, 6.0 / 7.0)]
    [TestCase(9, 0, 1.0)]
    public void SkipFactor_PlaysAndSkips_FallsWithTheShareOfSkips(int plays, int skips, double expected)
    {
        RadioRules.SkipFactor(plays, skips).Should().BeApproximately(expected, 1e-9);
    }

    [Test]
    public void Decay_HalfLife_HalvesTheWeight()
    {
        RadioRules.Decay(TimeSpan.Zero).Should().Be(1.0);
        RadioRules.Decay(RadioRules.HistoryHalfLife).Should().BeApproximately(0.5, 1e-9);
        RadioRules.Decay(RadioRules.HistoryHalfLife * 2).Should().BeApproximately(0.25, 1e-9);
        RadioRules.Decay(TimeSpan.FromDays(-1)).Should().Be(1.0);
    }

    [TestCase(1997, 1990)]
    [TestCase(2000, 2000)]
    [TestCase(-5, -10)]
    public void DecadeOf_Year_ReturnsTheFirstYearOfItsDecade(int year, int decade)
    {
        RadioRules.DecadeOf(year).Should().Be(decade);
    }

    [Test]
    public void WeightOf_StarsAndFavorite_FollowsEveryRandomSelection()
    {
        RadioRules.WeightOf(false, 0).Should().Be(1.0);
        RadioRules.WeightOf(false, 1).Should().Be(0.25);
        RadioRules.WeightOf(false, 5).Should().Be(2.0);
        RadioRules.WeightOf(true, 4).Should().Be(2.25);
    }
}
