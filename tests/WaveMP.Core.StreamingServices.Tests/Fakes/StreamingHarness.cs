using System.Net;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Core.StreamingServices.Extensions;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Core.StreamingServices.Spotify;
using WaveMP.Core.StreamingServices.YouTube;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Http;

namespace WaveMP.Core.StreamingServices.Tests.Fakes;

/// <summary>
/// The services of the streaming services as the host registers them, with simulated Spotify and Apple Music servers
/// and a fake of the YouTube Data API, connections in memory, a test clock and the keys of the settings of services
/// the test sets.
/// </summary>
internal sealed class StreamingHarness : IDisposable
{
    public const string ClientId = "app0123456789";
    public const string ClientSecret = "secret0123456789";
    public const string TokenUrl = "https://accounts.spotify.com/api/token";
    public const string ApiUrl = "https://api.spotify.com/v1/";
    public const string GoogleClientId = "123456789012-abc123def456.apps.googleusercontent.com";
    public const string GoogleClientSecret = "GOCSPX-secret_0123-4567";

    private readonly ServiceProvider _provider;
    private readonly Dictionary<Guid, ServiceKeyValues> _profileKeys = [];
    private ServiceKeyValues? _youTubeClient;
    private int _issued;

    public StreamingHarness()
    {
        Keys.GetForProfileAsync(Arg.Any<Guid>(), ExternalService.Spotify, Arg.Any<CancellationToken>())
            .Returns(call => _profileKeys.GetValueOrDefault(call.ArgAt<Guid>(0)));
        Keys.GetAsync(ExternalService.YouTube, Arg.Any<CancellationToken>()).Returns(_ => _youTubeClient);
        YouTube = new FakeYouTubeDataApi(Web, GoogleClientId, GoogleClientSecret);
        ServiceCollection services = new();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<IDataProtectionProvider>(Protection);
        services.AddSingleton<IStreamingConnectionRepository>(Connections);
        services.AddSingleton(Keys);
        services.AddKeyedSingleton<HttpMessageHandler>(
            ServiceCollectionExtensions.StreamingServicesHandlerKey,
            Web);
        services.AddWaveMpStreamingServices();
        _provider = services.BuildServiceProvider();
    }

    public SimulatedWebHandler Web { get; } = new();

    /// <summary>
    /// The fake of the Google token endpoint and the YouTube Data API on <see cref="Web"/>.
    /// </summary>
    public FakeYouTubeDataApi YouTube { get; }

