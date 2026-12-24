using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Repositories;

[TestFixture]
[Category("Integration")]
public class ApiKeyRepositoryTests : LibraryDatabaseTests
{
    private static readonly DateTimeOffset _start = new(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);

    // The sessions of the keys expire long after the sessions of profile selections.
    private static readonly DateTimeOffset _keyExpiry = new(9999, 1, 1, 0, 0, 0, TimeSpan.Zero);

    protected override string DatabaseName => "wavemp_tests_data_api_keys";

    [Test]
    public async Task AddAsync_ExistingUser_AddsTheKeyWithItsSession()
    {
        User user = await AddUserAsync();
        (ApiKey key, Session session) = NewKey(
            user.Id,
            "hash-a",
            ApiKeyPermission.ReadLibrary,
            ApiKeyPermission.Upload);

        bool added = await CreateRepository().AddAsync(key, session, maxKeysPerUser: 5);

        added.Should().BeTrue();
        ApiKey found = (await CreateRepository().FindByHashAsync(key.KeyHash))!;
        found.Id.Should().Be(key.Id);
        found.User!.Id.Should().Be(user.Id);
        found.Permissions.Should().Equal(ApiKeyPermission.ReadLibrary, ApiKeyPermission.Upload);
        Session active = (await new SessionRepository(CreateDbContext()).FindActiveAsync(key.Id, _start))!;
        active.ApiKey!.Id.Should().Be(key.Id);
        active.ExpiresAt.Should().Be(_keyExpiry);
    }

    [Test]
    public async Task AddAsync_UserAtTheLimit_AddsNothing()
    {
        User user = await AddUserAsync();
        (ApiKey first, Session firstSession) = NewKey(user.Id, "hash-b1");
        (ApiKey second, Session secondSession) = NewKey(user.Id, "hash-b2");
        await CreateRepository().AddAsync(first, firstSession, maxKeysPerUser: 1);

        bool added = await CreateRepository().AddAsync(second, secondSession, maxKeysPerUser: 1);

        added.Should().BeFalse();
        (await CreateRepository().FindAsync(second.Id)).Should().BeNull();
        (await new SessionRepository(CreateDbContext()).FindActiveAsync(second.Id, _start)).Should().BeNull();
    }

    [Test]
    public async Task AddAsync_DeletedUser_ThrowsUserNotFound()
    {
        User user = await AddUserAsync();
        await using (WaveMpDbContext dbContext = CreateDbContext())
        {
            await dbContext.Users.Where(candidate => candidate.Id == user.Id).ExecuteDeleteAsync();
        }

        (ApiKey key, Session session) = NewKey(user.Id, "hash-c");
        Func<Task> add = () => CreateRepository().AddAsync(key, session, maxKeysPerUser: 5);

        (await add.Should().ThrowAsync<UserNotFoundException>()).Which.UserId.Should().Be(user.Id);
    }

    [Test]
    public async Task DeleteAsync_KeyOfTheUser_RemovesTheKeyAndItsSession()
    {
        User user = await AddUserAsync();
        (ApiKey key, Session session) = NewKey(user.Id, "hash-d");
        await CreateRepository().AddAsync(key, session, maxKeysPerUser: 5);

        bool deleted = await CreateRepository().DeleteAsync(key.Id, user.Id);

        deleted.Should().BeTrue();
        (await CreateRepository().FindAsync(key.Id)).Should().BeNull();
        (await new SessionRepository(CreateDbContext()).FindActiveAsync(key.Id, _start)).Should().BeNull();
    }

    [Test]
    public async Task DeleteAsync_KeyOfAnotherUser_KeepsIt()
    {
        User owner = await AddUserAsync();
        User other = await AddUserAsync();
        (ApiKey key, Session session) = NewKey(owner.Id, "hash-e");
        await CreateRepository().AddAsync(key, session, maxKeysPerUser: 5);

        bool deleted = await CreateRepository().DeleteAsync(key.Id, other.Id);

        deleted.Should().BeFalse();
        (await CreateRepository().FindAsync(key.Id)).Should().NotBeNull();
    }

    [Test]
    public async Task DeleteAsync_SessionOfAProfileSelection_KeepsIt()
    {
        User user = await AddUserAsync();
        Session selection = NewSelection(user.Id);
        await new SessionRepository(CreateDbContext()).AddAsync(selection);

        bool deleted = await CreateRepository().DeleteAsync(selection.Id);

        deleted.Should().BeFalse();
        (await new SessionRepository(CreateDbContext()).FindActiveAsync(selection.Id, _start)).Should().NotBeNull();
    }

