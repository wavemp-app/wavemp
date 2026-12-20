using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Library.Covers;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Library.Tests.Covers;

[TestFixture]
public class CoverServiceTests
{
    private readonly Guid _trackId = Guid.NewGuid();
    private readonly Guid _albumId = Guid.NewGuid();

    private ICoverRepository _covers = null!;
    private CoverService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _covers = Substitute.For<ICoverRepository>();
        _covers.ListAlbumIdsWithCoversAsync(Arg.Any<CancellationToken>()).Returns([]);
        _covers.ListLooseTrackIdsWithCoversAsync(Arg.Any<CancellationToken>()).Returns([]);
        _service = new CoverService(_covers);
    }

    [Test]
    public async Task GetTrackCandidatesAsync_UnknownTrack_ReturnsOwnerNotFound()
    {
        _covers.GetTrackCandidatesAsync(_trackId, Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<CoverCandidateRow>?)null);

        CoverCandidates candidates = await _service.GetTrackCandidatesAsync(_trackId);

        candidates.Should().Be(CoverCandidates.OwnerNotFound);
        candidates.OwnerExists.Should().BeFalse();
    }

    [Test]
    public async Task GetTrackCandidatesAsync_AlbumAndOwnCover_ShowsThePictureOfTheAlbum()
    {
        CoverCandidateRow album = AlbumCover();
        CoverCandidateRow own = TrackCover(_trackId);
        CoverCandidateRow other = TrackCover(Guid.NewGuid());
        _covers.GetTrackCandidatesAsync(_trackId, Arg.Any<CancellationToken>()).Returns([album, other, own]);

        CoverCandidates candidates = await _service.GetTrackCandidatesAsync(_trackId);

        candidates.OwnerExists.Should().BeTrue();
        candidates.Ordered.Should().Equal(album);
    }

    [Test]
    public async Task GetTrackCandidatesAsync_AlbumWithoutPicture_ShowsTheOwnCover()
    {
        CoverCandidateRow own = TrackCover(_trackId);
        CoverCandidateRow embedded = TrackCover(_trackId) with { Source = CoverSource.Embedded };
        _covers.GetTrackCandidatesAsync(_trackId, Arg.Any<CancellationToken>()).Returns([embedded, own]);

        CoverCandidates candidates = await _service.GetTrackCandidatesAsync(_trackId);

        candidates.Ordered.Should().Equal(own, embedded);
    }

    [Test]
    public async Task GetTrackOwnCandidatesAsync_AlbumWithPicture_StillListsTheOwnCovers()
    {
        CoverCandidateRow album = AlbumCover();
        CoverCandidateRow embedded = TrackCover(_trackId) with { Source = CoverSource.Embedded };
        _covers.GetTrackCandidatesAsync(_trackId, Arg.Any<CancellationToken>()).Returns([album, embedded]);

        CoverCandidates candidates = await _service.GetTrackOwnCandidatesAsync(_trackId);

        candidates.Ordered.Should().Equal(embedded);
    }

    [Test]
    public async Task GetAlbumCandidatesAsync_UnknownAndKnownAlbum_ReturnsOwnerNotFoundOrThePictureOfTheAlbum()
    {
        CoverCandidateRow own = TrackCover(_trackId);
        CoverCandidateRow embedded = TrackCover(_trackId) with { Source = CoverSource.Embedded };
        CoverCandidateRow album = AlbumCover();
        _covers.GetAlbumCandidatesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<CoverCandidateRow>?)null);
        _covers.GetAlbumCandidatesAsync(_albumId, Arg.Any<CancellationToken>()).Returns([own, embedded, album]);

        CoverCandidates missing = await _service.GetAlbumCandidatesAsync(Guid.NewGuid());
        CoverCandidates known = await _service.GetAlbumCandidatesAsync(_albumId);

        missing.OwnerExists.Should().BeFalse();
        known.Ordered.Should().Equal(album);
    }

    [Test]
    public async Task GetAlbumCandidatesAsync_OnlyEmbeddedPicturesOfItsSongs_ShowsNoPicture()
    {
        CoverCandidateRow embedded = TrackCover(_trackId) with { Source = CoverSource.Embedded };
        _covers.GetAlbumCandidatesAsync(_albumId, Arg.Any<CancellationToken>()).Returns([embedded]);

        CoverCandidates candidates = await _service.GetAlbumCandidatesAsync(_albumId);

        candidates.OwnerExists.Should().BeTrue();
        candidates.Ordered.Should().BeEmpty();
    }

    [Test]
    public async Task EnumerateShownCoversAsync_AlbumWithoutPicture_ListsTheOwnCoversOfItsSongs()
    {
        CoverCandidateRow own = TrackCover(_trackId);
        _covers.ListAlbumIdsWithCoversAsync(Arg.Any<CancellationToken>()).Returns([_albumId]);
        _covers.GetAlbumBatchCandidatesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([own]);

        List<IReadOnlyList<CoverCandidateRow>> lists = [];
        await foreach (IReadOnlyList<CoverCandidateRow> list in _service.EnumerateShownCoversAsync())
        {
            lists.Add(list);
        }

        lists.Select(CoverChoices.KeyOf).Should().Equal(CoverChoices.KeyOf([own]));
    }

    [Test]
    public async Task EnumerateShownCoversAsync_AlbumsAndLooseTracks_ListsEveryDistinctListOnce()
    {
        var otherAlbumId = Guid.NewGuid();
        var looseId = Guid.NewGuid();
        CoverCandidateRow album = AlbumCover();
        CoverCandidateRow own = TrackCover(_trackId);
        CoverCandidateRow otherAlbum = AlbumCover() with { AlbumId = otherAlbumId };
        CoverCandidateRow loose = TrackCover(looseId) with { TrackAlbumId = null };
        _covers.ListAlbumIdsWithCoversAsync(Arg.Any<CancellationToken>()).Returns([_albumId, otherAlbumId]);
        _covers.GetAlbumBatchCandidatesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([own, otherAlbum, album]);
        _covers.ListLooseTrackIdsWithCoversAsync(Arg.Any<CancellationToken>()).Returns([looseId]);
        _covers.GetTrackBatchCandidatesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([loose]);

        List<IReadOnlyList<CoverCandidateRow>> lists = [];
        await foreach (IReadOnlyList<CoverCandidateRow> list in _service.EnumerateShownCoversAsync())
        {
            lists.Add(list);
        }

        // The song of the album with a picture shows the picture of the album, so its own cover is not prepared.
        lists.Select(CoverChoices.KeyOf).Should().OnlyHaveUniqueItems();
        lists.Should().ContainEquivalentOf(new[] { album }, options => options.WithStrictOrdering());
        lists.Should().ContainEquivalentOf(new[] { otherAlbum }, options => options.WithStrictOrdering());
        lists.Should().ContainEquivalentOf(new[] { loose }, options => options.WithStrictOrdering());
        lists.Should().HaveCount(3);
    }

    [Test]
    public async Task EnumerateShownCoversAsync_ManyAlbums_ReadsThemInBatches()
    {
        Guid[] albumIds = [.. Enumerable.Range(0, CoverService.AlbumBatchSize + 1).Select(_ => Guid.NewGuid())];
        _covers.ListAlbumIdsWithCoversAsync(Arg.Any<CancellationToken>()).Returns(albumIds);
        _covers.GetAlbumBatchCandidatesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([]);

        await foreach (IReadOnlyList<CoverCandidateRow> _ in _service.EnumerateShownCoversAsync())
        {
        }

        await _covers.Received(1).GetAlbumBatchCandidatesAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == CoverService.AlbumBatchSize),
            Arg.Any<CancellationToken>());
        await _covers.Received(1).GetAlbumBatchCandidatesAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1),
            Arg.Any<CancellationToken>());
    }

    private CoverCandidateRow AlbumCover()
    {
        return new CoverCandidateRow(
            Guid.NewGuid(),
            Guid.NewGuid(),
            _albumId,
            null,
            null,
            null,
            null,
            null,
            true,
            CoverSource.File,
            MediaSource.DefaultId,
            "Album/cover.jpg",
            "image/jpeg",
            100,
            DateTimeOffset.UnixEpoch);
    }

    private CoverCandidateRow TrackCover(Guid trackId)
    {
        return new CoverCandidateRow(
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            trackId,
            _albumId,
            1,
            1,
            "Song",
            true,
            CoverSource.File,
            MediaSource.DefaultId,
            "Album/Song.jpg",
            "image/jpeg",
            100,
            DateTimeOffset.UnixEpoch);
    }
}
