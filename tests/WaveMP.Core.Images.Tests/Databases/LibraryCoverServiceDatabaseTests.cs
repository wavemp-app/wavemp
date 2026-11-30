using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WaveMP.Core.Images.Covers;
using WaveMP.Core.Library.Covers;

namespace WaveMP.Core.Images.Tests.Databases;

/// <summary>
/// Sets covers in a scanned library: they are written anew next to the media files, the library shows them at once
/// and the next scan keeps them where they belong.
/// </summary>
[TestFixture]
[Category("Media")]
public sealed class LibraryCoverServiceDatabaseTests : LibraryImageDatabaseTestBase
{
    protected override string DatabaseName => "wavemp_tests_images_covers";

    [Test]
    public async Task Covers_of_two_albums_in_one_folder_and_of_a_song_stay_apart()
    {
        await AudioAsync("Shared/Best Of.mp3", "Best Of", "Band X", "Best Of");
        await AudioAsync("Shared/02 Other.mp3", "Other", "Band Y", "Greatest Hits");
        await ScanAsync();
        Guid best = await AlbumIdAsync("Best Of");
        Guid great = await AlbumIdAsync("Greatest Hits");
        Guid song = await TrackIdAsync("Best Of");

        LibraryCoverSaveResult bestResult = await UploadAsync(
            LibraryCoverOwner.Album(best),
            await NewPictureAsync("best.png", 300, 200));
        LibraryCoverSaveResult greatResult = await UploadAsync(
            LibraryCoverOwner.Album(great),
            await NewPictureAsync("great.png", 200, 300));
        LibraryCoverSaveResult songResult = await UploadAsync(
            LibraryCoverOwner.Track(song),
            await NewPictureAsync("song.png", 250, 250));

        bestResult.Storage.Should().Be(LibraryImageStorage.MediaFolder);
        greatResult.Storage.Should().Be(LibraryImageStorage.MediaFolder);
        songResult.Storage.Should().Be(LibraryImageStorage.MediaFolder);
        byte[] bestFile = File.ReadAllBytes(Media.Combine("Shared/Best Of.album.jpg"));
        byte[] greatFile = File.ReadAllBytes(Media.Combine("Shared/Greatest Hits.album.jpg"));
        byte[] songFile = File.ReadAllBytes(Media.Combine("Shared/Best Of.jpg"));
        ImageFormats.Detect(bestFile).Should().Be(ImageFormats.Jpeg);
        File.Exists(Media.Combine("Shared/cover.jpg")).Should().BeFalse();

        await ScanAsync();

        (await ShownAlbumCoverAsync(best)).Should().Equal(bestFile);
        (await ShownAlbumCoverAsync(great)).Should().Equal(greatFile);
        (await ShownTrackCoverAsync(song)).Should().Equal(songFile);
        (await StoredCoverCountAsync()).Should().Be(0);
    }

    [Test]
    public async Task A_new_cover_replaces_the_cover_of_the_data_folder_and_the_picture_of_the_folder()
    {
        await AudioAsync("Band/Album/01 One.mp3", "One", "Band", "Album");
        byte[] old = await PictureAsync("Band/Album/cover.png", 90, 90);
        await ScanAsync();
        Guid album = await AlbumIdAsync("Album");
        await StoreCoverAsync(album, null, await NewPictureAsync("online.jpg", 95, 95));

        LibraryCoverSaveResult result = await UploadAsync(
            LibraryCoverOwner.Album(album),
            await NewPictureAsync("new.png", 140, 140));

        result.Storage.Should().Be(LibraryImageStorage.MediaFolder);
        byte[] written = File.ReadAllBytes(Media.Combine("Band/Album/cover.jpg"));
        File.Exists(Media.Combine("Band/Album/cover.png")).Should().BeFalse();
        Directory.EnumerateFiles(Data.Combine("library-images/replaced"), "*", SearchOption.AllDirectories)
            .Select(File.ReadAllBytes)
            .Should().ContainSingle().Which.Should().Equal(old);
        (await StoredCoverCountAsync()).Should().Be(0);
        DataCoverFiles().Should().BeEmpty();
        (await ShownAlbumCoverAsync(album)).Should().Equal(written);
    }

    [Test]
    public async Task Without_a_folder_the_cover_is_kept_in_the_data_folder_and_shown()
    {
        await AudioAsync("Band/Album/01 One.mp3", "One", "Band", "Album");
        await ScanAsync();
        Guid album = await AlbumIdAsync("Album");
        Directory.Delete(Media.Combine("Band/Album"), recursive: true);

        LibraryCoverSaveResult result = await UploadAsync(
            LibraryCoverOwner.Album(album),
            await NewPictureAsync("new.png", 140, 140));

        result.Storage.Should().Be(LibraryImageStorage.DataFolder);
        (await StoredCoverCountAsync()).Should().Be(1);
        byte[] stored = File.ReadAllBytes(Data.Combine("online-covers/" + DataCoverFiles().Single()));
        ImageFormats.Detect(stored).Should().Be(ImageFormats.Jpeg);
        (await ShownAlbumCoverAsync(album)).Should().Equal(stored);
    }

    private Task<LibraryCoverSaveResult> UploadAsync(LibraryCoverOwner owner, byte[] picture)
    {
        return InScopeAsync(services =>
            services.GetRequiredService<ILibraryCoverService>().UploadAsync(owner, picture));
    }
}
