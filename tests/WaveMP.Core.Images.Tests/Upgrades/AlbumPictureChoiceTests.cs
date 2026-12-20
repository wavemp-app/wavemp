using AwesomeAssertions;
using WaveMP.Core.Images.Upgrades;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;

namespace WaveMP.Core.Images.Tests.Upgrades;

[TestFixture]
public class AlbumPictureChoiceTests
{
    private static readonly Guid _album = Guid.NewGuid();
    private static readonly Guid _otherAlbum = Guid.NewGuid();

    [TestCase("Band/Record/cover.jpg")]
    [TestCase("Band/Record/COVER.png")]
    [TestCase("Band/Shared/Record.album.jpg")]
    public void Choose_AlbumWithAPictureOfAFixedName_KeepsIt(string path)
    {
        CoverCandidateRow[] candidates = [AlbumFile(path, isPrimary: false), AlbumFile("Band/Record/folder.jpg")];

        AlbumPictureChoice.Choose(_album, candidates).Should().BeNull();
    }

    [Test]
    public void Choose_AlbumWithAPictureInTheDataFolder_KeepsIt()
    {
        CoverCandidateRow[] candidates =
        [
            AlbumFile("online.jpg") with { Source = CoverSource.Online },
            AlbumFile("Band/Record/folder.jpg"),
        ];

        AlbumPictureChoice.Choose(_album, candidates).Should().BeNull();
    }

    [Test]
    public void Choose_PicturesOfEarlierNames_TakesThePictureTheEarlierRulesShowed()
    {
        CoverCandidateRow folder = AlbumFile("Band/Record/folder.jpg", isPrimary: false);
        CoverCandidateRow front = AlbumFile("Band/Record/front.png");
        CoverCandidateRow embedded = Embedded(1, 1);

        AlbumPictureChoice.Choose(_album, [folder, embedded, front]).Should().Be(front);
    }

    [Test]
    public void Choose_OnlyPicturesEmbeddedInTheSongs_TakesTheOneOfTheFirstSong()
    {
        CoverCandidateRow secondDisc = Embedded(2, 1);
        CoverCandidateRow third = Embedded(1, 3);
        CoverCandidateRow first = Embedded(1, 1);
        CoverCandidateRow unnumbered = Embedded(null, null);

        AlbumPictureChoice.Choose(_album, [unnumbered, secondDisc, third, first]).Should().Be(first);
    }

    [Test]
    public void Choose_OnlyPicturesOfSongsOrOtherAlbums_LeavesThePlaceholder()
    {
        // A picture with the name of a song stays the picture of the song.
        CoverCandidateRow songFile = Embedded(1, 1) with
        {
            Source = CoverSource.File,
            RelativePath = "Band/Record/01 Song.jpg",
        };
        CoverCandidateRow other = AlbumFile("Band/Other/folder.jpg") with { AlbumId = _otherAlbum };

        AlbumPictureChoice.Choose(_album, [songFile, other]).Should().BeNull();
        AlbumPictureChoice.Choose(_album, []).Should().BeNull();
    }

    [TestCase("Band/Record/cover.jpg", true)]
    [TestCase("cover.webp", true)]
    [TestCase("Band/Shared/Best Of.album.png", true)]
    [TestCase("Band/Record/folder.jpg", false)]
    [TestCase("Band/Record/front.jpg", false)]
    [TestCase("Band/Record/covers.jpg", false)]
    [TestCase("Band/Record/.album.jpg", false)]
    public void HasFixedName_Path_IsCoverOrTheNameAfterTheAlbum(string path, bool expected)
    {
        AlbumPictureChoice.HasFixedName(path).Should().Be(expected);
    }

    private static CoverCandidateRow AlbumFile(string path, bool isPrimary = true)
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
            isPrimary,
            CoverSource.File,
            Guid.NewGuid(),
            path,
            "image/jpeg",
            1000,
            DateTimeOffset.UnixEpoch);
    }

    private static CoverCandidateRow Embedded(int? disc, int? track)
    {
        return new CoverCandidateRow(
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            Guid.NewGuid(),
            _album,
            disc,
            track,
            $"Song {disc}-{track}",
            true,
            CoverSource.Embedded,
            Guid.NewGuid(),
            $"Band/Record/{disc}-{track}.mp3",
            "image/jpeg",
            5000,
            DateTimeOffset.UnixEpoch);
    }
}
