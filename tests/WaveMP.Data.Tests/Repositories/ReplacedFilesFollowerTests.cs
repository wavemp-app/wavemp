using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Repositories;

/// <summary>
/// The kept copies of replaced pictures and lyrics follow songs and folders that moved in the media folder (WMP-218).
/// </summary>
[TestFixture]
[Category("Integration")]
public class ReplacedFilesFollowerTests : LibraryDatabaseTests
{
    private static readonly DateTimeOffset _time = new(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);

    protected override string DatabaseName => "wavemp_tests_data_replaced_files_follower";

    [SetUp]
    public async Task ClearReplacedFilesAsync()
    {
        await using WaveMpDbContext dbContext = CreateDbContext();
        await dbContext.ReplacedPictures.ExecuteDeleteAsync();
        await dbContext.ReplacedLyricsFiles.ExecuteDeleteAsync();
    }

    [Test]
    public async Task FollowReplacedFilesAsync_Song_MovesTheCopiesOfItsBaseNameAndKeepsTheirExtension()
    {
        ReplacedLyricsFile lyrics = await AddLyricsAsync("Messy", "one.lrc");
        ReplacedLyricsFile otherCase = await AddLyricsAsync("Messy", "ONE.LRC");
        ReplacedPicture cover = await AddPictureAsync("Messy", "one.png");
        ReplacedLyricsFile otherSong = await AddLyricsAsync("Messy", "two.lrc");
        ReplacedPicture albumCover = await AddPictureAsync("Messy", "cover.jpg");
        ReplacedLyricsFile otherFolder = await AddLyricsAsync("Other", "one.lrc");

        await FollowAsync(ReplacedFilesMove.ForSong(
            MediaSource.DefaultId,
            "Messy",
            "one",
            MediaSource.DefaultId,
            "Band/Record",
            "01 One"));

        (await LyricsPlaceAsync(lyrics)).Should().Be(("Band/Record", "01 One.lrc"));
        (await LyricsPlaceAsync(otherCase)).Should().Be(("Band/Record", "01 One.LRC"));
        (await PicturePlaceAsync(cover)).Should().Be(("Band/Record", "01 One.png"));
        (await LyricsPlaceAsync(otherSong)).Should().Be(("Messy", "two.lrc"));
        (await PicturePlaceAsync(albumCover)).Should().Be(("Messy", "cover.jpg"));
        (await LyricsPlaceAsync(otherFolder)).Should().Be(("Other", "one.lrc"));
    }

    [Test]
    public async Task FollowReplacedFilesAsync_SongIntoAnotherSource_ChangesTheSourceToo()
    {
        LibrarySeed seed = new();
        MediaSource other = seed.Source("Other", "/media/other");
        await SaveAsync(seed);
        ReplacedLyricsFile lyrics = await AddLyricsAsync("Messy", "one.lrc");

        await FollowAsync(ReplacedFilesMove.ForSong(MediaSource.DefaultId, "Messy", "one", other.Id, "Band", "One"));

        ReplacedLyricsFile moved = await CreateDbContext().ReplacedLyricsFiles.SingleAsync(row => row.Id == lyrics.Id);
        (moved.SourceId, moved.DirectoryPath, moved.FileName).Should().Be((other.Id, "Band", "One.lrc"));
    }

    [Test]
    public async Task FollowReplacedFilesAsync_Folder_MovesTheCopiesOfFilesThatLeftItAndKeepsThoseOfFilesThatStayed()
    {
        LibrarySeed seed = new();
        Track stayed = seed.Track("Stayed");
        stayed.DirectoryPath = "Messy";
        seed.File("Messy/stayed.mp3", MediaFileKind.Audio, stayed);
        await SaveAsync(seed);
        ReplacedPicture cover = await AddPictureAsync("Messy", "cover.png");
        ReplacedPicture removed = await AddPictureAsync("Messy", "Record.jpg");
        ReplacedLyricsFile staying = await AddLyricsAsync("Messy", "Stayed.lrc");

        await FollowAsync(ReplacedFilesMove.ForFolder(
            MediaSource.DefaultId,
            "Messy",
            MediaSource.DefaultId,
            "Band/Record"));

        (await PicturePlaceAsync(cover)).Should().Be(("Band/Record", "cover.png"));
        (await PicturePlaceAsync(removed)).Should().Be(("Band/Record", "Record.jpg"));
        (await LyricsPlaceAsync(staying)).Should().Be(("Messy", "Stayed.lrc"), "the song is still in the old folder");
    }

