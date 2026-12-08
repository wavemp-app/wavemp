using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Databases;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Migrations;

/// <summary>
/// The migration of the connections to streaming services only adds its own empty table: the library, the profiles,
/// their playlists, favorites, ratings and plays, the scrobbling connections and the keys of the settings of services
/// stay exactly as they were, also when the migration runs again, after a run that was interrupted and when it is
/// reverted. After the migration, a profile of the existing data connects Spotify.
/// </summary>
[TestFixture]
[Category("Integration")]
public class AddStreamingConnectionsTests
{
    private const string PreviousMigration = "20261208033005_AddWantedTracks";
    private const string Migration = "20261208085157_AddStreamingConnections";
    private const string Table = "streaming_connections";
    private static readonly DateTimeOffset _time = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task Migrate_ProfilesWithKeysAndConnections_KeepsEveryRowAndAddsAnEmptyTable()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_streaming",
            PreviousMigration);
        Seeded seeded = await SeedAsync(database);
        IReadOnlyDictionary<string, string[]> columns = await MigrationSnapshots.ColumnsAsync(database);
        IReadOnlyDictionary<string, string> before = await MigrationSnapshots.SnapshotAsync(database, columns);

        await database.MigrateAsync(Migration);

        (await MigrationSnapshots.SnapshotAsync(database, columns)).Should().BeEquivalentTo(before);
        (await MigrationSnapshots.ColumnsAsync(database)).Keys.Should().Contain(Table);
        before["service_keys"].Should().StartWith("3 ");
        before["scrobble_connections"].Should().StartWith("1 ");
        before["playlist_entries"].Should().StartWith("3 ");
        before["favorites"].Should().StartWith("3 ");
        before["play_history"].Should().StartWith("2 ");
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        (await dbContext.StreamingConnections.CountAsync()).Should().Be(0);

        // A profile of the migrated data connects Spotify; nothing that was there changes.
        await new StreamingConnectionRepository(dbContext).SaveAsync(Connection(seeded.Anna));
        (await dbContext.StreamingConnections.CountAsync()).Should().Be(1);
        (await MigrationSnapshots.SnapshotAsync(database, columns)).Should().BeEquivalentTo(before);
    }

    [Test]
    public async Task Migrate_Again_ChangesNothing()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_streaming_again",
            PreviousMigration);
        await SeedAsync(database);
        await database.MigrateAsync(Migration);
        IReadOnlyDictionary<string, string[]> columns = await MigrationSnapshots.ColumnsAsync(database);
        IReadOnlyDictionary<string, string> migrated = await MigrationSnapshots.SnapshotAsync(database, columns);

        await database.MigrateAsync(Migration);
        await database.MigrateAsync(Migration);

        (await MigrationSnapshots.SnapshotAsync(database, columns)).Should().BeEquivalentTo(migrated);
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        (await dbContext.Database.GetPendingMigrationsAsync()).Should().NotContain(Migration);
    }

    [Test]
    public async Task Migrate_AfterAnInterruptedRun_KeepsEveryRowAndSucceeds()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_streaming_interrupted",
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
            await transaction.RollbackAsync();
        }

        (await MigrationSnapshots.ColumnsAsync(database)).Keys.Should().NotContain(Table);
        (await MigrationSnapshots.SnapshotAsync(database, columns)).Should().BeEquivalentTo(before);

        await database.MigrateAsync(Migration);

        (await MigrationSnapshots.SnapshotAsync(database, columns)).Should().BeEquivalentTo(before);
        (await MigrationSnapshots.ColumnsAsync(database)).Keys.Should().Contain(Table);
    }

    [Test]
    public async Task Revert_WithConnections_DropsOnlyTheConnectionsAndKeepsEverythingElse()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_streaming_revert",
            PreviousMigration);
        Seeded seeded = await SeedAsync(database);
        IReadOnlyDictionary<string, string[]> columns = await MigrationSnapshots.ColumnsAsync(database);
        IReadOnlyDictionary<string, string> before = await MigrationSnapshots.SnapshotAsync(database, columns);
        await database.MigrateAsync(Migration);
        await using (WaveMpDbContext dbContext = database.CreateDbContext())
        {
            await new StreamingConnectionRepository(dbContext).SaveAsync(Connection(seeded.Ben));
        }

        await database.MigrateAsync(PreviousMigration);

        (await MigrationSnapshots.ColumnsAsync(database)).Keys.Should().NotContain(Table);
        (await MigrationSnapshots.SnapshotAsync(database, columns)).Should().BeEquivalentTo(before);
    }

    /// <summary>
    /// Two profiles with a small library as the previous version stores it: favorites, ratings, a playlist, plays, a
    /// scrobbling connection and keys of the server and of a profile. The entities match the latest migration, so the
    /// data is written with all migrations and the database then goes back to the migration before.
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
        User anna = seed.User("Anna");
        User ben = seed.User("Ben");
        seed.Favorite(anna, song, _time);
        seed.Favorite(anna, album, _time);
        seed.Favorite(ben, loose, _time);
        seed.Rating(anna, song, 5, _time);
        seed.Rating(ben, other, 2, _time);
        seed.Play(anna, song, _time);
        seed.Play(ben, loose, _time.AddMinutes(4));
        seed.Playlist(anna, "Road Trip", song, loose, other);
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        await seed.SaveAsync(dbContext);
        dbContext.ScrobbleConnections.Add(new ScrobbleConnection
        {
            Id = Guid.CreateVersion7(_time),
            UserId = anna.Id,
            Service = ScrobbleService.ListenBrainz,
            AccountName = "anna",
            ProtectedCredential = "protected-token",
            Status = ScrobbleConnectionStatus.Active,
            ConnectedAt = _time,
        });
        await dbContext.SaveChangesAsync();
        ServiceKeyRepository keys = new(dbContext);
        await keys.SaveAsync(null, ExternalService.FanartTv, "protected-fanart", _time);
        await keys.SaveAsync(null, ExternalService.LastFm, "protected-last-fm", _time);
        await keys.SaveAsync(anna.Id, ExternalService.Spotify, "protected-spotify-app", _time);
        await database.MigrateAsync(PreviousMigration);
        return new Seeded(anna, ben);
    }

    private static StreamingConnection Connection(User user)
    {
        return new StreamingConnection
        {
            Id = Guid.CreateVersion7(_time),
            UserId = user.Id,
            Service = StreamingService.Spotify,
            AccountName = user.Name,
            Premium = true,
            ProtectedCredential = "protected-refresh-token",
            Status = StreamingConnectionStatus.Active,
            ConnectedAt = _time,
        };
    }

    private sealed record Seeded(User Anna, User Ben);
}
