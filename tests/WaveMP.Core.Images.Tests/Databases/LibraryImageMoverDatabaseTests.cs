using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WaveMP.Core.Images.Extensions;
using WaveMP.Core.Images.Moves;

namespace WaveMP.Core.Images.Tests.Databases;

/// <summary>
/// Moves covers of an earlier version from the data folder next to the media files of a scanned library. No picture
/// is lost, no file of the media folder is replaced, and every album and song shows the same picture as before.
/// </summary>
[TestFixture]
public sealed class LibraryImageMoverDatabaseTests : LibraryImageDatabaseTestBase
{
    protected override string DatabaseName => "wavemp_tests_images_mover";

    [Test]
    public async Task Covers_of_the_data_folder_move_next_to_the_media_files_and_keep_showing()
    {
        await AudioAsync("Band/Own/01 One.mp3", "One", "Band", "Own");
        await AudioAsync("Band/Taken/01 Two.mp3", "Two", "Band", "Taken");
        byte[] taken = await PictureAsync("Band/Taken/cover.png", 80, 80);
        await AudioAsync("Shared/01 Best.mp3", "Best", "Band X", "Best Of");
        await AudioAsync("Shared/02 Great.mp3", "Great", "Band Y", "Greatest Hits");
        await AudioAsync("Band/Reise/01 Reise, Reise.mp3", "Reise, Reise", "Band", "Reise, Reise");
        await AudioAsync("Band/Reise/Reise, Reise.mp3", "Reise Song", "Band", "Reise, Reise");
        await ScanAsync();
        Guid own = await AlbumIdAsync("Own");
        Guid takenAlbum = await AlbumIdAsync("Taken");
        Guid best = await AlbumIdAsync("Best Of");
        Guid great = await AlbumIdAsync("Greatest Hits");
        Guid reise = await AlbumIdAsync("Reise, Reise");
        Guid reiseSong = await TrackIdAsync("Reise Song");
        byte[] ownCover = await NewPictureAsync("own.jpg", 101, 101);
        byte[] takenCover = await NewPictureAsync("taken.jpg", 102, 102);
        byte[] bestCover = await NewPictureAsync("best.png", 103, 103);
        byte[] greatCover = await NewPictureAsync("great.jpg", 104, 104);
        byte[] reiseCover = await NewPictureAsync("reise.jpg", 105, 105);
        byte[] songCover = await NewPictureAsync("song.jpg", 106, 106);
        await StoreCoverAsync(own, null, ownCover);
        await StoreCoverAsync(takenAlbum, null, takenCover);
        await StoreCoverAsync(best, null, bestCover);
        await StoreCoverAsync(great, null, greatCover);
        await StoreCoverAsync(reise, null, reiseCover);
        await StoreCoverAsync(null, reiseSong, songCover);
        IReadOnlyDictionary<string, string> before = MediaSnapshot();

        LibraryImageMoveSummary summary = await MoveAsync();

        summary.Should().Be(new LibraryImageMoveSummary(6, 0));
        (await StoredCoverCountAsync()).Should().Be(0);
        DataCoverFiles().Should().BeEmpty();
        File.ReadAllBytes(Media.Combine("Band/Own/cover.jpg")).Should().Equal(ownCover);
        // cover.png is taken: the cover is named after the album and the picture of the folder stays as it was.
        File.ReadAllBytes(Media.Combine("Band/Taken/Taken.album.jpg")).Should().Equal(takenCover);
        File.ReadAllBytes(Media.Combine("Band/Taken/cover.png")).Should().Equal(taken);
        File.ReadAllBytes(Media.Combine("Shared/Best Of.album.png")).Should().Equal(bestCover);
        File.ReadAllBytes(Media.Combine("Shared/Greatest Hits.album.jpg")).Should().Equal(greatCover);
        File.ReadAllBytes(Media.Combine("Band/Reise/cover.jpg")).Should().Equal(reiseCover);
        File.ReadAllBytes(Media.Combine("Band/Reise/Reise, Reise.jpg")).Should().Equal(songCover);
        (await ShownAlbumCoverAsync(own)).Should().Equal(ownCover);
        (await ShownAlbumCoverAsync(takenAlbum)).Should().Equal(takenCover);
        (await ShownAlbumCoverAsync(best)).Should().Equal(bestCover);
        (await ShownAlbumCoverAsync(great)).Should().Equal(greatCover);
        (await ShownAlbumCoverAsync(reise)).Should().Equal(reiseCover);
        // The song shows the picture of its album and keeps its own one.
        (await ShownTrackCoverAsync(reiseSong)).Should().Equal(reiseCover);
        (await OwnTrackCoverAsync(reiseSong)).Should().Equal(songCover);
        IReadOnlyDictionary<string, string> after = MediaSnapshot();
        after.Where(entry => before.ContainsKey(entry.Key)).Should().BeEquivalentTo(before);
        after.Keys.Except(before.Keys).Should().BeEquivalentTo(
            "Band/Own/cover.jpg",
            "Band/Taken/Taken.album.jpg",
            "Shared/Best Of.album.png",
            "Shared/Greatest Hits.album.jpg",
            "Band/Reise/cover.jpg",
            "Band/Reise/Reise, Reise.jpg");

        // A second start finds nothing to do and changes nothing.
        (await MoveAsync()).Should().Be(LibraryImageMoveSummary.Empty);
        MediaSnapshot().Should().BeEquivalentTo(after);
    }

