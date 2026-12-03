using AwesomeAssertions;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Tests.Queries;

[TestFixture]
public class RandomSeedsTests
{
    [Test]
    public void Next_GeneratorsWithTheSameSeed_GiveTheSameSeeds()
    {
        RandomSeeds first = new(new Random(7));
        RandomSeeds second = new(new Random(7));

        long[] seeds = [.. Enumerable.Range(0, 5).Select(_ => first.Next())];

        seeds.Should().Equal(Enumerable.Range(0, 5).Select(_ => second.Next()));
        seeds.Should().OnlyHaveUniqueItems();
    }

    [Test]
    public async Task Next_SharedByParallelSelections_GivesASeedToEveryOne()
    {
        RandomSeeds seeds = new(new Random(7));

        long[][] drawn = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
            Enumerable.Range(0, 1000).Select(_ => seeds.Next()).ToArray())));

        drawn.SelectMany(values => values).Should().HaveCount(8000).And.OnlyHaveUniqueItems();
    }
}
