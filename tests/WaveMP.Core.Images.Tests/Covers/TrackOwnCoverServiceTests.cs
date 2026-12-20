using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Images.Covers;
using WaveMP.Core.Library.Covers;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;

namespace WaveMP.Core.Images.Tests.Covers;

/// <summary>
/// The cover of a song in the review area: which picture it shows and keeping its embedded cover as a picture file.
/// </summary>
[TestFixture]
public class TrackOwnCoverServiceTests
{
    private static readonly byte[] _picture = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
    private static readonly Guid _track = Guid.NewGuid();
    private static readonly Guid _album = Guid.NewGuid();

    private ICoverService _covers = null!;
    private ICoverSourceReader _reader = null!;
    private ILibraryCoverService _library = null!;
    private TrackOwnCoverService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _covers = Substitute.For<ICoverService>();
        _reader = Substitute.For<ICoverSourceReader>();
        _reader.OpenAsync(Arg.Any<CoverCandidateRow>(), Arg.Any<CancellationToken>())
            .Returns(call => new CoverImage(
                new MemoryStream(_picture),
                "image/jpeg",
                call.Arg<CoverCandidateRow>().CoverId,
                DateTimeOffset.UnixEpoch));
        _library = Substitute.For<ILibraryCoverService>();
        _library.UploadAsync(
                Arg.Any<LibraryCoverOwner>(),
                Arg.Any<ReadOnlyMemory<byte>>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>())
            .Returns(LibraryCoverSaveResult.SavedIn(LibraryImageStorage.MediaFolder));
        _service = new TrackOwnCoverService(_covers, _reader, _library);
    }

    [Test]
    public void StateOf_AlbumWithPicture_ShowsTheAlbumAndNamesTheOwnCover()
    {
        TrackCoverState state = TrackOwnCoverService.StateOf([AlbumCover()], [Own(CoverSource.Embedded)]);

        state.Should().Be(new TrackCoverState(TrackShownCover.Album, TrackOwnCoverKind.Embedded, true));
    }

    [TestCase(CoverSource.File, TrackOwnCoverKind.File)]
    [TestCase(CoverSource.Embedded, TrackOwnCoverKind.Embedded)]
    [TestCase(CoverSource.Online, TrackOwnCoverKind.DataFolder)]
    public void StateOf_AlbumWithoutPicture_ShowsTheOwnCover(CoverSource source, TrackOwnCoverKind kind)
    {
        CoverCandidateRow own = Own(source);

        TrackCoverState state = TrackOwnCoverService.StateOf([own], [own]);

        state.Should().Be(new TrackCoverState(TrackShownCover.Own, kind, false));
    }

    [Test]
    public void StateOf_NoPictureAtAll_ShowsThePlaceholder()
    {
        TrackOwnCoverService.StateOf([], [])
            .Should().Be(new TrackCoverState(TrackShownCover.None, TrackOwnCoverKind.None, false));
    }

    [Test]
    public async Task GetStateAsync_UnknownSong_IsNull()
    {
        _covers.GetTrackCandidatesAsync(_track, Arg.Any<CancellationToken>()).Returns(CoverCandidates.OwnerNotFound);

        (await _service.GetStateAsync(_track)).Should().BeNull();
    }

    [Test]
    public async Task GetStateAsync_Song_ReadsTheShownAndTheOwnCovers()
    {
        CoverCandidateRow file = Own(CoverSource.File);
        _covers.GetTrackCandidatesAsync(_track, Arg.Any<CancellationToken>())
            .Returns(new CoverCandidates(true, [AlbumCover()]));
        _covers.GetTrackOwnCandidatesAsync(_track, Arg.Any<CancellationToken>())
            .Returns(new CoverCandidates(true, [file]));

        TrackCoverState? state = await _service.GetStateAsync(_track);

        state.Should().Be(new TrackCoverState(TrackShownCover.Album, TrackOwnCoverKind.File, true));
    }

    [Test]
    public async Task KeepEmbeddedAsync_EmbeddedCover_WritesItAsThePictureFileOfTheSong()
    {
        CoverCandidateRow embedded = Own(CoverSource.Embedded);
        _covers.GetTrackOwnCandidatesAsync(_track, Arg.Any<CancellationToken>())
            .Returns(new CoverCandidates(true, [embedded]));

        LibraryCoverSaveResult result = await _service.KeepEmbeddedAsync(_track);

        result.Should().Be(LibraryCoverSaveResult.SavedIn(LibraryImageStorage.MediaFolder));
        await _reader.Received(1).OpenAsync(embedded, Arg.Any<CancellationToken>());
        await _library.Received(1).UploadAsync(
            LibraryCoverOwner.Track(_track),
            Arg.Is<ReadOnlyMemory<byte>>(picture => picture.ToArray().SequenceEqual(_picture)),
            null,
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task KeepEmbeddedAsync_OwnCoverIsAFileOrMissing_ChangesNothing()
    {
        _covers.GetTrackOwnCandidatesAsync(_track, Arg.Any<CancellationToken>())
            .Returns(new CoverCandidates(true, [Own(CoverSource.File), Own(CoverSource.Embedded)]));

        (await _service.KeepEmbeddedAsync(_track)).Status.Should().Be(LibraryCoverSaveStatus.NoEmbeddedCover);

        _covers.GetTrackOwnCandidatesAsync(_track, Arg.Any<CancellationToken>())
            .Returns(new CoverCandidates(true, []));
        (await _service.KeepEmbeddedAsync(_track)).Status.Should().Be(LibraryCoverSaveStatus.NoEmbeddedCover);

        _covers.GetTrackOwnCandidatesAsync(_track, Arg.Any<CancellationToken>())
            .Returns(CoverCandidates.OwnerNotFound);
        (await _service.KeepEmbeddedAsync(_track)).Status.Should().Be(LibraryCoverSaveStatus.NotFound);
        _library.ReceivedCalls().Should().BeEmpty();
    }

    [Test]
    public async Task KeepEmbeddedAsync_UnreadableFile_IsUnreadable()
    {
        _covers.GetTrackOwnCandidatesAsync(_track, Arg.Any<CancellationToken>())
            .Returns(new CoverCandidates(true, [Own(CoverSource.Embedded)]));
        _reader.OpenAsync(Arg.Any<CoverCandidateRow>(), Arg.Any<CancellationToken>()).Returns((CoverImage?)null);

        (await _service.KeepEmbeddedAsync(_track)).Status.Should().Be(LibraryCoverSaveStatus.Unreadable);
        _library.ReceivedCalls().Should().BeEmpty();
    }

    private static CoverCandidateRow AlbumCover()
    {
        return new CoverCandidateRow(
            Guid.NewGuid(),
            Guid.NewGuid(),
            _album,
            null,
            null,
            null,
            null,
            null,
            true,
            CoverSource.File,
            Guid.NewGuid(),
            "Band/Record/cover.jpg",
            "image/jpeg",
            1000,
            DateTimeOffset.UnixEpoch);
    }

    private static CoverCandidateRow Own(CoverSource source)
    {
        return new CoverCandidateRow(
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            _track,
            _album,
            1,
            1,
            "Song",
            true,
            source,
            Guid.NewGuid(),
            source == CoverSource.Embedded ? "Band/Record/Song.mp3" : "Band/Record/Song.jpg",
            "image/jpeg",
            1000,
            DateTimeOffset.UnixEpoch);
    }
}
