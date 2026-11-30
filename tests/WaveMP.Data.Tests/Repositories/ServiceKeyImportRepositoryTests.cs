using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Data.Tests.Repositories;

/// <summary>
/// The move of a key that an earlier version kept in plain text in a settings group into the settings of services:
/// nothing may be lost, also on collisions, repeated starts and interrupted runs.
/// </summary>
[TestFixture]
[Category("Integration")]
public class ServiceKeyImportRepositoryTests : LibraryDatabaseTests
{
    private const string SettingsKey = "artist-pictures";
    private const string OtherSettingsKey = "online-metadata";

    private static readonly LegacyServiceKey _legacy = new(SettingsKey, "fanartTvApiKey", ExternalService.FanartTv);
    private static readonly DateTimeOffset _saved = new(2026, 10, 1, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    protected override string DatabaseName => "wavemp_tests_data_service_key_imports";

    [SetUp]
    public async Task ClearAsync()
    {
        await using WaveMpDbContext dbContext = CreateDbContext();
        await dbContext.ServiceKeys.ExecuteDeleteAsync();
        await dbContext.ServerSettings.ExecuteDeleteAsync();
    }

    [Test]
    public async Task ImportAsync_KeyInTheSettings_MovesItEncryptedAndKeepsEveryOtherValue()
    {
        await SaveSettingsAsync(SettingsKey, """{"onlineLookupEnabled":true,"fanartTvApiKey":" Key123 "}""");
        await SaveSettingsAsync(OtherSettingsKey, """{"enabled":true,"fanartTvApiKey":"not this one"}""");

        LegacyServiceKeyImportStatus status = await ImportAsync();

        status.Should().Be(LegacyServiceKeyImportStatus.Imported);
        ServiceKey key = (await StoredKeysAsync()).Should().ContainSingle().Subject;
        key.UserId.Should().BeNull();
        key.Service.Should().Be(ExternalService.FanartTv);
        key.ProtectedValues.Should().Be("protected:Key123");
        key.UpdatedAt.Should().Be(_saved);
        key.TestResult.Should().BeNull();
        ServerSetting settings = await SettingsAsync(SettingsKey);
        JsonNode.DeepEquals(JsonNode.Parse(settings.Value), JsonNode.Parse("""{"onlineLookupEnabled":true}"""))
            .Should().BeTrue();
        settings.UpdatedAt.Should().Be(_now);
        ServerSetting other = await SettingsAsync(OtherSettingsKey);
        JsonNode.DeepEquals(
            JsonNode.Parse(other.Value),
            JsonNode.Parse("""{"enabled":true,"fanartTvApiKey":"not this one"}""")).Should().BeTrue();
        other.UpdatedAt.Should().Be(_saved);
    }

    [Test]
    public async Task ImportAsync_RunAgain_ChangesNothing()
    {
        await SaveSettingsAsync(SettingsKey, """{"onlineLookupEnabled":true,"fanartTvApiKey":"Key123"}""");
        await ImportAsync();
        ServiceKey before = (await StoredKeysAsync()).Single();
        ServerSetting settingsBefore = await SettingsAsync(SettingsKey);

        LegacyServiceKeyImportStatus status = await ImportAsync(_now.AddDays(1));

        status.Should().Be(LegacyServiceKeyImportStatus.NothingToImport);
        (await StoredKeysAsync()).Should().ContainSingle().Which.Should().BeEquivalentTo(before);
        (await SettingsAsync(SettingsKey)).Should().BeEquivalentTo(settingsBefore);
    }

    [Test]
    public async Task ImportAsync_NewerKeyAlreadyStored_KeepsItAndRemovesTheOldOne()
    {
        await SaveSettingsAsync(SettingsKey, """{"onlineLookupEnabled":false,"fanartTvApiKey":"OldKey"}""");
        await StoreKeyAsync("protected:NewKey", _saved.AddDays(1), ServiceKeyTestResult.Working);

        LegacyServiceKeyImportStatus status = await ImportAsync();

        status.Should().Be(LegacyServiceKeyImportStatus.KeptNewer);
        ServiceKey key = (await StoredKeysAsync()).Single();
        key.ProtectedValues.Should().Be("protected:NewKey");
        key.TestResult.Should().Be(ServiceKeyTestResult.Working);
        (await SettingsAsync(SettingsKey)).Value.Should().NotContain("OldKey");
    }

    [Test]
    public async Task ImportAsync_KeyOfTheSameTimeAlreadyStored_KeepsTheStoredOne()
    {
        await SaveSettingsAsync(SettingsKey, """{"fanartTvApiKey":"SettingsKey"}""");
        await StoreKeyAsync("protected:StoredKey", _saved, null);

        LegacyServiceKeyImportStatus status = await ImportAsync();

        status.Should().Be(LegacyServiceKeyImportStatus.KeptNewer);
        (await StoredKeysAsync()).Single().ProtectedValues.Should().Be("protected:StoredKey");
    }

    [Test]
    public async Task ImportAsync_OlderKeyStored_ReplacesItWithTheNewerKeyOfTheSettings()
    {
        await SaveSettingsAsync(SettingsKey, """{"fanartTvApiKey":"NewerKey"}""");
        await StoreKeyAsync("protected:OlderKey", _saved.AddDays(-1), ServiceKeyTestResult.Rejected);

        LegacyServiceKeyImportStatus status = await ImportAsync();

        status.Should().Be(LegacyServiceKeyImportStatus.ReplacedOlder);
        ServiceKey key = (await StoredKeysAsync()).Single();
        key.ProtectedValues.Should().Be("protected:NewerKey");
        key.UpdatedAt.Should().Be(_saved);
        key.TestResult.Should().BeNull();
        key.TestedAt.Should().BeNull();
    }

    [TestCase("\"\"")]
    [TestCase("\"   \"")]
    [TestCase("null")]
    public async Task ImportAsync_EmptyKey_RemovesThePropertyAndStoresNothing(string value)
    {
        await SaveSettingsAsync(SettingsKey, $$"""{"onlineLookupEnabled":true,"fanartTvApiKey":{{value}}}""");

        LegacyServiceKeyImportStatus status = await ImportAsync();

        status.Should().Be(LegacyServiceKeyImportStatus.EmptyRemoved);
        (await StoredKeysAsync()).Should().BeEmpty();
        JsonNode.DeepEquals(
            JsonNode.Parse((await SettingsAsync(SettingsKey)).Value),
            JsonNode.Parse("""{"onlineLookupEnabled":true}""")).Should().BeTrue();
    }

    [Test]
    public async Task ImportAsync_NoKeyOrNoSettings_ChangesNothing()
    {
        LegacyServiceKeyImportStatus withoutSettings = await ImportAsync();
        await SaveSettingsAsync(SettingsKey, """{"onlineLookupEnabled":true}""");

        LegacyServiceKeyImportStatus withoutKey = await ImportAsync();

        withoutSettings.Should().Be(LegacyServiceKeyImportStatus.NothingToImport);
        withoutKey.Should().Be(LegacyServiceKeyImportStatus.NothingToImport);
        (await SettingsAsync(SettingsKey)).UpdatedAt.Should().Be(_saved);
        (await StoredKeysAsync()).Should().BeEmpty();
    }

    [Test]
    public async Task ImportAsync_SettingsThatAreNoObject_AreLeftAlone()
    {
        await SaveSettingsAsync(SettingsKey, """["fanartTvApiKey"]""");

        LegacyServiceKeyImportStatus status = await ImportAsync();

        status.Should().Be(LegacyServiceKeyImportStatus.Unreadable);
        (await SettingsAsync(SettingsKey)).Value.Should().Contain("fanartTvApiKey");
        (await StoredKeysAsync()).Should().BeEmpty();
    }

    [Test]
    public async Task ImportAsync_Interrupted_KeepsTheKeyInTheSettingsForTheNextStart()
    {
        await SaveSettingsAsync(SettingsKey, """{"onlineLookupEnabled":true,"fanartTvApiKey":"Key123"}""");

        Func<Task> interrupted = () => CreateRepository().ImportAsync(
            _legacy,
            _ => throw new InvalidOperationException("The keys of the data folder cannot be written."),
            _now);

        await interrupted.Should().ThrowAsync<InvalidOperationException>();
        (await StoredKeysAsync()).Should().BeEmpty();
        ServerSetting settings = await SettingsAsync(SettingsKey);
        settings.Value.Should().Contain("Key123");
        settings.UpdatedAt.Should().Be(_saved);

        (await ImportAsync()).Should().Be(LegacyServiceKeyImportStatus.Imported);
        (await StoredKeysAsync()).Single().ProtectedValues.Should().Be("protected:Key123");
    }

    [Test]
    public async Task ImportAsync_FailureAfterTheKeyWasAdded_RollsEverythingBack()
    {
        await SaveSettingsAsync(SettingsKey, """{"fanartTvApiKey":"Key123"}""");
        using CancellationTokenSource cancellation = new();

        Func<Task> interrupted = () => CreateRepository().ImportAsync(
            _legacy,
            value =>
            {
                // Cancelled while the key is protected: the save that follows does not run.
                cancellation.Cancel();
                return "protected:" + value;
            },
            _now,
            cancellation.Token);

        await interrupted.Should().ThrowAsync<OperationCanceledException>();
        (await StoredKeysAsync()).Should().BeEmpty();
        (await SettingsAsync(SettingsKey)).Value.Should().Contain("Key123");
    }

    private Task<LegacyServiceKeyImportStatus> ImportAsync(DateTimeOffset? now = null)
    {
        return CreateRepository().ImportAsync(_legacy, value => "protected:" + value, now ?? _now);
    }

    private ServiceKeyImportRepository CreateRepository()
    {
        return new ServiceKeyImportRepository(CreateDbContext());
    }

    private async Task SaveSettingsAsync(string key, string json)
    {
        await using WaveMpDbContext dbContext = CreateDbContext();
        dbContext.ServerSettings.Add(new ServerSetting { Key = key, Value = json, UpdatedAt = _saved });
        await dbContext.SaveChangesAsync();
    }

    private async Task StoreKeyAsync(string protectedValues, DateTimeOffset updatedAt, ServiceKeyTestResult? result)
    {
        await using WaveMpDbContext dbContext = CreateDbContext();
        dbContext.ServiceKeys.Add(new ServiceKey
        {
            Id = Guid.CreateVersion7(),
            Service = ExternalService.FanartTv,
            ProtectedValues = protectedValues,
            UpdatedAt = updatedAt,
            TestResult = result,
            TestedAt = result is null ? null : updatedAt,
        });
        await dbContext.SaveChangesAsync();
    }

    private async Task<List<ServiceKey>> StoredKeysAsync()
    {
        await using WaveMpDbContext dbContext = CreateDbContext();
        return await dbContext.ServiceKeys.AsNoTracking().ToListAsync();
    }

    private async Task<ServerSetting> SettingsAsync(string key)
    {
        await using WaveMpDbContext dbContext = CreateDbContext();
        return await dbContext.ServerSettings.AsNoTracking().SingleAsync(setting => setting.Key == key);
    }
}
