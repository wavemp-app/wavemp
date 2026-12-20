using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Images.Usages;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Images.Tests.Usages;

[TestFixture]
public class PictureUsageServiceTests
{
    private static readonly Guid _source = Guid.NewGuid();
    private static readonly Guid _album = Guid.NewGuid();
    private static readonly Guid _track = Guid.NewGuid();
    private static readonly Guid _artist = Guid.NewGuid();

    [Test]
    public void Split_PicturesOfEveryOwner_CountsOnePerOwnerAndListsTheRestAsUnused()
    {
        PictureFileRow cover = File("Band/Record/cover.jpg");
        PictureFileRow folder = File("Band/Record/folder.jpg");
        PictureFileRow songJpg = File("Band/Record/Song.jpg");
        PictureFileRow songPng = File("Band/Record/Song.png");
        PictureFileRow artist = File("Band/artist.jpg");
        PictureFileRow photo = File("Band/photo.jpg");

        PictureFileUsage usage = PictureUsageService.Split(
            [cover, folder, songJpg, songPng, artist, photo],
            [
                new PictureLinkRow(cover.MediaFileId, _album, null, null, true),
                new PictureLinkRow(songPng.MediaFileId, null, _track, null, true),
                new PictureLinkRow(songJpg.MediaFileId, null, _track, null, false),
                new PictureLinkRow(artist.MediaFileId, null, null, _artist, true),
            ]);

        usage.Used.Should().BeEquivalentTo([
            new UsedPictureFile(cover.MediaFileId, _source, cover.RelativePath, PictureUse.Album, _album),
            new UsedPictureFile(songPng.MediaFileId, _source, songPng.RelativePath, PictureUse.Song, _track),
            new UsedPictureFile(artist.MediaFileId, _source, artist.RelativePath, PictureUse.Artist, _artist),
        ]);
        usage.Unused.Select(file => file.RelativePath)
            .Should().Equal("Band/Record/folder.jpg", "Band/Record/Song.jpg", "Band/photo.jpg");
        usage.Unused[0].Should().Be(new UnusedPictureFile(
            folder.MediaFileId,
            _source,
            folder.RelativePath,
            folder.Size,
            folder.ModifiedAt));
    }

    [Test]
    public void Split_OwnerWithoutPrimaryPicture_CountsTheFirstByPath()
    {
        PictureFileRow b = File("Band/Record/b.album.jpg");
        PictureFileRow a = File("Band/Record/a.album.jpg");

        PictureFileUsage usage = PictureUsageService.Split(
            [b, a],
            [
                new PictureLinkRow(b.MediaFileId, _album, null, null, false),
                new PictureLinkRow(a.MediaFileId, _album, null, null, false),
            ]);

        usage.Used.Should().ContainSingle().Which.MediaFileId.Should().Be(a.MediaFileId);
        usage.Unused.Should().ContainSingle().Which.MediaFileId.Should().Be(b.MediaFileId);
    }

    [Test]
    public void Split_FileOfSeveralOwners_CountsOnceForTheAlbum()
    {
        PictureFileRow shared = File("Band/Record/cover.jpg");

        PictureFileUsage usage = PictureUsageService.Split(
            [shared],
            [
                new PictureLinkRow(shared.MediaFileId, null, _track, null, true),
                new PictureLinkRow(shared.MediaFileId, _album, null, null, true),
            ]);

        usage.Used.Should().ContainSingle().Which.Use.Should().Be(PictureUse.Album);
        usage.Unused.Should().BeEmpty();
    }

    [Test]
    public async Task GetAsync_Library_ReadsTheFilesAndTheirLinks()
    {
        PictureFileRow cover = File("Record/cover.jpg");
        PictureFileRow loose = File("Record/old.jpg");
        ILibraryImageRepository images = Substitute.For<ILibraryImageRepository>();
        images.ListPictureFilesAsync(Arg.Any<CancellationToken>()).Returns([cover, loose]);
        images.ListPictureLinksAsync(Arg.Any<CancellationToken>())
            .Returns([new PictureLinkRow(cover.MediaFileId, _album, null, null, true)]);

        PictureFileUsage usage = await new PictureUsageService(images).GetAsync();

        usage.Used.Select(file => file.MediaFileId).Should().Equal(cover.MediaFileId);
        usage.Unused.Select(file => file.MediaFileId).Should().Equal(loose.MediaFileId);
    }

    private static PictureFileRow File(string path)
    {
        return new PictureFileRow(Guid.NewGuid(), _source, path, path.Length, DateTimeOffset.UnixEpoch);
    }
}