    [Test]
    public async Task A_cover_without_a_free_place_stays_in_the_data_folder()
    {
        await AudioAsync("Band/Album/Song.mp3", "Song", "Band", "Album");
        byte[] existingSong = await PictureAsync("Band/Album/Song.jpg", 90, 90);
        await AudioAsync("Same/01 A.mp3", "A", "X", "Best Of");
        await AudioAsync("Same/02 B.mp3", "B", "Y", "Best-Of");
        await ScanAsync();
        Guid song = await TrackIdAsync("Song");
        Guid bestOf = await AlbumIdAsync("Best Of");
        byte[] songCover = await NewPictureAsync("song.jpg", 107, 107);
        byte[] bestCover = await NewPictureAsync("best.jpg", 108, 108);
        await StoreCoverAsync(null, song, songCover);
        await StoreCoverAsync(bestOf, null, bestCover);
        IReadOnlyDictionary<string, string> before = MediaSnapshot();

        LibraryImageMoveSummary summary = await MoveAsync();

        summary.Should().Be(new LibraryImageMoveSummary(0, 2));
        MediaSnapshot().Should().BeEquivalentTo(before);
        File.ReadAllBytes(Media.Combine("Band/Album/Song.jpg")).Should().Equal(existingSong);
        (await StoredCoverCountAsync()).Should().Be(2);
        DataCoverFiles().Should().HaveCount(2);
        (await ShownTrackCoverAsync(song)).Should().Equal(songCover);
        (await ShownAlbumCoverAsync(bestOf)).Should().Equal(bestCover);
    }

    [Test]
    public async Task A_missing_folder_keeps_the_cover_in_the_data_folder()
    {
        await AudioAsync("Band/Album/01 One.mp3", "One", "Band", "Album");
        await ScanAsync();
        Guid album = await AlbumIdAsync("Album");
        byte[] cover = await NewPictureAsync("cover.jpg", 109, 109);
        await StoreCoverAsync(album, null, cover);
        Directory.Delete(Media.Combine("Band"), recursive: true);

        (await MoveAsync()).Should().Be(new LibraryImageMoveSummary(0, 1));

        (await StoredCoverCountAsync()).Should().Be(1);
        DataCoverFiles().Should().ContainSingle();
        Directory.Exists(Media.Combine("Band")).Should().BeFalse();
    }

