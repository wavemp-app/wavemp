using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using WaveMP.Core.ServiceKeys.Testers;
using WaveMP.Core.StreamingServices.AppleMusic;
using WaveMP.Core.StreamingServices.Http;
using WaveMP.Core.StreamingServices.PlaylistImports;
using WaveMP.Core.StreamingServices.Spotify;

namespace WaveMP.Core.StreamingServices.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// The key of the <see cref="HttpMessageHandler"/> of the requests to the streaming services (a keyed singleton),
    /// e.g. for tests that replace it with simulated services.
    /// </summary>
    public const string StreamingServicesHandlerKey = "streaming-services";

    /// <summary>
    /// Registers the remote control of streaming services: the Spotify account of each profile (connection, access
    /// tokens, Web API) and the developer tokens of Apple Music for MusicKit on the web, with the tests of their keys
    /// in the settings of services, and the import of their playlists. Needs <c>AddWaveMpData</c>,
    /// <c>AddWaveMpServiceKeys</c>, <c>AddWaveMpPlaylists</c> (for the import) and Data Protection.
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

        // The import of the playlists of the services; needs AddWaveMpPlaylists.
        services.AddScoped<IServicePlaylistImportService, ServicePlaylistImportService>();
        return services;
    }

    private static HttpClient HttpOf(IServiceProvider provider)
    {
        return StreamingHttp.Create(provider.GetRequiredKeyedService<HttpMessageHandler>(StreamingServicesHandlerKey));
    }
}
