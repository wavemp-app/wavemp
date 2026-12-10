using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Databases;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Migrations;

/// <summary>
/// The migration that stores where replaced lyrics were kept only adds its column: the copies of replaced lyrics files
/// recorded before become copies of files, and the library, the lyrics stored in the database and every favorite and
/// play stay exactly as they were, also when the migration runs again and when it is reverted.
/// </summary>
[TestFixture]
[Category("Integration")]
public class AddReplacedLyricsOriginTests
{
    private const string PreviousMigration = "20261208085157_AddStreamingConnections";
    private const string Migration = "20261210034151_AddReplacedLyricsOrigin";
    private const string Table = "replaced_lyrics_files";
    private static readonly DateTimeOffset _time = new(2026, 12, 10, 4, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task Migrate_EarlierCopies_BecomeFilesAndNothingElseChanges()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_replaced_lyrics_origin",
            PreviousMigration);
        await SeedAsync(database);
        IReadOnlyDictionary<string, string[]> columns = await MigrationSnapshots.ColumnsAsync(database);
        IReadOnlyDictionary<string, string> before = await MigrationSnapshots.SnapshotAsync(database, columns);

        await database.MigrateAsync(Migration);

        (await MigrationSnapshots.SnapshotAsync(database, columns)).Should().BeEquivalentTo(before);
        (await MigrationSnapshots.ColumnsAsync(database))[Table].Should().Contain("origin");
        before[Table].Should().StartWith("2 ");
        before["lyrics_downloads"].Should().StartWith("1 ");
        before["favorites"].Should().StartWith("1 ");
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        (await dbContext.ReplacedLyricsFiles.Select(file => file.Origin).ToListAsync())
            .Should().Equal(ReplacedLyricsOrigin.File, ReplacedLyricsOrigin.File);

        // Lyrics of the database that are replaced after the migration are recorded with their origin.
        await new ReplacedLyricsFileRepository(dbContext).AddAsync(Replaced(3, ReplacedLyricsOrigin.Database));
        (await dbContext.ReplacedLyricsFiles.CountAsync(file => file.Origin == ReplacedLyricsOrigin.Database))
            .Should().Be(1);
    }

    [Test]
    public async Task Migrate_Again_ChangesNothing()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_replaced_lyrics_origin_again",
            PreviousMigration);
        await SeedAsync(database);
        await database.MigrateAsync(Migration);
        IReadOnlyDictionary<string, string[]> columns = await MigrationSnapshots.ColumnsAsync(database);
        IReadOnlyDictionary<string, string> migrated = await MigrationSnapshots.SnapshotAsync(database, columns);

        await database.MigrateAsync(Migration);

        (await MigrationSnapshots.SnapshotAsync(database, columns)).Should().BeEquivalentTo(migrated);
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        (await dbContext.Database.GetAppliedMigrationsAsync()).Should().Contain(Migration).And.OnlyHaveUniqueItems();
    }

    [Test]
    public async Task Revert_DropsOnlyTheColumnAndKeepsEverythingElse()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_replaced_lyrics_origin_revert",
            PreviousMigration);
        await SeedAsync(database);
        IReadOnlyDictionary<string, string[]> columns = await MigrationSnapshots.ColumnsAsync(database);
        IReadOnlyDictionary<string, string> before = await MigrationSnapshots.SnapshotAsync(database, columns);
        await database.MigrateAsync(Migration);

        await database.MigrateAsync(PreviousMigration);

        (await MigrationSnapshots.ColumnsAsync(database)).Should().BeEquivalentTo(columns);
        (await MigrationSnapshots.SnapshotAsync(database, columns)).Should().BeEquivalentTo(before);
    }

    /// <summary>
    /// A song with lyrics uploaded into the database, a favorite and two replaced lyrics files, as the previous version
    /// stores them. Written with all migrations, then the database goes back to the migration before; the origin the
    /// current model writes is dropped with its column.
    /// </summary>
    private static async Task SeedAsync(TestDatabase database)
    {
        await database.MigrateAsync();
        LibrarySeed seed = new();
        Artist artist = seed.Artist("K.Flay");
        Album album = seed.Album("Solutions", artist, year: 2019);
        Track song = seed.Track("Blood in the Cut", artist, album, 1, 1, 2019, "Alternative");
        User anna = seed.User("Anna");
        seed.Favorite(anna, song, _time);
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        await seed.SaveAsync(dbContext);
        dbContext.LyricsDownloads.Add(new LyricsDownload
        {
            TrackId = song.Id,
            Status = LyricsDownloadStatus.Uploaded,
            Content = "[00:01.00]Typed by hand",
            CheckedAt = _time,
        });
        await dbContext.SaveChangesAsync();
        ReplacedLyricsFileRepository replaced = new(dbContext);
        await replaced.AddAsync(Replaced(1, ReplacedLyricsOrigin.File));
        await replaced.AddAsync(Replaced(2, ReplacedLyricsOrigin.File));
        await database.MigrateAsync(PreviousMigration);
    }

    private static ReplacedLyricsFile Replaced(int minutes, ReplacedLyricsOrigin origin)
    {
        return new ReplacedLyricsFile
        {
            Id = Guid.CreateVersion7(_time.AddMinutes(minutes)),
            SourceId = MediaSource.DefaultId,
            DirectoryPath = "K.Flay/Solutions",
            FileName = "Blood in the Cut.lrc",
            Origin = origin,
            CopyPath = $"20261210T04{minutes:00}00-abc/Blood in the Cut.lrc",
            Size = 42,
            Sha256 = new string('c', 64),
            ReplacedAt = _time.AddMinutes(minutes),
        };
    }
}
