using AwesomeAssertions;
using Microsoft.AspNetCore.Authorization;
using WaveMP.Data.Entities;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.Tests.ApiKeys;

[TestFixture]
public class ApiKeyEndpointsTests
{
    [TestCase("GET", ApiKeyPermission.ReadLibrary)]
    [TestCase("HEAD", ApiKeyPermission.ReadLibrary)]
    [TestCase("POST", ApiKeyPermission.ManageCollection)]
    [TestCase("PUT", ApiKeyPermission.ManageCollection)]
    [TestCase("PATCH", ApiKeyPermission.ManageCollection)]
    [TestCase("DELETE", ApiKeyPermission.ManageCollection)]
    public void RequiredPermission_EndpointOfTheLibrary_DependsOnTheMethod(string method, ApiKeyPermission expected)
    {
        ApiKeyPermission? permission = ApiKeyEndpoints.RequiredPermission(
            [new AuthorizeAttribute(), new ApiKeyByMethodAttribute()],
            method);

        permission.Should().Be(expected);
    }

    [TestCase("GET")]
    [TestCase("DELETE")]
    public void RequiredPermission_EndpointOfTheAdministration_NeedsAdmin(string method)
    {
        ApiKeyPermission? permission = ApiKeyEndpoints.RequiredPermission(
            [new AuthorizeAttribute(), new AuthorizeAttribute(AuthorizationPolicies.Admin)],
            method);

        permission.Should().Be(ApiKeyPermission.Admin);
    }

    [Test]
    public void RequiredPermission_Import_NeedsUpload()
    {
        ApiKeyPermission? permission = ApiKeyEndpoints.RequiredPermission(
            [new AuthorizeAttribute(AuthorizationPolicies.ImportFiles)],
            "POST");

        permission.Should().Be(ApiKeyPermission.Upload);
    }

    [Test]
    public void RequiredPermission_ImportForAdminsOnly_NeedsAdmin()
    {
        ApiKeyPermission? permission = ApiKeyEndpoints.RequiredPermission(
            [
                new AuthorizeAttribute(AuthorizationPolicies.ImportFiles),
                new AuthorizeAttribute(AuthorizationPolicies.Admin),
            ],
            "DELETE");

        permission.Should().Be(ApiKeyPermission.Admin);
    }

    [Test]
    public void RequiredPermission_AttributeOfTheAction_WinsOverTheController()
    {
        ApiKeyPermission? permission = ApiKeyEndpoints.RequiredPermission(
            [
                new AuthorizeAttribute(),
                new ApiKeyPermissionAttribute(ApiKeyPermission.ControlPlayback),
                new ApiKeyPermissionAttribute(ApiKeyPermission.ReadLibrary),
            ],
            "POST");

        permission.Should().Be(ApiKeyPermission.ReadLibrary);
    }

    [Test]
    public void RequiredPermission_AttributeOnAnAdminEndpoint_WinsOverThePolicy()
    {
        ApiKeyPermission? permission = ApiKeyEndpoints.RequiredPermission(
            [
                new AuthorizeAttribute(AuthorizationPolicies.Admin),
                new ApiKeyPermissionAttribute(ApiKeyPermission.ControlPlayback),
            ],
            "GET");

        permission.Should().Be(ApiKeyPermission.ControlPlayback);
    }

    [Test]
    public void RequiredPermission_EndpointWithoutApiKeys_ReturnsNull()
    {
        ApiKeyPermission? permission = ApiKeyEndpoints.RequiredPermission(
            [new AuthorizeAttribute(), new NoApiKeyAttribute()],
            "GET");

        permission.Should().BeNull();
    }
}
