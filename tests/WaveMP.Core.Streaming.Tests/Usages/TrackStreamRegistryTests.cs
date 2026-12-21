using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Streaming.Options;
using WaveMP.Core.Streaming.Usages;

namespace WaveMP.Core.Streaming.Tests.Usages;

/// <summary>
/// The songs being streamed: a song counts while a response sends one of its files and for a short window after the
/// last one ended, since players load a song in several range requests.
/// </summary>
[TestFixture]
public sealed class TrackStreamRegistryTests
{
    private static readonly Guid _song = Guid.NewGuid();
    private static readonly Guid _other = Guid.NewGuid();

    private DateTimeOffset _now = new(2026, 12, 21, 10, 0, 0, TimeSpan.Zero);
    private TrackStreamRegistry _registry = null!;

    [SetUp]
    public void SetUp()
    {
        TimeProvider timeProvider = Substitute.For<TimeProvider>();
        timeProvider.GetUtcNow().Returns(_ => _now);
        _registry = new TrackStreamRegistry(
            Microsoft.Extensions.Options.Options.Create(
                new StreamingOptions { StreamUsageWindow = TimeSpan.FromSeconds(30) }),
            timeProvider);
    }

    [Test]
    public async Task A_song_is_in_use_while_it_is_sent_and_for_the_window_after()
    {
        _registry.Kind.Should().Be(TrackUsageKind.Streaming);
        _registry.IsInUse(_song).Should().BeFalse();

        IDisposable stream = _registry.Begin(_song);
        _now += TimeSpan.FromMinutes(5);
        _registry.IsInUse(_song).Should().BeTrue("a long response keeps the song in use");
        (await _registry.ListTracksInUseAsync()).Should().Equal(_song);

        stream.Dispose();
        _now += TimeSpan.FromSeconds(29);
        _registry.IsInUse(_song).Should().BeTrue("the next range request may follow");

        _now += TimeSpan.FromSeconds(1);
        _registry.IsInUse(_song).Should().BeFalse();
        (await _registry.ListTracksInUseAsync()).Should().BeEmpty();
        _registry.IsInUse(_other).Should().BeFalse();
    }

    [Test]
    public void Parallel_requests_keep_the_song_in_use_until_the_last_one_ended()
    {
        IDisposable first = _registry.Begin(_song);
        IDisposable second = _registry.Begin(_song);

        first.Dispose();
        first.Dispose();
        _now += TimeSpan.FromMinutes(1);
        _registry.IsInUse(_song).Should().BeTrue("the second request still runs; a second dispose counts once");

        second.Dispose();
        _now += TimeSpan.FromSeconds(30);
        _registry.IsInUse(_song).Should().BeFalse();
    }
}
