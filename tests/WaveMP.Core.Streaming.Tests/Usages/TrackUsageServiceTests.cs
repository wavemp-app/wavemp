using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Streaming.Usages;

namespace WaveMP.Core.Streaming.Tests.Usages;

/// <summary>
/// Which of the asked songs are in use: playing on a device, streamed or transcoded, the first of these kinds when a
/// song is in use several ways.
/// </summary>
[TestFixture]
public sealed class TrackUsageServiceTests
{
    [Test]
    public async Task Reports_the_asked_songs_in_use_with_the_first_kind()
    {
        var playing = Guid.NewGuid();
        var streamed = Guid.NewGuid();
        var transcoded = Guid.NewGuid();
        var free = Guid.NewGuid();
        var notAsked = Guid.NewGuid();
        TrackUsageService service = new(
        [
            Source(TrackUsageKind.Transcoding, transcoded, playing),
            Source(TrackUsageKind.Streaming, streamed, notAsked),
            Source(TrackUsageKind.Playing, playing),
        ]);

        IReadOnlyDictionary<Guid, TrackUsageKind> usages =
            await service.GetUsagesAsync([playing, streamed, transcoded, free]);

        usages.Should().BeEquivalentTo(new Dictionary<Guid, TrackUsageKind>
        {
            [playing] = TrackUsageKind.Playing,
            [streamed] = TrackUsageKind.Streaming,
            [transcoded] = TrackUsageKind.Transcoding,
        });
        (await service.GetUsagesAsync([])).Should().BeEmpty();
    }

    private static ITrackUsageSource Source(TrackUsageKind kind, params Guid[] trackIds)
    {
        ITrackUsageSource source = Substitute.For<ITrackUsageSource>();
        source.Kind.Returns(kind);
        source.ListTracksInUseAsync(Arg.Any<CancellationToken>()).Returns(trackIds);
        return source;
    }
}
