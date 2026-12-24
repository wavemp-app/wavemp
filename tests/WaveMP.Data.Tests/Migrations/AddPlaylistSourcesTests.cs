using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Testing.Databases;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Migrations;

/// <summary>
/// The migration that links playlists to the playlists of streaming services only adds its two empty columns and
/// their index: every playlist with its entries in their order stays exactly as it was, also when the migration runs
/// again and when it is reverted.
/// </summary>
[TestFixture]
[Category("Integration")]
public class AddPlaylistSourcesTests
{
    private const string PreviousMigration = "20261224150143_AddPlaylistImportPresets";
    private const string Migration = "20261224191608_AddPlaylistSources";

    [Test]
    public async Task Migrate_PlaylistsOfEarlierImports_KeepEveryValueAndHaveNoSource()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_playlist_sources",
            PreviousMigration);
        await SeedAsync(database);
        IReadOnlyDictionary<string, string[]> columns = await MigrationSnapshots.ColumnsAsync(database);
        IReadOnlyDictionary<string, string> before = await MigrationSnapshots.SnapshotAsync(database, columns);

        await database.MigrateAsync(Migration);

        (await MigrationSnapshots.SnapshotAsync(database, columns)).Should().BeEquivalentTo(before);
        (await MigrationSnapshots.ColumnsAsync(database))["playlists"].Should().Contain(["source", "source_id"]);
        before["playlists"].Should().StartWith("2 ");
        before["playlist_entries"].Should().StartWith("3 ");
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        (await dbContext.Playlists.CountAsync(playlist => playlist.Source != null || playlist.SourceId != null))
            .Should().Be(0);
    }

    [Test]
    public async Task Migrate_Again_ChangesNothing()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_playlist_sources_again",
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
    public async Task Revert_DropsOnlyTheColumnsAndKeepsEverythingElse()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_playlist_sources_revert",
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
    /// Two playlists of a profile with songs, as the previous version stores them. Written with all migrations, then
    /// the database goes back to the migration before.
    /// </summary>
    private static async Task SeedAsync(TestDatabase database)
    {
        await database.MigrateAsync();
        LibrarySeed seed = new();
        Artist artist = seed.Artist("K.Flay");
        Album album = seed.Album("Solutions", artist, year: 2019);
        Track song = seed.Track("Blood in the Cut", artist, album, 1, 1, 2019, "Alternative");
        Track other = seed.Track("High Enough", artist, album, 2, 1, 2019, "Alternative");
        User anna = seed.User("Anna");
        seed.Playlist(anna, "Road Trip", song, other);
        seed.Playlist(anna, "Lieblingslieder", other);
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        await seed.SaveAsync(dbContext);
        await database.MigrateAsync(PreviousMigration);
    }
}
