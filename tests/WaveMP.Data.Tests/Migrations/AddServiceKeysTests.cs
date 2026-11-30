using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Databases;

namespace WaveMP.Data.Tests.Migrations;

/// <summary>
/// The migration that adds the settings of services: it only adds the table and leaves the existing data alone; the
/// key of fanart.tv in the settings of the artist pictures is moved by the start afterwards.
/// </summary>
[TestFixture]
[Category("Integration")]
public class AddServiceKeysTests
{
    private const string PreviousMigration = "20261128023106_AddSongAnalysis";

    [Test]
    public async Task Migrate_ExistingSettingsAndProfiles_StayAndTheKeyCanBeMovedAfterwards()
    {
        await using TestDatabase database = await TestDatabase.CreateMigratedAsync(
            "wavemp_tests_data_migration_service_keys",
            PreviousMigration);
        var userId = Guid.NewGuid();
        await using (WaveMpDbContext dbContext = database.CreateDbContext())
        {
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO users (id, name, normalized_name, initials, color, role, is_built_in, created_at)
                VALUES ({userId}, 'Listener', 'LISTENER', 'L', '#336699', 'User', false, now())
                """);
            await dbContext.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO server_settings (key, value, updated_at) VALUES
                    ('artist-pictures', '{{"onlineLookupEnabled":true,"fanartTvApiKey":"Key123"}}',
                        '2026-10-01T08:00:00Z'),
                    ('online-metadata', '{{"enabled":true}}', '2026-10-01T08:00:00Z')
                """);
        }

        await database.MigrateAsync();

        await using (WaveMpDbContext migrated = database.CreateDbContext())
        {
            (await migrated.Users.SingleAsync()).Id.Should().Be(userId);
            (await migrated.ServerSettings.CountAsync()).Should().Be(2);
            (await migrated.ServerSettings.SingleAsync(setting => setting.Key == "artist-pictures")).Value
                .Should().Contain("Key123");
            (await migrated.ServiceKeys.CountAsync()).Should().Be(0);
        }

        await using WaveMpDbContext imported = database.CreateDbContext();
        LegacyServiceKeyImportStatus status = await new ServiceKeyImportRepository(imported).ImportAsync(
            new LegacyServiceKey("artist-pictures", "fanartTvApiKey", ExternalService.FanartTv),
            value => "protected:" + value,
            DateTimeOffset.UtcNow);

        status.Should().Be(LegacyServiceKeyImportStatus.Imported);
        (await imported.ServiceKeys.SingleAsync()).ProtectedValues.Should().Be("protected:Key123");
        (await imported.ServerSettings.SingleAsync(setting => setting.Key == "online-metadata")).Value
            .Should().Contain("\"enabled\": true");
    }
}
