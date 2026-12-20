using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WaveMP.Core.ArtistPictures.Pictures;
using WaveMP.Core.ArtistPictures.Stores;

namespace WaveMP.Core.ArtistPictures.Extensions;

public static class ServiceProviderExtensions
{
    /// <summary>
    /// Creates the folder of the stored artist pictures, removes unfinished files and the files of pictures that no
    /// longer exist (e.g. of artists a scan removed). Runs on start, after the migrations. A folder that cannot be
    /// written does not stop the start: new pictures are refused, and the reason is logged.
    /// </summary>
    public static async Task InitializeWaveMpArtistPicturesAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await services.GetRequiredService<IArtistPictureStore>().InitializeAsync(cancellationToken);

        await using AsyncServiceScope scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IArtistPictureService>().RemoveOrphansAsync(cancellationToken);
    }

    /// <summary>
    /// Moves uploaded pictures of artists into the folders of the artists where that is possible without replacing a
    /// file or changing the picture shown (see <see cref="IArtistPictureService.MoveUploadedToFoldersAsync"/>). Runs on
    /// every start after the media sources are loaded; an error is logged and never stops the start.
    /// </summary>
    public static async Task MoveWaveMpArtistPicturesAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        try
        {
            await scope.ServiceProvider.GetRequiredService<IArtistPictureService>()
                .MoveUploadedToFoldersAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
                .CreateLogger("WaveMP.Core.ArtistPictures")
                .LogError(exception, "The uploaded artist pictures could not be moved next to the media files");
        }
    }

    /// <summary>
    /// Gives the artists their one picture file with the fixed name once after the update to the fixed names of the
    /// pictures (see <see cref="IArtistPictureService.UpgradeToFixedNamesAsync"/>). Runs after the media sources are
    /// loaded and before the jobs start; an error is logged, never stops the start, and the upgrade runs again on the
    /// next start.
    /// </summary>
    public static async Task UpgradeWaveMpArtistPicturesAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        try
        {
            await scope.ServiceProvider.GetRequiredService<IArtistPictureService>()
                .UpgradeToFixedNamesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
                .CreateLogger("WaveMP.Core.ArtistPictures")
                .LogError(exception, "The artists could not get their picture files with the fixed names");
        }
    }
}
