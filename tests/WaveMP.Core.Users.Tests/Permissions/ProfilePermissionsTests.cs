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
}