    public ManualTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero));

    public SigningDataProtector Protection { get; } = new();

    public InMemoryStreamingConnectionRepository Connections { get; } = new();

    public IServiceKeyProvider Keys { get; } = Substitute.For<IServiceKeyProvider>();

    /// <summary>
    /// The token requests Spotify received, with their form.
    /// </summary>
    public List<string> TokenForms { get; } = [];

    /// <summary>
    /// The bodies of the requests to the Web API, by path.
    /// </summary>
    public List<(HttpMethod Method, string PathAndQuery, string Body)> ApiCalls { get; } = [];

    public T Get<T>()
        where T : notnull
    {
        return _provider.GetRequiredService<T>();
    }

    /// <summary>
    /// Gives the profile a developer app at Spotify.
    /// </summary>
    public void SetApp(Guid userId, string clientId = ClientId)
    {
        _profileKeys[userId] = new ServiceKeyValues(new Dictionary<ServiceKeyField, string>
        {
            [ServiceKeyField.ClientId] = clientId,
            [ServiceKeyField.ClientSecret] = ClientSecret,
        });
    }

    /// <summary>
    /// Spotify issues a new access token for every token request (access-1, access-2 ...), with a new refresh token if
    /// <paramref name="rotate"/> is set.
    /// </summary>
    public void IssueTokens(bool rotate = false, int expiresIn = 3600)
    {
        Web.On(
            url => url.AbsoluteUri == TokenUrl,
            request =>
            {
                TokenForms.Add(request.Content!.ReadAsStringAsync().GetAwaiter().GetResult());
                int number = Interlocked.Increment(ref _issued);
                string refresh = rotate || number == 1 ? $", \"refresh_token\": \"refresh-{number}\"" : string.Empty;
                return Json(
                    $"{{\"access_token\": \"access-{number}\", \"token_type\": \"Bearer\", "
                        + $"\"expires_in\": {expiresIn}{refresh}}}");
            });
    }

    /// <summary>
    /// Spotify answers token requests with the status, e.g. 400 for a refresh token it no longer accepts.
    /// </summary>
    public void RefuseTokens(HttpStatusCode status = HttpStatusCode.BadRequest)
    {
        Web.On(
            url => url.AbsoluteUri == TokenUrl,
            request =>
            {
                TokenForms.Add(request.Content!.ReadAsStringAsync().GetAwaiter().GetResult());
                return Json("{\"error\": \"invalid_grant\"}", status);
            });
    }

    /// <summary>
    /// The Web API answers requests to <paramref name="path"/> (with or without query); records the calls.
    /// </summary>
    public void OnApi(string path, Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        Web.On(
            url => url.AbsoluteUri.StartsWith(ApiUrl, StringComparison.Ordinal)
                && url.AbsolutePath == "/v1/" + path,
            request =>
            {
                ApiCalls.Add((
                    request.Method,
                    request.RequestUri!.PathAndQuery,
                    request.Content?.ReadAsStringAsync().GetAwaiter().GetResult() ?? string.Empty));
                return respond(request);
            });
    }

    public void OnApi(string path, string json, HttpStatusCode status = HttpStatusCode.OK)
    {
        OnApi(path, _ => Json(json, status));
    }

    /// <summary>
    /// A connection of the profile as a previous connect stored it.
    /// </summary>
    public async Task<StreamingConnection> ConnectAsync(
        Guid userId,
        string clientId = ClientId,
        string refreshToken = "stored-refresh",
        StreamingConnectionStatus status = StreamingConnectionStatus.Active)
    {
        return await Connections.SaveAsync(new StreamingConnection
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            Service = StreamingService.Spotify,
            AccountName = "Anna",
            Premium = true,
            ProtectedCredential = Get<ISpotifyCredentialProtector>()
                .Protect(new SpotifyCredential(clientId, refreshToken)),
            Status = status,
            ConnectedAt = Clock.GetUtcNow(),
        });
    }

    /// <summary>
    /// Gives the server an OAuth client of Google (the service YouTube of the settings of services).
    /// </summary>
    public void SetYouTubeClient(string clientId = GoogleClientId, string clientSecret = GoogleClientSecret)
    {
        _youTubeClient = new ServiceKeyValues(new Dictionary<ServiceKeyField, string>
        {
            [ServiceKeyField.ClientId] = clientId,
            [ServiceKeyField.ClientSecret] = clientSecret,
        });
    }

    /// <summary>
    /// Connects the Google account of the profile through the whole flow: the authorization, the answer of Google with
    /// its code and the exchange of the code at the fake.
    /// </summary>
    public async Task ConnectYouTubeAsync(Guid userId, string redirectUri = "https://wavemp.example/youtube")
    {
        IYouTubeConnectionService service = Get<IYouTubeConnectionService>();
        StreamingResult<YouTubeAuthorization> authorization = await service.CreateAuthorizationAsync(
            userId,
            redirectUri);
        string state = System.Web.HttpUtility.ParseQueryString(authorization.Value!.Url.Query)["state"]!;
        YouTubeConnectResult result = await service.ConnectAsync(userId, FakeYouTubeDataApi.ValidCode, state);
        if (result.Status != YouTubeConnectStatus.Connected)
        {
            throw new InvalidOperationException($"The YouTube connection failed: {result.Status}");
        }
    }

    public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
    }

    public void Dispose()
    {
        _provider.Dispose();
        Web.Dispose();
    }
}
