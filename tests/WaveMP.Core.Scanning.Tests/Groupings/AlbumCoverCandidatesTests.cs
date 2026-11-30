using AwesomeAssertions;
using WaveMP.Core.Scanning.Groupings;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Scanning.Tests.Groupings;

[TestFixture]
public class AlbumCoverCandidatesTests
{
    private static readonly Guid _source = Guid.NewGuid();
    private static readonly string[] _coverNames = ["cover", "folder"];

    [Test]
    public void Select_PictureNamedAfterTheAlbum_BelongsOnlyToItAndComesFirst()
    {
        var best = Guid.NewGuid();
        var great = Guid.NewGuid();
        AlbumCoverImage named = Image("Shared/Best Of.album.jpg");
        AlbumCoverImage cover = Image("Shared/cover.jpg");

        IReadOnlyDictionary<Guid, IReadOnlyList<AlbumCoverImage>> covers = AlbumCoverCandidates.Select(
            [
                new AlbumFolder(best, _source, "Shared", "Best-Of"),
                new AlbumFolder(great, _source, "Shared", "Greatest Hits"),
            ],
            [cover, named, Image("Shared/Best Of.jpg")],
            _coverNames);

        covers[best].Should().Equal(named, cover);
        covers[great].Should().Equal(cover);
    }

    [Test]
    public void Select_PictureNamedAfterTheAlbumAboveADiscFolder_Counts()
    {
        var album = Guid.NewGuid();
        AlbumCoverImage named = Image("Band/Live/Live.album.png");

        AlbumCoverCandidates.Select(
                [new AlbumFolder(album, _source, "Band/Live/CD1", "Live")],
                [named],
                _coverNames)[album]
            .Should().Equal(named);
    }

    [TestCase("REISE, REISE.ALBUM", "reisereise")]
    [TestCase("COVER", null)]
    [TestCase(".ALBUM", null)]
    [TestCase("ALBUM", null)]
    public void AlbumKeyOf_NormalizedBaseName_IsTheKeyOfTheAlbum(string baseName, string? expected)
    {
        AlbumCoverCandidates.AlbumKeyOf(baseName).Should().Be(expected);
    }

    private static AlbumCoverImage Image(string relativePath)
    {
        string directory = relativePath[..relativePath.LastIndexOf('/')];
        string fileName = relativePath[(relativePath.LastIndexOf('/') + 1)..];
        string baseName = fileName[..fileName.LastIndexOf('.')];
        return new AlbumCoverImage(
            Guid.NewGuid(),
            _source,
            relativePath,
            directory,
            FileGrouper.NormalizeBaseName(baseName),
            fileName[(fileName.LastIndexOf('.') + 1)..],
            1000,
            100,
            100);
    }
}
