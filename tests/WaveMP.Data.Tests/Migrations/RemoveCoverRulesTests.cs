using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Testing.Databases;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Migrations;

/// <summary>
/// The migration to the simple covers removes the cover rules of the albums and songs, the cover selected per song and
/// the settings of the cover rules and picture names; every other row and setting stays as it was.
/// </summary>
[TestFixture]
[Category("Integration")]
public class RemoveCoverRulesTests
{
    private const string PreviousMigration = "20261219202538_AddTrackDistinctions";
    private const string Migration = "20261220003336_RemoveCoverRules";

    [Test]
    public async Task Migrate_LibraryWithCoverRules_RemovesTheRulesAndKeepsEverythingElse()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_remove_cover_rules");
        await SeedAsync(database);
        IReadOnlyDictionary<string, string[]> columns = await MigrationSnapshots.ColumnsAsync(database);
        IReadOnlyDictionary<string, string[]> kept = columns.ToDictionary(
            table => table.Key,
            table => table.Value
                .Where(column => column is not ("cover_priority" or "cover_fallback")
                    && !(table.Key == "server_settings" && column == "value"))
                .ToArray());
        IReadOnlyDictionary<string, string> before = await MigrationSnapshots.SnapshotAsync(database, kept);

        await database.MigrateAsync(Migration);

        IReadOnlyDictionary<string, string[]> after = await MigrationSnapshots.ColumnsAsync(database);
        columns.SelectMany(table => table.Value.Select(column => $"{table.Key}.{column}"))
            .Except(after.SelectMany(table => table.Value.Select(column => $"{table.Key}.{column}")))
            .Should().BeEquivalentTo("albums.cover_priority", "albums.cover_fallback", "tracks.cover_priority");
        IReadOnlyDictionary<string, string> migrated = await MigrationSnapshots.SnapshotAsync(database, kept);
        migrated.Where(table => table.Key != "track_file_selections")
            .Should().BeEquivalentTo(before.Where(table => table.Key != "track_file_selections"));
        (await QueryAsync(
                database,
                "SELECT string_agg(category, ',' ORDER BY category) AS \"Value\" FROM track_file_selections"))
            .Should().Be("Audio");
        (await QueryAsync(database, "SELECT value::text AS \"Value\" FROM server_settings WHERE key = 'library'"))
            .Should().Be("{\"downloadLyrics\": true, \"scanIntervalMinutes\": 60}");
        (await QueryAsync(database, "SELECT value::text AS \"Value\" FROM server_settings WHERE key = 'cache'"))
            .Should().Be("{\"albumCoverNames\": [\"front\"]}", "only the library settings had these names");
    }

    [Test]
    public async Task Revert_AddsTheColumnsAgainWithoutRules()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_remove_cover_rules_revert");

        await database.MigrateAsync(PreviousMigration);

        (await QueryAsync(
                database,
                """
                SELECT string_agg(table_name || '.' || column_name, ',' ORDER BY table_name, column_name) AS "Value"
                FROM information_schema.columns WHERE column_name IN ('cover_priority', 'cover_fallback')
                """))
            .Should().Be("albums.cover_fallback,albums.cover_priority,tracks.cover_priority");
        await database.MigrateAsync(Migration);
    }

    /// <summary>
    /// A library as the previous version stores it: written with the entities of the latest migration, then taken
    /// back to the migration before, which adds the columns of the rules again; the rules, the selections and the
    /// settings are set with SQL.
    /// </summary>
    private static async Task SeedAsync(TestDatabase database)
    {
        LibrarySeed seed = new();
        Artist band = seed.Artist("Band");
        Album album = seed.Album("Record", band);
        Track song = seed.Track("Song", band, album, 1);
        MediaFile audio = seed.File("Band/Record/Song.mp3", MediaFileKind.Audio, song);
        MediaFile picture = seed.File("Band/Record/Song.jpg", MediaFileKind.Image, song, isPrimary: false);
        seed.TrackCover(song, picture);
        User user = seed.User();
        seed.Favorite(user, album);
        await using (WaveMpDbContext dbContext = database.CreateDbContext())
        {
            await seed.SaveAsync(dbContext);
        }

        await database.MigrateAsync(PreviousMigration);
        await using WaveMpDbContext db = database.CreateDbContext();
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE albums SET cover_priority = 'TrackFirst', cover_fallback = 'None' WHERE id = {0}",
            album.Id);
        await db.Database.ExecuteSqlRawAsync("UPDATE tracks SET cover_priority = 'TrackOnly' WHERE id = {0}", song.Id);
        await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO track_file_selections (track_id, category, media_file_id, relative_path, is_missing,
                selected_at)
            VALUES ({0}, 'Audio', {1}, 'Band/Record/Song.mp3', false, now()),
                ({0}, 'Cover', {2}, 'Band/Record/Song.jpg', false, now())
            """,
            song.Id,
            audio.Id,
            picture.Id);
        await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO server_settings (key, value, updated_at) VALUES
                ('library', '{{"scanIntervalMinutes": 60, "downloadLyrics": true, "trackCoverPriority": "TrackOnly",
                    "albumCoverFallback": "None", "albumCoverNames": ["front"], "artistPictureNames": ["band"]}}',
                    now()),
                ('cache', '{{"albumCoverNames": ["front"]}}', now())
            ON CONFLICT (key) DO UPDATE SET value = excluded.value
            """);
    }

    private static async Task<string> QueryAsync(TestDatabase database, string sql)
    {
        await using WaveMpDbContext db = database.CreateDbContext();
        return await db.Database.SqlQueryRaw<string>(sql).SingleAsync();
    }
}
