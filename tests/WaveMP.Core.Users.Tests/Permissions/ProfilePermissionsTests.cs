using AwesomeAssertions;
using WaveMP.Core.Users.Permissions;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Users.Tests.Permissions;

[TestFixture]
public class ProfilePermissionsTests
{
    [Test]
    public void Of_Admin_ReturnsEveryPermission()
    {
        IReadOnlyList<ProfilePermission> permissions = ProfilePermissions.Of(UserRole.Admin);

        permissions.Should().BeEquivalentTo(Enum.GetValues<ProfilePermission>());
    }

    [Test]
    public void Of_User_ReturnsNoPermission()
    {
        IReadOnlyList<ProfilePermission> permissions = ProfilePermissions.Of(UserRole.User);

        permissions.Should().BeEmpty();
    }

    [Test]
    public void Of_UserAllowedToImport_ReturnsOnlyImportFiles()
    {
        User user = new()
        {
            Name = "Guest",
            NormalizedName = "GUEST",
            Initials = "G",
            Color = "#123456",
            Role = UserRole.User,
            IsBuiltIn = false,
            CanImportFiles = true,
            CreatedAt = DateTimeOffset.UnixEpoch,
        };

        IReadOnlyList<ProfilePermission> permissions = ProfilePermissions.Of(user);

        permissions.Should().Equal(ProfilePermission.ImportFiles);
    }

    [Test]
    public void Of_AdminWithoutImportFlag_StillImportsFiles()
    {
        IReadOnlyList<ProfilePermission> permissions = ProfilePermissions.Of(UserRole.Admin, canImportFiles: false);

        permissions.Should().Contain(ProfilePermission.ImportFiles);
    }
}
