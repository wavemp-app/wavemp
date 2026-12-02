using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Databases;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Migrations;

/// <summary>
/// The migration of the moods only adds an empty table and empty columns (the mood of a track, the mood tag of a file
/// and the moods of a tag backup): every value the library, the collections of the profiles and the tag backups held
/// before stays exactly as it was, also when the migration runs again, after a run that was interrupted and when it is
/// reverted. The moods themselves come from the next scan, which reads every audio file again.
/// </summary>
[TestFixture]
[Category("Integration")]
public class AddMoodsTests
{
    private const string PreviousMigration = "20261201094326_AddTrackDislikes";
    private const string Migration = "20261201145921_AddMoods";
    private static readonly DateTimeOffset _time = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task Migrate_LibraryWithCollections_KeepsEveryValueAndAddsEmptyMoods()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_moods",
            PreviousMigration);
        Seeded seeded = await SeedAsync(database);
        IReadOnlyDictionary<string, string[]> columns = await ColumnsAsync(database);
        IReadOnlyDictionary<string, string> before = await SnapshotAsync(database, columns);

        await database.MigrateAsync(Migration);

        (await SnapshotAsync(database, columns)).Should().BeEquivalentTo(before);
        before["tracks"].Should().StartWith("4 ");
        before["media_files"].Should().StartWith("4 ");
        before["tag_backups"].Should().StartWith("2 ");
        before["favorites"].Should().StartWith("4 ");
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        (await dbContext.Moods.CountAsync()).Should().Be(0);
        (await dbContext.Tracks.CountAsync(track => track.MoodId != null)).Should().Be(0);
        (await dbContext.MediaFiles.CountAsync(file => file.Tags.Mood != null)).Should().Be(0);
        (await dbContext.TagBackups.Select(backup => backup.Moods).ToListAsync())
            .Should().AllSatisfy(moods => moods.Should().BeEmpty());

        // The migrated library takes moods: a track refers to one by id and the lists show and filter it. The lists
        // of today read columns of later migrations, so the database takes them first.
        await database.MigrateAsync();
        Mood calm = new() { Id = Guid.CreateVersion7(), Name = "Calm", NormalizedName = "calm" };
        dbContext.Moods.Add(calm);
        await dbContext.SaveChangesAsync();
        await dbContext.Tracks.Where(track => track.Id == seeded.Song.Id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(track => track.MoodId, calm.Id));
        TrackRepository tracks = new(dbContext);
        Page<MoodRow> moods = await tracks.ListMoodsAsync(
            new MoodListQuery(0, 10, MoodSortField.Name, SortDirection.Asc));
        moods.Items.Should().ContainSingle().Which.Should().Be(new MoodRow(calm.Id, "Calm", 1, 1));
        Page<TrackRow> calmSongs = await tracks.ListAsync(
            new TrackListQuery(0, 10, TrackSortField.Title, SortDirection.Asc, Mood: "CALM"));
        calmSongs.Items.Should().ContainSingle().Which.Mood.Should().Be("Calm");
    }

    [Test]
    public async Task Migrate_Again_ChangesNothing()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_moods_again",
            PreviousMigration);
        await SeedAsync(database);
        await database.MigrateAsync(Migration);
        IReadOnlyDictionary<string, string[]> columns = await ColumnsAsync(database);
        IReadOnlyDictionary<string, string> migrated = await SnapshotAsync(database, columns);

        await database.MigrateAsync(Migration);
        await database.MigrateAsync(Migration);

        (await SnapshotAsync(database, columns)).Should().BeEquivalentTo(migrated);
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        (await dbContext.Database.GetPendingMigrationsAsync()).Should().NotContain(Migration);
    }

    [Test]
    public async Task Migrate_AfterAnInterruptedRun_KeepsEveryValueAndSucceeds()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_moods_interrupted",
            PreviousMigration);
        await SeedAsync(database);
        IReadOnlyDictionary<string, string[]> columns = await ColumnsAsync(database);
        IReadOnlyDictionary<string, string> before = await SnapshotAsync(database, columns);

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
                    FROM information_schema.columns
                    WHERE table_name = 'tracks' AND column_name = 'mood_id'
                    """)
                .SingleAsync()).Should().Be(1);
            await transaction.RollbackAsync();
        }

        (await ColumnsAsync(database)).Should().BeEquivalentTo(columns);
        (await SnapshotAsync(database, columns)).Should().BeEquivalentTo(before);
        await using (WaveMpDbContext dbContext = database.CreateDbContext())
        {
            (await dbContext.Database.GetPendingMigrationsAsync()).Should().Contain(Migration);
        }

        await database.MigrateAsync(Migration);

        (await SnapshotAsync(database, columns)).Should().BeEquivalentTo(before);
    }

    [Test]
    public async Task Revert_WithMoods_DropsOnlyTheMoodsAndKeepsEverythingElse()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_moods_revert",
            PreviousMigration);
        Seeded seeded = await SeedAsync(database);
        IReadOnlyDictionary<string, string[]> columns = await ColumnsAsync(database);
        IReadOnlyDictionary<string, string> before = await SnapshotAsync(database, columns);
        await database.MigrateAsync(Migration);
        await using (WaveMpDbContext dbContext = database.CreateDbContext())
        {
            // Written by hand, since the entity has columns of later migrations.
            var happy = Guid.CreateVersion7();
            await dbContext.Database.ExecuteSqlAsync(
                $"INSERT INTO moods (id, name, normalized_name) VALUES ({happy}, 'Happy', 'happy')");
            await dbContext.Tracks.Where(track => track.Id == seeded.Song.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(track => track.MoodId, happy));
        }

        await database.MigrateAsync(PreviousMigration);

        (await ColumnsAsync(database)).Should().BeEquivalentTo(columns);
        (await SnapshotAsync(database, columns)).Should().BeEquivalentTo(before);
    }

    /// <summary>
    /// A library as the previous version stores it: songs with genres in two albums and a loose song, their audio
    /// files with the tags as read (genres, but no mood), backups of tags the metadata editor replaced, and the
    /// collections of two profiles (favorites, ratings, a thumbs down, plays and a playlist). The entities of the tests
    /// match the latest migration, so the library is written with all migrations and the database then goes back to
    /// the migration before the moods, which removes the empty mood columns again.
    /// </summary>
    private static async Task<Seeded> SeedAsync(TestDatabase database)
    {
        await database.MigrateAsync();
        LibrarySeed seed = new();
        Artist artist = seed.Artist("K.Flay");
        Artist band = seed.Artist("Alpha Band");
        Album album = seed.Album("Solutions", artist, year: 2019);
        Album other = seed.Album("Every Where Is Some Where", artist, year: 2017);
        Track song = seed.Track("Blood in the Cut", artist, album, 1, 1, 2019, "Alternative");
        Track second = seed.Track("High Enough", artist, album, 2, 1, 2019, "alternative");
        Track third = seed.Track("Giver", artist, other, 1, 1, 2017, "Indie Rock");
        Track loose = seed.Track("Loose Song", band, year: 2001, genre: "Rock");
        foreach (Track track in new[] { song, second, third, loose })
        {
            MediaFile file = seed.File($"{track.DirectoryPath}/{track.BaseName}.flac", MediaFileKind.Audio, track);
            file.MetadataVersion = 4;
            file.Tags = new MediaFileTags
            {
                Title = track.Title,
                Artist = "K.Flay",
                Album = track.DirectoryPath,
                Genre = "Alternative",
                Genres = "Alternative; Indie",
                Year = track.Year,
                TrackNumber = track.TrackNumber,
            };
        }

        User anna = seed.User("Anna");
        User ben = seed.User("Ben");
        seed.Favorite(anna, song, _time);
        seed.Favorite(anna, album, _time);
        seed.Favorite(ben, loose, _time);
        seed.Favorite(ben, artist, _time);
        seed.Rating(anna, song, 5, _time);
        seed.Rating(ben, third, 2, _time);
        seed.Dislike(ben, second, _time);
        seed.Play(anna, song, _time);
        seed.Play(ben, loose, _time.AddMinutes(4));
        seed.Playlist(anna, "Road Trip", song, loose, third);
        await using (WaveMpDbContext dbContext = database.CreateDbContext())
        {
            await seed.SaveAsync(dbContext);
            dbContext.TagBackups.AddRange(
                new TagBackup
                {
                    Id = Guid.CreateVersion7(),
                    RelativePath = "Solutions/0001 Blood in the Cut.flac",
                    Title = "Blood In The Cut",
                    Performers = ["K.Flay"],
                    Genres = ["Alternative", "Indie"],
                    Year = 2019,
                    CreatedAt = _time,
                },
                new TagBackup
                {
                    Id = Guid.CreateVersion7(),
                    RelativePath = "Gone/Removed.mp3",
                    Title = "Removed",
                    Genres = [],
                    CreatedAt = _time.AddDays(1),
                });
            await dbContext.SaveChangesAsync();
        }

        await database.MigrateAsync(PreviousMigration);
        return new Seeded(song);
    }

    /// <summary>
    /// The columns of every table except the history of the migrations, in their order.
    /// </summary>
    private static async Task<IReadOnlyDictionary<string, string[]>> ColumnsAsync(TestDatabase database)
    {
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        List<string> rows = await dbContext.Database.SqlQueryRaw<string>(
                """
                SELECT c.table_name || '.' || c.column_name AS "Value"
                FROM information_schema.columns c
                JOIN information_schema.tables t ON t.table_name = c.table_name AND t.table_schema = c.table_schema
                WHERE c.table_schema = 'public' AND t.table_type = 'BASE TABLE'
                    AND c.table_name <> '__EFMigrationsHistory'
                ORDER BY c.table_name, c.ordinal_position
                """)
            .ToListAsync();
        return rows
            .Select(row => row.Split('.', 2))
            .GroupBy(parts => parts[0], parts => parts[1])
            .ToDictionary(group => group.Key, group => group.ToArray());
    }

    /// <summary>
    /// Number of rows and a hash of the given columns of all rows, per table; columns added later are left out, so
    /// the values that were there before can be compared.
    /// </summary>
    private static async Task<IReadOnlyDictionary<string, string>> SnapshotAsync(
        TestDatabase database,
        IReadOnlyDictionary<string, string[]> columns)
    {
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        Dictionary<string, string> snapshot = [];
        foreach ((string table, string[] names) in columns)
        {
            // The names come from the catalog of the database itself.
            string row = "row(" + string.Join(", ", names.Select(name => "r.\"" + name + "\"")) + ")::text";
            string sql = "SELECT count(*) || coalesce(' ' || md5(string_agg(" + row + ", '|' ORDER BY " + row
                + ")), '') AS \"Value\" FROM \"" + table + "\" r";
            snapshot[table] = await dbContext.Database.SqlQueryRaw<string>(sql).SingleAsync();
        }

        return snapshot;
    }

    private sealed record Seeded(Track Song);
}
