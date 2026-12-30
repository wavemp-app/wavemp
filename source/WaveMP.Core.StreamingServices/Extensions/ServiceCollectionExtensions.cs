using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.ServiceKeys.Testers;
using WaveMP.Core.StreamingServices.AppleMusic;
using WaveMP.Core.StreamingServices.Http;
using WaveMP.Core.StreamingServices.MediaServers;
using WaveMP.Core.StreamingServices.PlaylistImports;
using WaveMP.Core.StreamingServices.Spotify;
using WaveMP.Core.StreamingServices.YouTube;
using WaveMP.Core.Users.Users;
using WaveMP.Data.Options;

namespace WaveMP.Core.StreamingServices.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// The key of the <see cref="HttpMessageHandler"/> of the requests to the streaming services (a keyed singleton),
    /// e.g. for tests that replace it with simulated services.
    /// </summary>
    public const string StreamingServicesHandlerKey = "streaming-services";

    /// <summary>
    /// The key of the <see cref="HttpMessageHandler"/> of the requests to the media servers of the profiles (a keyed
    /// singleton), which follows no redirects; e.g. for tests that replace it with simulated servers.
    /// </summary>
    public const string MediaServersHandlerKey = "media-servers";

    /// <summary>
    /// Registers the remote control of streaming services: the Spotify account of each profile (connection, access
    /// tokens, Web API) and the developer tokens of Apple Music for MusicKit on the web, the Google account of each
    /// profile for its YouTube playlists, with the tests of their keys in the settings of services, the media servers
    /// of each profile (Plex, Jellyfin, Emby, Subsonic), and the import of their playlists. Needs
    /// <c>AddWaveMpData</c>, <c>AddWaveMpServiceKeys</c>, <c>AddWaveMpPlaylists</c> (for the import) and Data
    /// Protection.
    /// </summary>
    public static IServiceCollection AddWaveMpStreamingServices(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddKeyedSingleton<HttpMessageHandler>(
            StreamingServicesHandlerKey,
            (_, _) => new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(15),
                AutomaticDecompression = DecompressionMethods.All,
                UseCookies = false,
            });

        services.AddSingleton<ISpotifyAccountsClient>(provider => new SpotifyAccountsClient(
            HttpOf(provider),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<SpotifyAccountsClient>>()));
        services.AddSingleton<ISpotifyApiClient>(provider => new SpotifyApiClient(
            HttpOf(provider),
            provider.GetRequiredService<ILogger<SpotifyApiClient>>()));
        services.AddSingleton<ISpotifyCredentialProtector, SpotifyCredentialProtector>();
        services.AddSingleton<SpotifyAuthorizationStates>();
        services.AddSingleton<SpotifyTokenCache>();
        services.AddScoped<SpotifyAccess>();
        services.AddScoped<ISpotifyRemote, SpotifyRemote>();
        services.AddScoped<ISpotifyConnectionService, SpotifyConnectionService>();
        services.AddSingleton<IServiceKeyTester, SpotifyAppTester>();

        services.AddSingleton<IAppleMusicDeveloperTokens, AppleMusicDeveloperTokens>();
        services.AddSingleton<IServiceKeyTester>(provider => new AppleMusicKeyTester(
            HttpOf(provider),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<AppleMusicKeyTester>>()));
        services.AddSingleton<IAppleMusicApiClient>(provider => new AppleMusicApiClient(
            HttpOf(provider),
            provider.GetRequiredService<ILogger<AppleMusicApiClient>>()));
        services.AddScoped<IAppleMusicLibrary, AppleMusicLibrary>();

        // The Google account of each profile for the import of its YouTube playlists, with the OAuth client of the
        // server.
        services.AddSingleton<IYouTubeAccountsClient>(provider => new YouTubeAccountsClient(
            HttpOf(provider),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<YouTubeAccountsClient>>()));
        services.AddSingleton<IYouTubeApiClient>(provider => new YouTubeApiClient(
            HttpOf(provider),
            provider.GetRequiredService<ILogger<YouTubeApiClient>>()));
        services.AddSingleton<IYouTubeCredentialProtector, YouTubeCredentialProtector>();
        services.AddSingleton<YouTubeAuthorizationStates>();
        services.AddSingleton<YouTubeTokenCache>();
        services.AddScoped<YouTubeAccess>();
        services.AddScoped<IYouTubeLibrary, YouTubeLibrary>();
        services.AddScoped<IYouTubeConnectionService, YouTubeConnectionService>();
        services.AddScoped<IProfileDeletionStep, YouTubeProfileDeletionStep>();
        services.AddSingleton<IServiceKeyTester, YouTubeAppTester>();

        // The media servers of each profile. Their addresses are those the user entered, often in the home network;
        // every connection is checked against the addresses of the server, its database and the system
        // (MediaServerTargets), and redirects are not followed, so a token never goes to another address.
        services.TryAddKeyedSingleton<HttpMessageHandler>(
            MediaServersHandlerKey,
            (provider, _) => MediaServerTargets.Of(() => DatabaseHostsOf(provider)).CreateHandler());
        services.AddSingleton(provider => new MediaServerHttp(
            MediaServerHttp.CreateClient(provider.GetRequiredKeyedService<HttpMessageHandler>(MediaServersHandlerKey)),
            provider.GetRequiredService<ILogger<MediaServerHttp>>()));
        services.AddSingleton<IMediaServerClient>(provider => new PlexClient(
            provider.GetRequiredService<MediaServerHttp>()));
        services.AddSingleton<IMediaServerClient>(provider => new JellyfinClient(
            provider.GetRequiredService<MediaServerHttp>(),
            MediaServerKind.Jellyfin));
        services.AddSingleton<IMediaServerClient>(provider => new JellyfinClient(
            provider.GetRequiredService<MediaServerHttp>(),
            MediaServerKind.Emby));
        services.AddSingleton<IMediaServerClient>(provider => new SubsonicClient(
            provider.GetRequiredService<MediaServerHttp>()));
        services.AddSingleton<IMediaServerCredentialProtector, MediaServerCredentialProtector>();
        services.AddScoped<MediaServerAccess>();
        services.AddScoped<IMediaServerConnectionService, MediaServerConnectionService>();

        // The import of the playlists of the services and media servers; needs AddWaveMpPlaylists.
        services.AddScoped<IServicePlaylistImportService, ServicePlaylistImportService>();
        services.AddScoped<IMediaServerPlaylistImportService, MediaServerPlaylistImportService>();
        return services;
    }

    /// <summary>
    /// The host names of the database (<c>DB_HOST</c>), read at the time of a check; none without the database.
    /// </summary>
    private static IEnumerable<string> DatabaseHostsOf(IServiceProvider provider)
    {
        return MediaServerTargets.HostsOf(provider.GetService<IOptions<DatabaseOptions>>()?.Value.Host);
    }

    private static HttpClient HttpOf(IServiceProvider provider)
    {
        return StreamingHttp.Create(provider.GetRequiredKeyedService<HttpMessageHandler>(StreamingServicesHandlerKey));
    }
}
