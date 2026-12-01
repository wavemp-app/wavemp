using AwesomeAssertions;
using WaveMP.Core.Radio.Selections;
using WaveMP.Data.Projections;

namespace WaveMP.Core.Radio.Tests.Selections;

[TestFixture]
public class RadioSessionsTests
{
    private static readonly DateTimeOffset _start = new(2026, 11, 30, 18, 0, 0, TimeSpan.Zero);

    [Test]
    public void Split_PausesLongerThanTheGap_StartNewSessions()
    {
        Guid a = Guid.NewGuid(), b = Guid.NewGuid(), c = Guid.NewGuid(), d = Guid.NewGuid();
        RadioPlayRow[] plays =
        [
            // Newest first, as the repository returns them.
            new(d, _start.AddHours(5)),
            new(c, _start.AddMinutes(34)),
            new(b, _start.AddMinutes(4)),
            new(a, _start),
        ];

        IReadOnlyList<IReadOnlyList<Guid>> sessions = RadioSessions.Split(plays, RadioRules.SessionGap);

        sessions.Should().HaveCount(2);
        sessions[0].Should().Equal(a, b, c);
        sessions[1].Should().Equal(d);
    }

    [Test]
    public void Split_NoPlays_HasNoSession()
    {
        RadioSessions.Split([], RadioRules.SessionGap).Should().BeEmpty();
    }

    [Test]
    public void Neighbors_SessionsWithSeeds_WeighTheOtherSongsByTheSeedsOfTheirSessions()
    {
        Guid seed = Guid.NewGuid(), often = Guid.NewGuid(), once = Guid.NewGuid(), never = Guid.NewGuid();
        IReadOnlyList<IReadOnlyList<Guid>> sessions =
        [
            [seed, often],
            [often, seed, once, seed],
            [never, often],
        ];

        IReadOnlyDictionary<Guid, double> neighbors = RadioSessions.Neighbors(
            sessions,
            new Dictionary<Guid, double> { [seed] = 2.0 });

        neighbors.Should().BeEquivalentTo(new Dictionary<Guid, double> { [often] = 4.0, [once] = 2.0 });
    }
}
