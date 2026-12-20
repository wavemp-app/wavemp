using AwesomeAssertions;
using WaveMP.Core.Library.Covers;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;

namespace WaveMP.Core.Library.Tests.Covers;

[TestFixture]
public class CoverChoicesTests
{
    private static readonly Guid _albumId = Guid.NewGuid();
    private static readonly Guid _firstTrackId = Guid.NewGuid();
    private static readonly Guid _secondTrackId = Guid.NewGuid();

    private static readonly CoverCandidateRow _album = Cover(albumId: _albumId);
    private static readonly CoverCandidateRow _first = Cover(trackId: _firstTrackId, number: 1);
    private static readonly CoverCandidateRow _second = Cover(trackId: _secondTrackId, number: 2);

    [Test]
    public void ForAlbum_AlbumWithPicture_ListsOnlyThePictureOfTheAlbum()
    {
        IReadOnlyList<IReadOnlyList<CoverCandidateRow>> lists = CoverChoices.ForAlbum([_second, _album, _first]);

        // Every song of the album shows the picture of the album, the same list as the album.
        lists.Select(CoverChoices.KeyOf).Should().Equal(CoverChoices.KeyOf([_album]));
    }

    [Test]
    public void ForAlbum_AlbumWithoutPicture_ListsTheOwnCoverOfEverySong()
    {
        CoverCandidateRow embedded = _second with { CoverId = Guid.NewGuid(), Source = CoverSource.Embedded };

        IReadOnlyList<IReadOnlyList<CoverCandidateRow>> lists = CoverChoices.ForAlbum([embedded, _second, _first]);

        lists.Select(CoverChoices.KeyOf).Should().BeEquivalentTo(
        [
            CoverChoices.KeyOf([_first]),
            CoverChoices.KeyOf([_second, embedded]),
        ]);
    }

    [Test]
    public void ForAlbum_WithoutCovers_ListsNothing()
    {
        CoverChoices.ForAlbum([]).Should().BeEmpty();
    }

    [Test]
    public void ForTrack_AlbumWithPicture_ShowsThePictureOfTheAlbum()
    {
        CoverChoices.ForTrack(_firstTrackId, [_second, _album, _first]).Should().Equal(_album);
    }

    [Test]
    public void ForTrack_LooseTrack_ListsItsCovers()
    {
        CoverCandidateRow embedded = _first with
        {
            CoverId = Guid.NewGuid(),
            Source = CoverSource.Embedded,
            IsPrimary = false,
        };

        CoverChoices.ForTrack(_firstTrackId, [embedded, _first]).Should().Equal(_first, embedded);
    }

    [Test]
    public void KeyOf_SamePicturesOfOtherCovers_IsTheSame()
    {
        CoverCandidateRow sameFile = _album with { CoverId = Guid.NewGuid(), AlbumId = Guid.NewGuid() };
        CoverCandidateRow embedded = _album with { Source = CoverSource.Embedded };

        CoverChoices.KeyOf([_album, _first]).Should().Be(CoverChoices.KeyOf([sameFile, _first]));
        CoverChoices.KeyOf([_album]).Should().NotBe(CoverChoices.KeyOf([embedded]));
        CoverChoices.KeyOf([_album, _first]).Should().NotBe(CoverChoices.KeyOf([_first, _album]));
    }

    private static CoverCandidateRow Cover(Guid? albumId = null, Guid? trackId = null, int? number = null)
    {
        return new CoverCandidateRow(
            Guid.NewGuid(),
            Guid.NewGuid(),
            albumId,
            trackId,
            trackId is null ? null : _albumId,
            trackId is null ? null : 1,
            number,
            trackId is null ? null : $"Track {number}",
            true,
            CoverSource.File,
            MediaSource.DefaultId,
            "Album/picture.jpg",
            "image/jpeg",
            100,
            DateTimeOffset.UnixEpoch);
    }
}
