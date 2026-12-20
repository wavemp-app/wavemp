using AwesomeAssertions;
using WaveMP.Core.Library.Covers;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;

namespace WaveMP.Core.Library.Tests.Covers;

[TestFixture]
public class CoverResolverTests
{
    private static readonly Guid _albumId = Guid.NewGuid();
    private static readonly Guid _trackId = Guid.NewGuid();
    private static readonly Guid _firstTrackId = Guid.NewGuid();
    private static readonly Guid _secondTrackId = Guid.NewGuid();

    private static readonly CoverCandidateRow _album = AlbumCover("album");
    private static readonly CoverCandidateRow _own = TrackCover("own", _trackId, 1, 5) with
    {
        Source = CoverSource.Embedded,
    };
    private static readonly CoverCandidateRow _ownFile = TrackCover("own-file", _trackId, 1, 5);
    private static readonly CoverCandidateRow _secondTrack = TrackCover("second", _secondTrackId, 2, 1);
    private static readonly CoverCandidateRow _firstTrack = TrackCover("first", _firstTrackId, 1, 1);

    [Test]
    public void OrderForTrack_AlbumWithPicture_ShowsThePictureOfTheAlbumOnly()
    {
        IReadOnlyList<CoverCandidateRow> ordered = CoverResolver.OrderForTrack(
            _trackId,
            [_secondTrack, _album, _firstTrack, _ownFile, _own]);

        ordered.Should().Equal(_album);
    }

    [Test]
    public void OrderForTrack_AlbumWithoutPicture_ShowsTheOwnPictureFileBeforeTheEmbeddedPicture()
    {
        IReadOnlyList<CoverCandidateRow> ordered = CoverResolver.OrderForTrack(
            _trackId,
            [_own, _firstTrack, _ownFile]);

        ordered.Should().Equal(_ownFile, _own);
    }

    [Test]
    public void OrderForTrack_AlbumWithoutPictureAndOnlyAnEmbeddedPicture_ShowsTheEmbeddedPicture()
    {
        IReadOnlyList<CoverCandidateRow> ordered = CoverResolver.OrderForTrack(_trackId, [_own, _secondTrack]);

        ordered.Should().Equal(_own);
    }

    [Test]
    public void OrderForTrack_OnlyPicturesOfOtherTracks_ShowsNoCover()
    {
        CoverCandidateRow otherEmbedded = _firstTrack with { Source = CoverSource.Embedded };

        IReadOnlyList<CoverCandidateRow> ordered = CoverResolver.OrderForTrack(
            _trackId,
            [_firstTrack, _secondTrack, otherEmbedded]);

        ordered.Should().BeEmpty();
    }

    [Test]
    public void OrderForTrack_NoPictureAtAll_ShowsNoCover()
    {
        CoverResolver.OrderForTrack(_trackId, []).Should().BeEmpty();
    }

    [Test]
    public void OrderForTrack_SeveralOwnCovers_PutsThePrimaryFirst()
    {
        CoverCandidateRow secondary = _ownFile with { CoverId = Guid.NewGuid(), IsPrimary = false };

        IReadOnlyList<CoverCandidateRow> ordered = CoverResolver.OrderForTrack(_trackId, [secondary, _ownFile]);

        ordered.Should().Equal(_ownFile, secondary);
    }

    [Test]
    public void OrderForTrack_OwnPictureInTheDataFolder_ComesBeforeTheOwnPictureFile()
    {
        CoverCandidateRow online = _ownFile with
        {
            CoverId = Guid.NewGuid(),
            Source = CoverSource.Online,
            SourceId = Guid.Empty,
        };

        IReadOnlyList<CoverCandidateRow> ordered = CoverResolver.OrderForTrack(_trackId, [_own, _ownFile, online]);

        ordered.Should().Equal(online, _ownFile, _own);
    }

    [Test]
    public void OrderForTrack_AlbumPictureInTheDataFolder_HidesTheOwnCover()
    {
        CoverCandidateRow onlineAlbum = _album with
        {
            CoverId = Guid.NewGuid(),
            Source = CoverSource.Online,
            SourceId = Guid.Empty,
        };

        IReadOnlyList<CoverCandidateRow> ordered = CoverResolver.OrderForTrack(_trackId, [_ownFile, onlineAlbum]);

        ordered.Should().Equal(onlineAlbum);
    }

    [Test]
    public void OrderOwn_ListsTheOwnCoversAlsoWhileTheAlbumHasAPicture()
    {
        IReadOnlyList<CoverCandidateRow> ordered =
            CoverResolver.OrderOwn(_trackId, [_album, _own, _ownFile, _firstTrack]);

        ordered.Should().Equal(_ownFile, _own);
    }

    [Test]
    public void OrderForAlbum_NeverShowsEmbeddedPicturesOrPicturesOfSongs()
    {
        CoverCandidateRow firstEmbedded = _firstTrack with { Source = CoverSource.Embedded };
        CoverCandidateRow onlineTrack = _ownFile with { Source = CoverSource.Online, SourceId = Guid.Empty };

        IReadOnlyList<CoverCandidateRow> ordered = CoverResolver.OrderForAlbum(
            [_ownFile, firstEmbedded, onlineTrack, _album]);

        ordered.Should().Equal(_album);
    }

    [Test]
    public void OrderForAlbum_OnlyPicturesOfSongs_ShowsNoCover()
    {
        CoverCandidateRow firstEmbedded = _firstTrack with { Source = CoverSource.Embedded };

        CoverResolver.OrderForAlbum([_ownFile, _firstTrack, firstEmbedded]).Should().BeEmpty();
    }

    [Test]
    public void OrderForAlbum_PictureInTheDataFolder_ComesFirst()
    {
        CoverCandidateRow online = _album with
        {
            CoverId = Guid.NewGuid(),
            Source = CoverSource.Online,
            SourceId = Guid.Empty,
        };

        IReadOnlyList<CoverCandidateRow> ordered = CoverResolver.OrderForAlbum([_own, _album, online]);

        ordered.Should().Equal(online, _album);
    }

    private static CoverCandidateRow AlbumCover(string name)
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
            $"Album/{name}.jpg",
            "image/jpeg",
            100,
            DateTimeOffset.UnixEpoch);
    }

    private static CoverCandidateRow TrackCover(string name, Guid trackId, int disc, int number)
    {
        return new CoverCandidateRow(
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            trackId,
            _albumId,
            disc,
            number,
            name,
            true,
            CoverSource.File,
            MediaSource.DefaultId,
            $"Album/{name}.jpg",
            "image/jpeg",
            100,
            DateTimeOffset.UnixEpoch);
    }
}
