using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using WaveMP.Core.Library.Options;
using WaveMP.Core.Merging.Duplicates;
using WaveMP.Core.Merging.Merges;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Merging.Tests.Duplicates;

/// <summary>
/// The duplicate suggestions with the kind of merge of each, and marking songs as "not the same song".
/// </summary>
[TestFixture]
public class TrackDuplicateServiceTests
{
    private ITrackDuplicateRepository _repository = null!;
    private TrackDuplicateService _service = null!;
    private TrackDuplicateRow _audio = null!;
    private TrackDuplicateRow _video = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<ITrackDuplicateRepository>();
        _service = new TrackDuplicateService(
            _repository,
            Options.Create(new LibraryCheckOptions { DuplicateDurationTolerance = TimeSpan.FromSeconds(3) }),
            TimeProvider.System,
            NullLogger<TrackDuplicateService>.Instance);
        _audio = Row(hasAudio: true, hasVideo: false);
        _video = Row(hasAudio: false, hasVideo: true);
        _repository.FindAsync(_audio.TrackId, Arg.Any<CancellationToken>()).Returns(_audio);
        _repository.FindAsync(_video.TrackId, Arg.Any<CancellationToken>()).Returns(_video);
    }

    [Test]
    public async Task ListDuplicatesAsync_AudioSongWithAVideoAndAnotherAudioFile_NamesTheKindOfEachMerge()
    {
        TrackDuplicateRow other = Row(hasAudio: true, hasVideo: false);
        _repository.ListDuplicatesAsync(_audio.TrackId, TimeSpan.FromSeconds(3), 0, 10, Arg.Any<CancellationToken>())
            .Returns(new Page<TrackDuplicateRow>([_video, other], 0, 10, 2));

        Page<TrackDuplicate>? page = await _service.ListDuplicatesAsync(_audio.TrackId, 0, 10);

        page!.Items.Select(item => item.Kind).Should().Equal(TrackMergeKind.AudioAndVideo, TrackMergeKind.SameKind);
    }

    [Test]
    public async Task ListDuplicatesAsync_UnknownSong_ReturnsNull()
    {
        (await _service.ListDuplicatesAsync(Guid.NewGuid(), 0, 10)).Should().BeNull();
    }

    [Test]
    public async Task MarkDistinctAsync_TwoSongs_StoresThePairAsDismissed()
    {
        (await _service.MarkDistinctAsync(_audio.TrackId, _video.TrackId)).Should().Be(TrackDistinctionStatus.Done);

        await _repository.Received(1).AddDistinctionAsync(
            _audio.TrackId,
            _video.TrackId,
            TrackDistinctionOrigin.Dismissed,
            Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task MarkDistinctAsync_SameSongOrUnknownSong_ChangesNothing()
    {
        (await _service.MarkDistinctAsync(_audio.TrackId, _audio.TrackId))
            .Should().Be(TrackDistinctionStatus.SameTrack);
        (await _service.MarkDistinctAsync(_audio.TrackId, Guid.NewGuid()))
            .Should().Be(TrackDistinctionStatus.TrackNotFound);
        await _repository.DidNotReceiveWithAnyArgs().AddDistinctionAsync(default, default, default, default, default);
    }

    [Test]
    public async Task UnmarkDistinctAsync_PairNotMarked_ReturnsNotMarked()
    {
        (await _service.UnmarkDistinctAsync(_audio.TrackId, _video.TrackId))
            .Should().Be(TrackDistinctionStatus.NotMarked);

        _repository.RemoveDistinctionAsync(_audio.TrackId, _video.TrackId, Arg.Any<CancellationToken>()).Returns(true);
        (await _service.UnmarkDistinctAsync(_audio.TrackId, _video.TrackId)).Should().Be(TrackDistinctionStatus.Done);
    }

    private static TrackDuplicateRow Row(bool hasAudio, bool hasVideo)
    {
        return new TrackDuplicateRow(
            Guid.NewGuid(),
            "Song",
            "Band",
            null,
            TimeSpan.FromMinutes(3),
            hasAudio,
            hasVideo,
            "Band",
            "Song");
    }
}
