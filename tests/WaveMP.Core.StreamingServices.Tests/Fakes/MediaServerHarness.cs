using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.StreamingServices.Extensions;
using WaveMP.Core.StreamingServices.MediaServers;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Http;

namespace WaveMP.Core.StreamingServices.Tests.Fakes;

/// <summary>
/// The media servers as the host registers them, with fakes of the APIs of Plex, Jellyfin, Emby and a Subsonic server
/// on simulated addresses, connections in memory and a test clock.
/// </summary>
internal sealed class MediaServerHarness : IDisposable
{
    public const string PlexUrl = "http://plex.home:32400/";
    public const string PlexToken = "plex-token-123";
    public const string JellyfinUrl = "http://jellyfin.home:8096/";
    public const string EmbyUrl = "https://emby.example.com/emby/";
    public const string ApiKey = "0123456789abcdef0123456789abcdef";
    public const string SubsonicUrl = "https://music.example.com/navidrome/";
    public const string SubsonicUser = "anna";
    public const string SubsonicPassword = "sesame & more";

    private readonly ServiceProvider _provider;

    public MediaServerHarness()
    {
        Plex = new FakePlexServer(Web, PlexUrl, PlexToken);
        Jellyfin = new FakeJellyfinServer(Web, JellyfinUrl, ApiKey);
        Emby = new FakeJellyfinServer(Web, EmbyUrl, ApiKey, emby: true);
        Subsonic = new FakeSubsonicServer(Web, SubsonicUrl, SubsonicUser, SubsonicPassword);
        ServiceCollection services = new();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<IDataProtectionProvider>(Protection);
        services.AddSingleton<IStreamingConnectionRepository>(Connections);
        services.AddSingleton(Substitute.For<IServiceKeyProvider>());
        services.AddKeyedSingleton<HttpMessageHandler>(ServiceCollectionExtensions.MediaServersHandlerKey, Web);
        services.AddKeyedSingleton<HttpMessageHandler>(
            ServiceCollectionExtensions.StreamingServicesHandlerKey,
            new SimulatedWebHandler());
        services.AddWaveMpStreamingServices();
        _provider = services.BuildServiceProvider();
    }

    public SimulatedWebHandler Web { get; } = new();

    public FakePlexServer Plex { get; }

    public FakeJellyfinServer Jellyfin { get; }

    public FakeJellyfinServer Emby { get; }

    public FakeSubsonicServer Subsonic { get; }

    public ManualTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));

    public SigningDataProtector Protection { get; } = new();

    public InMemoryStreamingConnectionRepository Connections { get; } = new();

    public T Get<T>()
        where T : notnull
    {
        return _provider.GetRequiredService<T>();
    }

    /// <summary>
    /// What a user enters for the fake server of the kind.
    /// </summary>
    public static MediaServerLogin LoginOf(MediaServerKind kind)
    {
        return kind switch
        {
            MediaServerKind.Plex => new MediaServerLogin("plex.home:32400", null, PlexToken),
            MediaServerKind.Jellyfin => new MediaServerLogin(JellyfinUrl, "anna", ApiKey),
            MediaServerKind.Emby => new MediaServerLogin(EmbyUrl, "Anna", ApiKey),
            _ => new MediaServerLogin(SubsonicUrl, SubsonicUser, SubsonicPassword),
        };
    }

    /// <summary>
    /// The fake server of the kind.
    /// </summary>
    public FakeMediaServer ServerOf(MediaServerKind kind)
    {
        return kind switch
        {
            MediaServerKind.Plex => Plex,
            MediaServerKind.Jellyfin => Jellyfin,
            MediaServerKind.Emby => Emby,
            _ => Subsonic,
        };
    }

    /// <summary>
    /// Connects the fake server of the kind for the profile.
    /// </summary>
    public async Task ConnectAsync(Guid userId, MediaServerKind kind)
    {
        MediaServerConnectResult result = await Get<IMediaServerConnectionService>().ConnectAsync(
            userId,
            kind,
            LoginOf(kind));
        if (result.Status != MediaServerConnectStatus.Connected)
        {
            throw new InvalidOperationException($"The {kind} connection failed: {result.Status}");
        }
    }

    public void Dispose()
    {
        _provider.Dispose();
        Web.Dispose();
    }
}
