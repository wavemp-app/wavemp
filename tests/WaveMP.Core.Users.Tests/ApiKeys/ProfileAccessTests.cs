using AwesomeAssertions;
using WaveMP.Core.Users.ApiKeys;
using WaveMP.Core.Users.Permissions;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Users.Tests.ApiKeys;

[TestFixture]
public class ProfileAccessTests
{
    [Test]
    public void Of_AdminWithoutKey_HasTheRoleAndEveryPermission()
    {
        var access = ProfileAccess.Of(ApiKeyTestUsers.Admin());

        access.Role.Should().Be(UserRole.Admin);
        access.Permissions.Should().BeEquivalentTo(Enum.GetValues<ProfilePermission>());
        access.KeyPermissions.Should().BeNull();
    }

    [Test]
    public void Of_AdminKeyWithAdmin_KeepsTheRoleAndEveryPermission()
    {
        User admin = ApiKeyTestUsers.Admin();

        var access = ProfileAccess.Of(admin, Key(admin, ApiKeyPermission.Admin));

        access.Role.Should().Be(UserRole.Admin);
        access.Permissions.Should().BeEquivalentTo(Enum.GetValues<ProfilePermission>());
        access.KeyPermissions.Should().Equal(ApiKeyPermission.Admin);
    }

    [Test]
    public void Of_AdminKeyWithoutAdmin_ActsAsUserWithoutPermissions()
    {
        User admin = ApiKeyTestUsers.Admin();

        var access = ProfileAccess.Of(admin, Key(admin, ApiKeyPermission.ReadLibrary));

        access.Role.Should().Be(UserRole.User);
        access.Permissions.Should().BeEmpty();
        access.KeyPermissions.Should().Equal(ApiKeyPermission.ReadLibrary);
    }

    [Test]
    public void Of_AdminKeyWithUpload_MayOnlyImport()
    {
        User admin = ApiKeyTestUsers.Admin();

        var access = ProfileAccess.Of(admin, Key(admin, ApiKeyPermission.Upload));

        access.Role.Should().Be(UserRole.User);
        access.Permissions.Should().Equal(ProfilePermission.ImportFiles);
    }

    [Test]
    public void Of_KeyWithAdminOfProfileThatLostTheRole_ActsAsUser()
    {
        User listener = ApiKeyTestUsers.Listener();

        var access = ProfileAccess.Of(
            listener,
            Key(listener, ApiKeyPermission.Admin, ApiKeyPermission.ReadLibrary));

        access.Role.Should().Be(UserRole.User);
        access.Permissions.Should().BeEmpty();
        access.KeyPermissions.Should().Equal(ApiKeyPermission.ReadLibrary);
    }

    [Test]
    public void Of_KeyWithUploadOfProfileThatMayNoLongerImport_MayNotImport()
    {
        User listener = ApiKeyTestUsers.Listener(canImportFiles: false);

        var access = ProfileAccess.Of(listener, Key(listener, ApiKeyPermission.Upload));

        access.Permissions.Should().BeEmpty();
        access.KeyPermissions.Should().BeEmpty();
    }

    private static ApiKey Key(User user, params ApiKeyPermission[] permissions)
    {
        return new ApiKey
        {
            Id = Guid.CreateVersion7(),
            UserId = user.Id,
            Name = "Tool",
            Prefix = "wmp_abcdefgh",
            KeyHash = new string('0', ApiKey.HashLength),
            Permissions = [.. permissions],
            CreatedAt = DateTimeOffset.UnixEpoch,
        };
    }
}
