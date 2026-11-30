using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Data.Tests.Repositories;

[TestFixture]
[Category("Integration")]
public class ServiceKeyRepositoryTests : LibraryDatabaseTests
{
    private static readonly DateTimeOffset _now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    protected override string DatabaseName => "wavemp_tests_data_service_keys";

    [SetUp]
    public async Task ClearKeysAsync()
    {
        await using WaveMpDbContext dbContext = CreateDbContext();
        await dbContext.ServiceKeys.ExecuteDeleteAsync();
    }

    [Test]
    public async Task SaveAsync_KeysOfTheServer_AddsThemOnceAndReplacesThemLater()
    {
        ServiceKey first = await CreateRepository().SaveAsync(null, ExternalService.FanartTv, "first", _now);
        await CreateRepository().SetTestResultAsync(
            null,
            ExternalService.FanartTv,
            _now,
            ServiceKeyTestResult.Working,
            _now);

        ServiceKey second = await CreateRepository().SaveAsync(
            null,
            ExternalService.FanartTv,
            "second",
            _now.AddMinutes(1));

        second.Id.Should().Be(first.Id);
        second.ProtectedValues.Should().Be("second");
        second.UpdatedAt.Should().Be(_now.AddMinutes(1));
        second.TestResult.Should().BeNull();
        second.TestedAt.Should().BeNull();
        (await CreateRepository().ListAsync(null)).Should().ContainSingle();
    }

    [Test]
    public async Task SaveAsync_SameServiceForServerAndProfiles_KeepsThemApart()
    {
        User user = await AddUserAsync();
        User other = await AddUserAsync();

        await CreateRepository().SaveAsync(null, ExternalService.LastFm, "server", _now);
        await CreateRepository().SaveAsync(user.Id, ExternalService.LastFm, "user", _now);
        await CreateRepository().SaveAsync(other.Id, ExternalService.LastFm, "other", _now);

        (await CreateRepository().FindAsync(null, ExternalService.LastFm))!.ProtectedValues.Should().Be("server");
        (await CreateRepository().FindAsync(user.Id, ExternalService.LastFm))!.ProtectedValues.Should().Be("user");
        (await CreateRepository().ListAsync(other.Id)).Should().ContainSingle()
            .Which.ProtectedValues.Should().Be("other");
        (await CreateRepository().DeleteAsync(user.Id, ExternalService.LastFm)).Should().BeTrue();
        (await CreateRepository().FindAsync(null, ExternalService.LastFm)).Should().NotBeNull();
        (await CreateRepository().FindAsync(other.Id, ExternalService.LastFm)).Should().NotBeNull();
    }

    [Test]
    public async Task SaveAsync_UnknownProfile_Throws()
    {
        Func<Task> save = () => CreateRepository().SaveAsync(Guid.NewGuid(), ExternalService.LastFm, "x", _now);

        await save.Should().ThrowAsync<UserNotFoundException>();
    }

    [Test]
    public async Task DeleteProfile_RemovesItsKeysOnly()
    {
        User user = await AddUserAsync();
        await CreateRepository().SaveAsync(null, ExternalService.LastFm, "server", _now);
        await CreateRepository().SaveAsync(user.Id, ExternalService.LastFm, "user", _now);

        await using (WaveMpDbContext dbContext = CreateDbContext())
        {
            await dbContext.Users.Where(stored => stored.Id == user.Id).ExecuteDeleteAsync();
        }

        (await CreateRepository().FindAsync(user.Id, ExternalService.LastFm)).Should().BeNull();
        (await CreateRepository().FindAsync(null, ExternalService.LastFm)).Should().NotBeNull();
    }

    [Test]
    public async Task DeleteAsync_NothingStored_IsFalse()
    {
        (await CreateRepository().DeleteAsync(null, ExternalService.FanartTv)).Should().BeFalse();
    }

    [Test]
    public async Task SetTestResultAsync_ValuesChangedInTheMeantime_RecordsNothing()
    {
        await CreateRepository().SaveAsync(null, ExternalService.FanartTv, "first", _now);
        await CreateRepository().SaveAsync(null, ExternalService.FanartTv, "second", _now.AddMinutes(1));

        bool recorded = await CreateRepository().SetTestResultAsync(
            null,
            ExternalService.FanartTv,
            _now,
            ServiceKeyTestResult.Rejected,
            _now.AddMinutes(2));

        recorded.Should().BeFalse();
        (await CreateRepository().FindAsync(null, ExternalService.FanartTv))!.TestResult.Should().BeNull();
    }

    [Test]
    public async Task SetTestResultAsync_SameValues_RecordsTheResult()
    {
        await CreateRepository().SaveAsync(null, ExternalService.FanartTv, "first", _now);

        bool recorded = await CreateRepository().SetTestResultAsync(
            null,
            ExternalService.FanartTv,
            _now,
            ServiceKeyTestResult.Rejected,
            _now.AddMinutes(2));

        recorded.Should().BeTrue();
        ServiceKey stored = (await CreateRepository().FindAsync(null, ExternalService.FanartTv))!;
        stored.TestResult.Should().Be(ServiceKeyTestResult.Rejected);
        stored.TestedAt.Should().Be(_now.AddMinutes(2));
    }

    private ServiceKeyRepository CreateRepository()
    {
        return new ServiceKeyRepository(CreateDbContext());
    }

    private async Task<User> AddUserAsync()
    {
        string name = "Owner " + Guid.NewGuid().ToString("N")[..8];
        User user = new()
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            NormalizedName = name.ToUpperInvariant(),
            Initials = "O",
            Color = "#336699",
            Role = UserRole.User,
            IsBuiltIn = false,
            CreatedAt = _now,
        };
        await using WaveMpDbContext dbContext = CreateDbContext();
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        return user;
    }
}
