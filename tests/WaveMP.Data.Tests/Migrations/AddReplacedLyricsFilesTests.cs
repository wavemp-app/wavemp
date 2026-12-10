using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using WaveMP.Data.Entities;
using WaveMP.Testing.Databases;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Migrations;

/// <summary>
/// The migration of the replaced lyrics files only adds its own empty table: the library, the stored lyrics (also
/// those uploaded into the database), the replaced pictures and every favorite, rating, playlist and play stay exactly
/// as they were, also when the migration runs again, after a run that was interrupted and when it is reverted.
/// </summary>
[TestFixture]
[Category("Integration")]
public class AddReplacedLyricsFilesTests
{
    private const string PreviousMigration = "20261202131918_AddSortKeys";
    private const string Migration = "20261207215757_AddReplacedLyricsFiles";
    private const string Table = "replaced_lyrics_files";
    private static readonly DateTimeOffset _time = new(2026, 12, 7, 18, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task Migrate_LibraryWithLyricsAndCollections_KeepsEveryRowAndAddsAnEmptyTable()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_replaced_lyrics",
            PreviousMigration);
        await SeedAsync(database);
        IReadOnlyDictionary<string, string> before = await SnapshotAsync(database);

        await database.MigrateAsync(Migration);

        IReadOnlyDictionary<string, string> after = await SnapshotAsync(database);
        after.Should().ContainKey(Table).WhoseValue.Should().Be("0");
        after.Where(table => table.Key != Table).Should().BeEquivalentTo(before);
        before["tracks"].Should().StartWith("3 ");
        before["lyrics_downloads"].Should().StartWith("2 ");
        before["replaced_pictures"].Should().StartWith("1 ");
        before["favorites"].Should().StartWith("3 ");
        before["play_history"].Should().StartWith("2 ");

