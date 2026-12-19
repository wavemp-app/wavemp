using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WaveMP.Core.Jobs.Definitions;
using WaveMP.Core.Jobs.Extensions;
using WaveMP.Core.Trash.Deletions;
using WaveMP.Core.Trash.Files;
using WaveMP.Core.Trash.Jobs;
using WaveMP.Core.Trash.Options;
using WaveMP.Core.Trash.Services;

namespace WaveMP.Core.Trash.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the trash of the media folders: the move of files into the trash (<see cref="IMediaFileTrash"/>), the
    /// trash for admins (<see cref="ITrashService"/>), the deletion of songs and their files by the admin
    /// (<see cref="ITrackDeletionService"/>), settings from the section <c>Trash</c> and the periodic job
    /// <c>trash-cleanup</c>. Needs <c>AddWaveMpData</c>, <c>AddWaveMpSettings</c>, <c>AddWaveMpMetadata</c>,
    /// <c>AddWaveMpJobs</c> and <c>AddWaveMpScanning</c>.
    /// </summary>
    public static IServiceCollection AddWaveMpTrash(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<TrashOptions>().BindConfiguration(TrashOptions.SectionName);

        services.AddSingleton<TrashLock>();
        services.AddScoped<IMediaFileTrash, MediaFileTrash>();
        services.AddScoped<ITrashService, TrashService>();
        services.AddScoped<ITrackDeletionService, TrackDeletionService>();

        services.AddWaveMpJob<TrashCleanupJob>(JobIds.TrashCleanup);
        services.AddSingleton<IJobScheduleProvider, TrashCleanupScheduleProvider>();

        return services;
    }
}
