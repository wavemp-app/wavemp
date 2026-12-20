using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Databases;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Migrations;

/// <summary>
/// The migration of the sort keys only adds the columns of the sort groups (and the normalized title of the tracks)
/// with their defaults and a pending data upgrade: every value of the library and of the profiles stays as it was,
/// also when it is reverted. The upgrade then sets the keys of every existing entry once, so the lists sort and group
/// by the same key.
/// </summary>
[TestFixture]
[Category("Integration")]
public class AddSortKeysTests
{
    private const string PreviousMigration = "20261202054209_AddReplacedPictures";
    private const string Migration = "20261202131918_AddSortKeys";
    private static readonly DateTimeOffset _time = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);

    private static readonly string[] _newColumns =
    [
        "albums.sort_group", "artists.sort_group", "genres.sort_group", "moods.sort_group", "tracks.normalized_title",
        "tracks.sort_group",
    ];

    [Test]
    public async Task Migrate_Library_KeepsEveryValueAndAddsTheColumnsWithAPendingUpgrade()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_sort_keys",
            PreviousMigration);
        await SeedAsync(database);
        IReadOnlyDictionary<string, string[]> columns = await MigrationSnapshots.ColumnsAsync(database);
        IReadOnlyDictionary<string, string> before = await MigrationSnapshots.SnapshotAsync(database, columns);

        await database.MigrateAsync(Migration);

        (await MigrationSnapshots.SnapshotAsync(database, columns)).Where(table => table.Key != "data_upgrades")
            .Should().BeEquivalentTo(before.Where(table => table.Key != "data_upgrades"));
        IReadOnlyDictionary<string, string[]> after = await MigrationSnapshots.ColumnsAsync(database);
        after.SelectMany(table => table.Value.Select(column => $"{table.Key}.{column}"))
            .Except(columns.SelectMany(table => table.Value.Select(column => $"{table.Key}.{column}")))
            .Should().BeEquivalentTo(_newColumns);
        before["tracks"].Should().StartWith("6 ");
        before["favorites"].Should().StartWith("3 ");

        await using WaveMpDbContext dbContext = database.CreateDbContext();
        (await dbContext.Artists.Select(artist => artist.SortGroup).Distinct().ToListAsync()).Should().Equal("#");
        (await dbContext.Tracks.Select(track => track.NormalizedTitle).Distinct().ToListAsync()).Should().Equal("");
        (await new SortKeyUpgradeRepository(dbContext).IsPendingAsync()).Should().BeTrue();
    }

    [Test]
    public async Task ApplyAsync_MigratedLibrary_SetsTheKeysOfEveryEntryOnceAndKeepsEverythingElse()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_sort_keys_upgrade",
            PreviousMigration);
        await SeedAsync(database);
        await database.MigrateAsync(Migration);
        IReadOnlyDictionary<string, string[]> columns = await MigrationSnapshots.ColumnsAsync(database);
        var oldColumns = columns.ToDictionary(
            table => table.Key,
            table => table.Value.Where(column => !_newColumns.Contains($"{table.Key}.{column}")).ToArray());
        IReadOnlyDictionary<string, string> before = await MigrationSnapshots.SnapshotAsync(database, oldColumns);

        int count;
        await using (WaveMpDbContext dbContext = database.CreateDbContext())
        {
            count = await new SortKeyUpgradeRepository(dbContext).ApplyAsync(_time);
        }

        await using WaveMpDbContext read = database.CreateDbContext();
        count.Should().Be(6 + 4 + 5 + 3 + 3);
        (await MigrationSnapshots.SnapshotAsync(database, oldColumns)).Where(table => table.Key != "data_upgrades")
            .Should().BeEquivalentTo(before.Where(table => table.Key != "data_upgrades"));
        (await read.Artists.ToDictionaryAsync(artist => artist.Name, artist => artist.SortGroup))
            .Should().BeEquivalentTo(new Dictionary<string, string>
            {
                ["!!!"] = "#",
                ["2Pac"] = "2",
                ["\ud83c\udfb5 Chillout Crew"] = "C",
                ["K.Flay"] = "K",
                ["\u0416anna"] = "\u0416",
            });
        (await read.Albums.ToDictionaryAsync(album => album.Title, album => album.SortGroup))
            .Should().BeEquivalentTo(new Dictionary<string, string>
            {
                ["(What's the Story)"] = "W",
                ["Solutions"] = "S",
                ["...Dots"] = "D",
                ["\u6771\u4eac"] = "\u6771",
            });
        (await read.Tracks.ToDictionaryAsync(track => track.Title, track => (track.NormalizedTitle, track.SortGroup)))
            .Should().BeEquivalentTo(new Dictionary<string, (string, string)>
            {
                ["!!!"] = ("!!!", "#"),
                ["\"Every Where\""] = ("everywhere", "E"),
                ["\ud83c\udfb5 Chillout"] = ("chillout", "C"),
                ["Blood in the Cut"] = ("bloodinthecut", "B"),
                ["High Enough"] = ("highenough", "H"),
                ["Giver"] = ("giver", "G"),
            });
        (await read.Genres.ToDictionaryAsync(genre => genre.NormalizedName, genre => genre.SortGroup))
            .Should().BeEquivalentTo(
                new Dictionary<string, string> { ["!!!"] = "#", ["80s"] = "8", ["alternative"] = "A" });
        (await read.Moods.ToDictionaryAsync(mood => mood.Name, mood => mood.SortGroup))
            .Should().BeEquivalentTo(new Dictionary<string, string>
            {
                ["Happy"] = "H",
                ["\ud83c\udfb5 Chill"] = "C",
                ["\u2665"] = "#",
            });
        (await new SortKeyUpgradeRepository(read).IsPendingAsync()).Should().BeFalse();
        (await read.DataUpgrades.SingleAsync(upgrade => upgrade.Name == DataUpgrade.SortKeys)).CompletedAt
            .Should().Be(_time);

        // The lists of the upgraded library: the artist of only symbols comes last.
        Page<ArtistRow> artists = await new ArtistRepository(read).ListAsync(
            new ArtistListQuery(0, 10, ArtistSortField.Name, SortDirection.Asc));
        artists.Items.Should().HaveCount(5);
        artists.Items[^1].Name.Should().Be("!!!");
    }

    [Test]
    public async Task ApplyAsync_Again_ChangesNothing()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_sort_keys_again",
            PreviousMigration);
        await SeedAsync(database);
        await database.MigrateAsync(Migration);
        await using (WaveMpDbContext dbContext = database.CreateDbContext())
        {
            await new SortKeyUpgradeRepository(dbContext).ApplyAsync(_time);
        }

        IReadOnlyDictionary<string, string[]> columns = await MigrationSnapshots.ColumnsAsync(database);
        IReadOnlyDictionary<string, string> before = await MigrationSnapshots.SnapshotAsync(database, columns);

        await using (WaveMpDbContext dbContext = database.CreateDbContext())
        {
            (await new SortKeyUpgradeRepository(dbContext).IsPendingAsync()).Should().BeFalse();
        }

        // Later migrations change other columns; this one is applied once and runs no statement again.
        await database.MigrateAsync(Migration);

        (await MigrationSnapshots.SnapshotAsync(database, columns)).Should().BeEquivalentTo(before);
    }

    [Test]
    public async Task Revert_UpgradedLibrary_DropsOnlyTheNewColumnsAndTheUpgrade()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_sort_keys_revert",
            PreviousMigration);
        await SeedAsync(database);
        IReadOnlyDictionary<string, string[]> columns = await MigrationSnapshots.ColumnsAsync(database);
        IReadOnlyDictionary<string, string> before = await MigrationSnapshots.SnapshotAsync(database, columns);
        await database.MigrateAsync(Migration);
        await using (WaveMpDbContext dbContext = database.CreateDbContext())
        {
            await new SortKeyUpgradeRepository(dbContext).ApplyAsync(_time);
        }

        await database.MigrateAsync(PreviousMigration);

        (await MigrationSnapshots.ColumnsAsync(database)).Should().BeEquivalentTo(columns);
        (await MigrationSnapshots.SnapshotAsync(database, columns)).Should().BeEquivalentTo(before);
    }

    /// <summary>
    /// A library as the previous version stores it: artists, albums, songs, genres and moods whose names start with
    /// symbols, emojis, punctuation or digits, consist only of symbols or are in other scripts, their files and the
    /// collections of a profile. The entities of the tests match the latest migration, so the library is written with
    /// all migrations and the database then goes back to the migration before the sort keys, which removes them again.
    /// </summary>
    private static async Task SeedAsync(TestDatabase database)
    {
        await database.MigrateAsync();
        LibrarySeed seed = new();
        Artist flay = seed.Artist("K.Flay");
        Artist pac = seed.Artist("2Pac");
        Artist symbols = seed.Artist("!!!");
        Artist cyrillic = seed.Artist("\u0416anna");
        Artist emoji = seed.Artist("\ud83c\udfb5 Chillout Crew");
        Album solutions = seed.Album("Solutions", flay, year: 2019);
        Album what = seed.Album("(What's the Story)", pac, year: 1995);
        Album dots = seed.Album("...Dots", symbols);
        Album tokyo = seed.Album("\u6771\u4eac", cyrillic, year: 2001);
        Track song = seed.Track("Blood in the Cut", flay, solutions, 1, 1, 2019, "Alternative", mood: "Happy");
        seed.Track("High Enough", flay, solutions, 2, 1, 2019, "alternative", mood: "\ud83c\udfb5 Chill");
        seed.Track("Giver", pac, what, 1, 1, 1995, "80s", mood: "\u2665");
        seed.Track("\ud83c\udfb5 Chillout", emoji, dots, 1);
        seed.Track("!!!", symbols, tokyo, 1, genre: "!!!");
        Track loose = seed.Track("\"Every Where\"", cyrillic, year: 2001);
        seed.File($"{song.DirectoryPath}/{song.BaseName}.flac", MediaFileKind.Audio, song);
        seed.File($"{loose.DirectoryPath}/{loose.BaseName}.mp3", MediaFileKind.Audio, loose);

        User anna = seed.User("Anna");
        seed.Favorite(anna, song, _time);
        seed.Favorite(anna, solutions, _time);
        seed.Favorite(anna, pac, _time);
        seed.Rating(anna, loose, 4, _time);
        seed.Playlist(anna, "Mix", song, loose);
        await using (WaveMpDbContext dbContext = database.CreateDbContext())
        {
            await seed.SaveAsync(dbContext);
        }

        await database.MigrateAsync(PreviousMigration);
    }
}
