using System.Text.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using WaveMP.Data;
using WaveMP.Service.Tests.IntegrationTests.Extensions;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// Requests that the client aborts, or whose body it does not send completely, are not errors of the server and are
/// not logged as errors, so the errors that need attention stand out in the log.
/// </summary>
[TestFixture]
[Category("Integration")]
public class AbortedRequestsApiTests
{
    private WaveMpWebApplicationFactory _factory = null!;
    private string _adminToken = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _factory = new WaveMpWebApplicationFactory("wavemp_tests_service_aborted_requests", freshDatabase: true);
        using HttpClient admin = await _factory.CreateAdminClientAsync();
        _adminToken = admin.DefaultRequestHeaders.Authorization!.Parameter!;
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        await _factory.DeleteDatabaseAsync();
        await _factory.DisposeAsync();
    }

    [SetUp]
    public void SetUp()
    {
        _factory.ErrorLog.Clear();
    }

    [Test]
    public async Task Request_AbortedWhileItsSessionIsChecked_IsNotLoggedAsError()
    {
        using CancellationTokenSource aborted = new();
        await aborted.CancelAsync();

        HttpContext context = await _factory.Server.SendAsync(request =>
        {
            request.Request.Method = HttpMethods.Get;
            request.Request.Path = "/api/v1/sessions/current";
            request.Request.Headers.Authorization = $"Bearer {_adminToken}";
            request.RequestAborted = aborted.Token;
        });

        context.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        _factory.ErrorLog.Errors.Should().BeEmpty();
    }

    [Test]
    public async Task Request_WhoseBodyEndsEarly_IsAnsweredWithBadRequestAndNotLoggedAsError()
    {
        HttpContext context = await _factory.Server.SendAsync(request =>
        {
            request.Request.Method = HttpMethods.Post;
            request.Request.Path = "/api/v1/sessions";
            request.Request.ContentType = "application/json";
            request.Request.ContentLength = 1000;
            request.Request.Body = new EndingEarlyStream();
        });

        context.Response.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        using JsonDocument problem = await JsonDocument.ParseAsync(context.Response.Body);
        problem.RootElement.GetProperty("code").GetString().Should().Be("request.invalid");
        _factory.ErrorLog.Errors.Should().BeEmpty();
    }

    [Test]
    public async Task Transaction_CanceledByTheRequest_IsNotLoggedAsError()
    {
        await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
        WaveMpDbContext dbContext = scope.ServiceProvider.GetRequiredService<WaveMpDbContext>();
        await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync();
        using CancellationTokenSource aborted = new();
        await aborted.CancelAsync();

        Func<Task> commit = () => transaction.CommitAsync(aborted.Token);

        await commit.Should().ThrowAsync<OperationCanceledException>();
        _factory.ErrorLog.Errors.Should().BeEmpty();
    }

    /// <summary>
    /// A request body whose client closes the request before it is complete: reading it fails like in Kestrel.
    /// </summary>
    private sealed class EndingEarlyStream : MemoryStream
    {
        public override int Read(byte[] buffer, int offset, int count)
        {
            throw EndOfContent();
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            return ValueTask.FromException<int>(EndOfContent());
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            return Task.FromException<int>(EndOfContent());
        }

        private static BadHttpRequestException EndOfContent()
        {
            return new BadHttpRequestException("Unexpected end of request content.");
        }
    }
}
