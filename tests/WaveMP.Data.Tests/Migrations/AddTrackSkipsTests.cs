using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Databases;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Migrations;

/// <summary>
/// The migration of the skips only adds its own empty table: every favorite, rating, thumbs down, playlist, smart
/// playlist and play of the profiles stays exactly as it was, also when the migration runs again, after a run that was
/// interrupted and when it is reverted. After the migration, skips are saved for the existing profiles and songs.
/// </summary>
[TestFixture]
[Category("Integration")]
public class AddTrackSkipsTests
{
    private const string PreviousMigration = "20261201145921_AddMoods";
    private const string Migration = "20261201191903_AddTrackSkips";
    private static readonly DateTimeOffset _time = new(2026, 11, 30, 18, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task Migrate_CollectionOfSeveralProfiles_KeepsEveryRowAndAddsAnEmptyTable()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_skips",
            PreviousMigration);
        Seeded seeded = await SeedAsync(database);
        IReadOnlyDictionary<string, string> before = await SnapshotAsync(database);

        await database.MigrateAsync(Migration);

        IReadOnlyDictionary<string, string> after = await SnapshotAsync(database);
        after.Should().ContainKey("track_skips").WhoseValue.Should().Be("0");
        after.Where(table => table.Key != "track_skips").Should().BeEquivalentTo(before);
        before["favorites"].Should().StartWith("9 ");
        before["track_ratings"].Should().StartWith("4 ");
        before["track_dislikes"].Should().StartWith("1 ");
        before["play_history"].Should().StartWith("3 ");

