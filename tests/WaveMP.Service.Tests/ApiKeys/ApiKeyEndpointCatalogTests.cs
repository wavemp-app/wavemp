using System.Reflection;
using AwesomeAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using WaveMP.Data.Entities;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Controllers;

namespace WaveMP.Service.Tests.ApiKeys;

/// <summary>
/// The permission of a personal API key every endpoint of the controllers needs, compared with the reviewed list in
/// <c>ApiKeyEndpointPermissions.txt</c>: a new endpoint, or a changed permission, fails until the list names it, so
/// what a key may do is always a decision and never an accident.
/// </summary>
[TestFixture]
public class ApiKeyEndpointCatalogTests
{
    private const string CatalogFile = "ApiKeyEndpointPermissions.txt";
    private const string NoKey = "None";
    private const string Anonymous = "Anonymous";

    [Test]
    public void Endpoints_Always_NeedThePermissionOfTheReviewedList()
    {
        string[] expected = [.. File.ReadAllLines(CatalogPath()).Where(line => line.Length > 0 && line[0] != '#')];

        string[] actual = [.. Catalog()];

        actual.Except(expected).Should().BeEmpty(
            "every endpoint and its permission must be listed in {0}; the list of the code is:{1}{2}",
            CatalogFile,
            Environment.NewLine,
            string.Join(Environment.NewLine, actual));
        expected.Except(actual).Should().BeEmpty("{0} must not list endpoints that do not exist", CatalogFile);
    }

    /// <summary>
    /// A key never manages keys, sessions, PINs, profiles, roles or the accounts of other services, whatever its
    /// permissions: otherwise a key could give itself more than it was given, or outlive its revocation.
    /// </summary>
    [TestCase("GET api/v1/me/api-keys")]
    [TestCase("POST api/v1/me/api-keys")]
    [TestCase("DELETE api/v1/me/api-keys/{id:guid}")]
    [TestCase("GET api/v1/api-keys")]
    [TestCase("DELETE api/v1/api-keys/{id:guid}")]
    [TestCase("GET api/v1/sessions/current")]
    [TestCase("DELETE api/v1/sessions/current")]
    [TestCase("PUT api/v1/me/pin")]
    [TestCase("DELETE api/v1/me/pin")]
    [TestCase("POST api/v1/users")]
    [TestCase("PATCH api/v1/users/{id:guid}")]
    [TestCase("DELETE api/v1/users/{id:guid}")]
    [TestCase("DELETE api/v1/users/{id:guid}/pin")]
    [TestCase("PATCH api/v1/me/subsonic")]
    [TestCase("POST api/v1/me/subsonic/password")]
    [TestCase("PUT api/v1/me/scrobbling/{service}")]
    [TestCase("DELETE api/v1/me/scrobbling/{service}")]
    [TestCase("PUT api/v1/me/service-keys/{service}")]
    [TestCase("DELETE api/v1/me/service-keys/{service}")]
    [TestCase("GET api/v1/me/spotify/authorization")]
    [TestCase("PUT api/v1/me/spotify/connection")]
    [TestCase("DELETE api/v1/me/spotify/connection")]
    [TestCase("GET api/v1/me/youtube/authorization")]
    [TestCase("PUT api/v1/me/youtube/connection")]
    [TestCase("DELETE api/v1/me/youtube/connection")]
    [TestCase("GET api/v1/me/apple-music/developer-token")]
    [TestCase("PUT api/v1/me/media-servers/{kind}")]
    [TestCase("DELETE api/v1/me/media-servers/{kind}")]
    [TestCase("POST api/v1/image-downloads")]
    public void Endpoint_OfAccessOrAccounts_NeverAcceptsApiKeys(string endpoint)
    {
        string[] catalog = [.. Catalog()];

        catalog.Should().Contain($"{endpoint} {NoKey}");
    }

    [Test]
    public void RequiredPermission_EndpointWithoutClassification_ReturnsNull()
    {
        ApiKeyPermission? permission = ApiKeyEndpoints.RequiredPermission([new AuthorizeAttribute()], "GET");

        permission.Should().BeNull();
    }

    /// <summary>
    /// One line per endpoint: method, route template and the permission (<see cref="NoKey"/> for endpoints that never
    /// accept keys, <see cref="Anonymous"/> for endpoints without authentication), sorted.
    /// </summary>
    private static IEnumerable<string> Catalog()
    {
        IEnumerable<Type> controllers = typeof(HealthController).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(ControllerBase)) && !type.IsAbstract);
        List<string> lines = [];
        foreach (Type controller in controllers)
        {
            object[] controllerMetadata = controller.GetCustomAttributes(inherit: true);
            string? prefix = controller.GetCustomAttribute<RouteAttribute>(inherit: true)?.Template;
            foreach (MethodInfo action in controller.GetMethods(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            {
                object[] metadata = [.. controllerMetadata, .. action.GetCustomAttributes(inherit: true)];
                bool anonymous = metadata.OfType<IAllowAnonymous>().Any();
                foreach (HttpMethodAttribute route in action.GetCustomAttributes<HttpMethodAttribute>())
                {
                    string template = Combine(prefix, route.Template);
                    foreach (string method in route.HttpMethods)
                    {
                        string permission = anonymous
                            ? Anonymous
                            : ApiKeyEndpoints.RequiredPermission(metadata, method)?.ToString() ?? NoKey;
                        lines.Add($"{method} {template} {permission}");
                    }
                }
            }
        }

        return lines.Order(StringComparer.Ordinal);
    }

    private static string Combine(string? prefix, string? template)
    {
        if (template is ['/', ..] or ['~', '/', ..])
        {
            return template.TrimStart('~', '/');
        }

        return string.IsNullOrEmpty(template) ? prefix ?? string.Empty : $"{prefix}/{template}";
    }

    private static string CatalogPath()
    {
        DirectoryInfo? directory = new(TestContext.CurrentContext.TestDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "WaveMP.slnx")))
        {
            directory = directory.Parent;
        }

        directory.Should().NotBeNull("the tests run inside the repository");
        return Path.Combine(directory!.FullName, "tests", "WaveMP.Service.Tests", "ApiKeys", CatalogFile);
    }
}