    [Test]
    public async Task FollowReplacedFilesAsync_TwoMovesOfOneSave_MoveEachCopyOnlyOnce()
    {
        // Two songs of a folder swap their names: a copy follows only the move of its own song.
        ReplacedLyricsFile first = await AddLyricsAsync("Band", "a.lrc");
        ReplacedLyricsFile second = await AddLyricsAsync("Band", "b.lrc");

        await FollowAsync(
            ReplacedFilesMove.ForSong(MediaSource.DefaultId, "Band", "a", MediaSource.DefaultId, "Band", "b"),
            ReplacedFilesMove.ForSong(MediaSource.DefaultId, "Band", "b", MediaSource.DefaultId, "Band", "a"));

        (await LyricsPlaceAsync(first)).Should().Be(("Band", "b.lrc"));
        (await LyricsPlaceAsync(second)).Should().Be(("Band", "a.lrc"));
    }

    [Test]
    public async Task FollowReplacedFilesAsync_SamePlace_ChangesNothing()
    {
        ReplacedLyricsFile lyrics = await AddLyricsAsync("Band", "a.lrc");

        await FollowAsync(
            ReplacedFilesMove.ForSong(MediaSource.DefaultId, "Band", "a", MediaSource.DefaultId, "Band", "a"));

        (await LyricsPlaceAsync(lyrics)).Should().Be(("Band", "a.lrc"));
    }

    private async Task FollowAsync(params ReplacedFilesMove[] moves)
    {
        await using WaveMpDbContext dbContext = CreateDbContext();
        LibraryScanRepository repository = new(dbContext);
        await repository.FollowReplacedFilesAsync(moves);
        await repository.SaveChangesAsync();
    }

    private async Task<(string DirectoryPath, string FileName)> LyricsPlaceAsync(ReplacedLyricsFile file)
    {
        ReplacedLyricsFile stored = await CreateDbContext().ReplacedLyricsFiles.SingleAsync(row => row.Id == file.Id);
        return (stored.DirectoryPath, stored.FileName);
    }

    private async Task<(string DirectoryPath, string FileName)> PicturePlaceAsync(ReplacedPicture picture)
    {
        ReplacedPicture stored = await CreateDbContext().ReplacedPictures.SingleAsync(row => row.Id == picture.Id);
        return (stored.DirectoryPath, stored.FileName);
    }

    private async Task<ReplacedLyricsFile> AddLyricsAsync(string folder, string name)
    {
        ReplacedLyricsFile file = new()
        {
            Id = Guid.CreateVersion7(_time),
            SourceId = MediaSource.DefaultId,
            DirectoryPath = folder,
            FileName = name,
            CopyPath = Guid.NewGuid().ToString("N") + "/" + name,
            Size = 10,
            Sha256 = new string('c', 64),
            ReplacedAt = _time,
        };
        await new ReplacedLyricsFileRepository(CreateDbContext()).AddAsync(file);
        return file;
    }

    private async Task<ReplacedPicture> AddPictureAsync(string folder, string name)
    {
        ReplacedPicture picture = new()
        {
            Id = Guid.CreateVersion7(_time),
            SourceId = MediaSource.DefaultId,
            DirectoryPath = folder,
            FileName = name,
            CopyPath = Guid.NewGuid().ToString("N") + "/" + name,
            Size = 10,
            Sha256 = new string('d', 64),
            ReplacedAt = _time,
        };
        await new ReplacedPictureRepository(CreateDbContext()).AddAsync([picture]);
        return picture;
    }
}