    [Test]
    public async Task A_run_interrupted_after_writing_is_finished_without_a_second_copy()
    {
        await AudioAsync("Band/Album/01 One.mp3", "One", "Band", "Album");
        await ScanAsync();
        Guid album = await AlbumIdAsync("Album");
        byte[] cover = await NewPictureAsync("cover.jpg", 110, 110);
        await StoreCoverAsync(album, null, cover);
        // The run before wrote the picture and stopped before reading the folder and removing the copy.
        File.WriteAllBytes(Media.Combine("Band/Album/cover.jpg"), cover);
        File.WriteAllBytes(Media.Combine("Band/Album/.wavemp-0123456789abcdef.tmp"), cover[..10]);
        File.SetLastWriteTimeUtc(
            Media.Combine("Band/Album/.wavemp-0123456789abcdef.tmp"),
            DateTime.UtcNow.AddDays(-1));

        (await MoveAsync()).Should().Be(new LibraryImageMoveSummary(1, 0));

        Directory.EnumerateFiles(Media.Combine("Band/Album")).Select(Path.GetFileName)
            .Should().BeEquivalentTo("01 One.mp3", "cover.jpg");
        (await StoredCoverCountAsync()).Should().Be(0);
        DataCoverFiles().Should().BeEmpty();
        (await ShownAlbumCoverAsync(album)).Should().Equal(cover);
    }

    [Test]
    public async Task A_picture_missing_in_the_data_folder_keeps_its_row()
    {
        await AudioAsync("Band/Album/01 One.mp3", "One", "Band", "Album");
        await ScanAsync();
        Guid album = await AlbumIdAsync("Album");
        await StoreCoverAsync(album, null, await NewPictureAsync("cover.jpg", 111, 111));
        foreach (string file in Directory.EnumerateFiles(Data.Combine("online-covers")))
        {
            File.Delete(file);
        }

        (await MoveAsync()).Should().Be(new LibraryImageMoveSummary(0, 1));

        (await StoredCoverCountAsync()).Should().Be(1);
        File.Exists(Media.Combine("Band/Album/cover.jpg")).Should().BeFalse();
    }

    [Test]
    public async Task Moves_run_again_and_again_never_change_a_file_of_the_media_folder()
    {
        await AudioAsync("Band/Album/01 One.mp3", "One", "Band", "Album");
        await PictureAsync("Band/Album/Cover.PNG", 90, 90);
        await PictureAsync("Band/Album/Album.album.jpg", 91, 91);
        await AudioAsync("Band/Other/01 Two.mp3", "Two", "Band", "Other");
        await ScanAsync();
        await StoreCoverAsync(await AlbumIdAsync("Album"), null, await NewPictureAsync("a.jpg", 112, 112));
        await StoreCoverAsync(await AlbumIdAsync("Other"), null, await NewPictureAsync("o.jpg", 113, 113));
        IReadOnlyDictionary<string, string> before = MediaSnapshot();

        LibraryImageMoveSummary first = await MoveAsync();
        LibraryImageMoveSummary second = await MoveAsync();

        (first, second).Should().Be((new LibraryImageMoveSummary(1, 1), new LibraryImageMoveSummary(0, 1)));
        IReadOnlyDictionary<string, string> after = MediaSnapshot();
        after.Should().Contain(before);
        after.Keys.Except(before.Keys).Should().Equal("Band/Other/cover.jpg");
        Directory.Exists(Data.Combine("library-images/replaced")).Should().BeFalse();
        await using WaveMP.Data.WaveMpDbContext db = CreateDbContext();
        db.ReplacedPictures.Count().Should().Be(0);
    }

    [Test]
    public async Task The_start_moves_the_covers_and_survives_errors()
    {
        await AudioAsync("Band/Album/01 One.mp3", "One", "Band", "Album");
        await ScanAsync();
        Guid album = await AlbumIdAsync("Album");
        byte[] cover = await NewPictureAsync("cover.jpg", 112, 112);
        await StoreCoverAsync(album, null, cover);

        await Services.MoveWaveMpLibraryImagesAsync();

        File.ReadAllBytes(Media.Combine("Band/Album/cover.jpg")).Should().Equal(cover);
        (await StoredCoverCountAsync()).Should().Be(0);
    }

    private Task<LibraryImageMoveSummary> MoveAsync()
    {
        return InScopeAsync(services => services.GetRequiredService<ILibraryImageMover>().MoveAsync());
    }
}
