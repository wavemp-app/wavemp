using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WaveMP.Core.Images.Moves;
using WaveMP.Core.Images.Upgrades;

namespace WaveMP.Core.Images.Extensions;

public static class ServiceProviderExtensions
{
    /// <summary>
    /// Moves the covers of albums and songs that are kept in the data folder next to the media files where that is
    /// possible without replacing a file (see <see cref="ILibraryImageMover"/>). Runs on every start, after the media
    /// sources are loaded and before the jobs start; an error is logged and never stops the start.
    /// </summary>
    public static async Task MoveWaveMpLibraryImagesAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        try
        {
            await scope.ServiceProvider.GetRequiredService<ILibraryImageMover>().MoveAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
                .CreateLogger("WaveMP.Core.Images")
                .LogError(exception, "The covers of the data folder could not be moved next to the media files");
        }
    }

    /// <summary>
    /// Gives every album its one picture file with the fixed name, once after the update to the fixed names of the
    /// pictures (see <see cref="AlbumPictureUpgrader"/>). Runs after the media sources are loaded and before the jobs
    /// start, so the first scan finds the new files; an error is logged, never stops the start, and the upgrade runs
    /// again on the next start.
    /// </summary>
    public static async Task UpgradeWaveMpAlbumPicturesAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        try
        {
            await scope.ServiceProvider.GetRequiredService<AlbumPictureUpgrader>().RunAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
                .CreateLogger("WaveMP.Core.Images")
                .LogError(exception, "The albums could not get their picture files with the fixed names");
        }
    }
}