        // A replaced lyrics file is recorded after the migration and changes nothing else.
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        await AddReplacedAsync(dbContext);
        (await dbContext.ReplacedLyricsFiles.CountAsync()).Should().Be(1);
        (await SnapshotAsync(database)).Where(table => table.Key != Table).Should().BeEquivalentTo(before);
    }

    [Test]
    public async Task Migrate_Again_ChangesNothing()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_replaced_lyrics_again",
            PreviousMigration);
        await SeedAsync(database);
        await database.MigrateAsync(Migration);
        await using (WaveMpDbContext dbContext = database.CreateDbContext())
        {
            await AddReplacedAsync(dbContext);
        }

        IReadOnlyDictionary<string, string> migrated = await SnapshotAsync(database);

        await database.MigrateAsync(Migration);

        // Later migrations change other tables; this one is applied once and runs no statement again.
        (await SnapshotAsync(database)).Should().BeEquivalentTo(migrated);
        await using WaveMpDbContext context = database.CreateDbContext();
        (await context.Database.GetAppliedMigrationsAsync()).Should().Contain(Migration).And.OnlyHaveUniqueItems();
    }

    [Test]
    public async Task Migrate_AfterAnInterruptedRun_KeepsEveryRowAndSucceeds()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_replaced_lyrics_interrupted",
            PreviousMigration);
        await SeedAsync(database);
        IReadOnlyDictionary<string, string> before = await SnapshotAsync(database);

        // The statements of the migration run, but the run stops before its transaction commits.
        await using (WaveMpDbContext dbContext = database.CreateDbContext())
        {
            string script = dbContext.GetService<IMigrator>().GenerateScript(
                PreviousMigration,
                Migration,
                MigrationsSqlGenerationOptions.NoTransactions);
            await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync();
            await dbContext.Database.ExecuteSqlRawAsync(script.Replace("{", "{{").Replace("}", "}}"));
            (await dbContext.Database.SqlQueryRaw<int>(
                    """
                    SELECT count(*)::int AS "Value"
                    FROM information_schema.tables
                    WHERE table_name = 'replaced_lyrics_files'
                    """)
                .SingleAsync()).Should().Be(1);
            await transaction.RollbackAsync();
        }

        (await SnapshotAsync(database)).Should().BeEquivalentTo(before);
        await database.MigrateAsync(Migration);

        IReadOnlyDictionary<string, string> after = await SnapshotAsync(database);
        after[Table].Should().Be("0");
        after.Where(table => table.Key != Table).Should().BeEquivalentTo(before);
    }

    [Test]
    public async Task Revert_DropsOnlyTheNewTableAndKeepsEverythingElse()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_replaced_lyrics_revert",
            PreviousMigration);
        await SeedAsync(database);
        IReadOnlyDictionary<string, string> before = await SnapshotAsync(database);
        await database.MigrateAsync(Migration);
        await using (WaveMpDbContext dbContext = database.CreateDbContext())
        {
            await AddReplacedAsync(dbContext);
        }

        await database.MigrateAsync(PreviousMigration);

        (await SnapshotAsync(database)).Should().BeEquivalentTo(before);
    }

    /// <summary>
    /// A small library with lyrics as the previous version stores it: a downloaded and an uploaded result (the upload
    /// kept in the database), a replaced picture, favorites, a playlist and plays. Written with all migrations, then
    /// the database goes back to the migration before the replaced lyrics files.
    /// </summary>
    private static async Task SeedAsync(TestDatabase database)
    {
        await database.MigrateAsync();
        LibrarySeed seed = new();
        Artist artist = seed.Artist("K.Flay");
        Album album = seed.Album("Solutions", artist, year: 2019);
        Track song = seed.Track("Blood in the Cut", artist, album, 1, 1, 2019, "Alternative");
        Track other = seed.Track("High Enough", artist, album, 2, 1, 2019, "Alternative");
        Track loose = seed.Track("Loose Song", seed.Artist("Alpha Band"), year: 2001, genre: "Rock");
        User anna = seed.User("Anna");
        seed.Favorite(anna, song, _time);
        seed.Favorite(anna, album, _time);
        seed.Favorite(anna, artist, _time);
        seed.Rating(anna, song, 5, _time);
        seed.Play(anna, song, _time);
        seed.Play(anna, other, _time.AddMinutes(4));
        seed.Playlist(anna, "Road Trip", song, loose, other);
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        await seed.SaveAsync(dbContext);
        dbContext.LyricsDownloads.Add(new LyricsDownload
        {
            TrackId = song.Id,
            Status = LyricsDownloadStatus.SavedToFile,
            CheckedAt = _time,
            MatcherVersion = 3,
        });
        dbContext.LyricsDownloads.Add(new LyricsDownload
        {
            TrackId = other.Id,
            Status = LyricsDownloadStatus.Uploaded,
            Content = "[00:01.00]Hand-written line\n[00:03.00]Zweite Zeile mit Grüßen",
            CheckedAt = _time,
            MatcherVersion = 3,
        });
        dbContext.ReplacedPictures.Add(new ReplacedPicture
        {
            Id = Guid.CreateVersion7(_time),
            SourceId = MediaSource.DefaultId,
            DirectoryPath = "K.Flay/Solutions",
            FileName = "cover.png",
            CopyPath = "20261207T180000-abc/cover.png",
            Size = 1234,
            Sha256 = new string('a', 64),
            ReplacedAt = _time,
        });
        await dbContext.SaveChangesAsync();
        await database.MigrateAsync(PreviousMigration);
    }

    /// <summary>
    /// Number of rows and a hash of all rows of every table except the history of the migrations.
    /// </summary>
    private static async Task<IReadOnlyDictionary<string, string>> SnapshotAsync(TestDatabase database)
    {
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        List<string> tables = await dbContext.Database.SqlQueryRaw<string>(
                """
                SELECT table_name AS "Value" FROM information_schema.tables
                WHERE table_schema = 'public' AND table_type = 'BASE TABLE'
                    AND table_name <> '__EFMigrationsHistory'
                """)
            .ToListAsync();
        Dictionary<string, string> snapshot = [];
        foreach (string table in tables)
        {
            // The names come from the catalog of the database itself.
            string sql = "SELECT count(*) || coalesce(' ' || md5(string_agg(r::text, '|' ORDER BY r::text)), '')"
                + " AS \"Value\" FROM \"" + table + "\" r";
            snapshot[table] = await dbContext.Database.SqlQueryRaw<string>(sql).SingleAsync();
        }

        return snapshot;
    }

    /// <summary>
    /// Records a replaced lyrics file in the table as this migration creates it; later migrations add columns that the
    /// current model writes.
    /// </summary>
    private static async Task AddReplacedAsync(WaveMpDbContext dbContext)
    {
        var id = Guid.CreateVersion7(_time);
        string sha256 = new('b', 64);
        DateTimeOffset replacedAt = _time.AddMinutes(30);
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO replaced_lyrics_files
                (id, source_id, directory_path, file_name, copy_path, size, sha256, replaced_at)
            VALUES ({id}, {MediaSource.DefaultId}, 'K.Flay/Solutions', 'Blood in the Cut.lrc',
                '20261207T183000-def/Blood in the Cut.lrc', 42, {sha256}, {replacedAt})
            """);
    }
}
