using AwesomeAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using WaveMP.Core.Users.ApiKeys;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Users.Tests.ApiKeys;

[TestFixture]
public class ApiKeyServiceTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);

    private IApiKeyRepository _keys = null!;
    private IUserRepository _users = null!;
    private ApiKeyService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _keys = Substitute.For<IApiKeyRepository>();
        _users = Substitute.For<IUserRepository>();
        _keys.AddAsync(Arg.Any<ApiKey>(), Arg.Any<Session>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(true);
        TimeProvider timeProvider = Substitute.For<TimeProvider>();
        timeProvider.GetUtcNow().Returns(_now);
        _service = new ApiKeyService(_keys, _users, timeProvider);
    }

    [Test]
    public async Task CreateAsync_ValidKey_StoresOnlyTheHashWithASessionThatDoesNotExpire()
    {
        User user = Known(ApiKeyTestUsers.Listener());
        ApiKey? stored = null;
        Session? session = null;
        await _keys.AddAsync(
            Arg.Do<ApiKey>(key => stored = key),
            Arg.Do<Session>(value => session = value),
            ApiKeyLimits.MaxKeysPerProfile,
            Arg.Any<CancellationToken>());

        ApiKeyCreateResult result = await _service.CreateAsync(new CreateApiKeyCommand(
            user.Id,
            "  n8n  ",
            [ApiKeyPermission.ManageCollection, ApiKeyPermission.ReadLibrary]));

        result.Status.Should().Be(ApiKeyCreateStatus.Created);
        string secret = result.Secret!;
        ApiKeySecrets.HasValidForm(secret).Should().BeTrue();
        stored!.KeyHash.Should().Be(ApiKeySecrets.Hash(secret));
        stored.Prefix.Should().Be(secret[..ApiKeySecrets.VisibleLength]);
        stored.Name.Should().Be("n8n");
        stored.Permissions.Should().Equal(ApiKeyPermission.ReadLibrary, ApiKeyPermission.ManageCollection);
        stored.CreatedAt.Should().Be(_now);
        session!.Id.Should().Be(stored.Id);
        session.UserId.Should().Be(user.Id);
        session.ExpiresAt.Should().Be(ApiKeyLimits.SessionExpiresAt);
        result.Key!.Id.Should().Be(stored.Id);
        result.Key.UserName.Should().Be(user.Name);
        result.Key.Prefix.Should().Be(stored.Prefix);
    }

    [Test]
    public async Task CreateAsync_PermissionTheProfileMayNotGrant_IsRejected()
    {
        User user = Known(ApiKeyTestUsers.Listener());

        ApiKeyCreateResult result = await _service.CreateAsync(
            new CreateApiKeyCommand(user.Id, "Tool", [ApiKeyPermission.ReadLibrary, ApiKeyPermission.Admin]));

        result.Status.Should().Be(ApiKeyCreateStatus.Invalid);
        result.Error.Should().Be(new ApiKeyValidationError("permissions", ApiKeyValidationCode.InvalidValue));
        await _keys.DidNotReceiveWithAnyArgs().AddAsync(default!, default!, default, default);
    }

    [Test]
    public async Task CreateAsync_PermissionMoreThanOnce_IsRejected()
    {
        User user = Known(ApiKeyTestUsers.Admin());

        ApiKeyCreateResult result = await _service.CreateAsync(
            new CreateApiKeyCommand(user.Id, "Tool", [ApiKeyPermission.ReadLibrary, ApiKeyPermission.ReadLibrary]));

        result.Status.Should().Be(ApiKeyCreateStatus.Invalid);
        result.Error.Should().Be(new ApiKeyValidationError("permissions", ApiKeyValidationCode.Duplicate));
        await _keys.DidNotReceiveWithAnyArgs().AddAsync(default!, default!, default, default);
    }

    [Test]
    public void MaxPermissions_Always_IsTheNumberOfPermissions()
    {
        ApiKeyLimits.MaxPermissions.Should().Be(Enum.GetValues<ApiKeyPermission>().Length);
    }

    [Test]
    public async Task CreateAsync_UploadOfProfileThatMayImport_IsCreated()
    {
        User user = Known(ApiKeyTestUsers.Listener(canImportFiles: true));

        ApiKeyCreateResult result = await _service.CreateAsync(
            new CreateApiKeyCommand(user.Id, "Uploader", [ApiKeyPermission.Upload]));

        result.Status.Should().Be(ApiKeyCreateStatus.Created);
        result.Key!.Permissions.Should().Equal(ApiKeyPermission.Upload);
    }

    [TestCase(null, ApiKeyValidationCode.Required)]
    [TestCase("   ", ApiKeyValidationCode.Required)]
    [TestCase("Tab\tName", ApiKeyValidationCode.InvalidFormat)]
    public async Task CreateAsync_InvalidName_IsRejected(string? name, ApiKeyValidationCode code)
    {
        User user = Known(ApiKeyTestUsers.Admin());

        ApiKeyCreateResult result = await _service.CreateAsync(
            new CreateApiKeyCommand(user.Id, name, [ApiKeyPermission.ReadLibrary]));

        result.Status.Should().Be(ApiKeyCreateStatus.Invalid);
        result.Error!.Field.Should().Be("name");
        result.Error.Code.Should().Be(code);
    }

    [Test]
    public async Task CreateAsync_NameLongerThanTheLimit_IsRejectedWithTheLimit()
    {
        User user = Known(ApiKeyTestUsers.Admin());

        ApiKeyCreateResult result = await _service.CreateAsync(new CreateApiKeyCommand(
            user.Id,
            new string('a', ApiKeyLimits.NameMaxLength + 1),
            [ApiKeyPermission.ReadLibrary]));

        result.Error.Should().Be(new ApiKeyValidationError(
            "name",
            ApiKeyValidationCode.MaxLength,
            Max: ApiKeyLimits.NameMaxLength));
    }

    [Test]
    public async Task CreateAsync_NoPermission_IsRejected()
    {
        User user = Known(ApiKeyTestUsers.Admin());

        ApiKeyCreateResult result = await _service.CreateAsync(new CreateApiKeyCommand(user.Id, "Tool", []));

        result.Error.Should().Be(new ApiKeyValidationError("permissions", ApiKeyValidationCode.MinItems, Min: 1));
    }

    [Test]
    public async Task CreateAsync_LimitReached_ReturnsLimitReached()
    {
        User user = Known(ApiKeyTestUsers.Admin());
        _keys.AddAsync(Arg.Any<ApiKey>(), Arg.Any<Session>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(false);

        ApiKeyCreateResult result = await _service.CreateAsync(
            new CreateApiKeyCommand(user.Id, "Tool", [ApiKeyPermission.ReadLibrary]));

        result.Status.Should().Be(ApiKeyCreateStatus.LimitReached);
        result.Secret.Should().BeNull();
    }

    [Test]
    public async Task CreateAsync_UnknownProfile_ReturnsUserNotFound()
    {
        ApiKeyCreateResult result = await _service.CreateAsync(
            new CreateApiKeyCommand(Guid.NewGuid(), "Tool", [ApiKeyPermission.ReadLibrary]));

        result.Status.Should().Be(ApiKeyCreateStatus.UserNotFound);
    }

    [Test]
    public async Task CreateAsync_ProfileDeletedMeanwhile_ReturnsUserNotFound()
    {
        User user = Known(ApiKeyTestUsers.Admin());
        _keys.AddAsync(Arg.Any<ApiKey>(), Arg.Any<Session>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new UserNotFoundException(user.Id));

        ApiKeyCreateResult result = await _service.CreateAsync(
            new CreateApiKeyCommand(user.Id, "Tool", [ApiKeyPermission.ReadLibrary]));

        result.Status.Should().Be(ApiKeyCreateStatus.UserNotFound);
    }

    [Test]
    public async Task AuthenticateAsync_KnownKey_ReturnsTheLimitedAccessAndRecordsTheUse()
    {
        User admin = ApiKeyTestUsers.Admin();
        string secret = ApiKeySecrets.Generate();
        ApiKey key = StoredKey(admin, secret, ApiKeyPermission.ReadLibrary);
        _keys.FindByHashAsync(ApiKeySecrets.Hash(secret), Arg.Any<CancellationToken>()).Returns(key);

        ApiKeyIdentity? identity = await _service.AuthenticateAsync(secret);

        identity!.KeyId.Should().Be(key.Id);
        identity.User.Should().BeSameAs(admin);
        identity.Access.Role.Should().Be(UserRole.User);
        identity.Access.KeyPermissions.Should().Equal(ApiKeyPermission.ReadLibrary);
        await _keys.Received(1).TouchAsync(key.Id, _now, ApiKeyLimits.LastUseInterval, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task AuthenticateAsync_UnknownKey_ReturnsNull()
    {
        ApiKeyIdentity? identity = await _service.AuthenticateAsync(ApiKeySecrets.Generate());

        identity.Should().BeNull();
        await _keys.DidNotReceiveWithAnyArgs().TouchAsync(default, default, default, default);
    }

    [Test]
    public async Task AuthenticateAsync_FoundKeyWithAnotherHash_ReturnsNull()
    {
        // The service compares the hash itself in constant time and does not rely on the lookup of the database,
        // e.g. a lookup that ignores case.
        User admin = ApiKeyTestUsers.Admin();
        string secret = ApiKeySecrets.Generate();
        ApiKey key = StoredKey(admin, secret, ApiKeyPermission.ReadLibrary);
        key.KeyHash = key.KeyHash.ToUpperInvariant();
        _keys.FindByHashAsync(ApiKeySecrets.Hash(secret), Arg.Any<CancellationToken>()).Returns(key);

        ApiKeyIdentity? identity = await _service.AuthenticateAsync(secret);

        identity.Should().BeNull();
        await _keys.DidNotReceiveWithAnyArgs().TouchAsync(default, default, default, default);
    }

    [Test]
    public async Task AuthenticateAsync_TextOfAnotherForm_DoesNotLookItUp()
    {
        ApiKeyIdentity? identity = await _service.AuthenticateAsync("not-a-key");

        identity.Should().BeNull();
        await _keys.DidNotReceiveWithAnyArgs().FindByHashAsync(default!, default);
    }

    [Test]
    public async Task ListAsync_KeysOfAProfileThatLostTheAdminRole_ShowWhatTheyAllowNow()
    {
        User listener = ApiKeyTestUsers.Listener();
        ApiKey key = StoredKey(
            listener,
            ApiKeySecrets.Generate(),
            ApiKeyPermission.ReadLibrary,
            ApiKeyPermission.Admin);
        _keys.ListAsync(listener.Id, 0, 20, Arg.Any<CancellationToken>()).Returns(new Page<ApiKey>([key], 0, 20, 1));

        Page<ApiKeyView> page = await _service.ListAsync(listener.Id, 0, 20);

        page.Total.Should().Be(1);
        page.Items.Single().Permissions.Should().Equal(ApiKeyPermission.ReadLibrary);
        page.Items.Single().UserName.Should().Be(listener.Name);
    }

    [Test]
    public async Task GetAsync_KeyOfAnotherProfile_ReturnsNull()
    {
        User admin = ApiKeyTestUsers.Admin();
        ApiKey key = StoredKey(admin, ApiKeySecrets.Generate(), ApiKeyPermission.ReadLibrary);
        _keys.FindAsync(key.Id, Arg.Any<CancellationToken>()).Returns(key);

        (await _service.GetAsync(key.Id, Guid.NewGuid())).Should().BeNull();
        (await _service.GetAsync(key.Id, admin.Id))!.Id.Should().Be(key.Id);
        (await _service.GetAsync(key.Id))!.Id.Should().Be(key.Id);
    }

    [Test]
    public async Task ListGrantableAsync_UnknownProfile_ReturnsNull()
    {
        (await _service.ListGrantableAsync(Guid.NewGuid())).Should().BeNull();
    }

    private User Known(User user)
    {
        _users.FindAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        return user;
    }

    private static ApiKey StoredKey(User user, string secret, params ApiKeyPermission[] permissions)
    {
        return new ApiKey
        {
            Id = Guid.CreateVersion7(),
            UserId = user.Id,
            User = user,
            Name = "Tool",
            Prefix = ApiKeySecrets.VisiblePart(secret),
            KeyHash = ApiKeySecrets.Hash(secret),
            Permissions = [.. permissions],
            CreatedAt = _now,
        };
    }
}