        // A skip is saved for a profile and a song of the migrated data and changes nothing else.
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        (await new TrackSkipRepository(dbContext).AddAsync(Skip(seeded.Anna, seeded.Other))).Should().BeTrue();
        (await dbContext.TrackSkips.CountAsync()).Should().Be(1);
        IReadOnlyDictionary<string, string> skipped = await SnapshotAsync(database);
        skipped.Where(table => table.Key != "track_skips").Should().BeEquivalentTo(before);
    }

    [Test]
    public async Task Migrate_Again_ChangesNothing()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_skips_again",
            PreviousMigration);
        await SeedAsync(database);
        await database.MigrateAsync(Migration);
        IReadOnlyDictionary<string, string> migrated = await SnapshotAsync(database);

        await database.MigrateAsync(Migration);
        await database.MigrateAsync(Migration);

        (await SnapshotAsync(database)).Should().BeEquivalentTo(migrated);
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        (await dbContext.Database.GetPendingMigrationsAsync()).Should().NotContain(Migration);
    }

    [Test]
    public async Task Migrate_AfterAnInterruptedRun_KeepsEveryRowAndSucceeds()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_skips_interrupted",
            PreviousMigration);
        await SeedAsync(database);
        IReadOnlyDictionary<string, string> before = await SnapshotAsync(database);

        // The statements of the migration run, but the run stops before its transaction commits (as when the server
        // stops or loses the database in the middle of it).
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
                    WHERE table_name = 'track_skips'
                    """)
                .SingleAsync()).Should().Be(1);
            await transaction.RollbackAsync();
        }

        (await SnapshotAsync(database)).Should().BeEquivalentTo(before);
        await using (WaveMpDbContext dbContext = database.CreateDbContext())
        {
            (await dbContext.Database.GetPendingMigrationsAsync()).Should().Contain(Migration);
        }

        await database.MigrateAsync(Migration);

        IReadOnlyDictionary<string, string> after = await SnapshotAsync(database);
        after["track_skips"].Should().Be("0");
        after.Where(table => table.Key != "track_skips").Should().BeEquivalentTo(before);
    }

    [Test]
    public async Task Revert_WithSkips_DropsOnlyTheSkipsAndKeepsEverythingElse()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_skips_revert",
            PreviousMigration);
        Seeded seeded = await SeedAsync(database);
        IReadOnlyDictionary<string, string> before = await SnapshotAsync(database);
        await database.MigrateAsync(Migration);
        await using (WaveMpDbContext dbContext = database.CreateDbContext())
        {
            await new TrackSkipRepository(dbContext).AddAsync(Skip(seeded.Ben, seeded.Other));
            await new TrackSkipRepository(dbContext).AddAsync(Skip(seeded.Ben, seeded.Song));
        }

        await database.MigrateAsync(PreviousMigration);

        (await SnapshotAsync(database)).Should().BeEquivalentTo(before);
    }

    /// <summary>
    /// A small collection of two profiles as the previous version stores it: favorite tracks, albums and artists,
    /// ratings with different stars, playlists, a smart playlist with rules and plays. The entities of the tests match
    /// the latest migration, so the collection is written with all migrations and the database then goes back to the
    /// migration before the skips; the later migrations only add tables the collection leaves empty.
    /// </summary>
    private static async Task<Seeded> SeedAsync(TestDatabase database)
    {
        await database.MigrateAsync();
        Seeded seeded = await SeedLatestAsync(database);
        await database.MigrateAsync(PreviousMigration);
        return seeded;
    }

    private static async Task<Seeded> SeedLatestAsync(TestDatabase database)
    {
        LibrarySeed seed = new();
        Artist artist = seed.Artist("K.Flay");
        Artist band = seed.Artist("Alpha Band");
        Album album = seed.Album("Solutions", artist, year: 2019);
        Track song = seed.Track("Blood in the Cut", artist, album, 1, 1, 2019, "Alternative");
        Track other = seed.Track("High Enough", artist, album, 2, 1, 2019, "Alternative");
        Track loose = seed.Track("Loose Song", band, year: 2001, genre: "Rock");
        User anna = seed.User("Anna");
        User ben = seed.User("Ben");
        seed.Favorite(anna, song, _time);
        seed.Favorite(anna, other, _time);
        seed.Favorite(anna, album, _time);
        seed.Favorite(anna, artist, _time);
        seed.Favorite(ben, song, _time);
        seed.Favorite(ben, loose, _time);
        seed.Favorite(ben, album, _time);
        seed.Favorite(ben, artist, _time);
        seed.Favorite(ben, band, _time);
        seed.Rating(anna, song, 5, _time);
        seed.Rating(anna, loose, 1, _time);
        seed.Rating(ben, other, 2, _time);
        seed.Rating(ben, song, 4, _time);
        seed.Play(anna, song, _time);
        seed.Play(anna, other, _time.AddMinutes(4));
        seed.Play(ben, loose, _time.AddMinutes(8));
        seed.Playlist(anna, "Road Trip", song, loose, other);
        seed.Playlist(ben, "Calm", other);
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        await seed.SaveAsync(dbContext);
        dbContext.TrackDislikes.Add(new TrackDislike { UserId = anna.Id, TrackId = loose.Id, CreatedAt = _time });
        dbContext.SmartPlaylists.Add(new SmartPlaylist
        {
            Id = Guid.CreateVersion7(),
            UserId = anna.Id,
            Name = "Loved",
            NormalizedName = "loved",
            Match = SmartPlaylistMatch.Any,
            Rules =
            [
                new SmartPlaylistRule(SmartPlaylistField.Favorite, SmartPlaylistOperator.IsTrue),
                new SmartPlaylistRule(SmartPlaylistField.Rating, SmartPlaylistOperator.AtLeast, Number: 4),
            ],
            Sort = SmartPlaylistSortField.Title,
            Direction = SortDirection.Asc,
            CreatedAt = _time,
            UpdatedAt = _time,
        });
        await dbContext.SaveChangesAsync();
        return new Seeded(anna, ben, song, other);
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

    private static TrackSkip Skip(User user, Track track)
    {
        return new TrackSkip
        {
            Id = Guid.CreateVersion7(_time),
            UserId = user.Id,
            TrackId = track.Id,
            SkippedAt = _time.AddMinutes(30),
        };
    }

    private sealed record Seeded(User Anna, User Ben, Track Song, Track Other);
}
