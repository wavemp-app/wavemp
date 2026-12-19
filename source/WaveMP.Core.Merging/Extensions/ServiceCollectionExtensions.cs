using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WaveMP.Core.Merging.Duplicates;
using WaveMP.Core.Merging.Merges;
using WaveMP.Core.Merging.Splits;

namespace WaveMP.Core.Merging.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers merging and splitting songs by the admin: the duplicate suggestions with the songs marked as "not the
    /// same song" (<see cref="ITrackDuplicateService"/>), the merge (<see cref="ITrackMergeService"/>) and the split
    /// (<see cref="ITrackSplitService"/>). Needs <c>AddWaveMpData</c>, <c>AddWaveMpLibrary</c>,
    /// <c>AddWaveMpMetadata</c>, <c>AddWaveMpScanning</c>, <c>AddWaveMpOrganizing</c> and <c>AddWaveMpTrash</c>.
    /// </summary>
    public static IServiceCollection AddWaveMpMerging(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ITrackDuplicateService, TrackDuplicateService>();
        services.AddScoped<ITrackMergeService, TrackMergeService>();
        services.AddScoped<ITrackSplitService, TrackSplitService>();
        return services;
    }
}
