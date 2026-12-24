using AwesomeAssertions;
using WaveMP.Core.Users.ApiKeys;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Users.Tests.ApiKeys;

[TestFixture]
public class ApiKeyPermissionsTests
{
    [Test]
    public void GrantableBy_Admin_ReturnsEveryPermission()
    {
        IReadOnlyList<ApiKeyPermission> permissions = ApiKeyPermissions.GrantableBy(ApiKeyTestUsers.Admin());

        permissions.Should().Equal(Enum.GetValues<ApiKeyPermission>());
    }

    [Test]
    public void GrantableBy_Listener_ReturnsReadPlaybackAndCollection()
    {
        IReadOnlyList<ApiKeyPermission> permissions = ApiKeyPermissions.GrantableBy(ApiKeyTestUsers.Listener());

        permissions.Should().Equal(
            ApiKeyPermission.ReadLibrary,
            ApiKeyPermission.ControlPlayback,
            ApiKeyPermission.ManageCollection);
    }

    [Test]
    public void GrantableBy_ListenerAllowedToImport_AddsUpload()
    {
        IReadOnlyList<ApiKeyPermission> permissions =
            ApiKeyPermissions.GrantableBy(ApiKeyTestUsers.Listener(canImportFiles: true));

        permissions.Should().Equal(
            ApiKeyPermission.ReadLibrary,
            ApiKeyPermission.ControlPlayback,
            ApiKeyPermission.ManageCollection,
            ApiKeyPermission.Upload);
    }

    [Test]
    public void Effective_RepeatedAndUnorderedPermissions_ReturnsEachOnceInOrder()
    {
        IReadOnlyList<ApiKeyPermission> permissions = ApiKeyPermissions.Effective(
            [ApiKeyPermission.Admin, ApiKeyPermission.ReadLibrary, ApiKeyPermission.Admin],
            ApiKeyTestUsers.Admin());

        permissions.Should().Equal(ApiKeyPermission.ReadLibrary, ApiKeyPermission.Admin);
    }

    [Test]
    public void Effective_ProfileLostTheAdminRole_DropsAdmin()
    {
        IReadOnlyList<ApiKeyPermission> permissions = ApiKeyPermissions.Effective(
            [ApiKeyPermission.ReadLibrary, ApiKeyPermission.Admin],
            ApiKeyTestUsers.Listener());

        permissions.Should().Equal(ApiKeyPermission.ReadLibrary);
    }

    [Test]
    public void Effective_ProfileMayNoLongerImport_DropsUpload()
    {
        IReadOnlyList<ApiKeyPermission> permissions = ApiKeyPermissions.Effective(
            [ApiKeyPermission.Upload],
            ApiKeyTestUsers.Listener(canImportFiles: false));

        permissions.Should().BeEmpty();
    }
}
