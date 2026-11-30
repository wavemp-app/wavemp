using AwesomeAssertions;
using WaveMP.Core.Images.Placements;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Images.Tests.Placements;

[TestFixture]
public class LibraryImagePlacesTests
{
    private static readonly Guid _source = Guid.NewGuid();
    private static readonly Guid _album = Guid.NewGuid();

    [Test]
    public void AlbumFolderOf_DiscFolders_CountForTheFolderAboveThem()
    {
        (Guid, string)? folder = LibraryImagePlaces.AlbumFolderOf(
        [
            new LibraryImageFolderRow(_source, "Band/Album/CD1", 5),
            new LibraryImageFolderRow(_source, "Band/Album/CD2", 4),
            new LibraryImageFolderRow(_source, "Band/Singles", 6),
        ]);

        folder.Should().Be((_source, "Band/Album"));
    }

    [Test]
    public void AlbumFolderOf_Tie_TakesTheFirstPath()
    {
        LibraryImagePlaces.AlbumFolderOf(
            [new LibraryImageFolderRow(_source, "B", 2), new LibraryImageFolderRow(_source, "A", 2)])
            .Should().Be((_source, "A"));
        LibraryImagePlaces.AlbumFolderOf([]).Should().BeNull();
    }

    [Test]
    public void AlbumCoverNamesOf_OwnFolder_IsTheCoverNameThenTheNameAfterTheAlbum()
    {
        IReadOnlyList<string> names = LibraryImagePlaces.AlbumCoverNamesOf(
            _album,
            "Reise, Reise",
            (_source, "Band/Reise"),
            [new AlbumFolder(_album, _source, "Band/Reise", "Reise, Reise")],
            "cover");

        names.Should().Equal("cover", "Reise, Reise.album");
    }

    [Test]
    public void AlbumCoverNamesOf_TwoAlbumsInOneFolder_AreNamedAfterTheAlbum()
    {
        var other = Guid.NewGuid();
        AlbumFolder[] albums =
        [
            new(_album, _source, "Shared Hits", "Best Of"),
            new(other, _source, "Shared Hits", "Greatest Hits"),
        ];

        LibraryImagePlaces.AlbumCoverNamesOf(_album, "Best Of", (_source, "Shared Hits"), albums, "cover")
            .Should().Equal("Best Of.album");
        LibraryImagePlaces.AlbumCoverNamesOf(other, "Greatest Hits", (_source, "Shared Hits"), albums, "cover")
            .Should().Equal("Greatest Hits.album");
    }

    [Test]
    public void AlbumCoverNamesOf_AlbumBelowInADiscFolder_SharesTheFolder()
    {
        var other = Guid.NewGuid();

        LibraryImagePlaces.AlbumCoverNamesOf(
                _album,
                "Live",
                (_source, "Band"),
                [new AlbumFolder(_album, _source, "Band", "Live"), new AlbumFolder(other, _source, "Band/CD1", "X")],
                "cover")
            .Should().Equal("Live.album");
    }

    [Test]
    public void AlbumCoverNamesOf_AlbumInASubfolder_DoesNotShareTheFolder()
    {
        LibraryImagePlaces.AlbumCoverNamesOf(
                _album,
                "Live",
                (_source, "Band"),
                [new AlbumFolder(Guid.NewGuid(), _source, "Band/Other Album", "Other")],
                "cover")
            .Should().Equal("cover", "Live.album");
    }

    [Test]
    public void AlbumCoverNamesOf_OtherAlbumWithTheSameKey_HasNoUnambiguousName()
    {
        // "Best Of" and "Best-Of" have the same key: a picture named after one would be the cover of both.
        LibraryImagePlaces.AlbumCoverNamesOf(
                _album,
                "Best Of",
                (_source, "Shared"),
                [new AlbumFolder(_album, _source, "Shared", "Best Of"),
                    new AlbumFolder(Guid.NewGuid(), _source, "Shared", "Best-Of")],
                "cover")
            .Should().BeEmpty();
    }

    [TestCase("Reise, Reise", "Reise, Reise.album")]
    [TestCase("AC/DC: Live?", "AC_DC_ Live_.album")]
    [TestCase("  ...Dots... ", "Dots.album")]
    [TestCase("CON", "CON_.album")]
    [TestCase("Ärger über Öl", "Ärger über Öl.album")]
    public void AlbumFileNameOf_Title_IsASafeFileName(string title, string expected)
    {
        LibraryImagePlaces.AlbumFileNameOf(title).Should().Be(expected);
    }

    [TestCase("")]
    [TestCase("...")]
    [TestCase("???")]
    public void AlbumFileNameOf_NothingLeft_IsNull(string title)
    {
        LibraryImagePlaces.AlbumFileNameOf(title).Should().BeNull();
    }

    [Test]
    public void AlbumFileNameOf_LongTitle_IsCut()
    {
        LibraryImagePlaces.AlbumFileNameOf(new string('a', 300))
            .Should().Be(new string('a', LibraryImagePlaces.MaxTitleLength) + ".album");
    }

    [Test]
    public void ArtistFolderOf_OneFolder_IsIt()
    {
        var artist = Guid.NewGuid();

        LibraryImagePlaces.ArtistFolderOf(
            [
                new ArtistFolder(artist, "Band", _source, "Band/Album A"),
                new ArtistFolder(artist, "Band", _source, "Band/Album B"),
            ])
            .Should().Be((_source, "Band"));
    }

    [Test]
    public void ArtistFolderOf_NoFolderOfItsOwn_IsNull()
    {
        var artist = Guid.NewGuid();

        LibraryImagePlaces.ArtistFolderOf(
                [
                    new ArtistFolder(artist, "Band", _source, "Mixed"),
                    new ArtistFolder(artist, "Band", _source, "Other"),
                ])
            .Should().BeNull();
    }
}
