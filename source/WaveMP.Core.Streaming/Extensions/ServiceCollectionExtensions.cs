using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WaveMP.Core.Streaming.Histories;
using WaveMP.Core.Streaming.Offsets;
using WaveMP.Core.Streaming.Options;
using WaveMP.Core.Streaming.PlaybackStates;
using WaveMP.Core.Streaming.Signatures;
using WaveMP.Core.Streaming.Sources;
using WaveMP.Core.Streaming.Usages;

namespace WaveMP.Core.Streaming.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the streaming: the audio file of a track, the decision between direct play and transcoding, the
    /// signed media URLs, the play history, the saved playback states, the offset of videos and which songs are in use
    /// (the streams it knows itself, the devices and transcodes register their own <see cref="ITrackUsageSource"/>),
    /// with settings from the section <c>Streaming</c>. Needs <c>AddWaveMpData</c> and <c>AddWaveMpMetadata</c>. The
    /// signing key is loaded on start by
    /// <see cref="ServiceProviderExtensions.InitializeWaveMpStreamingAsync"/>.
    /// </summary>
    public static IServiceCollection AddWaveMpStreaming(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<StreamingOptions>().BindConfiguration(StreamingOptions.SectionName);

        services.AddSingleton<MediaUrlKeyStore>();
        services.AddSingleton<IMediaUrlSigner, MediaUrlSigner>();
        services.AddSingleton<IMediaUrlIssuer, MediaUrlIssuer>();
        services.AddScoped<IStreamService, StreamService>();
        services.AddScoped<IPlayHistoryService, PlayHistoryService>();
        services.AddScoped<ISkipHistoryService, SkipHistoryService>();
        services.AddScoped<IPlaybackStateService, PlaybackStateService>();
        services.AddScoped<IVideoOffsetService, VideoOffsetService>();
        services.AddSingleton<TrackStreamRegistry>();
        services.AddSingleton<ITrackUsageSource>(provider => provider.GetRequiredService<TrackStreamRegistry>());
        services.AddScoped<ITrackUsageService, TrackUsageService>();

        return services;
    }
}
