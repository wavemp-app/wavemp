using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Scrobbling.Clients;
using WaveMP.Core.Scrobbling.Connections;
using WaveMP.Core.Scrobbling.Credentials;
using WaveMP.Core.Scrobbling.Options;
using WaveMP.Core.Scrobbling.Plays;
using WaveMP.Core.Scrobbling.Queues;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.ServiceKeys.Testers;
using WaveMP.Core.Streaming.Histories;

namespace WaveMP.Core.Scrobbling.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the scrobbling to Last.fm and ListenBrainz: the connections of the profiles, "Now Playing", the queue
    /// of scrobbles in the database with its sender in the background, the listener that queues every play of the
    /// history, and the test of the API account of Last.fm for the settings of services. Settings come from the section
    /// <c>Scrobbling</c>, the API account of Last.fm from the settings of services. Needs <c>AddWaveMpData</c>,
    /// <c>AddWaveMpStreaming</c>, <c>AddWaveMpServiceKeys</c> and Data Protection (the credentials are encrypted with
    /// it).
    /// </summary>
    public static IServiceCollection AddWaveMpScrobbling(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<ScrobblingOptions>().BindConfiguration(ScrobblingOptions.SectionName);

        services.AddSingleton<ILastFmClient>(provider =>
        {
            IOptions<ScrobblingOptions> options = provider.GetRequiredService<IOptions<ScrobblingOptions>>();
            return new LastFmClient(
                ScrobbleHttp.Create(options.Value.LastFmApiUrl, options.Value.RequestTimeout),
                provider.GetRequiredService<IServiceKeyProvider>(),
                provider.GetRequiredService<ILogger<LastFmClient>>());
        });
        services.AddSingleton<IListenBrainzClient>(provider =>
        {
            ScrobblingOptions options = provider.GetRequiredService<IOptions<ScrobblingOptions>>().Value;
            return new ListenBrainzClient(
                ScrobbleHttp.Create(options.ListenBrainzApiUrl, options.RequestTimeout),
                provider.GetRequiredService<ILogger<ListenBrainzClient>>());
        });
        services.AddSingleton<IScrobbleSender, ScrobbleSender>();
        services.AddSingleton<IServiceKeyTester, LastFmApiAccountTester>();
        services.AddSingleton<IScrobbleCredentialProtector, ScrobbleCredentialProtector>();
        services.AddSingleton<ScrobbleQueueSignal>();

        services.AddScoped<IScrobbleConnectionService, ScrobbleConnectionService>();
        services.AddScoped<IScrobbleQueue, ScrobbleQueue>();
        services.AddScoped<IScrobbleQueueProcessor, ScrobbleQueueProcessor>();
        services.AddScoped<INowPlayingService, NowPlayingService>();
        services.AddScoped<IPlayHistoryListener, ScrobblePlayListener>();
        services.AddHostedService<ScrobbleQueueWorker>();

        return services;
    }
}
