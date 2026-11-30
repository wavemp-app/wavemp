using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WaveMP.Core.Images.Moves;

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
}
