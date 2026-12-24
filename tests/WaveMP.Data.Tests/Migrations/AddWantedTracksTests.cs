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
/// The migration of the wanted songs adds its two empty tables and a column of the playlist entries that stays empty:
/// the library, every playlist with its entries in their order, and every favorite, rating and play stay exactly as
/// they were, also when the migration runs again, after a run that was interrupted and when it is reverted.
/// </summary>
[TestFixture]
[Category("Integration")]
public class AddWantedTracksTests
{
    private const string PreviousMigration = "20261207215757_AddReplacedLyricsFiles";
    private const string Migration = "20261208033005_AddWantedTracks";
    private static readonly string[] _tables = ["wanted_tracks", "wanted_track_matches"];
    private static readonly DateTimeOffset _time = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task Migrate_LibraryWithPlaylists_KeepsEveryValueAndAddsEmptyTables()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_wanted_tracks",
            PreviousMigration);
        Seeded seeded = await SeedAsync(database);
        IReadOnlyDictionary<string, string[]> columns = await MigrationSnapshots.ColumnsAsync(database);
        IReadOnlyDictionary<string, string> before = await MigrationSnapshots.SnapshotAsync(database, columns);

        await database.MigrateAsync(Migration);

        (await MigrationSnapshots.SnapshotAsync(database, columns)).Should().BeEquivalentTo(before);
        IReadOnlyDictionary<string, string[]> after = await MigrationSnapshots.ColumnsAsync(database);
        after.Keys.Should().Contain(_tables);
        after["playlist_entries"].Should().Contain("wanted_track_id");
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        (await dbContext.WantedTracks.CountAsync()).Should().Be(0);
        (await dbContext.WantedTrackMatches.CountAsync()).Should().Be(0);
        (await dbContext.PlaylistEntries.CountAsync(entry => entry.WantedTrackId != null)).Should().Be(0);
        (await dbContext.PlaylistEntries.CountAsync(entry => entry.TrackId == null)).Should().Be(0);
        before["playlist_entries"].Should().StartWith("7 ");
        before["playlists"].Should().StartWith("3 ");
        before["tracks"].Should().StartWith("4 ");
        before["favorites"].Should().StartWith("2 ");
        before["play_history"].Should().StartWith("3 ");

        // An import with a wanted song after the migration adds its own rows and changes nothing that was there.
        await ImportAsync(database, seeded);
        IReadOnlyDictionary<string, string> imported = await MigrationSnapshots.SnapshotAsync(database, columns);
        imported.Where(table => table.Key is not ("playlists" or "playlist_entries")).Should()
            .BeEquivalentTo(before.Where(table => table.Key is not ("playlists" or "playlist_entries")));
        (await dbContext.PlaylistEntries.CountAsync(entry => entry.PlaylistId != seeded.ImportedPlaylistId))
            .Should().Be(7);
    }

    [Test]
    public async Task Migrate_Again_ChangesNothing()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_wanted_tracks_again",
            PreviousMigration);
        Seeded seeded = await SeedAsync(database);
        await database.MigrateAsync(Migration);
        await ImportAsync(database, seeded);
        IReadOnlyDictionary<string, string[]> columns = await MigrationSnapshots.ColumnsAsync(database);
        IReadOnlyDictionary<string, string> migrated = await MigrationSnapshots.SnapshotAsync(database, columns);

        await database.MigrateAsync(Migration);

        // Later migrations change other columns; this one is applied once and runs no statement again.
        (await MigrationSnapshots.SnapshotAsync(database, columns)).Should().BeEquivalentTo(migrated);
        migrated["wanted_tracks"].Should().StartWith("1 ");
        await using WaveMpDbContext context = database.CreateDbContext();
        (await context.Database.GetAppliedMigrationsAsync()).Should().Contain(Migration).And.OnlyHaveUniqueItems();
    }

    [Test]
    public async Task Migrate_AfterAnInterruptedRun_KeepsEveryValueAndSucceeds()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_wanted_tracks_interrupted",
            PreviousMigration);
        await SeedAsync(database);
        IReadOnlyDictionary<string, string[]> columns = await MigrationSnapshots.ColumnsAsync(database);
        IReadOnlyDictionary<string, string> before = await MigrationSnapshots.SnapshotAsync(database, columns);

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
                    WHERE table_name = 'wanted_tracks'
                    """)
                .SingleAsync()).Should().Be(1);
            await transaction.RollbackAsync();
        }

        (await MigrationSnapshots.ColumnsAsync(database)).Should().BeEquivalentTo(columns);
        (await MigrationSnapshots.SnapshotAsync(database, columns)).Should().BeEquivalentTo(before);
        await database.MigrateAsync(Migration);

        (await MigrationSnapshots.SnapshotAsync(database, columns)).Should().BeEquivalentTo(before);
        (await MigrationSnapshots.ColumnsAsync(database)).Keys.Should().Contain(_tables);
    }

    [Test]
    public async Task Revert_WithoutWantedSongs_KeepsEverything()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_wanted_tracks_revert",
            PreviousMigration);
        await SeedAsync(database);
        IReadOnlyDictionary<string, string[]> columns = await MigrationSnapshots.ColumnsAsync(database);
        IReadOnlyDictionary<string, string> before = await MigrationSnapshots.SnapshotAsync(database, columns);
        await database.MigrateAsync(Migration);

        await database.MigrateAsync(PreviousMigration);

        (await MigrationSnapshots.ColumnsAsync(database)).Should().BeEquivalentTo(columns);
        (await MigrationSnapshots.SnapshotAsync(database, columns)).Should().BeEquivalentTo(before);
    }

    [Test]
    public async Task Revert_WithWantedSongs_RemovesOnlyTheEntriesWithoutTrack()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_wanted_tracks_revert_wanted",
            PreviousMigration);
        Seeded seeded = await SeedAsync(database);
        IReadOnlyDictionary<string, string[]> columns = await MigrationSnapshots.ColumnsAsync(database);
        IReadOnlyDictionary<string, string> before = await MigrationSnapshots.SnapshotAsync(database, columns);
        await database.MigrateAsync(Migration);
        await ImportAsync(database, seeded);

        await database.MigrateAsync(PreviousMigration);

        IReadOnlyDictionary<string, string> reverted = await MigrationSnapshots.SnapshotAsync(database, columns);
        reverted.Where(table => table.Key is not ("playlists" or "playlist_entries")).Should()
            .BeEquivalentTo(before.Where(table => table.Key is not ("playlists" or "playlist_entries")));
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        List<EntryPosition> entries = await dbContext.Database
            .SqlQueryRaw<EntryPosition>("SELECT playlist_id, position FROM playlist_entries")
            .ToListAsync();
        entries.Should().HaveCount(7 + 1);
        entries.Where(entry => entry.PlaylistId == seeded.ImportedPlaylistId).Should().ContainSingle()
            .Which.Position.Should().Be(0);
    }

    /// <summary>
    /// A library with three playlists of two profiles as the previous version stores them (one track twice, a
    /// playlist without entries), favorites, a rating and plays. Written with all migrations, then the database goes
    /// back to the migration before the wanted songs.
    /// </summary>
    private static async Task<Seeded> SeedAsync(TestDatabase database)
    {
        await database.MigrateAsync();
        LibrarySeed seed = new();
        Artist artist = seed.Artist("K.Flay");
        Album album = seed.Album("Solutions", artist, year: 2019);
        Track song = seed.Track("Blood in the Cut", artist, album, 1, 1, 2019, "Alternative");
        Track other = seed.Track("High Enough", artist, album, 2, 1, 2019, "Alternative");
        Track loose = seed.Track("Loose Song", seed.Artist("Alpha Band"), year: 2001, genre: "Rock");
        Track umlaut = seed.Track("Grüße aus Köln", seed.Artist("Die Ärzte"), year: 1998, genre: "Rock");
        User anna = seed.User("Anna");
        User ben = seed.User("Ben");
        seed.Favorite(anna, song, _time);
        seed.Favorite(ben, album, _time);
        seed.Rating(anna, song, 5, _time);
        seed.Play(anna, song, _time);
        seed.Play(anna, other, _time.AddMinutes(4));
        seed.Play(ben, umlaut, _time.AddMinutes(8));
        seed.Playlist(anna, "Road Trip", song, loose, other, song);
        seed.Playlist(ben, "Lieblingslieder", umlaut, other, loose);
        seed.Playlist(ben, "Leer");
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        await seed.SaveAsync(dbContext);
        await database.MigrateAsync(PreviousMigration);
        return new Seeded(anna.Id, song.Id, Guid.CreateVersion7(_time.AddHours(1)));
    }

    /// <summary>
    /// Imports a playlist with a song of the library and a wanted song without file, as the import of this version
    /// stores it. Written in SQL, because later migrations add columns the entities of today know.
    /// </summary>
    private static async Task ImportAsync(TestDatabase database, Seeded seeded)
    {
        DateTimeOffset now = _time.AddHours(1);
        var wantedId = Guid.CreateVersion7(now);
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO wanted_tracks (id, title, artist, title_key, artist_key, created_at)
            VALUES ({wantedId}, 'Not Here Yet', 'K.Flay', 'notherayet', 'kflay', {now});
            INSERT INTO playlists (id, user_id, name, normalized_name, created_at, updated_at)
            VALUES ({seeded.ImportedPlaylistId}, {seeded.UserId}, 'Imported', 'IMPORTED', {now}, {now});
            INSERT INTO playlist_entries (id, playlist_id, track_id, wanted_track_id, position, added_at)
            VALUES
                ({Guid.CreateVersion7(now)}, {seeded.ImportedPlaylistId}, {seeded.TrackId}, NULL, 0, {now}),
                ({Guid.CreateVersion7(now)}, {seeded.ImportedPlaylistId}, NULL, {wantedId}, 1, {now});
            """);
    }

    private sealed record Seeded(Guid UserId, Guid TrackId, Guid ImportedPlaylistId);

    private sealed record EntryPosition(Guid PlaylistId, int Position);
}
