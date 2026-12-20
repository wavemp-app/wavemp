using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Repositories;

/// <summary>
/// What the clean-up of the library reads from the database: the lyrics files without a song and the copies of
/// replaced pictures and lyrics, whose entries it removes.
/// </summary>
[TestFixture]
[Category("Integration")]
public class LibraryCleanupRepositoryTests : LibraryDatabaseTests
{
    private static readonly DateTimeOffset _time = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    protected override string DatabaseName => "wavemp_tests_data_library_cleanup";

    [SetUp]
    public async Task ClearReplacedFilesAsync()
    {
        await using WaveMpDbContext dbContext = CreateDbContext();
        await dbContext.ReplacedPictures.ExecuteDeleteAsync();
        await dbContext.ReplacedLyricsFiles.ExecuteDeleteAsync();
    }

    [Test]
    public async Task ListLyricsFilesWithoutTrackAsync_Library_ListsOnlyLyricsFilesWithoutASong()
    {
        LibrarySeed seed = new();
        Artist band = seed.Artist("Band");
        Track song = seed.Track("Song", band, null, 1);
        seed.File("Band/Song.mp3", MediaFileKind.Audio, song);
        seed.File("Band/Song.lrc", MediaFileKind.Lyrics, song);
        MediaFile loose = seed.File("Band/Old Song.lrc", MediaFileKind.Lyrics, size: 42);
        seed.File("Band/folder.jpg", MediaFileKind.Image);
        await SaveAsync(seed);

        IReadOnlyList<CleanupFileRow> files = await new LibraryCleanupRepository(CreateDbContext())
            .ListLyricsFilesWithoutTrackAsync();

        files.Should().Equal(new CleanupFileRow(
            loose.Id,
            MediaSource.DefaultId,
            "Band/Old Song.lrc",
            42,
            LibrarySeed.DefaultTime));
    }

    [Test]
    public async Task ListAndRemoveReplacedCopies_Entries_ListsAllAndRemovesOnlyTheGivenOnes()
    {
        ReplacedPicture keptPicture = Picture("a/cover.png");
        ReplacedPicture removedPicture = Picture("b/cover.png");
        ReplacedLyricsFile keptLyrics = Lyrics("c/Song.lrc");
        ReplacedLyricsFile removedLyrics = Lyrics("d/Song.lrc");
        await using (WaveMpDbContext dbContext = CreateDbContext())
        {
            await new ReplacedPictureRepository(dbContext).AddAsync([keptPicture, removedPicture]);
            await new ReplacedLyricsFileRepository(dbContext).AddAsync(keptLyrics);
            await new ReplacedLyricsFileRepository(dbContext).AddAsync(removedLyrics);
        }

        LibraryCleanupRepository repository = new(CreateDbContext());
        (await repository.ListReplacedPictureCopiesAsync()).Should().BeEquivalentTo([
            new ReplacedCopyRow(keptPicture.Id, "a/cover.png"),
            new ReplacedCopyRow(removedPicture.Id, "b/cover.png"),
        ]);
        (await repository.ListReplacedLyricsCopiesAsync()).Should().BeEquivalentTo([
            new ReplacedCopyRow(keptLyrics.Id, "c/Song.lrc"),
            new ReplacedCopyRow(removedLyrics.Id, "d/Song.lrc"),
        ]);

        (await repository.RemoveReplacedPicturesAsync([removedPicture.Id])).Should().Be(1);
        (await repository.RemoveReplacedLyricsFilesAsync([removedLyrics.Id])).Should().Be(1);
        (await repository.RemoveReplacedPicturesAsync([])).Should().Be(0);

        (await CreateDbContext().ReplacedPictures.Select(picture => picture.Id).ToListAsync())
            .Should().Equal(keptPicture.Id);
        (await CreateDbContext().ReplacedLyricsFiles.Select(file => file.Id).ToListAsync())
            .Should().Equal(keptLyrics.Id);
    }

    private static ReplacedPicture Picture(string copyPath)
    {
        return new ReplacedPicture
        {
            Id = Guid.NewGuid(),
            SourceId = MediaSource.DefaultId,
            DirectoryPath = "Band",
            FileName = "cover.png",
            CopyPath = copyPath,
            Size = 10,
            Sha256 = new string('a', 64),
            ReplacedAt = _time,
        };
    }

    private static ReplacedLyricsFile Lyrics(string copyPath)
    {
        return new ReplacedLyricsFile
        {
            Id = Guid.NewGuid(),
            SourceId = MediaSource.DefaultId,
            DirectoryPath = "Band",
            FileName = "Song.lrc",
            CopyPath = copyPath,
            Size = 10,
            Sha256 = new string('b', 64),
            ReplacedAt = _time,
        };
    }
}