    [Test]
    public async Task DeleteForUserAsync_OfTheSessions_KeepsTheKeys()
    {
        User user = await AddUserAsync();
        (ApiKey key, Session session) = NewKey(user.Id, "hash-f");
        await CreateRepository().AddAsync(key, session, maxKeysPerUser: 5);
        Session selection = NewSelection(user.Id);
        await new SessionRepository(CreateDbContext()).AddAsync(selection);

        int ended = await new SessionRepository(CreateDbContext()).DeleteForUserAsync(user.Id);

        ended.Should().Be(1);
        (await CreateRepository().FindAsync(key.Id)).Should().NotBeNull();
        (await new SessionRepository(CreateDbContext()).FindActiveAsync(selection.Id, _start)).Should().BeNull();
    }

    [Test]
    public async Task DeletingTheUser_RemovesItsKeys()
    {
        User user = await AddUserAsync();
        (ApiKey key, Session session) = NewKey(user.Id, "hash-g");
        await CreateRepository().AddAsync(key, session, maxKeysPerUser: 5);

        await using (WaveMpDbContext dbContext = CreateDbContext())
        {
            await dbContext.Users.Where(candidate => candidate.Id == user.Id).ExecuteDeleteAsync();
        }

        (await CreateRepository().FindAsync(key.Id)).Should().BeNull();
    }

    [Test]
    public async Task TouchAsync_WritesTheLastUseAtMostOncePerInterval()
    {
        User user = await AddUserAsync();
        (ApiKey key, Session session) = NewKey(user.Id, "hash-h");
        await CreateRepository().AddAsync(key, session, maxKeysPerUser: 5);
        var interval = TimeSpan.FromMinutes(1);

        await CreateRepository().TouchAsync(key.Id, _start, interval);
        await CreateRepository().TouchAsync(key.Id, _start.AddSeconds(30), interval);
        DateTimeOffset? afterSecond = (await CreateRepository().FindAsync(key.Id))!.LastUsedAt;
        await CreateRepository().TouchAsync(key.Id, _start.AddMinutes(2), interval);

        afterSecond.Should().Be(_start);
        (await CreateRepository().FindAsync(key.Id))!.LastUsedAt.Should().Be(_start.AddMinutes(2));
    }

    [Test]
    public async Task ListAsync_ByUserOrForAll_SortsByProfileThenNewestFirst()
    {
        User anna = await AddUserAsync("Anna " + Guid.NewGuid().ToString("N")[..8]);
        User zoe = await AddUserAsync("Zoe " + Guid.NewGuid().ToString("N")[..8]);
        (ApiKey zoeKey, Session zoeSession) = NewKey(zoe.Id, "hash-i1", createdAt: _start);
        (ApiKey annaOld, Session annaOldSession) = NewKey(anna.Id, "hash-i2", createdAt: _start);
        (ApiKey annaNew, Session annaNewSession) = NewKey(anna.Id, "hash-i3", createdAt: _start.AddHours(1));
        await CreateRepository().AddAsync(zoeKey, zoeSession, maxKeysPerUser: 5);
        await CreateRepository().AddAsync(annaOld, annaOldSession, maxKeysPerUser: 5);
        await CreateRepository().AddAsync(annaNew, annaNewSession, maxKeysPerUser: 5);

        Page<ApiKey> own = await CreateRepository().ListAsync(anna.Id, 0, 10);
        Page<ApiKey> all = await CreateRepository().ListAsync(null, 0, 10);
        Page<ApiKey> second = await CreateRepository().ListAsync(null, 1, 1);

        own.Items.Select(key => key.Id).Should().Equal(annaNew.Id, annaOld.Id);
        own.Total.Should().Be(2);
        all.Items.Select(key => key.Id).Should().ContainInOrder(annaNew.Id, annaOld.Id, zoeKey.Id);
        all.Items.Should().OnlyContain(key => key.User != null);
        second.Items.Should().ContainSingle();
        second.Total.Should().Be(all.Total);
    }

    private ApiKeyRepository CreateRepository()
    {
        return new ApiKeyRepository(CreateDbContext());
    }

    private static (ApiKey Key, Session Session) NewKey(
        Guid userId,
        string hash,
        ApiKeyPermission permission = ApiKeyPermission.ReadLibrary,
        ApiKeyPermission? second = null,
        DateTimeOffset? createdAt = null)
    {
        var id = Guid.CreateVersion7();
        ApiKey key = new()
        {
            Id = id,
            UserId = userId,
            Name = "Tool",
            Prefix = "wmp_abcdefgh",
            KeyHash = hash.PadRight(ApiKey.HashLength, '0'),
            Permissions = second is { } other ? [permission, other] : [permission],
            CreatedAt = createdAt ?? _start,
        };
        Session session = new()
        {
            Id = id,
            UserId = userId,
            CreatedAt = createdAt ?? _start,
            ExpiresAt = _keyExpiry,
        };
        return (key, session);
    }

    private static Session NewSelection(Guid userId)
    {
        return new Session
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            CreatedAt = _start,
            ExpiresAt = _start.AddDays(1),
        };
    }

    private async Task<User> AddUserAsync(string? name = null)
    {
        LibrarySeed seed = new();
        User user = seed.User(name);
        await SaveAsync(seed);
        return user;
    }
}
