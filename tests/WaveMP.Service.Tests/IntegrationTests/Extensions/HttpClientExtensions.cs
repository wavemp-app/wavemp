using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using AwesomeAssertions;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Tests.IntegrationTests.Extensions;

/// <summary>
/// Helpers for the API integration tests.
/// </summary>
internal static class HttpClientExtensions
{
    private static readonly string[] _validationErrorMembers = ["field", "code", "min", "max"];

    /// <summary>
    /// How long the helpers wait for a scan, a job run or idle jobs.
    /// </summary>
    private static readonly TimeSpan _waitLimit = TimeSpan.FromSeconds(60);

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>
    /// A short random text for unique names, e.g. "Lars {unique} Krämer".
    /// </summary>
    public static string Unique()
    {
        return Guid.NewGuid().ToString("N")[..8];
    }

    public static HttpClient CreateAuthorizedClient(this WaveMpWebApplicationFactory factory, string token)
    {
        HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public static async Task<ProfileDto> GetBuiltInAdminAsync(this HttpClient client)
    {
        PageDto<ProfileDto> page = await client.GetJsonAsync<PageDto<ProfileDto>>("/api/v1/profiles?limit=100");
        return page.Items.Single(profile => profile.IsBuiltIn);
    }

    /// <summary>
    /// Selects the profile and returns the new session with its token.
    /// </summary>
    public static async Task<CreatedSessionDto> CreateSessionAsync(this HttpClient client, Guid profileId)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/sessions",
            new { profileId },
            JsonOptions);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<CreatedSessionDto>(JsonOptions))!;
    }

    /// <summary>
    /// Creates a client with a session of the built-in admin profile.
    /// </summary>
    public static async Task<HttpClient> CreateAdminClientAsync(this WaveMpWebApplicationFactory factory)
    {
        using HttpClient anonymous = factory.CreateClient();
        ProfileDto admin = await anonymous.GetBuiltInAdminAsync();
        CreatedSessionDto session = await anonymous.CreateSessionAsync(admin.Id);
        return factory.CreateAuthorizedClient(session.Token);
    }

    /// <summary>
    /// Creates a user through the API of an admin client.
    /// </summary>
    public static async Task<UserDto> CreateUserAsync(this HttpClient adminClient, object request)
    {
        HttpResponseMessage response = await adminClient.PostAsJsonAsync("/api/v1/users", request, JsonOptions);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<UserDto>(JsonOptions))!;
    }

    public static async Task<T> GetJsonAsync<T>(this HttpClient client, string path)
    {
        HttpResponseMessage response = await client.GetAsync(path);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>(JsonOptions))!;
    }

    /// <summary>
    /// Checks that the response is a Problem Details response with the status and the code.
    /// </summary>
    public static async Task ShouldBeProblemAsync(
        this HttpResponseMessage response,
        HttpStatusCode status,
        string code)
    {
        string content = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(status, content);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        JsonNode problem = JsonNode.Parse(content)!;
        problem["code"]!.GetValue<string>().Should().Be(code);
        problem["status"]!.GetValue<int>().Should().Be((int)status);
    }

    /// <summary>
    /// Checks that the response is a validation problem (400, <c>request.invalid</c>) whose errors only consist of
    /// field, code and limits (no texts), and returns them.
    /// </summary>
    public static async Task<IReadOnlyList<ValidationErrorDto>> ShouldBeValidationProblemAsync(
        this HttpResponseMessage response)
    {
        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "request.invalid");
        string content = await response.Content.ReadAsStringAsync();
        JsonArray errors = JsonNode.Parse(content)!["errors"]!.AsArray();
        errors.Should().NotBeEmpty(content);
        errors.Should().AllSatisfy(error => error!.AsObject().Select(member => member.Key)
            .Should().BeSubsetOf(_validationErrorMembers, content));
        return errors.Deserialize<List<ValidationErrorDto>>(JsonOptions)!;
    }

    /// <summary>
    /// Polls a scan until it has finished (neither queued nor running), then waits until the jobs it started (the
    /// preparation of the covers) have finished as well, and returns the scan. The scan queues those jobs before it
    /// ends, so no job can start unnoticed afterwards. Needs an admin client.
    /// </summary>
    public static async Task<ScanDto> WaitForScanAsync(this HttpClient client, Guid id)
    {
        ScanDto scan = await PollAsync(
            () => client.GetJsonAsync<ScanDto>($"/api/v1/scans/{id}"),
            scan => scan.Status is not (JobRunStatusDto.Queued or JobRunStatusDto.Running),
            scan => $"the scan {id} is still {scan.Status}");
        await client.WaitForJobsIdleAsync();
        return scan;
    }

    /// <summary>
    /// Polls the jobs until none is queued or running. Needs an admin client.
    /// </summary>
    public static async Task WaitForJobsIdleAsync(this HttpClient client)
    {
        await PollAsync(
            () => client.GetJsonAsync<PageDto<JobDto>>("/api/v1/jobs?limit=100"),
            jobs => jobs.Items.All(job => job.State == JobStateDto.Idle),
            jobs => "jobs still active: " + string.Join(
                ", ",
                jobs.Items.Where(job => job.State != JobStateDto.Idle).Select(job => $"{job.Id} {job.State}")));
    }

    /// <summary>
    /// Polls a run of a job until it has finished and returns it. Needs an admin client.
    /// </summary>
    public static Task<JobRunDto> WaitForJobRunAsync(this HttpClient client, string jobId, Guid runId)
    {
        return PollAsync(
            () => client.GetJsonAsync<JobRunDto>($"/api/v1/jobs/{jobId}/runs/{runId}"),
            run => run.Status is not (JobRunStatusDto.Queued or JobRunStatusDto.Running),
            run => $"the run {runId} of the job {jobId} is still {run.Status}");
    }

    /// <summary>
    /// Reads a state every 100 ms until it is done and returns it. After <see cref="_waitLimit"/> the test fails with
    /// the description of the last state, so a failure tells what was still going on.
    /// </summary>
    private static async Task<T> PollAsync<T>(Func<Task<T>> read, Func<T, bool> isDone, Func<T, string> describe)
    {
        var watch = Stopwatch.StartNew();
        while (true)
        {
            T state = await read();
            if (isDone(state))
            {
                return state;
            }

            if (watch.Elapsed >= _waitLimit)
            {
                Assert.Fail($"Not done after {_waitLimit.TotalSeconds} s: {describe(state)}");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }
    }

    /// <summary>
    /// Sends a request with an optional JSON body given as text.
    /// </summary>
    public static async Task<HttpResponseMessage> SendJsonAsync(
        this HttpClient client,
        string method,
        string path,
        string? body = null)
    {
        using HttpRequestMessage request = new(new HttpMethod(method), path);
        if (body is not null)
        {
            request.Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
        }

        return await client.SendAsync(request);
    }
}
