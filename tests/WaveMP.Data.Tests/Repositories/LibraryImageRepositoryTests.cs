using AwesomeAssertions;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Repositories;

/// <summary>
/// The picture files of the library and what they are linked to, for the list of pictures that count.
/// </summary>
[TestFixture]
[Category("Integration")]
public class LibraryImageRepositoryTests : LibraryDatabaseTests
{
    protected override string DatabaseName => "wavemp_tests_data_library_images";

    [Test]
    public async Task ListPictureFilesAndLinksAsync_Library_NameEveryPictureFileAndItsOwners()
    {
        LibrarySeed seed = new();
        Artist band = seed.Artist("Band");
        Album album = seed.Album("Record", band);
        Track song = seed.Track("Song", band, album, 1);
        MediaFile audio = seed.File("Band/Record/Song.mp3", MediaFileKind.Audio, song, hasEmbeddedPicture: true);
        MediaFile cover = seed.File("Band/Record/cover.jpg", MediaFileKind.Image, size: 1234);
        MediaFile songPicture = seed.File("Band/Record/Song.jpg", MediaFileKind.Image, song, isPrimary: false);
        MediaFile artistPicture = seed.File("Band/artist.jpg", MediaFileKind.Image);
        MediaFile unused = seed.File("Band/Record/folder.jpg", MediaFileKind.Image);
        seed.AlbumCover(album, cover);
        seed.TrackCover(song, songPicture);
        seed.TrackCover(song, audio, CoverSource.Embedded, isPrimary: false);
        band.LocalPictureFileId = artistPicture.Id;
        await SaveAsync(seed);
        LibraryImageRepository repository = new(CreateDbContext());

        IReadOnlyList<PictureFileRow> files = await repository.ListPictureFilesAsync();
        IReadOnlyList<PictureLinkRow> links = await repository.ListPictureLinksAsync();

        files.Select(file => file.RelativePath).Should().BeEquivalentTo(
            "Band/artist.jpg",
            "Band/Record/Song.jpg",
            "Band/Record/cover.jpg",
            "Band/Record/folder.jpg");
        files.Single(file => file.MediaFileId == cover.Id).Should().Be(new PictureFileRow(
            cover.Id,
            MediaSource.DefaultId,
            "Band/Record/cover.jpg",
            1234,
            LibrarySeed.DefaultTime));
        // Embedded pictures are no picture files.
        links.Should().BeEquivalentTo([
            new PictureLinkRow(cover.Id, album.Id, null, null, true),
            new PictureLinkRow(songPicture.Id, null, song.Id, null, true),
            new PictureLinkRow(artistPicture.Id, null, null, band.Id, true),
        ]);
        links.Should().NotContain(link => link.MediaFileId == unused.Id);
    }
}
